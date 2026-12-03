using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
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
    /// 网络设备扫描发现与企业级 CMDB 差异对账中心：
    /// 结合 Ping + ARP + 反向 DNS + TCP 端口指纹 + SNMP OID + Web Title 探测 + LLDP 拓扑链路，
    /// 自动分类 交换机/路由器/网络打印机/防火墙/无线AC/AP，并自动过滤排除普通 PC 电脑与移动平板。
    /// 内置四态差异对账引擎 (完全吻合 / 属性漂移 / 影子IT / 存量失联)，支持工控安全防冲击、多SNMP凭据池与跨三层物理MAC穿透。
    /// </summary>
    public partial class NetworkScanWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly ClassificationRepository _classificationRepo = new();
        private readonly ObservableCollection<ScanResultItem> _results = new();
        private readonly List<ScanResultItem> _allReconciledItems = new();
        private List<SubnetZoneRule> _subnetRules = new();
        private CancellationTokenSource? _scanCts;

        public NetworkScanWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            dgvResults.ItemsSource = _results;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                await LoadSubnetPresetsAsync();
                txtStart.Focus();
            }
            catch (Exception ex)
            {
                AppLogger.Error("NetworkScanWindow.Window_Loaded", ex);
                AppendLog($"[窗口初始化异常] {ex.Message}");
            }
        }

        #region 网段预设联动与 CIDR 换算

        private async Task LoadSubnetPresetsAsync()
        {
            try
            {
                _subnetRules = await _classificationRepo.GetAllSubnetRulesAsync();
                cboSubnetPreset.Items.Clear();
                cboSubnetPreset.Items.Add(new ComboBoxItem { Content = "自定义 IP 范围", Tag = null });

                foreach (var rule in _subnetRules.Where(r => r.IsEnabled))
                {
                    var item = new ComboBoxItem
                    {
                        Content = $"{rule.ZoneName} ({rule.SubnetCidr} · {rule.Site})",
                        Tag = rule,
                        ToolTip = $"网络属性: {rule.NetworkMode} | 安全等级: {rule.SecurityLevel} | 部门: {rule.Dept}"
                    };
                    cboSubnetPreset.Items.Add(item);
                }
                cboSubnetPreset.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                AppendLog($"[载入网段预设异常] {ex.Message}");
            }
        }

        private void CboSubnetPreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || cboSubnetPreset.SelectedItem is not ComboBoxItem selected || selected.Tag is not SubnetZoneRule rule)
            {
                return;
            }

            var (start, end) = ParseCidrRange(rule.SubnetCidr);
            if (start != null && end != null)
            {
                txtStart.Text = start.ToString();
                txtEnd.Text = end.ToString();

                // 根据网段安全属性自动匹配最佳速率与安全模式
                bool isOtZone = rule.ZoneName.Contains("工控", StringComparison.OrdinalIgnoreCase) ||
                                rule.ZoneName.Contains("车间", StringComparison.OrdinalIgnoreCase) ||
                                rule.ZoneName.Contains("生产", StringComparison.OrdinalIgnoreCase) ||
                                rule.ZoneName.Contains("SCADA", StringComparison.OrdinalIgnoreCase) ||
                                rule.ZoneName.Contains("OT", StringComparison.OrdinalIgnoreCase) ||
                                rule.NetworkMode.Contains("隔离", StringComparison.OrdinalIgnoreCase) ||
                                rule.SecurityLevel.Contains("隔离", StringComparison.OrdinalIgnoreCase);

                bool isDcZone = rule.ZoneName.Contains("机房", StringComparison.OrdinalIgnoreCase) ||
                                rule.ZoneName.Contains("核心", StringComparison.OrdinalIgnoreCase) ||
                                rule.ZoneName.Contains("数据中心", StringComparison.OrdinalIgnoreCase) ||
                                rule.ZoneName.Contains("Server", StringComparison.OrdinalIgnoreCase);

                if (isOtZone)
                {
                    cboScanProfile.SelectedIndex = 2; // 工控温和档
                    AppendLog($"[安全策略联动] 检测到【{rule.ZoneName}】属于工业工控/生产车间网段，已自动切换至「🛡️ 工控温和档」，并发收敛至 2 并开启 40ms 缓冲防冲击。");
                }
                else if (isDcZone)
                {
                    cboScanProfile.SelectedIndex = 1; // 极速模式
                    AppendLog($"[速率联动] 检测到【{rule.ZoneName}】属于机房核心网段，已自动切换至「🚀 极速模式」，开启 32 并发高速探测。");
                }
                else
                {
                    cboScanProfile.SelectedIndex = 0; // 标准模式
                    AppendLog($"[策略联动] 已切换至网段【{rule.ZoneName}】({rule.SubnetCidr})，速率设为标准模式。");
                }
            }
        }

        private static (IPAddress? Start, IPAddress? End) ParseCidrRange(string cidr)
        {
            if (string.IsNullOrWhiteSpace(cidr)) return (null, null);
            var parts = cidr.Split('/');
            if (parts.Length != 2 || !IPAddress.TryParse(parts[0].Trim(), out var baseIp) ||
                baseIp.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
                !int.TryParse(parts[1].Trim(), out int prefix) || prefix < 1 || prefix > 32)
            {
                return (null, null);
            }
            uint ipInt = IpToUInt32(baseIp);
            uint mask = prefix == 0 ? 0 : 0xFFFFFFFFU << (32 - prefix);
            uint netInt = ipInt & mask;
            uint bcastInt = netInt | ~mask;
            uint startInt = (prefix >= 31) ? netInt : netInt + 1;
            uint endInt = (prefix >= 31) ? bcastInt : bcastInt - 1;
            return (UInt32ToIp(startInt), UInt32ToIp(endInt));
        }

        private static uint IpToUInt32(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        }

        private static IPAddress UInt32ToIp(uint v)
        {
            return new IPAddress(new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v });
        }

        #endregion

        private static void CancelAndDisposeScanCts(ref CancellationTokenSource? slot)
        {
            var cts = Interlocked.Exchange(ref slot, null);
            if (cts == null) return;
            try { cts.Cancel(); } catch (ObjectDisposedException) { }
            try { cts.Dispose(); } catch (ObjectDisposedException) { }
        }

        /// <summary>开始扫描；运行中再点变为取消</summary>
        private async void BtnStartScan_Click(object sender, RoutedEventArgs e)
        {
            if (_scanCts != null)
            {
                try { _scanCts.Cancel(); } catch (ObjectDisposedException) { }
                return;
            }

            if (!IPAddress.TryParse(txtStart.Text.Trim(), out IPAddress? start) ||
                !IPAddress.TryParse(txtEnd.Text.Trim(), out IPAddress? end) || start == null || end == null ||
                start.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
                end.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            {
                MessageBox.Show("请输入合法的 IPv4 开始/结束地址！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (IpToUInt32(start) > IpToUInt32(end))
            {
                MessageBox.Show("开始 IP 地址不能大于结束 IP 地址，请检查范围！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var cts = new CancellationTokenSource();
            _scanCts = cts;
            CancellationToken probeToken = cts.Token;

            SetControlsRunning(true);
            txtBtnStart.Text = "取消扫描";
            txtLog.Clear();
            _results.Clear();
            _allReconciledItems.Clear();
            lblResultCount.Text = "";
            lblScanProgress.Text = "正在探测网段活跃 IP…";

            bool enableSnmp = chkSnmp.IsChecked == true;
            bool enableTcp = chkTcp.IsChecked != false;
            string snmpCommunity = txtCommunity.Text.Trim();
            int communityCount = snmpCommunity.Split(new[] { ',', ';', '|', ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            bool filterPc = chkFilterPc.IsChecked == true;

            ScanSafetyProfile profile = cboScanProfile.SelectedIndex switch
            {
                1 => ScanSafetyProfile.Rapid,
                2 => ScanSafetyProfile.OtSafe,
                _ => ScanSafetyProfile.Standard
            };

            ScanProfile lanProfile = profile switch
            {
                ScanSafetyProfile.Rapid => ScanProfile.Aggressive,
                ScanSafetyProfile.OtSafe => ScanProfile.Stealth,
                _ => ScanProfile.Standard
            };

            int maxConcurrency = profile switch
            {
                ScanSafetyProfile.Rapid => 32,
                ScanSafetyProfile.OtSafe => 2,
                _ => 16
            };

            AppendLog($"启动网络资产探测：模式={cboScanProfile.Text.Trim()}，并发={maxConcurrency}，端口指纹={(enableTcp ? "开启" : "关闭")}，SNMP={(enableSnmp ? $"开启（已配置 {Math.Max(1, communityCount)} 组凭据，已脱敏）" : "关闭")}");

            try
            {
                // 1) 范围基础扫描（Ping + ARP + 反向 DNS；工控档自动切入 Stealth 防冲击模式）
                List<LanScanEntry> found = await LanScanner.ScanRangeAsync(start, end, AppendLog, probeToken,
                    arpOnlineOnly: chkArpOnlineOnly.IsChecked != false, scanProfile: lanProfile);

                probeToken.ThrowIfCancellationRequested();

                AppendLog($"网段发现 {found.Count} 个活跃 IP，开始深度指纹识别（SNMP/Web/端口）…");
                lblScanProgress.Text = $"正在识别 {found.Count} 台设备指纹…";

                // 2) 并发深度指纹识别（收集入 ConcurrentBag 后一次性批量入表，彻底杜绝 BeginInvoke 竞态漏对账）
                int totalScanned = 0;
                int filteredPcCount = 0;
                var discoveredBag = new ConcurrentBag<ScanResultItem>();

                using (SemaphoreSlim gate = new SemaphoreSlim(maxConcurrency))
                {
                    List<Task> tasks = found.Select(entry => Task.Run(async () =>
                    {
                        bool entered = false;
                        try
                        {
                            probeToken.ThrowIfCancellationRequested();
                            await gate.WaitAsync(probeToken);
                            entered = true;

                            if (profile == ScanSafetyProfile.OtSafe)
                            {
                                await Task.Delay(40, probeToken); // 工控防冲击保护延时
                            }

                            NetworkDeviceFingerprint fp = await NetworkFingerprintService.IdentifyAsync(
                                entry.Ip, entry.DnsName, entry.MacAddress,
                                enableSnmp, snmpCommunity, profile, probeToken, enableTcpProbe: enableTcp);

                            int done = Interlocked.Increment(ref totalScanned);
                            if (done % 4 == 0 || done == found.Count)
                            {
                                _ = Dispatcher.BeginInvoke(new Action(() =>
                                    lblScanProgress.Text = $"正在识别指纹 {done}/{found.Count}…"));
                            }

                            if (filterPc && fp.IsTerminalPc)
                            {
                                Interlocked.Increment(ref filteredPcCount);
                                if (fp.DeviceType == "PC共享打印机")
                                {
                                    AppendLog($"[过滤排除] {entry.Ip} ({entry.DnsName ?? ""}) 识别为【PC挂靠共享打印机】(宿主终端电脑)，已自动剔除伪网络设备。");
                                }
                                else if (fp.DeviceType == "平板电脑")
                                {
                                    AppendLog($"[过滤排除] {entry.Ip} ({entry.DnsName ?? ""}) 识别为【移动平板电脑/PDA终端】({fp.Brand})，已自动剔除伪网络设备。");
                                }
                                else
                                {
                                    AppendLog($"[过滤排除] {entry.Ip} ({entry.DnsName ?? ""}) 识别为【终端电脑】(PC/办公机)，已自动忽略。");
                                }
                                return;
                            }

                            string finalMac = !string.IsNullOrWhiteSpace(fp.Mac) ? fp.Mac : (entry.MacAddress ?? "");

                            string resolvedBrand = fp.Brand;
                            string resolvedType = fp.DeviceType;
                            if (string.IsNullOrWhiteSpace(resolvedBrand) || resolvedBrand == "未知" || resolvedBrand == "-")
                            {
                                var (vBrand, vCat) = NetworkVendorFingerprintService.IdentifyVendor(finalMac);
                                if (vBrand != "未知厂商")
                                {
                                    resolvedBrand = vBrand;
                                    if (string.IsNullOrWhiteSpace(resolvedType) || resolvedType == "网络设备" || resolvedType == "通用设备")
                                        resolvedType = vCat;
                                }
                            }

                            discoveredBag.Add(new ScanResultItem
                            {
                                Ip = entry.Ip,
                                RoundTripMs = entry.RoundTripMs,
                                DeviceName = fp.DeviceName,
                                MacAddress = finalMac,
                                DeviceType = resolvedType,
                                Brand = resolvedBrand,
                                Model = fp.Model,
                                WebUrl = fp.WebUrl,
                                ExtraDetails = fp.ExtraDetails,
                                PortsText = fp.PortsText,
                                IsSelected = fp.DeviceType != "PC共享打印机" && fp.DeviceType != "平板电脑"
                            });
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch
                        {
                            // 探测异常单台忽略
                        }
                        finally
                        {
                            if (entered) gate.Release();
                        }
                    }, probeToken)).ToList();

                    await Task.WhenAll(tasks);
                }

                probeToken.ThrowIfCancellationRequested();

                // 按 IP 数值升序一次性写入结果表，再进入四态差异对账（零并发竞态）
                foreach (var item in discoveredBag.OrderBy(i => IPAddress.TryParse(i.Ip, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? IpToUInt32(ip) : uint.MaxValue))
                {
                    _results.Add(item);
                }
                lblResultCount.Text = $"（共找到 {_results.Count} 台网络设备/打印机）";

                AppendLog($"物理指纹探测完成！探测 {found.Count} 个活跃 IP，识别网络设备 {_results.Count} 台，自动排除终端电脑/平板/共享端 {filteredPcCount} 台。");

                // 3) 四态差异对账 (完全吻合 / 属性漂移 / 影子IT / 存量失联)
                await ReconcileWithAssetLedgerAsync(start, end, filterPc);

                lblScanProgress.Text = $"完成（网络设备: {_results.Count}，过滤终端: {filteredPcCount}）";

                UpdateBottomDeviceSummary();

                int coreInfraCount = _results.Count(x => !x.IsOfflineAsset && (x.DeviceType == "交换机" || x.DeviceType == "路由器" || x.DeviceType == "无线控制器(AC)" || x.DeviceType == "无线控制器"));
                int endpointCount = filteredPcCount + _results.Count(x => x.DeviceType == "PC共享打印机" || x.DeviceType == "平板电脑");
                if (coreInfraCount > 0 && endpointCount > 0)
                {
                    AppendLog("--------------------------------------------------------------------------------");
                    AppendLog("⚠️【网络架构安全合规基线警报】：");
                    AppendLog($"   本次探测网段内混合存在【核心骨干网络设备 ({coreInfraCount}台)】与【普通办公电脑/移动平板 ({endpointCount}台)】！");
                    AppendLog("   该拓扑特征属于典型「扁平化网络 (Flat Network)」，违反 CIS Controls 与等保三级管理面物理/逻辑隔离规范。");
                    AppendLog("   安全治理建议：请尽快规划独立的带外管理网段 (OOBM / Management VLAN)，彻底杜绝来自终端的横向渗透风险。");
                    AppendLog("--------------------------------------------------------------------------------");
                }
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
                CancelAndDisposeScanCts(ref _scanCts);
                SetControlsRunning(false);
                txtBtnStart.Text = "开始扫描";
            }
        }

        private void UpdateBottomDeviceSummary()
        {
            int printerCount = _results.Count(x => x.DeviceType == "打印机" || x.DeviceType == "网络打印机");
            int pcPrinterCount = _results.Count(x => x.DeviceType == "PC共享打印机");
            int switchCount = _results.Count(x => x.DeviceType == "交换机");
            int routerCount = _results.Count(x => x.DeviceType == "路由器");
            int acCount = _results.Count(x => x.DeviceType == "无线控制器(AC)" || x.DeviceType == "无线控制器");
            int apCount = _results.Count(x => x.DeviceType == "无线AP" || x.DeviceType == "无线AP(瘦)");
            int tabletCount = _results.Count(x => x.DeviceType == "平板电脑");
            int otherCount = _results.Count - printerCount - pcPrinterCount - switchCount - routerCount - acCount - apCount - tabletCount;

            var summarySb = new StringBuilder();
            summarySb.Append($"统计：交换机 {switchCount} 台 · 路由器 {routerCount} 台");
            if (acCount > 0) summarySb.Append($" · 无线AC {acCount} 台");
            if (apCount > 0) summarySb.Append($" · 无线AP {apCount} 台");
            if (printerCount > 0) summarySb.Append($" · 网络打印机 {printerCount} 台");
            if (pcPrinterCount > 0) summarySb.Append($" · PC共享打印机 {pcPrinterCount} 台");
            if (tabletCount > 0) summarySb.Append($" · 移动平板 {tabletCount} 台");
            if (otherCount > 0) summarySb.Append($" · 其他 {otherCount} 台");
            lblBottomSummary.Text = summarySb.ToString();
        }

        private void SetControlsRunning(bool isRunning)
        {
            txtStart.IsEnabled = !isRunning;
            txtEnd.IsEnabled = !isRunning;
            cboSubnetPreset.IsEnabled = !isRunning;
            cboScanProfile.IsEnabled = !isRunning;
            chkFilterPc.IsEnabled = !isRunning;
            chkSnmp.IsEnabled = !isRunning;
            txtCommunity.IsEnabled = !isRunning;
            chkTcp.IsEnabled = !isRunning;
            chkArpOnlineOnly.IsEnabled = !isRunning;
            btnDhcp.IsEnabled = !isRunning;
            btnViewTopology.IsEnabled = !isRunning;
            cboReconciliationFilter.IsEnabled = !isRunning;
            btnExportReport.IsEnabled = !isRunning;
            btnBatchShadow.IsEnabled = !isRunning;
        }

        private async void BtnDhcpImport_Click(object sender, RoutedEventArgs e)
        {
            if (_scanCts != null)
            {
                MessageBox.Show("当前已有扫描任务正在运行，请等待完成或先取消后再导入 DHCP。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            DhcpLeaseWindow dlg = new DhcpLeaseWindow();
            if (dlg.ShowDialogCentered(this) != true || dlg.SelectedLeases.Count == 0)
            {
                return;
            }

            var cts = new CancellationTokenSource();
            _scanCts = cts;
            CancellationToken probeToken = cts.Token;

            SetControlsRunning(true);
            txtBtnStart.Text = "取消扫描";
            txtLog.Clear();
            _results.Clear();
            _allReconciledItems.Clear();
            AppendLog($"[DHCP] 已从 DHCP 租约获取 {dlg.SelectedLeases.Count} 个目标，开始并发执行指纹识别与分类…");
            lblScanProgress.Text = $"正在识别 {dlg.SelectedLeases.Count} 台设备指纹…";

            bool enableSnmp = chkSnmp.IsChecked == true;
            bool enableTcp = chkTcp.IsChecked != false;
            string snmpCommunity = txtCommunity.Text.Trim();
            bool filterPc = chkFilterPc.IsChecked == true;

            ScanSafetyProfile profile = cboScanProfile.SelectedIndex switch
            {
                1 => ScanSafetyProfile.Rapid,
                2 => ScanSafetyProfile.OtSafe,
                _ => ScanSafetyProfile.Standard
            };
            int maxConcurrency = profile == ScanSafetyProfile.OtSafe ? 2 : 16;

            int totalScanned = 0;
            int filteredPcCount = 0;
            var discoveredBag = new ConcurrentBag<ScanResultItem>();

            try
            {
                using (SemaphoreSlim gate = new SemaphoreSlim(maxConcurrency))
                {
                    List<Task> tasks = dlg.SelectedLeases.Select(lease => Task.Run(async () =>
                    {
                        bool entered = false;
                        try
                        {
                            probeToken.ThrowIfCancellationRequested();
                            await gate.WaitAsync(probeToken);
                            entered = true;

                            NetworkDeviceFingerprint fp = await NetworkFingerprintService.IdentifyAsync(
                                lease.IpAddress, lease.HostName, lease.MacAddress,
                                enableSnmp, snmpCommunity, profile, probeToken, enableTcpProbe: enableTcp);

                            int done = Interlocked.Increment(ref totalScanned);
                            if (done % 4 == 0 || done == dlg.SelectedLeases.Count)
                            {
                                _ = Dispatcher.BeginInvoke(new Action(() =>
                                    lblScanProgress.Text = $"正在识别 DHCP 租约 {done}/{dlg.SelectedLeases.Count}…"));
                            }

                            if (filterPc && fp.IsTerminalPc)
                            {
                                Interlocked.Increment(ref filteredPcCount);
                                if (fp.DeviceType == "PC共享打印机")
                                {
                                    AppendLog($"[过滤排除] {lease.IpAddress} ({lease.HostName}) 识别为【PC挂靠共享打印机】(宿主终端电脑)，已自动剔除伪网络设备。");
                                }
                                else if (fp.DeviceType == "平板电脑")
                                {
                                    AppendLog($"[过滤排除] {lease.IpAddress} ({lease.HostName}) 识别为【移动平板电脑/PDA终端】({fp.Brand})，已自动剔除伪网络设备。");
                                }
                                else
                                {
                                    AppendLog($"[过滤排除] {lease.IpAddress} ({lease.HostName}) 识别为【终端电脑】(PC/办公机)，已自动忽略。");
                                }
                                return;
                            }

                            string finalMac = !string.IsNullOrWhiteSpace(fp.Mac) ? fp.Mac : lease.MacAddress;

                            string resolvedBrand2 = fp.Brand;
                            string resolvedType2 = fp.DeviceType;
                            if (string.IsNullOrWhiteSpace(resolvedBrand2) || resolvedBrand2 == "未知" || resolvedBrand2 == "-")
                            {
                                var (vBrand, vCat) = NetworkVendorFingerprintService.IdentifyVendor(finalMac);
                                if (vBrand != "未知厂商")
                                {
                                    resolvedBrand2 = vBrand;
                                    if (string.IsNullOrWhiteSpace(resolvedType2) || resolvedType2 == "网络设备" || resolvedType2 == "通用设备")
                                        resolvedType2 = vCat;
                                }
                            }

                            discoveredBag.Add(new ScanResultItem
                            {
                                Ip = lease.IpAddress,
                                DeviceName = !string.IsNullOrWhiteSpace(fp.DeviceName) ? fp.DeviceName : lease.HostName,
                                MacAddress = finalMac,
                                DeviceType = resolvedType2,
                                Brand = resolvedBrand2,
                                Model = fp.Model,
                                WebUrl = fp.WebUrl,
                                ExtraDetails = fp.ExtraDetails,
                                PortsText = fp.PortsText,
                                IsSelected = fp.DeviceType != "PC共享打印机" && fp.DeviceType != "平板电脑"
                            });
                        }
                        catch (OperationCanceledException) { throw; }
                        catch { }
                        finally { if (entered) gate.Release(); }
                    }, probeToken)).ToList();

                    await Task.WhenAll(tasks);
                }

                probeToken.ThrowIfCancellationRequested();

                foreach (var item in discoveredBag.OrderBy(i => IPAddress.TryParse(i.Ip, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? IpToUInt32(ip) : uint.MaxValue))
                {
                    _results.Add(item);
                }
                lblResultCount.Text = $"（共找到 {_results.Count} 台网络设备/打印机）";

                AppendLog($"DHCP 识别完成！共导入 {dlg.SelectedLeases.Count} 个租约，生成网络设备 {_results.Count} 台，自动排除电脑/平板/共享端 {filteredPcCount} 台。");

                // 执行差异对账
                await ReconcileWithAssetLedgerAsync(null, null, filterPc);

                lblScanProgress.Text = $"完成（网络设备: {_results.Count}，已过滤终端: {filteredPcCount}）";
                UpdateBottomDeviceSummary();
            }
            catch (OperationCanceledException)
            {
                AppendLog("用户取消了 DHCP 指纹识别。");
                lblScanProgress.Text = "已取消";
            }
            catch (Exception ex)
            {
                AppendLog($"[DHCP 识别异常] {ex.Message}");
                lblScanProgress.Text = "识别失败";
            }
            finally
            {
                CancelAndDisposeScanCts(ref _scanCts);
                SetControlsRunning(false);
                txtBtnStart.Text = "开始扫描";
            }
        }

        #region 四态差异对账与资产审计 (完全吻合 / 属性漂移 / 影子IT / 存量失联)

        private async Task ReconcileWithAssetLedgerAsync(IPAddress? startIp, IPAddress? endIp, bool filterPc = true)
        {
            try
            {
                AppendLog("正在与资产库执行四态差异对账 (影子IT / 属性漂移 / 完全吻合 / 存量失联)...");
                List<Asset> allAssets = await _assetRepository.GetAllAssetsForReportAsync();

                Dictionary<string, List<Asset>> macDict = new(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, List<Asset>> ipDict = new(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, List<Asset>> nameDict = new(StringComparer.OrdinalIgnoreCase);

                foreach (var a in allAssets)
                {
                    if (!string.IsNullOrWhiteSpace(a.MacAddress))
                    {
                        foreach (var rawMac in a.MacAddress.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            string normMac = NormalizeMac(rawMac);
                            if (normMac.Length == 12)
                            {
                                if (!macDict.TryGetValue(normMac, out var list))
                                {
                                    list = new List<Asset>();
                                    macDict[normMac] = list;
                                }
                                list.Add(a);
                            }
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(a.IPAddress))
                    {
                        foreach (var rawIp in a.IPAddress.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            string ip = rawIp.Trim();
                            if (ip.Length == 0) continue;
                            if (!ipDict.TryGetValue(ip, out var list))
                            {
                                list = new List<Asset>();
                                ipDict[ip] = list;
                            }
                            list.Add(a);
                        }
                    }

                    // 索引资产名称与主机名（用于同名资产自动归并，消除重名死账）
                    if (!string.IsNullOrWhiteSpace(a.AssetName))
                    {
                        string an = a.AssetName.Trim();
                        if (!nameDict.TryGetValue(an, out var list))
                        {
                            list = new List<Asset>();
                            nameDict[an] = list;
                        }
                        list.Add(a);
                    }
                    if (!string.IsNullOrWhiteSpace(a.HostName) && !string.Equals(a.HostName.Trim(), a.AssetName?.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        string hn = a.HostName.Trim();
                        if (!nameDict.TryGetValue(hn, out var list))
                        {
                            list = new List<Asset>();
                            nameDict[hn] = list;
                        }
                        list.Add(a);
                    }
                }

                HashSet<string> matchedSwNos = new(StringComparer.OrdinalIgnoreCase);

                // 1. 比对当前扫描发现的在线设备
                foreach (var item in _results)
                {
                    string normMac = NormalizeMac(item.MacAddress);
                    Asset? matchedByMac = null;
                    if (!string.IsNullOrEmpty(normMac) && macDict.TryGetValue(normMac, out var macAssets))
                    {
                        matchedByMac = macAssets.FirstOrDefault();
                    }

                    Asset? matchedByIp = null;
                    if (!string.IsNullOrWhiteSpace(item.Ip) && ipDict.TryGetValue(item.Ip.Trim(), out var ipAssets))
                    {
                        matchedByIp = ipAssets.FirstOrDefault();
                    }

                    Asset? matchedByName = null;
                    if (!string.IsNullOrWhiteSpace(item.DeviceName))
                    {
                        string devName = item.DeviceName.Trim();
                        if (nameDict.TryGetValue(devName, out var nameAssets))
                        {
                            matchedByName = nameAssets.FirstOrDefault();
                        }
                        else if (devName.Contains('.'))
                        {
                            string shortName = devName.Split('.')[0].Trim();
                            if (nameDict.TryGetValue(shortName, out var shortAssets))
                            {
                                matchedByName = shortAssets.FirstOrDefault();
                            }
                        }
                    }

                    if (matchedByMac != null)
                    {
                        matchedSwNos.Add(matchedByMac.SwNo);
                        item.ExistingSwNo = matchedByMac.SwNo;

                        bool ipMatches = !string.IsNullOrWhiteSpace(matchedByMac.IPAddress) &&
                                         matchedByMac.IPAddress.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                                             .Any(x => string.Equals(x.Trim(), item.Ip?.Trim(), StringComparison.OrdinalIgnoreCase));
                        if (ipMatches)
                        {
                            item.ReconciliationStatus = "✅ 完全吻合";
                            item.Status = "已纳管";
                            item.IsSelected = false; // 已完全吻合的默认不勾选入库
                        }
                        else
                        {
                            item.ReconciliationStatus = "⚠️ 属性漂移";
                            item.Status = "IP漂移";
                            item.ExtraDetails = (string.IsNullOrWhiteSpace(item.ExtraDetails) ? "" : item.ExtraDetails + " | ") +
                                                $"台账原IP: {matchedByMac.IPAddress} (SwNo:{matchedByMac.SwNo})";
                            item.IsSelected = false;
                        }
                    }
                    else if (matchedByIp != null)
                    {
                        // IP 吻合但 MAC 不同（可能是换机冒用、或DHCP重新分配给新设备）
                        matchedSwNos.Add(matchedByIp.SwNo);
                        item.ExistingSwNo = matchedByIp.SwNo;
                        item.ReconciliationStatus = "⚠️ 属性漂移";
                        item.Status = "MAC变动";
                        item.ExtraDetails = (string.IsNullOrWhiteSpace(item.ExtraDetails) ? "" : item.ExtraDetails + " | ") +
                                            $"台账原MAC: {matchedByIp.MacAddress} (SwNo:{matchedByIp.SwNo})";
                        item.IsSelected = true;
                    }
                    else if (matchedByName != null)
                    {
                        // 发现与手工建档资产同名（尚未绑定或已上线未填MAC）：标记为待归并，避免新建重复实体
                        matchedSwNos.Add(matchedByName.SwNo);
                        item.ExistingSwNo = matchedByName.SwNo;
                        item.ReconciliationStatus = "🔄 同名待归并";
                        item.Status = "同名待归并";
                        item.ExtraDetails = (string.IsNullOrWhiteSpace(item.ExtraDetails) ? "" : item.ExtraDetails + " | ") +
                                            $"与手工台账【{matchedByName.AssetName} ({matchedByName.SwNo})】同名，确认入库将自动归并补全网络信息";
                        item.IsSelected = true;
                    }
                    else
                    {
                        // 既无 MAC 又无 IP 且无同名匹配 → 真正的影子IT
                        item.ReconciliationStatus = "🔥 影子IT";
                        item.Status = "未纳管(影子IT)";
                        item.IsSelected = item.DeviceType != "PC共享打印机" && item.DeviceType != "平板电脑";
                    }
                }

                // 2. 统计网段内存量失联资产 (台账在用但本次未扫描到；若勾选过滤终端电脑，则不把普通 PC/笔记本误判为网络设备失联)
                if (startIp != null && endIp != null)
                {
                    uint startInt = IpToUInt32(startIp);
                    uint endInt = IpToUInt32(endIp);

                    var offlineAssets = allAssets.Where(a =>
                    {
                        if (matchedSwNos.Contains(a.SwNo)) return false;
                        if (string.Equals(a.Status, "报废", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(a.Status, "退役", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(a.Status, "闲置", StringComparison.OrdinalIgnoreCase)) return false;

                        if (filterPc && IsTerminalEndpointType(a.DeviceType)) return false;

                        if (!string.IsNullOrWhiteSpace(a.IPAddress))
                        {
                            foreach (var rawIp in a.IPAddress.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                if (IPAddress.TryParse(rawIp.Trim(), out var ip) &&
                                    ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                                {
                                    uint val = IpToUInt32(ip);
                                    if (val >= startInt && val <= endInt) return true;
                                }
                            }
                        }
                        return false;
                    }).ToList();

                    foreach (var off in offlineAssets)
                    {
                        var offlineItem = new ScanResultItem
                        {
                            Ip = off.IPAddress ?? "-",
                            DeviceName = !string.IsNullOrWhiteSpace(off.AssetName) ? off.AssetName : (!string.IsNullOrWhiteSpace(off.HostName) ? off.HostName : (off.Model ?? "离线设备")),
                            MacAddress = off.MacAddress ?? "-",
                            DeviceType = off.DeviceType ?? "网络设备",
                            Brand = off.Brand ?? "-",
                            Model = off.Model ?? "-",
                            ExistingSwNo = off.SwNo,
                            ReconciliationStatus = "💤 存量失联",
                            Status = "脱机失联",
                            ExtraDetails = $"责任人: {(string.IsNullOrWhiteSpace(off.OwnerName) ? "-" : off.OwnerName)} · 部门: {(string.IsNullOrWhiteSpace(off.Department) ? "-" : off.Department)} · 状态: {off.Status}",
                            IsSelected = false,
                            IsOfflineAsset = true
                        };
                        _results.Add(offlineItem);
                    }
                }

                // 更新全部缓存副本
                _allReconciledItems.Clear();
                _allReconciledItems.AddRange(_results);

                // 更新下拉筛选框计数
                UpdateReconciliationFilterCounts();

                // 日志输出对账结论
                int shadowCount = _results.Count(r => r.ReconciliationStatus.Contains("影子IT"));
                int mergeCount = _results.Count(r => r.ReconciliationStatus.Contains("同名待归并"));
                int driftCount = _results.Count(r => r.ReconciliationStatus.Contains("属性漂移"));
                int matchCount = _results.Count(r => r.ReconciliationStatus.Contains("完全吻合"));
                int offlineCount = _results.Count(r => r.ReconciliationStatus.Contains("存量失联"));

                AppendLog("--------------------------------------------------------------------------------");
                AppendLog("📊【企业级 CMDB 差异对账与资产审计报告】：");
                AppendLog($"   ✅ 完全吻合：{matchCount} 台 (台账与网络一致，正常在线)");
                AppendLog($"   🔄 同名待归并：{mergeCount} 台 (扫描发现与手工台账同名，可自动实体归并补全)");
                AppendLog($"   ⚠️ 属性漂移：{driftCount} 台 (MAC已登记但IP变动/或IP重分配)");
                AppendLog($"   🔥 影子IT：{shadowCount} 台 (网络在线但从未在台账建档的高危资产)");
                AppendLog($"   💤 存量失联：{offlineCount} 台 (台账记录在用但未响应Ping/ARP脱机设备)");
                if (mergeCount > 0)
                {
                    AppendLog($"   🔄【实体归并提示】：检测到 {mergeCount} 台设备与手工台账同名，点击上方「🔄 仅选待归并」并执行「入库 / 归并至台账」可自动合并，杜绝重名双份资产！");
                }
                if (shadowCount > 0)
                {
                    AppendLog("   🚨【合规行动指引】：检测到全网存在未建档的【影子IT】，请点击上方「🔥 仅选影子IT」并执行「入库 / 归并至台账」纳管！");
                }
                AppendLog("--------------------------------------------------------------------------------");

                dgvResults.Items.Refresh();
            }
            catch (Exception ex)
            {
                AppendLog($"[对账比对异常] {ex.Message}");
            }
        }

        private static bool IsTerminalEndpointType(string? deviceType)
        {
            if (string.IsNullOrWhiteSpace(deviceType)) return false;
            string dt = deviceType.Trim();
            return dt.Contains("台式", StringComparison.OrdinalIgnoreCase) ||
                   dt.Contains("笔记本", StringComparison.OrdinalIgnoreCase) ||
                   dt.Contains("电脑", StringComparison.OrdinalIgnoreCase) ||
                   dt.Contains("工作站", StringComparison.OrdinalIgnoreCase) ||
                   dt.Contains("平板", StringComparison.OrdinalIgnoreCase) ||
                   dt.Contains("PC", StringComparison.OrdinalIgnoreCase) ||
                   dt.Contains("Desktop", StringComparison.OrdinalIgnoreCase) ||
                   dt.Contains("Laptop", StringComparison.OrdinalIgnoreCase) ||
                   dt.Contains("Mac", StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeMac(string? mac)
        {
            if (string.IsNullOrWhiteSpace(mac)) return string.Empty;
            return new string(mac.Where(c => char.IsAsciiHexDigit(c)).ToArray()).ToUpperInvariant();
        }

        private void UpdateReconciliationFilterCounts()
        {
            int total = _allReconciledItems.Count;
            int shadow = _allReconciledItems.Count(r => r.ReconciliationStatus.Contains("影子IT"));
            int merge = _allReconciledItems.Count(r => r.ReconciliationStatus.Contains("同名待归并"));
            int drift = _allReconciledItems.Count(r => r.ReconciliationStatus.Contains("属性漂移"));
            int match = _allReconciledItems.Count(r => r.ReconciliationStatus.Contains("完全吻合"));
            int offline = _allReconciledItems.Count(r => r.ReconciliationStatus.Contains("存量失联"));

            if (cboReconciliationFilter.Items.Count >= 6)
            {
                ((ComboBoxItem)cboReconciliationFilter.Items[0]).Content = $"全部设备 ({total})";
                ((ComboBoxItem)cboReconciliationFilter.Items[1]).Content = $"影子IT ({shadow})";
                ((ComboBoxItem)cboReconciliationFilter.Items[2]).Content = $"同名待归并 ({merge})";
                ((ComboBoxItem)cboReconciliationFilter.Items[3]).Content = $"属性漂移 ({drift})";
                ((ComboBoxItem)cboReconciliationFilter.Items[4]).Content = $"完全吻合 ({match})";
                ((ComboBoxItem)cboReconciliationFilter.Items[5]).Content = $"存量失联 ({offline})";
            }
        }

        private void CboReconciliationFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || _allReconciledItems.Count == 0) return;
            int index = cboReconciliationFilter.SelectedIndex;

            _results.Clear();
            IEnumerable<ScanResultItem> filtered = index switch
            {
                1 => _allReconciledItems.Where(r => r.ReconciliationStatus.Contains("影子IT")),
                2 => _allReconciledItems.Where(r => r.ReconciliationStatus.Contains("同名待归并")),
                3 => _allReconciledItems.Where(r => r.ReconciliationStatus.Contains("属性漂移")),
                4 => _allReconciledItems.Where(r => r.ReconciliationStatus.Contains("完全吻合")),
                5 => _allReconciledItems.Where(r => r.ReconciliationStatus.Contains("存量失联")),
                _ => _allReconciledItems
            };

            foreach (var item in filtered)
            {
                _results.Add(item);
            }
            lblResultCount.Text = $"（当前展示 {_results.Count} / 共 {_allReconciledItems.Count} 台）";
        }

        private void BtnBatchMerge_Click(object sender, RoutedEventArgs e)
        {
            cboReconciliationFilter.SelectedIndex = 2; // 切换到同名待归并视图
            foreach (var item in _results)
            {
                item.IsSelected = item.ReconciliationStatus.Contains("同名待归并");
            }
            dgvResults.Items.Refresh();
            MessageBox.Show($"已为您自动过滤并勾选所有【同名待归并】设备，共 {_results.Count(r => r.IsSelected)} 台！\n可直接点击「入库 / 归并至台账」补全物理信息并合并记录。",
                "同名实体归并", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnBatchShadow_Click(object sender, RoutedEventArgs e)
        {
            cboReconciliationFilter.SelectedIndex = 1; // 切换到影子IT视图
            foreach (var item in _results)
            {
                item.IsSelected = item.ReconciliationStatus.Contains("影子IT") &&
                                  item.DeviceType != "PC共享打印机" &&
                                  item.DeviceType != "平板电脑";
            }
            dgvResults.Items.Refresh();
            MessageBox.Show($"已为您自动过滤并勾选所有【影子IT】设备，共 {_results.Count(r => r.IsSelected)} 台！\n可直接点击「入库 / 归并至台账」进行纳管。",
                "影子IT快速纳管", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnExportReport_Click(object sender, RoutedEventArgs e)
        {
            if (_allReconciledItems.Count == 0)
            {
                MessageBox.Show("当前暂无对账数据，请先执行扫描！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "导出网络资产差异对账审计报告",
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"网络资产差异对账报告_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };

            if (dlg.ShowDialog(this) == true)
            {
                try
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("对账状态,CMDB资产编号,设备类型,品牌,型号/描述,设备名称,IP地址,MAC地址,响应延迟(ms),开放端口,Web管理地址,附加详情与拓扑上联");
                    foreach (var item in _allReconciledItems)
                    {
                        sb.AppendLine(string.Join(",",
                            EscapeCsv(item.ReconciliationStatus),
                            EscapeCsv(item.ExistingSwNo),
                            EscapeCsv(item.DeviceType),
                            EscapeCsv(item.Brand),
                            EscapeCsv(item.Model),
                            EscapeCsv(item.DeviceName),
                            EscapeCsv(item.Ip),
                            EscapeCsv(item.MacAddress),
                            EscapeCsv(item.RoundTripMs?.ToString() ?? "-"),
                            EscapeCsv(item.PortsText),
                            EscapeCsv(item.WebUrl),
                            EscapeCsv(item.ExtraDetails)));
                    }
                    File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
                    MessageBox.Show($"对账审计报告导出成功！\n文件保存在：{dlg.FileName}", "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private static string EscapeCsv(string? val) => CsvUtils.Escape(val ?? string.Empty);

        private void BtnViewTopology_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                NetworkTopologyWindow topoWin = new();
                topoWin.ShowDialogCentered(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show("打开拓扑图失败：" + ex.Message, "系统提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        #endregion

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _results)
            {
                if (!item.IsOfflineAsset) item.IsSelected = true;
            }
            dgvResults.Items.Refresh();
        }

        private void BtnInvertSelect_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _results)
            {
                if (!item.IsOfflineAsset) item.IsSelected = !item.IsSelected;
            }
            dgvResults.Items.Refresh();
        }

        private void BtnOpenWeb_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string url && !string.IsNullOrWhiteSpace(url))
            {
                if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri) ||
                    (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                {
                    MessageBox.Show("出于安全限制，仅允许打开标准 http:// 或 https:// 管理页面。", "安全拦截",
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
                    MessageBox.Show("无法打开管理页面：" + ex.Message, "提示",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private async void BtnAddToLedger_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前角色为只读权限，无法执行资产归并入库。", "权限限制",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            List<ScanResultItem> selected = _results.Where(r => r.IsSelected && !r.IsOfflineAsset).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请先勾选要入库的网络设备（脱机存量设备已在台账中，无需入库）！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 全球IT经理级安全防线 1：拦截移动平板/PDA误入库为网络设备
            var tablets = selected.Where(r => r.DeviceType == "平板电脑").ToList();
            if (tablets.Count > 0)
            {
                var ans = MessageBox.Show(
                    $"检测到勾选的设备中包含 {tablets.Count} 台【移动平板电脑/PDA】（如 {string.Join(", ", tablets.Take(3).Select(p => p.Ip))} 等）。\n\n" +
                    "【企业IT资产治理与运维安全预警】：\n" +
                    "此类设备本质为移动业务终端（Android/iPad/车间PDA），并非网络基础设施。\n" +
                    "若直接入库为网络设备，员工下班锁柜或息屏断网将导致系统频繁产生「设备失联脱机」虚假报警，且无法按移动终端口径进行合规与折旧审计。\n\n" +
                    "请选择处理方案：\n" +
                    "【是(Y)】：转存为【平板电脑】终端资产登记入库（推荐）；\n" +
                    "【否(N)】：跳过平板电脑，仅将其他网络设备入库；\n" +
                    "【取消】：中止本次入库操作。",
                    "移动平板/PDA终端资产入库引导",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);

                if (ans == MessageBoxResult.Cancel)
                {
                    return;
                }
                else if (ans == MessageBoxResult.No)
                {
                    foreach (var t in tablets) t.IsSelected = false;
                    selected.RemoveAll(r => r.DeviceType == "平板电脑");
                    dgvResults.Items.Refresh();
                    if (selected.Count == 0) return;
                }
            }

            // 全球IT经理级安全防线 2：拦截普通PC宿主挂靠共享打印机误入库为网络设备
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
                    foreach (var p in pcPrinters) p.IsSelected = false;
                    selected.RemoveAll(r => r.DeviceType == "PC共享打印机");
                    dgvResults.Items.Refresh();
                    if (selected.Count == 0) return;
                }
            }

            string presetSite = (cboSubnetPreset.SelectedItem as ComboBoxItem)?.Tag is SubnetZoneRule presetRule
                ? presetRule.Site ?? string.Empty
                : string.Empty;

            btnAddToLedger.IsEnabled = false;
            try
            {
                int added = 0, merged = 0, skipped = 0;
                StringBuilder skippedNote = new StringBuilder();
                foreach (ScanResultItem item in selected)
                {
                    var (ok, swNo, reason) = await _assetRepository.AddDiscoveredNetworkDeviceAsync(
                        item.Ip, item.DeviceName ?? "", item.MacAddress ?? "", CurrentUser.RealName ?? "Admin",
                        item.DeviceType, item.Brand, item.Model,
                        targetSwNo: item.ExistingSwNo, site: presetSite);

                    if (ok)
                    {
                        item.IsSelected = false;
                        if (reason.Contains("归并"))
                        {
                            merged++;
                            item.Status = "已归并补全";
                            item.ExistingSwNo = swNo;
                            item.ReconciliationStatus = "✅ 完全吻合";
                            item.ExtraDetails = (string.IsNullOrWhiteSpace(item.ExtraDetails) ? "" : item.ExtraDetails + " | ") + "已完成同名实体对账归并";
                        }
                        else
                        {
                            added++;
                            item.Status = "已入库";
                            item.ExistingSwNo = swNo;
                            item.ReconciliationStatus = "✅ 完全吻合";
                        }
                    }
                    else
                    {
                        skipped++;
                        item.Status = "已存在";
                        skippedNote.AppendLine($"  {item.Ip} → {reason}（{swNo}）");
                    }
                }

                UpdateReconciliationFilterCounts();
                string msg = $"处理完成：新入库 {added} 台网络设备，同名归并补全 {merged} 台，跳过 {skipped} 台。";
                if (skipped > 0) msg += Environment.NewLine + "跳过明细：" + Environment.NewLine + skippedNote;
                MessageBox.Show(msg, "入库与归并结果", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("入库与归并失败：" + ex.Message, "系统错误",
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
            CancelAndDisposeScanCts(ref _scanCts);
            Close();
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            CancelAndDisposeScanCts(ref _scanCts);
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

        private bool _isSelected = true;
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }
        }

        private string _reconciliationStatus = "🔥 影子IT";
        public string ReconciliationStatus
        {
            get => _reconciliationStatus;
            set
            {
                if (_reconciliationStatus != value)
                {
                    _reconciliationStatus = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ReconciliationStatus)));
                }
            }
        }

        private string _existingSwNo = "";
        public string ExistingSwNo
        {
            get => _existingSwNo;
            set
            {
                if (_existingSwNo != value)
                {
                    _existingSwNo = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ExistingSwNo)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StatusDisplay)));
                }
            }
        }

        public bool IsOfflineAsset { get; set; } = false;

        public bool HasWebUrl => !string.IsNullOrWhiteSpace(WebUrl);

        public string LatencyDisplay => IsOfflineAsset ? "脱机" : (RoundTripMs.HasValue ? $"{RoundTripMs.Value} ms" : "-");

        public string StatusDisplay => !string.IsNullOrWhiteSpace(ExistingSwNo) && !Status.Contains(ExistingSwNo, StringComparison.OrdinalIgnoreCase)
            ? $"{Status} ({ExistingSwNo})"
            : Status;

        public string DeviceTypeDisplay => DeviceType switch
        {
            "网络打印机" => "🖨️ 网络打印机",
            "打印机" => "🖨️ 网络打印机",
            "PC共享打印机" => "⚠️ PC共享打印机",
            "无线控制器(AC)" => "📡 无线控制器(AC)",
            "无线控制器" => "📡 无线控制器(AC)",
            "无线AP" => "📶 无线AP",
            "无线AP(瘦)" => "📶 无线AP",
            "平板电脑" => "📱 移动平板/PDA",
            "交换机" => "🔀 交换机",
            "路由器" => "🌐 路由器",
            "防火墙" => "🛡️ 防火墙",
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
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StatusDisplay)));
                }
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
