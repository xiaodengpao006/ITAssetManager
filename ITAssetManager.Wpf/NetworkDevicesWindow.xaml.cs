using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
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
using ClosedXML.Excel;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 网络运维中心 - 网络与外设资产管理中心：
    /// 涵盖 交换机、路由器、网络打印机、防火墙、无线AP、网络存储NAS 专属运维台账，
    /// 支持 KPI 交互联动筛选、快速 Web 后台打开、SSH/Telnet 连接、Ping 实时追踪、SNMP 深度资产采集。
    /// </summary>
    public partial class NetworkDevicesWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly DispatcherTimer _searchTimer;
        private List<NetworkDeviceItem> _allRows = new();
        private int _tableVersion;
        private CancellationTokenSource? _checkCts;
        private const int CheckConcurrency = 16;
        private bool _isFilterReady = false;

        public NetworkDevicesWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);

            if (Content is FrameworkElement root)
            {
                root.Loaded += (_, _) => { if (!_isFilterReady && _allRows.Count > 0) _isFilterReady = true; };
            }

            _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _searchTimer.Tick += async (_, _) =>
            {
                _searchTimer.Stop();
                await ReloadTableAsync();
            };
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }

        private async Task LoadAsync()
        {
            try
            {
                await LoadFilterOptionsAsync();
                await LoadKpiAsync();
                await ReloadTableAsync();
                _isFilterReady = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task LoadFilterOptionsAsync()
        {
            cmbSite.ItemsSource = await LoadDistinctAsync("Site", "全部厂区");
            cmbFloor.ItemsSource = await LoadDistinctAsync("Floor", "全部楼层");
            cmbBrand.ItemsSource = await LoadDistinctAsync("Brand", "全部品牌");
            cmbOwner.ItemsSource = await LoadDistinctAsync("Owner_Chinese_Name", "全部负责人");

            List<string> types = new List<string> { "全部类型" };
            types.AddRange(AssetDeviceTypes.NetworkTypes);
            cmbDeviceType.ItemsSource = types.ToArray();

            cmbNetStatus.ItemsSource = new[] { "全部网络状态" }.Concat(NetStatus.All).ToArray();

            cmbSite.SelectedIndex = 0;
            cmbFloor.SelectedIndex = 0;
            cmbDeviceType.SelectedIndex = 0;
            cmbNetStatus.SelectedIndex = 0;
            cmbBrand.SelectedIndex = 0;
            cmbOwner.SelectedIndex = 0;
        }

        private async Task<string[]> LoadDistinctAsync(string column, string allLabel)
        {
            List<string> items = new List<string> { allLabel };
            DataTable dt = await _assetRepository.GetDistinctOptionsAsync(column);
            if (dt != null)
            {
                foreach (DataRow r in dt.Rows)
                {
                    string v = r["OptionValue"]?.ToString() ?? "";
                    if (!string.IsNullOrEmpty(v) && !items.Contains(v)) items.Add(v);
                }
            }
            return items.ToArray();
        }

        private async Task LoadKpiAsync()
        {
            DataTable dt = await _assetRepository.GetNetworkDeviceKpiAsync();
            if (dt == null || dt.Rows.Count == 0) return;

            DataRow row = dt.Rows[0];
            int total = Convert.ToInt32(row["Total"]);
            int online = Convert.ToInt32(row["Online"]);
            int offline = Convert.ToInt32(row["Offline"]);
            int abnormal = Convert.ToInt32(row["Abnormal"]);

            lblTotal.Text = total.ToString();
            lblOnline.Text = online.ToString();
            lblOffline.Text = offline.ToString();
            lblAbnormal.Text = abnormal.ToString();
            lblOnlineRate.Text = NetworkKpiCalculator.FormatOnlineRate(online, total);
        }

        private async Task ReloadTableAsync()
        {
            int version = ++_tableVersion;

            string site = FilterValue(cmbSite.SelectedItem as string);
            string floor = FilterValue(cmbFloor.SelectedItem as string);
            string deviceType = FilterValue(cmbDeviceType.SelectedItem as string);
            string netStatus = FilterValue(cmbNetStatus.SelectedItem as string);
            string brand = FilterValue(cmbBrand.SelectedItem as string);
            string owner = FilterValue(cmbOwner.SelectedItem as string);
            string searchKey = txtSearch.Text.Trim();

            DataTable dt = await _assetRepository.GetNetworkDevicesAsync(
                site, floor, deviceType, "", netStatus, brand, owner, searchKey);

            _allRows = new List<NetworkDeviceItem>();
            if (dt != null)
            {
                foreach (DataRow row in dt.Rows)
                {
                    _allRows.Add(new NetworkDeviceItem
                    {
                        Site = row["厂区"]?.ToString() ?? "",
                        Floor = row["楼层"]?.ToString() ?? "",
                        AssetName = row["名称"]?.ToString() ?? "",
                        DeviceType = row["设备类型"]?.ToString() ?? "",
                        Model = row["型号"]?.ToString() ?? "",
                        IpAddress = row["IP地址"]?.ToString() ?? "",
                        MacAddress = row["MAC地址"]?.ToString() ?? "",
                        OwnerName = row["负责人"]?.ToString() ?? "",
                        Department = row["部门"]?.ToString() ?? "",
                        Brand = row["品牌"]?.ToString() ?? "",
                        SwNo = row["资产编号"]?.ToString() ?? "",
                        HostSn = row["序列号"]?.ToString() ?? "",
                        AssetStatus = row["资产状态"]?.ToString() ?? "",
                        NetStatus = row["网络状态"]?.ToString() ?? "",
                        PingLatency = row["Ping延迟"] == DBNull.Value ? (int?)null : Convert.ToInt32(row["Ping延迟"]),
                        LastCheckTime = row["最后检测"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["最后检测"])
                    });
                }
            }

            if (version != _tableVersion) return;

            dgv.ItemsSource = _allRows;

            int printer = _allRows.Count(x => x.DeviceType == "打印机");
            int sw = _allRows.Count(x => x.DeviceType == "交换机");
            int router = _allRows.Count(x => x.DeviceType == "路由器");
            int other = _allRows.Count - printer - sw - router;

            lblSummary.Text = $"共 {_allRows.Count} 台网络设备 · 打印机 {printer} · 交换机 {sw} · 路由器 {router} · 其他 {other}";
        }

        private static string FilterValue(string? selected)
        {
            if (string.IsNullOrEmpty(selected) || selected.StartsWith("全部")) return "";
            return selected;
        }

        private void CmbFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isFilterReady && !IsLoaded && !(sender as FrameworkElement)?.IsLoaded == true) return;
            _ = ReloadTableAsync();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            _searchTimer.Stop();
            _searchTimer.Start();
        }

        private void KpiCard_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border bd && bd.Tag is string tag)
            {
                if (tag == "全部")
                {
                    BtnResetFilter_Click(sender, e);
                }
                else
                {
                    // 找到对应的状态下拉并选中
                    for (int i = 0; i < cmbNetStatus.Items.Count; i++)
                    {
                        if (cmbNetStatus.Items[i]?.ToString() == tag)
                        {
                            cmbNetStatus.SelectedIndex = i;
                            break;
                        }
                    }
                }
            }
        }

        private void BtnResetFilter_Click(object sender, RoutedEventArgs e)
        {
            cmbSite.SelectedIndex = 0;
            cmbFloor.SelectedIndex = 0;
            cmbDeviceType.SelectedIndex = 0;
            cmbNetStatus.SelectedIndex = 0;
            cmbBrand.SelectedIndex = 0;
            cmbOwner.SelectedIndex = 0;
            txtSearch.Text = string.Empty;
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            AssetEditWindow win = new();
            win.ShowDialogCentered();
            _ = LoadAsync();
        }

        private void BtnOpenDiscovery_Click(object sender, RoutedEventArgs e)
        {
            // 若在主工作台 SPA 模式下，平滑切换至资产发现工作台并激活外设快扫标签；否则弹窗打开
            var mainWin = Application.Current.MainWindow as MainWindow;
            if (mainWin?.DataContext is ViewModels.MainViewModel vm)
            {
                vm.SwitchToWorkbench("discovery");
                var discoveryWin = WorkbenchHost.GetWorkbenchWindow<AssetDiscoveryWindow>("discovery");
                discoveryWin?.SelectPeripheralScanTab();
                return;
            }

            AssetDiscoveryWindow win = new("peripheral");
            win.ShowDialogCentered();
            _ = LoadAsync();
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_allRows.Count == 0)
            {
                MessageBox.Show("当前列表无数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog dlg = new SaveFileDialog
            {
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx|CSV 表格文件 (*.csv)|*.csv",
                FileName = $"网络与外设设备台账_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
            };

            if (dlg.ShowDialog() != true) return;

            try
            {
                if (dlg.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("网络状态,设备类型,名称,IP地址,MAC地址,品牌,型号,厂区,楼层,负责人,部门,资产编号,最后检测,延迟(ms)");
                    foreach (var item in _allRows)
                    {
                        sb.AppendLine($"\"{item.NetStatus}\",\"{item.DeviceType}\",\"{item.AssetName}\",\"{item.IpAddress}\",\"{item.MacAddress}\",\"{item.Brand}\",\"{item.Model}\",\"{item.Site}\",\"{item.Floor}\",\"{item.OwnerName}\",\"{item.Department}\",\"{item.SwNo}\",\"{item.LastCheckDisplay}\",\"{item.PingLatency}\"");
                    }
                    File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
                }
                else
                {
                    using var wb = new XLWorkbook();
                    var ws = wb.Worksheets.Add("网络与外设台账");

                    string[] headers = new[]
                    {
                        "网络状态", "设备分类", "设备名称", "IP 地址", "响应延迟(ms)", "品牌", "型号",
                        "MAC 地址", "厂区/楼层", "负责人", "部门", "资产编号", "最后检测时间"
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
                    foreach (var item in _allRows)
                    {
                        ws.Cell(row, 1).Value = item.NetStatusDisplay;
                        ws.Cell(row, 2).Value = item.DeviceTypeDisplay;
                        ws.Cell(row, 3).Value = item.AssetName;
                        ws.Cell(row, 4).Value = item.IpAddress;
                        ws.Cell(row, 5).Value = item.PingLatency.HasValue ? item.PingLatency.Value.ToString() : "-";
                        ws.Cell(row, 6).Value = item.Brand;
                        ws.Cell(row, 7).Value = item.Model;
                        ws.Cell(row, 8).Value = item.MacAddress;
                        ws.Cell(row, 9).Value = item.LocationDisplay;
                        ws.Cell(row, 10).Value = item.OwnerName;
                        ws.Cell(row, 11).Value = item.Department;
                        ws.Cell(row, 12).Value = item.SwNo;
                        ws.Cell(row, 13).Value = item.LastCheckDisplay;

                        if (item.NetStatus == "离线")
                        {
                            ws.Cell(row, 1).Style.Font.FontColor = XLColor.Red;
                        }

                        row++;
                    }

                    ws.Columns().AdjustToContents(10, 40);
                    wb.SaveAs(dlg.FileName);
                }

                MessageBox.Show($"网络设备台账导出成功！共 {_allRows.Count} 台设备。", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnCheckAll_Click(object sender, RoutedEventArgs e)
        {
            if (_checkCts != null)
            {
                _checkCts.Cancel();
                return;
            }

            List<NetworkDeviceItem> targets = _allRows.Where(x => !string.IsNullOrWhiteSpace(x.IpAddress)).ToList();
            if (targets.Count == 0)
            {
                MessageBox.Show("当前列表没有包含有效 IP 地址的设备。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _checkCts = new CancellationTokenSource();
            txtCheckAll.Text = "取消检测";
            btnCheckAll.Background = (Brush)FindResource("BrushSemanticDanger");

            try
            {
                using SemaphoreSlim gate = new SemaphoreSlim(CheckConcurrency);
                CancellationToken token = _checkCts.Token;

                var tasks = targets.Select(async item =>
                {
                    if (token.IsCancellationRequested) return;
                    await gate.WaitAsync(token);
                    try
                    {
                        string firstIp = NetworkDiagnosticsService.FirstIp(item.IpAddress);
                        if (string.IsNullOrEmpty(firstIp)) return;

                        NetworkDiagResult res = await NetworkDiagnosticsService.CheckAsync(firstIp, NetworkDiagnosticsService.DefaultPorts, token);

                        item.NetStatus = res.Status;
                        item.PingLatency = res.PingMs;
                        item.LastCheckTime = DateTime.Now;

                        await _assetRepository.SaveNetworkCheckAsync(
                            item.SwNo, res.Status, res.PingMs, res.DnsOk, res.PortsText,
                            CurrentUser.RealName ?? "Admin");
                    }
                    catch
                    {
                    }
                    finally
                    {
                        gate.Release();
                    }
                });

                await Task.WhenAll(tasks);
                await LoadKpiAsync();
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                txtCheckAll.Text = "全网连通性检测";
                btnCheckAll.ClearValue(Button.BackgroundProperty);
                _checkCts = null;
            }
        }

        private async void BtnPingSingle_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is NetworkDeviceItem item && !string.IsNullOrWhiteSpace(item.IpAddress))
            {
                btn.IsEnabled = false;
                try
                {
                    string firstIp = NetworkDiagnosticsService.FirstIp(item.IpAddress);
                    using CancellationTokenSource cts = new(4000);
                    NetworkDiagResult res = await NetworkDiagnosticsService.CheckAsync(firstIp, NetworkDiagnosticsService.DefaultPorts, cts.Token);

                    item.NetStatus = res.Status;
                    item.PingLatency = res.PingMs;
                    item.LastCheckTime = DateTime.Now;

                    await _assetRepository.SaveNetworkCheckAsync(
                        item.SwNo, res.Status, res.PingMs, res.DnsOk, res.PortsText,
                        CurrentUser.RealName ?? "Admin");

                    await LoadKpiAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ping 异常: " + ex.Message);
                }
                finally
                {
                    btn.IsEnabled = true;
                }
            }
        }

        private void Dgv_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            OpenSelectedDetail();
        }

        private void BtnDetail_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is NetworkDeviceItem item)
            {
                OpenDetail(item.SwNo);
            }
        }

        private void BtnWebRow_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string ip && !string.IsNullOrWhiteSpace(ip))
            {
                OpenBrowser(ip);
            }
        }

        private void ContextMenu_OpenWeb_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item && !string.IsNullOrWhiteSpace(item.IpAddress))
            {
                OpenBrowser(item.IpAddress);
            }
        }

        private void ContextMenu_Ping_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item && !string.IsNullOrWhiteSpace(item.IpAddress))
            {
                string ip = NetworkDiagnosticsService.FirstIp(item.IpAddress);
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = $"/k ping {ip} -t",
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show("启动 Ping 失败：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void ContextMenu_Ssh_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item && !string.IsNullOrWhiteSpace(item.IpAddress))
            {
                string ip = NetworkDiagnosticsService.FirstIp(item.IpAddress);
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = $"/k ssh admin@{ip}",
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show("启动 SSH 失败：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void ContextMenu_Telnet_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item && !string.IsNullOrWhiteSpace(item.IpAddress))
            {
                string ip = NetworkDiagnosticsService.FirstIp(item.IpAddress);
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = $"/k telnet {ip}",
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show("启动 Telnet 失败（请确认系统是否开启 Telnet 客户端）：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private async void ContextMenu_Snmp_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item && !string.IsNullOrWhiteSpace(item.IpAddress))
            {
                string ip = NetworkDiagnosticsService.FirstIp(item.IpAddress);
                var snmp = await SnmpDiscoveryService.QueryDeviceAsync(ip, "public", 1500);
                if (snmp.Success)
                {
                    string info = $"SNMP 采集成功！\n系统名称: {snmp.SysName}\n系统描述: {snmp.SysDescr}\n物理位置: {snmp.SysLocation}";
                    if (snmp.PageCounter.HasValue) info += $"\n打印总印量: {snmp.PageCounter.Value} 张";

                    MessageBox.Show(info, "SNMP 指纹信息", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("SNMP 采集无响应：" + snmp.ErrorMessage, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void ContextMenu_Detail_Click(object sender, RoutedEventArgs e) => OpenSelectedDetail();

        private void ContextMenu_Edit_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item)
            {
                AssetEditWindow win = new(item.SwNo);
                if (win.ShowDialogCentered() == true)
                {
                    _ = LoadAsync();
                }
            }
        }

        private void OpenSelectedDetail()
        {
            if (dgv.SelectedItem is NetworkDeviceItem item)
            {
                OpenDetail(item.SwNo);
            }
        }

        private void OpenDetail(string swNo)
        {
            NetworkDeviceDetailWindow win = new(swNo);
            win.ShowDialogCentered();
            _ = LoadAsync();
        }

        private static void OpenBrowser(string ipField)
        {
            string ip = NetworkDiagnosticsService.FirstIp(ipField);
            if (string.IsNullOrEmpty(ip)) return;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = $"http://{ip}",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show("无法打开浏览器：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            _checkCts?.Cancel();
        }
    }

    public class NetworkDeviceItem : INotifyPropertyChanged
    {
        private static readonly BrushConverter _brushConverter = new();

        public string Site { get; set; } = "";
        public string Floor { get; set; } = "";
        public string AssetName { get; set; } = "";
        public string DeviceType { get; set; } = "";
        public string Model { get; set; } = "";
        public string IpAddress { get; set; } = "";
        public string MacAddress { get; set; } = "";
        public string OwnerName { get; set; } = "";
        public string Department { get; set; } = "";
        public string Brand { get; set; } = "";
        public string SwNo { get; set; } = "";
        public string HostSn { get; set; } = "";
        public string AssetStatus { get; set; } = "";

        public bool HasIp => !string.IsNullOrWhiteSpace(IpAddress);

        public string LocationDisplay
        {
            get
            {
                string s = string.IsNullOrWhiteSpace(Site) ? "" : Site;
                string f = string.IsNullOrWhiteSpace(Floor) ? "" : Floor;
                if (!string.IsNullOrEmpty(s) && !string.IsNullOrEmpty(f)) return $"{s} / {f}";
                return !string.IsNullOrEmpty(s) ? s : f;
            }
        }

        public string LatencyDisplay => PingLatency.HasValue ? $"{PingLatency.Value}ms" : "-";

        public Brush LatencyColorBrush
        {
            get
            {
                if (!PingLatency.HasValue) return (Brush)_brushConverter.ConvertFrom("#94A3B8")!;
                if (PingLatency.Value <= 10) return (Brush)_brushConverter.ConvertFrom("#10B981")!;
                if (PingLatency.Value <= 50) return (Brush)_brushConverter.ConvertFrom("#059669")!;
                if (PingLatency.Value <= 100) return (Brush)_brushConverter.ConvertFrom("#F59E0B")!;
                return (Brush)_brushConverter.ConvertFrom("#EF4444")!;
            }
        }

        public string DeviceTypeDisplay => DeviceType switch
        {
            "打印机" => "办公打印机",
            "交换机" => "网络交换机",
            "路由器" => "核心路由器",
            "防火墙" => "安全防火墙",
            "无线AP" => "无线 AP",
            "网络存储" => "网络存储 NAS",
            _ => DeviceType
        };

        private string _netStatus = "";
        public string NetStatus
        {
            get => _netStatus;
            set
            {
                if (_netStatus == value) return;
                _netStatus = value;
                OnPropertyChanged(nameof(NetStatus));
                OnPropertyChanged(nameof(NetStatusDisplay));
                OnPropertyChanged(nameof(NetStatusBrush));
                OnPropertyChanged(nameof(StatusPillBg));
                OnPropertyChanged(nameof(StatusTextBrush));
            }
        }

        public Brush StatusPillBg => NetStatus switch
        {
            "在线" => (Brush)_brushConverter.ConvertFrom("#1810B981")!,
            "离线" => (Brush)_brushConverter.ConvertFrom("#18EF4444")!,
            "异常" => (Brush)_brushConverter.ConvertFrom("#18F59E0B")!,
            _ => (Brush)_brushConverter.ConvertFrom("#0D94A3B8")!
        };

        public Brush StatusTextBrush => NetStatus switch
        {
            "在线" => (Brush)_brushConverter.ConvertFrom("#10B981")!,
            "离线" => (Brush)_brushConverter.ConvertFrom("#EF4444")!,
            "异常" => (Brush)_brushConverter.ConvertFrom("#D97706")!,
            _ => (Brush)_brushConverter.ConvertFrom("#64748B")!
        };

        private int? _pingLatency;
        public int? PingLatency
        {
            get => _pingLatency;
            set
            {
                if (_pingLatency == value) return;
                _pingLatency = value;
                OnPropertyChanged(nameof(PingLatency));
                OnPropertyChanged(nameof(LatencyDisplay));
                OnPropertyChanged(nameof(LatencyColorBrush));
            }
        }

        private DateTime? _lastCheckTime;
        public DateTime? LastCheckTime
        {
            get => _lastCheckTime;
            set
            {
                if (_lastCheckTime == value) return;
                _lastCheckTime = value;
                OnPropertyChanged(nameof(LastCheckTime));
                OnPropertyChanged(nameof(LastCheckDisplay));
            }
        }

        public string LastCheckDisplay => LastCheckTime?.ToString("yyyy-MM-dd HH:mm") ?? "—";

        public string NetStatusDisplay => NetStatusVisuals.Display(NetStatus);

        public Brush NetStatusBrush => NetStatusVisuals.ResolveBrush(NetStatus);

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string propertyName)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}