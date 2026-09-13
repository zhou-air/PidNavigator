using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PidNavigator.Core.Config;
using PidNavigator.Core.Indexing;
using PidNavigator.Core.Normalization;
using PidNavigator.Core.Recognition;

namespace PidNavigator.Tests
{
    /// <summary>
    /// Tier A 自测：不依赖 AutoCAD 进程，只验证标准化 / 识别 / 聚合 / 过滤。
    /// 跑法：dotnet run --project tests\PidNavigator.Tests -c Release
    /// </summary>
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static int Main(string[] args)
        {
            var baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            var trace = Path.Combine(baseDirectory, "boot.trace");
            var buffer = new StringBuilder();

            try
            {
                File.WriteAllText(trace, "Main entered " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine, new UTF8Encoding(false));
            }
            catch
            {
            }

            var reportPath = args != null && args.Length > 0
                ? args[0]
                : Path.Combine(baseDirectory, "self-test-result.txt");

            try
            {
                var originalOut = Console.Out;
                Console.SetOut(new StringWriter(buffer));
                Append(trace, "RunTests begin");
                RunTests();
                Console.SetOut(originalOut);
                Append(trace, "RunTests end");
            }
            catch (Exception exception)
            {
                buffer.AppendLine("EXCEPTION: " + exception);
                Append(trace, "EXCEPTION " + exception.GetType().Name + ": " + exception.Message);
            }

            try
            {
                File.WriteAllText(reportPath, buffer.ToString(), new UTF8Encoding(false));
                Append(trace, "report written: " + reportPath);
            }
            catch (Exception exception)
            {
                Append(trace, "report write failed: " + exception.Message);
            }

            try
            {
                Console.Write(buffer.ToString());
                Console.WriteLine("report: " + reportPath);
            }
            catch
            {
            }

            return _failed == 0 ? 0 : 1;
        }

        private static void Append(string path, string line)
        {
            try
            {
                File.AppendAllText(path, line + Environment.NewLine, new UTF8Encoding(false));
            }
            catch
            {
            }
        }

        private static int RunTests()
        {
            var options = TagExtractionOptions.LoadDefault();

            Console.WriteLine("=== P&ID Navigator Tier A self test ===");
            Console.WriteLine("config dir      : " + options.ConfigDirectory);
            Console.WriteLine("recognizer order: " + options.Recognizers.OrderSummary);
            Console.WriteLine("loaded from json: " + options.LoadedFromConfigFile);
            Console.WriteLine("pipe patterns   : " + options.Pid.PatternCount);
            Console.WriteLine();

            // ---- NavisCAD(PipeModelChecker) 回归样本，期望值与 tests\Program.cs 一致 ----
            Section("NavisCAD normalization samples");
            Equal("WG-10202-150-L1G", Normalize(string.Empty, "{\\C1;/ＷＧ－１０２０２－１５０－Ｌ１Ｇ\\P}", options), "MText + unicode dash + fullwidth");
            Equal("WG-10202-150-L1G", Normalize("  wg - 10202 - 150 - l1g  ", string.Empty, options), "internal whitespace + lowercase");
            Equal("WG_10202-150-L1G", Normalize("WG_10202-150-L1G", string.Empty, options), "underscore preserved");
            Equal("PGL-10605-80-L1PP", Normalize("  ／PGL－10605－80－L1PP  ".Replace('／', '/').Replace('－', '-'), string.Empty, options), "fullwidth to halfwidth");

            // ---- 管道号（复用 NavisCAD 两条正则）----
            Section("PIPE recognition");
            var standard = Expect("PGL-10605A-80-L1PP-A", options, TagKind.Pipe);
            Equal("10605A", standard.Sequence, "optional sequence letter");
            Equal("A", standard.Suffix, "optional suffix");
            Equal("PGL", standard.Service, "service");
            Equal("80", standard.Bore, "bore");
            Equal("L1PP", standard.Spec, "spec");
            var special = Expect("WG-20X3-L1G", options, TagKind.Pipe);
            Equal("20X3", special.Bore, "double bore");
            Equal("STANDARD_4_FIELD", standard.PatternId, "pattern id order");
            Expect("PGL-10605-80-L1PP", options, TagKind.Pipe);
            NotKind("WG_10202-150-L1G", options, TagKind.Pipe, "underscore must not be a pipe tag");
            NotKind("PI-1234", options, TagKind.Pipe, "single letter service must not be a pipe tag");

            // ---- 仪表位号 ----
            Section("INSTRUMENT recognition");
            foreach (var tag in new[] { "FT-20302", "PT-10101", "TT-101", "LT-101", "PIC-20302", "TIC-20302A", "FV-101", "HV-101", "PSV-101", "PG-206", "XV-203", "PDT-201", "FE-201", "TV-223" })
            {
                Expect(tag, options, TagKind.Instrument);
            }

            NotKind("T-101", options, TagKind.Instrument, "T-101 is a tank, not an instrument");
            NotKind("V-101", options, TagKind.Instrument, "V-101 is a vessel");
            NotKind("FT-10", options, TagKind.Instrument, "loop number too short");
            NotKind("FT-1234567", options, TagKind.Instrument, "loop number too long");

            // ---- 设备位号 ----
            Section("EQUIPMENT recognition");
            foreach (var tag in new[] { "V-101", "E-102", "T-101", "P-101A", "R-201", "TK-1001", "GB-101" })
            {
                Expect(tag, options, TagKind.Equipment);
            }

            NotKind("TT-101", options, TagKind.Equipment, "TT-101 belongs to instrument");
            NotKind("TK-1001", options, TagKind.Instrument, "TK-1001 is a storage tank, not an instrument");
            NotKind("PGL-10605-80-L1PP", options, TagKind.Equipment, "pipe tag must not be stolen by equipment");
            NotKind("V-10101", options, TagKind.Equipment, "5 digit number is out of equipment range");

            // ---- OTHER 兜底 ----
            Section("OTHER fallback");
            Expect("P-10101", options, TagKind.Other);
            NotKind("A-1", options, TagKind.Other, "single digit is not a tag");
            NotKind("S-40", options, TagKind.Other, "2 digit number is noise on real drawings");
            NotKind("S-80", options, TagKind.Other, "2 digit number is noise on real drawings");
            NotKind("排水管DN100", options, TagKind.Other, "chinese annotation is not a tag");

            // ---- 聚合 ----
            Section("aggregation");
            var texts = new List<ScannedText>
            {
                Text("PGL-10605-80-L1PP", "10", 100, 200, "TEXT", "PIPE"),
                Text("PGL-10605-80-L1PP", "11", 300, 400, "TEXT", "PIPE"),
                Text("PGL-10605-80-L1PP", "12", 500, 600, "ATTRIB", "PIPE"),
                Text("PGL-10605-80-L1PP", "13", 700, 800, "MTEXT", "PIPE"),
                Text("PGL-10605-80-L1PP", "14", 900, 1000, "TEXT", "PIPE"),
                Text("PGL-10605-80-L1PP", "15", 1100, 1200, "TEXT", "PIPE"),
                Text("PGL-10605-100-L1PP", "20", 1300, 1400, "TEXT", "PIPE"),
                Text("V-101", "30", 1500, 1600, "ATTRIB", "EQUIP"),
                Text("TT-101", "40", 1700, 1800, "TEXT", "INST"),
                Text("{\\C1;/ＷＧ－１０２０２－１５０－Ｌ１Ｇ\\P}", "50", 1900, 2000, "MTEXT", "PIPE"),
                Text("WG_10202-150-L1G", "60", 2100, 2200, "TEXT", "PIPE"),
                Text("排水管 DN100", "70", 2300, 2400, "TEXT", "PIPE")
            };

            var index = TagIndexBuilder.Build("synthetic.dwg", texts, options);
            Equal("12", index.ScannedTextCount.ToString(), "scanned text count");
            Equal("10", index.OccurrenceCount.ToString(), "occurrence count excludes non tags");
            Equal("5", index.TagCount.ToString(), "unique tag count");

            var pipe = FindRecord(index, TagKind.Pipe, "PGL-10605-80-L1PP");
            Equal("6", pipe.Count.ToString(), "same tag appears 6 times");
            Equal("10", pipe.Occurrences[0].Handle, "first occurrence handle");
            Equal("900", pipe.Occurrences[4].X.ToString("0"), "occurrence order preserved");
            var separate = FindRecord(index, TagKind.Pipe, "PGL-10605-100-L1PP");
            Equal("1", separate.Count.ToString(), "different bore is a different tag");
            Equal("1", FindRecord(index, TagKind.Equipment, "V-101").Count.ToString(), "equipment aggregated");
            Equal("1", FindRecord(index, TagKind.Instrument, "TT-101").Count.ToString(), "instrument aggregated");
            Equal("1", FindRecord(index, TagKind.Pipe, "WG-10202-150-L1G").Count.ToString(), "MText normalized then aggregated");

            var counts = index.CountByKind();
            Equal("3", counts[TagKind.Pipe].ToString(), "pipe tag count");
            Equal("1", counts[TagKind.Equipment].ToString(), "equipment tag count");
            Equal("1", counts[TagKind.Instrument].ToString(), "instrument tag count");
            Equal("0", counts[TagKind.Other].ToString(), "other tag count");
            True(index.NearMissCount >= 1, "near miss counted for WG_10202-150-L1G");

            // ---- 表格行 + 过滤 ----
            Section("row projection and filtering");
            var rows = new List<TagRow>();
            foreach (var record in index.Records)
            {
                rows.Add(new TagRow(record));
            }

            rows.Sort(TagRowFilter.CompareByCountThenTag);
            Equal("PGL-10605-80-L1PP", rows[0].Tag, "default sort by count desc");
            Equal("6", rows[0].Count.ToString(), "top row count");

            Equal("1", FilterCount(rows, "PGL-10605-80", null).ToString(), "query matches exactly one row for that tag");
            Equal("1", FilterCount(rows, "pgl-10605-100", null).ToString(), "lowercase query works");
            Equal("3", FilterCount(rows, "", new HashSet<string>(new[] { "PIPE" })).ToString(), "type filter pipe only");
            Equal("1", FilterCount(rows, "V-", new HashSet<string>(new[] { "EQUIPMENT" })).ToString(), "query and type filter combined");
            Equal("0", FilterCount(rows, "V-", new HashSet<string>(new[] { "PIPE" })).ToString(), "type filter excludes");
            Equal("5", FilterCount(rows, "", null).ToString(), "no filter shows all");
            Equal("5", FilterCount(rows, "  ", null).ToString(), "blank query shows all");

            Console.WriteLine();
            Console.WriteLine("PASSED=" + _passed + " FAILED=" + _failed);
            Console.WriteLine(_failed == 0 ? "SELF_TESTS_OK" : "SELF_TESTS_FAILED");
            return _failed == 0 ? 0 : 1;
        }

        private static string Normalize(string plainText, string originalText, TagExtractionOptions options)
        {
            return PidTextNormalizer.Normalize(plainText, originalText, options.Pid);
        }

        private static TagMatch Expect(string text, TagExtractionOptions options, TagKind expectedKind)
        {
            var normalized = Normalize(text, text, options);
            TagMatch match;
            var ok = options.Recognizers.TryRecognize(normalized, out match);
            if (!ok || match.Kind != expectedKind)
            {
                Fail("expect " + text + " -> " + expectedKind.ToDisplayName()
                     + ", got " + (ok ? match.Kind.ToDisplayName() : "<no match>"));
                return new TagMatch { Kind = expectedKind, Tag = normalized };
            }

            _passed++;
            Console.WriteLine("  ok  " + text.PadRight(24) + " -> " + match.Kind.ToDisplayName() + " (" + match.PatternId + ")");
            return match;
        }

        private static void NotKind(string text, TagExtractionOptions options, TagKind kind, string why)
        {
            var normalized = Normalize(text, text, options);
            TagMatch match;
            var ok = options.Recognizers.TryRecognize(normalized, out match);
            if (ok && match.Kind == kind)
            {
                Fail(text + " must not be " + kind.ToDisplayName() + " (" + why + ")");
                return;
            }

            _passed++;
            Console.WriteLine("  ok  " + text.PadRight(24) + " -> " + (ok ? match.Kind.ToDisplayName() : "<no match>") + "  [" + why + "]");
        }

        private static TagRecord FindRecord(TagIndex index, TagKind kind, string tag)
        {
            foreach (var record in index.Records)
            {
                if (record.Kind == kind && string.Equals(record.Tag, tag, StringComparison.Ordinal))
                {
                    return record;
                }
            }

            Fail("record not found: " + kind.ToDisplayName() + " " + tag);
            return new TagRecord { Kind = kind, Tag = tag };
        }

        private static int FilterCount(List<TagRow> rows, string query, HashSet<string> kinds)
        {
            var count = 0;
            foreach (var row in rows)
            {
                if (TagRowFilter.Matches(row, query, kinds))
                {
                    count++;
                }
            }

            return count;
        }

        private static ScannedText Text(string content, string handle, double x, double y, string entityType, string layer)
        {
            return new ScannedText
            {
                Handle = handle,
                ObjectId = "(1" + handle + ")",
                EntityType = entityType,
                PlainText = content,
                OriginalText = content,
                X = x,
                Y = y,
                Layer = layer,
                LayoutName = "Model",
                BlockName = string.Empty,
                AttributeTag = string.Empty
            };
        }

        private static void Section(string name)
        {
            Console.WriteLine("-- " + name);
        }

        private static void Equal(string expected, string actual, string what)
        {
            if (string.Equals(expected, actual, StringComparison.Ordinal))
            {
                _passed++;
                Console.WriteLine("  ok  " + what + " = " + actual);
            }
            else
            {
                Fail(what + ": expected <" + expected + "> but got <" + actual + ">");
            }
        }

        private static void True(bool condition, string what)
        {
            if (condition)
            {
                _passed++;
                Console.WriteLine("  ok  " + what);
            }
            else
            {
                Fail(what);
            }
        }

        private static void Fail(string message)
        {
            _failed++;
            Console.WriteLine("  FAIL " + message);
        }
    }
}
