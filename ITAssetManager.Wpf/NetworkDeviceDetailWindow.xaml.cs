using System;
using System.Data;
using System.Threading.Tasks;
using System.Windows;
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

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
