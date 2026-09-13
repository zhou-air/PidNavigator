using PidNavigator.Core.Indexing;

namespace PidNavigator.Cad.Navigation
{
    /// <summary>
    /// 同位号"上一处 / 下一处"的循环状态机。
    /// 只维护"当前位号 + 第几处"，不碰 CAD，也不碰 UI。
    /// </summary>
    public sealed class OccurrenceNavigator
    {
        public TagRecord CurrentRecord { get; private set; }

        /// <summary>0 基序号。</summary>
        public int CurrentIndex { get; private set; }

        public int Count
        {
            get { return CurrentRecord == null ? 0 : CurrentRecord.Count; }
        }

        public bool HasSelection
        {
            get { return CurrentRecord != null && Count > 0; }
        }

        /// <summary>是否值得显示/启用上一处、下一处按钮。</summary>
        public bool HasMultiple
        {
            get { return Count > 1; }
        }

        public TagOccurrence CurrentOccurrence
        {
            get
            {
                if (!HasSelection)
                {
                    return null;
                }

                return CurrentRecord.Occurrences[CurrentIndex];
            }
        }

        /// <summary>形如 "3 / 6"；没有选中时返回空串。</summary>
        public string PositionLabel
        {
            get
            {
                if (!HasSelection)
                {
                    return string.Empty;
                }

                return (CurrentIndex + 1) + " / " + Count;
            }
        }

        /// <summary>选中一个位号，默认落在第 1 处。</summary>
        public void Select(TagRecord record)
        {
            CurrentRecord = record;
            CurrentIndex = 0;
        }

        public void Clear()
        {
            CurrentRecord = null;
            CurrentIndex = 0;
        }

        /// <summary>下一处，末尾回到第 1 处。</summary>
        public bool MoveNext()
        {
            if (!HasSelection)
            {
                return false;
            }

            CurrentIndex = (CurrentIndex + 1) % Count;
            return true;
        }

        /// <summary>上一处，第 1 处回到末尾。</summary>
        public bool MovePrevious()
        {
            if (!HasSelection)
            {
                return false;
            }

            CurrentIndex = (CurrentIndex - 1 + Count) % Count;
            return true;
        }

        /// <summary>当前定位标签，例如 "PGL-10605-80-L1PP  3 / 6"。</summary>
        public string Describe()
        {
            if (!HasSelection)
            {
                return string.Empty;
            }

            return CurrentRecord.Tag + "   " + PositionLabel;
        }
    }
}
