using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace PidNavigator.Core.Config
{
    /// <summary>
    /// 管道号提取配置。移植自 NavisCAD(PipeModelChecker) 的 PidExtractionConfig，字段与默认值保持一致。
    /// </summary>
    public sealed class PidExtractionConfig
    {
        public string[] AllowedEntityTypes { get; set; }
        public bool StripLeadingSlash { get; set; }
        public bool RemoveAllWhitespace { get; set; }
        public bool NormalizeUnicodeDashes { get; set; }
        public int NearMissMinHyphenCount { get; set; }
        public int NearMissMaxLength { get; set; }
        public string NearMissCharacterPattern { get; set; }
        public PidPatternConfig[] Patterns { get; set; }

        public static PidExtractionConfig Load(string path)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("找不到 P&ID 提取配置。", path);
            }

            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var config = serializer.Deserialize<PidExtractionConfig>(File.ReadAllText(path, Encoding.UTF8));
            if (config == null)
            {
                throw new InvalidDataException("P&ID 提取配置为空。" + path);
            }

            config.Validate();
            return config;
        }

        public void Validate()
        {
            if (AllowedEntityTypes == null || AllowedEntityTypes.Length == 0)
            {
                AllowedEntityTypes = new[] { "TEXT", "MTEXT", "ATTRIB" };
            }

            if (NearMissMaxLength <= 0)
            {
                NearMissMaxLength = 64;
            }

            if (NearMissMinHyphenCount <= 0)
            {
                NearMissMinHyphenCount = 2;
            }

            if (string.IsNullOrWhiteSpace(NearMissCharacterPattern))
            {
                NearMissCharacterPattern = "^[A-Z0-9/._()%+\\-]+$";
            }

            _ = new Regex(NearMissCharacterPattern, RegexOptions.CultureInvariant);

            PatternCount = Patterns == null ? 0 : Patterns.Length;
            foreach (var pattern in Patterns ?? new PidPatternConfig[0])
            {
                if (string.IsNullOrWhiteSpace(pattern.Id) || string.IsNullOrWhiteSpace(pattern.Regex))
                {
                    throw new InvalidDataException("每条 P&ID 规则都必须包含 Id 和 Regex。");
                }

                _ = new Regex(pattern.Regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }

            AllowedEntityTypes = AllowedEntityTypes
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.ToUpperInvariant())
                .Distinct()
                .ToArray();
        }

        public int PatternCount { get; private set; }

        /// <summary>配置缺失/损坏时使用的内置兜底配置，保证插件永不因配置问题失效。</summary>
        public static PidExtractionConfig CreateDefault()
        {
            var config = new PidExtractionConfig
            {
                AllowedEntityTypes = new[] { "TEXT", "MTEXT", "ATTRIB" },
                StripLeadingSlash = true,
                RemoveAllWhitespace = true,
                NormalizeUnicodeDashes = true,
                NearMissMinHyphenCount = 2,
                NearMissMaxLength = 64,
                NearMissCharacterPattern = "^[A-Z0-9/._()%+\\-]+$",
                Patterns = new[]
                {
                    new PidPatternConfig
                    {
                        Id = "STANDARD_4_FIELD",
                        Regex = "^(?<service>[A-Z]{2,4})-(?<sequence>[0-9]{5}[A-Z]?)-(?<bore>[0-9]+(?:X[0-9]+)?)-(?<spec>[A-Z0-9]+)(?:-(?<suffix>[A-Z]))?$"
                    },
                    new PidPatternConfig
                    {
                        Id = "SIZE_SPEC_3_FIELD",
                        Regex = "^(?<service>[A-Z]{2,4})-(?<bore>[0-9]+X[0-9]+)-(?<spec>[A-Z0-9]+)$"
                    }
                }
            };
            config.Validate();
            return config;
        }
    }

    public sealed class PidPatternConfig
    {
        public string Id { get; set; }
        public string Regex { get; set; }
    }
}
