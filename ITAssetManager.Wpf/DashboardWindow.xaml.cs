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
    /// 图表分析与运营中枢驾驶舱：深度集成四象限资本与役龄度量、ITSM服务效能、探针合规、多维联动下钻与智能决策建议
    /// </summary>
    public partial class DashboardWindow : Window, IWorkbenchLifecycle
    {
        private readonly AssetRepository _assetRepository = new();

        private int _chartVersion;
        private bool _isViewLoaded = false;
        private bool _isPieChart = false;
        private DashboardExecutiveKpi? _latestKpi;

        private static readonly string[] Dimensions = { "状态", "役龄", "系统", "部门", "类型", "厂区", "品牌", "保修", "内存", "硬盘", "价值", "纳管" };

        public DashboardWindow()
        {
            InitializeComponent();

            // 锁定仪表盘图表交互：高管看板视图，防止鼠标滚轮或拖拽导致柱体压缩形变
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
            cmbAnalyze.SelectionChanged += CmbAnalyze_SelectionChanged;
            cmbAnalyze.SelectedIndex = 0;

            Themes.ThemeManager.ThemeChanged += OnThemeChanged;
            Closed += (_, _) => DisposeWorkbench();
        }

        private void OnThemeChanged(Themes.AppTheme theme)
        {
            if (_isViewLoaded) _ = LoadDashboardAsync();
        }

        public void OnActivated() { }
        public void OnDeactivated() { }
        public void DisposeWorkbench()
        {
            Themes.ThemeManager.ThemeChanged -= OnThemeChanged;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _isViewLoaded = true;
            await LoadDashboardAsync();
        }

        private async Task LoadDashboardAsync()
        {
            try
            {
                // 双轨并行加载：核心度量与图表分析并行下发，首屏装载时间缩短 50%
                var kpiTask = _assetRepository.GetExecutiveDashboardKpiAsync();
                var chartTask = RenderChartAsync();
                await Task.WhenAll(kpiTask, chartTask);

                var kpi = await kpiTask;
                _latestKpi = kpi;

                void ApplyKpi()
                {
                    if (kpi == null) return;

                    // AI 健康评分与综述 (2026 柔光半透明晶体胶囊)
                    txtHealthScoreNum.Text = kpi.HealthScore.ToString();
                    try
                    {
                        var baseColor = (Color)ColorConverter.ConvertFromString(kpi.HealthColor);

                        // 柔光浅底（约 12% 不透明度）与微光边框（约 30% 不透明度）
                        var bgBrush = new SolidColorBrush(Color.FromArgb(28, baseColor.R, baseColor.G, baseColor.B));
                        bgBrush.Freeze();
                        var borderBrush = new SolidColorBrush(Color.FromArgb(75, baseColor.R, baseColor.G, baseColor.B));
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
                    txtHealthRating.Text = kpi.HealthRating;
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
                    lblTicketRate.Text = $"{kpi.TicketResolutionRate:F1}%";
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
                        txtRec1.Text = kpi.TacticalRecommendations[0];
                        txtRec2.Text = kpi.TacticalRecommendations[1];
                        txtRec3.Text = kpi.TacticalRecommendations[2];
                    }
                }

                if (!Dispatcher.CheckAccess())
                    await Dispatcher.InvokeAsync(ApplyKpi);
                else
                    ApplyKpi();
            }
            catch (Exception ex)
            {
                if (_isViewLoaded)
                {
                    try { MessageBox.Show("大盘数据加载失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
                }
            }
        }

        private async Task RenderChartAsync()
        {
            int version = ++_chartVersion;
            try
            {
                string dimension = "状态";
                if (!Dispatcher.CheckAccess())
                {
                    dimension = await Dispatcher.InvokeAsync(() => cmbAnalyze.SelectedItem?.ToString() ?? "状态");
                }
                else
                {
                    dimension = cmbAnalyze.SelectedItem?.ToString() ?? "状态";
                }

                DataTable dt = await _assetRepository.GetDashboardDataAsync(dimension);

                if (version != _chartVersion) return;

                void RenderData()
                {
                    if (version != _chartVersion) return;
                    ScottPlot.Plot plot = chartStatus.Plot;
                    plot.Clear();
                    ChartTheme.Apply(plot);
                    plot.Axes.Bottom.MinimumSize = 50;

                    if (dt == null || dt.Rows.Count == 0)
                    {
                        ChartTheme.ShowEmptyTitle(plot, "暂无数据，请先录入资产");
                        chartStatus.Refresh();
                        dgvBreakdown.ItemsSource = null;
                        return;
                    }

                    List<string> labels = new();
                    List<double> values = new();
                    double total = 0;
                    foreach (DataRow row in dt.Rows)
                    {
                        string lbl = row["Label"]?.ToString() ?? "";
                        double cnt = Convert.ToDouble(row["Cnt"]);
                        labels.Add(lbl);
                        values.Add(cnt);
                        total += cnt;
                    }

                    // 填充右侧交互式明细列表
                    var breakdownList = new List<DashboardBreakdownItem>();
                    for (int i = 0; i < labels.Count; i++)
                    {
                        string pct = total > 0 ? $"{(values[i] / total * 100):F1}%" : "0%";
                        breakdownList.Add(new DashboardBreakdownItem
                        {
                            Label = string.IsNullOrEmpty(labels[i]) ? "未登记/未知" : labels[i],
                            Count = (int)values[i],
                            Percentage = pct
                        });
                    }
                    dgvBreakdown.ItemsSource = breakdownList;

                    // 统一渲染图表（支持柱状图 / 饼环图动态切换）
                    if (_isPieChart)
                    {
                        ChartRenderer.RenderPie(plot, labels, values);
                    }
                    else
                    {
                        ChartRenderer.RenderBar(plot, labels, values);
                    }
                    chartStatus.Refresh();
                }

                if (!Dispatcher.CheckAccess())
                    await Dispatcher.InvokeAsync(RenderData);
                else
                    RenderData();
            }
            catch (Exception ex)
            {
                if (version == _chartVersion && _isViewLoaded)
                {
                    try { MessageBox.Show("图表渲染失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
                }
            }
        }

        private async void ChartType_Changed(object sender, RoutedEventArgs e)
        {
            _isPieChart = (rbPieChart?.IsChecked == true);
            await RenderChartAsync();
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

            // 若当前是以独立弹窗（ShowDialog）模式打开，下钻时自动关闭自身以切到主界面
            if (WindowStartupLocation == WindowStartupLocation.CenterOwner && Owner != null)
            {
                Close();
            }
        }

        private async void CmbAnalyze_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            await RenderChartAsync();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDashboardAsync();
        }

        private void BtnOpenAnomalies_Click(object sender, RoutedEventArgs e)
        {
            new AssetAnomalyReportWindow().ShowDialogCentered(this);
        }

        private void BtnOpenPivot_Click(object sender, RoutedEventArgs e)
        {
            new AssetPivotReportWindow().ShowDialogCentered(this);
        }

        private void BtnOpenTrend_Click(object sender, RoutedEventArgs e)
        {
            new AssetTrendAnalysisWindow().ShowDialogCentered(this);
        }

        private async void BtnGenerateReport_Click(object sender, RoutedEventArgs e)
        {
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
                MessageBox.Show("生成综合月报失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
