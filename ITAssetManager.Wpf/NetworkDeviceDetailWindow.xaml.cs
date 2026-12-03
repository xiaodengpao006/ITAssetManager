using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 网络设备详情页（Phase 1，只读展示）：
    /// 基本信息 / 网络信息 / 运行状态 + 变更履历 + 维修记录。
    /// 网络设备与资产是同一行数据（Assets_Master），履历与维修直接复用现有查询，无重复数据。
    /// [立即检测]（Ping/DNS/TCP）将在 Phase 2 开放。
    /// </summary>
    public partial class NetworkDeviceDetailWindow : Window
    {
        private readonly string _swNo;
        private readonly AssetRepository _assetRepository = new();
        private readonly WorkOrderRepository _workOrderRepository = new();
        private readonly NetworkDeviceConfigRepository _configRepo = new();
        private readonly System.Threading.CancellationTokenSource _closeCts = new();
        private bool _isClosed;
        private List<SwitchPortItem> _switchPorts = new();

        public NetworkDeviceDetailWindow() : this("") { }

        public NetworkDeviceDetailWindow(string swNo)
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            _swNo = swNo;
            Title = $"网络设备详情 - [{swNo}]";
            Closing += (_, _) =>
            {
                _isClosed = true;
                try { _closeCts.Cancel(); } catch { }
            };
            Closed += (_, _) => _closeCts.Dispose();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }

        private async Task LoadAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetNetworkDeviceDetailAsync(_swNo);
                if (dt == null || dt.Rows.Count == 0)
                {
                    MessageBox.Show("未找到该网络设备记录（可能已删除）！", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    Close();
                    return;
                }

                DataRow row = dt.Rows[0];

                // 基本信息
                lblName.Text = Value(row, "名称");
                lblType.Text = Value(row, "设备类型");
                lblBrand.Text = Value(row, "品牌");
                lblModel.Text = Value(row, "型号");
                lblSn.Text = Value(row, "序列号");
                lblSwNo.Text = Value(row, "资产编号");
                lblSite.Text = Value(row, "厂区");
                lblFloor.Text = Value(row, "楼层");
                lblCabinet.Text = Value(row, "机房");
                lblOwner.Text = Value(row, "负责人");
                lblDept.Text = Value(row, "部门");
                lblAssetStatus.Text = Value(row, "资产状态");

                // 网络信息
                lblIp.Text = Value(row, "管理IP");
                lblMac.Text = Value(row, "MAC地址");
                lblVlan.Text = Value(row, "VLAN");
                lblGateway.Text = Value(row, "网关");
                lblDns.Text = Value(row, "DNS");

                // 运行状态
                string netStatus = Value(row, "网络状态");
                lblNetStatus.Text = NetStatusVisuals.Display(netStatus);
                dotNetStatus.Fill = NetStatusVisuals.ResolveBrush(netStatus);
                lblLastCheck.Text = row["最后检测"] == DBNull.Value
                    ? "—"
                    : Convert.ToDateTime(row["最后检测"]).ToString("yyyy-MM-dd HH:mm");
                lblPing.Text = row["Ping延迟"] == DBNull.Value
                    ? "—"
                    : Convert.ToInt32(row["Ping延迟"]) + " ms";

                // 变更履历 + 维修记录 + 检测记录（复用现有查询）
                DataTable logs = await _assetRepository.GetAssetLogsPageAsync(_swNo, 0, 50);
                dgvLogs.ItemsSource = logs?.DefaultView;

                DataTable workOrders = await _workOrderRepository.GetWorkOrdersAsync(_swNo);
                dgvWorkOrders.ItemsSource = workOrders?.DefaultView;

                DataTable checks = await _assetRepository.GetNetworkCheckHistoryAsync(_swNo);
                dgvChecks.ItemsSource = checks?.DefaultView;

                // 网络设备配置版本库
                var configs = await _configRepo.GetConfigsAsync(_swNo);
                dgvConfigs.ItemsSource = configs;

                // 打印机专属 SNMP 智能耗材与印量看板检查
                string devType = lblType.Text ?? "";
                string devName = lblName.Text ?? "";
                string ip = NetworkDiagnosticsService.FirstIp(lblIp.Text);
                bool isPrinter = devType.Contains("打印") || devName.Contains("打印");
                if (isPrinter && !string.IsNullOrEmpty(ip))
                {
                    bdPrinterSnmpCard.Visibility = Visibility.Visible;
                    _ = LoadPrinterSnmpAsync(ip);
                }
                else
                {
                    bdPrinterSnmpCard.Visibility = Visibility.Collapsed;
                }

                // 交换机与路由器专属 SNMP 端口与设备监控看板检查
                bool isSwitchOrRouter = devType.Contains("交换") || devType.Contains("路由") || devType.Contains("防火墙") ||
                                        devName.Contains("交换") || devName.Contains("路由") || devName.Contains("防火墙");
                if (isSwitchOrRouter && !string.IsNullOrEmpty(ip))
                {
                    bdSwitchSnmpCard.Visibility = Visibility.Visible;
                    _ = LoadSwitchSnmpAsync(ip);
                }
                else
                {
                    bdSwitchSnmpCard.Visibility = Visibility.Collapsed;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载详情失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string Value(DataRow row, string column)
            => row[column]?.ToString() ?? "";

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前账号无权编辑网络设备资产！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            AssetEditWindow editWin = new AssetEditWindow(_swNo);
            if (editWin.ShowDialogCentered(this) == true)
            {
                _ = LoadAsync();
            }
        }

        private async void BtnWorkOrder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                WorkOrderWindow workWin = new WorkOrderWindow(_swNo);
                workWin.ShowDialogCentered(this);
                await LoadAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("NetworkDeviceDetailWindow.BtnWorkOrder_Click", ex);
            }
        }

        /// <summary>立即检测：Ping + DNS + TCP 22/80/443 → 结果面板展示 → 落库回填（历史写 Network_Check_Logs）</summary>
        private async void BtnCheckNow_Click(object sender, RoutedEventArgs e)
        {
            string ip = NetworkDiagnosticsService.FirstIp(lblIp.Text);
            if (string.IsNullOrEmpty(ip))
            {
                MessageBox.Show("该设备未填写有效的管理 IP，无法检测。\n请先通过「编辑资产」填写 IP 地址。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnCheckNow.IsEnabled = false;
            btnCheckNow.Content = "检测中...";
            lblDiagResult.Text = $"正在检测 {ip}（Ping + DNS + TCP 22/80/443）…";

            try
            {
                NetworkDiagResult result = await NetworkDiagnosticsService.CheckAsync(ip, NetworkDiagnosticsService.DefaultPorts, _closeCts.Token);
                if (_isClosed) return;

                if (CurrentUser.CanEditAssets)
                {
                    await _assetRepository.SaveNetworkCheckAsync(
                        _swNo, result.Status, result.PingMs, result.DnsOk, result.PortsText,
                        CurrentUser.RealName ?? "Admin");
                    await LoadAsync();
                }

                lblDiagResult.Text = result.SummaryText + Environment.NewLine + $"检测结论：{result.Status}";
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                MessageBox.Show("检测失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (!_isClosed)
                {
                    btnCheckNow.IsEnabled = true;
                    btnCheckNow.Content = "立即检测";
                }
            }
        }

        private async Task LoadPrinterSnmpAsync(string ip)
        {
            if (_isClosed) return;
            btnRefreshPrinterSnmp.IsEnabled = false;
            btnRefreshPrinterSnmp.Content = "采集中...";

            try
            {
                var snmp = await PrinterSnmpService.QueryPrinterAsync(ip, "public", 161, 2500, _closeCts.Token);
                if (_isClosed) return;

                if (snmp.Success)
                {
                    lblPrinterStatusText.Text = snmp.StatusText;
                    try
                    {
                        if (new BrushConverter().ConvertFromString(snmp.StatusColor ?? "#10B981") is Brush brush)
                        {
                            if (brush.CanFreeze) brush.Freeze();
                            dotPrinterStatus.Fill = brush;
                        }
                    }
                    catch
                    {
                        dotPrinterStatus.Fill = Brushes.Green;
                    }

                    lblPrinterTotalPages.Text = snmp.TotalPages.HasValue
                        ? $"{snmp.TotalPages.Value:N0} 张"
                        : "暂不支持";

                    lblPrinterUptime.Text = string.IsNullOrEmpty(snmp.SysUpTime) ? "—" : snmp.SysUpTime;
                    lblPrinterScreenText.Text = string.IsNullOrEmpty(snmp.ScreenText) ? "就绪" : snmp.ScreenText;

                    if (snmp.Alerts != null && snmp.Alerts.Count > 0)
                    {
                        bdPrinterAlertBanner.Visibility = Visibility.Visible;
                        txtPrinterAlerts.Text = string.Join("； ", snmp.Alerts);
                    }
                    else
                    {
                        bdPrinterAlertBanner.Visibility = Visibility.Collapsed;
                    }

                    icPrinterSupplies.ItemsSource = snmp.Supplies;

                    if (snmp.Trays != null && snmp.Trays.Count > 0)
                    {
                        dpTraysPanel.Visibility = Visibility.Visible;
                        icPrinterTrays.ItemsSource = snmp.Trays;
                    }
                    else
                    {
                        dpTraysPanel.Visibility = Visibility.Collapsed;
                    }
                }
                else
                {
                    lblPrinterStatusText.Text = "SNMP 未响应";
                    dotPrinterStatus.Fill = Brushes.OrangeRed;
                    lblPrinterTotalPages.Text = "—";
                    lblPrinterUptime.Text = "—";
                    lblPrinterScreenText.Text = string.IsNullOrEmpty(snmp.ErrorMessage) ? "未开启 SNMP 或不可达" : snmp.ErrorMessage;

                    bdPrinterAlertBanner.Visibility = Visibility.Visible;
                    txtPrinterAlerts.Text = "SNMP 协议探测超时 (UDP 161)。请确认该打印机已在后台开启 SNMP 协议（团体名：public），或网络防火墙未阻断 161 端口。";
                    icPrinterSupplies.ItemsSource = null;
                    dpTraysPanel.Visibility = Visibility.Collapsed;
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!_isClosed)
                {
                    lblPrinterStatusText.Text = "采集异常";
                    dotPrinterStatus.Fill = Brushes.Red;
                    lblPrinterScreenText.Text = ex.Message;
                    bdPrinterAlertBanner.Visibility = Visibility.Visible;
                    txtPrinterAlerts.Text = "SNMP 采集异常：" + ex.Message;
                }
            }
            finally
            {
                if (!_isClosed)
                {
                    btnRefreshPrinterSnmp.IsEnabled = true;
                    btnRefreshPrinterSnmp.Content = "刷新耗材";
                }
            }
        }

        private async void BtnRefreshPrinterSnmp_Click(object sender, RoutedEventArgs e)
        {
            string ip = NetworkDiagnosticsService.FirstIp(lblIp.Text);
            if (string.IsNullOrEmpty(ip))
            {
                MessageBox.Show("该设备未填写有效的管理 IP，无法采集 SNMP 数据！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            await LoadPrinterSnmpAsync(ip);
        }

        private async Task LoadSwitchSnmpAsync(string ip)
        {
            if (_isClosed) return;
            btnRefreshSwitchSnmp.IsEnabled = false;
            btnRefreshSwitchSnmp.Content = "采集中...";

            try
            {
                var snmp = await SwitchSnmpService.QuerySwitchAsync(ip, "public", 161, 3000, _closeCts.Token);
                if (_isClosed) return;

                if (snmp.Success)
                {
                    lblSwitchPortUtil.Text = snmp.PortUtilizationDisplay;
                    lblSwitchUpCount.Text = $"{snmp.UpPorts} 口已连接";
                    lblSwitchDownCount.Text = $"{snmp.DownPorts} 口空闲";
                    lblSwitchUptime.Text = string.IsNullOrEmpty(snmp.SysUpTime) ? "—" : snmp.SysUpTime;

                    _switchPorts = snmp.Ports;
                    icSwitchPorts.ItemsSource = _switchPorts;
                    ApplyPortFilter();
                }
                else
                {
                    lblSwitchPortUtil.Text = "SNMP 未响应";
                    lblSwitchUpCount.Text = "—";
                    lblSwitchDownCount.Text = "—";
                    lblSwitchUptime.Text = string.IsNullOrEmpty(snmp.ErrorMessage) ? "端口未响应" : snmp.ErrorMessage;
                    _switchPorts = new List<SwitchPortItem>();
                    icSwitchPorts.ItemsSource = null;
                    dgvSwitchPorts.ItemsSource = null;
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!_isClosed)
                {
                    lblSwitchPortUtil.Text = "采集异常";
                    lblSwitchUptime.Text = ex.Message;
                }
            }
            finally
            {
                if (!_isClosed)
                {
                    btnRefreshSwitchSnmp.IsEnabled = true;
                    btnRefreshSwitchSnmp.Content = "刷新端口";
                }
            }
        }

        private async void BtnRefreshSwitchSnmp_Click(object sender, RoutedEventArgs e)
        {
            string ip = NetworkDiagnosticsService.FirstIp(lblIp.Text);
            if (string.IsNullOrEmpty(ip))
            {
                MessageBox.Show("该设备未填写有效的管理 IP，无法采集 SNMP 数据！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            await LoadSwitchSnmpAsync(ip);
        }

        private void RbPortFilter_Checked(object sender, RoutedEventArgs e)
        {
            ApplyPortFilter();
        }

        private void TxtSwitchPortSearch_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            ApplyPortFilter();
        }

        private void ApplyPortFilter()
        {
            if (dgvSwitchPorts == null || _switchPorts == null) return;

            string keyword = txtSwitchPortSearch?.Text?.Trim().ToLowerInvariant() ?? "";
            bool onlyUp = rbPortFilterUp?.IsChecked == true;
            bool onlyDown = rbPortFilterDown?.IsChecked == true;

            var filtered = _switchPorts.Where(p =>
            {
                if (onlyUp && !p.IsUp) return false;
                if (onlyDown && p.IsUp) return false;

                if (!string.IsNullOrEmpty(keyword))
                {
                    bool matchName = p.PortName.ToLowerInvariant().Contains(keyword);
                    bool matchAlias = p.Alias.ToLowerInvariant().Contains(keyword);
                    bool matchMac = p.ConnectedMac.ToLowerInvariant().Contains(keyword) || p.MacAddress.ToLowerInvariant().Contains(keyword);
                    bool matchIndex = p.PortIndex.ToString() == keyword;
                    return matchName || matchAlias || matchMac || matchIndex;
                }

                return true;
            }).ToList();

            dgvSwitchPorts.ItemsSource = filtered;
        }

        private async void BtnBackupConfig_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前角色无权备份设备配置！", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                string? label = InputDialog.Show(this, "请输入配置版本标签（例如：v2026.11-vlan调整）：", $"v_{DateTime.Now:yyyyMMdd_HHmm}", "配置版本备份");
                if (string.IsNullOrWhiteSpace(label)) return;

                string? content = InputDialog.Show(this, "请输入或粘贴设备 running-config 文本（或点击确定后选择 .txt / .cfg 文件）：", "", "配置内容录入", allowEmpty: true);
                if (string.IsNullOrWhiteSpace(content))
                {
                    Microsoft.Win32.OpenFileDialog ofd = new()
                    {
                        Filter = "配置文件 (*.cfg;*.txt;*.conf)|*.cfg;*.txt;*.conf|所有文件 (*.*)|*.*",
                        Title = "选择网络设备配置文件"
                    };
                    if (ofd.ShowDialog() == true)
                    {
                        var fi = new System.IO.FileInfo(ofd.FileName);
                        if (fi.Length > 10 * 1024 * 1024)
                        {
                            MessageBox.Show("配置文件超过 10 MB 上限，已拦截加载。", "文件过大", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }
                        content = await System.IO.File.ReadAllTextAsync(ofd.FileName, _closeCts.Token);
                    }
                }

                if (string.IsNullOrWhiteSpace(content))
                {
                    MessageBox.Show("配置内容为空，已取消备份。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                string remark = InputDialog.Show(this, "请输入变更说明/工单号（可选）：", "常规配置归档", "备份备注", allowEmpty: true) ?? "常规配置归档";

                var cfg = new NetworkDeviceConfig
                {
                    SwNo = _swNo,
                    DeviceIp = lblIp.Text?.Trim() ?? "",
                    VersionLabel = label.Trim(),
                    ConfigText = content,
                    Operator = CurrentUser.RealName ?? "IT管理员",
                    Remark = remark.Trim()
                };

                int id = await _configRepo.SaveConfigAsync(cfg);
                if (id > 0)
                {
                    MessageBox.Show("配置版本备份成功！指纹 SHA256: " + cfg.ConfigHash, "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    var configs = await _configRepo.GetConfigsAsync(_swNo);
                    dgvConfigs.ItemsSource = configs;
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                MessageBox.Show("备份配置失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDiffConfigs_Click(object sender, RoutedEventArgs e)
        {
            var selected = dgvConfigs.SelectedItems.Cast<NetworkDeviceConfig>().ToList();
            var all = dgvConfigs.ItemsSource as List<NetworkDeviceConfig>;
            if (selected.Count < 2 && (all == null || all.Count < 2))
            {
                MessageBox.Show("至少需要 2 个配置版本才能进行比对！请先备份至少 2 个版本。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 按 ConfigId 升序排列，确保旧版本在左、新版本在右（不受点击顺序影响）
            var pair = (selected.Count >= 2 ? selected.Take(2) : all!.Take(2))
                .OrderBy(c => c.ConfigId)
                .ToList();
            NetworkDeviceConfig vOld = pair[0];
            NetworkDeviceConfig vNew = pair[1];

            lblDiffTitle.Text = $"配置对比: [{vOld.VersionLabel}] → [{vNew.VersionLabel}]";
            string diff = GenerateUnifiedDiff(vOld.ConfigText, vNew.ConfigText);
            txtDiffResult.Text = diff;
            bdConfigDiff.Visibility = Visibility.Visible;
        }

        private void BtnCloseDiff_Click(object sender, RoutedEventArgs e)
        {
            bdConfigDiff.Visibility = Visibility.Collapsed;
        }

        public static string GenerateUnifiedDiff(string text1, string text2)
        {
            var a = (text1 ?? "").Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            var b = (text2 ?? "").Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("--- 旧版本配置");
            sb.AppendLine("+++ 新版本配置");
            sb.AppendLine("=========================================================");

            // 去除首尾相同前后缀，缩小 LCS 动态规划矩阵规模
            int start = 0;
            while (start < a.Length && start < b.Length && a[start] == b[start]) start++;
            int endA = a.Length - 1;
            int endB = b.Length - 1;
            while (endA >= start && endB >= start && a[endA] == b[endB]) { endA--; endB--; }

            if (start > endA && start > endB)
            {
                sb.AppendLine(">>> 两个版本配置完全一致，无任何增删变动。");
                return sb.ToString();
            }

            var ops = new List<(char Op, string Line)>();
            int ctxBefore = Math.Max(0, start - 2);
            for (int k = ctxBefore; k < start; k++) ops.Add((' ', a[k]));

            int m = endA - start + 1;
            int n = endB - start + 1;
            int added = 0, removed = 0;

            if ((long)m * n <= 4_000_000L)
            {
                // 精确 LCS 差异回溯（插入 1 行不会导致后续全篇误判变更）
                int[,] dp = new int[m + 1, n + 1];
                for (int i = m - 1; i >= 0; i--)
                {
                    for (int j = n - 1; j >= 0; j--)
                    {
                        dp[i, j] = a[start + i] == b[start + j]
                            ? dp[i + 1, j + 1] + 1
                            : Math.Max(dp[i + 1, j], dp[i, j + 1]);
                    }
                }

                int xi = 0, yj = 0;
                while (xi < m && yj < n)
                {
                    if (a[start + xi] == b[start + yj])
                    {
                        ops.Add((' ', a[start + xi]));
                        xi++; yj++;
                    }
                    else if (dp[xi + 1, yj] >= dp[xi, yj + 1])
                    {
                        ops.Add(('-', a[start + xi]));
                        removed++; xi++;
                    }
                    else
                    {
                        ops.Add(('+', b[start + yj]));
                        added++; yj++;
                    }
                }
                while (xi < m) { ops.Add(('-', a[start + xi])); removed++; xi++; }
                while (yj < n) { ops.Add(('+', b[start + yj])); added++; yj++; }
            }
            else
            {
                // 超大配置文件线性降级保护
                for (int i = 0; i < m; i++) { ops.Add(('-', a[start + i])); removed++; }
                for (int j = 0; j < n; j++) { ops.Add(('+', b[start + j])); added++; }
            }

            int ctxAfter = Math.Min(a.Length, endA + 3);
            for (int k = endA + 1; k < ctxAfter; k++) ops.Add((' ', a[k]));

            // 仅输出变更行及其 ±2 行上下文
            bool[] show = new bool[ops.Count];
            for (int idx = 0; idx < ops.Count; idx++)
            {
                if (ops[idx].Op != ' ')
                {
                    for (int k = Math.Max(0, idx - 2); k <= Math.Min(ops.Count - 1, idx + 2); k++)
                        show[k] = true;
                }
            }

            bool prevShown = true;
            for (int idx = 0; idx < ops.Count; idx++)
            {
                if (!show[idx])
                {
                    if (prevShown) sb.AppendLine("  ...");
                    prevShown = false;
                    continue;
                }
                prevShown = true;
                sb.Append(ops[idx].Op).Append(' ').AppendLine(ops[idx].Line);
            }

            sb.AppendLine($"=========================================================\n共发现 +{added} 行新增 / -{removed} 行删除差异。");
            return sb.ToString();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
