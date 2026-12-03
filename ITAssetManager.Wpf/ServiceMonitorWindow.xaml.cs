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
using System.Windows.Media;
using System.Windows.Threading;
using ClosedXML.Excel;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// Uptime Kuma 风格核心服务健康监控大厅：
    /// 包含全局健康状态大横幅、连续 30 根心跳药丸状态条 (Heartbeat Bar)、响应延迟测量、SLA 可用率与自动化巡检控制。
    /// </summary>
    public partial class ServiceMonitorWindow : Window, IWorkbenchLifecycle
    {
        private readonly OpsNavigationRepository _repo = new();
        private readonly ObservableCollection<OpsNavigationItem> _allItems = new();
        private readonly ObservableCollection<OpsNavigationItem> _filteredItems = new();
        private readonly System.Collections.Concurrent.ConcurrentDictionary<int, byte> _probingIds = new();
        private readonly DispatcherTimer _autoPingTimer;
        private readonly DispatcherTimer _secondTicker;
        private readonly DispatcherTimer _searchTimer;
        private CancellationTokenSource? _pingCts;
        private bool _isChecking = false;
        private bool _isViewVisible = false;
        private bool _isDisposed = false;

        private int _intervalSeconds = 30;
        private int _countdown = 30;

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

        private static readonly HttpClient _httpClient = new(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            AllowAutoRedirect = false,
            SslOptions = new System.Net.Security.SslClientAuthenticationOptions
            {
                // 仅对内网私网/环回管理口容忍自签名证书，公网目标严格校验证书链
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

        private static bool IsPrivateOrLocalHost(string? host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)) return true;
            if (!System.Net.IPAddress.TryParse(host, out var ip)) return false;
            if (System.Net.IPAddress.IsLoopback(ip)) return true;
            byte[] b = ip.GetAddressBytes();
            if (b.Length == 4)
                return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal;
        }

        public ServiceMonitorWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);

            icMonitors.ItemsSource = _filteredItems;

            _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
            _searchTimer.Tick += (_, _) =>
            {
                _searchTimer.Stop();
                ApplyFilter();
            };

            // 1 秒秒级倒计时与离线时长更新
            _secondTicker = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _secondTicker.Tick += (_, _) =>
            {
                if (_isDisposed) return;
                if (_countdown > 0)
                {
                    _countdown--;
                    lblCountdown.Text = $"下次检测: {_countdown}秒";
                }

                foreach (var item in _allItems)
                {
                    if (item.NetStatus == "离线")
                    {
                        item.RefreshDuration();
                    }
                }
            };

            // 自动巡检定时器
            _autoPingTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_intervalSeconds) };
            _autoPingTimer.Tick += async (_, _) =>
            {
                if (_isDisposed || !_isViewVisible) return;
                if (chkAutoPing.IsChecked == true && !_isChecking)
                {
                    _countdown = _intervalSeconds;
                    try { await RunHealthCheckBatchAsync(); }
                    catch (Exception ex) { AppLogger.Warn("ServiceMonitorWindow._autoPingTimer.Tick", ex); }
                }
            };

            if (Content is FrameworkElement rootElement)
            {
                rootElement.IsVisibleChanged += RootElement_IsVisibleChanged;
            }
        }

        private void CancelAndDisposePingCts()
        {
            var cts = Interlocked.Exchange(ref _pingCts, null);
            try { cts?.Cancel(); } catch (ObjectDisposedException) { }
            cts?.Dispose();
        }

        private void RootElement_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_isDisposed) return;
            if (e.NewValue is bool isVisible)
            {
                _isViewVisible = isVisible;
                if (isVisible)
                {
                    OnActivated();
                }
                else
                {
                    OnDeactivated();
                }
            }
        }

        public void OnActivated()
        {
            if (_isDisposed || App.IsTestMode) return;
            _isViewVisible = true;
            _countdown = _intervalSeconds;
            _secondTicker.Start();
            if (chkAutoPing?.IsChecked == true)
            {
                _autoPingTimer.Start();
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
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _isViewVisible = true;
            await LoadDataAsync();
            if (_isDisposed || !_isViewVisible || App.IsTestMode) return;

            _secondTicker.Start();
            if (chkAutoPing.IsChecked == true)
            {
                _autoPingTimer.Start();
                await Task.Delay(500);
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
                List<OpsNavigationItem> list = await _repo.GetNavItemsAsync("", "", false);

                _allItems.Clear();
                foreach (var item in list)
                {
                    item.InitializeHeartbeats(28);
                    _allItems.Add(item);
                }

                ApplyFilter();
                UpdateGlobalStatusBanner();
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载监控目标数据失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ApplyFilter()
        {
            string key = txtSearch.Text.Trim();
            _filteredItems.Clear();

            var query = _allItems.AsEnumerable();
            if (!string.IsNullOrEmpty(key))
            {
                query = query.Where(x =>
                    (!string.IsNullOrEmpty(x.Title) && x.Title.Contains(key, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(x.IpAddress) && x.IpAddress.Contains(key, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(x.Url) && x.Url.Contains(key, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(x.Category) && x.Category.Contains(key, StringComparison.OrdinalIgnoreCase)));
            }

            foreach (var item in query)
            {
                _filteredItems.Add(item);
            }

            lblBottomSummary.Text = $"共监控 {_allItems.Count} 个服务节点 · 当前显示 {_filteredItems.Count} 个 · 实时监听已就绪";
        }

        private void UpdateGlobalStatusBanner()
        {
            int total = _allItems.Count;
            int online = _allItems.Count(x => x.NetStatus == "在线");
            int offline = _allItems.Count(x => x.NetStatus == "离线");
            double avgSla = total > 0 ? _allItems.Average(x => x.UptimePercent) : 100.0;

            var validPings = _allItems.Where(x => x.PingLatency.HasValue && x.NetStatus == "在线").ToList();
            int avgLatency = validPings.Count > 0 ? (int)validPings.Average(x => x.PingLatency!.Value) : 10;

            lblNodeCount.Text = $"{total}";
            lblOverallSla.Text = $"{avgSla:F2}%";
            lblAvgLatency.Text = $"{avgLatency} ms";

            if (offline > 0)
            {
                bdGlobalStatus.Background = BrushDangerBg;
                bdGlobalStatus.BorderBrush = BrushDangerBorder;
                ringPulseOuter.Fill = BrushDangerFg;
                dotPulseCore.Fill = BrushDangerFg;

                txtGlobalStatusTitle.Text = $"发现 {offline} 个服务状态异常";
                txtGlobalStatusTitle.Foreground = BrushDangerFg;

                var offlineNames = _allItems.Where(x => x.NetStatus == "离线").Select(x => x.Title).Take(3);
                txtGlobalStatusSubtitle.Text = $"异常节点：{string.Join("、", offlineNames)}{(offline > 3 ? " 等" : "")} 响应超时 · 请及时检查";
                txtGlobalStatusSubtitle.Foreground = BrushDangerFg;
                lblOverallSla.Foreground = BrushDangerFg;
            }
            else
            {
                bdGlobalStatus.Background = BrushOkBg;
                bdGlobalStatus.BorderBrush = BrushOkBorder;
                ringPulseOuter.Fill = BrushOkFg;
                dotPulseCore.Fill = BrushOkFg;

                txtGlobalStatusTitle.Text = "所有监控服务运行正常";
                txtGlobalStatusTitle.Foreground = BrushOkFg;
                txtGlobalStatusSubtitle.Text = $"状态检测运行中 · {total} 个监控节点在线 · 运行状态良好";
                txtGlobalStatusSubtitle.Foreground = BrushMutedFg;
                lblOverallSla.Foreground = BrushOkFg;
            }
        }

        #region 巡检引擎与多并发探活 (TCP / HTTP / HTTPS / Ping 统一引擎)

        private async void BtnCheckAll_Click(object sender, RoutedEventArgs e)
        {
            if (_isChecking)
            {
                CancelAndDisposePingCts();
                return;
            }

            try
            {
                await RunHealthCheckBatchAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("ServiceMonitorWindow.BtnCheckAll_Click", ex);
            }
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
            btnCheckAll.Content = "停止检测";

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
                    UpdateGlobalStatusBanner();
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                AppLogger.Warn("ServiceMonitorWindow.RunHealthCheckBatchAsync", ex);
            }
            finally
            {
                if (ReferenceEquals(Interlocked.CompareExchange(ref _pingCts, null, localCts), localCts))
                {
                    localCts.Dispose();
                }
                _isChecking = false;
                if (!_isDisposed)
                {
                    btnCheckAll.Content = "立即检测";
                    _countdown = _intervalSeconds;
                }
            }
        }

        private async Task CheckSingleItemAsync(OpsNavigationItem item, CancellationToken token)
        {
            if (token.IsCancellationRequested || _isDisposed) return;
            if (!_probingIds.TryAdd(item.NavId, 0)) return;

            try
            {
                bool isSuccess = false;
                int? latencyMs = null;
                string? errorReason = null;

                var (host, port, proto) = item.ParseTargetEndpoint();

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
                }
                else if (string.Equals(proto, "HTTP", StringComparison.OrdinalIgnoreCase) || string.Equals(proto, "HTTPS", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(item.EffectiveUrl))
                    {
                        try
                        {
                            var sw = Stopwatch.StartNew();
                            using var req = new HttpRequestMessage(HttpMethod.Get, item.EffectiveUrl);
                            using var response = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token);
                            sw.Stop();
                            if ((int)response.StatusCode < 500)
                            {
                                isSuccess = true;
                                latencyMs = (int)sw.ElapsedMilliseconds;
                                errorReason = null;
                            }
                            else
                            {
                                errorReason = $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}";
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

                    if (!isSuccess && OpsNavigationItem.IsAutoProtocol(item.ProbeProtocol) && !string.IsNullOrWhiteSpace(item.EffectiveUrl))
                    {
                        try
                        {
                            var sw = Stopwatch.StartNew();
                            using var req = new HttpRequestMessage(HttpMethod.Get, item.EffectiveUrl);
                            using var response = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token);
                            sw.Stop();
                            if ((int)response.StatusCode < 500)
                            {
                                isSuccess = true;
                                latencyMs = (int)sw.ElapsedMilliseconds;
                                errorReason = null;
                            }
                            else
                            {
                                errorReason = $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}";
                            }
                        }
                        catch (OperationCanceledException) when (token.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            if (string.IsNullOrEmpty(errorReason)) errorReason = "HTTP 探测失败: " + ex.Message;
                        }
                    }
                }

                // 取消或关闭时绝不落库虚假故障
                if (token.IsCancellationRequested || _isDisposed) return;

                DateTime now = DateTime.Now;
                await _repo.RecordCheckResultAsync(
                    item.NavId,
                    item.Title,
                    !string.IsNullOrWhiteSpace(item.EffectiveUrl) ? item.EffectiveUrl : item.IpAddress,
                    isSuccess,
                    latencyMs,
                    errorReason);

                if (token.IsCancellationRequested || _isDisposed) return;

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
                            item.TotalDowntimeSeconds += Math.Max(0L, (long)(now - item.OfflineStartTime.Value).TotalSeconds);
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
                btn.Content = "...";
                try
                {
                    using CancellationTokenSource cts = new(TimeSpan.FromSeconds(4));
                    await CheckSingleItemAsync(item, cts.Token);
                    UpdateGlobalStatusBanner();
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("ServiceMonitorWindow.BtnPingRow_Click", ex);
                }
                finally
                {
                    btn.IsEnabled = true;
                    btn.Content = "单点检测";
                }
            }
        }

        #endregion

        #region 工具栏交互与导出

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            _searchTimer.Stop();
            _searchTimer.Start();
        }

        private void ChkAutoPing_Changed(object sender, RoutedEventArgs e)
        {
            if (_autoPingTimer == null) return;
            if (chkAutoPing.IsChecked == true)
            {
                _autoPingTimer.Start();
                lblCountdown.Visibility = Visibility.Visible;
            }
            else
            {
                _autoPingTimer.Stop();
                lblCountdown.Visibility = Visibility.Collapsed;
            }
        }

        private void CmbInterval_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_autoPingTimer == null || cmbInterval.SelectedItem is not ComboBoxItem item || item.Tag == null) return;

            if (int.TryParse(item.Tag.ToString(), out int sec))
            {
                _intervalSeconds = sec;
                _countdown = sec;
                _autoPingTimer.Interval = TimeSpan.FromSeconds(sec);
            }
        }

        private void BtnShowOutageHistory_Click(object sender, RoutedEventArgs e)
        {
            new OpsNavOutageHistoryWindow().ShowDialogCentered();
        }

        private void BtnHistoryRow_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is OpsNavigationItem item)
            {
                new OpsNavOutageHistoryWindow(item.NavId, item.Title).ShowDialogCentered();
            }
        }

        private void BtnSwitchToPortal_Click(object sender, RoutedEventArgs e)
        {
            // 打开导航门户前暂停本窗口后台轮询，防止双窗口并发探活风暴
            OnDeactivated();
            try
            {
                new OpsNavigationWindow().ShowDialogCentered(this);
            }
            finally
            {
                OnActivated();
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            try { await LoadDataAsync(); }
            catch (Exception ex) { AppLogger.Warn("ServiceMonitorWindow.BtnRefresh_Click", ex); }
        }

        private void BtnLaunch_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string rawUrl && !string.IsNullOrWhiteSpace(rawUrl))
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
                    using var _ = Process.Start(new ProcessStartInfo
                    {
                        FileName = uri.AbsoluteUri,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show("打开网址失败：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private async void BtnExportSlaReport_Click(object sender, RoutedEventArgs e)
        {
            if (_allItems.Count == 0)
            {
                MessageBox.Show("当前没有监控数据可导出。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try
            {
                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "Excel 工作簿 (*.xlsx)|*.xlsx",
                    FileName = $"核心服务SLA监控考核报表_{DateTime.Now:yyyyMMdd_HHmm}.xlsx"
                };

                if (sfd.ShowDialog() != true) return;

                var snapshot = _allItems.ToList();
                string filePath = sfd.FileName;
                await Task.Run(() =>
                {
                    using var workbook = new XLWorkbook();
                    var ws = workbook.Worksheets.Add("SLA考核统计");

                    string[] headers = { "序号", "实时状态", "服务名称", "分类", "目标地址/IP", "监控协议", "可用率(SLA %)", "总巡检次数", "成功次数", "累计掉线次数", "累计故障总时长", "最后检测时间" };
                    for (int c = 0; c < headers.Length; c++)
                    {
                        var cell = ws.Cell(1, c + 1);
                        cell.Value = headers[c];
                        cell.Style.Font.Bold = true;
                        cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0F172A");
                        cell.Style.Font.FontColor = XLColor.White;
                        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    }

                    int row = 2;
                    foreach (var it in snapshot)
                    {
                        ws.Cell(row, 1).Value = row - 1;
                        ws.Cell(row, 2).Value = it.NetStatus;
                        ws.Cell(row, 3).Value = it.Title;
                        ws.Cell(row, 4).Value = it.Category;
                        ws.Cell(row, 5).Value = it.EffectiveUrl;
                        ws.Cell(row, 6).Value = it.MonitorProtocol;
                        ws.Cell(row, 7).Value = it.UptimePercent / 100.0;
                        ws.Cell(row, 7).Style.NumberFormat.Format = "0.00%";
                        ws.Cell(row, 8).Value = it.TotalChecks;
                        ws.Cell(row, 9).Value = it.SuccessChecks;
                        ws.Cell(row, 10).Value = it.OutageCount;
                        ws.Cell(row, 11).Value = it.TotalDowntimeDisplay;
                        ws.Cell(row, 12).Value = it.LastCheckDisplay;

                        if (it.NetStatus == "离线")
                        {
                            ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromHtml("#FEE2E2");
                        }

                        row++;
                    }

                    ws.Columns().AdjustToContents();
                    workbook.SaveAs(filePath);
                });

                MessageBox.Show("SLA 运行考核报表已成功导出！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出报表失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion
    }
}
