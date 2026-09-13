using System;
using System.Collections.Generic;
using PidNavigator.Core.Config;
using PidNavigator.Core.Normalization;
using PidNavigator.Core.Recognition;

namespace PidNavigator.Core.Indexing
{
    /// <summary>
    /// 把扫描到的文本变成内存位号索引。
    /// 这里只做三件事：按实体类型白名单过滤 → 标准化 → 交给识别器链 → 按"类型+整串位号"聚合。
    /// 不含任何 AutoCAD 代码，可脱机单测。
    /// </summary>
    public static class TagIndexBuilder
    {
        public static TagIndex Build(string drawingName, IEnumerable<ScannedText> texts, TagExtractionOptions options)
        {
            if (options == null)
            {
                options = TagExtractionOptions.LoadDefault();
            }

            var index = new TagIndex
            {
                DrawingName = drawingName,
                ScannedAt = DateTime.Now,
                RecognizerOrder = options.Recognizers.OrderSummary,
                UsedFallbackRules = !options.LoadedFromConfigFile
            };

            if (texts == null)
            {
                return index;
            }

            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var type in options.Pid.AllowedEntityTypes ?? new string[0])
            {
                if (!string.IsNullOrWhiteSpace(type))
                {
                    allowed.Add(type.Trim());
                }
            }

            foreach (var text in texts)
            {
                if (text == null)
                {
                    continue;
                }

                index.ScannedTextCount++;
                if (allowed.Count > 0 && !allowed.Contains(text.EntityType ?? string.Empty))
                {
                    index.FilteredTextCount++;
                    continue;
                }

                var normalized = PidTextNormalizer.Normalize(text.PlainText, text.OriginalText, options.Pid);
                if (string.IsNullOrEmpty(normalized))
                {
                    continue;
                }

                TagMatch match;
                if (!options.Recognizers.TryRecognize(normalized, out match))
                {
                    if (NearMissDetector.IsNearMiss(normalized, options.Pid))
                    {
                        index.NoteNearMiss(normalized);
                    }

                    continue;
                }

                index.Add(match, text);
            }

            return index;
        }
    }
}
