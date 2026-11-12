using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 网络设备扫描发现中心：
    /// 结合 Ping + ARP + 反向 DNS + TCP 端口指纹 + SNMP OID + Web Title 探测，
    /// 自动分类 交换机/路由器/网络打印机/防火墙/NAS，并自动过滤排除普通 PC 电脑。
    /// </summary>
    public partial class NetworkScanWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly ObservableCollection<ScanResultItem> _results = new();
        private CancellationTokenSource? _scanCts;

        public NetworkScanWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            dgvResults.ItemsSource = _results;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            txtStart.Focus();
        }

        /// <summary>开始扫描；运行中再点变为取消</summary>
        private async void BtnStartScan_Click(object sender, RoutedEventArgs e)
        {
            if (_scanCts != null)
            {
                _scanCts.Cancel();
                return;
            }

            if (!IPAddress.TryParse(txtStart.Text.Trim(), out IPAddress? start) ||
                !IPAddress.TryParse(txtEnd.Text.Trim(), out IPAddress? end) || start == null || end == null ||
                start.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
                end.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            {
                // [未来升级预留] 若后续升级支持 IPv6 网段扫描，可在此扩展 AddressFamily.InterNetworkV6 校验分支
                MessageBox.Show("请输入合法的 IPv4 开始/结束地址！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _scanCts = new CancellationTokenSource();
            txtStart.IsEnabled = false;
            txtEnd.IsEnabled = false;
            chkFilterPc.IsEnabled = false;
            chkSnmp.IsEnabled = false;
            txtCommunity.IsEnabled = false;
            chkTcp.IsEnabled = false;
            chkArpOnlineOnly.IsEnabled = false;
            txtBtnStart.Text = "取消扫描";
            txtLog.Clear();
            _results.Clear();
            lblResultCount.Text = "";
            lblScanProgress.Text = "正在探测网段活跃 IP…";

            bool enableSnmp = chkSnmp.IsChecked == true;
            string snmpCommunity = txtCommunity.Text.Trim();
            bool filterPc = chkFilterPc.IsChecked == true;

            try
            {
                // 1) 范围基础扫描（Ping + ARP + 反向 DNS）
                List<LanScanEntry> found = await LanScanner.ScanRangeAsync(start, end, AppendLog, _scanCts.Token,
                    arpOnlineOnly: chkArpOnlineOnly.IsChecked != false);

                if (_scanCts.Token.IsCancellationRequested) return;

                AppendLog($"网段发现 {found.Count} 个活跃 IP，开始深度指纹识别（SNMP/Web/端口）…");
                lblScanProgress.Text = $"正在识别 {found.Count} 台设备指纹…";

                // 2) 并发深度指纹识别（按主机并行 16）
                CancellationToken probeToken = _scanCts.Token;
                int totalScanned = 0;
                int filteredPcCount = 0;

                using (SemaphoreSlim gate = new SemaphoreSlim(16))
                {
                    List<Task> tasks = found.Select(entry => Task.Run(async () =>
                    {
                        if (probeToken.IsCancellationRequested) return;
                        await gate.WaitAsync(probeToken);
                        try
                        {
                            NetworkDeviceFingerprint fp = await NetworkFingerprintService.IdentifyAsync(
                                entry.Ip, entry.DnsName, entry.MacAddress,
                                enableSnmp, snmpCommunity, probeToken);

                            Interlocked.Increment(ref totalScanned);

                            if (filterPc && fp.IsTerminalPc)
                            {
                                Interlocked.Increment(ref filteredPcCount);
                                if (fp.DeviceType == "PC共享打印机")
                                {
                                    AppendLog($"[过滤排除] {entry.Ip} ({entry.DnsName ?? ""}) 识别为【PC挂靠共享打印机】(宿主终端电脑)，已自动剔除伪网络设备。");
                                }
                                else
                                {
                                    AppendLog($"[过滤排除] {entry.Ip} ({entry.DnsName ?? ""}) 识别为【终端电脑】(PC/办公机)，已自动忽略。");
                                }
                                return;
                            }

                            var item = new ScanResultItem
                            {
                                Ip = entry.Ip,
                                RoundTripMs = entry.RoundTripMs,
                                DeviceName = fp.DeviceName,
                                MacAddress = entry.MacAddress ?? "",
                                DeviceType = fp.DeviceType,
                                Brand = fp.Brand,
                                Model = fp.Model,
                                WebUrl = fp.WebUrl,
                                ExtraDetails = fp.ExtraDetails,
                                PortsText = fp.PortsText,
                                IsSelected = fp.DeviceType != "PC共享打印机" // PC挂靠共享打印机默认不预选入库，实施防呆保护
                            };

                            _ = Dispatcher.BeginInvoke(new Action(() =>
                            {
                                _results.Add(item);
                                lblResultCount.Text = $"（共找到 {_results.Count} 台网络设备/打印机）";
                            }));
                        }
                        catch
                        {
                            // 探测异常单台忽略
                        }
                        finally
                        {
                            gate.Release();
                        }
                    })).ToList();

                    await Task.WhenAll(tasks);
                }

                AppendLog($"扫描完成！共探测 {found.Count} 个 IP，保留网络设备 {_results.Count} 台，自动排除终端电脑/PC共享端 {filteredPcCount} 台。");
                lblScanProgress.Text = $"完成（网络设备: {_results.Count}，已过滤电脑/共享端: {filteredPcCount}）";

                int printerCount = _results.Count(x => x.DeviceType == "打印机" || x.DeviceType == "网络打印机");
                int pcPrinterCount = _results.Count(x => x.DeviceType == "PC共享打印机");
                int switchCount = _results.Count(x => x.DeviceType == "交换机");
                int routerCount = _results.Count(x => x.DeviceType == "路由器");
                int otherCount = _results.Count - printerCount - pcPrinterCount - switchCount - routerCount;

                string summary = $"统计：网络打印机 {printerCount} 台 · 交换机 {switchCount} 台 · 路由器 {routerCount} 台";
                if (pcPrinterCount > 0) summary += $" · ⚠️ PC共享打印机 {pcPrinterCount} 台";
                if (otherCount > 0) summary += $" · 其他网络设备 {otherCount} 台";
                lblBottomSummary.Text = summary;
            }
            catch (OperationCanceledException)
            {
                AppendLog("用户取消了扫描。");
                lblScanProgress.Text = "已取消";
            }
            catch (Exception ex)
            {
                AppendLog("扫描出错：" + ex.Message);
                lblScanProgress.Text = "扫描失败";
                MessageBox.Show("扫描失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                txtStart.IsEnabled = true;
                txtEnd.IsEnabled = true;
                chkFilterPc.IsEnabled = true;
                chkSnmp.IsEnabled = true;
                txtCommunity.IsEnabled = true;
                chkTcp.IsEnabled = true;
                chkArpOnlineOnly.IsEnabled = true;
                txtBtnStart.Text = "开始扫描";
                _scanCts = null;
            }
        }

        private async void BtnDhcpImport_Click(object sender, RoutedEventArgs e)
        {
            DhcpLeaseWindow dlg = new DhcpLeaseWindow();
            if (dlg.ShowDialogCentered(this) == true && dlg.SelectedLeases.Count > 0)
            {
                txtLog.Clear();
                _results.Clear();
                AppendLog($"[DHCP] 已从 DHCP 租约获取 {dlg.SelectedLeases.Count} 个目标，开始并发执行指纹识别与分类…");
                lblScanProgress.Text = $"正在识别 {dlg.SelectedLeases.Count} 台设备指纹…";

                bool enableSnmp = chkSnmp.IsChecked == true;
                string snmpCommunity = txtCommunity.Text.Trim();
                bool filterPc = chkFilterPc.IsChecked == true;

                int totalScanned = 0;
                int filteredPcCount = 0;

                using (SemaphoreSlim gate = new SemaphoreSlim(16))
                {
                    List<Task> tasks = dlg.SelectedLeases.Select(lease => Task.Run(async () =>
                    {
                        await gate.WaitAsync();
                        try
                        {
                            NetworkDeviceFingerprint fp = await NetworkFingerprintService.IdentifyAsync(
                                lease.IpAddress, lease.HostName, lease.MacAddress,
                                enableSnmp, snmpCommunity);

                            Interlocked.Increment(ref totalScanned);

                            if (filterPc && fp.IsTerminalPc)
                            {
                                Interlocked.Increment(ref filteredPcCount);
                                if (fp.DeviceType == "PC共享打印机")
                                {
                                    AppendLog($"[过滤排除] {lease.IpAddress} ({lease.HostName}) 识别为【PC挂靠共享打印机】(宿主终端电脑)，已自动剔除伪网络设备。");
                                }
                                else
                                {
                                    AppendLog($"[过滤排除] {lease.IpAddress} ({lease.HostName}) 识别为【终端电脑】(PC/办公机)，已自动忽略。");
                                }
                                return;
                            }

                            var item = new ScanResultItem
                            {
                                Ip = lease.IpAddress,
                                DeviceName = !string.IsNullOrWhiteSpace(fp.DeviceName) ? fp.DeviceName : lease.HostName,
                                MacAddress = !string.IsNullOrWhiteSpace(fp.Mac) ? fp.Mac : lease.MacAddress,
                                DeviceType = fp.DeviceType,
                                Brand = fp.Brand,
                                Model = fp.Model,
                                WebUrl = fp.WebUrl,
                                ExtraDetails = fp.ExtraDetails,
                                PortsText = fp.PortsText,
                                IsSelected = fp.DeviceType != "PC共享打印机" // PC挂靠共享打印机默认不预选入库
                            };

                            _ = Dispatcher.BeginInvoke(new Action(() =>
                            {
                                _results.Add(item);
                                lblResultCount.Text = $"（共找到 {_results.Count} 台网络设备/打印机）";
                            }));
                        }
                        catch { }
                        finally { gate.Release(); }
                    })).ToList();

                    await Task.WhenAll(tasks);
                }

                AppendLog($"DHCP 识别完成！共导入 {dlg.SelectedLeases.Count} 个租约，生成网络设备 {_results.Count} 台，自动排除电脑/共享端 {filteredPcCount} 台。");
                lblScanProgress.Text = $"完成（网络设备: {_results.Count}，已过滤电脑/共享端: {filteredPcCount}）";

                int printerCount = _results.Count(x => x.DeviceType == "打印机" || x.DeviceType == "网络打印机");
                int pcPrinterCount = _results.Count(x => x.DeviceType == "PC共享打印机");
                int switchCount = _results.Count(x => x.DeviceType == "交换机");
                int routerCount = _results.Count(x => x.DeviceType == "路由器");
                int otherCount = _results.Count - printerCount - pcPrinterCount - switchCount - routerCount;

                string summary = $"统计：网络打印机 {printerCount} 台 · 交换机 {switchCount} 台 · 路由器 {routerCount} 台";
                if (pcPrinterCount > 0) summary += $" · ⚠️ PC共享打印机 {pcPrinterCount} 台";
                if (otherCount > 0) summary += $" · 其他网络设备 {otherCount} 台";
                lblBottomSummary.Text = summary;
            }
        }

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _results) item.IsSelected = true;
            dgvResults.Items.Refresh();
        }

        private void BtnInvertSelect_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _results) item.IsSelected = !item.IsSelected;
            dgvResults.Items.Refresh();
        }

        private void BtnOpenWeb_Click(object sender, RoutedEventArgs e)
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
                    MessageBox.Show("无法打开管理页面：" + ex.Message, "提示",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private async void BtnAddToLedger_Click(object sender, RoutedEventArgs e)
        {
            List<ScanResultItem> selected = _results.Where(r => r.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请先勾选要入库的网络设备！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 全球IT经理级安全防线：拦截普通PC宿主挂靠共享打印机误入库为网络设备
            var pcPrinters = selected.Where(r => r.DeviceType == "PC共享打印机").ToList();
            if (pcPrinters.Count > 0)
            {
                var ans = MessageBox.Show(
                    $"检测到勾选的设备中包含 {pcPrinters.Count} 台【PC共享打印机】（如 {string.Join(", ", pcPrinters.Take(3).Select(p => p.Ip))} 等）。\n\n" +
                    "【企业IT资产治理与运维安全预警】：\n" +
                    "此类设备本质为员工个人办公电脑（PC/笔记本）挂靠 USB 共享打印机，并非企业独立硬件网络资产。\n" +
                    "若直接入库为网络设备，员工下班关机或休眠将导致系统频繁产生「设备失联脱机」虚假报警，且存在通过终端横向渗透风险。\n\n" +
                    "建议治理方案：为打印机加装独立硬件网络打印服务器盒子，或将宿主PC纳入员工电脑终端纳管。\n\n" +
                    "是否仍要强制将其作为独立网络设备入库？",
                    "PC挂靠共享打印机入库确认",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (ans != MessageBoxResult.Yes)
                {
                    // 自动取消勾选 PC 共享打印机，避免污染台账
                    foreach (var p in pcPrinters) p.IsSelected = false;
                    dgvResults.Items.Refresh();
                    return;
                }
            }

            btnAddToLedger.IsEnabled = false;
            try
            {
                int added = 0, skipped = 0;
                StringBuilder skippedNote = new StringBuilder();
                foreach (ScanResultItem item in selected)
                {
                    var (ok, swNo, reason) = await _assetRepository.AddDiscoveredNetworkDeviceAsync(
                        item.Ip, item.DeviceName ?? "", item.MacAddress ?? "", CurrentUser.RealName ?? "Admin",
                        item.DeviceType, item.Brand, item.Model);

                    if (ok)
                    {
                        added++;
                        item.Status = $"已入库 {swNo}";
                    }
                    else
                    {
                        skipped++;
                        item.Status = "已存在";
                        skippedNote.AppendLine($"  {item.Ip} → {reason}（{swNo}）");
                    }
                }

                string msg = $"入库完成：成功入库 {added} 台网络设备，跳过 {skipped} 台。";
                if (skipped > 0) msg += Environment.NewLine + "跳过明细：" + Environment.NewLine + skippedNote;
                MessageBox.Show(msg, "入库结果", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("入库失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnAddToLedger.IsEnabled = true;
                dgvResults.Items.Refresh();
            }
        }

        private void AppendLog(string line)
        {
            try
            {
                if (!Dispatcher.CheckAccess())
                {
                    Dispatcher.BeginInvoke(new Action(() => AppendLog(line)));
                    return;
                }
                if (txtLog.Text.Length > 20000) txtLog.Clear();
                txtLog.AppendText(line + Environment.NewLine);
                txtLog.ScrollToEnd();
            }
            catch
            {
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            _scanCts?.Cancel();
            Close();
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            _scanCts?.Cancel();
        }
    }

    /// <summary>扫描结果行视图模型</summary>
    public class ScanResultItem : INotifyPropertyChanged
    {
        public string Ip { get; set; } = "";
        public int? RoundTripMs { get; set; }
        public string DeviceName { get; set; } = "";
        public string MacAddress { get; set; } = "";
        public string DeviceType { get; set; } = "网络设备";
        public string Brand { get; set; } = "";
        public string Model { get; set; } = "";
        public string WebUrl { get; set; } = "";
        public string ExtraDetails { get; set; } = "";
        public string PortsText { get; set; } = "";
        public bool IsSelected { get; set; } = true;

        public bool HasWebUrl => !string.IsNullOrWhiteSpace(WebUrl);

        public string LatencyDisplay => RoundTripMs.HasValue ? $"{RoundTripMs.Value} ms" : "-";

        public string DeviceTypeDisplay => DeviceType switch
        {
            "网络打印机" => "🖨️ 网络打印机",
            "打印机" => "🖨️ 网络打印机",
            "PC共享打印机" => "⚠️ PC共享打印机",
            "交换机" => "🔀 交换机",
            "路由器" => "🌐 路由器",
            "防火墙" => "🛡️ 防火墙",
            "无线AP" => "📶 无线AP",
            "网络存储" => "💾 网络存储",
            _ => DeviceType
        };

        private string _status = "在线";
        public string Status
        {
            get => _status;
            set
            {
                if (_status != value)
                {
                    _status = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status)));
                }
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}