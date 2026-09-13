using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Data;
using PidNavigator.Core.Config;
using PidNavigator.Core.Indexing;
using PidNavigator.Core.Recognition;

namespace PidNavigator.AutoCAD.Ui
{
    /// <summary>
    /// 面板的数据与过滤状态。只依赖 Core 的索引模型，不认识 AutoCAD，也不认识具体控件。
    /// 关键性能约定：扫描后只建一次 List&lt;TagRow&gt;，过滤靠 ICollectionView.Filter + Refresh()，
    /// 每敲一个字符绝不会重新遍历 DWG，也不会重建集合。
    /// </summary>
    public sealed class PaletteViewModel
    {
        private readonly List<TagRow> _rows = new List<TagRow>();
        private readonly HashSet<string> _activeKinds = new HashSet<string>(StringComparer.Ordinal);
        private string _query = string.Empty;

        public PaletteViewModel(TagExtractionOptions options)
        {
            Options = options ?? TagExtractionOptions.LoadDefault();
        }

        public TagExtractionOptions Options { get; private set; }

        public TagIndex Index { get; private set; }

        public ICollectionView View { get; private set; }

        /// <summary>当前生效的类型筛选；为空 = 不限类型。</summary>
        public ICollection<string> ActiveKinds
        {
            get { return _activeKinds; }
        }

        public string Query
        {
            get { return _query; }
        }

        public long LastScanMilliseconds { get; private set; }

        public DateTime? LastScanTime { get; private set; }

        /// <summary>图纸被改动过、索引可能过期（只是一个标志位，不做增量索引）。</summary>
        public bool IsStale { get; private set; }

        public int VisibleRowCount
        {
            get
            {
                if (View == null)
                {
                    return 0;
                }

                var count = 0;
                foreach (var item in View)
                {
                    count++;
                }

                return count;
            }
        }

        /// <summary>装入一次扫描结果：重建行集合与视图，然后重置过滤条件。</summary>
        public void LoadIndex(TagIndex index, long durationMilliseconds)
        {
            Index = index;
            LastScanMilliseconds = durationMilliseconds;
            LastScanTime = DateTime.Now;
            IsStale = false;

            _rows.Clear();
            if (index != null)
            {
                foreach (var record in index.Records)
                {
                    _rows.Add(new TagRow(record));
                }
            }

            // 默认排序：次数多的在前，次数相同按位号升序。
            _rows.Sort(TagRowFilter.CompareByCountThenTag);

            var view = new ListCollectionView(_rows);
            view.Filter = FilterPredicate;
            View = view;
            view.Refresh();
        }

        public void SetQuery(string query)
        {
            _query = query ?? string.Empty;
            Refresh();
        }

        public void ToggleKind(string kindName, bool active)
        {
            if (string.IsNullOrEmpty(kindName))
            {
                return;
            }

            if (active)
            {
                _activeKinds.Add(kindName);
            }
            else
            {
                _activeKinds.Remove(kindName);
            }
        }

        public void ClearKinds()
        {
            _activeKinds.Clear();
        }

        /// <summary>输入框每次变化只走这里，代价是一次内存遍历 + Refresh。</summary>
        public void Refresh()
        {
            if (View != null)
            {
                View.Refresh();
            }
        }

        public void MarkStale()
        {
            if (Index != null)
            {
                IsStale = true;
            }
        }

        public void Clear()
        {
            _rows.Clear();
            Index = null;
            IsStale = false;
            View = new ListCollectionView(_rows);
            View.Filter = FilterPredicate;
        }

        /// <summary>状态行文字：扫描规模 / 用时 / 时间 + 过期提示。</summary>
        public string StatusText()
        {
            if (Index == null)
            {
                return "未扫描。点「重新扫描」建立位号索引。";
            }

            var counts = Index.CountByKind();
            var text = string.Format(
                "{0} 个文本 → {1} 个位号 / {2} 处出现 ｜ 管道 {3} · 设备 {4} · 仪表 {5} · 其它 {6} ｜ 用时 {7} ms ｜ {8}",
                Index.ScannedTextCount,
                Index.TagCount,
                Index.OccurrenceCount,
                counts[TagKind.Pipe],
                counts[TagKind.Equipment],
                counts[TagKind.Instrument],
                counts[TagKind.Other],
                LastScanMilliseconds,
                LastScanTime.HasValue ? LastScanTime.Value.ToString("HH:mm:ss") : "-");

            if (IsStale)
            {
                text += " ｜ ⚠ 图纸已修改，建议重新扫描";
            }

            if (!Options.LoadedFromConfigFile)
            {
                text += " ｜ ⚠ 未读到 config，已用内置默认规则";
            }

            return text;
        }

        private bool FilterPredicate(object item)
        {
            var row = item as TagRow;
            if (row == null)
            {
                return false;
            }

            ISet<string> kinds = _activeKinds.Count == 0 ? null : _activeKinds;
            return TagRowFilter.Matches(row, _query, kinds);
        }
    }
}
