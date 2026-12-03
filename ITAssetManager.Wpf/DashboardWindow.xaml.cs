using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    public class DashboardBreakdownItem
    {
        public string Label { get; set; } = string.Empty;
        public int Count { get; set; }
        public string Percentage { get; set; } = string.Empty;
    }

    /// <summary>
    /// 图表分析与运营中枢驾驶舱：四象限资本与役龄度量、ITSM服务效能、探针合规、多维联动下钻与智能决策建议
    /// </summary>
    public partial class DashboardWindow : Window, IWorkbenchLifecycle
    {
        private const int MaxChartSlices = 12;

        private readonly AssetRepository _assetRepository = new();

        private int _chartVersion;
        private bool _isViewLoaded = false;
        private bool _isDisposed = false;
        private bool _isLoading = false;
        private bool _isPieChart = false;
        private DateTime _lastLoadedUtc = DateTime.MinValue;
        private DashboardExecutiveKpi? _latestKpi;
        private List<string> _lastLabels = new();
        private List<double> _lastValues = new();

        private static readonly string[] Dimensions = { "状态", "役龄", "系统", "部门", "类型", "厂区", "品牌", "保修", "内存", "硬盘", "价值", "纳管" };

        public DashboardWindow()
        {
            InitializeComponent();

            try
            {
                chartStatus.UserInputProcessor.IsEnabled = false;
            }
            catch { }

            if (Content is FrameworkElement root)
            {
                root.Loaded += (_, _) => _isViewLoaded = true;
            }

            cmbAnalyze.ItemsSource = Dimensions;
            cmbAnalyze.SelectedIndex = 0;
            cmbAnalyze.SelectionChanged += CmbAnalyze_SelectionChanged;

            Themes.ThemeManager.ThemeChanged += OnThemeChanged;
            Closed += (_, _) => OnDisposing();
        }

        private void OnThemeChanged(Themes.AppTheme theme)
        {
            if (_isDisposed || !_isViewLoaded) return;
            // 主题切换零 SQL 重绘：直接复用已缓存的 KPI 与图表数据刷新画刷与配色
            Dispatcher.InvokeAsync(() =>
            {
                if (_isDisposed) return;
                if (_latestKpi != null) ApplyKpiToUi(_latestKpi);
                RedrawCachedChart();
            });
        }

        public void OnActivated()
        {
            if (_isDisposed) return;
            if (_isViewLoaded && !_isLoading && (DateTime.UtcNow - _lastLoadedUtc).TotalSeconds > 30)
            {
                _ = LoadDashboardAsync();
            }
        }

        public void OnDeactivated() { }

        public void OnDisposing()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            Themes.ThemeManager.ThemeChanged -= OnThemeChanged;
        }

        public void DisposeWorkbench() => OnDisposing();

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _isViewLoaded = true;
            await LoadDashboardAsync();
        }

        private async Task LoadDashboardAsync()
        {
            if (_isDisposed || _isLoading) return;
            _isLoading = true;
            if (btnRefreshDashboard != null) btnRefreshDashboard.IsEnabled = false;
            try
            {
                var kpiTask = _assetRepository.GetExecutiveDashboardKpiAsync();
                var chartTask = RenderChartAsync();
                await Task.WhenAll(kpiTask, chartTask);

                if (_isDisposed) return;
                var kpi = await kpiTask;
                _latestKpi = kpi;
                _lastLoadedUtc = DateTime.UtcNow;

                if (!Dispatcher.CheckAccess())
                    await Dispatcher.InvokeAsync(() => { if (!_isDisposed && kpi != null) ApplyKpiToUi(kpi); });
                else if (kpi != null)
                    ApplyKpiToUi(kpi);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("DashboardWindow.LoadDashboardAsync", ex);
                if (_isViewLoaded && !_isDisposed)
                {
                    try { MessageBox.Show("大盘数据加载失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
                }
            }
            finally
            {
                _isLoading = false;
                if (!_isDisposed && btnRefreshDashboard != null) btnRefreshDashboard.IsEnabled = true;
            }
        }

        private void ApplyKpiToUi(DashboardExecutiveKpi kpi)
        {
            txtHealthScoreNum.Text = kpi.HealthScore.ToString();
            try
            {
                var baseColor = (Color)ColorConverter.ConvertFromString(kpi.HealthColor);
                byte bgAlpha = Themes.ThemeManager.CurrentTheme == Themes.AppTheme.CyberDark ? (byte)38 : (byte)28;
                var bgBrush = new SolidColorBrush(Color.FromArgb(bgAlpha, baseColor.R, baseColor.G, baseColor.B));
                bgBrush.Freeze();
                var borderBrush = new SolidColorBrush(Color.FromArgb(85, baseColor.R, baseColor.G, baseColor.B));
                borderBrush.Freeze();
                var solidBrush = new SolidColorBrush(baseColor);
                solidBrush.Freeze();

                borderHealthScore.Background = bgBrush;
                borderHealthScore.BorderBrush = borderBrush;
                dotHealthPulse.Background = solidBrush;
                txtHealthScoreNum.Foreground = solidBrush;
                txtHealthRating.Foreground = solidBrush;
            }
            catch { }

            string cleanRating = (kpi.HealthRating ?? "")
                .Replace("🟢", "").Replace("🟡", "").Replace("🔴", "").Replace("⚡", "").Trim();
            txtHealthRating.Text = string.IsNullOrWhiteSpace(cleanRating) ? "运行平稳" : cleanRating;
            txtAiSummary.Text = kpi.AiSummary;

            // 象限 1：资本与闲置占用
            lblNetBookValue.Text = kpi.TotalNetBookValueDisplay;
            lblTotalCost.Text = $"(原值 {kpi.TotalBuyPriceDisplay})";
            lblIdleCapital.Text = kpi.IdleCapitalTrapDisplay;
            lblIdleRate.Text = $" ({kpi.IdleRate:F1}%)";

            // 象限 2：设备役龄与汰换梯队
            lblAvgAge.Text = $"{kpi.AvgFleetAgeYears:F1} 年";
            lblWin11Status.Text = $"(Win11就绪 {kpi.Win11ReadyCount} 台)";
            lblOverdueCount.Text = $"{kpi.OverdueFleetCount} 台 ({kpi.OverdueFleetRate:F1}%)";
            lblWarrantyExpiring.Text = $" | 临期保修 {kpi.WarrantyExpiringCount} 台";

            // 象限 3：ITSM 服务工单效能
            lblTicketRate.Text = kpi.TotalTickets > 0 ? $"{kpi.TicketResolutionRate:F1}%" : "--";
            lblTotalTickets.Text = $"(累计 {kpi.TotalTickets} 单)";
            lblPendingTickets.Text = $"{kpi.PendingTickets} 单";
            lblInRepairAssets.Text = $" | 维修中 {kpi.InRepairCount} 台";

            // 象限 4：探针存活与合规态势
            lblActiveProbe.Text = $"{kpi.ActiveProbeCount}";
            lblTotalAssets.Text = $" / {kpi.TotalCount} 台纳管";
            lblDriftCount.Text = $"{kpi.DriftSuspiciousCount} 处";
            lblZombieCount.Text = $" | 僵尸机 {kpi.ZombieCount} 台";

            // 运维调优建议
            if (kpi.TacticalRecommendations != null && kpi.TacticalRecommendations.Count >= 3)
            {
                static string CleanRec(string? s) => (s ?? "").Replace("💡", "").Replace("⚡", "").Replace("•", "").Trim();
                txtRec1.Text = CleanRec(kpi.TacticalRecommendations[0]);
                txtRec2.Text = CleanRec(kpi.TacticalRecommendations[1]);
                txtRec3.Text = CleanRec(kpi.TacticalRecommendations[2]);
            }
        }

        private async Task RenderChartAsync()
        {
            if (_isDisposed) return;
            int version = ++_chartVersion;
            try
            {
                string dimension = !Dispatcher.CheckAccess()
                    ? await Dispatcher.InvokeAsync(() => cmbAnalyze.SelectedItem?.ToString() ?? "状态")
                    : (cmbAnalyze.SelectedItem?.ToString() ?? "状态");

                DataTable dt = await _assetRepository.GetDashboardDataAsync(dimension);
                if (_isDisposed || version != _chartVersion) return;

                void ApplyData()
                {
                    if (_isDisposed || version != _chartVersion) return;

                    _lastLabels = new List<string>();
                    _lastValues = new List<double>();

                    if (dt == null || dt.Rows.Count == 0)
                    {
                        dgvBreakdown.ItemsSource = null;
                        if (pnlEmptyBreakdownHint != null) pnlEmptyBreakdownHint.Visibility = Visibility.Visible;
                        RedrawCachedChart();
                        return;
                    }

                    double total = 0;
                    foreach (DataRow row in dt.Rows)
                    {
                        string lbl = row["Label"]?.ToString()?.Trim() ?? string.Empty;
                        double cnt = Convert.ToDouble(row["Cnt"]);
                        _lastLabels.Add(string.IsNullOrEmpty(lbl) ? "未登记/未知" : lbl);
                        _lastValues.Add(cnt);
                        total += cnt;
                    }

                    var breakdownList = new List<DashboardBreakdownItem>(_lastLabels.Count);
                    for (int i = 0; i < _lastLabels.Count; i++)
                    {
                        string pct = total > 0 ? $"{(_lastValues[i] / total * 100):F1}%" : "0.0%";
                        breakdownList.Add(new DashboardBreakdownItem
                        {
                            Label = _lastLabels[i],
                            Count = (int)_lastValues[i],
                            Percentage = pct
                        });
                    }
                    dgvBreakdown.ItemsSource = breakdownList;
                    if (pnlEmptyBreakdownHint != null)
                        pnlEmptyBreakdownHint.Visibility = breakdownList.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

                    RedrawCachedChart();
                }

                if (!Dispatcher.CheckAccess())
                    await Dispatcher.InvokeAsync(ApplyData);
                else
                    ApplyData();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("DashboardWindow.RenderChartAsync", ex);
                if (version == _chartVersion && _isViewLoaded && !_isDisposed)
                {
                    try { MessageBox.Show("图表渲染失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
                }
            }
        }

        private void RedrawCachedChart()
        {
            if (_isDisposed || chartStatus == null) return;
            ScottPlot.Plot plot = chartStatus.Plot;
            plot.Clear();
            ChartTheme.Apply(plot);
            plot.Axes.Bottom.MinimumSize = 50;

            if (_lastLabels.Count == 0 || _lastValues.Count == 0)
            {
                ChartTheme.ShowEmptyTitle(plot, "暂无数据，请先录入资产");
                chartStatus.Refresh();
                return;
            }

            // 超过 12 个分类时自动收敛尾部为「其他 (N项)」，防止图表坐标轴标签或饼环切片重叠（明细表保留全量）
            List<string> chartLabels;
            List<double> chartValues;
            if (_lastLabels.Count > MaxChartSlices)
            {
                int keep = MaxChartSlices - 1;
                chartLabels = _lastLabels.Take(keep).ToList();
                chartValues = _lastValues.Take(keep).ToList();
                double otherSum = _lastValues.Skip(keep).Sum();
                int otherCount = _lastLabels.Count - keep;
                chartLabels.Add($"其他 ({otherCount}项)");
                chartValues.Add(otherSum);
            }
            else
            {
                chartLabels = _lastLabels;
                chartValues = _lastValues;
            }

            if (_isPieChart)
            {
                ChartRenderer.RenderPie(plot, chartLabels, chartValues);
            }
            else
            {
                ChartRenderer.RenderBar(plot, chartLabels, chartValues);
            }
            chartStatus.Refresh();
        }

        private void ChartType_Changed(object sender, RoutedEventArgs e)
        {
            _isPieChart = (rbPieChart?.IsChecked == true);
            if (!_isViewLoaded || _isDisposed) return;
            // 柱状图 ↔ 饼环图即时切换，零 SQL 重绘
            RedrawCachedChart();
        }

        private void KpiCard_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border border && border.Tag is string statusTag)
            {
                ExecuteDrillDown("状态", statusTag);
            }
        }

        private void KpiAging_Click(object sender, MouseButtonEventArgs e)
        {
            ExecuteDrillDown("topic", "overdue_age");
        }

        private void KpiTicket_Click(object sender, MouseButtonEventArgs e)
        {
            ExecuteDrillDown("workbench", "workOrders");
        }

        private void KpiProbe_Click(object sender, MouseButtonEventArgs e)
        {
            ExecuteDrillDown("workbench", "anomalies");
        }

        private void BtnQuickFilter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string statusTag)
            {
                ExecuteDrillDown("状态", statusTag);
            }
        }

        private void BtnDrillDownRow_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is DashboardBreakdownItem item)
            {
                string dimension = cmbAnalyze.SelectedItem?.ToString() ?? "状态";
                ExecuteDrillDown(dimension, item.Label);
            }
        }

        private void DgvBreakdown_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            UiHelper.HandleDataGridDoubleClick<DashboardBreakdownItem>(dgvBreakdown, e, item =>
            {
                string dimension = cmbAnalyze.SelectedItem?.ToString() ?? "状态";
                ExecuteDrillDown(dimension, item.Label);
            });
        }

        private void ExecuteDrillDown(string dimension, string value)
        {
            if (value == "未登记/未知") value = "";

            AppNavigation.DrillDown(dimension, value);

            if (WindowStartupLocation == WindowStartupLocation.CenterOwner && Owner != null)
            {
                Close();
            }
        }

        private async void CmbAnalyze_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isViewLoaded || _isDisposed) return;
            await RenderChartAsync();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDashboardAsync();
        }

        private bool IsStandaloneModal => WindowStartupLocation == WindowStartupLocation.CenterOwner && Owner != null;

        private void BtnOpenAnomalies_Click(object sender, RoutedEventArgs e)
        {
            if (IsStandaloneModal)
                new AssetAnomalyReportWindow().ShowDialogCentered(this);
            else
                ExecuteDrillDown("workbench", "anomalies");
        }

        private void BtnOpenPivot_Click(object sender, RoutedEventArgs e)
        {
            if (IsStandaloneModal)
                new AssetPivotReportWindow().ShowDialogCentered(this);
            else
                ExecuteDrillDown("workbench", "pivot");
        }

        private void BtnOpenTrend_Click(object sender, RoutedEventArgs e)
        {
            if (IsStandaloneModal)
                new AssetTrendAnalysisWindow().ShowDialogCentered(this);
            else
                ExecuteDrillDown("workbench", "trends");
        }

        private async void BtnGenerateReport_Click(object sender, RoutedEventArgs e)
        {
            btnGenerateReport.IsEnabled = false;
            try
            {
                var list = await _assetRepository.GetAllAssetsForReportAsync();
                if (list == null || list.Count == 0)
                {
                    MessageBox.Show("当前台账暂无资产数据！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                string reportPath = await AssetReportGenerator.GenerateReportHtmlAsync(list);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = reportPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                AppLogger.Warn("DashboardWindow.BtnGenerateReport_Click", ex);
                MessageBox.Show("生成综合月报失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (!_isDisposed && btnGenerateReport != null) btnGenerateReport.IsEnabled = true;
            }
        }
    }
}
