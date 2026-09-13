using System;
using System.Collections.Generic;
using PidNavigator.Core.Recognition;

namespace PidNavigator.Core.Indexing
{
    /// <summary>
    /// 扫描得到的一条原始文本。刻意只用基础类型和 double 坐标，不依赖 AutoCAD 类型，
    /// 这样识别/聚合/过滤全部可以脱离 AutoCAD 单测。
    /// </summary>
    public sealed class ScannedText
    {
        /// <summary>AutoCAD Handle，导航时用它重新定位图元（比 ObjectId 更耐编辑）。</summary>
        public string Handle { get; set; }

        public string ObjectId { get; set; }

        /// <summary>TEXT / MTEXT / ATTRIB</summary>
        public string EntityType { get; set; }

        /// <summary>纯文本（MText 的 Text 属性，已展开格式码）。</summary>
        public string PlainText { get; set; }

        /// <summary>原始文本（MText 的 Contents，带格式码）。</summary>
        public string OriginalText { get; set; }

        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }

        public string Layer { get; set; }
        public string LayoutName { get; set; }
        public string BlockName { get; set; }

        /// <summary>块属性名（仅 ATTRIB 有）。</summary>
        public string AttributeTag { get; set; }
    }

    /// <summary>同一个位号的一次出现。</summary>
    public sealed class TagOccurrence
    {
        public string Handle { get; set; }
        public string ObjectId { get; set; }
        public string EntityType { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public string Layer { get; set; }
        public string LayoutName { get; set; }
        public string BlockName { get; set; }
        public string PatternId { get; set; }
    }

    /// <summary>聚合后的一个位号（同一位号在同一张图里的多次出现合成一条）。</summary>
    public sealed class TagRecord
    {
        public TagKind Kind { get; set; }
        public string Tag { get; set; }
        public List<TagOccurrence> Occurrences { get; private set; }

        /// <summary>管道号解析出来的分段（来自 NavisCAD 命名捕获组），V0.1 界面不用，留给后续版本。</summary>
        public string Service { get; set; }
        public string Sequence { get; set; }
        public string Bore { get; set; }
        public string Spec { get; set; }
        public string Suffix { get; set; }
        public string PatternId { get; set; }

        public TagRecord()
        {
            Occurrences = new List<TagOccurrence>();
        }

        /// <summary>出现次数，表格里的"次数"列。</summary>
        public int Count
        {
            get { return Occurrences.Count; }
        }

        public string KindName
        {
            get { return Kind.ToDisplayName(); }
        }
    }

    /// <summary>内存位号索引。扫描结果的唯一事实来源，搜索/筛选/导航都查它，不再遍历 DWG。</summary>
    public sealed class TagIndex
    {
        private readonly Dictionary<string, TagRecord> _byKey =
            new Dictionary<string, TagRecord>(StringComparer.Ordinal);

        public string DrawingName { get; set; }
        public DateTime ScannedAt { get; set; }

        /// <summary>扫描过的文本对象总数。</summary>
        public int ScannedTextCount { get; set; }

        /// <summary>被实体类型白名单过滤掉的文本数。</summary>
        public int FilteredTextCount { get; set; }

        /// <summary>形似位号但没被任何规则识别的文本数（诊断用，界面不显示）。</summary>
        public int NearMissCount { get; set; }

        /// <summary>形似位号的样本（去重，最多 32 条），用来发现"图纸里有而我们规则没覆盖"的格式。</summary>
        public List<string> NearMissSamples { get; private set; }

        /// <summary>是否有位号被内置兜底规则识别（true = 没读到 config）。</summary>
        public bool UsedFallbackRules { get; set; }

        /// <summary>规则顺序快照，出问题时便于排查。</summary>
        public string RecognizerOrder { get; set; }

        private const int MaxNearMissSamples = 32;

        public List<TagRecord> Records { get; private set; }

        public TagIndex()
        {
            Records = new List<TagRecord>();
            NearMissSamples = new List<string>();
            ScannedAt = DateTime.Now;
        }

        /// <summary>记一条"形似位号但没识别"的样本：计数 + 去重留样。</summary>
        public void NoteNearMiss(string normalizedText)
        {
            NearMissCount++;
            if (string.IsNullOrEmpty(normalizedText) || NearMissSamples.Count >= MaxNearMissSamples)
            {
                return;
            }

            if (!NearMissSamples.Contains(normalizedText))
            {
                NearMissSamples.Add(normalizedText);
            }
        }

        /// <summary>去重后的位号个数。</summary>
        public int TagCount
        {
            get { return Records.Count; }
        }

        /// <summary>所有位号的出现次数总和。</summary>
        public int OccurrenceCount
        {
            get
            {
                var total = 0;
                foreach (var record in Records)
                {
                    total += record.Count;
                }

                return total;
            }
        }

        public void Add(TagMatch match, ScannedText source)
        {
            var key = Key(match.Kind, match.Tag);
            TagRecord record;
            if (!_byKey.TryGetValue(key, out record))
            {
                record = new TagRecord
                {
                    Kind = match.Kind,
                    Tag = match.Tag,
                    Service = match.Service,
                    Sequence = match.Sequence,
                    Bore = match.Bore,
                    Spec = match.Spec,
                    Suffix = match.Suffix,
                    PatternId = match.PatternId
                };
                _byKey.Add(key, record);
                Records.Add(record);
            }

            record.Occurrences.Add(new TagOccurrence
            {
                Handle = source.Handle,
                ObjectId = source.ObjectId,
                EntityType = source.EntityType,
                X = source.X,
                Y = source.Y,
                Z = source.Z,
                Layer = source.Layer,
                LayoutName = source.LayoutName,
                BlockName = source.BlockName,
                PatternId = match.PatternId
            });
        }

        /// <summary>统计各类型的位号个数，用于状态行。</summary>
        public Dictionary<TagKind, int> CountByKind()
        {
            var counts = new Dictionary<TagKind, int>();
            foreach (TagKind kind in Enum.GetValues(typeof(TagKind)))
            {
                counts[kind] = 0;
            }

            foreach (var record in Records)
            {
                counts[record.Kind] = counts[record.Kind] + 1;
            }

            return counts;
        }

        private static string Key(TagKind kind, string tag)
        {
            return kind.ToDisplayName() + "|" + (tag ?? string.Empty);
        }
    }

    /// <summary>界面表格的一行。SearchKey 预计算好，过滤时只做一次 IndexOf，保证输入即响应。</summary>
    public sealed class TagRow
    {
        public TagRow(TagRecord record)
        {
            Record = record;
            var layers = new List<string>();
            foreach (var occurrence in record.Occurrences)
            {
                if (!string.IsNullOrEmpty(occurrence.Layer) && !layers.Contains(occurrence.Layer))
                {
                    layers.Add(occurrence.Layer);
                }
            }

            Layers = string.Join(", ", layers.ToArray());
            SearchKey = (record.Tag + " " + record.KindName + " " + Layers).ToUpperInvariant();
        }

        public TagRecord Record { get; private set; }
        public string KindName
        {
            get { return Record.KindName; }
        }

        public string Tag
        {
            get { return Record.Tag; }
        }

        public int Count
        {
            get { return Record.Count; }
        }

        public string Layers { get; private set; }

        /// <summary>预计算的大写检索串（位号 + 类型 + 图层）。</summary>
        public string SearchKey { get; private set; }
    }
}
