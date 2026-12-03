using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ClosedXML.Excel;
using ITAssetManager;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 分布式边缘探针网络管理工作台 (方案 A：二字极简流 -> 探针)
    /// </summary>
    public partial class EdgeProbeConsoleWindow : Window
    {
        private readonly EdgeProbeService _probeService = new();
        private readonly List<EdgeProbeNode> _allProbes = new();
        private readonly ObservableCollection<EdgeProbeNode> _viewProbes = new();

        public EdgeProbeConsoleWindow()
        {
            InitializeComponent();
            dgvProbes.ItemsSource = _viewProbes;
            Loaded += async (_, _) => await ReloadAsync();
        }

        public async Task ReloadAsync()
        {
            try
            {
                lblStatus.Text = "正在同步分布式边缘探针网络心跳与遥测数据...";
                var probes = await _probeService.GetProbeNodesAsync();
                _allProbes.Clear();
                _allProbes.AddRange(probes);

                ApplyFilterAndSearch();
                UpdateKpiCards();

                lblStatus.Text = $"探针网络已就绪：共托管 {probes.Count} 个常驻边缘探针，覆盖全网隔离网段。";
            }
            catch (Exception ex)
            {
                lblStatus.Text = "加载探针异常：" + ex.Message;
            }
        }

        private async void BtnAddProbe_Click(object sender, RoutedEventArgs e)
        {
            string? input = InputDialog.Show(this, "登记新边缘探针 (输入格式: 探针ID,探针名称,所属厂区,负责网段)",
                "probe-east-mes,华东MES车间探针,上海厂区,192.168.30.0/24");

            if (!string.IsNullOrWhiteSpace(input))
            {
                var parts = input.Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2)
                {
                    string id = parts[0].Trim();
                    string name = parts[1].Trim();
                    string site = parts.Length > 2 ? parts[2].Trim() : "默认厂区";
                    string subnets = parts.Length > 3 ? parts[3].Trim() : "10.0.0.0/24";

                    bool ok = await _probeService.RecordProbeHeartbeatAsync(new EdgeProbeHeartbeatPayload
                    {
                        ProbeId = id,
                        Name = name,
                        Site = site,
                        CoveredSubnets = subnets,
                        IpAddress = "127.0.0.1",
                        DiscoveredCount = 0
                    });

                    if (ok)
                    {
                        await ReloadAsync();
                        MessageBox.Show($"探针【{name}】已成功授权登记！\n探针启动时将自动识别并建立反向心跳隧道。", "登记成功",
                            MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
        }

        private async void BtnDispatchTask_Click(object sender, RoutedEventArgs e)
        {
            if (dgvProbes.SelectedItem is not EdgeProbeNode probe)
            {
                MessageBox.Show("请先在表格中选择要下发巡检任务的边缘探针！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string? input = InputDialog.Show(this, $"向探针【{probe.Name}】下发巡检任务", probe.CoveredSubnets.Split(';').FirstOrDefault()?.Trim() ?? "192.168.1.0/24");
            if (!string.IsNullOrWhiteSpace(input))
            {
                int taskId = await _probeService.DispatchScanTaskAsync(probe.ProbeId, input.Trim(), "ARP+ICMP快速发现");
                if (taskId > 0)
                {
                    MessageBox.Show($"巡检任务 (Task #{taskId}) 已成功分发至探针队列！\n探针将在下一次心跳轮询时就近执行。", "下发成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        private async void BtnRefreshStatus_Click(object sender, RoutedEventArgs e)
        {
            await ReloadAsync();
        }

        private void BtnExportList_Click(object sender, RoutedEventArgs e)
        {
            if (_allProbes.Count == 0)
            {
                MessageBox.Show("当前无探针数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new SaveFileDialog
            {
                Title = "导出边缘探针集群清单",
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx",
                FileName = $"边缘探针集群配置_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    using var wb = new XLWorkbook();
                    var ws = wb.Worksheets.Add("边缘探针列表");

                    string[] headers = { "状态", "探针标识", "探针名称", "所属厂区", "内网IP", "负责探测网段", "捕获在网资产数", "最近心跳时间", "探针版本" };
                    for (int i = 0; i < headers.Length; i++)
                    {
                        var cell = ws.Cell(1, i + 1);
                        cell.Value = headers[i];
                        cell.Style.Font.Bold = true;
                        cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E293B");
                        cell.Style.Font.FontColor = XLColor.White;
                    }

                    int row = 2;
                    foreach (var p in _allProbes)
                    {
                        ws.Cell(row, 1).Value = p.Status;
                        ws.Cell(row, 2).Value = p.ProbeId;
                        ws.Cell(row, 3).Value = p.Name;
                        ws.Cell(row, 4).Value = p.Site;
                        ws.Cell(row, 5).Value = p.IpAddress;
                        ws.Cell(row, 6).Value = p.CoveredSubnets;
                        ws.Cell(row, 7).Value = p.DiscoveredEndpointsCount;
                        ws.Cell(row, 8).Value = p.LastHeartbeatDisplay;
                        ws.Cell(row, 9).Value = p.Version;
                        row++;
                    }

                    ws.Columns().AdjustToContents();
                    wb.SaveAs(sfd.FileName);
                    MessageBox.Show($"探针清单已成功导出至：\n{sfd.FileName}", "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出异常：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilterAndSearch();
        }

        private void BtnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            txtSearch.Text = string.Empty;
        }

        private void ApplyFilterAndSearch()
        {
            if (_allProbes == null || txtSearch == null || _viewProbes == null) return;

            string query = txtSearch.Text?.Trim() ?? string.Empty;
            var filtered = _allProbes.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(query))
            {
                filtered = filtered.Where(p =>
                    p.ProbeId.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    p.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    p.Site.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    p.CoveredSubnets.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    p.IpAddress.Contains(query, StringComparison.OrdinalIgnoreCase)
                );
            }

            _viewProbes.Clear();
            foreach (var p in filtered)
            {
                _viewProbes.Add(p);
            }
        }

        private void UpdateKpiCards()
        {
            if (lblKpiTotalNodes == null) return;

            int total = _allProbes.Count;
            int online = _allProbes.Count(p => p.IsOnline);
            int offline = total - online;
            int captured = _allProbes.Sum(p => p.DiscoveredEndpointsCount);

            lblKpiTotalNodes.Text = total.ToString();
            lblKpiOnlineNodes.Text = online.ToString();
            lblKpiOfflineNodes.Text = offline.ToString();
            lblKpiSubnets.Text = $"{_allProbes.SelectMany(p => p.CoveredSubnets.Split(';')).Distinct().Count()} 段";
            lblKpiCaptured.Text = $"{captured} 台";
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
