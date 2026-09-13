namespace PidNavigator.Core.Recognition
{
    /// <summary>
    /// 一次识别命中的结果。Tag 固定等于标准化后的整串文本
    /// （即"按完整整串聚合"，PGL-10605-80-L1PP 与 PGL-10605-100-L1PP 视为两个不同位号）。
    /// </summary>
    public sealed class TagMatch
    {
        public TagKind Kind { get; set; }
        public string Tag { get; set; }

        /// <summary>命中的规则 Id，便于排查是哪个识别器认领的。</summary>
        public string PatternId { get; set; }

        // 下面几项仅管道号会填（复用 NavisCAD 的命名捕获组），V0.1 界面不展示，留给后续版本用。
        public string Service { get; set; }
        public string Sequence { get; set; }
        public string Bore { get; set; }
        public string Spec { get; set; }
        public string Suffix { get; set; }
    }

    /// <summary>
    /// 位号识别器。实现类各自负责一类位号的判定，互不耦合。
    /// 以后要加/改某类规则，只动对应的实现类或 config\tag_rules.json。
    /// </summary>
    public interface ITagRecognizer
    {
        TagKind Kind { get; }

        /// <summary>规则名（写进 TagMatch.PatternId）。</summary>
        string Name { get; }

        /// <summary>输入必须是标准化之后的整串文本；整串锚定匹配。</summary>
        bool TryRecognize(string normalizedText, out TagMatch match);
    }
}
