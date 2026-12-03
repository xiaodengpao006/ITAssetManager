using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClosedXML.Excel;
using ITAssetManager;
using ITAssetManager.Wpf.Services;
using ITAssetManager.Wpf.Utils;

using System.ComponentModel;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// IT 运维导航与核心网站/设备 SLA 监控大厅：
    /// 涵盖 自动Ping与HTTP双协议健康巡检、SLA 可用率指标统计、离线发生时间与持续时长精准记录、
    /// 导航卡片/SLA考核看板双视图、故障离线履历追溯与 Excel 报表导出。
    /// </summary>
    public partial class OpsNavigationWindow : Window, INotifyPropertyChanged, IWorkbenchLifecycle
    {
        private readonly OpsNavigationRepository _repo = new();
        private readonly ObservableCollection<OpsNavigationItem> _items = new();
        private readonly List<OpsNavigationItem> _allItems = new();
        private readonly ObservableCollection<OpsNavOutageLog> _recentEvents = new();
        private readonly ObservableCollection<OpsNavigationItem> _topLatencyItems = new();
        private string _activeKpiFilter = "all";
        private readonly DispatcherTimer _searchTimer;
        private readonly DispatcherTimer _autoPingTimer;
        private readonly DispatcherTimer _secondTicker;
        private string _currentCategory = "全部";
        private bool _isViewLoaded = false;
        private CancellationTokenSource? _pingCts;
        private bool _isChecking = false;
        private int _intervalSeconds = 30;
        private int _countdown = 30;

        private int _navColumns = 4;
        public int NavColumns
        {
            get => _navColumns;
            set
            {
                if (_navColumns != value)
                {
                    _navColumns = value;
                    OnPropertyChanged(nameof(NavColumns));
                }
                ApplyColumnsToGrid(value);
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string propertyName)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        private string _cardDensityMode = "auto"; // "auto", "4", "5"

        /// <summary>
        /// 直接控制内部 UniformGrid 的 Columns 列数，消除 SPA 模式下 RelativeSource AncestorType=Window 失效的问题
        /// </summary>
        private void ApplyColumnsToGrid(int cols)
        {
            if (cols < 1) cols = 1;
            if (icNavList != null)
            {
                var ug = UiHelper.FindVisualChild<UniformGrid>(icNavList);
                if (ug != null)
                {
                    ug.Columns = cols;
                }
            }
        }

        /// <summary>
        /// 4-5 列自适应与固定列数重算逻辑（聚焦 1080p 标准分辨率打造最佳信息密度）
        /// </summary>
        private void RecalculateColumns(double width)
        {
            if (_cardDensityMode == "4")
            {
                NavColumns = 4;
                return;
            }
            if (_cardDensityMode == "5")
            {
                NavColumns = 5;
                return;
            }

            // 自适应断点：标准 1080p 窗口/全屏下稳定呈现 4 到 5 列，彻底消除松散与过大留白
            double w = width - 36;
            int cols = 4;
            if (w >= 1480) cols = 5;
            else if (w >= 1140) cols = 4;
            else if (w >= 820) cols = 3;
            else cols = 2;

            NavColumns = cols;
        }

        private void SvCardView_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            RecalculateColumns(e.NewSize.Width);
        }

        private void Density_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag)
            {
                _cardDensityMode = tag;
                double w = (svCardView != null && svCardView.ActualWidth > 0) ? svCardView.ActualWidth : ActualWidth;
                RecalculateColumns(w > 0 ? w : 1280);
                ApplyColumnsToGrid(NavColumns);
            }
        }

        private static readonly HttpClient _httpClient = new(new System.Net.Http.SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            AllowAutoRedirect = false,
            SslOptions = new System.Net.Security.SslClientAuthenticationOptions
            {
                // 仅对内网私网/环回管理口容忍自签名证书，公网目标严格校验 TLS 证书链
                RemoteCertificateValidationCallback = (sender, _, _, errors) =>
                {
                    if (errors == System.Net.Security.SslPolicyErrors.None) return true;
                    string? targetHost = (sender as System.Net.Security.SslStream)?.TargetHostName;
                    return IsPrivateOrLocalHost(targetHost);
                }
            }
        })
        {
            Timeout = TimeSpan.FromSeconds(3)
        };

        private readonly ConcurrentDictionary<int, byte> _probingIds = new();
        private readonly Dictionary<int, (int ConsecutiveFailures, bool HasAlerted, List<HeartbeatTick> Heartbeats)> _runtimeState = new();

        private static bool IsPrivateOrLocalHost(string? host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)) return true;
            if (!System.Net.IPAddress.TryParse(host, out var ip)) return false;
            if (System.Net.IPAddress.IsLoopback(ip)) return true;
            byte[] b = ip.GetAddressBytes();
            if (b.Length == 4)
            {
                return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
            }
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal;
        }

        private static SolidColorBrush FreezeBrush(byte a, byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        private static readonly SolidColorBrush BrushDangerBg = FreezeBrush(0x18, 0xEF, 0x44, 0x44);
        private static readonly SolidColorBrush BrushDangerBorder = FreezeBrush(0x44, 0xEF, 0x44, 0x44);
        private static readonly SolidColorBrush BrushDangerFg = FreezeBrush(0xFF, 0xEF, 0x44, 0x44);
        private static readonly SolidColorBrush BrushOkBg = FreezeBrush(0x12, 0x10, 0xB9, 0x81);
        private static readonly SolidColorBrush BrushOkBorder = FreezeBrush(0x33, 0x10, 0xB9, 0x81);
        private static readonly SolidColorBrush BrushOkFg = FreezeBrush(0xFF, 0x10, 0xB9, 0x81);
        private static readonly SolidColorBrush BrushMutedFg = FreezeBrush(0xFF, 0x64, 0x74, 0x8B);
        private static readonly SolidColorBrush BrushPausedDot = FreezeBrush(0xFF, 0x94, 0xA3, 0xB8);
        private static readonly SolidColorBrush BrushToastOk = FreezeBrush(0xFF, 0x38, 0xBD, 0xF8);
        private static readonly SolidColorBrush BrushToastWarn = FreezeBrush(0xFF, 0xF5, 0x9E, 0x0B);

        private bool _isViewVisible;
        private bool _isDisposed;

        public OpsNavigationWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            if (gridRoot != null) gridRoot.DataContext = this;
            icNavList.ItemsSource = _items;
            icPulseMonitors.ItemsSource = _items;
            dgvSla.ItemsSource = _items;
            if (icTopLatency != null) icTopLatency.ItemsSource = _topLatencyItems;
            if (icRecentEvents != null) icRecentEvents.ItemsSource = _recentEvents;

            icNavList.Loaded += (_, _) =>
            {
                _ = Dispatcher.InvokeAsync(() => ApplyColumnsToGrid(NavColumns), DispatcherPriority.Loaded);
            };

            _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
            _searchTimer.Tick += (_, _) =>
            {
                _searchTimer.Stop();
                ApplyFilter();
                UpdateKpiDisplay();
            };

            // 1 秒秒级计时器：实时更新掉线持续时间显示与巡检倒计时
            _secondTicker = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _secondTicker.Tick += (_, _) =>
            {
                if (_countdown > 0)
                {
                    _countdown--;
                    if (chkAutoPing.IsChecked == true && lblCountdown != null)
                    {
                        lblCountdown.Text = $"下次巡检: {_countdown}秒";
                    }
                    else if (lblCountdown != null)
                    {
                        lblCountdown.Text = "";
                    }
                }

                foreach (var item in _items)
                {
                    if (item.NetStatus == "离线")
                    {
                        item.RefreshDuration();
                    }
                }

                foreach (var ev in _recentEvents)
                {
                    if (!ev.RecoveredAt.HasValue)
                    {
                        ev.RefreshDuration();
                    }
                }
            };
            // 自动巡检定时器（默认 30 秒）
            _autoPingTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _autoPingTimer.Tick += async (_, _) =>
            {
                if (_isDisposed || !_isViewVisible) return;
                if (chkAutoPing.IsChecked == true && !_isChecking)
                {
                    _countdown = _intervalSeconds;
                    try { await RunHealthCheckBatchAsync(); }
                    catch (Exception ex) { AppLogger.Warn("OpsNavigationWindow._autoPingTimer.Tick", ex); }
                }
            };

            // SPA 工作台与窗口视图可见性联动：不可见时自动休眠暂停定时器与探活，切回时自动唤醒
            if (Content is FrameworkElement rootElement)
            {
                rootElement.Loaded += (_, _) => _isViewLoaded = true;
                rootElement.IsVisibleChanged += RootElement_IsVisibleChanged;
            }
        }

        /// <summary>
        /// 平滑切换当前视图模式（card / pulse / grid）
        /// </summary>
        public void SwitchToView(string viewMode)
        {
            Dispatcher.Invoke(() =>
            {
                if (string.Equals(viewMode, "pulse", StringComparison.OrdinalIgnoreCase))
                {
                    if (rbViewPulse != null) rbViewPulse.IsChecked = true;
                }
                else if (string.Equals(viewMode, "grid", StringComparison.OrdinalIgnoreCase))
                {
                    if (rbViewGrid != null) rbViewGrid.IsChecked = true;
                }
                else
                {
                    if (rbViewCard != null) rbViewCard.IsChecked = true;
                }
            });
        }

        /// <summary>
        /// 支持鼠标侧键与导航后退：若在心跳脉冲或矩阵大盘视图，返回门户总览卡片
        /// </summary>
        public bool HandleInternalBack()
        {
            if (rbViewCard != null && rbViewCard.IsChecked != true)
            {
                SwitchToView("card");
                return true;
            }
            return false;
        }

        /// <summary>
        /// 支持以指定初始视图模式打开（card / pulse / grid）
        /// </summary>
        public OpsNavigationWindow(string defaultView) : this()
        {
            SwitchToView(defaultView);
        }

        private void RootElement_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_isDisposed) return;
            if (e.NewValue is bool isVisible)
            {
                _isViewVisible = isVisible;
                if (isVisible)
                {
                    _isViewLoaded = true;
                    _secondTicker.Start();
                    if (chkAutoPing?.IsChecked == true)
                    {
                        _autoPingTimer.Start();
                    }
                }
                else
                {
                    _autoPingTimer.Stop();
                    _secondTicker.Stop();
                    _searchTimer.Stop();
                    CancelAndDisposePingCts();
                }
            }
        }

        public void OnActivated()
        {
            if (_isDisposed) return;
            _isViewVisible = true;
            if (_isViewLoaded)
            {
                _countdown = _intervalSeconds;
                if (chkAutoPing?.IsChecked == true && lblCountdown != null)
                {
                    lblCountdown.Text = $"下次巡检: {_countdown}秒";
                }
                _secondTicker.Start();
                if (chkAutoPing?.IsChecked == true) _autoPingTimer.Start();
            }
        }

        public void OnDeactivated()
        {
            _isViewVisible = false;
            _autoPingTimer.Stop();
            _secondTicker.Stop();
            _searchTimer.Stop();
            CancelAndDisposePingCts();
        }

        public void DisposeWorkbench()
        {
            _isDisposed = true;
            OnDeactivated();
            var toastCts = Interlocked.Exchange(ref _inAppToastCts, null);
            try { toastCts?.Cancel(); } catch { }
            toastCts?.Dispose();
        }

        private void CancelAndDisposePingCts()
        {
            var cts = Interlocked.Exchange(ref _pingCts, null);
            try { cts?.Cancel(); } catch (ObjectDisposedException) { }
            cts?.Dispose();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _isViewLoaded = true;
            _isViewVisible = true;
            await LoadDataAsync();
            if (_isDisposed || !_isViewVisible) return;

            _ = Dispatcher.InvokeAsync(() =>
            {
                double w = (svCardView != null && svCardView.ActualWidth > 0) ? svCardView.ActualWidth : ActualWidth;
                RecalculateColumns(w > 0 ? w : 1280);
                ApplyColumnsToGrid(NavColumns);
            }, DispatcherPriority.Loaded);

            // 自动化冒烟/截图模式跳过后台自动探活，避免离线样本引发无谓超时与按钮状态抖动
            if (App.IsTestMode) return;

            _secondTicker.Start();
            if (chkAutoPing.IsChecked == true)
            {
                _autoPingTimer.Start();
                await Task.Delay(1000);
                if (!_isDisposed && _isViewVisible && chkAutoPing.IsChecked == true && !_isChecking)
                {
                    await RunHealthCheckBatchAsync();
                }
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            DisposeWorkbench();
        }

        private async Task LoadDataAsync()
        {
            try
            {
                // 全量拉取有效监控资产至内存，分类/置顶/搜索全部内存过滤，杜绝切换过滤导致未显示节点停止巡检与心跳丢失
                List<OpsNavigationItem> list = await _repo.GetNavItemsAsync("", "", false);

                // 先将当前内存中的运行时状态归档至 _runtimeState，防止被过滤隐藏后丢失防抖计数与心跳序列
                foreach (var existing in _allItems)
                {
                    _runtimeState[existing.NavId] = (
                        existing.ConsecutiveFailures,
                        existing.HasAlertedThisOutage,
                        existing.Heartbeats.ToList());
                }

                _allItems.Clear();
                foreach (var item in list)
                {
                    if (_runtimeState.TryGetValue(item.NavId, out var prev))
                    {
                        item.ConsecutiveFailures = prev.ConsecutiveFailures;
                        item.HasAlertedThisOutage = prev.HasAlerted;
                        item.Heartbeats.Clear();
                        foreach (var tick in prev.Heartbeats)
                        {
                            item.Heartbeats.Add(tick);
                        }
                    }
                    else
                    {
                        item.InitializeHeartbeats(28);
                    }
                    _allItems.Add(item);
                }

                ApplyFilter();
                UpdateKpiDisplay();
                await RefreshNocDashboardAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载运维导航数据失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ApplyFilter()
        {
            IEnumerable<OpsNavigationItem> query = _allItems;

            if (_currentCategory == "置顶")
            {
                query = query.Where(x => x.IsPinned);
            }
            else if (!string.IsNullOrWhiteSpace(_currentCategory) && _currentCategory != "全部" && _currentCategory != "全部系统")
            {
                query = query.Where(x => string.Equals(x.Category, _currentCategory, StringComparison.OrdinalIgnoreCase));
            }

            string searchKey = txtSearch?.Text?.Trim() ?? string.Empty;
            if (!string.IsNullOrEmpty(searchKey))
            {
                query = query.Where(x =>
                    (!string.IsNullOrEmpty(x.Title) && x.Title.Contains(searchKey, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(x.Url) && x.Url.Contains(searchKey, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(x.IpAddress) && x.IpAddress.Contains(searchKey, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(x.Description) && x.Description.Contains(searchKey, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(x.Username) && x.Username.Contains(searchKey, StringComparison.OrdinalIgnoreCase)));
            }

            if (_activeKpiFilter == "online")
            {
                query = query.Where(x => x.NetStatus == "在线");
            }
            else if (_activeKpiFilter == "offline")
            {
                query = query.Where(x => x.NetStatus == "离线");
            }

            var result = query.ToList();
            _items.Clear();
            foreach (var item in result)
            {
                _items.Add(item);
            }

            UpdateKpiFilterVisuals();
            _ = Dispatcher.InvokeAsync(() => ApplyColumnsToGrid(NavColumns), DispatcherPriority.Loaded);
        }

        private void KpiCard_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Border card || card.Tag is not string tag) return;
            e.Handled = true;

            switch (tag)
            {
                case "all":
                    _activeKpiFilter = "all";
                    ApplyFilter();
                    UpdateKpiDisplay();
                    break;
                case "online":
                    _activeKpiFilter = (_activeKpiFilter == "online") ? "all" : "online";
                    ApplyFilter();
                    UpdateKpiDisplay();
                    break;
                case "offline":
                    _activeKpiFilter = (_activeKpiFilter == "offline") ? "all" : "offline";
                    ApplyFilter();
                    UpdateKpiDisplay();
                    break;
                case "sla":
                    rbViewGrid.IsChecked = true;
                    // 可用率升序排序：让掉线率高、可用率低的故障节点置顶排查
                    var sorted = _items.OrderBy(x => x.UptimePercent).ToList();
                    _items.Clear();
                    foreach (var it in sorted) _items.Add(it);
                    break;
                case "auto_ping":
                    chkAutoPing.IsChecked = !(chkAutoPing.IsChecked == true);
                    break;
            }
        }

        private void UpdateKpiFilterVisuals()
        {
            if (cardKpiTotal == null || cardKpiOnline == null || cardKpiOffline == null) return;

            var defaultBorder = TryFindResource("BrushBorder") as Brush ?? TryFindResource("BorderBrush") as Brush ?? Brushes.SlateGray;
            var primaryBrush = TryFindResource("BrushPrimary") as Brush ?? Brushes.RoyalBlue;

            // 全部
            bool isAll = _activeKpiFilter == "all";
            if (lblKpiFilterTotal != null) lblKpiFilterTotal.Visibility = isAll ? Visibility.Visible : Visibility.Collapsed;
            cardKpiTotal.BorderBrush = isAll ? primaryBrush : defaultBorder;
            cardKpiTotal.BorderThickness = new Thickness(isAll ? 2 : 1);

            // 在线
            bool isOnline = _activeKpiFilter == "online";
            if (lblKpiFilterOnline != null) lblKpiFilterOnline.Visibility = isOnline ? Visibility.Visible : Visibility.Collapsed;
            cardKpiOnline.BorderBrush = isOnline ? BrushOkFg : defaultBorder;
            cardKpiOnline.BorderThickness = new Thickness(isOnline ? 2 : 1);

            // 离线
            bool isOffline = _activeKpiFilter == "offline";
            if (lblKpiFilterOffline != null) lblKpiFilterOffline.Visibility = isOffline ? Visibility.Visible : Visibility.Collapsed;
            cardKpiOffline.BorderBrush = isOffline ? BrushDangerFg : defaultBorder;
            cardKpiOffline.BorderThickness = new Thickness(isOffline ? 2 : 1);
        }

        private void UpdateKpiDisplay()
        {
            int total = _allItems.Count;
            int online = _allItems.Count(x => x.NetStatus == "在线");
            int offline = _allItems.Count(x => x.NetStatus == "离线");
            int pinned = _allItems.Count(x => x.IsPinned);

            double avgSla = total > 0 ? _allItems.Average(x => x.UptimePercent) : 100.0;
            var onlineWithLatency = _allItems.Where(x => x.NetStatus == "在线" && x.PingLatency.HasValue).ToList();
            double avgLatency = onlineWithLatency.Count > 0 ? onlineWithLatency.Average(x => x.PingLatency!.Value) : 12.0;

            lblTotal.Text = $"{total} 个";
            lblOnline.Text = $"{online} 个";
            lblOffline.Text = $"{offline} 个";
            lblAvgSla.Text = $"{avgSla:F2}%";

            string filterHint = _activeKpiFilter switch
            {
                "online" => " (当前快筛: 正常在线)",
                "offline" => " (当前快筛: 故障离线)",
                _ => ""
            };

            lblSummary.Text = $"共收录 {total} 个运维直达系统{filterHint} · 当前展示 {_items.Count} 个 · 在线 {online} 个 · 故障离线 {offline} 个 · 置顶 {pinned} 个 · 全网平均 SLA {avgSla:F2}%";

            UpdateGlobalStatusBanner(total, online, offline, avgSla, avgLatency);
            UpdateKpiFilterVisuals();
        }

        private void UpdateGlobalStatusBanner(int total, int online, int offline, double avgSla, double avgLatency)
        {
            if (bdGlobalStatus == null) return;
            lblPulseOverallSla.Text = $"{avgSla:F2}%";
            lblPulseAvgLatency.Text = $"{Math.Round(avgLatency)} ms";

            if (offline > 0)
            {
                bdGlobalStatus.Background = BrushDangerBg;
                bdGlobalStatus.BorderBrush = BrushDangerBorder;
                ringPulseOuter.Fill = BrushDangerFg;
                dotPulseCore.Fill = BrushDangerFg;

                txtGlobalStatusTitle.Text = $"发现 {offline} 个服务状态异常";
                txtGlobalStatusTitle.Foreground = BrushDangerFg;

                var offlineNames = _allItems.Where(x => x.NetStatus == "离线").Select(x => x.Title).Take(3);
                txtGlobalStatusSubtitle.Text = $"异常节点：{string.Join("、", offlineNames)}{(offline > 3 ? " 等" : "")} 响应超时 · 请及时排查修复";
                txtGlobalStatusSubtitle.Foreground = BrushDangerFg;
                lblPulseOverallSla.Foreground = BrushDangerFg;
            }
            else
            {
                bdGlobalStatus.Background = BrushOkBg;
                bdGlobalStatus.BorderBrush = BrushOkBorder;
                ringPulseOuter.Fill = BrushOkFg;
                dotPulseCore.Fill = BrushOkFg;

                txtGlobalStatusTitle.Text = "所有监控服务运行正常";
                txtGlobalStatusTitle.Foreground = BrushOkFg;
                txtGlobalStatusSubtitle.Text = $"服务状态检测运行中 · {total} 个监控节点在线 · 运行状态良好";
                txtGlobalStatusSubtitle.Foreground = BrushMutedFg;
                lblPulseOverallSla.Foreground = BrushOkFg;
            }
        }

        private void ViewMode_Checked(object sender, RoutedEventArgs e)
        {
            if (svCardView == null || svPulseView == null || bdGridView == null) return;

            if (rbViewCard.IsChecked == true)
            {
                svCardView.Visibility = Visibility.Visible;
                svPulseView.Visibility = Visibility.Collapsed;
                bdGridView.Visibility = Visibility.Collapsed;
                if (bdDensitySelector != null) bdDensitySelector.Visibility = Visibility.Visible;
                _ = Dispatcher.InvokeAsync(() => ApplyColumnsToGrid(NavColumns), DispatcherPriority.Loaded);
            }
            else if (rbViewPulse.IsChecked == true)
            {
                svCardView.Visibility = Visibility.Collapsed;
                svPulseView.Visibility = Visibility.Visible;
                bdGridView.Visibility = Visibility.Collapsed;
                if (bdDensitySelector != null) bdDensitySelector.Visibility = Visibility.Collapsed;
                foreach (var item in _items)
                {
                    item.InitializeHeartbeats(28);
                }
            }
            else if (rbViewGrid.IsChecked == true)
            {
                svCardView.Visibility = Visibility.Collapsed;
                svPulseView.Visibility = Visibility.Collapsed;
                bdGridView.Visibility = Visibility.Visible;
                if (bdDensitySelector != null) bdDensitySelector.Visibility = Visibility.Collapsed;
            }
        }

        private void CategoryFilter_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag)
            {
                _currentCategory = tag;
                if (_isViewLoaded || rb.IsLoaded || IsLoaded)
                {
                    ApplyFilter();
                    UpdateKpiDisplay();
                }
            }
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            _searchTimer.Stop();
            _searchTimer.Start();
        }

        private void ChkAutoPing_Changed(object sender, RoutedEventArgs e)
        {
            if (_autoPingTimer == null) return;

            bool isEnabled = chkAutoPing.IsChecked == true;
            if (isEnabled)
            {
                _countdown = _intervalSeconds;
                _autoPingTimer.Start();
                dotAutoPing.Fill = BrushOkFg;
                lblAutoPingStatus.Text = GetIntervalText();
                if (lblCountdown != null) lblCountdown.Text = $"下次巡检: {_countdown}秒";
            }
            else
            {
                _autoPingTimer.Stop();
                dotAutoPing.Fill = BrushPausedDot;
                lblAutoPingStatus.Text = "巡检已暂停";
                if (lblCountdown != null) lblCountdown.Text = "";
            }
        }

        private void CmbInterval_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_autoPingTimer == null || cmbInterval.SelectedItem is not ComboBoxItem item || item.Tag == null) return;

            if (int.TryParse(item.Tag.ToString(), out int seconds))
            {
                _intervalSeconds = seconds;
                _countdown = seconds;
                _autoPingTimer.Interval = TimeSpan.FromSeconds(seconds);
                if (chkAutoPing.IsChecked == true)
                {
                    lblAutoPingStatus.Text = GetIntervalText();
                    if (lblCountdown != null) lblCountdown.Text = $"下次巡检: {_countdown}秒";
                }
            }
        }

        private string GetIntervalText()
        {
            if (cmbInterval.SelectedItem is ComboBoxItem item)
            {
                return item.Content.ToString()?.Trim() + "巡检" ?? "自动巡检中";
            }
            return "自动巡检中";
        }

        #region 连通性健康巡检引擎 (ICMP Ping + HTTP 双协议)

        private async void BtnCheckAll_Click(object sender, RoutedEventArgs e)
        {
            if (_isChecking)
            {
                _pingCts?.Cancel();
                return;
            }

            await RunHealthCheckBatchAsync();
        }

        private async Task RunHealthCheckBatchAsync()
        {
            if (_isChecking || _isDisposed) return;

            List<OpsNavigationItem> targets = _allItems.Where(x => !string.IsNullOrWhiteSpace(x.IpAddress) || !string.IsNullOrWhiteSpace(x.Url)).ToList();
            if (targets.Count == 0) return;

            _isChecking = true;
            CancelAndDisposePingCts();
            var localCts = new CancellationTokenSource();
            _pingCts = localCts;
            btnCheckAll.Content = "取消检测";

            try
            {
                using SemaphoreSlim gate = new SemaphoreSlim(12);
                CancellationToken token = localCts.Token;

                var tasks = targets.Select(async item =>
                {
                    await gate.WaitAsync(token);
                    try
                    {
                        if (token.IsCancellationRequested || _isDisposed) return;
                        await CheckSingleItemAsync(item, token);
                    }
                    finally
                    {
                        gate.Release();
                    }
                });

                await Task.WhenAll(tasks);
                if (!token.IsCancellationRequested && !_isDisposed)
                {
                    ProcessBatchAlerts();
                    ApplyFilter();
                    UpdateKpiDisplay();
                    await RefreshNocDashboardAsync();
                }
            }
            catch (OperationCanceledException)
            {
                // 用户取消或切离休眠（绝不落库虚假故障）
            }
            catch (Exception ex)
            {
                AppLogger.Warn("OpsNavigationWindow.RunHealthCheckBatchAsync 巡检任务异常", ex);
            }
            finally
            {
                if (ReferenceEquals(Interlocked.CompareExchange(ref _pingCts, null, localCts), localCts))
                {
                    localCts.Dispose();
                }
                _isChecking = false;
                btnCheckAll.Content = "立即全检";
                _countdown = _intervalSeconds;
            }
        }

        private void ProcessBatchAlerts()
        {
            var newlyFailed = _allItems
                .Where(x => x.ConsecutiveFailures >= 2 && !x.HasAlertedThisOutage)
                .ToList();

            if (newlyFailed.Count == 0) return;

            foreach (var item in newlyFailed)
            {
                item.HasAlertedThisOutage = true;
            }

            // 若管理员已启用企业微信 / 飞书 / 钉钉 Webhook，同步异步推送故障预警
            string webhookTitle = newlyFailed.Count == 1
                ? $"节点离线告警：{newlyFailed[0].Title}"
                : $"批量服务离线预警 ({newlyFailed.Count} 个节点)";
            string webhookDetail = string.Join("\n", newlyFailed.Take(5).Select(x =>
                $"- **{x.Title}** (`{(!string.IsNullOrWhiteSpace(x.EffectiveUrl) ? x.EffectiveUrl : x.IpAddress)}`): {x.LastErrorReason ?? "响应超时"}"));
            _ = Task.Run(async () =>
            {
                try { await WebhookNotificationService.SendAlertAsync(webhookTitle, webhookDetail, "CRITICAL").ConfigureAwait(false); }
                catch (Exception ex) { AppLogger.Warn("Webhook 告警推送异常", ex); }
            });

            Dispatcher.InvokeAsync(() =>
            {
                if (_isDisposed) return;
                if (chkSoundAlarm?.IsChecked == true)
                {
                    try { System.Media.SystemSounds.Exclamation.Play(); } catch { }
                }

                if (chkDesktopToast?.IsChecked == true)
                {
                    if (newlyFailed.Count == 1)
                    {
                        var single = newlyFailed[0];
                        string failTarget = !string.IsNullOrWhiteSpace(single.EffectiveUrl) ? single.EffectiveUrl : single.IpAddress;
                        OpsAlertToastWindow.ShowAlert(
                            single.Title,
                            $"目标 [{failTarget}] 连续 2 次探测异常（{single.LastErrorReason ?? "响应超时"}），已标记为离线故障状态！");
                    }
                    else
                    {
                        string names = string.Join("、", newlyFailed.Take(3).Select(x => x.Title));
                        if (newlyFailed.Count > 3) names += $" 等 {newlyFailed.Count} 个";
                        OpsAlertToastWindow.ShowAlert(
                            $"批量服务离线预警 ({newlyFailed.Count} 个节点)",
                            $"系统巡检发现 {newlyFailed.Count} 个服务/设备连接异常（包含 {names}），已自动标记为离线状态！");
                    }
                }
            });
        }

        private async Task CheckSingleItemAsync(OpsNavigationItem item, CancellationToken token, bool triggerImmediateAlert = false)
        {
            if (token.IsCancellationRequested || _isDisposed) return;
            // 单节点并发防重入锁：避免自动巡检与手动单测同时落库双写故障
            if (!_probingIds.TryAdd(item.NavId, 0)) return;

            try
            {
                bool isSuccess = false;
                int? latencyMs = null;
                string? errorReason = null;

                var (host, port, proto) = item.ParseTargetEndpoint();

                // 1. TCP 端口探测（修正：明确排除 HTTPS，杜绝所有 https:// 绕过 HTTP 状态码与 TLS 检测）
                if (string.Equals(proto, "TCP", StringComparison.OrdinalIgnoreCase) ||
                    (port.HasValue && port.Value > 0 &&
                     !string.Equals(proto, "HTTP", StringComparison.OrdinalIgnoreCase) &&
                     !string.Equals(proto, "HTTPS", StringComparison.OrdinalIgnoreCase) &&
                     !string.Equals(proto, "PING", StringComparison.OrdinalIgnoreCase)))
                {
                    if (!string.IsNullOrWhiteSpace(host) && port.HasValue && port.Value > 0)
                    {
                        try
                        {
                            using var client = new System.Net.Sockets.TcpClient();
                            var sw = Stopwatch.StartNew();
                            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                            timeoutCts.CancelAfter(2000);
                            try
                            {
                                await client.ConnectAsync(host, port.Value, timeoutCts.Token);
                                sw.Stop();
                                isSuccess = true;
                                latencyMs = (int)sw.ElapsedMilliseconds;
                            }
                            catch (OperationCanceledException) when (token.IsCancellationRequested)
                            {
                                throw;
                            }
                            catch (OperationCanceledException)
                            {
                                client.Close();
                                errorReason = $"TCP 端口 {port.Value} 连接超时 (2000ms)";
                            }
                        }
                        catch (OperationCanceledException) when (token.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            errorReason = $"TCP 端口 {port.Value} 异常: {ex.Message}";
                        }
                    }
                    else
                    {
                        errorReason = "未配置有效的主机名或端口号";
                    }
                }
                // 2. HTTP / HTTPS 应用层检测
                else if (string.Equals(proto, "HTTP", StringComparison.OrdinalIgnoreCase) || string.Equals(proto, "HTTPS", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(item.EffectiveUrl))
                    {
                        try
                        {
                            var sw = Stopwatch.StartNew();
                            using var req = new HttpRequestMessage(HttpMethod.Get, item.EffectiveUrl);
                            using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token);
                            sw.Stop();

                            if ((int)resp.StatusCode < 500)
                            {
                                isSuccess = true;
                                latencyMs = (int)sw.ElapsedMilliseconds;
                                errorReason = null;
                            }
                            else
                            {
                                errorReason = $"HTTP {(int)resp.StatusCode} {resp.StatusCode}";
                            }
                        }
                        catch (OperationCanceledException) when (token.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            errorReason = "HTTP 探测失败: " + ex.Message;
                        }
                    }
                }
                // 3. Ping 或自动回退模式
                else
                {
                    string targetHost = !string.IsNullOrWhiteSpace(host) ? host : (!string.IsNullOrWhiteSpace(item.IpAddress) ? item.IpAddress.Trim() : "");
                    if (!string.IsNullOrWhiteSpace(targetHost))
                    {
                        try
                        {
                            using Ping pinger = new();
                            PingReply reply = await pinger.SendPingAsync(targetHost, 2000).WaitAsync(token);
                            if (reply.Status == IPStatus.Success)
                            {
                                isSuccess = true;
                                latencyMs = (int)reply.RoundtripTime;
                            }
                            else
                            {
                                errorReason = "Ping " + reply.Status.ToString();
                            }
                        }
                        catch (OperationCanceledException) when (token.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            errorReason = "Ping 异常: " + ex.Message;
                        }
                    }

                    // 仅在自动模式（非显式指定 Ping）且 Ping 失败但配有 Web 网址时，回退尝试 HTTP 探测
                    if (!isSuccess && OpsNavigationItem.IsAutoProtocol(item.ProbeProtocol) && !string.IsNullOrWhiteSpace(item.EffectiveUrl))
                    {
                        try
                        {
                            var sw = Stopwatch.StartNew();
                            using var req = new HttpRequestMessage(HttpMethod.Get, item.EffectiveUrl);
                            using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token);
                            sw.Stop();

                            if ((int)resp.StatusCode < 500)
                            {
                                isSuccess = true;
                                latencyMs = (int)sw.ElapsedMilliseconds;
                                errorReason = null;
                            }
                            else
                            {
                                errorReason = $"HTTP {(int)resp.StatusCode} {resp.StatusCode}";
                            }
                        }
                        catch (OperationCanceledException) when (token.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            if (string.IsNullOrEmpty(errorReason))
                            {
                                errorReason = "HTTP 探测失败: " + ex.Message;
                            }
                        }
                    }
                }

                // 关键防御：若探测期间用户切离页签或点击取消，直接中止，绝不将取消误记为离线故障污染 SLA
                if (token.IsCancellationRequested || _isDisposed) return;

                DateTime now = DateTime.Now;
                string targetAddress = !string.IsNullOrWhiteSpace(item.EffectiveUrl) ? item.EffectiveUrl : item.IpAddress;
                await _repo.RecordCheckResultAsync(item.NavId, item.Title, targetAddress, isSuccess, latencyMs, errorReason);

                if (token.IsCancellationRequested || _isDisposed) return;

                if (isSuccess)
                {
                    item.ConsecutiveFailures = 0;
                    item.HasAlertedThisOutage = false;
                }
                else
                {
                    item.ConsecutiveFailures++;
                    if (triggerImmediateAlert && item.ConsecutiveFailures >= 2 && !item.HasAlertedThisOutage)
                    {
                        item.HasAlertedThisOutage = true;
                        _ = Dispatcher.InvokeAsync(() =>
                        {
                            if (_isDisposed) return;
                            if (chkSoundAlarm?.IsChecked == true)
                            {
                                try { System.Media.SystemSounds.Exclamation.Play(); } catch { }
                            }
                            if (chkDesktopToast?.IsChecked == true)
                            {
                                string failTarget = !string.IsNullOrWhiteSpace(item.EffectiveUrl) ? item.EffectiveUrl : item.IpAddress;
                                OpsAlertToastWindow.ShowAlert(item.Title, $"目标 [{failTarget}] 连续 2 次探测异常（{errorReason ?? "响应超时"}），已标记为离线故障状态！");
                            }
                        });
                    }
                }

                await Dispatcher.InvokeAsync(() =>
                {
                    if (_isDisposed) return;
                    item.TotalChecks++;
                    item.LastCheckTime = now;

                    if (isSuccess)
                    {
                        item.SuccessChecks++;
                        if (item.OfflineStartTime.HasValue)
                        {
                            long dur = Math.Max(0L, (long)(now - item.OfflineStartTime.Value).TotalSeconds);
                            item.TotalDowntimeSeconds += dur;
                            item.OfflineStartTime = null;
                        }
                        item.NetStatus = "在线";
                        item.PingLatency = latencyMs;
                        item.LastErrorReason = string.Empty;
                    }
                    else
                    {
                        if (!item.OfflineStartTime.HasValue)
                        {
                            item.OfflineStartTime = now;
                            item.OutageCount++;
                        }
                        item.NetStatus = "离线";
                        item.PingLatency = null;
                        item.LastErrorReason = errorReason ?? "探测失败";
                    }
                    item.RecordHeartbeat(isSuccess, latencyMs ?? 0, now, errorReason);
                    item.RefreshDuration();
                });
            }
            finally
            {
                _probingIds.TryRemove(item.NavId, out _);
            }
        }

        private async void BtnPingRow_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is OpsNavigationItem item)
            {
                btn.IsEnabled = false;
                try
                {
                    using CancellationTokenSource cts = new(5000);
                    await CheckSingleItemAsync(item, cts.Token, triggerImmediateAlert: true);
                    UpdateKpiDisplay();
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("OpsNavigationWindow.BtnPingRow_Click", ex);
                    ShowInAppNotification("单测失败：" + ex.Message, false);
                }
                finally
                {
                    btn.IsEnabled = true;
                }
            }
        }

        #endregion

        #region 卡片与工具栏交互

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            OpsNavEditWindow win = new OpsNavEditWindow();
            if (win.ShowDialogCentered(this) == true)
            {
                _ = LoadDataAsync();
            }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is OpsNavigationItem item)
            {
                OpsNavEditWindow win = new OpsNavEditWindow(item);
                if (win.ShowDialogCentered(this) == true)
                {
                    _ = LoadDataAsync();
                }
            }
        }

        private async void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int navId)
            {
                if (!CurrentUser.IsAdmin)
                {
                    MessageBox.Show("删除运维监控节点需要管理员权限！", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                var confirm = MessageBox.Show("确定要删除此项导航直达记录吗？", "确认删除",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm == MessageBoxResult.Yes)
                {
                    try
                    {
                        await _repo.DeleteNavItemAsync(navId, CurrentUser.RealName ?? "Admin");
                        await LoadDataAsync();
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        MessageBox.Show(ex.Message, "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("删除失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private async void BtnTogglePin_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int navId)
            {
                try
                {
                    await _repo.TogglePinnedAsync(navId);
                    var item = _allItems.FirstOrDefault(x => x.NavId == navId);
                    if (item != null)
                    {
                        item.IsPinned = !item.IsPinned;
                    }
                    UpdateKpiDisplay();
                }
                catch (UnauthorizedAccessException ex)
                {
                    ShowInAppNotification(ex.Message, false);
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("OpsNavigationWindow.BtnTogglePin_Click", ex);
                    ShowInAppNotification("置顶操作失败：" + ex.Message, false);
                }
            }
        }

        private void BtnLaunch_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string url && !string.IsNullOrWhiteSpace(url))
            {
                LaunchUrl(url);
            }
        }

        private void UrlText_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is TextBlock tb && tb.Tag is string url && !string.IsNullOrWhiteSpace(url))
            {
                LaunchUrl(url);
            }
        }

        private void DgvSla_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            UiHelper.HandleDataGridDoubleClick<OpsNavigationItem>(dgvSla, e, item =>
            {
                if (!string.IsNullOrWhiteSpace(item.EffectiveUrl))
                {
                    LaunchUrl(item.EffectiveUrl);
                }
            });
        }

        private void LaunchUrl(string rawUrl)
        {
            string url = rawUrl.Trim();
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "http://" + url;
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show("无效的网址协议，仅允许打开 http:// 或 https:// 链接。", "安全拦截",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = uri.AbsoluteUri,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show("无法打开系统浏览器：" + ex.Message, "提示",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private CancellationTokenSource? _inAppToastCts;

        /// <summary>
        /// 站内轻量微通知（居中悬浮条展示 1.5 秒后自动隐退，彻底取代阻塞式 MessageBox）
        /// </summary>
        public void ShowInAppNotification(string message, bool isSuccess = true)
        {
            _ = ShowInAppNotificationAsync(message, isSuccess);
        }

        private async Task ShowInAppNotificationAsync(string message, bool isSuccess)
        {
            if (_isDisposed) return;
            await Dispatcher.InvokeAsync(() => { });
            if (_isDisposed || bdInAppToast == null || txtInAppToastMessage == null || txtInAppToastIcon == null) return;

            var old = Interlocked.Exchange(ref _inAppToastCts, new CancellationTokenSource());
            try { old?.Cancel(); } catch { }
            old?.Dispose();
            var localCts = _inAppToastCts!;

            txtInAppToastIcon.Text = isSuccess ? "✓" : "⚠️";
            txtInAppToastIcon.Foreground = isSuccess ? BrushToastOk : BrushToastWarn;
            txtInAppToastMessage.Text = message;
            bdInAppToast.Visibility = Visibility.Visible;

            try
            {
                await Task.Delay(1500, localCts.Token);
                if (!_isDisposed && !localCts.IsCancellationRequested && bdInAppToast != null)
                {
                    bdInAppToast.Visibility = Visibility.Collapsed;
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (ReferenceEquals(Interlocked.CompareExchange(ref _inAppToastCts, null, localCts), localCts))
                {
                    localCts.Dispose();
                }
            }
        }

        private async Task ScheduleClipboardClearAsync(string secret)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(25));
                await Dispatcher.InvokeAsync(() =>
                {
                    try
                    {
                        if (Clipboard.ContainsText() && string.Equals(Clipboard.GetText(), secret, StringComparison.Ordinal))
                        {
                            Clipboard.Clear();
                        }
                    }
                    catch { }
                });
            }
            catch { }
        }

        /// <summary>
        /// 按钮原地文字微反馈（展示「已复制 ✓」1.4 秒后自动恢复原状）
        /// </summary>
        private async Task ShowButtonCopyFeedback(Button btn, string feedbackText = "已复制 ✓")
        {
            var originalContent = btn.Content;
            btn.Content = feedbackText;
            btn.IsEnabled = false;
            try
            {
                await Task.Delay(1400);
            }
            finally
            {
                btn.Content = originalContent;
                btn.IsEnabled = true;
            }
        }

        private void BtnCopyUsername_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string username && !string.IsNullOrWhiteSpace(username))
            {
                try
                {
                    Clipboard.SetText(username);
                    _ = ShowButtonCopyFeedback(btn, "已复制 ✓");
                    ShowInAppNotification($"账号已复制：{username}");
                }
                catch (Exception ex)
                {
                    ShowInAppNotification("复制失败：" + ex.Message, false);
                }
            }
        }

        private void BtnCopyPassword_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string password && !string.IsNullOrWhiteSpace(password))
            {
                try
                {
                    Clipboard.SetText(password);
                    _ = ShowButtonCopyFeedback(btn, "已复制");
                    _ = ScheduleClipboardClearAsync(password);
                    ShowInAppNotification("密码已复制，25 秒后将自动清理剪贴板");
                }
                catch (Exception ex)
                {
                    ShowInAppNotification("复制失败：" + ex.Message, false);
                }
            }
        }

        private void BtnTogglePassword_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is OpsNavigationItem item)
            {
                item.IsPasswordVisible = !item.IsPasswordVisible;
            }
        }

        private void BtnShowOutageHistory_Click(object sender, RoutedEventArgs e)
        {
            OpsNavOutageHistoryWindow win = new OpsNavOutageHistoryWindow();
            win.ShowDialogCentered(this);
        }

        private void BtnCardHistory_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is OpsNavigationItem item)
            {
                OpsNavOutageHistoryWindow win = new OpsNavOutageHistoryWindow(item.NavId, item.Title);
                win.ShowDialogCentered(this);
            }
        }

        private async void BtnImportLedger_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int count = await _repo.ImportFromNetworkDevicesAsync(CurrentUser.RealName ?? "Admin");
                if (count > 0)
                {
                    MessageBox.Show($"成功从网络设备台账中自动同步并生成了 {count} 个运维导航直达卡片！", "同步成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadDataAsync();
                }
                else
                {
                    MessageBox.Show("当前台账中没有可同步的新网络设备（或已全部在导航中存在）。", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("同步失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        #endregion

        #region SLA 考核报表导出 (Excel / CSV)

        private async void BtnExportSlaReport_Click(object sender, RoutedEventArgs e)
        {
            if (_items.Count == 0)
            {
                MessageBox.Show("当前没有运维监控数据可以导出。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Microsoft.Win32.SaveFileDialog sfd = new()
            {
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx|CSV 表格文件 (*.csv)|*.csv",
                FileName = $"IT核心网站与设备_SLA监控考核报表_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
            };

            if (sfd.ShowDialog() != true) return;

            var snapshot = _items.ToList();
            string path = sfd.FileName;
            try
            {
                await Task.Run(() =>
                {
                    if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                    {
                        var sb = new StringBuilder();
                        sb.AppendLine("实时状态,网站/系统名称,分类,目标地址,实时延迟,可用率(SLA%),当前离线时长,离线起始时间,累计掉线次数,累计故障总时长,最后检测时间");
                        foreach (var item in snapshot)
                        {
                            sb.AppendLine($"{CsvUtils.Escape(item.StatusDisplay)},{CsvUtils.Escape(item.Title)},{CsvUtils.Escape(item.Category)},{CsvUtils.Escape(item.EffectiveUrl)},{item.PingLatency?.ToString() ?? "-"},{item.UptimePercent:F2}%,{CsvUtils.Escape(item.OfflineDurationDisplay)},{CsvUtils.Escape(item.OfflineStartDisplay)},{item.OutageCount},{CsvUtils.Escape(item.TotalDowntimeDisplay)},{CsvUtils.Escape(item.LastCheckDisplay)}");
                        }
                        File.WriteAllText(path, sb.ToString(), CsvUtils.Utf8Bom);
                    }
                    else
                    {
                        using var wb = new XLWorkbook();
                        var ws = wb.Worksheets.Add("SLA 运行考核指标");

                        string[] headers = new[]
                        {
                            "实时状态", "网站/系统名称", "分类", "目标地址 (IP/URL)", "实时延迟(ms)",
                            "可用率 (SLA %)", "当前离线时长", "离线起始时间", "累计掉线次数", "累计故障总时长", "最后检测时间"
                        };

                        for (int c = 1; c <= headers.Length; c++)
                        {
                            var cell = ws.Cell(1, c);
                            cell.Value = headers[c - 1];
                            cell.Style.Font.Bold = true;
                            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E293B");
                            cell.Style.Font.FontColor = XLColor.White;
                            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                        }

                        int row = 2;
                        foreach (var item in snapshot)
                        {
                            ws.Cell(row, 1).Value = item.StatusDisplay;
                            ws.Cell(row, 2).Value = item.Title;
                            ws.Cell(row, 3).Value = item.Category;
                            ws.Cell(row, 4).Value = item.EffectiveUrl;
                            ws.Cell(row, 5).Value = item.PingLatency.HasValue ? item.PingLatency.Value.ToString() : "-";
                            ws.Cell(row, 6).Value = $"{item.UptimePercent:F2}%";
                            ws.Cell(row, 7).Value = item.OfflineDurationDisplay;
                            ws.Cell(row, 8).Value = item.OfflineStartDisplay;
                            ws.Cell(row, 9).Value = item.OutageCount;
                            ws.Cell(row, 10).Value = item.TotalDowntimeDisplay;
                            ws.Cell(row, 11).Value = item.LastCheckDisplay;

                            if (item.NetStatus == "离线")
                            {
                                ws.Cell(row, 1).Style.Font.FontColor = XLColor.Red;
                                ws.Cell(row, 6).Style.Font.FontColor = XLColor.Red;
                                ws.Cell(row, 7).Style.Font.FontColor = XLColor.Red;
                            }

                            row++;
                        }

                        ws.Columns().AdjustToContents(10, 45);
                        wb.SaveAs(path);
                    }
                });

                MessageBox.Show($"SLA 监控考核报表导出成功！共收录 {snapshot.Count} 个监控目标。", "成功",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region 全场景右键快捷运维菜单

        private OpsNavigationItem? GetItemFromContextMenu(object sender)
        {
            if (sender is MenuItem mi)
            {
                if (mi.Parent is ContextMenu cm)
                {
                    if (cm.PlacementTarget is FrameworkElement fe && fe.Tag is OpsNavigationItem item)
                    {
                        return item;
                    }
                    if (cm.PlacementTarget is DataGridRow row && row.Item is OpsNavigationItem rowItem)
                    {
                        return rowItem;
                    }
                    if (cm.PlacementTarget is DataGrid dg && dg.SelectedItem is OpsNavigationItem selItem)
                    {
                        return selItem;
                    }
                }
            }
            return dgvSla?.SelectedItem as OpsNavigationItem;
        }

        private async void CtxProbe_Click(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromContextMenu(sender);
            if (item == null) return;

            try
            {
                using CancellationTokenSource cts = new(5000);
                await CheckSingleItemAsync(item, cts.Token, triggerImmediateAlert: true);
                ApplyFilter();
                UpdateKpiDisplay();
            }
            catch (Exception ex)
            {
                MessageBox.Show("探测异常: " + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void CtxLaunch_Click(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromContextMenu(sender);
            if (item != null && !string.IsNullOrWhiteSpace(item.EffectiveUrl))
            {
                LaunchUrl(item.EffectiveUrl);
            }
        }

        private void CtxCopyAddress_Click(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromContextMenu(sender);
            if (item == null) return;
            string addr = !string.IsNullOrWhiteSpace(item.IpAddress) ? item.IpAddress : item.EffectiveUrl;
            if (!string.IsNullOrWhiteSpace(addr))
            {
                try
                {
                    Clipboard.SetText(addr);
                    ShowInAppNotification($"目标地址已复制：{addr}");
                }
                catch (Exception ex)
                {
                    ShowInAppNotification("复制失败: " + ex.Message, false);
                }
            }
        }

        private void CtxCopyUsername_Click(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromContextMenu(sender);
            if (item != null && !string.IsNullOrWhiteSpace(item.Username))
            {
                try
                {
                    Clipboard.SetText(item.Username);
                    ShowInAppNotification($"管理账号已复制：{item.Username}");
                }
                catch (Exception ex)
                {
                    ShowInAppNotification("复制失败: " + ex.Message, false);
                }
            }
            else
            {
                ShowInAppNotification("该节点未配置管理账号凭据", false);
            }
        }

        private void CtxCopyPassword_Click(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromContextMenu(sender);
            if (item != null && !string.IsNullOrWhiteSpace(item.Password))
            {
                try
                {
                    Clipboard.SetText(item.Password);
                    _ = ScheduleClipboardClearAsync(item.Password);
                    ShowInAppNotification("管理密码已复制，25 秒后将自动清理剪贴板");
                }
                catch (Exception ex)
                {
                    ShowInAppNotification("复制失败: " + ex.Message, false);
                }
            }
            else
            {
                ShowInAppNotification("该节点未配置管理密码凭据", false);
            }
        }

        private void CtxTracert_Click(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromContextMenu(sender);
            if (item == null) return;

            var (host, _, _) = item.ParseTargetEndpoint();
            if (string.IsNullOrWhiteSpace(host))
            {
                MessageBox.Show("未找到有效的主机名或 IP 地址，无法进行路由跟踪诊断。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string safeHost = host.Trim();
            bool validHost = System.Net.IPAddress.TryParse(safeHost, out _) ||
                             (safeHost.Length <= 253 && System.Text.RegularExpressions.Regex.IsMatch(safeHost, @"^[A-Za-z0-9][A-Za-z0-9.-]*[A-Za-z0-9]$"));
            if (!validHost)
            {
                MessageBox.Show("主机名或 IP 包含非法字符，已拦截路由跟踪指令以防止命令注入。", "安全拦截", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                string cmdPath = System.IO.Path.Combine(Environment.SystemDirectory, "cmd.exe");
                var psi = new ProcessStartInfo
                {
                    FileName = System.IO.File.Exists(cmdPath) ? cmdPath : "cmd.exe",
                    UseShellExecute = false
                };
                psi.ArgumentList.Add("/k");
                psi.ArgumentList.Add("tracert");
                psi.ArgumentList.Add(safeHost);
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show("启动 Tracert 路由诊断失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CtxHistory_Click(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromContextMenu(sender);
            if (item != null)
            {
                OpsNavOutageHistoryWindow win = new(item.NavId, item.Title);
                win.ShowDialogCentered(this);
            }
        }

        private void CtxEdit_Click(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromContextMenu(sender);
            if (item != null)
            {
                OpsNavEditWindow win = new(item);
                if (win.ShowDialogCentered(this) == true)
                {
                    _ = LoadDataAsync();
                }
            }
        }

        private async void CtxDelete_Click(object sender, RoutedEventArgs e)
        {
            var item = GetItemFromContextMenu(sender);
            if (item != null)
            {
                if (!CurrentUser.IsAdmin)
                {
                    MessageBox.Show("删除运维监控节点需要管理员权限！", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                var confirm = MessageBox.Show($"确定要删除【{item.Title}】这项运维直达项吗？", "确认删除",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm == MessageBoxResult.Yes)
                {
                    try
                    {
                        await _repo.DeleteNavItemAsync(item.NavId, CurrentUser.RealName ?? "Admin");
                        await LoadDataAsync();
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        MessageBox.Show(ex.Message, "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("删除失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        #endregion

        #region NOC 运维态势大屏中心联动逻辑

        /// <summary>
        /// 刷新 NOC 运维态势大屏中心（Top 5 延迟排行 + 实时告警时序流 + 巡检综合态势）
        /// </summary>
        private async Task RefreshNocDashboardAsync()
        {
            try
            {
                // 1. 刷新 Top 5 延迟排行（优先把离线故障节点置顶报警，其余按最新延迟降序排）
                var sortedLatency = _allItems
                    .OrderByDescending(x => x.NetStatus == "离线")
                    .ThenByDescending(x => x.PingLatency.HasValue ? x.PingLatency.Value : (x.NetStatus == "离线" ? 9999 : 0))
                    .Take(5)
                    .ToList();

                _topLatencyItems.Clear();
                foreach (var item in sortedLatency)
                {
                    _topLatencyItems.Add(item);
                }

                // 2. 更新左栏底部的综合概况指标
                if (lblNocTotalNodes != null) lblNocTotalNodes.Text = $"{_allItems.Count} 个";
                if (lblNocAvgLatency != null)
                {
                    var onlineItems = _allItems.Where(x => x.NetStatus == "在线" && x.PingLatency.HasValue && x.PingLatency.Value > 0).ToList();
                    long avg = onlineItems.Count > 0 ? (long)onlineItems.Average(x => x.PingLatency!.Value) : 0;
                    lblNocAvgLatency.Text = avg > 0 ? $"{avg} ms" : "-";
                }
                if (lblNocOfflineRatio != null)
                {
                    int total = _allItems.Count;
                    int offline = _allItems.Count(x => x.NetStatus == "离线");
                    double ratio = total > 0 ? (offline * 100.0 / total) : 0;
                    lblNocOfflineRatio.Text = $"{ratio:F1}%";
                }

                // 3. 刷新右栏实时告警与恢复时序流 (最新 8 条)
                List<OpsNavOutageLog> logs = await _repo.GetOutageLogsAsync(null, 8);
                _recentEvents.Clear();
                foreach (var log in logs)
                {
                    _recentEvents.Add(log);
                }

                int activeAlarms = logs.Count(x => !x.RecoveredAt.HasValue);
                if (lblNocActiveAlarmBadge != null)
                {
                    lblNocActiveAlarmBadge.Text = $"{activeAlarms} 个报警中";
                    lblNocActiveAlarmBadge.Foreground = activeAlarms > 0 ? BrushDangerFg : BrushOkFg;
                }

                if (pnlNocNoEvents != null && icRecentEvents != null)
                {
                    if (logs.Count == 0)
                    {
                        pnlNocNoEvents.Visibility = Visibility.Visible;
                        icRecentEvents.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        pnlNocNoEvents.Visibility = Visibility.Collapsed;
                        icRecentEvents.Visibility = Visibility.Visible;
                    }
                }
            }
            catch (Exception)
            {
                // 静默容错，避免网络波动影响主视图
            }
        }

        private async void BtnNocRefreshEvents_Click(object sender, RoutedEventArgs e)
        {
            await RefreshNocDashboardAsync();
        }

        private void BtnNocViewAllHistory_Click(object sender, RoutedEventArgs e)
        {
            var win = new OpsNavOutageHistoryWindow();
            win.ShowDialogCentered(this);
        }

        private async void BtnEventPing_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int navId)
            {
                var targetItem = _allItems.FirstOrDefault(x => x.NavId == navId);
                if (targetItem != null)
                {
                    btn.IsEnabled = false;
                    try
                    {
                        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                        await CheckSingleItemAsync(targetItem, cts.Token, true);
                        UpdateKpiDisplay();
                        await RefreshNocDashboardAsync();
                    }
                    catch (OperationCanceledException)
                    {
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Warn("OpsNavigationWindow.BtnEventPing_Click", ex);
                        ShowInAppNotification("事件单测失败：" + ex.Message, false);
                    }
                    finally
                    {
                        btn.IsEnabled = true;
                    }
                }
            }
        }

        private void BtnEventHistory_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is OpsNavOutageLog log)
            {
                var win = new OpsNavOutageHistoryWindow(log.NavId, log.Title);
                win.ShowDialogCentered(this);
            }
        }

        #endregion
    }
}