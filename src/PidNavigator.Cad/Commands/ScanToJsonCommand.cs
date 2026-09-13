using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using PidNavigator.Cad.Scanning;
using PidNavigator.Core.Config;
using PidNavigator.Core.Indexing;
using PidNavigator.Core.Recognition;

namespace PidNavigator.Cad.Commands
{
    /// <summary>
    /// 纯扫描命令，供无人值守冒烟测试使用（accoreconsole 没有 UI，不能建 PaletteSet）。
    /// 用法：设置环境变量 PIDNAV_OUTPUT 指向输出 json，然后在 accoreconsole 里执行 PIDNAV_SCAN_TO_JSON。
    /// 输出路径也可直接跟命令参数：PIDNAV_SCAN_TO_JSON &lt;文件路径&gt;
    /// </summary>
    public sealed class ScanToJsonCommand
    {
        [CommandMethod("PIDNAV_SCAN_TO_JSON", CommandFlags.Session)]
        public void ScanToJson()
        {
            var document = Application.DocumentManager.MdiActiveDocument;
            if (document == null)
            {
                throw new InvalidOperationException("没有活动 DWG 文档。");
            }

            var outputPath = Environment.GetEnvironmentVariable("PIDNAV_OUTPUT");
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                throw new InvalidOperationException("未设置 PIDNAV_OUTPUT 环境变量。");
            }

            var options = TagExtractionOptions.LoadDefault();
            var result = DwgTagScanner.Scan(document, options);
            var report = BuildReport(document, result, options);

            var fullPath = Path.GetFullPath(outputPath);
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 64 };
            File.WriteAllText(fullPath, serializer.Serialize(report), new UTF8Encoding(false));

            document.Editor.WriteMessage(string.Format(
                "\nPIDNAV_SCAN_OK TEXTS={0} TAGS={1} OCCURRENCES={2} NEARMISS={3} MS={4} OUTPUT={5}\n",
                result.Index.ScannedTextCount,
                result.Index.TagCount,
                result.Index.OccurrenceCount,
                result.Index.NearMissCount,
                result.DurationMilliseconds,
                fullPath));
        }

        private static ScanReport BuildReport(Document document, ScanResult result, TagExtractionOptions options)
        {
            var index = result.Index;
            var report = new ScanReport
            {
                Drawing = document.Name,
                ScannedTextCount = index.ScannedTextCount,
                FilteredTextCount = index.FilteredTextCount,
                TagCount = index.TagCount,
                OccurrenceCount = index.OccurrenceCount,
                NearMissCount = index.NearMissCount,
                DurationMilliseconds = result.DurationMilliseconds,
                RecognizerOrder = index.RecognizerOrder,
                UsedFallbackRules = index.UsedFallbackRules,
                AutoCadVersion = Application.Version.ToString()
            };

            foreach (var pair in index.CountByKind())
            {
                report.TagCountByKind[pair.Key.ToDisplayName()] = pair.Value;
            }

            foreach (var record in index.Records)
            {
                if (report.Tags.Count >= 50)
                {
                    break;
                }

                var occurrence = record.Count > 0 ? record.Occurrences[0] : null;
                report.Tags.Add(new ScanReportTag
                {
                    Kind = record.KindName,
                    Tag = record.Tag,
                    Count = record.Count,
                    X = occurrence == null ? 0.0 : occurrence.X,
                    Y = occurrence == null ? 0.0 : occurrence.Y,
                    PatternId = record.PatternId,
                    Layers = CollectLayers(record)
                });
            }

            report.TagCountByPattern = new Dictionary<string, int>();
            foreach (var record in index.Records)
            {
                var key = string.IsNullOrEmpty(record.PatternId) ? "(none)" : record.PatternId;
                int count;
                report.TagCountByPattern.TryGetValue(key, out count);
                report.TagCountByPattern[key] = count + 1;
            }

            report.ConfigDirectory = options.ConfigDirectory;
            report.ConfigLoaded = options.LoadedFromConfigFile;
            report.NearMissSamples = new List<string>(index.NearMissSamples);
            return report;
        }

        /// <summary>该位号出现过的图层（去重，最多 4 个），用于判断识别结果是否落在注释层上。</summary>
        private static string CollectLayers(TagRecord record)
        {
            var layers = new List<string>();
            foreach (var occurrence in record.Occurrences)
            {
                if (!string.IsNullOrEmpty(occurrence.Layer) && !layers.Contains(occurrence.Layer))
                {
                    layers.Add(occurrence.Layer);
                }

                if (layers.Count >= 4)
                {
                    break;
                }
            }

            return string.Join(", ", layers.ToArray());
        }
    }

    public sealed class ScanReport
    {
        public string Drawing { get; set; }
        public string AutoCadVersion { get; set; }
        public int ScannedTextCount { get; set; }
        public int FilteredTextCount { get; set; }
        public int TagCount { get; set; }
        public int OccurrenceCount { get; set; }
        public int NearMissCount { get; set; }
        public long DurationMilliseconds { get; set; }
        public string RecognizerOrder { get; set; }
        public bool UsedFallbackRules { get; set; }
        public string ConfigDirectory { get; set; }
        public bool ConfigLoaded { get; set; }
        public Dictionary<string, int> TagCountByKind = new Dictionary<string, int>();
        public Dictionary<string, int> TagCountByPattern = new Dictionary<string, int>();
        /// <summary>形似位号但没被识别的样本，用来发现规则缺口。</summary>
        public List<string> NearMissSamples = new List<string>();
        public List<ScanReportTag> Tags = new List<ScanReportTag>();
    }

    public sealed class ScanReportTag
    {
        public string Kind { get; set; }
        public string Tag { get; set; }
        public int Count { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public string PatternId { get; set; }
        public string Layers { get; set; }
    }
}
