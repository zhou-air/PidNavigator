using System;
using System.Text;
using System.Text.RegularExpressions;
using PidNavigator.Core.Config;

namespace PidNavigator.Core.Normalization
{
    /// <summary>
    /// 文本标准化。逻辑移植自 NavisCAD(PipeModelChecker) 的 PidTextNormalizer.Normalize，
    /// 行为保持完全一致，不做任何"改进"，以免和已验证的管道号识别结果产生偏差。
    /// </summary>
    public static class PidTextNormalizer
    {
        /// <summary>MText 格式指令，例如 \C1;  \fSimSun;  \H1.5x;</summary>
        private static readonly Regex MTextDirective =
            new Regex(@"\\[A-Za-z][^;]*;", RegexOptions.CultureInvariant);

        private static readonly Regex Whitespace =
            new Regex(@"\s+", RegexOptions.CultureInvariant);

        /// <summary>NFKC 不覆盖的破折号/减号变体，统一成 ASCII '-'。</summary>
        private static readonly char[] UnicodeDashes =
        {
            '\u2010', '\u2011', '\u2012', '\u2013', '\u2014',
            '\u2015', '\u2212', '\uFE58', '\uFE63', '\uFF0D'
        };

        /// <summary>
        /// 标准化顺序（与 NavisCAD 一致）：
        /// 1. 优先取纯文本，为空则取原始文本（MText 的 Contents 带格式码）
        /// 2. \P \p → 空格；剥离 MText 格式指令；去掉 { }
        /// 3. NFKC（全角→半角）→ Trim → 转大写
        /// 4. 统一 Unicode 破折号为 '-'
        /// 5. 删除所有空白
        /// 6. 去掉 1 个前导 '/'
        /// </summary>
        public static string Normalize(string plainText, string originalText, PidExtractionConfig config)
        {
            var value = !string.IsNullOrEmpty(plainText) ? plainText : originalText ?? string.Empty;
            value = value.Replace("\\P", " ").Replace("\\p", " ");
            value = MTextDirective.Replace(value, string.Empty).Replace("{", string.Empty).Replace("}", string.Empty);
            value = value.Normalize(NormalizationForm.FormKC).Trim().ToUpperInvariant();

            if (config == null || config.NormalizeUnicodeDashes)
            {
                foreach (var dash in UnicodeDashes)
                {
                    value = value.Replace(dash, '-');
                }
            }

            if (config == null || config.RemoveAllWhitespace)
            {
                value = Whitespace.Replace(value, string.Empty);
            }

            if ((config == null || config.StripLeadingSlash) && value.StartsWith("/", StringComparison.Ordinal))
            {
                value = value.Substring(1);
            }

            return value;
        }
    }
}
