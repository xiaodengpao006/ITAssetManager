using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Data;
using ClosedXML.Excel;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 资产自动收集（迁移自 FormAssetDiscovery）：
    /// WMI 远程采集（并发 4、可取消）→ 与台账比对 → 勾选导入台账 / 导出 CSV/Excel / 查看软件清单。
    /// 同时集成局域网外设快扫（ARP / SNMP / Web 指纹），实现终端与网络设备统一快速发现。
    /// </summary>
    public partial class AssetDiscoveryWindow : Window, IWorkbenchLifecycle
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly SoftwareRepository _softwareRepository = new();
        private readonly ObservableCollection<MachineDiscoveryResult> _results = new();
        private readonly object _resultsLock = new();
        /// <summary>DHCP 租约兜底字典：IP -> 租约信息。采集时若 WMI 取不到 MAC/主机名，回退填充，确保入库 MAC 非空。</summary>
        private Dictionary<string, DhcpLeaseItem> _dhcpByIp = new Dictionary<string, DhcpLeaseItem>(StringComparer.OrdinalIgnoreCase);
        private CancellationTokenSource? _cts;
        private CancellationTokenSource? _scanCts; // 局域网扫描取消令牌
        private CancellationTokenSource? _preCheckCts; // 连通性预检取消令牌

        // P2-B2 并发与模式（设置持久化，LoadSettings 时从 UI 同步）
        private int _maxConcurrency = 4;
        private string _collectMode = AssetDiscoveryService.CollectModeStandard;
        private int _consecutiveAccessDenied = 0; // 全球IT经理级密码防锁熔断计数器
        private int _circuitBreakerTripped = 0;   // 单次扫描仅弹一次熔断告警窗（防并发多弹窗）

        // 顶部配置看板折叠状态
        private bool _configExpanded = true;

        // 交互式过滤状态（状态徽章过滤 + 即时关键词检索）
        private string _activeBadgeFilter = string.Empty;
        private string _quickSearchKeyword = string.Empty;

        // 凭据模板：占位项 + 用户保存的模板（选择即自动填充 域/账号/密码）
        private readonly CredentialTemplate _placeholderTemplate = new() { Name = "（选择凭据模板…）" };
        private readonly List<CredentialTemplate> _credTemplates = new();
        private bool _applyingTemplate;

        public AssetDiscoveryWindow() : this(null)
        {
        }

        public AssetDiscoveryWindow(string? initialMode)
        {
            InitializeComponent();
            BindingOperations.EnableCollectionSynchronization(_results, _resultsLock);
            dgvResults.ItemsSource = _results;
            RestoreWindowGeometry();
        }

        /// <summary>线程安全获取当前采集结果的快照副本，采用按索引安全拷贝法，杜绝任何迭代器版本号冲突（彻底免疫 Collection was modified）</summary>
        private List<MachineDiscoveryResult> GetResultsSnapshot()
        {
            lock (_resultsLock)
            {
                int count = _results.Count;
                var list = new List<MachineDiscoveryResult>(count);
                for (int i = 0; i < count; i++)
                {
                    if (i < _results.Count)
                    {
                        list.Add(_results[i]);
                    }
                }
                return list;
            }
        }

        /// <summary>还原上次保存的窗口大小与位置（无记录或已不在屏幕内时保持默认居中）</summary>
        private void RestoreWindowGeometry()
        {
            DiscoverySettings s = DiscoverySettingsStore.Load();
            if (s.WindowWidth is double w && w >= 800 && s.WindowHeight is double h && h >= 500)
            {
                Width = w;
                Height = h;
            }
            if (s.WindowLeft is double l && s.WindowTop is double t && IsOnScreen(l, t, Width, Height))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = l;
                Top = t;
            }
        }

        /// <summary>窗口至少要有 40px 与某个显示器可视区相交，避免拔掉外接屏后窗口“消失”</summary>
        private static bool IsOnScreen(double left, double top, double width, double height)
        {
            double vLeft = SystemParameters.VirtualScreenLeft;
            double vTop = SystemParameters.VirtualScreenTop;
            double vRight = vLeft + SystemParameters.VirtualScreenWidth;
            double vBottom = vTop + SystemParameters.VirtualScreenHeight;
            double r = left + width, b = top + height;
            return left < vRight - 40 && r > vLeft + 40 && top < vBottom - 40 && b > vTop + 40;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // 恢复上次保存的结果表格列布局（列宽/列序/冻结列）
                GridLayoutStore.Apply(GridLayoutStore.DiscoveryResultsGrid, dgvResults);

                DiscoverySettings settings = DiscoverySettingsStore.Load();
                LoadSettings(settings);

                // 后台枚举网卡与本地 DHCP 租约目录，避免阻塞 UI 首屏加载
                if (string.IsNullOrWhiteSpace(txtExtraSubnets.Text))
                {
                    var localNetworks = await Task.Run(LanScanner.GetLocalNetworks);
                    var localCidrs = localNetworks.Select(n => ToCidr(n.Ip, n.Prefix)).Distinct().ToList();
                    if (localCidrs.Count > 0 && string.IsNullOrWhiteSpace(txtExtraSubnets.Text))
                    {
                        txtExtraSubnets.Text = string.Join(",", localCidrs);
                    }
                }

                LoadCredentialTemplates(settings);
                _ = Task.Run(TryAutoLoadLocalDhcpLeases);
                UpdateStatBadges();
                EnsureLocalHostInList();
                if (!await _assetRepository.EnsureSoftwareTableAsync())
                {
                    MessageBox.Show("软件清单表不可用。", "警告", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetDiscoveryWindow.Window_Loaded", ex);
                AppendLog($"[初始化异常] {ex.Message}");
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            CleanupDiscoveryLifecycle();
        }

        private static void CancelAndDisposeCts(ref CancellationTokenSource? slot)
        {
            var cts = Interlocked.Exchange(ref slot, null);
            if (cts == null) return;
            try { cts.Cancel(); } catch (ObjectDisposedException) { }
            try { cts.Dispose(); } catch (ObjectDisposedException) { }
        }

        private void CleanupDiscoveryLifecycle()
        {
            ClosePopups();
            CancelAndDisposeCts(ref _cts);
            CancelAndDisposeCts(ref _scanCts);
            CancelAndDisposeCts(ref _preCheckCts);
            // 保存结果表格列布局（列宽/列序/冻结列）
            GridLayoutStore.Save(GridLayoutStore.DiscoveryResultsGrid, dgvResults);
            SaveSettings();
        }

        public void OnActivated() { }

        public void OnDeactivated()
        {
            ClosePopups();
            SaveSettings();
        }

        public void DisposeWorkbench()
        {
            CleanupDiscoveryLifecycle();
        }

        // ==================== 凭据与设置 ====================

        /// <summary>构建采集凭据：支持 Windows LAPS 动态免密与 SSH/WinRM/WMI 多协议自适应</summary>
        private DiscoveryCredentials BuildCredentials()
        {
            bool useCurrent = rbCurrentUser.IsChecked == true;
            bool useLaps = !useCurrent && chkUseLaps?.IsChecked == true;
            (string domain, string username) = useCurrent ? (string.Empty, string.Empty) : AssetDiscoveryService.SplitAccount(txtAccount.Text);
            string protocol = "Auto";
            if (cmbProtocol?.SelectedItem is ComboBoxItem cbi && cbi.Content != null)
            {
                string text = cbi.Content.ToString() ?? string.Empty;
                if (text.Contains("WinRM")) protocol = "WinRM";
                else if (text.Contains("WMI")) protocol = "WMI";
                else if (text.Contains("SSH")) protocol = "SSH";
                else protocol = "Auto";
            }

            return new DiscoveryCredentials
            {
                UseCurrentUser = useCurrent,
                Domain = domain,
                Username = username,
                // 当前用户模式或 LAPS 模式下绝不携带密码框残留文本
                Password = (useCurrent || useLaps) ? string.Empty : txtPassword.Password,
                UseLaps = useLaps,
                LapsAccount = string.IsNullOrWhiteSpace(username) ? "Administrator" : username,
                ProtocolMode = protocol
            };
        }

        private void LoadSettings(DiscoverySettings settings)
        {
            txtSite.Text = settings.Site;
            rbCurrentUser.IsChecked = settings.UseCurrentUser;
            rbSpecified.IsChecked = !settings.UseCurrentUser;
            txtAccount.Text = AssetDiscoveryService.CombineAccount(settings.Domain, settings.Username);
            txtPassword.Clear();
            if (!string.IsNullOrWhiteSpace(settings.ExtraSubnets))
            {
                txtExtraSubnets.Text = settings.ExtraSubnets;
            }

            // P2-B2：采集模式与并发（非法值回退默认；ComboBoxItem 按 Content 匹配）
            _collectMode = AssetDiscoveryService.CollectModes.Contains(settings.CollectMode)
                ? settings.CollectMode
                : AssetDiscoveryService.CollectModeStandard;
            SelectComboByContent(cmbMode, _collectMode);

            _maxConcurrency = Math.Clamp(settings.Concurrency, 1, 32);
            SelectComboByContent(cmbConcurrency, _maxConcurrency.ToString());

            // ARP 补充缓存残留过滤开关
            chkArpOnlineOnly.IsChecked = settings.ArpOnlineOnly;

            // 企业级安全巡检策略与核心网关配置
            if (!string.IsNullOrWhiteSpace(settings.ScanProfile) && cmbScanProfile != null)
            {
                string pText = settings.ScanProfile switch
                {
                    "Aggressive" => "极速抢修",
                    "Stealth" => "安全巡检",
                    "PassiveOnly" => "被动嗅探",
                    _ => "标准模式"
                };
                SelectComboByContent(cmbScanProfile, pText);
            }
            if (txtCoreSwitchIp != null)
            {
                txtCoreSwitchIp.Text = settings.CoreSwitchIp ?? string.Empty;
            }

            // P3-1 自定义采集项勾选状态（仅自定义模式生效）
            chkItemSoftware.IsChecked = settings.CustomSoftware;
            chkItemAntivirus.IsChecked = settings.CustomAntivirus;
            chkItemMonitor.IsChecked = settings.CustomMonitor;
            chkItemBattery.IsChecked = settings.CustomBattery;

            UpdateCredentialState();
            UpdateItemCheckboxVisibility();
        }

        /// <summary>加载凭据模板下拉（占位项 + 已保存模板）；选择后自动填充 域/账号/密码</summary>
        private void LoadCredentialTemplates(DiscoverySettings settings)
        {
            _credTemplates.Clear();
            _credTemplates.Add(_placeholderTemplate);
            _credTemplates.AddRange(settings.CredentialTemplates ?? new List<CredentialTemplate>());
            _applyingTemplate = true;
            try
            {
                cmbCredTemplate.ItemsSource = null;
                cmbCredTemplate.ItemsSource = _credTemplates;
                cmbCredTemplate.DisplayMemberPath = "Name";
                cmbCredTemplate.SelectedIndex = 0;
            }
            finally { _applyingTemplate = false; }
        }

        private void CmbCredTemplate_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (_applyingTemplate || cmbCredTemplate.SelectedItem is not CredentialTemplate t || ReferenceEquals(t, _placeholderTemplate))
            {
                return;
            }

            _applyingTemplate = true;
            try
            {
                rbSpecified.IsChecked = true;
                txtAccount.Text = AssetDiscoveryService.CombineAccount(t.Domain, t.Username);
                txtPassword.Password = t.Password;
                UpdateCredentialState();
                AppendLog($"已应用凭据模板：{t.Name}");
            }
            finally { _applyingTemplate = false; }
        }

        /// <summary>把当前 域/账号/密码 保存为凭据模板（持久化到设置 JSON）</summary>
        private void BtnSaveTemplate_Click(object sender, RoutedEventArgs e)
        {
            if (rbCurrentUser.IsChecked == true)
            {
                MessageBox.Show("当前为「当前用户」凭据，无需保存模板；如需保存请先切换到「指定账号」。",
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (string.IsNullOrWhiteSpace(txtAccount.Text))
            {
                MessageBox.Show("请先填写 账号（如 DOMAIN\\admin）与密码后再保存为模板。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            string? name = InputDialog.Show(this, "模板名称（如：域管凭据 / LAPS 本地管理员 / 访客网段）");
            if (name == null) return;

            (string tplDomain, string tplUser) = AssetDiscoveryService.SplitAccount(txtAccount.Text);
            CredentialTemplate t = new CredentialTemplate
            {
                Name = name,
                Domain = tplDomain,
                Username = tplUser,
                Password = txtPassword.Password
            };
            _credTemplates.RemoveAll(x => !ReferenceEquals(x, _placeholderTemplate) &&
                                          string.Equals(x.Name, name, StringComparison.Ordinal));
            _credTemplates.Add(t);
            _applyingTemplate = true;
            try
            {
                cmbCredTemplate.ItemsSource = null;
                cmbCredTemplate.ItemsSource = _credTemplates;
                cmbCredTemplate.DisplayMemberPath = "Name";
                cmbCredTemplate.SelectedItem = t;
            }
            finally { _applyingTemplate = false; }
            SaveSettings();
            AppendLog($"凭据模板已保存：{name}（下次启动仍可用）");
        }

        private static string MinutesToLabel(int minutes) => minutes switch
        {
            60 => "1 小时",
            180 => "3 小时",
            360 => "6 小时",
            720 => "12 小时",
            1440 => "每天",
            _ => "30 分钟"
        };

        private static int LabelToMinutes(string label) => label switch
        {
            "1 小时" => 60,
            "3 小时" => 180,
            "6 小时" => 360,
            "12 小时" => 720,
            "每天" => 1440,
            _ => 30
        };

        private static void SelectComboByContent(ComboBox combo, string content)
        {
            foreach (object item in combo.Items)
            {
                if (item is ComboBoxItem cbi && string.Equals(cbi.Content?.ToString(), content, StringComparison.Ordinal))
                {
                    combo.SelectedItem = cbi;
                    return;
                }
            }
        }

        private static string ComboText(ComboBox combo)
            => (combo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? string.Empty;

        private void SaveSettings()
        {
            (string savedDomain, string savedUser) = AssetDiscoveryService.SplitAccount(txtAccount.Text);
            // SPA 嵌入模式下 Window 本身未 Show()，Left/Top 为 double.NaN 会导致 System.Text.Json 序列化抛异常，
            // 仅当独立窗口真实显示且坐标有限时更新几何信息，否则沿用上次持久化的几何尺寸。
            DiscoverySettings prev = DiscoverySettingsStore.Load();
            double? winLeft = prev.WindowLeft;
            double? winTop = prev.WindowTop;
            double? winWidth = prev.WindowWidth;
            double? winHeight = prev.WindowHeight;
            if (IsVisible)
            {
                (double l, double t, double w, double h) = WindowState == WindowState.Maximized
                    ? (RestoreBounds.Left, RestoreBounds.Top, RestoreBounds.Width, RestoreBounds.Height)
                    : (Left, Top, ActualWidth, ActualHeight);
                if (double.IsFinite(l) && double.IsFinite(t) && double.IsFinite(w) && double.IsFinite(h) && w >= 800 && h >= 500)
                {
                    winLeft = l;
                    winTop = t;
                    winWidth = w;
                    winHeight = h;
                }
            }
            DiscoverySettingsStore.Save(new DiscoverySettings
            {
                WindowLeft = winLeft,
                WindowTop = winTop,
                WindowWidth = winWidth,
                WindowHeight = winHeight,

                Site = txtSite.Text.Trim(),
                UseCurrentUser = rbCurrentUser.IsChecked == true,
                Domain = savedDomain,
                Username = savedUser,
                ExtraSubnets = txtExtraSubnets.Text.Trim(),
                ScanProfile = ComboText(cmbScanProfile) switch
                {
                    "极速抢修" => "Aggressive",
                    "安全巡检" => "Stealth",
                    "被动嗅探" => "PassiveOnly",
                    _ => "Standard"
                },
                CoreSwitchIp = txtCoreSwitchIp?.Text.Trim() ?? string.Empty,
                CollectMode = ComboText(cmbMode) is { Length: > 0 } mode ? mode : AssetDiscoveryService.CollectModeStandard,
                Concurrency = int.TryParse(ComboText(cmbConcurrency), out int c) ? Math.Clamp(c, 1, 32) : 4,
                CustomSoftware = chkItemSoftware.IsChecked == true,
                CustomAntivirus = chkItemAntivirus.IsChecked == true,
                CustomMonitor = chkItemMonitor.IsChecked == true,
                CustomBattery = chkItemBattery.IsChecked == true,
                PatrolIntervalMinutes = 60,
                ArpOnlineOnly = chkArpOnlineOnly.IsChecked != false,
                CredentialTemplates = _credTemplates.Where(t => !ReferenceEquals(t, _placeholderTemplate)).ToList()
            });
        }

        // ==================== 顶部配置看板折叠/展开 ====================

        private void BtnToggleConfig_Click(object sender, RoutedEventArgs e)
        {
            _configExpanded = !_configExpanded;
            ApplyConfigPanelVisibility();
        }

        private void ApplyConfigPanelVisibility()
        {
            if (_configExpanded)
            {
                pnlConfigExpanded.Visibility = Visibility.Visible;
                pnlConfigCollapsed.Visibility = Visibility.Collapsed;
            }
            else
            {
                pnlConfigExpanded.Visibility = Visibility.Collapsed;
                pnlConfigCollapsed.Visibility = Visibility.Visible;
                UpdateConfigSummary();
            }
        }

        private void UpdateConfigSummary()
        {
            int count = Hosts().Count;
            string cred = rbCurrentUser.IsChecked == true
                ? "当前用户凭据"
                : (string.IsNullOrWhiteSpace(txtAccount.Text) ? "未指定账号" : txtAccount.Text.Trim());
            string mode = _collectMode;
            int concurrency = _maxConcurrency;
            lblConfigSummary.Text = $"目标：{count} 台 ｜ 凭据：{cred} ｜ 模式：{mode} ｜ 并发：{concurrency}（点击「修改配置」随时调整）";
        }

        // ==================== 交互式分面徽章过滤与即时搜索 ====================

        private void Badge_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border border && border.Tag is string tag)
            {
                // 再次点击相同标签则清空，切回全量
                if (_activeBadgeFilter == tag && !string.IsNullOrEmpty(tag))
                {
                    _activeBadgeFilter = string.Empty;
                }
                else
                {
                    _activeBadgeFilter = tag;
                }
                ApplyFilter();
            }
        }

        private void TxtQuickSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            _quickSearchKeyword = txtQuickSearch.Text.Trim();
            ApplyFilter();
        }

        private void BtnResetSearch_Click(object sender, RoutedEventArgs e)
        {
            txtQuickSearch.Clear();
            _quickSearchKeyword = string.Empty;
            _activeBadgeFilter = string.Empty;
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            UpdateBadgeHighlight();
            var view = CollectionViewSource.GetDefaultView(_results);
            if (view == null) return;

            // 安全防御：若当前正在处理 AddNew 或 EditItem 事务，先提交或取消事务，避免触发 InvalidOperationException
            if (view is IEditableCollectionView editableView)
            {
                if (editableView.IsAddingNew)
                {
                    try { editableView.CommitNew(); }
                    catch { try { editableView.CancelNew(); } catch { } }
                }
                if (editableView.IsEditingItem)
                {
                    try { editableView.CommitEdit(); }
                    catch { try { editableView.CancelEdit(); } catch { } }
                }
            }

            try
            {
                if (string.IsNullOrEmpty(_activeBadgeFilter) && string.IsNullOrWhiteSpace(_quickSearchKeyword))
                {
                    view.Filter = null;
                    return;
                }

                view.Filter = obj =>
                {
                    if (obj is not MachineDiscoveryResult item) return false;

                    // 1. 状态分类过滤
                    if (!string.IsNullOrEmpty(_activeBadgeFilter))
                    {
                        switch (_activeBadgeFilter)
                        {
                            case "成功":
                                if (item.StatusText != "成功" && item.StatusText != "在线") return false;
                                break;
                            case "离线":
                                if (item.StatusText != "离线" && item.FailureCategory != "离线/网络") return false;
                                break;
                            case "RPC不可达":
                                if (item.FailureCategory != "RPC不可达") return false;
                                break;
                            case "权限不足":
                                if (item.FailureCategory != "权限不足") return false;
                                break;
                            case "超时":
                                if (item.FailureCategory != "超时") return false;
                                break;
                            case "其他":
                                if (item.FailureCategory != "其他") return false;
                                break;
                            case "硬件变更":
                                if (!item.HasHardwareChange) return false;
                                break;
                        }
                    }

                    // 2. 关键词即时匹配
                    if (!string.IsNullOrWhiteSpace(_quickSearchKeyword))
                    {
                        string kw = _quickSearchKeyword;
                        bool match = (item.Host?.Contains(kw, StringComparison.OrdinalIgnoreCase) == true)
                            || (item.SwNo?.Contains(kw, StringComparison.OrdinalIgnoreCase) == true)
                            || (item.HostName?.Contains(kw, StringComparison.OrdinalIgnoreCase) == true)
                            || (item.IPAddress?.Contains(kw, StringComparison.OrdinalIgnoreCase) == true)
                            || (item.HostSN?.Contains(kw, StringComparison.OrdinalIgnoreCase) == true)
                            || (item.OwnerName?.Contains(kw, StringComparison.OrdinalIgnoreCase) == true)
                            || (item.AdLoginDisplay?.Contains(kw, StringComparison.OrdinalIgnoreCase) == true)
                            || (item.OS?.Contains(kw, StringComparison.OrdinalIgnoreCase) == true)
                            || (item.Brand?.Contains(kw, StringComparison.OrdinalIgnoreCase) == true)
                            || (item.Model?.Contains(kw, StringComparison.OrdinalIgnoreCase) == true)
                            || (item.HardwareChange?.Contains(kw, StringComparison.OrdinalIgnoreCase) == true);
                        if (!match) return false;
                    }

                    return true;
                };
            }
            catch (InvalidOperationException)
            {
                // 防御式捕获并发流式上屏或编辑中的偶发事务冲突
            }
        }

        private void UpdateBadgeHighlight()
        {
            var badges = new (Border? Bd, string Tag)[]
            {
                (bdBadgeTotal, ""),
                (bdBadgeOk, "成功"),
                (bdBadgeRpc, "RPC不可达"),
                (bdBadgeDenied, "权限不足"),
                (bdBadgeTimeout, "超时"),
                (bdBadgeOther, "其他"),
                (bdOfflineBadge, "离线"),
                (bdBadgeDiff, "硬件变更")
            };

            foreach (var (bd, tag) in badges)
            {
                if (bd == null) continue;
                bool active = (_activeBadgeFilter == tag);
                if (active)
                {
                    bd.BorderThickness = new Thickness(2);
                    bd.BorderBrush = (Brush)FindResource("BrushPrimary");
                }
                else
                {
                    bd.BorderThickness = new Thickness(0);
                    bd.BorderBrush = null;
                }
            }

            btnResetSearch.Visibility = (string.IsNullOrEmpty(_activeBadgeFilter) && string.IsNullOrWhiteSpace(_quickSearchKeyword))
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        // ==================== 工具栏下拉菜单 ====================

        private void BtnHostSources_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            popHostSources.IsOpen = !popHostSources.IsOpen;
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            popExport.IsOpen = !popExport.IsOpen;
        }

        private void BtnStatsHistory_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            popStatsHistory.IsOpen = !popStatsHistory.IsOpen;
        }

        /// <summary>关闭全部下拉菜单（点菜单项执行操作前调用，避免弹层残留）</summary>
        private void ClosePopups()
        {
            popHostSources.IsOpen = false;
            popExport.IsOpen = false;
            popStatsHistory.IsOpen = false;
        }

        private void CmbMode_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            _collectMode = ComboText(cmbMode) is { Length: > 0 } mode ? mode : AssetDiscoveryService.CollectModeStandard;
            // XAML 加载期间（InitializeComponent）SelectedIndex 会提前触发一次 SelectionChanged，
            // 此时 chkItemSoftware 等命名元素尚未赋值，直接更新可见性会 NullReferenceException；
            // 元素就绪后即可响应模式切换联动勾选框可见性。
            if (chkItemSoftware != null) UpdateItemCheckboxVisibility();
        }

        /// <summary>自定义模式下显示可选慢项勾选；预设模式隐藏（由 CollectOptions.FromMode 决定）</summary>
        private void UpdateItemCheckboxVisibility()
        {
            bool custom = _collectMode == AssetDiscoveryService.CollectModeCustom;
            lblCustomItems.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            chkItemSoftware.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            chkItemAntivirus.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            chkItemMonitor.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            chkItemBattery.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>
        /// 构建本次采集的采集项选项：预设模式由 FromMode 生成；自定义模式用勾选框覆盖。
        /// 核心硬件始终采集（见 CollectOptions 注释）。
        /// </summary>
        private CollectOptions BuildCollectOptions()
        {
            CollectOptions o = CollectOptions.FromMode(_collectMode);
            if (_collectMode == AssetDiscoveryService.CollectModeCustom)
            {
                o.Software = chkItemSoftware.IsChecked == true;
                o.Antivirus = chkItemAntivirus.IsChecked == true;
                o.Monitor = chkItemMonitor.IsChecked == true;
                o.Battery = chkItemBattery.IsChecked == true;
            }
            return o;
        }

        private void CmbConcurrency_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (int.TryParse(ComboText(cmbConcurrency), out int c))
            {
                _maxConcurrency = Math.Clamp(c, 1, 32);
            }
        }

        private void RbCurrentUser_CheckedChanged(object sender, RoutedEventArgs e)
        {
            UpdateCredentialState();
        }

        private void ChkUseLaps_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (chkUseLaps.IsChecked == true)
            {
                rbSpecified.IsChecked = true;
                if (string.IsNullOrWhiteSpace(txtAccount.Text))
                {
                    txtAccount.Text = "Administrator";
                }
            }
            UpdateCredentialState();
        }

        private void UpdateCredentialState()
        {
            bool specified = rbSpecified.IsChecked == true;
            bool laps = specified && chkUseLaps?.IsChecked == true;
            txtAccount.IsEnabled = specified;
            txtPassword.IsEnabled = specified && !laps;
            if (laps)
            {
                // 严禁把提示文案写入 PasswordBox.Password，避免 LAPS 未命中时误把占位符当作真实密码发送
                txtPassword.Clear();
                txtPassword.ToolTip = "已启用 Windows LAPS：采集时将从 AD 动态解析每台主机的本地管理员密码";
            }
            else
            {
                txtPassword.ToolTip = "指定账号的远程登录密码（不落盘明文）";
            }
        }

        // ==================== 主机列表工具 ====================

        private List<string> Hosts()
            => txtHosts.Text.Split('\n')
                .Select(LanScanner.CleanHostLine)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

        /// <summary>主机框内 Ctrl+Enter 快速开始采集（普通 Enter 仍用于换行；采集中/扫描中不响应）</summary>
        private void TxtHosts_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                e.Handled = true;
                if (_cts == null && _scanCts == null)
                {
                    BtnCollect_Click(sender, e);
                }
            }
        }

        /// <summary>主机列表变化时实时刷新目标计数（右下角）。</summary>
        private void TxtHosts_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (lblHostCount != null)
                lblHostCount.Text = $"目标：{Hosts().Count} 台";
        }

        private void BtnSaveHosts_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            SaveFileDialog dialog = new SaveFileDialog { Filter = "文本文件 (*.txt)|*.txt", FileName = "hosts.txt" };
            if (dialog.ShowDialog() != true) return;
            File.WriteAllLines(dialog.FileName, Hosts(), CsvUtils.Utf8Bom);
        }

        private void BtnLoadHosts_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            OpenFileDialog dialog = new OpenFileDialog { Filter = "文本文件 (*.txt)|*.txt" };
            if (dialog.ShowDialog() != true) return;
            txtHosts.Text = string.Join("\n",
                CsvUtils.ReadAllLinesSmart(dialog.FileName)
                    .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()));
        }

        /// <summary>
        /// 从 DHCP 租约导入在线目标：弹出对话框读取 DHCP 服务器活跃租约 IP，勾选后回填到主机列表文本框。
        /// </summary>
        private void BtnDhcpImport_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            DhcpLeaseWindow dlg = new DhcpLeaseWindow();
            if (dlg.ShowDialogCentered() == true && dlg.SelectedLeases.Count > 0)
            {
                // 建立 IP -> DHCP 租约 字典，供后续采集做 MAC / 主机名兜底填充
                _dhcpByIp = dlg.SelectedLeases
                    .Where(l => !string.IsNullOrWhiteSpace(l.IpAddress))
                    .GroupBy(l => NormalizeDhcpIp(l.IpAddress), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

                // 与现有主机列表合并（去重，保留顺序）；文本框按 “IP (DHCP主机名)” 格式（CleanHostLine 会自动剥离备注）
                List<string> existing = Hosts();
                HashSet<string> seen = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
                List<string> merged = new List<string>(existing);
                foreach (DhcpLeaseItem lease in dlg.SelectedLeases)
                {
                    string line = string.IsNullOrWhiteSpace(lease.HostName)
                        ? lease.IpAddress
                        : $"{lease.IpAddress} ({lease.HostName})";
                    if (seen.Add(lease.IpAddress)) merged.Add(line);
                }
                txtHosts.Text = string.Join("\n", merged);
                AppendLog($"[主机] 已从 DHCP 租约导入 {dlg.SelectedLeases.Count} 个在线目标（合并后共 {merged.Count} 个）；已建立 {_dhcpByIp.Count} 条 IP→MAC 兜底。");
            }
        }

        /// <summary>从可能含多 IP（分号分隔）的字段中取首个 IP，作为 DHCP 字典的归一化键。</summary>
        private static string NormalizeDhcpIp(string ipField)
        {
            if (string.IsNullOrWhiteSpace(ipField)) return string.Empty;
            return ipField.Split(';')[0].Trim();
        }

        /// <summary>
        /// 自动探测并载入项目根目录及常见路径下的 DHCP 租约文件，建立全网跨 VLAN IP→MAC 穿透兜底字典
        /// </summary>
        private void TryAutoLoadLocalDhcpLeases()
        {
            if (_dhcpByIp.Count > 0) return;

            string[] candidateDirs = new[]
            {
                Path.Combine(Environment.CurrentDirectory, "DHCP"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DHCP"),
                @"D:\Antigravity\ITAssetManager\DHCP",
                @"D:\ITAssetManager\DHCP"
            };

            foreach (var dir in candidateDirs)
            {
                if (Directory.Exists(dir) && Directory.GetFiles(dir, "*.txt").Length > 0)
                {
                    try
                    {
                        var leases = DhcpService.LoadFromDirectory(dir);
                        if (leases.Count > 0)
                        {
                            _dhcpByIp = leases
                                .Where(l => !string.IsNullOrWhiteSpace(l.IpAddress))
                                .GroupBy(l => NormalizeDhcpIp(l.IpAddress), StringComparer.OrdinalIgnoreCase)
                                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

                            AppendLog($"[DHCP穿透] 自动从本地目录【{dir}】预载入 {leases.Count} 条租约，建立 {_dhcpByIp.Count} 条跨 VLAN IP→MAC 权威映射。");
                            break;
                        }
                    }
                    catch { }
                }
            }
        }

        // ==================== 本机 / 局域网扫描 ====================

        /// <summary>
        /// 窗口打开时把本机默认加入主机列表（本机采集走本地 WMI/注册表，无需远程凭据）。
        /// 已存在本机（主机名 / 本机 IP / localhost）时不重复添加。
        /// </summary>
        /// <summary>把 (本机IP, 前缀) 转成 CIDR 网络地址，如 192.168.5.10/24 → 192.168.5.0/24</summary>
        private static string ToCidr(System.Net.IPAddress ip, int prefix)
        {
            byte[] b = ip.GetAddressBytes();
            uint v = (uint)((b[0] << 24) | (b[1] << 16) | (b[2] << 8) | b[3]);
            uint mask = prefix <= 0 ? 0u : 0xFFFFFFFFu << (32 - prefix);
            uint net = v & mask;
            return $"{net >> 24}.{(net >> 16) & 0xFF}.{(net >> 8) & 0xFF}.{net & 0xFF}/{prefix}";
        }

        private void EnsureLocalHostInList()
        {
            if (Hosts().Any(h => AssetDiscoveryService.IsLocalHost(h))) return;

            string local = Environment.MachineName;
            string line = local + " (本机)";
            txtHosts.Text = string.IsNullOrWhiteSpace(txtHosts.Text)
                ? line
                : txtHosts.Text.TrimEnd() + "\n" + line;
            AppendLog($"已默认加入本机：{local}（采集将使用本地 WMI，不经过网络）");
        }

        private async void BtnScanLan_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            List<(System.Net.IPAddress Ip, int Prefix)> networks = LanScanner.GetLocalNetworks();
            List<string> subnetErrors = new();
            if (!string.IsNullOrWhiteSpace(txtExtraSubnets.Text))
            {
                networks.AddRange(LanScanner.ParseSubnets(txtExtraSubnets.Text.Trim(), out subnetErrors));
            }
            // 按网络地址（CIDR）归一化去重：同一子网的不同写法（本机 IP 与网络地址）只扫一遍
            networks = networks
                .GroupBy(n => ToCidr(n.Ip, n.Prefix))
                .Select(g => g.First())
                .ToList();
            if (subnetErrors.Count > 0)
            {
                AppendLog("自定义网段解析错误：" + string.Join("；", subnetErrors));
            }
            if (networks.Count == 0)
            {
                MessageBox.Show("未检测到有效的 IPv4 网段（本机网卡与自定义网段均为空），请确认已联网或检查自定义网段格式。",
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnScanLan.IsEnabled = false;
            btnPreCheck.IsEnabled = false;
            btnCollect.IsEnabled = false;
            btnCancel.IsEnabled = true;
            txtLog.Clear();
            _scanCts?.Dispose();
            _scanCts = new CancellationTokenSource();

            List<LanScanEntry> found = new();
            int existingCount = 0, arpOnlyCount = 0, mergedCount = 0;
            try
            {
                // 提取用户配置的探测策略与三层核心网关
                ScanProfile profile = ComboText(cmbScanProfile) switch
                {
                    "极速抢修" => ScanProfile.Aggressive,
                    "安全巡检" => ScanProfile.Stealth,
                    "被动嗅探" => ScanProfile.PassiveOnly,
                    _ => ScanProfile.Standard
                };
                string coreSwitchIp = txtCoreSwitchIp?.Text.Trim() ?? string.Empty;

                AppendLog("开始局域网扫描：" + string.Join(", ", networks.Select(n => n.Ip + "/" + n.Prefix)) + "（扫描结果默认包含本机）");
                // 默认包含本机：本机是资产台账的常驻成员，扫描结果与主机列表均不再排除/手动添加
                found = await LanScanner.ScanSubnetsAsync(networks, AppendLog, _scanCts.Token,
                    excludeSelf: false, arpOnlineOnly: chkArpOnlineOnly.IsChecked != false,
                    scanProfile: profile, coreSwitchIp: coreSwitchIp);

                // 运用已载入的 AD 域 DHCP 租约自动补全跨网段 (VLAN 53/54/55) 缺失的真实 MAC 与 OUI 指纹
                if (_dhcpByIp.Count > 0)
                {
                    int dhcpFilled = 0;
                    foreach (var entry in found)
                    {
                        if (string.IsNullOrWhiteSpace(entry.MacAddress) || entry.IsArpOnly)
                        {
                            if (_dhcpByIp.TryGetValue(NormalizeDhcpIp(entry.Ip), out var lease) && !string.IsNullOrWhiteSpace(lease.MacAddress))
                            {
                                entry.MacAddress = lease.MacAddress;
                                var vInfo = NetworkVendorFingerprintService.ResolveVendor(lease.MacAddress);
                                entry.Vendor = vInfo.Vendor;
                                entry.DeviceCategory = vInfo.Category;
                                entry.IsRandomizedMac = vInfo.IsRandomized;
                                if (string.IsNullOrWhiteSpace(entry.DnsName) && !string.IsNullOrWhiteSpace(lease.HostName))
                                {
                                    entry.DnsName = lease.HostName;
                                }
                                dhcpFilled++;
                            }
                        }
                    }
                    if (dhcpFilled > 0)
                    {
                        AppendLog($"[DHCP穿透] 自动从 AD 域 DHCP 租约中补齐 {dhcpFilled} 台跨 VLAN 终端的真实物理 MAC 与厂商指纹！");
                    }
                }

                // 按网段（VLAN）分组：日志逐段展示，主机列表按网段+IP 排序填充，便于巡检定位
                List<(string Subnet, List<LanScanEntry> Hosts)> groups = LanScanner.GroupBySubnet(found, networks);
                foreach (var group in groups)
                {
                    AppendLog("── " + group.Subnet + " ──");
                    foreach (LanScanEntry entry in group.Hosts)
                    {
                        AppendLog("  [在线] " + entry.DisplayLine);
                    }
                }

                // 合并进主机列表：保留原有行（原顺序），新增行按网段+IP 排序追加，去重；
                // 带 DNS 名显示为 “IP (名称)” 便于辨认，采集时自动剥离注释。
                // 纯被动嗅探模式下全部结果均来自 ARP/核心网关表，必须纳入；主动扫描默认跳过仅 ARP 残留主机。
                existingCount = Hosts().Count;
                arpOnlyCount = found.Count(x => x.IsArpOnly);
                bool includeArp = profile == ScanProfile.PassiveOnly;
                List<string> merged = LanScanner.MergeHostLines(Hosts(), groups, includeArpOnly: includeArp);
                mergedCount = merged.Count;
                txtHosts.Text = string.Join("\n", merged);
                if (!includeArp && arpOnlyCount > 0)
                {
                    AppendLog($"已跳过 {arpOnlyCount} 台 ARP 缓存补充主机（未回应 Ping，可能为离线残留，未加入采集队列）。");
                }

                string arpNote = (!includeArp && arpOnlyCount > 0) ? $"（其中 {arpOnlyCount} 台 ARP 缓存补充未加入）" : string.Empty;
                lblStatus.Text = $"扫描完成：{groups.Count} 个网段，发现 {found.Count} 台在线主机{arpNote}，主机列表已更新（共 {mergedCount} 行）";
            }
            catch (OperationCanceledException)
            {
                AppendLog("扫描已取消。");
            }
            catch (Exception ex)
            {
                MessageBox.Show("扫描失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnScanLan.IsEnabled = true;
                btnPreCheck.IsEnabled = true;
                btnCollect.IsEnabled = true;
                btnCancel.IsEnabled = false;
                _scanCts?.Dispose();
                _scanCts = null;
            }

            int newlyAdded = mergedCount - existingCount;
            if (newlyAdded > 0 &&
                MessageBox.Show($"扫描到 {newlyAdded} 台在线主机，已填入主机列表。\n是否立即对全部主机执行「资产采集」？\n（WMI 逐台采集并填入下方结果表格，失败的会提示原因）",
                    "扫描完成", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                BtnCollect_Click(sender, e);
            }
        }

        /// <summary>
        /// 三层核心交换机 / 网关 ARP 表穿透抓取 (穿透跨 VLAN 广播隔离，直接获取全网真实 MAC 与厂商指纹)
        /// </summary>
        private async void BtnRouterArpHarvest_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            string defaultGw = txtCoreSwitchIp?.Text.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(defaultGw))
            {
                var localNets = LanScanner.GetLocalNetworks();
                if (localNets.Count > 0)
                {
                    byte[] b = localNets[0].Ip.GetAddressBytes();
                    defaultGw = $"{b[0]}.{b[1]}.{b[2]}.1";
                }
            }

            string? switchIp = InputDialog.Show(this, "请输入核心交换机 / 三层汇聚网关 IP 地址：", defaultValue: defaultGw, title: "三层路由 ARP 穿透抓取");
            if (string.IsNullOrWhiteSpace(switchIp)) return;

            string? community = InputDialog.Show(this, "请输入 SNMP 团体名 (默认 public)：", defaultValue: "public", title: "SNMP 凭据");
            if (string.IsNullOrWhiteSpace(community)) community = "public";

            if (txtCoreSwitchIp != null) txtCoreSwitchIp.Text = switchIp;

            txtLog.Clear();
            AppendLog($"[三层路由穿透] 开始连接核心网关 {switchIp} (SNMP v2c/v1 凭据已脱敏) 抓取跨网段 ARP 映射表…");

            try
            {
                var entries = await CoreSwitchArpHarvester.HarvestArpEntriesAsync(switchIp, community, timeoutMs: 4000);
                if (entries.Count == 0)
                {
                    MessageBox.Show($"未从核心网关 {switchIp} 读取到 ARP 记录。请确认：\n1. 目标 IP 正确且开启了 SNMP 服务；\n2. 所填写的 SNMP 团体名具有读权限；\n3. 本机与网关之间 UDP 161 端口畅通。",
                        "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    AppendLog($"[三层路由穿透] 未获取到有效记录。");
                    return;
                }

                AppendLog($"[三层路由穿透] 抓取成功！共获得 {entries.Count} 条跨 VLAN 真实设备 ARP 记录：");
                int addedToHosts = 0;
                var currentHosts = new HashSet<string>(Hosts(), StringComparer.OrdinalIgnoreCase);
                var newHostLines = new List<string>(txtHosts.Text.Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0));

                foreach (var item in entries.OrderBy(x => x.IpAddress))
                {
                    AppendLog($"  • {item.IpAddress} [{item.Vendor}] -> {item.MacAddress} ({item.DeviceCategory})");
                    string cleanIp = LanScanner.CleanHostLine(item.IpAddress);
                    string line = cleanIp + (!string.IsNullOrWhiteSpace(item.Vendor) && item.Vendor != "未知厂商" ? $" [{item.Vendor}]" : "");
                    if (currentHosts.Add(cleanIp))
                    {
                        newHostLines.Add(line);
                        addedToHosts++;
                    }
                }

                txtHosts.Text = string.Join("\n", newHostLines);
                lblStatus.Text = $"路由 ARP 抓取完成：获得 {entries.Count} 台硬件记录，已向主机列表新增 {addedToHosts} 台设备。";
                AppendLog($"[三层路由穿透] 已自动载入至主机列表，随时可开始多协议资产采集！");

                if (addedToHosts > 0 && MessageBox.Show($"成功抓取到 {entries.Count} 条三层硬件映射，已向目标列表导入 {addedToHosts} 台新设备。\n是否立即执行「开始采集」？",
                    "路由穿透完成", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    BtnCollect_Click(sender, e);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"三层路由抓取异常：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                AppendLog($"[错误] {ex.Message}");
            }
        }

        /// <summary>
        /// 云端设备同步 (对接 Microsoft Intune / Microsoft Entra ID / Jamf Pro 混合办公终端)
        /// </summary>
        private async void BtnCloudSync_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            var ofd = new OpenFileDialog
            {
                Title = "选择 Microsoft Intune / Azure AD 导出的设备清单 (CSV 或 JSON)",
                Filter = "云端资产报告 (*.csv;*.json)|*.csv;*.json|所有文件 (*.*)|*.*"
            };

            if (ofd.ShowDialog() != true) return;

            try
            {
                string content = await File.ReadAllTextAsync(ofd.FileName, Encoding.UTF8);
                List<CloudDeviceItem> cloudDevices;

                if (ofd.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                {
                    cloudDevices = CloudDirectoryConnector.ParseGraphApiJson(content);
                }
                else
                {
                    cloudDevices = CloudDirectoryConnector.ParseIntuneCsv(content);
                }

                if (cloudDevices.Count == 0)
                {
                    MessageBox.Show("未能在所选文件中识别出有效的云端设备记录，请确认是由 Microsoft Intune / Azure AD 导出的标准清单。",
                        "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var converted = CloudDirectoryConnector.ConvertToDiscoveryResults(cloudDevices, txtSite.Text.Trim());

                // 对账与多因子特征对齐
                var allAssets = await _assetRepository.GetAllAssetsForReportAsync();
                foreach (var item in converted)
                {
                    var rec = AssetReconciliationEngine.Reconcile(item, allAssets);
                    item.CompareResult = rec.StatusDisplay;
                    item.DriftDetails = rec.DriftSummary;

                    // 加权填充 OUI 厂商指纹
                    var vInfo = NetworkVendorFingerprintService.ResolveVendor(item.MacAddress);
                    item.MacVendor = vInfo.Vendor != "未知厂商" ? vInfo.Vendor : item.Brand;
                    item.DeviceCategory = vInfo.Category != "通用设备" ? vInfo.Category : item.DeviceType;
                }

                lock (_resultsLock)
                {
                    foreach (var item in converted)
                    {
                        if (!_results.Any(x => (!string.IsNullOrEmpty(x.HostSN) && x.HostSN == item.HostSN) ||
                                               (!string.IsNullOrEmpty(x.Host) && x.Host == item.Host)))
                        {
                            _results.Add(item);
                        }
                    }
                }

                btnImport.IsEnabled = _results.Any(x => x.IsSelected && x.Success);
                btnExportCsv.IsEnabled = _results.Any(x => x.Success);
                btnExportExcel.IsEnabled = _results.Any(x => x.Success);

                UpdateStatBadges();
                lblStatus.Text = $"云端同步完成：成功拉齐 {converted.Count} 台 WFH/移动端设备并完成多因子对账！";
                AppendLog($"[云端拉齐] 从 {Path.GetFileName(ofd.FileName)} 导入 {converted.Count} 台云端纳管设备（Intune/Entra ID）。");

                MessageBox.Show($"成功拉齐 {converted.Count} 台云端/居家办公设备！\n已自动执行多因子台账对账并填入结果表格，勾选后即可「批量导入」入库。",
                    "云端同步成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"云端同步失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==================== 连通性预检 ====================

        private async void BtnPreCheck_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            List<string> hosts = Hosts();
            if (hosts.Count == 0)
            {
                MessageBox.Show("请先输入至少一个主机或 IP 地址！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnPreCheck.IsEnabled = false;
            btnCollect.IsEnabled = false;
            btnCancel.IsEnabled = true;
            txtLog.Clear();
            CancelAndDisposeCts(ref _preCheckCts);
            _preCheckCts = new CancellationTokenSource();
            CancellationToken preCheckToken = _preCheckCts.Token;

            try
            {
                // P0 修复：先在 UI 线程快照凭据，严禁在 Task.Run 后台线程访问 WPF 控件
                DiscoveryCredentials credentials = BuildCredentials();

                // P2-B3 四探针分离预检：Ping / TCP 135 / WMI 连接 / WMI 查询权限 各自独立判定（完整支持取消）
                List<HostProbeResult> results = new();
                using (SemaphoreSlim semaphore = new SemaphoreSlim(_maxConcurrency))
                {
                    List<Task> tasks = hosts.Select(host => Task.Run(async () =>
                    {
                        bool entered = false;
                        try
                        {
                            await semaphore.WaitAsync(preCheckToken);
                            entered = true;
                            HostProbeResult probe = await AssetDiscoveryService.ProbeHostAsync(host, credentials, preCheckToken);
                            lock (results) results.Add(probe);
                        }
                        catch (OperationCanceledException) { }
                        finally { if (entered) semaphore.Release(); }
                    }, preCheckToken)).ToList();
                    await Task.WhenAll(tasks);
                }

                foreach (HostProbeResult p in results.OrderBy(x => x.Host, StringComparer.OrdinalIgnoreCase))
                {
                    AppendLog(AssetDiscoveryService.BuildProbeLine(p));
                }
                int healthy = results.Count(x => x.IsHealthy);
                lblStatus.Text = preCheckToken.IsCancellationRequested
                    ? $"预检已取消：已检 {results.Count}/{hosts.Count} 台（{healthy} 台正常）"
                    : $"预检完成：{healthy} 台正常，{results.Count - healthy} 台异常（Ping / TCP 135 / WMI / 权限 四探针）";
            }
            catch (OperationCanceledException)
            {
                lblStatus.Text = "预检已取消";
            }
            catch (Exception ex)
            {
                lblStatus.Text = "预检异常：" + ex.Message;
            }
            finally
            {
                CancelAndDisposeCts(ref _preCheckCts);
                btnPreCheck.IsEnabled = true;
                btnCollect.IsEnabled = true;
                btnCancel.IsEnabled = false;
            }
        }



        // ==================== 采集 ====================

        private async void BtnCollect_Click(object sender, RoutedEventArgs e)
        {
            List<string> hosts = Hosts();
            if (hosts.Count == 0)
            {
                MessageBox.Show("请先输入至少一个主机或 IP 地址！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 工业级自适应：开始采集时自动收起配置面板，最大化表格监控空间
            if (_configExpanded)
            {
                _configExpanded = false;
                ApplyConfigPanelVisibility();
            }

            SetCollectingState(true);
            lock (_resultsLock)
            {
                _results.Clear();
            }
            txtLog.Clear();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            DiscoveryCredentials credentials = BuildCredentials();

            // P1-4 采集任务摘要：开始前落一条「进行中」，完成后回填结果（创建失败仅记录日志，不影响采集）
            int taskId = 0;
            try
            {
                taskId = await _assetRepository.CreateDiscoveryTaskAsync(
                    $"资产采集 {DateTime.Now:yyyy-MM-dd HH:mm}（{hosts.Count} 台）", hosts.Count,
                    string.Join(", ", hosts), CurrentUser.RealName ?? "Admin");
            }
            catch (Exception ex)
            {
                AppendLog("采集任务记录创建失败（不影响采集）: " + ex.Message);
            }

            try
            {
                List<MachineDiscoveryResult> collected = await CollectRangeAsync(hosts, credentials, token, BuildCollectOptions());
                // 结果已在 CollectRangeAsync 内流式追加到 _results，无需再次批量添加（避免重复行）

                try { await CompareAllAsync(); } catch (Exception ex) { AppendLog("台账比对异常（不影响采集）: " + ex.Message); }
                try { UpdateStatBadges(); } catch { }
                if (!string.IsNullOrEmpty(_activeBadgeFilter) || !string.IsNullOrWhiteSpace(_quickSearchKeyword))
                {
                    try { ApplyFilter(); } catch { }
                }
                try { AutoFitResultColumns(); } catch { }
                List<MachineDiscoveryResult> snapshot;
                try
                {
                    snapshot = GetResultsSnapshot();
                }
                catch (Exception ex)
                {
                    AppendLog("快照安全降级（使用内存副本）: " + ex.Message);
                    snapshot = collected != null ? new List<MachineDiscoveryResult>(collected) : new List<MachineDiscoveryResult>();
                }

                int ok = 0;
                (int Rpc, int Offline, int AccessDenied, int Timeout, int Other) failures = (0, 0, 0, 0, 0);
                try
                {
                    ok = snapshot.Count(x => x.Success);
                    failures = AssetDiscoveryService.CountFailures(snapshot);
                }
                catch (Exception ex)
                {
                    AppendLog("统计计算降级: " + ex.Message);
                }

                // P1-4 回填任务摘要（已完成/已取消 + 成功/失败计数 + 分类明细）；失败不影响采集主流程
                if (taskId > 0)
                {
                    try
                    {
                        string summary = $"成功 {ok} 台，失败 {snapshot.Count - ok} 台（RPC不可达 {failures.Rpc} · 离线 {failures.Offline} · 权限不足 {failures.AccessDenied} · 超时 {failures.Timeout} · 其他 {failures.Other}）";
                        string failedHosts = string.Join(", ", snapshot.Where(x => !x.Success)
                            .Select(x => x.Host).Distinct(StringComparer.OrdinalIgnoreCase));
                        await _assetRepository.CompleteDiscoveryTaskAsync(taskId, ok, snapshot.Count - ok,
                            token.IsCancellationRequested ? "已取消" : "已完成", summary, failedHosts);
                    }
                    catch (Exception ex)
                    {
                        AppendLog("采集任务记录回填失败（不影响采集）: " + ex.Message);
                    }
                }

                string? reportPath = null;
                try { reportPath = AutoSaveReport(); } catch (Exception ex) { AppendLog("报告自动保存失败: " + ex.Message); }
                string stats = $"RPC不可达 {failures.Rpc} · 离线 {failures.Offline} · 权限不足 {failures.AccessDenied} · 超时 {failures.Timeout} · 其他 {failures.Other}";
                lblStatus.Text = $"采集完成：{ok} 台成功，{snapshot.Count - ok} 台失败（{stats}）";
                if (!string.IsNullOrEmpty(reportPath))
                {
                    lblReportLink.Tag = reportPath;
                    lblReportLink.ToolTip = $"报告已自动归档至：\n{reportPath}\n点击在文件资源管理器中定位";
                    lblReportLink.Visibility = Visibility.Visible;
                }
                else
                {
                    lblReportLink.Visibility = Visibility.Collapsed;
                }
                SaveSessionLog("collect");
            }
            catch (Exception ex)
            {
                AppLogger.Error("资产采集流程异常", ex);
                AppendLog($"采集流程异常 [{ex.GetType().Name}]: {ex.Message}");
                lblStatus.Text = "采集异常：" + ex.Message;
            }
            finally
            {
                // 兜底恢复：SetCollectingState 会把结果相关按钮统一禁用，
                // 这里按结果重新启用（导出 CSV/Excel 此前在任何路径都未启用过，属遗留缺陷一并修复）
                SetCollectingState(false);
                var snap = GetResultsSnapshot();
                btnImport.IsEnabled = snap.Any(x => x.IsSelected && x.Success);
                btnExportCsv.IsEnabled = snap.Any(x => x.Success);
                btnExportExcel.IsEnabled = snap.Any(x => x.Success);
                _cts?.Dispose();
                _cts = null;
            }
        }

        /// <summary>
        /// 并发采集指定主机列表（共用并发上限/采集模式/取消令牌/日志，供「开始采集」与「重采失败」复用）。
        /// 返回按完成顺序的结果集合；内部已处理取消与单项隔离，不抛异常（采集失败体现在结果里）。
        /// </summary>
        private async Task<List<MachineDiscoveryResult>> CollectRangeAsync(
            List<string> hosts, DiscoveryCredentials credentials, CancellationToken token, CollectOptions options)
        {
            System.Collections.Concurrent.ConcurrentBag<MachineDiscoveryResult> collected = new();

            // P3 #2 实时进度条：采集/重采/巡检共用（首次进入时显示并设定总量）
            _ = Dispatcher.BeginInvoke(new Action(() =>
            {
                pgProgress.Visibility = Visibility.Visible;
                pgProgress.Maximum = Math.Max(hosts.Count, 1);
                pgProgress.Value = 0;
                lblProgressText.Text = "0 / " + hosts.Count;
                lblProgressText.Visibility = Visibility.Visible;
            }));

            _consecutiveAccessDenied = 0;
            _circuitBreakerTripped = 0;

            // 组装多凭据自动轮询池：当前选定凭据作为首选，若勾选了自动轮询池则追加模板库中的预设凭据（同步继承协议模式）
            var credPool = new List<DiscoveryCredentials> { credentials };
            var discoverySettings = DiscoverySettingsStore.Load();
            if (chkEnableCredentialPool?.IsChecked == true && discoverySettings.CredentialTemplates != null)
            {
                foreach (var tmpl in discoverySettings.CredentialTemplates)
                {
                    if (!string.IsNullOrWhiteSpace(tmpl.Username) &&
                        !credPool.Any(c => string.Equals(c.Username, tmpl.Username, StringComparison.OrdinalIgnoreCase) &&
                                           string.Equals(c.Domain, tmpl.Domain, StringComparison.OrdinalIgnoreCase)))
                    {
                        credPool.Add(new DiscoveryCredentials
                        {
                            UseCurrentUser = false,
                            Domain = tmpl.Domain,
                            Username = tmpl.Username,
                            Password = tmpl.Password,
                            ProtocolMode = credentials.ProtocolMode
                        });
                    }
                }
            }

            using (SemaphoreSlim semaphore = new SemaphoreSlim(_maxConcurrency))
            {
                int completed = 0;
                List<Task> tasks = hosts.Select(host => Task.Run(async () =>
                {
                    bool entered = false;
                    try
                    {
                        await semaphore.WaitAsync(token);
                        entered = true;
                        MachineDiscoveryResult result = await AssetDiscoveryService.CollectWithCredentialPoolAsync(
                            host, credPool, AppendLog, cancellationToken: token, options: options);

                        // 全球IT经理级密码防锁熔断器：统一使用 ClassifyFailure 识别认证拒绝（覆盖 FriendlyError 中文文案），
                        // 连续 3 台认证失败立即单次原子熔断，杜绝域管账号锁定与并发多弹窗
                        if (!result.Success && AssetDiscoveryService.ClassifyFailure(result.ErrorMessage) == AssetDiscoveryService.FailureAccessDenied)
                        {
                            int denied = Interlocked.Increment(ref _consecutiveAccessDenied);
                            if (denied >= 3 && !token.IsCancellationRequested && Interlocked.CompareExchange(ref _circuitBreakerTripped, 1, 0) == 0)
                            {
                                try { _cts?.Cancel(); } catch (ObjectDisposedException) { }
                                AppendLog("--------------------------------------------------------------------------------");
                                AppendLog("🚨【安全合规熔断器紧急触发】：");
                                AppendLog($"   连续检测到 {denied} 台机器报告认证/访问被拒绝（{result.ErrorMessage}）！");
                                AppendLog("   系统已紧急熔断中止本次扫描，强制保护企业域控管理员账号防被锁定 (Account Lockout Policy)！");
                                AppendLog("   排查建议：请在顶部凭据栏检查当前域账号与密码是否过期或失效。");
                                AppendLog("--------------------------------------------------------------------------------");

                                _ = Dispatcher.BeginInvoke(new Action(() =>
                                {
                                    MessageBox.Show(
                                        $"【安全合规熔断器紧急触发】\n\n" +
                                        $"系统已连续检测到 {denied} 台机器报告【认证/访问被拒绝】！\n" +
                                        "为防止企业域控制器（AD DC）触发防爆破策略将管理员账号强制锁定，系统已自动熔断中止本次扫描。\n\n" +
                                        "请检查顶部凭据设置中的域、账号和密码后重试。",
                                        "域控账号防锁熔断警报",
                                        MessageBoxButton.OK,
                                        MessageBoxImage.Warning);
                                }));
                            }
                        }
                        else if (result.Success)
                        {
                            Interlocked.Exchange(ref _consecutiveAccessDenied, 0);
                        }

                        // AD 域反查：仅对采集成功且有登录账号的主机发起，离线/失败主机跳过，
                        // 避免为每台不通的主机额外发起 LDAP 查询拖慢批量采集
                        if (result.Success && !string.IsNullOrWhiteSpace(result.OwnerName))
                            await AdDirectoryService.EnrichAsync(result);

                        // DHCP 兜底：WMI 未取到 MAC / 主机名（离线或采集失败）时，回退使用 DHCP 租约中的
                        // MAC 与主机名，确保入库时 MAC 地址不为空，便于资产唯一键与盘点
                        if (_dhcpByIp.Count > 0 && !string.IsNullOrWhiteSpace(result.IPAddress)
                            && _dhcpByIp.TryGetValue(NormalizeDhcpIp(result.IPAddress), out DhcpLeaseItem? lease) && lease != null)
                        {
                            if (string.IsNullOrWhiteSpace(result.MacAddress) && !string.IsNullOrWhiteSpace(lease.MacAddress))
                                result.MacAddress = lease.MacAddress;
                            if (string.IsNullOrWhiteSpace(result.HostName) && !string.IsNullOrWhiteSpace(lease.HostName))
                                result.HostName = lease.HostName;
                        }

                        // 三层核心网关 ARP 兜底与穿透（解决跨网段 WMI/SNMP 取不到真实 MAC 的问题）
                        if (string.IsNullOrWhiteSpace(result.MacAddress))
                        {
                            var rArp = CoreSwitchArpHarvester.GetCachedArp(host);
                            if (rArp != null)
                            {
                                result.MacAddress = rArp.MacAddress;
                                result.MacVendor = rArp.Vendor;
                                result.DeviceCategory = rArp.DeviceCategory;
                                result.IsRandomizedMac = rArp.IsRandomizedMac;
                            }
                        }

                        // IEEE OUI 厂商指纹识别与随机 MAC 标记
                        if (string.IsNullOrWhiteSpace(result.MacVendor))
                        {
                            var vInfo = NetworkVendorFingerprintService.ResolveVendor(result.MacAddress);
                            result.MacVendor = vInfo.Vendor != "未知厂商" ? vInfo.Vendor : (string.IsNullOrWhiteSpace(result.Brand) ? "未知厂商" : result.Brand);
                            result.DeviceCategory = vInfo.Category != "通用设备" ? vInfo.Category : (string.IsNullOrWhiteSpace(result.DeviceType) ? "计算终端" : result.DeviceType);
                            result.IsRandomizedMac = vInfo.IsRandomized;
                        }

                        // 采集结果立即存入线程安全容器，确保 Task.WhenAll 完成后数据完整无竞态
                        collected.Add(result);

                        // 流式实时上屏：每完成一台追加到表格（异步等待 UI 执行，形成背压，防止消息队列积压导致尾部并发冲突）
                        int number = Interlocked.Increment(ref completed);
                        GlobalTaskCenter.Instance.ReportProgress("subnet_scan", "雷达子网清点", number, hosts.Count, host, "discovery");
                        try
                        {
                            await Dispatcher.InvokeAsync(() =>
                            {
                                try
                                {
                                    var view = CollectionViewSource.GetDefaultView(_results);
                                    if (view is IEditableCollectionView editableView)
                                    {
                                        if (editableView.IsAddingNew)
                                        {
                                            try { editableView.CommitNew(); } catch { try { editableView.CancelNew(); } catch { } }
                                        }
                                        if (editableView.IsEditingItem)
                                        {
                                            try { editableView.CommitEdit(); } catch { try { editableView.CancelEdit(); } catch { } }
                                        }
                                    }
                                    lock (_resultsLock)
                                    {
                                        _results.Add(result);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    AppendLog("结果上屏异常: " + ex.Message);
                                }

                                pgProgress.Value = number;
                                lblProgressText.Text = number + " / " + hosts.Count;
                                // 统计徽章节流刷新（每 8 台或最后一台刷新一次），避免数百台机器高频全量拷贝挤占 UI 线程
                                if (number % 8 == 0 || number >= hosts.Count)
                                {
                                    try { UpdateStatBadges(); } catch { }
                                }
                            });
                        }
                        catch { }
                        AppendLog((result.Success ? "成功 " : "失败 ") + host + " [" + number + "/" + hosts.Count + "]");
                    }
                    catch (OperationCanceledException) { AppendLog("已取消: " + host); }
                    catch (Exception ex) { AppendLog("失败: " + host + " - " + ex.Message); }
                    finally { if (entered) semaphore.Release(); }
                }, token)).ToList();

                try { await Task.WhenAll(tasks); }
                catch (OperationCanceledException) { AppendLog("采集已取消。"); }

                if (_consecutiveAccessDenied >= 3)
                {
                    GlobalTaskCenter.Instance.CompleteTask("subnet_scan", "雷达子网清点", "🚨 域控防锁熔断器触发，已紧急暂停", isWarning: true, targetWorkbench: "discovery");
                }
                else
                {
                    int succ = collected.Count(c => c.Success);
                    GlobalTaskCenter.Instance.CompleteTask("subnet_scan", "雷达子网清点", $"扫描完成：共 {hosts.Count} 台，成功采集 {succ} 台", targetWorkbench: "discovery");
                }
            }

            // 全部结束（含取消）后收起进度条（此时已回到 UI 线程，直接安全更新）
            pgProgress.Visibility = Visibility.Collapsed;
            lblProgressText.Visibility = Visibility.Collapsed;
            try { UpdateStatBadges(); } catch { }
            return collected.ToList();
        }

        /// <summary>P2-A1 失败批量重采：只对失败设备重新采集，成功后替换对应结果行</summary>
        private async void BtnRetryFailed_Click(object sender, RoutedEventArgs e)
        {
            List<MachineDiscoveryResult> failed = GetResultsSnapshot().Where(x => !x.Success).ToList();
            if (failed.Count == 0)
            {
                MessageBox.Show("没有失败设备需要重采。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SetCollectingState(true);
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            DiscoveryCredentials credentials = BuildCredentials();
            try
            {
                List<string> hosts = failed.Select(x => x.Host)
                    .Where(h => !string.IsNullOrWhiteSpace(h))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                AppendLog($"开始重采失败设备：{hosts.Count} 台（并发 {_maxConcurrency}，模式 {_collectMode}）");
                // 重采前先移除被重采主机的旧行，流式上屏时追加全新结果，避免重复行
                var retryHosts = new HashSet<string>(hosts, StringComparer.OrdinalIgnoreCase);
                lock (_resultsLock)
                {
                    for (int i = _results.Count - 1; i >= 0; i--)
                    {
                        if (retryHosts.Contains(_results[i].Host)) _results.RemoveAt(i);
                    }
                }

                List<MachineDiscoveryResult> collected = await CollectRangeAsync(hosts, credentials, token, BuildCollectOptions());
                // 结果已通过流式追加到 _results，无需再合并

                try { await CompareAllAsync(); } catch (Exception ex) { AppendLog("台账比对异常（不影响采集）: " + ex.Message); }
                try { UpdateStatBadges(); } catch { }
                if (!string.IsNullOrEmpty(_activeBadgeFilter) || !string.IsNullOrWhiteSpace(_quickSearchKeyword))
                {
                    try { ApplyFilter(); } catch { }
                }
                try { AutoFitResultColumns(); } catch { }
                List<MachineDiscoveryResult> snapshot;
                try
                {
                    snapshot = GetResultsSnapshot();
                }
                catch (Exception ex)
                {
                    AppendLog("快照安全降级（使用内存副本）: " + ex.Message);
                    snapshot = collected != null ? new List<MachineDiscoveryResult>(collected) : new List<MachineDiscoveryResult>();
                }

                int ok = 0;
                (int Rpc, int Offline, int AccessDenied, int Timeout, int Other) failures = (0, 0, 0, 0, 0);
                try
                {
                    ok = snapshot.Count(x => x.Success);
                    failures = AssetDiscoveryService.CountFailures(snapshot);
                }
                catch (Exception ex)
                {
                    AppendLog("重采统计计算降级: " + ex.Message);
                }

                string stats = $"RPC不可达 {failures.Rpc} · 离线 {failures.Offline} · 权限不足 {failures.AccessDenied} · 超时 {failures.Timeout} · 其他 {failures.Other}";
                lblStatus.Text = $"重采完成：共 {snapshot.Count} 台，成功 {ok} 台（{stats}）";
                SaveSessionLog("retry");
            }
            catch (Exception ex)
            {
                AppLogger.Error("资产重采流程异常", ex);
                AppendLog($"重采流程异常 [{ex.GetType().Name}]: {ex.Message}");
                lblStatus.Text = "重采异常：" + ex.Message;
            }
            finally
            {
                SetCollectingState(false);
                var snap = GetResultsSnapshot();
                btnImport.IsEnabled = snap.Any(x => x.IsSelected && x.Success);
                btnExportCsv.IsEnabled = snap.Any(x => x.Success);
                btnExportExcel.IsEnabled = snap.Any(x => x.Success);
                btnRetryFailed.IsEnabled = snap.Any(x => !x.Success);
                _cts?.Dispose();
                _cts = null;
            }
        }

        /// <summary>结果表格列宽自适应（保持虚拟化开启，不冻结 UI 线程；60~360 限幅）</summary>
        private void AutoFitResultColumns()
        {
            try
            {
                if (GetResultsSnapshot().Count == 0) return;

                foreach (DataGridColumn col in dgvResults.Columns)
                {
                    if (col is DataGridCheckBoxColumn)
                    {
                        col.Width = new DataGridLength(44);
                    }
                    else if (col.Width.IsAuto || col.ActualWidth < 60)
                    {
                        col.Width = DataGridLength.Auto;
                    }
                }

                dgvResults.UpdateLayout();

                foreach (DataGridColumn col in dgvResults.Columns)
                {
                    if (col is DataGridCheckBoxColumn) continue;
                    double desired = Math.Ceiling(col.ActualWidth) + 10;
                    if (desired > 360)
                    {
                        col.Width = new DataGridLength(360);
                    }
                    else if (desired < 64)
                    {
                        col.Width = new DataGridLength(64);
                    }
                }
            }
            catch (Exception ex)
            {
                AppendLog("表格列宽自适应异常（不影响采集数据）: " + ex.Message);
            }
        }

        /// <summary>刷新状态栏统计徽章：总计 / 成功 / RPC不可达 / 离线 / 权限不足 / 超时 / 其他 / 硬件变更</summary>
        private void UpdateStatBadges()
        {
            var snapshot = GetResultsSnapshot();
            int total = snapshot.Count;
            int ok = snapshot.Count(x => x.Success);
            var f = AssetDiscoveryService.CountFailures(snapshot);
            int diff = snapshot.Count(x => x.HasHardwareChange);
            lblBadgeTotal.Text = "总计 " + total;
            lblBadgeOk.Text = "成功 " + ok;
            lblBadgeRpc.Text = "RPC不可达 " + f.Rpc;
            lblBadgeDenied.Text = "权限不足 " + f.AccessDenied;
            lblBadgeTimeout.Text = "超时 " + f.Timeout;
            lblBadgeOther.Text = "其他 " + f.Other;
            lblBadgeOffline.Text = "离线 " + f.Offline;
            lblBadgeDiff.Text = "硬件变更 " + diff;
            bdOfflineBadge.Visibility = f.Offline > 0 ? Visibility.Visible : Visibility.Collapsed;
            bdBadgeDiff.Visibility = diff > 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateBadgeHighlight();
        }

        /// <summary>打开采集结果统计图表（硬盘类型/显示器品牌/设备类型/操作系统/电池健康）</summary>
        private void BtnStats_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            var snapshot = GetResultsSnapshot();
            if (snapshot.Count == 0)
            {
                MessageBox.Show("暂无采集结果，请先执行采集。", "统计", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            new DiscoveryStatsWindow(snapshot).ShowDialogCentered();
        }

        /// <summary>采集完成后自动把完整报告写入日志目录（%LOCALAPPDATA%\ITAssetManager\reports），返回文件路径</summary>
        private string? AutoSaveReport()
        {
            var snapshot = GetResultsSnapshot();
            if (snapshot.Count == 0) return null;
            string dir = DiscoverySettingsStore.ReportsDirectory;
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"asset-report-{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            File.WriteAllText(path, AssetDiscoveryService.BuildReportCsv(snapshot), CsvUtils.Utf8Bom);
            AppendLog("采集报告已自动保存: " + path);
            return path;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            try { _cts?.Cancel(); } catch (ObjectDisposedException) { }
            try { _scanCts?.Cancel(); } catch (ObjectDisposedException) { }
            try { _preCheckCts?.Cancel(); } catch (ObjectDisposedException) { }
            btnCancel.IsEnabled = false;
            AppendLog("已请求取消当前任务…");
        }

        private void SetCollectingState(bool collecting)
        {
            btnCollect.IsEnabled = !collecting;
            btnCancel.IsEnabled = collecting;
            btnImport.IsEnabled = false;
            btnExportCsv.IsEnabled = false;
            btnExportExcel.IsEnabled = false;
            btnPreCheck.IsEnabled = !collecting;
            btnScanLan.IsEnabled = !collecting;
            btnRetryFailed.IsEnabled = !collecting && GetResultsSnapshot().Any(x => !x.Success);
            btnDetail.IsEnabled = !collecting;
            btnHardwareDiff.IsEnabled = !collecting;
            if (collecting)
            {
                lblReportLink.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>点击状态栏报告链接，打开 Windows 资源管理器并自动定位选中该报告文件</summary>
        private void LblReportLink_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement elem && elem.Tag is string path && !string.IsNullOrEmpty(path))
            {
                try
                {
                    if (File.Exists(path))
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = "explorer.exe",
                            Arguments = $"/select,\"{path}\"",
                            UseShellExecute = true
                        });
                    }
                    else
                    {
                        var dir = Path.GetDirectoryName(path);
                        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        {
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                            {
                                FileName = dir,
                                UseShellExecute = true
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"打开报告目录失败：{ex.Message}", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }



        // ==================== 采集历史 ====================

        /// <summary>打开采集历史窗口；若用户选择重采某次任务的失败主机，载入列表并立即启动采集</summary>
        private void BtnHistory_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            DiscoveryHistoryWindow win = new DiscoveryHistoryWindow();
            win.ShowDialogCentered();
            if (win.RetryHosts != null && win.RetryHosts.Count > 0)
            {
                AppendLog($"[历史] 已载入 {win.RetryHosts.Count} 台失败主机到列表，开始重采…");
                txtHosts.Text = string.Join("\n", win.RetryHosts);
                BtnCollect_Click(sender, e);
            }
        }

        // ==================== 单台详情 ====================

        private void BtnDetail_Click(object sender, RoutedEventArgs e) => ShowDetail();

        private void DgvResults_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            UiHelper.HandleDataGridDoubleClick<MachineDiscoveryResult>(dgvResults, e, _ => ShowDetail());
        }

        /// <summary>沿可视树向上查找指定类型的祖先元素（null 表示未找到）</summary>
        private static T? FindVisualParent<T>(DependencyObject? node) where T : DependencyObject
        {
            while (node != null)
            {
                if (node is T t) return t;
                node = VisualTreeHelper.GetParent(node);
            }
            return null;
        }

        private void BtnShowDetail_Click(object sender, RoutedEventArgs e) => ShowDetail();

        private async void BtnCreateAnomalyWorkOrder_Click(object sender, RoutedEventArgs e)
        {
            if (dgvResults.SelectedItem is not MachineDiscoveryResult sel)
            {
                MessageBox.Show("请先在表格中选中一台设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string swNo = !string.IsNullOrWhiteSpace(sel.SwNo) ? sel.SwNo : sel.Host;
            string requester = CurrentUser.RealName ?? "系统安全审计";
            string category = sel.IsUnauthorizedDowngrade ? "硬件私拆/减配" : (sel.HasUncontrolledUsb ? "外来介质违规" : "资产异常排查");
            string symptom = $"[远程扫描异常闭环] 主机 {sel.HostName} ({sel.Host}) 发现资产异常：\n" +
                             $"• 台账比对: {sel.CompareResult}\n" +
                             $"• 硬件变更: {(string.IsNullOrWhiteSpace(sel.HardwareChange) ? "无" : sel.HardwareChange)}\n" +
                             $"• 移动存储: {(sel.HasUncontrolledUsb ? "检测到未授权私人外来U盘/移动硬盘" : "正常")}";
            string solution = "待运维现场核实：请联系使用人与部门主管核实异常原因，确认硬件资产完整性与安全合规状态。";

            WorkOrderRepository repo = new();
            bool ok = await repo.AddWorkOrderAsync(swNo, requester, category, symptom, false, solution, "远程扫描,异常审计,自动工单", "IT运维组");
            if (ok)
            {
                MessageBox.Show($"已成功为设备 {sel.HostName} ({swNo}) 创建【{category}】排查工单！\n工单已进入服务台工单大厅处理并追踪闭环。",
                    "工单生成成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("创建排查工单失败，请检查工单数据表。", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>打开当前选中行的单台采集详情（全字段 + 失败原因 + 台账比对 + 软件清单）</summary>
        private void ShowDetail()
        {
            if (dgvResults.SelectedItem is not MachineDiscoveryResult result)
            {
                MessageBox.Show("请先选择一条采集结果记录。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            new MachineDetailWindow(result).ShowDialogCentered();
        }

        private void BtnHardwareDiff_Click(object sender, RoutedEventArgs e) => ShowHardwareDiff();
        private void BtnShowHardwareDiff_Click(object sender, RoutedEventArgs e) => ShowHardwareDiff();

        /// <summary>
        /// 打开「硬件变更明细」：台账历史值 vs 本次采集值 逐字段对比（内存/硬盘序列号/显卡/CPU/OS），
        /// 类似 Git diff 旧值→新值视图。仅采集成功的记录有意义（失败行无硬件数据）。
        /// </summary>
        private void ShowHardwareDiff()
        {
            if (dgvResults.SelectedItem is not MachineDiscoveryResult result)
            {
                MessageBox.Show("请先选择一条采集结果记录。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (!result.Success)
            {
                MessageBox.Show("采集失败的记录无硬件数据可比对。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            new HardwareDiffWindow(result).ShowDialogCentered();
        }

        /// <summary>与台账比对：后台线程执行 CMDB 权重对账引擎，避免 O(N×M) 阻塞 UI 线程</summary>
        private async Task CompareAllAsync()
        {
            List<MachineDiscoveryResult> targets = GetResultsSnapshot().Where(x => x.Success).ToList();
            if (targets.Count == 0) return;

            var allAssets = await _assetRepository.GetAllAssetsForReportAsync();
            await Task.Run(() =>
            {
                foreach (MachineDiscoveryResult result in targets)
                {
                    var rec = AssetReconciliationEngine.Reconcile(result, allAssets);
                    result.CompareResult = rec.StatusDisplay;
                    result.DriftDetails = rec.DriftSummary;
                    result.ReconciliationScore = rec.MatchScore;
                    result.MatchEvidence = rec.MatchEvidence;
                    if (rec.MatchedAsset != null && !string.IsNullOrEmpty(rec.MatchedAsset.SwNo))
                    {
                        result.SwNo = rec.MatchedAsset.SwNo;
                    }
                }
            });
            try { dgvResults.Items.Refresh(); } catch { }
        }

        private async void BtnReconcile_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            List<MachineDiscoveryResult> targets = GetResultsSnapshot().Where(x => x.Success).ToList();
            if (targets.Count == 0)
            {
                MessageBox.Show("当前列表无采集成功的结果可供对账！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            AppendLog("正在启动企业级 CMDB 智能对账引擎（多维权重归并与硬件漂移审计）...");
            var allAssets = await _assetRepository.GetAllAssetsForReportAsync();
            int drift = 0, merged = 0, shadow = 0, consistent = 0;

            await Task.Run(() =>
            {
                foreach (var result in targets)
                {
                    var rec = AssetReconciliationEngine.Reconcile(result, allAssets);
                    result.CompareResult = rec.StatusDisplay;
                    result.DriftDetails = rec.DriftSummary;
                    result.ReconciliationScore = rec.MatchScore;
                    result.MatchEvidence = rec.MatchEvidence;
                    if (rec.MatchedAsset != null && !string.IsNullOrEmpty(rec.MatchedAsset.SwNo))
                    {
                        result.SwNo = rec.MatchedAsset.SwNo;
                    }

                    switch (rec.Status)
                    {
                        case AssetReconciliationEngine.ReconciliationStatus.HardwareDrift: drift++; break;
                        case AssetReconciliationEngine.ReconciliationStatus.MatchAndMerged: merged++; break;
                        case AssetReconciliationEngine.ReconciliationStatus.ShadowIT: shadow++; break;
                        case AssetReconciliationEngine.ReconciliationStatus.MatchAndConsistent: consistent++; break;
                    }
                }
            });

            try { dgvResults.Items.Refresh(); } catch { }

            string summaryMsg = $"企业级 CMDB AI 智能对账完成（共对账 {targets.Count} 台）：" +
                                $"一致 {consistent} 台；归并 {merged} 台；漂移/私拆 {drift} 台；影子资产 {shadow} 台。";
            AppendLog(summaryMsg);

            // 弹出企业级 AI 智能对账与治理报告
            var reportDialog = new AiReconciliationReportDialog(targets, consistent, merged, drift, shadow);
            if (reportDialog.ShowDialogCentered() == true)
            {
                if (reportDialog.ActionRequested == "audit")
                {
                    BtnAuthorizedAudit_Click(sender, e);
                }
                else if (reportDialog.ActionRequested == "import")
                {
                    BtnImport_Click(sender, e);
                }
            }
        }

        private async Task<string> CompareWithLedgerAsync(MachineDiscoveryResult result)
        {
            try
            {
                // 优先按机器身份（序列号→主机名）匹配存量资产：同一台机器可能已在台账中但资产编号不同，
                // 若只按 SW_No（默认=主机名）查会误报“新资产”；未命中再回退按资产编号查。
                // 与导入去重（GetAssetByHostKeyAsync）口径一致，比对结果直接对应用户最终操作的那条存量记录。
                Asset? old = await _assetRepository.GetAssetByHostKeyAsync(result.HostName, result.HostSN, result.MacAddress)
                    ?? await _assetRepository.GetAssetBySwNoAsync(result.SwNo);
                if (old == null)
                {
                    result.HardwareChange = string.Empty;
                    return "新资产";
                }
                result.SwNo = old.SwNo; // 动态回填真实资产编号

                List<string> changes = new();
                AddChange(changes, "序列号", old.HostSN, result.HostSN);
                AddChange(changes, "品牌", old.Brand, result.Brand);
                AddChange(changes, "型号", old.Model, result.Model);
                AddChange(changes, "CPU", old.Processor, result.Processor);
                AddChange(changes, "内存", old.RAM, result.RAM);
                AddChange(changes, "硬盘", old.HardDisk, result.HardDisk);
                AddChange(changes, "操作系统", old.OS, result.OS);
                AddChange(changes, "负责人", old.OwnerName, result.OwnerName);
                AddChange(changes, "硬盘型号", old.DiskModel, result.DiskModel);
                AddChange(changes, "内存插槽", old.MemorySlots, result.MemorySlots);
                AddChange(changes, "内存类型", old.MemoryType, result.MemoryType);

                // —— 硬件变更比对（资产防盗/盘点）：内存减少 / 插槽拔除 / 硬盘序列号变更 / 硬盘型号变更 / 显卡被拔除 ——
                List<string> hardwareChanges = AssetDiscoveryService.BuildHardwareDiff(
                    old.RAM, result.RAM,
                    old.DiskSerials, result.DiskSerials,
                    old.VideoController, result.VideoController,
                    old.DiskModel, result.DiskModel,
                    old.MemorySlots, result.MemorySlots);
                result.HardwareChange = hardwareChanges.Count > 0
                    ? "🚨 " + string.Join("；", hardwareChanges)
                    : string.Empty;
                if (hardwareChanges.Count > 0)
                {
                    changes.Add("硬件变更(" + string.Join("; ", hardwareChanges) + ")");
                }

                // 纯逻辑摘要（可单测）：序列号变更→疑似换机，其余→配置变化，无差异→与台账一致
                return AssetDiscoveryService.BuildCompareSummary(changes);
            }
            catch (Exception ex)
            {
                result.HardwareChange = string.Empty;
                return "比对失败: " + ex.Message;
            }
        }

        private static void AddChange(List<string> changes, string name, string? oldValue, string? newValue)
        {
            string o = (oldValue ?? "").Trim();
            string n = (newValue ?? "").Trim();
            if (string.Equals(o, n, StringComparison.OrdinalIgnoreCase)) return;

            // 负责人自动归一化：忽略点号/空格/大小写差异（如 Jiashu.Wu vs Jiashu Wu，防格式误报）
            if (name == "负责人" && IsEquivalentOwner(o, n)) return;

            changes.Add(name + " [" + oldValue + " -> " + newValue + "]");
        }

        private static bool IsEquivalentOwner(string? a, string? b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
            string s1 = a.Trim().ToLowerInvariant().Replace(".", "").Replace(" ", "").Replace("-", "").Replace("_", "");
            string s2 = b.Trim().ToLowerInvariant().Replace(".", "").Replace(" ", "").Replace("-", "").Replace("_", "");
            return string.Equals(s1, s2, StringComparison.OrdinalIgnoreCase);
        }

        // ==================== 选择 / 软件清单 ====================

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (MachineDiscoveryResult r in GetResultsSnapshot()) r.IsSelected = true;
            try { dgvResults.Items.Refresh(); } catch { }
        }

        private void BtnClearAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (MachineDiscoveryResult r in GetResultsSnapshot()) r.IsSelected = false;
            try { dgvResults.Items.Refresh(); } catch { }
        }

        private async void BtnShowSoftware_Click(object sender, RoutedEventArgs e)
        {
            if (dgvResults.SelectedItem is not MachineDiscoveryResult result) return;

            // 优先展示本次采集到的软件；已入库资产回退查库
            List<SoftwareInfo> software = result.Software.Count > 0
                ? result.Software
                : await _softwareRepository.GetSoftwareBySwNoAsync(result.SwNo);
            if (software.Count == 0)
            {
                MessageBox.Show("该资产暂无已入库的软件记录。", "软件清单", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            new SoftwareListWindow(result.SwNo, software).ShowDialogCentered();
        }

        // ==================== 导入台账 ====================

        private async void BtnImport_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前角色为只读权限，无法执行资产入库或更新。", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            List<MachineDiscoveryResult> selected = GetResultsSnapshot().Where(x => x.IsSelected && x.Success).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请至少勾选一条采集成功的记录！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 同批结果按机器身份（序列号→主机名→IP）归一化去重：同一台机器多 IP 只入库一次
            List<MachineDiscoveryResult> distinct = selected
                .GroupBy(x => x.MachineKey, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();
            if (distinct.Count < selected.Count)
            {
                AppendLog($"检测到 {selected.Count - distinct.Count} 条重复机器记录（同一台机器多个 IP），已自动去重，实际入库 {distinct.Count} 台。");
            }

            // 🚨 全球 IT 审计防盗与减配拦截：
            // 检测勾选项中是否存在硬件缩水/私拆/调包盗窃嫌疑设备，严禁直接常规入库洗白
            List<MachineDiscoveryResult> downgrades = distinct.Where(x => x.IsUnauthorizedDowngrade).ToList();
            if (downgrades.Count > 0)
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"【安全拦截】检测到勾选入库列表中有 {downgrades.Count} 台设备存在【严重硬件私拆或非授权减配】风险：\n");
                foreach (var d in downgrades.Take(5))
                {
                    sb.AppendLine($"• 资产编号: {d.SwNo} ({d.HostName} / S/N: {d.HostSN})");
                    sb.AppendLine($"  风险明细: {d.DriftDetails}\n");
                }
                if (downgrades.Count > 5)
                {
                    sb.AppendLine($"... 等共 {downgrades.Count} 台设备\n");
                }
                sb.AppendLine("⚠️ 严密防盗守则：为杜绝高价值内存条、独显等配件被私自拔取后借由常规批量入库被“合法洗白”，系统已自动锁定并阻断常规入库。");
                sb.AppendLine("若确属正常报废拆解、原厂保修降频或合规硬件调拨，请点击【⚠️ 减配审计复核】录入审批工单号与复核主管后合规入库！");

                MessageBox.Show(sb.ToString(), "🚨 硬件防盗与非授权减配阻断", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            btnImport.IsEnabled = false;
            int added = 0, updated = 0, failed = 0;
            bool protectOwner = chkProtectOwner.IsChecked == true;
            try
            {
                foreach (MachineDiscoveryResult result in distinct)
                {
                    // 逐台隔离：单台失败（如 IP 超长截断、网络中断）只记日志并继续下一台，不卡死整批
                    try
                    {
                        // 优先按对账/手工确认的 SwNo 精确匹配，其次回退物理身份键，杜绝错覆
                        Asset? existing = (!string.IsNullOrWhiteSpace(result.SwNo) ? await _assetRepository.GetAssetBySwNoAsync(result.SwNo) : null)
                            ?? await _assetRepository.GetAssetByHostKeyAsync(result.HostName, result.HostSN, result.MacAddress);

                        if (existing != null)
                        {
                            string targetSwNo = existing.SwNo;
                            result.SwNo = targetSwNo;

                            // 台账已有同编号或同物理身份资产：用本次采集结果更新（支持勾选只更新硬件，保护使用人/部门不被覆盖）
                            string? changeSummary = await _assetRepository.UpdateAssetFromDiscoveryAsync(
                                targetSwNo, result, CurrentUser.RealName ?? "Admin", preserveOwnerAndDept: protectOwner);

                            // 同步完整模式采集到的软件清单、补丁与安全健康态（此前更新分支遗漏导致软件清单静默丢失）
                            if (result.Software.Count > 0)
                            {
                                try { await _softwareRepository.SyncSoftwareAsync(targetSwNo, result.Software); } catch { }
                            }
                            if (result.Hotfixes.Count > 0)
                            {
                                try { await _softwareRepository.SyncHotfixesAsync(targetSwNo, result.Hotfixes); } catch { }
                            }
                            if (result.SecurityHealth != null)
                            {
                                try { await _softwareRepository.SyncSecurityHealthAsync(targetSwNo, result.SecurityHealth); } catch { }
                            }

                            // 入库成功后，比对状态重置为“与台账一致”（消警闭环）
                            await _assetRepository.ApplyCompareResultAsync(targetSwNo, "与台账一致", CurrentUser.RealName ?? "Admin");
                            result.CompareResult = "与台账一致";
                            result.HardwareChange = string.Empty;

                            if (changeSummary != null) { updated++; }
                            else { AppendLog($"跳过 {result.Host}（{targetSwNo}）：台账记录不存在或已删除"); }
                            continue;
                        }

                        // 防御空 SwNo 及与回收站软删除记录主键冲突（SQL 2627）
                        string insertSwNo = string.IsNullOrWhiteSpace(result.SwNo)
                            ? (!string.IsNullOrWhiteSpace(result.HostName) ? result.HostName.Trim() : result.Host.Trim())
                            : result.SwNo.Trim();
                        if (await _assetRepository.IsSwNoExistsAsync(insertSwNo))
                        {
                            insertSwNo = $"{insertSwNo}-{DateTime.Now:MMddHHmm}";
                            AppendLog($"[主键避让] 编号 {result.SwNo} 存在于回收站，已自动分配新编号 {insertSwNo}");
                        }
                        result.SwNo = insertSwNo;

                        // 资产主表 + 软件清单在同一事务内入库，任一步失败整体回滚
                        bool ok = await _assetRepository.AddAssetWithSoftwareAsync(new Asset
                        {
                            SwNo = result.SwNo,
                            // 入库前可在表格直接微调：用户编辑过的「厂区」单元格优先；
                            // 其次 AD 反查出的厂区；再次当前厂区管辖域；最后回退顶部手动厂区输入
                            Site = !string.IsNullOrEmpty(result.Site) ? result.Site.Trim()
                                : (!string.IsNullOrEmpty(result.AdSite) ? result.AdSite
                                : (!string.IsNullOrEmpty(CurrentUser.ScopedSite) ? CurrentUser.ScopedSite : txtSite.Text.Trim())),
                            Department = result.AdDepartment,
                            DeviceType = result.DeviceType,
                            Brand = result.Brand,
                            Model = result.Model,
                            OwnerName = !string.IsNullOrEmpty(result.AdDisplayName) ? result.AdDisplayName : result.OwnerName,
                            HostSN = result.HostSN,
                            HostName = result.HostName,
                            Processor = result.Processor,
                            RAM = result.RAM,
                            HardDisk = result.HardDisk,
                            OS = result.OS,
                            Antivirus = result.Antivirus,
                            IPAddress = result.IPAddress,
                            MacAddress = result.MacAddress,
                            DiskType = result.DiskInterfaceType,
                            DiskModel = result.DiskModel,
                            MemoryType = result.MemoryType,
                            MemorySlots = result.MemorySlots,
                            MemoryDetail = result.MemoryDetail,
                            Monitor = result.Monitor,
                            Battery = result.BatteryHealth,
                            LastBoot = result.LastBootTime,
                            DiskSerials = result.DiskSerials,
                            VideoController = result.VideoController,
                            InTune = result.InTune,
                            Automox = result.Automox,
                            AutomoxRemark = result.AutomoxRemark,
                            CanupgradeToWin11 = result.CanupgradeToWin11,
                            UpgradeToWin11Remark = result.UpgradeToWin11Remark,
                            SecurityBaseline = result.SecurityBaseline,
                            HardwareIntegrityRate = result.HardwareIntegrityRate > 0 ? result.HardwareIntegrityRate : 100,
                            UsbHistories = result.UsbHistories,
                            BuyDate = string.Empty,
                            // 新采集设备默认「闲置」：未分配负责人/部门，规避“在用必填人/部门”不变量；与网络扫描入库默认口径一致
                            Status = AssetStatus.InStock
                        }, result.Software, CurrentUser.RealName ?? "Admin");

                        if (!ok) { failed++; continue; }
                        added++;
                        if (result.Hotfixes.Count > 0)
                        {
                            try { await _softwareRepository.SyncHotfixesAsync(result.SwNo, result.Hotfixes); } catch { }
                        }
                        if (result.SecurityHealth != null)
                        {
                            try { await _softwareRepository.SyncSecurityHealthAsync(result.SwNo, result.SecurityHealth); } catch { }
                        }
                        result.CompareResult = "与台账一致";
                        await _assetRepository.ApplyCompareResultAsync(result.SwNo, "与台账一致", CurrentUser.RealName ?? "Admin");
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        AppendLog($"入库失败 {result.Host}（{result.SwNo}）：{ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "导入失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnImport.IsEnabled = GetResultsSnapshot().Any(x => x.IsSelected && x.Success);
                lblStatus.Text = $"导入结果：新增 {added} · 更新 {updated} · 失败 {failed}";
                UpdateStatBadges();
            }
        }

        private async void BtnAuthorizedAudit_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前角色为只读权限，无法执行减配审计复核入库。", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            List<MachineDiscoveryResult> selected = GetResultsSnapshot().Where(x => x.IsSelected && x.Success).ToList();
            List<MachineDiscoveryResult> downgrades = selected.Where(x => x.IsUnauthorizedDowngrade).ToList();

            // 若勾选项中无异常但全部结果中有，提示用户自动选定待审计的异常设备
            if (downgrades.Count == 0)
            {
                var allDowngrades = GetResultsSnapshot().Where(x => x.Success && x.IsUnauthorizedDowngrade).ToList();
                if (allDowngrades.Count == 0)
                {
                    MessageBox.Show("当前采集列表中未检测到任何硬件缩水、独显拆除或异常减配设备，无需执行审计复核，可直接点击【批量入库】。",
                        "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                downgrades = allDowngrades;
            }

            var dlg = new HardwareAuditDialog(downgrades);
            if (dlg.ShowDialogCentered() != true) return;

            btnAuthorizedAudit.IsEnabled = false;
            int auditedCount = 0;
            bool protectOwner = chkProtectOwner.IsChecked == true;

            try
            {
                foreach (var result in downgrades)
                {
                    try
                    {
                        Asset? existing = await _assetRepository.GetAssetByHostKeyAsync(result.HostName, result.HostSN, result.MacAddress)
                            ?? (await _assetRepository.IsSwNoExistsAsync(result.SwNo) ? await _assetRepository.GetAssetBySwNoAsync(result.SwNo) : null);

                        if (existing != null)
                        {
                            string targetSwNo = existing.SwNo;
                            result.SwNo = targetSwNo;

                            await _assetRepository.UpdateAssetFromDiscoveryAsync(
                                targetSwNo, result, CurrentUser.RealName ?? "Admin",
                                preserveOwnerAndDept: protectOwner,
                                auditTicket: dlg.TicketNo,
                                auditApprover: dlg.Approver,
                                auditReason: dlg.Reason);

                            await _assetRepository.ApplyCompareResultAsync(targetSwNo, "与台账一致", CurrentUser.RealName ?? "Admin");
                            result.CompareResult = "与台账一致";
                            result.HardwareChange = string.Empty;
                            result.IsUnauthorizedDowngrade = false;
                            auditedCount++;
                        }
                    }
                    catch (Exception ex)
                    {
                        AppendLog($"[审计复核失败] 设备 {result.Host}（{result.SwNo}）: {ex.Message}");
                    }
                }

                AppendLog($"[硬件减配审计通过] 已核准 {auditedCount} 台设备减配入库，工单号: {dlg.TicketNo}，核准人: {dlg.Approver}，事由: {dlg.Reason}");
                MessageBox.Show($"成功完成 {auditedCount} 台减配设备的合规审计入库！\n审批工单与变更痕迹已写入系统不可篡改日志。",
                    "减配审计完成", MessageBoxButton.OK, MessageBoxImage.Information);
                try { dgvResults.Items.Refresh(); } catch { }
                UpdateStatBadges();
            }
            finally
            {
                btnAuthorizedAudit.IsEnabled = true;
            }
        }

        // ==================== 导出 ====================

        private List<MachineDiscoveryResult> ExportRows()
        {
            List<MachineDiscoveryResult> rows = GetResultsSnapshot().Where(x => x.Success).ToList();
            if (rows.Count == 0)
            {
                MessageBox.Show("没有可导出的成功结果。", "导出", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            return rows;
        }

        private static readonly string[] ExportHeaders =
        {
            "主机", "资产编号", "设备类型", "品牌", "型号", "序列号", "主机名",
            "CPU", "内存", "硬盘", "操作系统", "防毒软件", "负责人", "软件数"
        };

        private static readonly (string Header, Func<MachineDiscoveryResult, string> Get)[] ExportColumns =
        {
            ("主机", r => r.Host), ("资产编号", r => r.SwNo), ("设备类型", r => r.DeviceType),
            ("品牌", r => r.Brand), ("型号", r => r.Model), ("序列号", r => r.HostSN),
            ("主机名", r => r.HostName), ("IP 地址", r => r.IPAddress), ("MAC 地址", r => r.MacAddress),
            ("CPU", r => r.Processor), ("内存", r => r.RAM), ("硬盘", r => r.HardDisk),
            ("硬盘类型", r => r.DiskInterfaceType), ("操作系统", r => r.OS), ("上次开机", r => r.LastBootTime),
            ("防毒软件", r => r.Antivirus), ("安全基线", r => r.SecurityBaseline), ("电池", r => r.BatteryHealth), ("显示器", r => r.Monitor),
            ("硬件变更", r => r.HardwareChange), ("负责人", r => r.OwnerName), ("软件数", r => r.SoftwareCount.ToString())
        };

        private void BtnExportCsv_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            List<MachineDiscoveryResult> rows = ExportRows();
            if (rows.Count == 0) return;

            SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"asset-discovery-{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                // 流式逐行写出（带 UTF-8 BOM，Excel 完美兼容中文）
                using (StreamWriter sw = new StreamWriter(dialog.FileName, false, CsvUtils.Utf8Bom))
                {
                    sw.WriteLine(string.Join(",", ExportColumns.Select(c => CsvEscape(c.Header))));
                    foreach (MachineDiscoveryResult row in rows)
                    {
                        sw.WriteLine(string.Join(",", ExportColumns.Select(c => CsvEscape(c.Get(row)))));
                    }
                }
                MessageBox.Show("CSV 导出成功。", "导出", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExportExcel_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            List<MachineDiscoveryResult> rows = ExportRows();
            if (rows.Count == 0) return;

            SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "Excel 文件 (*.xlsx)|*.xlsx",
                FileName = $"asset-discovery-{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                using XLWorkbook workbook = new XLWorkbook();
                IXLWorksheet sheet = workbook.Worksheets.Add("Discovery");
                for (int c = 0; c < ExportColumns.Length; c++)
                {
                    sheet.Cell(1, c + 1).Value = ExportColumns[c].Header;
                    sheet.Cell(1, c + 1).Style.Font.Bold = true;
                }
                for (int r = 0; r < rows.Count; r++)
                {
                    for (int c = 0; c < ExportColumns.Length; c++)
                    {
                        sheet.Cell(r + 2, c + 1).Value = ExportColumns[c].Get(rows[r]);
                    }
                }
                sheet.SheetView.FreezeRows(1);
                sheet.Columns().AdjustToContents();
                workbook.SaveAs(dialog.FileName);
                MessageBox.Show("Excel 导出成功。", "导出", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>导出完整报告：包含全部主机（成功+失败），列有主机/主机名/在线状态/比对结果/失败原因。</summary>
        private void BtnExportReport_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            var snapshot = GetResultsSnapshot();
            if (snapshot.Count == 0)
            {
                MessageBox.Show("暂无采集结果，请先执行采集。", "导出报告", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"asset-report-{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                // 流式逐行写出（带 UTF-8 BOM，Excel 完美兼容中文）
                using (StreamWriter sw = new StreamWriter(dialog.FileName, false, CsvUtils.Utf8Bom))
                {
                    sw.WriteLine(string.Join(",", AssetDiscoveryService.ReportHeaders.Select(CsvEscape)));
                    foreach (MachineDiscoveryResult row in snapshot.OrderBy(x => x.Host))
                    {
                        sw.WriteLine(string.Join(",", AssetDiscoveryService.BuildReportRow(row).Select(CsvEscape)));
                    }
                }
                MessageBox.Show("报告已导出（含失败主机与原因）。", "导出报告", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>生成「目标机 WMI 放行」批处理脚本：筛选 RPC 不可达主机，可下发到目标机执行</summary>
        private void BtnWmiScript_Click(object sender, RoutedEventArgs e)
        {
            BtnWmiScriptForHost_Click(sender, e);
        }

        /// <summary>右键疑难排查：针对当前选中的主机（或全部不可达主机）导出单机修复脚本</summary>
        private async void BtnWmiScriptForHost_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();

            MachineDiscoveryResult? selected = dgvResults.SelectedItem as MachineDiscoveryResult;
            List<string> rpcFailedHosts = AssetDiscoveryService.GetRpcFailedHosts(GetResultsSnapshot());
            List<string> targetHosts = new List<string>();

            if (selected != null)
            {
                if (selected.Success)
                {
                    var ans = MessageBox.Show(
                        $"主机 [{selected.Host}] 已成功完成采集，WMI/RPC 通信完全正常，通常无需执行放行脚本。\n\n是否仍要为该主机导出单机备用修复脚本？",
                        "提示", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (ans != MessageBoxResult.Yes) return;
                    targetHosts.Add(selected.Host);
                }
                else
                {
                    if (rpcFailedHosts.Count > 1)
                    {
                        var ans = MessageBox.Show(
                            $"当前选中主机 [{selected.Host}] 采集失败（{selected.FailureCategory}）。\n当前列表中共有 {rpcFailedHosts.Count} 台主机 RPC 不可达。\n\n• 点击【是 (Yes)】：仅为当前主机 [{selected.Host}] 导出修复脚本\n• 点击【否 (No)】：将全量 {rpcFailedHosts.Count} 台不可达主机一并打包导出\n• 点击【取消 (Cancel)】：取消本次导出",
                            "导出 WMI 修复脚本", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                        if (ans == MessageBoxResult.Cancel) return;
                        if (ans == MessageBoxResult.Yes) targetHosts.Add(selected.Host);
                        else targetHosts.AddRange(rpcFailedHosts);
                    }
                    else
                    {
                        targetHosts.Add(selected.Host);
                    }
                }
            }
            else
            {
                if (rpcFailedHosts.Count == 0)
                {
                    MessageBox.Show("当前结果列表中没有 RPC 不可达（需放行 WMI）的主机。\n若已在域控配置 GPO 策略，通常无需任何单机脚本。",
                        "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                targetHosts.AddRange(rpcFailedHosts);
            }

            string script = AssetDiscoveryService.BuildWmiEnableScriptForHosts(targetHosts);
            if (string.IsNullOrWhiteSpace(script))
            {
                MessageBox.Show("未能生成有效的放行脚本内容。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "批处理脚本 (*.bat)|*.bat",
                FileName = targetHosts.Count == 1
                    ? $"wmi-repair-{targetHosts[0].Replace(':', '_').Replace('/', '_').Replace('\\', '_')}-{DateTime.Now:yyyyMMdd_HHmmss}.bat"
                    : $"wmi-enable-{DateTime.Now:yyyyMMdd_HHmmss}.bat"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                File.WriteAllText(dialog.FileName, script, AssetDiscoveryService.WmiScriptEncoding);
                AppendLog($"WMI 修复脚本已生成 ({targetHosts.Count} 台主机): " + dialog.FileName);

                // P3-2 WMI 脚本执行审计：记录谁/何时/对哪些主机生成了脚本及保存路径（失败仅记日志，不影响主流程）
                try
                {
                    await _assetRepository.CreateWmiScriptLogAsync("导出", targetHosts.Count, string.Join(", ", targetHosts),
                        dialog.FileName, CurrentUser.RealName ?? "Admin");
                    AppendLog($"已记录脚本审计：{targetHosts.Count} 台主机（可在「历史与统计 ▾ → WMI 脚本审计历史」查看/标记已执行）");
                }
                catch (Exception logEx)
                {
                    AppendLog("脚本审计记录写入失败（不影响生成）: " + logEx.Message);
                }

                MessageBox.Show($"WMI 修复脚本已生成（针对 {targetHosts.Count} 台主机）。\n\n• 方式一：将脚本复制到目标机，右键以管理员身份运行；\n• 方式二：已入域设备更推荐在域控配置 GPO 集中放行（免去单机跑脚本）。",
                    "生成 WMI 修复脚本", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "生成失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>P3-2 打开 WMI 脚本审计记录窗口（生成/导出/执行回填）</summary>
        private void BtnWmiScriptAudit_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            new WmiScriptAuditWindow().ShowDialogCentered(this);
        }

        /// <summary>企业 AD 域 GPO 集中放行指引窗口</summary>
        private void BtnGpoGuide_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            new AdGpoGuideWindow().ShowDialogCentered(this);
        }

        // ==================== AD 域同步 ====================

        /// <summary>从 AD 域同步：按厂区 OU 树形勾选计算机，确定后合并进主机列表</summary>
        private void BtnAdSync_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            AdOuSyncWindow win = new AdOuSyncWindow();
            if (win.ShowDialogCentered() == true && win.SelectedHosts != null && win.SelectedHosts.Count > 0)
            {
                HashSet<string> lines = new HashSet<string>(Hosts(), StringComparer.OrdinalIgnoreCase);
                foreach (string host in win.SelectedHosts)
                {
                    if (!string.IsNullOrWhiteSpace(host)) lines.Add(host.Trim());
                }
                txtHosts.Text = string.Join("\n", lines);
                AppendLog($"已从 AD 域同步 {win.SelectedHosts.Count} 台计算机到主机列表（按 OU 勾选）。");
                lblStatus.Text = $"AD 同步完成：主机列表共 {lines.Count} 台。";
            }
        }

        /// <summary>RFC4180 转义 + Excel 公式注入防护（统一走 CsvUtils，可单元测试）</summary>
        private static string CsvEscape(string value) => CsvUtils.Escape(value);

        // ==================== 日志 ====================

        /// <summary>
        /// 采集会话日志落盘（P3 #26）：每次采集/重采/巡检结束，把窗口日志全量写入 Logs\目录一份独立文件，
        /// 供事后追溯逐台成败/重试/比对明细（error.log 只记异常，本文件记过程）。落盘失败不影响主流程。
        /// </summary>
        private void SaveSessionLog(string kind)
        {
            try
            {
                string header = $"会话时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}｜采集模式：{_collectMode}｜并发：{_maxConcurrency}\n";
                string? path = AppLogger.WriteSessionLog(kind, header + txtLog.Text);
                if (path != null)
                {
                    AppendLog($"[日志] 采集会话日志已保存：{path}");
                }
            }
            catch { /* 日志落盘失败不影响主流程 */ }
        }

        private void AppendLog(string line)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => AppendLog(line)));
                return;
            }
            if (txtLog.Text.Length > 20000) txtLog.Clear();
            txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss ") + line + Environment.NewLine);
            txtLog.ScrollToEnd();
        }

        /// <summary>日志栏抽屉式展开/收起：默认 42px，展开 136px。</summary>
        private void BtnToggleLog_Click(object sender, RoutedEventArgs e)
        {
            bool expanded = txtLog.Height > 56;
            if (expanded)
            {
                txtLog.Height = 42;
                btnToggleLog.Content = "展开日志 ▲";
            }
            else
            {
                txtLog.Height = 136;
                btnToggleLog.Content = "收起日志 ▼";
            }
            txtLog.ScrollToEnd();
        }

        /// <summary>清空当前窗口采集日志（不影响已落盘的会话日志文件）。</summary>
        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            txtLog.Clear();
        }
        private void MiCopyIp_Click(object sender, RoutedEventArgs e)
        {
            if (dgvResults.SelectedItem is MachineDiscoveryResult r && !string.IsNullOrEmpty(r.IPAddress))
            {
                try { Clipboard.SetText(r.IPAddress); } catch { }
            }
        }

        private void MiCopyMac_Click(object sender, RoutedEventArgs e)
        {
            if (dgvResults.SelectedItem is MachineDiscoveryResult r && !string.IsNullOrEmpty(r.MacAddress))
            {
                try { Clipboard.SetText(r.MacAddress); } catch { }
            }
        }

        private void MiCopySn_Click(object sender, RoutedEventArgs e)
        {
            if (dgvResults.SelectedItem is MachineDiscoveryResult r)
            {
                string text = !string.IsNullOrEmpty(r.HostSN) ? r.HostSN : r.HostName;
                if (!string.IsNullOrEmpty(text))
                {
                    try { Clipboard.SetText(text); } catch { }
                }
            }
        }

        private async void MiTransferToNetworkDevice_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前角色为只读权限，无法转入网络设备台账。", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (dgvResults.SelectedItem is not MachineDiscoveryResult r) return;
            string ip = !string.IsNullOrEmpty(r.IPAddress) ? r.IPAddress.Split(';')[0].Trim() : r.Host;
            string name = !string.IsNullOrEmpty(r.HostName) ? r.HostName : "未命名网络设备";
            string mac = r.MacAddress ?? "";

            MessageBoxResult ask = MessageBox.Show(
                $"确定要将目标【{name} ({ip})】作为网络设备/打印机直接建档入库吗？",
                "转入网络设备台账", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ask != MessageBoxResult.Yes) return;

            var (ok, swNo, reason) = await _assetRepository.AddDiscoveredNetworkDeviceAsync(
                ip, name, mac, CurrentUser.RealName ?? "Admin", "网络设备", r.Brand, r.Model,
                targetSwNo: !string.IsNullOrWhiteSpace(r.SwNo) ? r.SwNo : null);

            if (ok)
            {
                string actionText = reason.Contains("归并") ? "已同名归并更新至现有资产" : "已成功转入网络设备台账";
                MessageBox.Show($"✓ {actionText}！资产编号：【{swNo}】（{reason}）", "操作成功",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show($"转入失败：{reason}", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}
