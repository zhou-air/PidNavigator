using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PidNavigator.Core.Config;

namespace PidNavigator.Core.Recognition
{
    /// <summary>
    /// 设备位号识别器（前缀-序号）。
    /// 命中例：V-101 / E-102 / T-101 / P-101A / R-201 / TK-1001
    /// 前缀走白名单，避免把 PGL-10605-80-L1PP 之类的管道号或 TT-101 之类的仪表号吃掉。
    /// 规则数据在 config\tag_rules.json 的 EQUIPMENT 段。
    /// </summary>
    public sealed class EquipmentTagRecognizer : ITagRecognizer
    {
        private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

        private readonly Regex _regex;
        private readonly EquipmentRule _rule;
        private readonly HashSet<string> _prefixes;

        public EquipmentTagRecognizer(EquipmentRule rule)
        {
            _rule = rule ?? new EquipmentRule();
            _rule.ApplyDefaults();
            _regex = new Regex(_rule.Regex, RegexOptions.CultureInvariant, MatchTimeout);
            _prefixes = new HashSet<string>(StringComparer.Ordinal);
            foreach (var prefix in _rule.Prefixes ?? new string[0])
            {
                if (!string.IsNullOrWhiteSpace(prefix))
                {
                    _prefixes.Add(prefix.Trim().ToUpperInvariant());
                }
            }
        }

        public TagKind Kind
        {
            get { return TagKind.Equipment; }
        }

        public string Name
        {
            get { return "EQUIPMENT"; }
        }

        public bool TryRecognize(string normalizedText, out TagMatch match)
        {
            match = null;
            if (string.IsNullOrEmpty(normalizedText))
            {
                return false;
            }

            Match result;
            try
            {
                result = _regex.Match(normalizedText);
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }

            if (!result.Success)
            {
                return false;
            }

            var prefix = result.Groups["prefix"].Value;
            if (!_prefixes.Contains(prefix))
            {
                return false;
            }

            var number = result.Groups["number"].Value;
            if (number.Length < _rule.NumberDigitsMin || number.Length > _rule.NumberDigitsMax)
            {
                return false;
            }

            match = new TagMatch
            {
                Kind = TagKind.Equipment,
                Tag = normalizedText,
                PatternId = "EQUIPMENT",
                Service = prefix,
                Sequence = number,
                Suffix = result.Groups["suffix"].Value
            };
            return true;
        }
    }
}
