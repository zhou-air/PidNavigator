using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Geometry;
using AcadApp = Autodesk.AutoCAD.ApplicationServices.Application;
using PidNavigator.Cad.Navigation;
using PidNavigator.Cad.Scanning;
using PidNavigator.Core.Indexing;

namespace PidNavigator.AutoCAD.Ui
{
    /// <summary>
    /// 面板界面。刻意全部用 C# 代码构建，不用 XAML：
    /// 免除 BAML/pack URI 在 AutoCAD 宿主里的资源加载问题，也不依赖 XAML 编译链。
    /// 全文只有搜索框、类型筛选、表格、上一处/下一处、重新扫描，不做设置页。
    /// </summary>
    public sealed class PaletteControl : UserControl
    {
        private static readonly string[] KindNames = { "PIPE", "EQUIPMENT", "INSTRUMENT", "OTHER" };

        private readonly PaletteViewModel _viewModel;
        private readonly OccurrenceNavigator _navigator = new OccurrenceNavigator();
        private readonly TextBox _searchBox;
        private readonly DataGrid _grid;
        private readonly TextBlock _infoText;
        private readonly Button _previousButton;
        private readonly Button _nextButton;
        private readonly Dictionary<string, ToggleButton> _kindButtons =
            new Dictionary<string, ToggleButton>(StringComparer.Ordinal);

        /// <summary>导航段：当前选中位号在第几处。</summary>
        private string _navInfo = "双击位号即可定位";

        /// <summary>状态段：扫描结果 / 过期提示 / 错误。</summary>
        private string _statusInfo = string.Empty;

        private bool _loading;

        public PaletteControl(PaletteViewModel viewModel)
        {
            _viewModel = viewModel ?? new PaletteViewModel(null);

            FontSize = 12;
            Background = Brushes.Transparent;

            // 4 行：搜索框 / 类型筛选 / 表格(吃掉剩余高度) / 底部信息+按钮。
            // 底部刻意只留一行 —— 面板被拖窄时纵向空间本来就紧张，表格优先。
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // ---- 搜索框 ----
            _searchBox = new TextBox
            {
                Margin = new Thickness(6, 6, 6, 3),
                Padding = new Thickness(3),
                ToolTip = "输入位号片段即时过滤，无需回车（例：P-101）"
            };
            _searchBox.TextChanged += OnSearchTextChanged;
            Grid.SetRow(_searchBox, 0);
            root.Children.Add(_searchBox);

            // ---- 类型筛选 ----
            var kindPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(6, 0, 6, 3)
            };
            kindPanel.Children.Add(new TextBlock
            {
                Text = "类型：",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            });
            foreach (var kindName in KindNames)
            {
                var button = new ToggleButton
                {
                    Content = ShortName(kindName),
                    Margin = new Thickness(0, 0, 4, 0),
                    Padding = new Thickness(8, 2, 8, 2),
                    ToolTip = "不选任何类型 = 全部"
                };
                button.Checked += OnKindToggled;
                button.Unchecked += OnKindToggled;
                _kindButtons.Add(kindName, button);
                kindPanel.Children.Add(button);
            }

            Grid.SetRow(kindPanel, 1);
            root.Children.Add(kindPanel);

            // ---- 表格 ----
            _grid = new DataGrid
            {
                Margin = new Thickness(6, 3, 6, 3),
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                IsReadOnly = true,
                SelectionMode = DataGridSelectionMode.Single,
                SelectionUnit = DataGridSelectionUnit.FullRow,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                EnableRowVirtualization = true,
                EnableColumnVirtualization = true,
                MinWidth = 240
            };
            _grid.Columns.Add(new DataGridTextColumn
            {
                Header = "类型",
                Binding = new System.Windows.Data.Binding("KindName"),
                Width = new DataGridLength(88)
            });
            _grid.Columns.Add(new DataGridTextColumn
            {
                Header = "位号",
                Binding = new System.Windows.Data.Binding("Tag"),
                Width = new DataGridLength(1, DataGridLengthUnitType.Star)
            });
            _grid.Columns.Add(new DataGridTextColumn
            {
                Header = "次数",
                Binding = new System.Windows.Data.Binding("Count"),
                Width = new DataGridLength(52)
            });
            _grid.MouseDoubleClick += OnGridMouseDoubleClick;
            _grid.SelectionChanged += OnGridSelectionChanged;
            Grid.SetRow(_grid, 2);
            root.Children.Add(_grid);

            // ---- 底部一行：信息文字 + [← 上一处] [重扫] [下一处 →] ----
            // 原来是"导航行 + 状态行"两行，现在合成一行，省下的纵向空间全给表格。
            // 导航段和状态段拼进同一个 TextBlock，放不下就省略号截断（ToolTip 里有全文）。
            var bottom = new Grid { Margin = new Thickness(6, 0, 6, 6) };
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _infoText = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 6, 0),
                Opacity = 0.9
            };
            Grid.SetColumn(_infoText, 0);
            bottom.Children.Add(_infoText);

            var buttonPanel = new StackPanel { Orientation = Orientation.Horizontal };

            _previousButton = new Button
            {
                Content = "← 上一处",
                Margin = new Thickness(0, 0, 4, 0),
                Padding = new Thickness(5, 1, 5, 1),
                IsEnabled = false
            };
            _previousButton.Click += OnPreviousClick;
            buttonPanel.Children.Add(_previousButton);

            // 夹在上一处/下一处中间。文案压到两个字，横向空间留给左侧信息文字。
            var rescanButton = new Button
            {
                Content = "重扫",
                Margin = new Thickness(0, 0, 4, 0),
                Padding = new Thickness(5, 1, 5, 1),
                ToolTip = "重新扫描当前图纸并重建位号索引"
            };
            rescanButton.Click += OnRescanClick;
            buttonPanel.Children.Add(rescanButton);

            _nextButton = new Button
            {
                Content = "下一处 →",
                Padding = new Thickness(5, 1, 5, 1),
                IsEnabled = false
            };
            _nextButton.Click += OnNextClick;
            buttonPanel.Children.Add(_nextButton);

            Grid.SetColumn(buttonPanel, 1);
            bottom.Children.Add(buttonPanel);

            Grid.SetRow(bottom, 3);
            root.Children.Add(bottom);

            Content = root;
            UpdateStatus();
        }

        /// <summary>是否有可用索引。</summary>
        public bool HasIndex
        {
            get { return _viewModel.Index != null && _viewModel.Index.TagCount > 0; }
        }

        /// <summary>重新扫描当前图纸。扫描是只读的，但为了安全仍取文档锁。</summary>
        public void Rescan()
        {
            var document = AcadApp.DocumentManager.MdiActiveDocument;
            if (document == null)
            {
                SetStatusMessage("没有打开任何图纸。");
                return;
            }

            try
            {
                _loading = true;
                ScanResult result;
                using (document.LockDocument())
                {
                    result = DwgTagScanner.Scan(document, _viewModel.Options);
                }

                _viewModel.LoadIndex(result.Index, result.DurationMilliseconds);
                _navigator.Clear();
                _grid.ItemsSource = _viewModel.View;
                UpdateNavText(null);

                // 刷新后尽量保持原搜索词，用户改图后接着找同一位号。
                _viewModel.SetQuery(_searchBox.Text);
            }
            catch (Exception exception)
            {
                SetStatusMessage("扫描失败：" + exception.Message);
                return;
            }
            finally
            {
                _loading = false;
            }

            UpdateStatus();
        }

        /// <summary>图纸被修改时调用（只置标志位，不做增量索引）。</summary>
        public void MarkStale()
        {
            _viewModel.MarkStale();
            UpdateStatus();
        }

        public void FocusSearchBox()
        {
            _searchBox.Focus();
            _searchBox.SelectAll();
        }

        private static string ShortName(string kindName)
        {
            switch (kindName)
            {
                case "EQUIPMENT":
                    return "设备";
                case "INSTRUMENT":
                    return "仪表";
                case "OTHER":
                    return "其它";
                default:
                    return "管道";
            }
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            _viewModel.SetQuery(_searchBox.Text);
            UpdateStatus();
        }

        private void OnKindToggled(object sender, RoutedEventArgs e)
        {
            if (_loading)
            {
                return;
            }

            _viewModel.ClearKinds();
            foreach (var pair in _kindButtons)
            {
                if (pair.Value.IsChecked == true)
                {
                    _viewModel.ToggleKind(pair.Key, true);
                }
            }

            _viewModel.Refresh();
            UpdateStatus();
        }

        private void OnRescanClick(object sender, RoutedEventArgs e)
        {
            Rescan();
            ReturnFocusToAutoCad();
        }

        private void OnGridSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var row = _grid.SelectedItem as TagRow;
            if (row == null)
            {
                _navigator.Clear();
            }
            else
            {
                _navigator.Select(row.Record);
            }

            UpdateNavText(null);
        }

        private void OnGridMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var row = FindRow(e.OriginalSource as DependencyObject);
            if (row == null)
            {
                return;
            }

            var tagRow = row.Item as TagRow;
            if (tagRow == null)
            {
                return;
            }

            _grid.SelectedItem = tagRow;
            _navigator.Select(tagRow.Record);
            PanToCurrent();
        }

        private void OnPreviousClick(object sender, RoutedEventArgs e)
        {
            if (_navigator.MovePrevious())
            {
                PanToCurrent();
            }
        }

        private void OnNextClick(object sender, RoutedEventArgs e)
        {
            if (_navigator.MoveNext())
            {
                PanToCurrent();
            }
        }

        /// <summary>把当前 occurrence 平移到视口中心，缩放比例保持不变。</summary>
        private void PanToCurrent()
        {
            var occurrence = _navigator.CurrentOccurrence;
            if (occurrence == null)
            {
                return;
            }

            var document = AcadApp.DocumentManager.MdiActiveDocument;
            if (document == null)
            {
                return;
            }

            try
            {
                ViewPanService.PanTo(document, new Point3d(occurrence.X, occurrence.Y, occurrence.Z));
                UpdateNavText(occurrence);
            }
            catch (Exception exception)
            {
                SetStatusMessage("定位失败：" + exception.Message);
            }

            ReturnFocusToAutoCad();
        }

        private void UpdateNavText(TagOccurrence occurrence)
        {
            if (!_navigator.HasSelection)
            {
                _navInfo = "双击位号即可定位";
                _previousButton.IsEnabled = false;
                _nextButton.IsEnabled = false;
                RefreshInfoText();
                return;
            }

            _navInfo = _navigator.Describe();

            var enabled = _navigator.HasMultiple;
            _previousButton.IsEnabled = enabled;
            _nextButton.IsEnabled = enabled;

            if (occurrence != null)
            {
                _navInfo = _navigator.Describe() + "   (" + occurrence.EntityType + " · " + occurrence.Layer + ")";
            }

            RefreshInfoText();
        }

        private void UpdateStatus()
        {
            var visible = _viewModel.VisibleRowCount;
            var total = _viewModel.Index == null ? 0 : _viewModel.Index.TagCount;
            var text = _viewModel.StatusText();
            if (total > 0 && visible != total)
            {
                text = "显示 " + visible + " / " + total + " 个位号 ｜ " + text;
            }

            _statusInfo = text;
            RefreshInfoText();
        }

        /// <summary>用一条提示顶掉状态段（扫描失败 / 定位失败 / 没有图纸）。</summary>
        private void SetStatusMessage(string message)
        {
            _statusInfo = message;
            RefreshInfoText();
        }

        /// <summary>把导航段和状态段拼进底部唯一的那个 TextBlock。</summary>
        private void RefreshInfoText()
        {
            if (_navInfo.Length == 0)
            {
                _infoText.Text = _statusInfo;
            }
            else if (_statusInfo.Length == 0)
            {
                _infoText.Text = _navInfo;
            }
            else
            {
                _infoText.Text = _navInfo + " ｜ " + _statusInfo;
            }

            // 面板窄的时候文字会被省略号截断，全文挂到 ToolTip 上兜底。
            _infoText.ToolTip = _infoText.Text;
        }

        /// <summary>点完面板后把键盘焦点还给 AutoCAD 主窗口，用户可立刻敲 MOVE / DIST / PLINE。</summary>
        private void ReturnFocusToAutoCad()
        {
            try
            {
                var mainWindow = AcadApp.MainWindow;
                if (mainWindow != null)
                {
                    mainWindow.Focus();
                }
            }
            catch
            {
                // 焦点交还不成功也不影响功能：鼠标移出面板时 AutoCAD 会自己拿回焦点。
            }
        }

        private static DataGridRow FindRow(DependencyObject source)
        {
            while (source != null)
            {
                var row = source as DataGridRow;
                if (row != null)
                {
                    return row;
                }

                source = VisualTreeHelper.GetParent(source);
            }

            return null;
        }
    }
}
