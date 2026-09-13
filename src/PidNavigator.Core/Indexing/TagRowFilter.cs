using System;
using System.Collections.Generic;

namespace PidNavigator.Core.Indexing
{
    /// <summary>
    /// 搜索 + 类型筛选谓词。刻意做成纯函数，UI 只负责在每次输入时调用它，
    /// 绝不因此去遍历 DWG。
    /// </summary>
    public static class TagRowFilter
    {
        /// <summary>
        /// 判断一行是否命中。
        /// query 为 null/空 = 不限；kinds 为 null/空 = 不限类型。
        /// </summary>
        public static bool Matches(TagRow row, string query, ISet<string> kindNames)
        {
            if (row == null)
            {
                return false;
            }

            if (kindNames != null && kindNames.Count > 0 && !kindNames.Contains(row.KindName))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(query))
            {
                return true;
            }

            var needle = query.Trim().ToUpperInvariant();
            return row.SearchKey.IndexOf(needle, StringComparison.Ordinal) >= 0;
        }

        /// <summary>默认排序：次数多的在前，次数相同按位号升序。</summary>
        public static int CompareByCountThenTag(TagRow left, TagRow right)
        {
            var compare = right.Count.CompareTo(left.Count);
            if (compare != 0)
            {
                return compare;
            }

            return string.Compare(left.Tag, right.Tag, StringComparison.Ordinal);
        }
    }
}
