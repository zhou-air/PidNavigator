using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PidNavigator.Core.Config;

namespace PidNavigator.Core.Recognition
{
    /// <summary>
    /// 仪表位号识别器（ISA 风格：功能码-回路号）�?
    /// 命中例：FT-20302 / PT-10101 / TT-101 / LT-101 / PIC-20302 / TIC-20302A / FV-101 / HV-101
    /// 规则数据�? config\tag_rules.json �? INSTRUMENT 段�?
    /// </summary>
    public sealed class InstrumentTagRecognizer : ITagRecognizer
    {
        private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

        private readonly Regex _regex;
        private readonly InstrumentRule _rule;
        private readonly HashSet<string> _conflictPrefixes;

        /// <param name="rule">INSTRUMENT 段规则�?</param>
        /// <param name="conflictPrefixes">
        /// 与设备前缀重名的功能码（例�? TK-1001 是储罐、不是仪表）�?
        /// 命中的功能码如果在这里，就交给设备识别器，避免仪表规则抢走设备位号�?
        /// </param>
        public InstrumentTagRecognizer(InstrumentRule rule, IEnumerable<string> conflictPrefixes)
        {
            _rule = rule ?? new InstrumentRule();
            _rule.ApplyDefaults();
            _regex = new Regex(_rule.Regex, RegexOptions.CultureInvariant, MatchTimeout);
            _conflictPrefixes = new HashSet<string>(StringComparer.Ordinal);
            foreach (var prefix in conflictPrefixes ?? new string[0])
            {
                if (!string.IsNullOrWhiteSpace(prefix))
                {
                    _conflictPrefixes.Add(prefix.Trim().ToUpperInvariant());
                }
            }
        }

        public TagKind Kind
        {
            get { return TagKind.Instrument; }
        }

        public string Name
        {
            get { return "INSTRUMENT"; }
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

            var function = result.Groups["func"].Value;
            var loop = result.Groups["loop"].Value;
            if (function.Length < 2 || loop.Length < _rule.LoopDigitsMin || loop.Length > _rule.LoopDigitsMax)
            {
                return false;
            }

            // 首字�? = 被测量（ISA 第一字母�?
            if (_rule.FirstLetters.IndexOf(function[0]) < 0)
            {
                return false;
            }

            // 后续字母里至少要有一个功能字母，否则不认作仪表（例如 GB-101 交给设备规则�?
            var hasFunctionLetter = false;
            for (var index = 1; index < function.Length; index++)
            {
                if (_rule.FunctionLetters.IndexOf(function[index]) >= 0)
                {
                    hasFunctionLetter = true;
                    break;
                }
            }

            if (!hasFunctionLetter)
            {
                return false;
            }

            // ���������豸ǰ׺����ʱ��·��TK-1001 = ���ޣ������Ǳ���
            if (_conflictPrefixes.Contains(function))
            {
                return false;
            }

            match = new TagMatch
            {
                Kind = TagKind.Instrument,
                Tag = normalizedText,
                PatternId = "INSTRUMENT",
                Service = function,
                Sequence = loop,
                Suffix = result.Groups["suffix"].Value
            };
            return true;
        }
    }
}
