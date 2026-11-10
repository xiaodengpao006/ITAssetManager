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
        private List<SwitchPortItem> _switchPorts = new();

        public NetworkDeviceDetailWindow() : this("") { }

        public NetworkDeviceDetailWindow(string swNo)
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            _swNo = swNo;
            Title = $"网络设备详情 - [{swNo}]";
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
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("编辑资产为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            AssetEditWindow editWin = new AssetEditWindow(_swNo);
            editWin.ShowDialogCentered();
            // 编辑可能改了状态/网络字段，关闭详情页让列表刷新
            Close();
        }

        private async void BtnWorkOrder_Click(object sender, RoutedEventArgs e)
        {
            WorkOrderWindow workWin = new WorkOrderWindow(_swNo);
            workWin.ShowDialogCentered();
            await LoadAsync();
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
                NetworkDiagResult result = await NetworkDiagnosticsService.CheckAsync(ip, NetworkDiagnosticsService.DefaultPorts);

                await _assetRepository.SaveNetworkCheckAsync(
                    _swNo, result.Status, result.PingMs, result.DnsOk, result.PortsText,
                    CurrentUser.RealName ?? "Admin");

                lblDiagResult.Text = result.SummaryText + Environment.NewLine + $"检测结论：{result.Status}";
                await LoadAsync(); // 刷新网络状态 / 最后检测 / Ping 延迟 / 检测记录
            }
            catch (Exception ex)
            {
                MessageBox.Show("检测失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnCheckNow.IsEnabled = true;
                btnCheckNow.Content = "立即检测";
            }
        }

        private async Task LoadPrinterSnmpAsync(string ip)
        {
            btnRefreshPrinterSnmp.IsEnabled = false;
            btnRefreshPrinterSnmp.Content = "⏳ 采集 SNMP 中...";

            try
            {
                var snmp = await Task.Run(() => PrinterSnmpService.QueryPrinterAsync(ip, "public", 161, 2500));

                if (snmp.Success)
                {
                    lblPrinterStatusText.Text = snmp.StatusText;
                    try
                    {
                        if (new BrushConverter().ConvertFromString(snmp.StatusColor ?? "#10B981") is Brush brush)
                        {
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
            catch (Exception ex)
            {
                lblPrinterStatusText.Text = "采集异常";
                dotPrinterStatus.Fill = Brushes.Red;
                lblPrinterScreenText.Text = ex.Message;
                bdPrinterAlertBanner.Visibility = Visibility.Visible;
                txtPrinterAlerts.Text = "SNMP 采集异常：" + ex.Message;
            }
            finally
            {
                btnRefreshPrinterSnmp.IsEnabled = true;
                btnRefreshPrinterSnmp.Content = "🔄 刷新 SNMP 耗材与印量";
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
            btnRefreshSwitchSnmp.IsEnabled = false;
            btnRefreshSwitchSnmp.Content = "⏳ 采集端口中...";

            try
            {
                var snmp = await Task.Run(() => SwitchSnmpService.QuerySwitchAsync(ip, "public", 161, 3000));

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
            catch (Exception ex)
            {
                lblSwitchPortUtil.Text = "采集异常";
                lblSwitchUptime.Text = ex.Message;
            }
            finally
            {
                btnRefreshSwitchSnmp.IsEnabled = true;
                btnRefreshSwitchSnmp.Content = "🔄 刷新 SNMP 端口状态";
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

            string label = Microsoft.VisualBasic.Interaction.InputBox("请输入配置版本标签（例如：v2026.11-vlan调整）：", "配置版本备份", $"v_{DateTime.Now:yyyyMMdd_HHmm}");
            if (string.IsNullOrWhiteSpace(label)) return;

            string content = Microsoft.VisualBasic.Interaction.InputBox("请输入或粘贴设备 running-config 文本（或点击确定后选择 .txt / .cfg 文件）：", "配置内容录入", "");
            if (string.IsNullOrWhiteSpace(content))
            {
                Microsoft.Win32.OpenFileDialog ofd = new()
                {
                    Filter = "配置文件 (*.cfg;*.txt;*.conf)|*.cfg;*.txt;*.conf|所有文件 (*.*)|*.*",
                    Title = "选择网络设备配置文件"
                };
                if (ofd.ShowDialog() == true)
                {
                    content = System.IO.File.ReadAllText(ofd.FileName);
                }
            }

            if (string.IsNullOrWhiteSpace(content))
            {
                MessageBox.Show("配置内容为空，已取消备份。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string remark = Microsoft.VisualBasic.Interaction.InputBox("请输入变更说明/工单号（可选）：", "备份备注", "常规配置归档");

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

        private void BtnDiffConfigs_Click(object sender, RoutedEventArgs e)
        {
            var selected = dgvConfigs.SelectedItems.Cast<NetworkDeviceConfig>().ToList();
            var all = dgvConfigs.ItemsSource as List<NetworkDeviceConfig>;
            if (selected.Count < 2 && (all == null || all.Count < 2))
            {
                MessageBox.Show("至少需要 2 个配置版本才能进行比对！请先备份至少 2 个版本。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            NetworkDeviceConfig vOld, vNew;
            if (selected.Count >= 2)
            {
                vOld = selected[1];
                vNew = selected[0];
            }
            else
            {
                vNew = all![0];
                vOld = all[1];
            }

            lblDiffTitle.Text = $"配置对比: [{vOld.VersionLabel}] -> [{vNew.VersionLabel}]";
            string diff = GenerateUnifiedDiff(vOld.ConfigText, vNew.ConfigText);
            txtDiffResult.Text = diff;
            bdConfigDiff.Visibility = Visibility.Visible;
        }

        private void BtnCloseDiff_Click(object sender, RoutedEventArgs e)
        {
            bdConfigDiff.Visibility = Visibility.Collapsed;
        }

        private static string GenerateUnifiedDiff(string text1, string text2)
        {
            var lines1 = (text1 ?? "").Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            var lines2 = (text2 ?? "").Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

            System.Text.StringBuilder sb = new();
            sb.AppendLine("--- 旧版本配置");
            sb.AppendLine("+++ 新版本配置");
            sb.AppendLine("=========================================================");

            int max = Math.Max(lines1.Length, lines2.Length);
            int diffCount = 0;
            for (int i = 0; i < max; i++)
            {
                string l1 = i < lines1.Length ? lines1[i] : null!;
                string l2 = i < lines2.Length ? lines2[i] : null!;

                if (l1 == l2)
                {
                    if (i < 3 || i >= max - 3)
                    {
                        sb.AppendLine($"  {l1}");
                    }
                }
                else
                {
                    diffCount++;
                    if (l1 != null) sb.AppendLine($"- {l1}");
                    if (l2 != null) sb.AppendLine($"+ {l2}");
                }
            }

            if (diffCount == 0)
            {
                sb.AppendLine(">>> 两个版本配置完全一致，无任何增删变动。");
            }
            else
            {
                sb.AppendLine($"=========================================================\n共发现 {diffCount} 处行级增删差异。");
            }

            return sb.ToString();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
