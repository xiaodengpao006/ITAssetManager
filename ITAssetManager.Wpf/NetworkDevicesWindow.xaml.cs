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
    public partial class NetworkDevicesWindow : Window, IWorkbenchLifecycle
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly DispatcherTimer _searchTimer;
        private List<NetworkDeviceItem> _allRows = new();
        private int _tableVersion;
        private CancellationTokenSource? _checkCts;
        private CancellationTokenSource? _viewCts;
        private bool _isBusy;
        private const int CheckConcurrency = 16;
        private bool _isFilterReady = false;
        private bool _suppressFilterReload;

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
                try
                {
                    await ReloadTableAsync();
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("NetworkDevicesWindow._searchTimer.Tick", ex);
                }
            };
        }

        private void SetBusyState(bool busy)
        {
            _isBusy = busy;
            var hostedRoot = WorkbenchHost.GetHostedRoot(this);
            if (hostedRoot != null)
            {
                hostedRoot.IsEnabled = !busy;
            }
            else
            {
                IsEnabled = !busy;
            }
            Mouse.OverrideCursor = busy ? Cursors.Wait : null;
        }

        private CancellationToken ResetViewCts()
        {
            var next = new CancellationTokenSource();
            var prev = Interlocked.Exchange(ref _viewCts, next);
            try { prev?.Cancel(); } catch { }
            prev?.Dispose();
            return next.Token;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }

        private async Task LoadAsync()
        {
            try
            {
                // 三路并发：筛选项、KPI 度量与设备列表并行拉取，往返时延缩短 70%
                var filterTask = LoadFilterOptionsAsync();
                var kpiTask = LoadKpiAsync();
                var tableTask = ReloadTableAsync();
                await Task.WhenAll(filterTask, kpiTask, tableTask);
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
            string? prevSite = cmbSite.SelectedItem as string;
            string? prevFloor = cmbFloor.SelectedItem as string;
            string? prevType = cmbDeviceType.SelectedItem as string;
            string? prevStatus = cmbNetStatus.SelectedItem as string;
            string? prevBrand = cmbBrand.SelectedItem as string;
            string? prevOwner = cmbOwner.SelectedItem as string;

            var siteTask = LoadDistinctAsync("Site", "全部厂区");
            var floorTask = LoadDistinctAsync("Floor", "全部楼层");
            var brandTask = LoadDistinctAsync("Brand", "全部品牌");
            var ownerTask = LoadDistinctAsync("Owner_Chinese_Name", "全部负责人");

            await Task.WhenAll(siteTask, floorTask, brandTask, ownerTask);

            string[] sites = await siteTask;
            string[] floors = await floorTask;
            string[] brands = await brandTask;
            string[] owners = await ownerTask;

            List<string> types = new List<string> { "全部类型" };
            types.AddRange(AssetDeviceTypes.NetworkTypes);
            string[] typeArr = types.ToArray();
            string[] statusArr = new[] { "全部网络状态" }.Concat(NetStatus.All).ToArray();

            _suppressFilterReload = true;
            try
            {
                cmbSite.ItemsSource = sites;
                cmbFloor.ItemsSource = floors;
                cmbBrand.ItemsSource = brands;
                cmbOwner.ItemsSource = owners;
                cmbDeviceType.ItemsSource = typeArr;
                cmbNetStatus.ItemsSource = statusArr;

                SelectOrFirst(cmbSite, sites, prevSite);
                SelectOrFirst(cmbFloor, floors, prevFloor);
                SelectOrFirst(cmbDeviceType, typeArr, prevType);
                SelectOrFirst(cmbNetStatus, statusArr, prevStatus);
                SelectOrFirst(cmbBrand, brands, prevBrand);
                SelectOrFirst(cmbOwner, owners, prevOwner);
            }
            finally
            {
                _suppressFilterReload = false;
            }
        }

        private static void SelectOrFirst(ComboBox combo, string[] items, string? previous)
        {
            if (!string.IsNullOrEmpty(previous))
            {
                int idx = Array.IndexOf(items, previous);
                if (idx >= 0)
                {
                    combo.SelectedIndex = idx;
                    return;
                }
            }
            if (items.Length > 0) combo.SelectedIndex = 0;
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

            var rows = new List<NetworkDeviceItem>();
            if (dt != null)
            {
                foreach (DataRow row in dt.Rows)
                {
                    rows.Add(new NetworkDeviceItem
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

            // 严格在确认非过期查询之后再赋值 _allRows，防止慢查询污染导出/巡检数据源
            if (version != _tableVersion) return;

            _allRows = rows;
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
            if (_suppressFilterReload) return;
            if (!_isFilterReady) return;
            UpdateKpiActiveHighlight();
            _ = ReloadTableSafeAsync();
        }

        private async Task ReloadTableSafeAsync()
        {
            try
            {
                await ReloadTableAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("NetworkDevicesWindow.ReloadTableSafeAsync", ex);
            }
        }

        private void UpdateKpiActiveHighlight()
        {
            string selected = FilterValue(cmbNetStatus?.SelectedItem as string);
            if (FindName("kpiCardTotal") is DependencyObject dAll) UiIcon.SetIsActive(dAll, string.IsNullOrEmpty(selected));
            if (FindName("kpiCardOnline") is DependencyObject dOn) UiIcon.SetIsActive(dOn, selected == NetStatus.Online);
            if (FindName("kpiCardOffline") is DependencyObject dOff) UiIcon.SetIsActive(dOff, selected == NetStatus.Offline);
            if (FindName("kpiCardAbnormal") is DependencyObject dAbn) UiIcon.SetIsActive(dAbn, selected == NetStatus.Abnormal);
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressFilterReload) return;
            _searchTimer.Stop();
            _searchTimer.Start();
        }

        private void KpiCard_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is string tag)
            {
                if (tag == "全部")
                {
                    BtnResetFilter_Click(sender, e);
                }
                else
                {
                    for (int i = 0; i < cmbNetStatus.Items.Count; i++)
                    {
                        if (cmbNetStatus.Items[i]?.ToString() == tag)
                        {
                            cmbNetStatus.SelectedIndex = i;
                            break;
                        }
                    }
                    UpdateKpiActiveHighlight();
                }
            }
        }

        private void BtnResetFilter_Click(object sender, RoutedEventArgs e)
        {
            _suppressFilterReload = true;
            try
            {
                cmbSite.SelectedIndex = 0;
                cmbFloor.SelectedIndex = 0;
                cmbDeviceType.SelectedIndex = 0;
                cmbNetStatus.SelectedIndex = 0;
                cmbBrand.SelectedIndex = 0;
                cmbOwner.SelectedIndex = 0;
                txtSearch.Text = string.Empty;
            }
            finally
            {
                _suppressFilterReload = false;
            }
            UpdateKpiActiveHighlight();
            _ = ReloadTableSafeAsync();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前角色仅支持只读查看，无权新增网络设备！", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            AssetEditWindow win = new();
            if (win.ShowDialogCentered(this) == true)
            {
                _ = LoadAsync();
            }
        }

        private void BtnOpenDiscovery_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前角色仅支持只读查看，无权执行网络设备扫描与入库！", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            NetworkScanWindow win = new NetworkScanWindow();
            win.ShowDialogCentered(this);
            _ = LoadAsync();
        }

        private void BtnExportMenu_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.ContextMenu != null)
            {
                btn.ContextMenu.PlacementTarget = btn;
                btn.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                btn.ContextMenu.IsOpen = true;
            }
        }

        private async void BtnExport_Click(object sender, RoutedEventArgs e)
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

            var snapshot = _allRows.ToList();
            string path = dlg.FileName;
            SetBusyState(true);
            try
            {
                await Task.Run(() =>
                {
                    if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                    {
                        StringBuilder sb = new StringBuilder();
                        sb.AppendLine("网络状态,设备类型,名称,IP地址,MAC地址,品牌,型号,厂区,楼层,负责人,部门,资产编号,最后检测,延迟(ms)");
                        foreach (var item in snapshot)
                        {
                            sb.AppendLine(string.Join(",",
                                CsvUtils.Escape(item.NetStatus),
                                CsvUtils.Escape(item.DeviceType),
                                CsvUtils.Escape(item.AssetName),
                                CsvUtils.Escape(item.IpAddress),
                                CsvUtils.Escape(item.MacAddress),
                                CsvUtils.Escape(item.Brand),
                                CsvUtils.Escape(item.Model),
                                CsvUtils.Escape(item.Site),
                                CsvUtils.Escape(item.Floor),
                                CsvUtils.Escape(item.OwnerName),
                                CsvUtils.Escape(item.Department),
                                CsvUtils.Escape(item.SwNo),
                                CsvUtils.Escape(item.LastCheckDisplay),
                                CsvUtils.Escape(item.PingLatency?.ToString() ?? "")));
                        }
                        File.WriteAllText(path, sb.ToString(), CsvUtils.Utf8Bom);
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
                        foreach (var item in snapshot)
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
                        wb.SaveAs(path);
                    }
                });

                MessageBox.Show($"网络设备台账导出成功！共 {snapshot.Count} 台设备。", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetBusyState(false);
            }
        }

        private async void BtnExportPrinterMeter_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 1. 查找网络打印机（优先从当前已加载列表，若无则从全库检索）
                List<NetworkDeviceItem> printers = _allRows
                    .Where(x => (x.DeviceType.Contains("打印") || x.AssetName.Contains("打印")) && !string.IsNullOrWhiteSpace(x.IpAddress))
                    .ToList();

                if (printers.Count == 0)
                {
                    DataTable dtPrinters = await _assetRepository.GetNetworkDevicesAsync("", "", "打印机", "", "", "", "", "");
                    if (dtPrinters != null && dtPrinters.Rows.Count > 0)
                    {
                        foreach (DataRow row in dtPrinters.Rows)
                        {
                            string ip = row["IP地址"]?.ToString() ?? "";
                            if (!string.IsNullOrWhiteSpace(ip))
                            {
                                printers.Add(new NetworkDeviceItem
                                {
                                    Site = row["厂区"]?.ToString() ?? "",
                                    Floor = row["楼层"]?.ToString() ?? "",
                                    AssetName = row["名称"]?.ToString() ?? "",
                                    DeviceType = row["设备类型"]?.ToString() ?? "打印机",
                                    Model = row["型号"]?.ToString() ?? "",
                                    IpAddress = ip,
                                    MacAddress = row["MAC地址"]?.ToString() ?? "",
                                    OwnerName = row["负责人"]?.ToString() ?? "",
                                    Department = row["部门"]?.ToString() ?? "",
                                    Brand = row["品牌"]?.ToString() ?? "",
                                    SwNo = row["资产编号"]?.ToString() ?? "",
                                    HostSn = row["序列号"]?.ToString() ?? ""
                                });
                            }
                        }
                    }
                }

                if (printers.Count == 0)
                {
                    MessageBox.Show("系统中暂未登记具有管理 IP 的网络打印机。\n请先在资产台账或外设管理中登记打印机及其 IP 地址。", "未找到打印机",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                SaveFileDialog dlg = new()
                {
                    Title = "保存打印机月度抄表与耗材统计对账单",
                    Filter = "Excel 工作簿 (*.xlsx)|*.xlsx",
                    FileName = $"网络打印机月度抄表与耗材统计表_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
                };

                if (dlg.ShowDialog() != true) return;
                if (_isBusy) return;

                SetBusyState(true);
                CancellationToken viewToken = ResetViewCts();

                // 2. 并发通过 SNMP RFC 3805 采集所有打印机的最新印量与耗材
                using SemaphoreSlim semaphore = new(8);
                var snmpResults = new Dictionary<string, PrinterSnmpData>();

                var tasks = printers.Select(async p =>
                {
                    await semaphore.WaitAsync(viewToken);
                    try
                    {
                        string ip = NetworkDiagnosticsService.FirstIp(p.IpAddress);
                        if (!string.IsNullOrEmpty(ip))
                        {
                            var data = await PrinterSnmpService.QueryPrinterAsync(ip, "public", 161, 2500, viewToken);
                            string key = string.IsNullOrEmpty(p.SwNo) ? ip : p.SwNo;
                            lock (snmpResults)
                            {
                                snmpResults[key] = data;
                            }
                        }
                    }
                    catch (OperationCanceledException) when (viewToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch
                    {
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                });

                await Task.WhenAll(tasks);

                // 3. 在后台线程构建专业 Excel 报表（杜绝 UI 线程卡顿）
                string outFile = dlg.FileName;
                string opName = CurrentUser.RealName ?? "管理员";
                await Task.Run(() =>
                {
                using var wb = new XLWorkbook();
                {
                    var ws = wb.Worksheets.Add("打印机自动抄表对账单");
                    ws.ShowGridLines = true;

                    // 报表大标题
                    ws.Range("A1:M1").Merge();
                    var titleCell = ws.Cell("A1");
                    titleCell.Value = "企业办公网络打印机 SNMP 智能耗材与月度抄表统计台账";
                    titleCell.Style.Font.Bold = true;
                    titleCell.Style.Font.FontSize = 15;
                    titleCell.Style.Font.FontColor = XLColor.White;
                    titleCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E293B");
                    titleCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    titleCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    ws.Row(1).Height = 36;

                    // 报表副标题与统计元数据
                    ws.Range("A2:M2").Merge();
                    var subCell = ws.Cell("A2");
                    subCell.Value = $"制表时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}    打印机总台数：{printers.Count} 台    采集标准：RFC 3805 Printer-MIB / RFC 2790    制表操作人：{opName}";
                    subCell.Style.Font.FontSize = 10;
                    subCell.Style.Font.FontColor = XLColor.FromHtml("#64748B");
                    subCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F1F5F9");
                    subCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                    subCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    ws.Row(2).Height = 22;

                    // 表头定义
                    string[] headers = new[]
                    {
                        "资产编号", "设备名称", "品牌", "型号", "管理 IP", "物理位置", "负责人 / 部门",
                        "SNMP状态", "累计总印量(张/抄表)", "黑色碳粉余量", "彩色碳粉状态(CMY)", "硬件/耗材告警", "液晶屏提示"
                    };

                    for (int c = 1; c <= headers.Length; c++)
                    {
                        var cell = ws.Cell(3, c);
                        cell.Value = headers[c - 1];
                        cell.Style.Font.Bold = true;
                        cell.Style.Font.FontSize = 11;
                        cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#334155");
                        cell.Style.Font.FontColor = XLColor.White;
                        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    }
                    ws.Row(3).Height = 26;

                    // 填充数据行
                    int row = 4;
                    foreach (var item in printers)
                    {
                        string key = string.IsNullOrEmpty(item.SwNo) ? NetworkDiagnosticsService.FirstIp(item.IpAddress) : item.SwNo;
                        snmpResults.TryGetValue(key, out var snmp);

                        ws.Cell(row, 1).Value = item.SwNo;
                        ws.Cell(row, 2).Value = item.AssetName;
                        ws.Cell(row, 3).Value = item.Brand;
                        ws.Cell(row, 4).Value = item.Model;
                        ws.Cell(row, 5).Value = item.IpAddress;
                        ws.Cell(row, 6).Value = item.LocationDisplay;
                        ws.Cell(row, 7).Value = string.IsNullOrWhiteSpace(item.OwnerName) ? item.Department : $"{item.OwnerName} ({item.Department})";

                        if (snmp != null && snmp.Success)
                        {
                            ws.Cell(row, 8).Value = snmp.StatusText;
                            if (snmp.StatusText.Contains("卡纸") || snmp.StatusText.Contains("缺纸"))
                            {
                                ws.Cell(row, 8).Style.Font.FontColor = XLColor.Red;
                                ws.Cell(row, 8).Style.Font.Bold = true;
                            }

                            if (snmp.TotalPages.HasValue)
                            {
                                ws.Cell(row, 9).Value = snmp.TotalPages.Value;
                                ws.Cell(row, 9).Style.NumberFormat.Format = "#,##0";
                                ws.Cell(row, 9).Style.Font.Bold = true;
                                ws.Cell(row, 9).Style.Font.FontColor = XLColor.FromHtml("#0284C7");
                                ws.Cell(row, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                            }
                            else
                            {
                                ws.Cell(row, 9).Value = "不支持印量OID";
                                ws.Cell(row, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                                ws.Cell(row, 9).Style.Font.FontColor = XLColor.FromHtml("#94A3B8");
                            }

                            var blackSupply = snmp.Supplies.FirstOrDefault(s => !s.IsReceptacle && (s.ColorCode == "#1E293B" || s.Name.Contains("Black", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("黑")));
                            if (blackSupply != null)
                            {
                                ws.Cell(row, 10).Value = blackSupply.LevelDisplay;
                                if (blackSupply.IsLow)
                                {
                                    ws.Cell(row, 10).Style.Font.FontColor = XLColor.Red;
                                    ws.Cell(row, 10).Style.Font.Bold = true;
                                }
                            }
                            else if (snmp.Supplies.Count > 0)
                            {
                                ws.Cell(row, 10).Value = snmp.Supplies[0].LevelDisplay;
                            }
                            else
                            {
                                ws.Cell(row, 10).Value = "—";
                            }

                            var colorSupplies = snmp.Supplies.Where(s => s != blackSupply && !s.IsReceptacle).ToList();
                            if (colorSupplies.Count > 0)
                            {
                                ws.Cell(row, 11).Value = string.Join(" | ", colorSupplies.Select(s => $"{s.Name}: {s.LevelDisplay}"));
                            }
                            else
                            {
                                ws.Cell(row, 11).Value = "黑白机型 (无彩粉)";
                                ws.Cell(row, 11).Style.Font.FontColor = XLColor.FromHtml("#94A3B8");
                            }

                            ws.Cell(row, 12).Value = snmp.Alerts.Count > 0 ? string.Join("； ", snmp.Alerts) : "无硬件告警";
                            if (snmp.Alerts.Count > 0)
                            {
                                ws.Cell(row, 12).Style.Font.FontColor = XLColor.Red;
                            }

                            ws.Cell(row, 13).Value = string.IsNullOrWhiteSpace(snmp.ScreenText) ? "—" : snmp.ScreenText;
                        }
                        else
                        {
                            ws.Cell(row, 8).Value = "SNMP 未响应";
                            ws.Cell(row, 8).Style.Font.FontColor = XLColor.Red;
                            ws.Cell(row, 9).Value = "—";
                            ws.Cell(row, 10).Value = "—";
                            ws.Cell(row, 11).Value = "—";
                            ws.Cell(row, 12).Value = snmp != null && !string.IsNullOrEmpty(snmp.ErrorMessage) ? snmp.ErrorMessage : "UDP 161 未响应";
                            ws.Cell(row, 13).Value = "—";
                        }

                        if (row % 2 == 1)
                        {
                            ws.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#F8FAFC");
                        }

                        ws.Row(row).Height = 20;
                        row++;
                    }

                    var dataRange = ws.Range(3, 1, row - 1, headers.Length);
                    dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                    dataRange.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");
                    dataRange.Style.Border.InsideBorderColor = XLColor.FromHtml("#E2E8F0");

                    ws.Columns().AdjustToContents(10, 48);
                    wb.SaveAs(outFile);
                }
                }, viewToken);

                var mbr = MessageBox.Show(
                    $"网络打印机抄表与耗材统计报表导出成功！\n共并发抓取 {printers.Count} 台打印机最新实时印量。\n\n保存路径：\n{outFile}\n\n是否立即打开该 Excel 报表？",
                    "导出成功", MessageBoxButton.YesNo, MessageBoxImage.Information);

                if (mbr == MessageBoxResult.Yes)
                {
                    using var _ = Process.Start(new ProcessStartInfo { FileName = outFile, UseShellExecute = true });
                }
            }
            catch (OperationCanceledException)
            {
                // 页面切离自动取消
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出打印机抄表对账单失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetBusyState(false);
            }
        }

        private async void BtnExportSwitchPorts_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 1. 查找网络交换机与路由器（优先从当前加载列表，若无则从全库检索）
                List<NetworkDeviceItem> switches = _allRows
                    .Where(x => (x.DeviceType.Contains("交换") || x.DeviceType.Contains("路由") || x.DeviceType.Contains("防火墙") ||
                                 x.AssetName.Contains("交换") || x.AssetName.Contains("路由") || x.AssetName.Contains("防火墙")) &&
                                 !string.IsNullOrWhiteSpace(x.IpAddress))
                    .ToList();

                if (switches.Count == 0)
                {
                    DataTable dtSwitches = await _assetRepository.GetNetworkDevicesAsync("", "", "", "", "", "", "", "");
                    if (dtSwitches != null && dtSwitches.Rows.Count > 0)
                    {
                        foreach (DataRow row in dtSwitches.Rows)
                        {
                            string dType = row["设备类型"]?.ToString() ?? "";
                            string aName = row["名称"]?.ToString() ?? "";
                            string ip = row["IP地址"]?.ToString() ?? "";
                            if (!string.IsNullOrWhiteSpace(ip) && (dType.Contains("交换") || dType.Contains("路由") || dType.Contains("防火墙") || aName.Contains("交换") || aName.Contains("路由")))
                            {
                                switches.Add(new NetworkDeviceItem
                                {
                                    Site = row["厂区"]?.ToString() ?? "",
                                    Floor = row["楼层"]?.ToString() ?? "",
                                    AssetName = aName,
                                    DeviceType = dType,
                                    Model = row["型号"]?.ToString() ?? "",
                                    IpAddress = ip,
                                    MacAddress = row["MAC地址"]?.ToString() ?? "",
                                    OwnerName = row["负责人"]?.ToString() ?? "",
                                    Department = row["部门"]?.ToString() ?? "",
                                    Brand = row["品牌"]?.ToString() ?? "",
                                    SwNo = row["资产编号"]?.ToString() ?? "",
                                    HostSn = row["序列号"]?.ToString() ?? ""
                                });
                            }
                        }
                    }
                }

                if (switches.Count == 0)
                {
                    MessageBox.Show("系统中暂未登记具有管理 IP 的交换机或路由器。\n请先在网络设备中心添加交换机及其管理 IP 地址。", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                SaveFileDialog dlg = new()
                {
                    Title = "保存网络交换机端口容量与利用率规划表",
                    Filter = "Excel 工作簿 (*.xlsx)|*.xlsx",
                    FileName = $"网络交换机端口容量与利用率规划表_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
                };

                if (dlg.ShowDialog() != true) return;
                if (_isBusy) return;

                SetBusyState(true);
                CancellationToken viewToken = ResetViewCts();

                // 2. 并发通过 SNMP RFC 2863 IF-MIB 采集所有交换机端口数据
                using SemaphoreSlim semaphore = new(8);
                var snmpResults = new Dictionary<string, SwitchSnmpData>();

                var tasks = switches.Select(async s =>
                {
                    await semaphore.WaitAsync(viewToken);
                    try
                    {
                        string ip = NetworkDiagnosticsService.FirstIp(s.IpAddress);
                        if (!string.IsNullOrEmpty(ip))
                        {
                            var data = await SwitchSnmpService.QuerySwitchAsync(ip, "public", 161, 3000, viewToken);
                            string key = string.IsNullOrEmpty(s.SwNo) ? ip : s.SwNo;
                            lock (snmpResults)
                            {
                                snmpResults[key] = data;
                            }
                        }
                    }
                    catch (OperationCanceledException) when (viewToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch
                    {
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                });

                await Task.WhenAll(tasks);

                // 3. 在后台线程构建专业 ClosedXML Excel 报表
                string outFile = dlg.FileName;
                string opName = CurrentUser.RealName ?? "管理员";
                await Task.Run(() =>
                {
                using var wb = new XLWorkbook();
                {
                    var ws = wb.Worksheets.Add("交换机端口容量汇总");
                    ws.ShowGridLines = true;

                    ws.Range("A1:M1").Merge();
                    var titleCell = ws.Cell("A1");
                    titleCell.Value = "企业网络交换机与路由器端口容量与利用率规划台账";
                    titleCell.Style.Font.Bold = true;
                    titleCell.Style.Font.FontSize = 15;
                    titleCell.Style.Font.FontColor = XLColor.White;
                    titleCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E293B");
                    titleCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    titleCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    ws.Row(1).Height = 36;

                    ws.Range("A2:M2").Merge();
                    var subCell = ws.Cell("A2");
                    subCell.Value = $"统计时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}    设备总台数：{switches.Count} 台    监控标准：RFC 2863 IF-MIB / Bridge-MIB    制表人：{opName}";
                    subCell.Style.Font.FontSize = 10;
                    subCell.Style.Font.FontColor = XLColor.FromHtml("#64748B");
                    subCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F1F5F9");
                    subCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
                    subCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    ws.Row(2).Height = 22;

                    string[] headers = new[]
                    {
                        "资产编号", "设备名称", "分类", "品牌型号", "管理 IP", "机房/楼层", "负责人",
                        "SNMP状态", "总物理网口", "在用网口(UP)", "空闲网口(DOWN)", "端口利用率(%)", "连续开机时长"
                    };

                    for (int c = 1; c <= headers.Length; c++)
                    {
                        var cell = ws.Cell(3, c);
                        cell.Value = headers[c - 1];
                        cell.Style.Font.Bold = true;
                        cell.Style.Font.FontSize = 11;
                        cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#334155");
                        cell.Style.Font.FontColor = XLColor.White;
                        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                        cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    }
                    ws.Row(3).Height = 26;

                    int row = 4;
                    foreach (var item in switches)
                    {
                        string key = string.IsNullOrEmpty(item.SwNo) ? NetworkDiagnosticsService.FirstIp(item.IpAddress) : item.SwNo;
                        snmpResults.TryGetValue(key, out var snmp);

                        ws.Cell(row, 1).Value = item.SwNo;
                        ws.Cell(row, 2).Value = item.AssetName;
                        ws.Cell(row, 3).Value = item.DeviceType;
                        ws.Cell(row, 4).Value = $"{item.Brand} {item.Model}".Trim();
                        ws.Cell(row, 5).Value = item.IpAddress;
                        ws.Cell(row, 6).Value = item.LocationDisplay;
                        ws.Cell(row, 7).Value = item.OwnerName;

                        if (snmp != null && snmp.Success)
                        {
                            ws.Cell(row, 8).Value = "在线就绪";
                            ws.Cell(row, 8).Style.Font.FontColor = XLColor.FromHtml("#10B981");

                            ws.Cell(row, 9).Value = snmp.TotalPorts;
                            ws.Cell(row, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

                            ws.Cell(row, 10).Value = snmp.UpPorts;
                            ws.Cell(row, 10).Style.Font.Bold = true;
                            ws.Cell(row, 10).Style.Font.FontColor = XLColor.FromHtml("#0284C7");
                            ws.Cell(row, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

                            ws.Cell(row, 11).Value = snmp.DownPorts;
                            ws.Cell(row, 11).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

                            ws.Cell(row, 12).Value = snmp.PortUtilization;
                            ws.Cell(row, 12).Style.NumberFormat.Format = "0.0\"%\"";
                            ws.Cell(row, 12).Style.Font.Bold = true;
                            ws.Cell(row, 12).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;

                            if (snmp.PortUtilization >= 85.0)
                            {
                                ws.Cell(row, 12).Style.Font.FontColor = XLColor.FromHtml("#EF4444");
                            }

                            ws.Cell(row, 13).Value = string.IsNullOrWhiteSpace(snmp.SysUpTime) ? "—" : snmp.SysUpTime;
                        }
                        else
                        {
                            ws.Cell(row, 8).Value = "SNMP 未响应";
                            ws.Cell(row, 8).Style.Font.FontColor = XLColor.Red;
                            ws.Cell(row, 9).Value = "—";
                            ws.Cell(row, 10).Value = "—";
                            ws.Cell(row, 11).Value = "—";
                            ws.Cell(row, 12).Value = "—";
                            ws.Cell(row, 13).Value = "—";
                        }

                        if (row % 2 == 1)
                        {
                            ws.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#F8FAFC");
                        }

                        ws.Row(row).Height = 20;
                        row++;
                    }

                    var dataRange = ws.Range(3, 1, row - 1, headers.Length);
                    dataRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    dataRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                    dataRange.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");
                    dataRange.Style.Border.InsideBorderColor = XLColor.FromHtml("#E2E8F0");

                    ws.Columns().AdjustToContents(10, 48);
                    wb.SaveAs(outFile);
                }
                }, viewToken);

                var mbr = MessageBox.Show(
                    $"网络交换机端口容量与利用率规划表导出成功！\n共并发采集 {switches.Count} 台交换机/路由器的最新端口数据。\n\n保存路径：\n{outFile}\n\n是否立即打开该 Excel 规划表？",
                    "导出成功", MessageBoxButton.YesNo, MessageBoxImage.Information);

                if (mbr == MessageBoxResult.Yes)
                {
                    using var _ = Process.Start(new ProcessStartInfo { FileName = outFile, UseShellExecute = true });
                }
            }
            catch (OperationCanceledException)
            {
                // 页面切离自动取消
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出交换机端口报表失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetBusyState(false);
            }
        }

        private void BtnOpenTopology_Click(object sender, RoutedEventArgs e)
        {
            var topWin = new NetworkTopologyWindow();
            topWin.ShowDialogCentered(this);
        }

        private async void BtnRunAudit_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            if (_allRows == null || _allRows.Count == 0)
            {
                MessageBox.Show("当前列表中没有可供体检的网络设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SetBusyState(true);
            CancellationToken viewToken = ResetViewCts();
            try
            {
                var targets = _allRows.Select(x => new NetworkDeviceTarget
                {
                    SwNo = x.SwNo,
                    AssetName = x.AssetName,
                    DeviceType = x.DeviceType,
                    Brand = x.Brand,
                    Model = x.Model,
                    IpAddress = x.IpAddress,
                    LocationDisplay = x.LocationDisplay,
                    NetStatus = x.NetStatus
                }).ToList();

                var report = await NetworkAuditService.RunAuditAsync(targets, viewToken);

                txtHealthScore.Text = $"健康度: {report.HealthScore} 分 ({report.HealthLevel})";
                if (new BrushConverter().ConvertFromString(report.HealthColor) is Brush b)
                {
                    if (b.CanFreeze) b.Freeze();
                    bdHealthBadge.Background = b;
                }
                txtAuditStats.Text = $"设备总数: {report.TotalDevices} 台 · 正常: {report.HealthyDevices} · 预警: {report.WarningDevices} · 故障: {report.CriticalDevices}";

                dgvAuditAlerts.ItemsSource = report.Alerts;
                bdAuditPanel.Visibility = Visibility.Visible;

                if (report.Alerts.Count == 0)
                {
                    MessageBox.Show("全网设备综合体检通过！所有网络设备运行健康，未发现任何故障或风险指标。", "体检良好", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (OperationCanceledException)
            {
                // 页面切离自动取消
            }
            catch (Exception ex)
            {
                MessageBox.Show("体检执行异常：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetBusyState(false);
            }
        }

        private void BtnCloseAudit_Click(object sender, RoutedEventArgs e)
        {
            bdAuditPanel.Visibility = Visibility.Collapsed;
        }

        private void BtnCreateWorkOrderFromAudit_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is NetworkAuditItem audit)
            {
                var win = new WorkOrderWindow(audit.SwNo);
                win.ShowDialogCentered(this);
            }
        }

        private async void BtnCheckAll_Click(object sender, RoutedEventArgs e)
        {
            var runningCts = _checkCts;
            if (runningCts != null)
            {
                try { runningCts.Cancel(); } catch (ObjectDisposedException) { }
                return;
            }

            List<NetworkDeviceItem> targets = _allRows
                .Where(x => !string.IsNullOrEmpty(NetworkDiagnosticsService.FirstIp(x.IpAddress)))
                .ToList();
            if (targets.Count == 0)
            {
                MessageBox.Show("当前列表没有包含有效 IPv4 地址的设备。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            bool canPersist = CurrentUser.CanEditAssets;
            var localCts = new CancellationTokenSource();
            _checkCts = localCts;
            if (txtCheckAll != null) txtCheckAll.Text = "取消检测";
            else btnCheckAll.Content = "取消检测";
            btnCheckAll.Background = (Brush)FindResource("BrushSemanticDanger");

            try
            {
                using SemaphoreSlim gate = new SemaphoreSlim(CheckConcurrency);
                CancellationToken token = localCts.Token;

                var tasks = targets.Select(async item =>
                {
                    if (token.IsCancellationRequested) return;
                    await gate.WaitAsync(token);
                    try
                    {
                        if (token.IsCancellationRequested) return;
                        string firstIp = NetworkDiagnosticsService.FirstIp(item.IpAddress);
                        if (string.IsNullOrEmpty(firstIp)) return;

                        NetworkDiagResult res = await NetworkDiagnosticsService.CheckAsync(firstIp, NetworkDiagnosticsService.DefaultPorts, token);
                        if (token.IsCancellationRequested) return;

                        if (!string.Equals(item.NetStatus, NetStatus.Maintenance, StringComparison.OrdinalIgnoreCase))
                        {
                            item.NetStatus = res.Status;
                        }
                        item.PingLatency = res.PingMs;
                        item.LastCheckTime = DateTime.Now;

                        if (canPersist)
                        {
                            await _assetRepository.SaveNetworkCheckAsync(
                                item.SwNo, res.Status, res.PingMs, res.DnsOk, res.PortsText,
                                CurrentUser.RealName ?? "Admin");
                        }
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Warn($"NetworkDevicesWindow.BtnCheckAll_Click [{item.SwNo}]", ex);
                    }
                    finally
                    {
                        gate.Release();
                    }
                });

                await Task.WhenAll(tasks);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (ReferenceEquals(Interlocked.CompareExchange(ref _checkCts, null, localCts), localCts))
                {
                    if (txtCheckAll != null) txtCheckAll.Text = "全网检测";
                    else btnCheckAll.Content = "全网检测";
                    btnCheckAll.ClearValue(Button.BackgroundProperty);
                }
                localCts.Dispose();
                try { await LoadKpiAsync(); } catch { }
            }
        }

        private async void BtnPingSingle_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is NetworkDeviceItem item)
            {
                string firstIp = NetworkDiagnosticsService.FirstIp(item.IpAddress);
                if (string.IsNullOrEmpty(firstIp))
                {
                    MessageBox.Show("该设备未填写有效的管理 IPv4 地址，无法执行 Ping 检测。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                btn.IsEnabled = false;
                try
                {
                    using CancellationTokenSource cts = new(4500);
                    NetworkDiagResult res = await NetworkDiagnosticsService.CheckAsync(firstIp, NetworkDiagnosticsService.DefaultPorts, cts.Token);

                    if (!string.Equals(item.NetStatus, NetStatus.Maintenance, StringComparison.OrdinalIgnoreCase))
                    {
                        item.NetStatus = res.Status;
                    }
                    item.PingLatency = res.PingMs;
                    item.LastCheckTime = DateTime.Now;

                    if (CurrentUser.CanEditAssets)
                    {
                        await _assetRepository.SaveNetworkCheckAsync(
                            item.SwNo, res.Status, res.PingMs, res.DnsOk, res.PortsText,
                            CurrentUser.RealName ?? "Admin");
                        await LoadKpiAsync();
                    }
                }
                catch (OperationCanceledException)
                {
                    MessageBox.Show("单机检测超时，目标可能离线或被防火墙拦截。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ping 异常: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                finally
                {
                    btn.IsEnabled = true;
                }
            }
        }

        private void Dgv_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            UiHelper.HandleDataGridDoubleClick<NetworkDeviceItem>(dgv, e, _ => OpenSelectedDetail());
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

        private static bool TryGetSafeIp(string raw, out string safeIp)
        {
            safeIp = NetworkDiagnosticsService.FirstIp(raw)?.Trim() ?? string.Empty;
            return !string.IsNullOrEmpty(safeIp) && System.Net.IPAddress.TryParse(safeIp, out _);
        }

        private static void StartSafeCmdTool(params string[] args)
        {
            string cmdPath = Path.Combine(Environment.SystemDirectory, "cmd.exe");
            var psi = new ProcessStartInfo
            {
                FileName = File.Exists(cmdPath) ? cmdPath : "cmd.exe",
                UseShellExecute = false
            };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var _ = Process.Start(psi);
        }

        private void ContextMenu_Ping_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item && TryGetSafeIp(item.IpAddress, out string ip))
            {
                try
                {
                    StartSafeCmdTool("/k", "ping", ip, "-t");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("启动 Ping 失败：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void ContextMenu_Ssh_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item && TryGetSafeIp(item.IpAddress, out string ip))
            {
                try
                {
                    StartSafeCmdTool("/k", "ssh", $"admin@{ip}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("启动 SSH 失败：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void ContextMenu_Telnet_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item && TryGetSafeIp(item.IpAddress, out string ip))
            {
                try
                {
                    StartSafeCmdTool("/k", "telnet", ip);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("启动 Telnet 失败（请确认系统是否开启 Telnet 客户端）：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private async void ContextMenu_Snmp_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item && TryGetSafeIp(item.IpAddress, out string ip))
            {
                try
                {
                    var snmp = await SnmpDiscoveryService.QueryDeviceAsync(ip, "public", 1500);
                    if (snmp.Success)
                    {
                        string info = $"SNMP 采集成功！\n系统名称: {snmp.SysName}\n系统描述: {snmp.SysDescr}\n物理位置: {snmp.SysLocation}";
                        if (snmp.PageCounter.HasValue) info += $"\n打印总印量: {snmp.PageCounter.Value} 张";

                        MessageBox.Show(info, "SNMP 指纹信息", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        MessageBox.Show("SNMP 采集无响应：" + (string.IsNullOrWhiteSpace(snmp.ErrorMessage) ? "请确认设备开启了 SNMP v2c 服务且网络可达。" : snmp.ErrorMessage), "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("NetworkDevicesWindow.ContextMenu_Snmp_Click", ex);
                    MessageBox.Show("SNMP 探测异常：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void ContextMenu_PrinterSnmp_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item)
            {
                OpenDetail(item.SwNo);
            }
        }

        private void ContextMenu_SwitchPorts_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item)
            {
                OpenDetail(item.SwNo);
            }
        }

        private void ContextMenu_Detail_Click(object sender, RoutedEventArgs e) => OpenSelectedDetail();

        private void ContextMenu_Edit_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前角色仅支持只读查看，无权编辑网络设备！", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (dgv.SelectedItem is NetworkDeviceItem item)
            {
                AssetEditWindow win = new(item.SwNo);
                if (win.ShowDialogCentered(this) == true)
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
            win.ShowDialogCentered(this);
            _ = LoadAsync();
        }

        private static void OpenBrowser(string ipField)
        {
            if (!TryGetSafeIp(ipField, out string ip))
            {
                MessageBox.Show("未解析到有效的管理 IPv4 地址，无法打开设备 Web 后台。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (!Uri.TryCreate($"http://{ip}", UriKind.Absolute, out var uri)) return;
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
                MessageBox.Show("无法打开浏览器：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            DisposeWorkbench();
        }

        public void OnActivated() { }

        public void OnDeactivated()
        {
            _searchTimer.Stop();
            var cts = System.Threading.Interlocked.Exchange(ref _checkCts, null);
            try { cts?.Cancel(); } catch { }
            cts?.Dispose();

            var viewCts = System.Threading.Interlocked.Exchange(ref _viewCts, null);
            try { viewCts?.Cancel(); } catch { }
            viewCts?.Dispose();
            SetBusyState(false);
        }

        public void DisposeWorkbench()
        {
            OnDeactivated();
        }
    }

    public class NetworkDeviceItem : INotifyPropertyChanged
    {
        private static SolidColorBrush Freeze(byte a, byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        private static readonly Brush BrushSlateMuted = Freeze(0xFF, 0x94, 0xA3, 0xB8);
        private static readonly Brush BrushEmerald = Freeze(0xFF, 0x10, 0xB9, 0x81);
        private static readonly Brush BrushEmeraldDark = Freeze(0xFF, 0x05, 0x96, 0x69);
        private static readonly Brush BrushAmber = Freeze(0xFF, 0xF5, 0x9E, 0x0B);
        private static readonly Brush BrushAmberDark = Freeze(0xFF, 0xD9, 0x77, 0x06);
        private static readonly Brush BrushRed = Freeze(0xFF, 0xEF, 0x44, 0x44);
        private static readonly Brush BrushGrayText = Freeze(0xFF, 0x64, 0x74, 0x8B);
        private static readonly Brush BrushPillOnlineBg = Freeze(0x18, 0x10, 0xB9, 0x81);
        private static readonly Brush BrushPillOfflineBg = Freeze(0x18, 0xEF, 0x44, 0x44);
        private static readonly Brush BrushPillWarnBg = Freeze(0x18, 0xF5, 0x9E, 0x0B);
        private static readonly Brush BrushPillUnknownBg = Freeze(0x0D, 0x94, 0xA3, 0xB8);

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
                if (!PingLatency.HasValue) return BrushSlateMuted;
                if (PingLatency.Value <= 10) return BrushEmerald;
                if (PingLatency.Value <= 50) return BrushEmeraldDark;
                if (PingLatency.Value <= 100) return BrushAmber;
                return BrushRed;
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
            "在线" => BrushPillOnlineBg,
            "离线" => BrushPillOfflineBg,
            "异常" => BrushPillWarnBg,
            _ => BrushPillUnknownBg
        };

        public Brush StatusTextBrush => NetStatus switch
        {
            "在线" => BrushEmerald,
            "离线" => BrushRed,
            "异常" => BrushAmberDark,
            _ => BrushGrayText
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