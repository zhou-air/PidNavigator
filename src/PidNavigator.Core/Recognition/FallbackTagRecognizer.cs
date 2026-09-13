using System;
using System.Text.RegularExpressions;
using PidNavigator.Core.Config;

namespace PidNavigator.Core.Recognition
{
    /// <summary>
    /// 兜底识别器：形如 字母-数字 但没被前三个识别器认领的文本，归 OTHER 后仍然进索引，
    /// 目的是"不漏"，而不是"猜准"。不想要可以在 config\tag_rules.json 里把 OTHER.Enable 设为 false。
    /// </summary>
    public sealed class FallbackTagRecognizer : ITagRecognizer
    {
        private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

        private readonly Regex _regex;
        private readonly FallbackRule _rule;

        public FallbackTagRecognizer(FallbackRule rule)
        {
            _rule = rule ?? new FallbackRule();
            _rule.ApplyDefaults();
            _regex = new Regex(_rule.Regex, RegexOptions.CultureInvariant, MatchTimeout);
        }

        public TagKind Kind
        {
            get { return TagKind.Other; }
        }

        public string Name
        {
            get { return "OTHER"; }
        }

        public bool IsEnabled
        {
            get { return _rule.IsEnabled; }
        }

        public bool TryRecognize(string normalizedText, out TagMatch match)
        {
            match = null;
            if (!IsEnabled || string.IsNullOrEmpty(normalizedText))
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

            var number = result.Groups["number"].Value;
            if (number.Length < _rule.NumberDigitsMin || number.Length > _rule.NumberDigitsMax)
            {
                return false;
            }

            match = new TagMatch
            {
                Kind = TagKind.Other,
                Tag = normalizedText,
                PatternId = "OTHER",
                Service = result.Groups["prefix"].Value,
                Sequence = number,
                Suffix = result.Groups["suffix"].Value
            };
            return true;
        }
    }
}
