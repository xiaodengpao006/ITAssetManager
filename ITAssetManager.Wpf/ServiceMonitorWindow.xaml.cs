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
    public partial class ServiceMonitorWindow : Window
    {
        private readonly OpsNavigationRepository _repo = new();
        private readonly ObservableCollection<OpsNavigationItem> _allItems = new();
        private readonly ObservableCollection<OpsNavigationItem> _filteredItems = new();
        private readonly DispatcherTimer _autoPingTimer;
        private readonly DispatcherTimer _secondTicker;
        private readonly DispatcherTimer _searchTimer;
        private CancellationTokenSource? _pingCts;
        private bool _isChecking = false;

        private int _intervalSeconds = 30;
        private int _countdown = 30;

        private static readonly HttpClient _httpClient = new(new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true
        })
        {
            Timeout = TimeSpan.FromSeconds(3)
        };

        public ServiceMonitorWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);

            icMonitors.ItemsSource = _filteredItems;

            _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            _searchTimer.Tick += (_, _) =>
            {
                _searchTimer.Stop();
                ApplyFilter();
            };

            // 1 秒秒级倒计时与离线时长更新
            _secondTicker = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _secondTicker.Tick += (_, _) =>
            {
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
                // 打开后 500ms 触发首次全网探活
                _ = Task.Delay(500).ContinueWith(_ => Dispatcher.InvokeAsync(RunHealthCheckBatchAsync));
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

            BrushConverter conv = new();

            if (offline > 0)
            {
                // 异常状态
                bdGlobalStatus.Background = (Brush)conv.ConvertFrom("#18EF4444")!;
                bdGlobalStatus.BorderBrush = (Brush)conv.ConvertFrom("#44EF4444")!;
                ringPulseOuter.Fill = (Brush)conv.ConvertFrom("#EF4444")!;
                dotPulseCore.Fill = (Brush)conv.ConvertFrom("#EF4444")!;

                txtGlobalStatusTitle.Text = $"发现 {offline} 个服务状态异常";
                txtGlobalStatusTitle.Foreground = (Brush)conv.ConvertFrom("#EF4444")!;

                var offlineNames = _allItems.Where(x => x.NetStatus == "离线").Select(x => x.Title).Take(3);
                txtGlobalStatusSubtitle.Text = $"异常节点：{string.Join("、", offlineNames)}{(offline > 3 ? " 等" : "")} 响应超时 · 请及时检查";
                txtGlobalStatusSubtitle.Foreground = (Brush)conv.ConvertFrom("#EF4444")!;
                lblOverallSla.Foreground = (Brush)conv.ConvertFrom("#EF4444")!;
            }
            else
            {
                // 正常状态
                bdGlobalStatus.Background = (Brush)conv.ConvertFrom("#1210B981")!;
                bdGlobalStatus.BorderBrush = (Brush)conv.ConvertFrom("#3310B981")!;
                ringPulseOuter.Fill = (Brush)conv.ConvertFrom("#10B981")!;
                dotPulseCore.Fill = (Brush)conv.ConvertFrom("#10B981")!;

                txtGlobalStatusTitle.Text = "所有监控服务运行正常";
                txtGlobalStatusTitle.Foreground = (Brush)conv.ConvertFrom("#10B981")!;
                txtGlobalStatusSubtitle.Text = $"状态检测运行中 · {total} 个监控节点在线 · 运行状态良好";
                txtGlobalStatusSubtitle.Foreground = (Brush)conv.ConvertFrom("#64748B")!;
                lblOverallSla.Foreground = (Brush)conv.ConvertFrom("#10B981")!;
            }
        }

        #region 巡检引擎与多并发探活 (Ping + HTTP)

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
            List<OpsNavigationItem> targets = _allItems.Where(x => !string.IsNullOrWhiteSpace(x.IpAddress) || !string.IsNullOrWhiteSpace(x.Url)).ToList();
            if (targets.Count == 0) return;

            _isChecking = true;
            _pingCts = new CancellationTokenSource();
            btnCheckAll.Content = "停止检测";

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
                UpdateGlobalStatusBanner();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Console.WriteLine("巡检任务异常: " + ex.Message);
            }
            finally
            {
                _isChecking = false;
                btnCheckAll.Content = "立即检测";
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

            // 1. 优先 ICMP Ping 测活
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

            // 2. HTTP 探测备选
            if (!isSuccess && !string.IsNullOrWhiteSpace(item.EffectiveUrl))
            {
                try
                {
                    var sw = Stopwatch.StartNew();
                    using var response = await _httpClient.GetAsync(item.EffectiveUrl, HttpCompletionOption.ResponseHeadersRead, token);
                    sw.Stop();
                    if ((int)response.StatusCode >= 200 && (int)response.StatusCode < 400)
                    {
                        isSuccess = true;
                        latencyMs = (int)sw.ElapsedMilliseconds;
                        errorReason = null;
                    }
                    else
                    {
                        errorReason = "HTTP " + (int)response.StatusCode + " " + response.ReasonPhrase;
                    }
                }
                catch (Exception ex)
                {
                    errorReason = "HTTP 探测失败: " + ex.Message;
                }
            }

            // 3. 结果同步至内存对象与心跳脉冲条
            Dispatcher.Invoke(() =>
            {
                item.NetStatus = isSuccess ? "在线" : "离线";
                item.PingLatency = latencyMs;
                item.LastCheckTime = now;
                item.RecordHeartbeat(isSuccess, latencyMs ?? 0, now, errorReason);
            });

            // 4. 持久化至数据库 SLA 统计与故障日志
            await _repo.RecordCheckResultAsync(
                item.NavId,
                item.Title,
                !string.IsNullOrWhiteSpace(item.EffectiveUrl) ? item.EffectiveUrl : item.IpAddress,
                isSuccess,
                latencyMs,
                errorReason);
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
                finally
                {
                    btn.IsEnabled = true;
                    btn.Content = "Ping";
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
            new OpsNavigationWindow().ShowDialogCentered();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        private void BtnLaunch_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string url && !string.IsNullOrWhiteSpace(url))
            {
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
                    MessageBox.Show("打开网址失败：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void BtnExportSlaReport_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "Excel 工作簿 (*.xlsx)|*.xlsx",
                    FileName = $"核心服务SLA监控考核报表_{DateTime.Now:yyyyMMdd_HHmm}.xlsx"
                };

                if (sfd.ShowDialog() != true) return;

                using var workbook = new XLWorkbook();
                var ws = workbook.Worksheets.Add("SLA考核统计");

                // 表头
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
                foreach (var it in _allItems)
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
                workbook.SaveAs(sfd.FileName);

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
