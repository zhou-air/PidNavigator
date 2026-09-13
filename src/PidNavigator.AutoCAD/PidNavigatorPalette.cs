using System;
using System.Drawing;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;
using PidNavigator.AutoCAD.Ui;
using PidNavigator.Core.Config;

namespace PidNavigator.AutoCAD
{
    /// <summary>
    /// 非模态停靠面板。用派生 PaletteSet + 固定 Guid：
    /// 固定 Guid 让 AutoCAD 自动记住停靠位置、大小、可见状态，不需要自己持久化。
    ///
    /// 刻意不覆写 KeepFocus（默认 false）——这样用户点完面板、鼠标移回绘图区，
    /// 键盘焦点就回到 AutoCAD，可以立刻敲 MOVE / DIST / PLINE / COPY。
    /// </summary>
    public sealed class PidNavigatorPalette : PaletteSet
    {
        /// <summary>固定 Guid，作为 AutoCAD 记忆面板状态的主键。不要改。</summary>
        private static readonly Guid PaletteIdentifier = new Guid("8F1B2C4D-5A6E-4F70-9B21-3C8D5E7A4B91");

        private static PidNavigatorPalette _instance;
        private static PaletteControl _control;
        private static TagExtractionOptions _options;

        public PidNavigatorPalette()
            : base("P&ID Navigator", PaletteIdentifier)
        {
            Style = PaletteSetStyles.ShowAutoHideButton
                    | PaletteSetStyles.ShowCloseButton
                    | PaletteSetStyles.ShowPropertiesMenu
                    | PaletteSetStyles.Snappable;
            DockEnabled = DockSides.Left | DockSides.Right;

            // 没有显式设置 Size 时，AutoCAD 会拿 MinimumSize 当面板的初始尺寸。
            // 原来写 MinimumSize = 380x300，等于把面板一打开就顶在下限上：
            // 往下拖立刻被下限挡住，看起来就像"窗口完全不能调整大小"。
            // 下限只承担"防止被压扁"的兜底职责，给到刚好放得下内容的尺寸即可。
            // 300 宽 = 表格 MinWidth 240 + 左右 margin；220 高 ≈ 表头 + 2 行数据 + 上下控件。
            MinimumSize = new Size(300, 220);

            // 若 AutoCAD 已经从 profile 恢复了上次的尺寸，这里读到的就不是空的，保持不动。
            // 只有首次运行（或状态被清过）时才会命中，给一个比下限宽裕的初始浮动尺寸，
            // 这样"往下拖"立刻有空间可拖，而不是像之前那样一打开就顶死在下限上。
            if (Size.Width <= MinimumSize.Width && Size.Height <= MinimumSize.Height)
            {
                Size = new Size(420, 600);
            }

            _control = new PaletteControl(new PaletteViewModel(_options));
            AddVisual("位号导航", _control, true);
        }

        /// <summary>面板实例（可能是 null，调用方自行判断）。</summary>
        public static PidNavigatorPalette Instance
        {
            get { return _instance; }
        }

        public static bool IsVisible
        {
            get { return _instance != null && _instance.Visible; }
        }

        /// <summary>显示（或隐藏）面板。首次调用时才创建，避免 AutoCAD 启动阶段建 UI 的风险。</summary>
        public static void Toggle()
        {
            if (_instance == null)
            {
                _options = TagExtractionOptions.LoadDefault();
                _instance = new PidNavigatorPalette();
                _instance.Visible = true;
                _control.Rescan();
                return;
            }

            _instance.Visible = !_instance.Visible;
            if (_instance.Visible)
            {
                _control.Rescan();
            }
        }

        public static void Show()
        {
            if (!IsVisible)
            {
                Toggle();
            }
        }

        /// <summary>切换图纸后：面板开着就自动重扫一次，否则只标记索引过期。</summary>
        public static void OnDocumentActivated()
        {
            if (_instance == null || _control == null)
            {
                return;
            }

            if (_instance.Visible)
            {
                _control.Rescan();
            }
        }

        /// <summary>当前图纸被修改：只置标志位，不做增量索引。</summary>
        public static void OnDocumentModified()
        {
            if (_control != null)
            {
                _control.MarkStale();
            }
        }
    }

    /// <summary>插件命令入口。</summary>
    public sealed class PidNavigatorCommands
    {
        [CommandMethod("PIDNAV", CommandFlags.Session)]
        public void TogglePalette()
        {
            PidNavigatorPalette.Toggle();
        }
    }
}
