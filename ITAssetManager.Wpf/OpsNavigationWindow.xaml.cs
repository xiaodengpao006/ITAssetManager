using System;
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
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClosedXML.Excel;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

using System.ComponentModel;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// IT 运维导航与核心网站/设备 SLA 监控大厅：
    /// 涵盖 自动Ping与HTTP双协议健康巡检、SLA 可用率指标统计、离线发生时间与持续时长精准记录、
    /// 导航卡片/SLA考核看板双视图、故障离线履历追溯与 Excel 报表导出。
    /// </summary>
    public partial class OpsNavigationWindow : Window, INotifyPropertyChanged
    {
        private readonly OpsNavigationRepository _repo = new();
        private readonly ObservableCollection<OpsNavigationItem> _items = new();
        private readonly DispatcherTimer _searchTimer;
        private readonly DispatcherTimer _autoPingTimer;
        private readonly DispatcherTimer _secondTicker;
        private string _currentCategory = "全部";
        private CancellationTokenSource? _pingCts;
        private bool _isChecking = false;
        private int _intervalSeconds = 30;
        private int _countdown = 30;

        private int _navColumns = 3;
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
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string propertyName)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        private void SvCardView_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            double w = e.NewSize.Width - 36;
            int cols = 3;
            if (w >= 1600) cols = 4;
            else if (w >= 1050) cols = 3;
            else if (w >= 650) cols = 2;
            else cols = 1;

            NavColumns = cols;
        }

        private static readonly HttpClient _httpClient = new(new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true // 忽略内网自签名证书错误
        })
        {
            Timeout = TimeSpan.FromSeconds(3)
        };

        public OpsNavigationWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            icNavList.ItemsSource = _items;
            icPulseMonitors.ItemsSource = _items;
            dgvSla.ItemsSource = _items;

            _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            _searchTimer.Tick += async (_, _) =>
            {
                _searchTimer.Stop();
                await LoadDataAsync();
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
            };
            // 自动巡检定时器（默认 30 秒）
            _autoPingTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _autoPingTimer.Tick += async (_, _) =>
            {
                if (chkAutoPing.IsChecked == true && !_isChecking)
                {
                    _countdown = _intervalSeconds;
                    await RunHealthCheckBatchAsync();
                }
            };

            // SPA 工作台与窗口视图可见性联动：不可见时自动休眠暂停定时器与探活，切回时自动唤醒
            if (Content is FrameworkElement rootElement)
            {
                rootElement.IsVisibleChanged += RootElement_IsVisibleChanged;
            }
        }

        /// <summary>
        /// 支持以指定初始视图模式打开（card / pulse / grid）
        /// </summary>
        public OpsNavigationWindow(string defaultView) : this()
        {
            if (string.Equals(defaultView, "pulse", StringComparison.OrdinalIgnoreCase))
            {
                rbViewPulse.IsChecked = true;
            }
            else if (string.Equals(defaultView, "grid", StringComparison.OrdinalIgnoreCase))
            {
                rbViewGrid.IsChecked = true;
            }
        }

        private void RootElement_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is bool isVisible)
            {
                if (isVisible)
                {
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
                    _pingCts?.Cancel();
                }
            }
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
            _secondTicker.Start();
            if (chkAutoPing.IsChecked == true)
            {
                _autoPingTimer.Start();
                // 窗口打开后 1 秒触发一次初次巡检
                _ = Task.Delay(1000).ContinueWith(_ => Dispatcher.InvokeAsync(RunHealthCheckBatchAsync));
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _autoPingTimer.Stop();
            _secondTicker.Stop();
            _pingCts?.Cancel();
        }

        private async Task LoadDataAsync()
        {
            try
            {
                string searchKey = txtSearch.Text.Trim();
                bool onlyPinned = _currentCategory == "置顶";
                string category = (_currentCategory == "全部" || _currentCategory == "置顶") ? "" : _currentCategory;

                List<OpsNavigationItem> list = await _repo.GetNavItemsAsync(category, searchKey, onlyPinned);

                _items.Clear();
                foreach (var item in list)
                {
                    item.InitializeHeartbeats(28);
                    _items.Add(item);
                }

                UpdateKpiDisplay();
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载运维导航数据失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdateKpiDisplay()
        {
            int total = _items.Count;
            int online = _items.Count(x => x.NetStatus == "在线");
            int offline = _items.Count(x => x.NetStatus == "离线");
            int pinned = _items.Count(x => x.IsPinned);

            double avgSla = total > 0 ? _items.Average(x => x.UptimePercent) : 100.0;
            var onlineWithLatency = _items.Where(x => x.NetStatus == "在线" && x.PingLatency.HasValue).ToList();
            double avgLatency = onlineWithLatency.Count > 0 ? onlineWithLatency.Average(x => x.PingLatency!.Value) : 12.0;

            lblTotal.Text = $"{total} 个";
            lblOnline.Text = $"{online} 个";
            lblOffline.Text = $"{offline} 个";
            lblAvgSla.Text = $"{avgSla:F2}%";

            lblSummary.Text = $"共收录 {total} 个运维直达系统 · 在线 {online} 个 · 故障离线 {offline} 个 · 置顶 {pinned} 个 · 全网平均 SLA {avgSla:F2}%";

            UpdateGlobalStatusBanner(total, online, offline, avgSla, avgLatency);
        }

        private void UpdateGlobalStatusBanner(int total, int online, int offline, double avgSla, double avgLatency)
        {
            if (bdGlobalStatus == null) return;
            BrushConverter conv = new();
            lblPulseOverallSla.Text = $"{avgSla:F2}%";
            lblPulseAvgLatency.Text = $"{Math.Round(avgLatency)} ms";

            if (offline > 0)
            {
                bdGlobalStatus.Background = (Brush)conv.ConvertFrom("#18EF4444")!;
                bdGlobalStatus.BorderBrush = (Brush)conv.ConvertFrom("#44EF4444")!;
                ringPulseOuter.Fill = (Brush)conv.ConvertFrom("#EF4444")!;
                dotPulseCore.Fill = (Brush)conv.ConvertFrom("#EF4444")!;

                txtGlobalStatusTitle.Text = $"发现 {offline} 个服务状态异常";
                txtGlobalStatusTitle.Foreground = (Brush)conv.ConvertFrom("#EF4444")!;

                var offlineNames = _items.Where(x => x.NetStatus == "离线").Select(x => x.Title).Take(3);
                txtGlobalStatusSubtitle.Text = $"异常节点：{string.Join("、", offlineNames)}{(offline > 3 ? " 等" : "")} 响应超时 · 请及时排查修复";
                txtGlobalStatusSubtitle.Foreground = (Brush)conv.ConvertFrom("#EF4444")!;
                lblPulseOverallSla.Foreground = (Brush)conv.ConvertFrom("#EF4444")!;
            }
            else
            {
                bdGlobalStatus.Background = (Brush)conv.ConvertFrom("#1210B981")!;
                bdGlobalStatus.BorderBrush = (Brush)conv.ConvertFrom("#3310B981")!;
                ringPulseOuter.Fill = (Brush)conv.ConvertFrom("#10B981")!;
                dotPulseCore.Fill = (Brush)conv.ConvertFrom("#10B981")!;

                txtGlobalStatusTitle.Text = "所有监控服务运行正常";
                txtGlobalStatusTitle.Foreground = (Brush)conv.ConvertFrom("#10B981")!;
                txtGlobalStatusSubtitle.Text = $"服务状态检测运行中 · {total} 个监控节点在线 · 运行状态良好";
                txtGlobalStatusSubtitle.Foreground = (Brush)conv.ConvertFrom("#64748B")!;
                lblPulseOverallSla.Foreground = (Brush)conv.ConvertFrom("#10B981")!;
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
            }
            else if (rbViewPulse.IsChecked == true)
            {
                svCardView.Visibility = Visibility.Collapsed;
                svPulseView.Visibility = Visibility.Visible;
                bdGridView.Visibility = Visibility.Collapsed;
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
            }
        }

        private void CategoryFilter_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag)
            {
                _currentCategory = tag;
                if (IsLoaded)
                {
                    _ = LoadDataAsync();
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
                dotAutoPing.Fill = (SolidColorBrush)new BrushConverter().ConvertFrom("#10B981")!;
                lblAutoPingStatus.Text = GetIntervalText();
                if (lblCountdown != null) lblCountdown.Text = $"下次巡检: {_countdown}秒";
            }
            else
            {
                _autoPingTimer.Stop();
                dotAutoPing.Fill = (SolidColorBrush)new BrushConverter().ConvertFrom("#94A3B8")!;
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

        #region 智能健康巡检核心引擎 (ICMP Ping + HTTP 双协议)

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
            List<OpsNavigationItem> targets = _items.Where(x => !string.IsNullOrWhiteSpace(x.IpAddress) || !string.IsNullOrWhiteSpace(x.Url)).ToList();
            if (targets.Count == 0) return;

            _isChecking = true;
            _pingCts = new CancellationTokenSource();
            btnCheckAll.Content = "⏹ 取消检测";

            try
            {
                using SemaphoreSlim gate = new SemaphoreSlim(12);
                CancellationToken token = _pingCts.Token;

                var tasks = targets.Select(async item =>
                {
                    await gate.WaitAsync(token);
                    try
                    {
                        if (token.IsCancellationRequested) return;
                        await CheckSingleItemAsync(item, token);
                    }
                    finally
                    {
                        gate.Release();
                    }
                });

                await Task.WhenAll(tasks);
                UpdateKpiDisplay();
            }
            catch (OperationCanceledException)
            {
                // 用户取消
            }
            catch (Exception ex)
            {
                Console.WriteLine("巡检任务异常: " + ex.Message);
            }
            finally
            {
                _isChecking = false;
                btnCheckAll.Content = "⚡ 立即全检";
                _countdown = _intervalSeconds;
            }
        }

        private async Task CheckSingleItemAsync(OpsNavigationItem item, CancellationToken token)
        {
            bool isSuccess = false;
            int? latencyMs = null;
            string? errorReason = null;
            DateTime now = DateTime.Now;

            string targetHost = !string.IsNullOrWhiteSpace(item.IpAddress) ? item.IpAddress.Trim() : "";

            // 1. 如果有纯 IP/域名，优先使用 ICMP Ping
            if (!string.IsNullOrWhiteSpace(targetHost))
            {
                try
                {
                    using Ping pinger = new();
                    PingReply reply = await pinger.SendPingAsync(targetHost, 2000);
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
                catch (Exception ex)
                {
                    errorReason = "Ping 异常: " + ex.Message;
                }
            }

            // 2. 如果 Ping 不通或者条目是 Web 网站且未配 IP，尝试 HTTP 请求探测
            if (!isSuccess && !string.IsNullOrWhiteSpace(item.EffectiveUrl))
            {
                try
                {
                    var sw = Stopwatch.StartNew();
                    using var req = new HttpRequestMessage(HttpMethod.Get, item.EffectiveUrl);
                    var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token);
                    sw.Stop();

                    // HTTP 状态码 200~499（如 200/302/401 需认证等）均表明 Web 服务在正常运行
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
                catch (Exception ex)
                {
                    if (string.IsNullOrEmpty(errorReason))
                    {
                        errorReason = "HTTP 探测失败: " + ex.Message;
                    }
                }
            }

            // 3. 数据持久化到数据库 (SLA 记录与掉线日志)
            string targetAddress = !string.IsNullOrWhiteSpace(item.EffectiveUrl) ? item.EffectiveUrl : item.IpAddress;
            await _repo.RecordCheckResultAsync(item.NavId, item.Title, targetAddress, isSuccess, latencyMs, errorReason);

            // 4. 更新内存中对象属性（UI 即时响应）
            Dispatcher.Invoke(() =>
            {
                item.TotalChecks++;
                item.LastCheckTime = now;

                if (isSuccess)
                {
                    item.SuccessChecks++;
                    if (item.OfflineStartTime.HasValue)
                    {
                        // 恢复
                        int dur = (int)(now - item.OfflineStartTime.Value).TotalSeconds;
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

        private async void BtnPingRow_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is OpsNavigationItem item)
            {
                btn.IsEnabled = false;
                try
                {
                    using CancellationTokenSource cts = new(5000);
                    await CheckSingleItemAsync(item, cts.Token);
                    UpdateKpiDisplay();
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
                var confirm = MessageBox.Show("确定要删除此项导航直达记录吗？", "确认删除",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm == MessageBoxResult.Yes)
                {
                    await _repo.DeleteNavItemAsync(navId, CurrentUser.RealName ?? "Admin");
                    await LoadDataAsync();
                }
            }
        }

        private async void BtnTogglePin_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int navId)
            {
                await _repo.TogglePinnedAsync(navId);
                var item = _items.FirstOrDefault(x => x.NavId == navId);
                if (item != null)
                {
                    item.IsPinned = !item.IsPinned;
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
            if (dgvSla.SelectedItem is OpsNavigationItem item && !string.IsNullOrWhiteSpace(item.EffectiveUrl))
            {
                LaunchUrl(item.EffectiveUrl);
            }
        }

        private void LaunchUrl(string rawUrl)
        {
            string url = rawUrl.Trim();
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "http://" + url;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show("无法打开系统浏览器：" + ex.Message, "提示",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnCopyUsername_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string username && !string.IsNullOrWhiteSpace(username))
            {
                try
                {
                    Clipboard.SetText(username);
                    MessageBox.Show($"账号已复制到剪贴板：{username}", "复制成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("复制失败：" + ex.Message);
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
                    MessageBox.Show("密码已成功复制到剪贴板！可直接粘贴登录。", "复制成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("复制失败：" + ex.Message);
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

        private void BtnExportSlaReport_Click(object sender, RoutedEventArgs e)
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

            try
            {
                if (sfd.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("实时状态,网站/系统名称,分类,目标地址,实时延迟,可用率(SLA%),当前离线时长,离线起始时间,累计掉线次数,累计故障总时长,最后检测时间");
                    foreach (var item in _items)
                    {
                        sb.AppendLine($"{CsvUtils.Escape(item.StatusDisplay)},{CsvUtils.Escape(item.Title)},{CsvUtils.Escape(item.Category)},{CsvUtils.Escape(item.EffectiveUrl)},{item.PingLatency?.ToString() ?? "-"},{item.UptimePercent:F2}%,{CsvUtils.Escape(item.OfflineDurationDisplay)},{CsvUtils.Escape(item.OfflineStartDisplay)},{item.OutageCount},{CsvUtils.Escape(item.TotalDowntimeDisplay)},{CsvUtils.Escape(item.LastCheckDisplay)}");
                    }
                    File.WriteAllText(sfd.FileName, sb.ToString(), CsvUtils.Utf8Bom);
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
                    foreach (var item in _items)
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
                    wb.SaveAs(sfd.FileName);
                }

                MessageBox.Show($"SLA 监控考核报表导出成功！共收录 {_items.Count} 个监控目标。", "成功",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion
    }
}