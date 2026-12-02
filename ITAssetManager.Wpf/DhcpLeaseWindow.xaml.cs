using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    public partial class DhcpLeaseWindow : Window
    {
        /// <summary>勾选的租约完整对象（供调用方构建 IP→DHCP 字典或执行指纹扫描）</summary>
        public List<DhcpLeaseItem> SelectedLeases { get; private set; } = new List<DhcpLeaseItem>();

        /// <summary>勾选的 IP 列表</summary>
        public List<string> SelectedIps => _items.Where(i => i.IsChecked).Select(i => i.IpAddress).ToList();

        private readonly ObservableCollection<DhcpLeaseItem> _items = new ObservableCollection<DhcpLeaseItem>();
        private ICollectionView _view = null!;

        public DhcpLeaseWindow()
        {
            InitializeComponent();
            dgLeases.ItemsSource = _items;
            _view = CollectionViewSource.GetDefaultView(_items);

            Loaded += DhcpLeaseWindow_Loaded;
        }

        private void DhcpLeaseWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // 自动检测默认 DHCP 目录（D:\ITAssetManager\DHCP）
            string defaultDir = @"D:\ITAssetManager\DHCP";
            if (Directory.Exists(defaultDir) && Directory.GetFiles(defaultDir, "*.txt").Length > 0)
            {
                LoadFromFolder(defaultDir);
            }
        }

        private void LoadFromFolder(string folderPath)
        {
            try
            {
                var list = DhcpService.LoadFromDirectory(folderPath);
                if (list.Count > 0)
                {
                    PopulateItems(list);
                    lblStatus.Text = $"✓ 已从目录【{folderPath}】成功加载 {list.Count} 条租约记录（涵盖所有网段）！";
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = "自动加载失败：" + ex.Message;
            }
        }

        private void PopulateItems(IEnumerable<DhcpLeaseItem> leases)
        {
            _items.Clear();
            foreach (var l in leases)
            {
                l.PropertyChanged += Item_PropertyChanged;
                _items.Add(l);
            }

            RefreshScopeFilter();
            UpdateStats();
        }

        private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(DhcpLeaseItem.IsChecked))
            {
                UpdateStats();
            }
        }

        private void RefreshScopeFilter()
        {
            var scopes = _items
                .Select(x => !string.IsNullOrEmpty(x.ScopeName) ? x.ScopeName : "默认")
                .Distinct()
                .OrderBy(x => x)
                .ToList();

            cmbScopeFilter.Items.Clear();
            cmbScopeFilter.Items.Add($"全部网段 ({_items.Count})");
            foreach (var sc in scopes)
            {
                int cnt = _items.Count(x => (x.ScopeName == sc) || (string.IsNullOrEmpty(x.ScopeName) && sc == "默认"));
                cmbScopeFilter.Items.Add($"{sc} ({cnt})");
            }
            cmbScopeFilter.SelectedIndex = 0;
        }

        private void UpdateStats()
        {
            int total = _items.Count;
            int checkedCount = _items.Count(x => x.IsChecked);
            int reservedCount = _items.Count(x => x.IsReserved);
            int dynamicCount = total - reservedCount;
            lblSelectionStats.Text = $"总计 {total} 条租约 · 已勾选 {checkedCount} 条 · 保留设备 {reservedCount} 台 · 动态租约 {dynamicCount} 台";
        }

        private static string GetDefaultDhcpDirectory()
        {
            string appDhcp = Path.Combine(AppContext.BaseDirectory, "DHCP");
            if (Directory.Exists(appDhcp)) return appDhcp;
            string localDhcp = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ITAssetManager", "DHCP");
            if (Directory.Exists(localDhcp)) return localDhcp;
            return AppContext.BaseDirectory;
        }

        // ==================== 1. 批量导入文件夹 ====================
        private void BtnLoadFolder_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog
            {
                Title = "选择包含 DHCP 导出文件 (txt/csv) 的文件夹",
                InitialDirectory = GetDefaultDhcpDirectory()
            };

            if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
            {
                LoadFromFolder(dlg.FolderName);
            }
        }

        // ==================== 2. 选择多个租约文件 ====================
        private void BtnLoadFiles_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog
            {
                Title = "选择一个或多个 DHCP 租约导出文件",
                Filter = "DHCP 导出文本/CSV (*.txt;*.csv;*.log)|*.txt;*.csv;*.log|所有文件 (*.*)|*.*",
                Multiselect = true,
                InitialDirectory = GetDefaultDhcpDirectory()
            };

            if (ofd.ShowDialog() == true && ofd.FileNames.Length > 0)
            {
                var list = new List<DhcpLeaseItem>();
                foreach (string file in ofd.FileNames)
                {
                    string scope = Path.GetFileNameWithoutExtension(file);
                    string content = DhcpService.ReadFileWithAutoEncoding(file);
                    var items = DhcpService.ParseTextLeases(content, scope);
                    list.AddRange(items);
                }

                var distinct = list.GroupBy(x => x.IpAddress, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
                PopulateItems(distinct);
                lblStatus.Text = $"✓ 已从选中的 {ofd.FileNames.Length} 个文件中合并加载 {distinct.Count} 条租约记录！";
            }
        }

        // ==================== 3. 直连获取 ====================
        private async void BtnFetch_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtServer.Text))
            {
                MessageBox.Show("请填写 Windows Server DHCP 服务器的 IP 或计算机名。\n\n提示：若您使用的是从控制台导出的文件，请直接点击左上方的「📁 批量导入文件夹」按钮。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnFetch.IsEnabled = false;
            lblStatus.Text = "正在直连 DHCP 服务器读取租约，请稍候…";
            try
            {
                (List<DhcpLeaseItem> leases, string? error) = await DhcpService.GetLeasesAsync(txtServer.Text, txtScope.Text);

                if (error != null)
                {
                    lblStatus.Text = error;
                    return;
                }

                if (leases.Count == 0)
                {
                    lblStatus.Text = "未查询到活跃租约（0 条）。";
                }
                else
                {
                    PopulateItems(leases);
                    lblStatus.Text = $"✓ 成功在线读取 {leases.Count} 条活跃租约！";
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("读取 DHCP 租约异常", ex);
                lblStatus.Text = "读取失败：" + ex.Message;
            }
            finally
            {
                btnFetch.IsEnabled = true;
            }
        }

        // ==================== 4. 粘贴文本 ====================
        private void BtnPasteImport_Click(object sender, RoutedEventArgs e)
        {
            Window pasteWin = new Window
            {
                Title = "粘贴或加载 DHCP 租约文本 / CSV",
                Width = 600,
                Height = 420,
                Background = (System.Windows.Media.Brush)FindResource("WindowBgBrush")
            };
            pasteWin.SetSafeOwner(this);

            Grid grid = new Grid { Margin = new Thickness(14) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            TextBlock tip = new TextBlock
            {
                Text = "支持直接粘贴 Windows DHCP 导出文本、路由器（华为/华三/爱快/OpenWrt）租约表或 CSV：",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
                Foreground = (System.Windows.Media.Brush)FindResource("TextBrush")
            };
            Grid.SetRow(tip, 0);

            TextBox txtContent = new TextBox
            {
                AcceptsReturn = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = new System.Windows.Media.FontFamily("Consolas, Segoe UI, Microsoft YaHei"),
                FontSize = 12,
                Padding = new Thickness(6),
                Background = (System.Windows.Media.Brush)FindResource("CardBrush"),
                BorderBrush = (System.Windows.Media.Brush)FindResource("BorderBrush"),
                Foreground = (System.Windows.Media.Brush)FindResource("TextBrush")
            };
            Grid.SetRow(txtContent, 1);

            StackPanel btm = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 10, 0, 0)
            };
            Grid.SetRow(btm, 2);

            Button btnLoadFile = new Button
            {
                Content = "加载文件",
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 10, 0),
                Style = (Style)FindResource("SecondaryButton")
            };
            btnLoadFile.Click += (_, _) =>
            {
                OpenFileDialog ofd = new OpenFileDialog { Filter = "文本/CSV 文件 (*.txt;*.csv;*.log)|*.txt;*.csv;*.log|所有文件 (*.*)|*.*" };
                if (ofd.ShowDialog() == true)
                {
                    try { txtContent.Text = DhcpService.ReadFileWithAutoEncoding(ofd.FileName); }
                    catch (Exception ex) { MessageBox.Show("读取文件失败：" + ex.Message); }
                }
            };

            Button btnConfirm = new Button
            {
                Content = "解析并导入",
                Padding = new Thickness(14, 5, 14, 5),
                Margin = new Thickness(0, 0, 8, 0),
                Style = (Style)FindResource("PrimaryButton")
            };
            btnConfirm.Click += (_, _) =>
            {
                List<DhcpLeaseItem> parsed = DhcpService.ParseTextLeases(txtContent.Text, "自定义文本");
                if (parsed.Count == 0)
                {
                    MessageBox.Show("未从输入文本中识别出有效的 IP 地址与租约记录！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                PopulateItems(parsed);
                lblStatus.Text = $"✓ 已成功从文本解析 {parsed.Count} 条租约记录！";
                pasteWin.Close();
            };

            Button btnClose = new Button
            {
                Content = "取消",
                Padding = new Thickness(10, 5, 10, 5),
                Style = (Style)FindResource("SecondaryButton")
            };
            btnClose.Click += (_, _) => pasteWin.Close();

            btm.Children.Add(btnLoadFile);
            btm.Children.Add(btnConfirm);
            btm.Children.Add(btnClose);

            grid.Children.Add(tip);
            grid.Children.Add(txtContent);
            grid.Children.Add(btm);

            pasteWin.Content = grid;
            pasteWin.ShowDialogCentered(this);
        }

        // ==================== 5. 过滤与筛选 ====================
        private void CmbScopeFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplyFilter();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            if (_view == null) return;

            string selectedScope = "";
            if (cmbScopeFilter.SelectedItem is string scStr && !scStr.StartsWith("全部网段"))
            {
                int paren = scStr.IndexOf(" (");
                selectedScope = paren > 0 ? scStr.Substring(0, paren).Trim() : scStr.Trim();
            }

            string q = txtSearch.Text.Trim().ToLowerInvariant();

            _view.Filter = o =>
            {
                if (o is not DhcpLeaseItem it) return false;

                if (!string.IsNullOrEmpty(selectedScope))
                {
                    if (selectedScope == "默认" && !string.IsNullOrEmpty(it.ScopeName)) return false;
                    if (selectedScope != "默认" && it.ScopeName != selectedScope) return false;
                }

                if (!string.IsNullOrEmpty(q))
                {
                    bool match = it.IpAddress.ToLowerInvariant().Contains(q)
                              || it.HostName.ToLowerInvariant().Contains(q)
                              || it.MacAddress.ToLowerInvariant().Contains(q)
                              || it.ScopeName.ToLowerInvariant().Contains(q);
                    if (!match) return false;
                }

                return true;
            };
        }

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            var visibleItems = _view.Cast<DhcpLeaseItem>().ToList();
            bool allChecked = visibleItems.All(i => i.IsChecked);
            foreach (DhcpLeaseItem item in visibleItems)
                item.IsChecked = !allChecked;
            UpdateStats();
        }

        private void BtnSelectDynamic_Click(object sender, RoutedEventArgs e)
        {
            foreach (DhcpLeaseItem item in _view.Cast<DhcpLeaseItem>())
                item.IsChecked = !item.IsReserved;
            UpdateStats();
        }

        private void BtnSelectReserved_Click(object sender, RoutedEventArgs e)
        {
            foreach (DhcpLeaseItem item in _view.Cast<DhcpLeaseItem>())
                item.IsChecked = item.IsReserved;
            UpdateStats();
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            SelectedLeases = _items.Where(i => i.IsChecked).ToList();
            if (SelectedLeases.Count == 0)
            {
                MessageBox.Show("请至少勾选一条租约记录！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}