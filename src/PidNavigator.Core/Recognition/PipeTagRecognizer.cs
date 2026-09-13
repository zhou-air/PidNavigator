using System;
using System.Linq;
using System.Text.RegularExpressions;
using PidNavigator.Core.Config;

namespace PidNavigator.Core.Recognition
{
    /// <summary>
    /// 管道号识别器。正则全部来自 config\pid_extraction.json（与 NavisCAD 的
    /// PipeModelChecker 同一份规则），按数组顺序做整串锚定匹配，首发命中即返回。
    /// 改管道号格式 = 改那个 JSON，不用动本文件。
    /// </summary>
    public sealed class PipeTagRecognizer : ITagRecognizer
    {
        private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(1);

        private readonly Regex[] _compiled;
        private readonly PidPatternConfig[] _definitions;

        public PipeTagRecognizer(PidExtractionConfig config)
        {
            var patterns = (config ?? PidExtractionConfig.CreateDefault()).Patterns ?? new PidPatternConfig[0];
            _definitions = patterns;
            _compiled = patterns
                .Select(item => new Regex(item.Regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout))
                .ToArray();
        }

        public TagKind Kind
        {
            get { return TagKind.Pipe; }
        }

        public string Name
        {
            get { return "PIPE"; }
        }

        public bool TryRecognize(string normalizedText, out TagMatch match)
        {
            match = null;
            if (string.IsNullOrEmpty(normalizedText))
            {
                return false;
            }

            for (var index = 0; index < _compiled.Length; index++)
            {
                Match result;
                try
                {
                    result = _compiled[index].Match(normalizedText);
                }
                catch (RegexMatchTimeoutException)
                {
                    continue;
                }

                if (!result.Success)
                {
                    continue;
                }

                match = new TagMatch
                {
                    Kind = TagKind.Pipe,
                    Tag = normalizedText,
                    PatternId = _definitions[index].Id ?? "PIPE",
                    Service = Group(result, "service"),
                    Sequence = Group(result, "sequence"),
                    Bore = Group(result, "bore"),
                    Spec = Group(result, "spec"),
                    Suffix = Group(result, "suffix")
                };
                return true;
            }

            return false;
        }

        private static string Group(Match match, string name)
        {
            var group = match.Groups[name];
            return group.Success ? group.Value.ToUpperInvariant() : string.Empty;
        }
    }
}
