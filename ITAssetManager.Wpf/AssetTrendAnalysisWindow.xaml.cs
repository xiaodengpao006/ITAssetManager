using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;
using ScottPlot;

namespace ITAssetManager.Wpf
{
    public partial class AssetTrendAnalysisWindow : Window, IWorkbenchLifecycle
    {
        private readonly AssetRepository _repo = new();
        private List<AssetMonthlySnapshot> _snapshots = new();
        private bool _isInitialized;

        public AssetTrendAnalysisWindow()
        {
            InitializeComponent();
            Utils.GridLayoutStore.Register(this);
            Themes.ThemeManager.ThemeChanged += OnThemeChanged;
            Closed += (_, _) => DisposeWorkbench();
            Loaded += async (_, _) =>
            {
                if (btnCaptureSnapshot != null) btnCaptureSnapshot.IsEnabled = CurrentUser.IsAdmin;
                _isInitialized = true;
                await LoadDataAsync();
            };
        }

        private void OnThemeChanged(Themes.AppTheme _)
        {
            if (_isInitialized) RenderTrendChart();
        }

        public void OnActivated() { }
        public void OnDeactivated() { }
        public void DisposeWorkbench()
        {
            Themes.ThemeManager.ThemeChanged -= OnThemeChanged;
        }

        private async Task LoadDataAsync()
        {
            try
            {
                lblStatus.Text = "正在加载资产月度快照与历史趋势数据...";
                _snapshots = await _repo.GetMonthlySnapshotsAsync();
                dgvSnapshots.ItemsSource = _snapshots.OrderByDescending(x => x.SnapshotMonth).ToList();
                lblStatus.Text = $"已载入 {_snapshots.Count} 个月度封账快照记录";

                UpdateKpiCards();
                RenderTrendChart();
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载月度趋势数据失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                lblStatus.Text = "加载失败";
            }
        }

        private void UpdateKpiCards()
        {
            var latest = _snapshots.OrderByDescending(x => x.SnapshotMonth).FirstOrDefault();
            if (latest != null)
            {
                lblLatestTotal.Text = $"{latest.TotalCount:N0} 台";
                lblLatestInUse.Text = $"{latest.InUseCount:N0} 台";
                lblLatestIdle.Text = $"{latest.IdleCount:N0} 台";
                lblLatestWin11.Text = latest.Win11RateDisplay;
                lblLatestNetValue.Text = latest.TotalNetValue >= 10000m
                    ? $"¥{(latest.TotalNetValue / 10000m):F1}万"
                    : $"¥{latest.TotalNetValue:N0}";
            }
            else
            {
                lblLatestTotal.Text = "-";
                lblLatestInUse.Text = "-";
                lblLatestIdle.Text = "-";
                lblLatestWin11.Text = "-";
                lblLatestNetValue.Text = "-";
            }
        }

        private void RenderTrendChart()
        {
            var emptyPlot = plotTrend.Plot;
            if (_snapshots == null || _snapshots.Count == 0)
            {
                emptyPlot.Clear();
                ChartTheme.Apply(emptyPlot);
                ChartTheme.ShowEmptyTitle(emptyPlot, "暂无月度封账快照，请点击「生成快照」创建");
                plotTrend.Refresh();
                return;
            }

            var plot = plotTrend.Plot;
            plot.Clear();
            ChartTheme.Apply(plot);

            var ordered = _snapshots.OrderBy(x => x.SnapshotMonth).ToList();
            int n = ordered.Count;
            double[] xs = Enumerable.Range(0, n).Select(i => (double)i).ToArray();

            string trendType = (cboTrendType.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "资产规模走势";

            if (trendType.Contains("资产规模"))
            {
                double[] ysTotal = ordered.Select(x => (double)x.TotalCount).ToArray();
                double[] ysInUse = ordered.Select(x => (double)x.InUseCount).ToArray();
                double[] ysIdle = ordered.Select(x => (double)x.IdleCount).ToArray();

                var scTotal = plot.Add.Scatter(xs, ysTotal);
                scTotal.LegendText = "资产总数";
                scTotal.Color = ScottPlot.Color.FromHex("#2563eb");
                scTotal.LineWidth = 2.5f;

                var scInUse = plot.Add.Scatter(xs, ysInUse);
                scInUse.LegendText = "在用设备";
                scInUse.Color = ScottPlot.Color.FromHex("#10b981");
                scInUse.LineWidth = 2.5f;

                var scIdle = plot.Add.Scatter(xs, ysIdle);
                scIdle.LegendText = "闲置备用";
                scIdle.Color = ScottPlot.Color.FromHex("#f59e0b");
                scIdle.LineWidth = 2.0f;
            }
            else if (trendType.Contains("资金与净值"))
            {
                double[] ysBuy = ordered.Select(x => (double)x.TotalBuyPrice / 10000.0).ToArray();
                double[] ysNet = ordered.Select(x => (double)x.TotalNetValue / 10000.0).ToArray();

                var scBuy = plot.Add.Scatter(xs, ysBuy);
                scBuy.LegendText = "采购总原值 (万元)";
                scBuy.Color = ScottPlot.Color.FromHex("#0284c7");
                scBuy.LineWidth = 2.5f;

                var scNet = plot.Add.Scatter(xs, ysNet);
                scNet.LegendText = "账面净值 (万元)";
                scNet.Color = ScottPlot.Color.FromHex("#f59e0b");
                scNet.LineWidth = 2.5f;
            }
            else // 系统合规走势
            {
                double[] ysW11 = ordered.Select(x => (double)x.Win11Count).ToArray();
                double[] ysW10 = ordered.Select(x => (double)x.Win10Count).ToArray();
                double[] ysLeg = ordered.Select(x => (double)x.LegacyOsCount).ToArray();

                var scW11 = plot.Add.Scatter(xs, ysW11);
                scW11.LegendText = "Win 11 已合规";
                scW11.Color = ScottPlot.Color.FromHex("#10b981");
                scW11.LineWidth = 2.5f;

                var scW10 = plot.Add.Scatter(xs, ysW10);
                scW10.LegendText = "Win 10 待升级";
                scW10.Color = ScottPlot.Color.FromHex("#f59e0b");
                scW10.LineWidth = 2.5f;

                var scLeg = plot.Add.Scatter(xs, ysLeg);
                scLeg.LegendText = "停更旧系统";
                scLeg.Color = ScottPlot.Color.FromHex("#ef4444");
                scLeg.LineWidth = 2.0f;
            }

            // X 轴月份刻度
            List<Tick> ticks = new();
            for (int i = 0; i < n; i++)
            {
                ticks.Add(new Tick(i, ordered[i].SnapshotMonth));
            }
            plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericManual(ticks.ToArray());
            plot.Axes.Bottom.TickLabelStyle.FontName = ChartTheme.ChineseFontName;
            plot.Axes.Bottom.TickLabelStyle.ForeColor = ChartTheme.ValueLabelColor;

            plot.ShowLegend(Alignment.UpperLeft);
            ChartTheme.StyleLegend(plot);
            plot.Axes.Margins(bottom: 0, top: 0.2);

            plotTrend.Refresh();
        }

        private void CboTrendType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitialized) RenderTrendChart();
        }

        private async void BtnCaptureSnapshot_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("权限不足：生成全网月度封账快照需要系统管理员权限。", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var confirm = MessageBox.Show(
                $"确认以当前全量台账数据，生成或刷新本月（{DateTime.Now:yyyy-MM}）的封账快照存档吗？\n" +
                $"生成的快照将持久化保存，用于后续历史对比与年终资产审计。",
                "确认生成月度封账快照",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                bool ok = await _repo.CaptureCurrentSnapshotAsync(CurrentUser.RealName ?? "IT管理员");
                if (ok)
                {
                    MessageBox.Show("月度封账快照创建/更新成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadDataAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("创建快照失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_snapshots == null || _snapshots.Count == 0)
            {
                MessageBox.Show("暂无快照数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog sfd = new()
            {
                Filter = "CSV 表格文件 (*.csv)|*.csv",
                FileName = $"资产月度封账快照与趋势表_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() != true) return;

            try
            {
                StringBuilder sb = new();
                sb.AppendLine("快照月份,资产总台数,在用台数,闲置备用,报废归档,采购总原值(元),账面净值(元),累计折旧(元),Win11台数,Win11占比,Win10待升级,停更旧系统,封账时间,经办人");
                foreach (var s in _snapshots.OrderByDescending(x => x.SnapshotMonth))
                {
                    sb.AppendLine(string.Join(",",
                        CsvUtils.Escape(s.SnapshotMonth),
                        s.TotalCount,
                        s.InUseCount,
                        s.IdleCount,
                        s.RetiredCount,
                        s.TotalBuyPrice.ToString("F2"),
                        s.TotalNetValue.ToString("F2"),
                        s.TotalDepreciation.ToString("F2"),
                        s.Win11Count,
                        CsvUtils.Escape(s.Win11RateDisplay),
                        s.Win10Count,
                        s.LegacyOsCount,
                        s.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                        CsvUtils.Escape(s.Operator)
                    ));
                }

                File.WriteAllText(sfd.FileName, sb.ToString(), CsvUtils.Utf8Bom);
                MessageBox.Show("快照清单导出成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
