using System;
using System.Collections.Generic;
using System.Diagnostics;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using PidNavigator.Core.Config;
using PidNavigator.Core.Indexing;

namespace PidNavigator.Cad.Scanning
{
    /// <summary>
    /// 扫描当前 DWG 的模型空间，生成内存位号索引。
    /// 结构参考 NavisCAD(PipeModelChecker) 的 CadDiagnosticCommands：BlockTable → IsLayout → 逐实体，
    /// DBText 排除 AttributeDefinition，MText 同时取 Text(纯文本) 与 Contents(原始)，BlockReference 取直接属性。
    ///
    /// 三个刻意的取舍：
    /// 1. 只扫模型空间（P&ID 位号绝大多数在模型空间；同时避免跨布局导航带来的额外状态改动）。
    /// 2. 不递归嵌套块（BlockReference.AttributeCollection 只含直接属性）。
    /// 3. 全只读事务：不 Commit、不 SaveAs，绝不修改图纸。
    /// </summary>
    public static class DwgTagScanner
    {
        public static ScanResult Scan(Document document, TagExtractionOptions options)
        {
            if (document == null)
            {
                throw new ArgumentNullException("document");
            }

            if (options == null)
            {
                options = TagExtractionOptions.LoadDefault();
            }

            var stopwatch = Stopwatch.StartNew();
            var texts = new List<ScannedText>();
            var objectIdsByHandle = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
            var database = document.Database;

            var index = new TagIndex();
            using (var transaction = database.TransactionManager.StartTransaction())
            {
                CollectModelSpaceTexts(transaction, database, texts, objectIdsByHandle);
                index = TagIndexBuilder.Build(document.Name, texts, options);
                RefineAnchors(transaction, index, objectIdsByHandle);
                // 只读事务：不 Commit，直接释放。
            }

            stopwatch.Stop();
            return new ScanResult
            {
                Index = index,
                DurationMilliseconds = stopwatch.ElapsedMilliseconds
            };
        }

        private static void CollectModelSpaceTexts(
            Transaction transaction,
            Database database,
            List<ScannedText> texts,
            Dictionary<string, ObjectId> objectIdsByHandle)
        {
            var blockTable = (BlockTable)transaction.GetObject(database.BlockTableId, OpenMode.ForRead);
            var modelSpaceId = blockTable[BlockTableRecord.ModelSpace];
            foreach (ObjectId blockTableRecordId in blockTable)
            {
                var record = transaction.GetObject(blockTableRecordId, OpenMode.ForRead) as BlockTableRecord;
                if (record == null || !record.IsLayout || blockTableRecordId != modelSpaceId)
                {
                    continue;
                }

                var layoutName = GetLayoutName(transaction, record);
                foreach (ObjectId entityId in record)
                {
                    var entity = transaction.GetObject(entityId, OpenMode.ForRead, false) as Entity;
                    if (entity == null)
                    {
                        continue;
                    }

                    var mtext = entity as MText;
                    if (mtext != null)
                    {
                        AddText(texts, objectIdsByHandle, mtext, "MTEXT", mtext.Text, mtext.Contents,
                            mtext.Location, layoutName, string.Empty, string.Empty);
                        continue;
                    }

                    var dbText = entity as DBText;
                    if (dbText != null && !(entity is AttributeDefinition))
                    {
                        AddText(texts, objectIdsByHandle, dbText, "TEXT", dbText.TextString, dbText.TextString,
                            ToWorld(dbText.Position, dbText.Normal), layoutName, string.Empty, string.Empty);
                        continue;
                    }

                    var blockReference = entity as BlockReference;
                    if (blockReference == null)
                    {
                        continue;
                    }

                    var blockName = GetBlockName(transaction, blockReference);
                    foreach (ObjectId attributeId in blockReference.AttributeCollection)
                    {
                        var attribute = transaction.GetObject(attributeId, OpenMode.ForRead, false) as AttributeReference;
                        if (attribute == null)
                        {
                            continue;
                        }

                        // AttributeReference.Position 已经是 WCS。
                        AddText(texts, objectIdsByHandle, attribute, "ATTRIB", attribute.TextString, attribute.TextString,
                            attribute.Position, layoutName, blockName, attribute.Tag);
                    }
                }
            }
        }

        private static void AddText(
            List<ScannedText> texts,
            Dictionary<string, ObjectId> objectIdsByHandle,
            Entity entity,
            string entityType,
            string plainText,
            string originalText,
            Point3d position,
            string layoutName,
            string blockName,
            string attributeTag)
        {
            if (string.IsNullOrWhiteSpace(plainText) && string.IsNullOrWhiteSpace(originalText))
            {
                return;
            }

            var handle = entity.Handle.ToString();
            texts.Add(new ScannedText
            {
                Handle = handle,
                ObjectId = entity.ObjectId.ToString(),
                EntityType = entityType,
                PlainText = plainText ?? string.Empty,
                OriginalText = originalText ?? string.Empty,
                X = position.X,
                Y = position.Y,
                Z = position.Z,
                Layer = entity.Layer ?? string.Empty,
                LayoutName = layoutName ?? string.Empty,
                BlockName = blockName ?? string.Empty,
                AttributeTag = attributeTag ?? string.Empty
            });

            if (!objectIdsByHandle.ContainsKey(handle))
            {
                objectIdsByHandle.Add(handle, entity.ObjectId);
            }
        }

        /// <summary>
        /// 只对已经命中位号的出现点精修锚点：用 GeometricExtents 的中心（自动涵盖 OCS/法向/块变换），
        /// 失败就保留插入点。只影响命中项，几千条文本也只有几百次计算。
        /// </summary>
        private static void RefineAnchors(Transaction transaction, TagIndex index, Dictionary<string, ObjectId> objectIdsByHandle)
        {
            foreach (var record in index.Records)
            {
                foreach (var occurrence in record.Occurrences)
                {
                    ObjectId objectId;
                    if (occurrence.Handle == null || !objectIdsByHandle.TryGetValue(occurrence.Handle, out objectId))
                    {
                        continue;
                    }

                    var entity = transaction.GetObject(objectId, OpenMode.ForRead, false) as Entity;
                    if (entity == null)
                    {
                        continue;
                    }

                    Point3d center;
                    if (TryGetExtentsCenter(entity, out center))
                    {
                        occurrence.X = center.X;
                        occurrence.Y = center.Y;
                        occurrence.Z = center.Z;
                    }
                }
            }
        }

        private static bool TryGetExtentsCenter(Entity entity, out Point3d center)
        {
            center = Point3d.Origin;
            try
            {
                var extents = entity.GeometricExtents;
                var min = extents.MinPoint;
                var max = extents.MaxPoint;
                if (!IsFinite(min) || !IsFinite(max))
                {
                    return false;
                }

                center = new Point3d(
                    (min.X + max.X) / 2.0,
                    (min.Y + max.Y) / 2.0,
                    (min.Z + max.Z) / 2.0);
                return true;
            }
            catch
            {
                // 无有效几何（空文本、极退化对象等）时退回插入点。
                return false;
            }
        }

        private static bool IsFinite(Point3d point)
        {
            return !double.IsNaN(point.X) && !double.IsNaN(point.Y) && !double.IsNaN(point.Z)
                   && !double.IsInfinity(point.X) && !double.IsInfinity(point.Y) && !double.IsInfinity(point.Z);
        }

        /// <summary>DBText.Position 在 OCS 里，按法向转成 WCS。</summary>
        private static Point3d ToWorld(Point3d ocsPoint, Vector3d normal)
        {
            try
            {
                return ocsPoint.TransformBy(Matrix3d.PlaneToWorld(new Plane(Point3d.Origin, normal)));
            }
            catch
            {
                return ocsPoint;
            }
        }

        private static string GetLayoutName(Transaction transaction, BlockTableRecord record)
        {
            try
            {
                if (record.LayoutId.IsNull)
                {
                    return string.Empty;
                }

                var layout = transaction.GetObject(record.LayoutId, OpenMode.ForRead) as Layout;
                return layout == null ? string.Empty : layout.LayoutName;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string GetBlockName(Transaction transaction, BlockReference reference)
        {
            try
            {
                var id = reference.IsDynamicBlock ? reference.DynamicBlockTableRecord : reference.BlockTableRecord;
                var record = transaction.GetObject(id, OpenMode.ForRead) as BlockTableRecord;
                return record == null ? string.Empty : record.Name;
            }
            catch
            {
                return string.Empty;
            }
        }
    }

    public sealed class ScanResult
    {
        public TagIndex Index { get; set; }
        public long DurationMilliseconds { get; set; }
    }
}
