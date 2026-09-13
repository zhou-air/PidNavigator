using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PidNavigator.Core.Config;

namespace PidNavigator.Core.Recognition
{
    /// <summary>
    /// 识别器链：按 config\tag_rules.json 的 Order 顺序依次询问，首发命中即返回。
    /// 所以"顺序"就是"优先级"，改顺序不用改代码。
    /// </summary>
    public sealed class TagRecognizerSet
    {
        private readonly List<ITagRecognizer> _ordered;
        private readonly string _orderSummary;

        private TagRecognizerSet(List<ITagRecognizer> ordered, string orderSummary)
        {
            _ordered = ordered;
            _orderSummary = orderSummary;
        }

        public IList<ITagRecognizer> Recognizers
        {
            get { return _ordered.AsReadOnly(); }
        }

        /// <summary>实际生效的识别顺序，例如 "PIPE &gt; INSTRUMENT &gt; EQUIPMENT &gt; OTHER"。</summary>
        public string OrderSummary
        {
            get { return _orderSummary; }
        }

        public static TagRecognizerSet Create(PidExtractionConfig pidConfig, TagRuleConfig ruleConfig)
        {
            var rules = ruleConfig ?? TagRuleConfig.CreateDefault();
            var available = new Dictionary<string, ITagRecognizer>(StringComparer.OrdinalIgnoreCase)
            {
                { "PIPE", new PipeTagRecognizer(pidConfig) },
                { "INSTRUMENT", new InstrumentTagRecognizer(rules.Instrument, rules.Equipment == null ? null : rules.Equipment.Prefixes) },
                { "EQUIPMENT", new EquipmentTagRecognizer(rules.Equipment) },
                { "OTHER", new FallbackTagRecognizer(rules.Other) }
            };

            var ordered = new List<ITagRecognizer>();
            foreach (var name in rules.Order ?? new string[0])
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                ITagRecognizer recognizer;
                if (available.TryGetValue(name.Trim(), out recognizer) && !ordered.Contains(recognizer))
                {
                    ordered.Add(recognizer);
                }
            }

            // Order 写错/写漏时，把剩下的按固定顺序补上，保证识别链永远完整。
            foreach (var fallbackName in new[] { "PIPE", "INSTRUMENT", "EQUIPMENT", "OTHER" })
            {
                var recognizer = available[fallbackName];
                if (!ordered.Contains(recognizer))
                {
                    ordered.Add(recognizer);
                }
            }

            var names = new List<string>();
            foreach (var recognizer in ordered)
            {
                if (recognizer is FallbackTagRecognizer fallback && !fallback.IsEnabled)
                {
                    continue;
                }

                names.Add(recognizer.Name);
            }

            return new TagRecognizerSet(ordered, string.Join(" > ", names.ToArray()));
        }

        public bool TryRecognize(string normalizedText, out TagMatch match)
        {
            match = null;
            foreach (var recognizer in _ordered)
            {
                var fallback = recognizer as FallbackTagRecognizer;
                if (fallback != null && !fallback.IsEnabled)
                {
                    continue;
                }

                if (recognizer.TryRecognize(normalizedText, out match))
                {
                    return true;
                }
            }

            match = null;
            return false;
        }
    }

    /// <summary>
    /// 形似位号但未识别：用于扫描统计，帮助发现"图纸里有而我们规则没覆盖"的格式。
    /// 判定条件沿用 NavisCAD 的 NearMiss 定义。
    /// </summary>
    public static class NearMissDetector
    {
        public static bool IsNearMiss(string normalizedText, PidExtractionConfig config)
        {
            if (string.IsNullOrWhiteSpace(normalizedText))
            {
                return false;
            }

            if (normalizedText.Length > config.NearMissMaxLength)
            {
                return false;
            }

            var hyphens = 0;
            var hasLetter = false;
            var hasDigit = false;
            foreach (var character in normalizedText)
            {
                if (character == '-')
                {
                    hyphens++;
                }
                else if (char.IsLetter(character))
                {
                    hasLetter = true;
                }
                else if (char.IsDigit(character))
                {
                    hasDigit = true;
                }
            }

            if (hyphens < config.NearMissMinHyphenCount || !hasLetter || !hasDigit)
            {
                return false;
            }

            return Regex.IsMatch(normalizedText, config.NearMissCharacterPattern, RegexOptions.CultureInvariant);
        }
    }
}
