using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
    /// 图表分析与数据探索大盘：支持双向联动下钻过滤主台账、异常排查、交叉透视与趋势分析
    /// </summary>
    public partial class DashboardWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();

        private int _chartVersion;
        private bool _isViewLoaded = false;

        private static readonly string[] Dimensions = { "状态", "部门", "类型", "厂区" };

        public DashboardWindow()
        {
            InitializeComponent();

            if (Content is FrameworkElement root)
            {
                root.Loaded += (_, _) => _isViewLoaded = true;
            }

            cmbAnalyze.ItemsSource = Dimensions;
            cmbAnalyze.SelectionChanged += CmbAnalyze_SelectionChanged;
            cmbAnalyze.SelectedIndex = 0;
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
                DataTable kpi = await _assetRepository.GetKpiStatisticsAsync();
                void ApplyKpi()
                {
                    if (kpi != null && kpi.Rows.Count > 0)
                    {
                        DataRow row = kpi.Rows[0];
                        lblTotal.Text = $"{row["Total"]} 台";
                        lblInUse.Text = $"{row["InUseCount"]} 台";
                        lblInStock.Text = $"{row["InStockCount"]} 台";
                        lblSpare.Text = $"{row["SpareCount"]} 台";
                        lblInRepair.Text = $"{row["InRepairCount"]} 台";
                        lblBorrowed.Text = $"{row["BorrowedCount"]} 台";
                        lblRetired.Text = $"{row["RetiredCount"]} 台";
                    }
                }

                if (!Dispatcher.CheckAccess())
                    await Dispatcher.InvokeAsync(ApplyKpi);
                else
                    ApplyKpi();

                await RenderChartAsync();
            }
            catch (Exception ex)
            {
                if (_isViewLoaded)
                {
                    try { MessageBox.Show("图表数据加载失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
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

                    // 统一渲染直观柱状图
                    ChartRenderer.RenderBar(plot, labels, values);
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

        private void KpiCard_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border border && border.Tag is string statusTag)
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
