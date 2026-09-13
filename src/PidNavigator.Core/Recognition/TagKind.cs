namespace PidNavigator.Core.Recognition
{
    /// <summary>位号类别。</summary>
    public enum TagKind
    {
        /// <summary>管道号（复用 NavisCAD 已验证规则）。</summary>
        Pipe,

        /// <summary>设备位号。</summary>
        Equipment,

        /// <summary>仪表位号。</summary>
        Instrument,

        /// <summary>形似位号但未归入上述三类的文本。</summary>
        Other
    }

    public static class TagKindExtensions
    {
        /// <summary>界面上显示的类型名，同时用于 JSON 规则里的 Order 字段。</summary>
        public static string ToDisplayName(this TagKind kind)
        {
            switch (kind)
            {
                case TagKind.Pipe:
                    return "PIPE";
                case TagKind.Equipment:
                    return "EQUIPMENT";
                case TagKind.Instrument:
                    return "INSTRUMENT";
                default:
                    return "OTHER";
            }
        }

        public static bool TryParse(string value, out TagKind kind)
        {
            kind = TagKind.Other;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            switch (value.Trim().ToUpperInvariant())
            {
                case "PIPE":
                    kind = TagKind.Pipe;
                    return true;
                case "EQUIPMENT":
                case "EQUIP":
                    kind = TagKind.Equipment;
                    return true;
                case "INSTRUMENT":
                case "INST":
                    kind = TagKind.Instrument;
                    return true;
                case "OTHER":
                    kind = TagKind.Other;
                    return true;
                default:
                    return false;
            }
        }
    }
}
