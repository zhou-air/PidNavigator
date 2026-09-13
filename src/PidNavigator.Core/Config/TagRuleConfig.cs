using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace PidNavigator.Core.Config
{
    /// <summary>
    /// 位号识别规则配置（config\tag_rules.json）。
    /// 规则集中在这里和各 Recognizer 里，不散落到 UI / 导航 / 扫描代码中。
    /// 配置文件缺失或损坏时退化为内置默认规则，插件不会因此失效。
    /// </summary>
    public sealed class TagRuleConfig
    {
        /// <summary>识别顺序 = 优先级，例如 PIPE → INSTRUMENT → EQUIPMENT → OTHER。</summary>
        public string[] Order { get; set; }

        public InstrumentRule Instrument { get; set; }
        public EquipmentRule Equipment { get; set; }
        public FallbackRule Other { get; set; }

        public static TagRuleConfig LoadOrDefault(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return CreateDefault();
            }

            try
            {
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var config = serializer.Deserialize<TagRuleConfig>(File.ReadAllText(path, Encoding.UTF8));
                if (config == null)
                {
                    return CreateDefault();
                }

                config.ApplyDefaults();
                config.Validate();
                return config;
            }
            catch
            {
                return CreateDefault();
            }
        }

        public static TagRuleConfig CreateDefault()
        {
            var config = new TagRuleConfig();
            config.ApplyDefaults();
            config.Validate();
            return config;
        }

        private void ApplyDefaults()
        {
            if (Order == null || Order.Length == 0)
            {
                Order = new[] { "PIPE", "INSTRUMENT", "EQUIPMENT", "OTHER" };
            }

            if (Instrument == null)
            {
                Instrument = new InstrumentRule();
            }

            if (Equipment == null)
            {
                Equipment = new EquipmentRule();
            }

            if (Other == null)
            {
                Other = new FallbackRule();
            }

            Instrument.ApplyDefaults();
            Equipment.ApplyDefaults();
            Other.ApplyDefaults();
        }

        private void Validate()
        {
            // 规则正则必须可编译；不可用时退回内置默认，避免插件启动即崩。
            Instrument.Regex = ValidateRegex(Instrument.Regex, InstrumentRule.DefaultRegex);
            Equipment.Regex = ValidateRegex(Equipment.Regex, EquipmentRule.DefaultRegex);
            Other.Regex = ValidateRegex(Other.Regex, FallbackRule.DefaultRegex);
        }

        private static string ValidateRegex(string pattern, string fallback)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(pattern))
                {
                    return fallback;
                }

                _ = new Regex(pattern, RegexOptions.CultureInvariant);
                return pattern;
            }
            catch
            {
                return fallback;
            }
        }
    }

    /// <summary>ISA 风格仪表位号规则：功能码-回路号。</summary>
    public sealed class InstrumentRule
    {
        public const string DefaultRegex = "^(?<func>[A-Z]{2,4})-(?<loop>[0-9]{3,6})(?<suffix>[A-Z]{0,2})$";

        public string Regex { get; set; }
        /// <summary>被测量首字母集合（ISA 第一字母）。</summary>
        public string FirstLetters { get; set; }
        /// <summary>功能字母集合（ISA 后续字母），func 至少要含其中一个。</summary>
        public string FunctionLetters { get; set; }
        public int LoopDigitsMin { get; set; }
        public int LoopDigitsMax { get; set; }

        public void ApplyDefaults()
        {
            if (string.IsNullOrWhiteSpace(Regex))
            {
                Regex = DefaultRegex;
            }

            if (string.IsNullOrWhiteSpace(FirstLetters))
            {
                FirstLetters = "ABCDEFGHIJKLMNOPQRSTUVWYZ";
            }

            if (string.IsNullOrWhiteSpace(FunctionLetters))
            {
                FunctionLetters = "ACEIKQRSTVYZ";
            }

            if (LoopDigitsMin <= 0)
            {
                LoopDigitsMin = 3;
            }

            if (LoopDigitsMax <= 0)
            {
                LoopDigitsMax = 6;
            }
        }
    }

    /// <summary>设备位号规则：前缀白名单-序号。</summary>
    public sealed class EquipmentRule
    {
        public const string DefaultRegex = "^(?<prefix>[A-Z]{1,3})-(?<number>[0-9]{2,4})(?<suffix>[A-Z]{0,2})$";

        public string Regex { get; set; }
        public string[] Prefixes { get; set; }
        public int NumberDigitsMin { get; set; }
        public int NumberDigitsMax { get; set; }

        public void ApplyDefaults()
        {
            if (string.IsNullOrWhiteSpace(Regex))
            {
                Regex = DefaultRegex;
            }

            if (Prefixes == null || Prefixes.Length == 0)
            {
                Prefixes = new[] { "TK", "GB", "V", "T", "R", "E", "P", "C", "K", "F", "M", "D", "B", "H", "X", "G", "S", "Z" };
            }

            if (NumberDigitsMin <= 0)
            {
                NumberDigitsMin = 2;
            }

            if (NumberDigitsMax <= 0)
            {
                NumberDigitsMax = 4;
            }
        }
    }

    /// <summary>兜底规则：形如 字母-数字 但未归入前述类别，仍然进索引，避免漏掉新格式位号。</summary>
    public sealed class FallbackRule
    {
        public const string DefaultRegex = "^(?<prefix>[A-Z]{1,4})-(?<number>[0-9]{2,6})(?<suffix>[A-Z]{0,2})$";

        public string Regex { get; set; }
        /// <summary>可空：JSON 里没写 = 开启；显式写 false 才关闭。</summary>
        public bool? Enable { get; set; }
        public int NumberDigitsMin { get; set; }
        public int NumberDigitsMax { get; set; }

        public bool IsEnabled
        {
            get { return !Enable.HasValue || Enable.Value; }
        }

        public void ApplyDefaults()
        {
            if (string.IsNullOrWhiteSpace(Regex))
            {
                Regex = DefaultRegex;
            }

            if (NumberDigitsMin <= 0)
            {
                NumberDigitsMin = 2;
            }

            if (NumberDigitsMax <= 0)
            {
                NumberDigitsMax = 6;
            }
        }
    }
}
