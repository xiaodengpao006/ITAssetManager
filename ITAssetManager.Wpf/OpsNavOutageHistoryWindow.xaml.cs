using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using ClosedXML.Excel;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    public partial class OpsNavOutageHistoryWindow : Window
    {
        private readonly OpsNavigationRepository _repo = new();
        private readonly int? _navId;
        private readonly string? _targetTitle;
        private readonly DispatcherTimer _liveTicker;
        private List<OpsNavOutageLog> _logs = new();

        public OpsNavOutageHistoryWindow(int? navId = null, string? targetTitle = null)
        {
            InitializeComponent();
            _navId = navId;
            _targetTitle = targetTitle;

            if (!string.IsNullOrWhiteSpace(_targetTitle))
            {
                txtTitle.Text = $"「{_targetTitle}」故障离线履历";
            }

            _liveTicker = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _liveTicker.Tick += (_, _) =>
            {
                bool hasActive = false;
                foreach (var log in _logs)
                {
                    if (!log.RecoveredAt.HasValue)
                    {
                        hasActive = true;
                        log.RefreshDuration();
                    }
                }
                if (hasActive) UpdateDowntimeKpi();
            };
            Closed += (_, _) => _liveTicker.Stop();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
            if (!App.IsTestMode) _liveTicker.Start();
        }

        private static long ComputeEffectiveDowntimeSeconds(IEnumerable<OpsNavOutageLog> logs)
        {
            DateTime now = DateTime.Now;
            long total = 0;
            foreach (var x in logs)
            {
                if (x.RecoveredAt.HasValue)
                {
                    total += Math.Max(0L, x.DurationSeconds);
                }
                else
                {
                    total += Math.Max(0L, (long)(now - x.OfflineAt).TotalSeconds);
                }
            }
            return total;
        }

        private void UpdateDowntimeKpi()
        {
            long totalSeconds = ComputeEffectiveDowntimeSeconds(_logs);
            lblTotalDowntime.Text = OpsNavigationItem.FormatDuration(TimeSpan.FromSeconds(totalSeconds));
        }

        private async Task LoadDataAsync()
        {
            try
            {
                _logs = await _repo.GetOutageLogsAsync(_navId, 500);
                dgvLogs.ItemsSource = _logs;

                int totalCount = _logs.Count;
                int activeCount = _logs.Count(x => !x.RecoveredAt.HasValue);
                int recoveredCount = _logs.Count(x => x.RecoveredAt.HasValue);

                lblOutageCount.Text = $"{totalCount} 次";
                UpdateDowntimeKpi();
                lblRecoveredCount.Text = $"{recoveredCount} 次";
                lblActiveOutages.Text = $"{activeCount} 个";

                lblSummary.Text = $"共加载 {totalCount} 条故障记录 · 持续故障时长按秒实时跳动更新";
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载故障履历失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            try { await LoadDataAsync(); }
            catch (Exception ex) { AppLogger.Warn("OpsNavOutageHistoryWindow.BtnRefresh_Click", ex); }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private async void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_logs.Count == 0)
            {
                MessageBox.Show("当前没有故障履历记录可以导出。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Microsoft.Win32.SaveFileDialog sfd = new()
            {
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx|CSV 表格文件 (*.csv)|*.csv",
                FileName = $"网站与设备故障SLA履历_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
            };

            if (sfd.ShowDialog() != true) return;

            var snapshot = _logs.ToList();
            string filePath = sfd.FileName;
            try
            {
                await Task.Run(() =>
                {
                    if (filePath.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
                    {
                        var sb = new StringBuilder();
                        sb.AppendLine("状态,网站/设备名称,目标地址,离线时间点,恢复时间点,持续故障时长,报错原因");
                        foreach (var log in snapshot)
                        {
                            sb.AppendLine($"{CsvUtils.Escape(log.StatusDisplay)},{CsvUtils.Escape(log.Title)},{CsvUtils.Escape(log.Target)},{CsvUtils.Escape(log.OfflineAtDisplay)},{CsvUtils.Escape(log.RecoveredAtDisplay)},{CsvUtils.Escape(log.DurationDisplay)},{CsvUtils.Escape(log.ErrorReason)}");
                        }
                        File.WriteAllText(filePath, sb.ToString(), CsvUtils.Utf8Bom);
                    }
                    else
                    {
                        using var wb = new XLWorkbook();
                        var ws = wb.Worksheets.Add("故障离线履历");

                        string[] headers = new[] { "状态", "网站/设备名称", "目标地址", "离线时间点", "恢复时间点", "持续故障时长", "报错原因" };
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
                        foreach (var log in snapshot)
                        {
                            ws.Cell(row, 1).Value = log.StatusDisplay;
                            ws.Cell(row, 2).Value = log.Title;
                            ws.Cell(row, 3).Value = log.Target;
                            ws.Cell(row, 4).Value = log.OfflineAtDisplay;
                            ws.Cell(row, 5).Value = log.RecoveredAtDisplay;
                            ws.Cell(row, 6).Value = log.DurationDisplay;
                            ws.Cell(row, 7).Value = log.ErrorReason;

                            if (log.StatusDisplay == "持续故障中")
                            {
                                ws.Cell(row, 1).Style.Font.FontColor = XLColor.Red;
                                ws.Cell(row, 6).Style.Font.FontColor = XLColor.Red;
                            }

                            row++;
                        }

                        ws.Columns().AdjustToContents(10, 45);
                        wb.SaveAs(filePath);
                    }
                });

                MessageBox.Show($"故障离线报表导出成功！共导出 {snapshot.Count} 条记录。", "成功",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}