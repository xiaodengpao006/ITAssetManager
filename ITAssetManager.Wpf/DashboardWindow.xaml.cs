using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using System.Windows;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 图表分析：按 状态/部门/类型/厂区 维度展示资产分布柱状图，
    /// 图表库采用 ScottPlot 5（稳定、MIT、原生 WPF 控件）。
    /// </summary>
    public partial class DashboardWindow : Window
    {
        private readonly AssetRepository _assetRepository = new AssetRepository();

        // 图表渲染版本号：防止快速切换维度时旧数据覆盖新选择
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
                if (kpi.Rows.Count > 0)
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

                await RenderChartAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("图表数据加载失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task RenderChartAsync()
        {
            int version = ++_chartVersion;
            try
            {
                string dimension = cmbAnalyze.SelectedItem?.ToString() ?? "状态";

                DataTable dt = await _assetRepository.GetDashboardDataAsync(dimension);

                // 切换了维度则丢弃过期结果
                if (version != _chartVersion) return;

                ScottPlot.Plot plot = chartStatus.Plot;
                plot.Clear();
                ChartTheme.Apply(plot); // 暗色/浅色适配主题

                if (dt == null || dt.Rows.Count == 0)
                {
                    ChartTheme.ShowEmptyTitle(plot, "暂无数据，请先录入资产");
                    chartStatus.Refresh();
                    return;
                }

                // 收集数据
                List<string> labels = new List<string>();
                List<double> values = new List<double>();
                foreach (DataRow row in dt.Rows)
                {
                    labels.Add(row["Label"]?.ToString() ?? "");
                    values.Add(Convert.ToDouble(row["Cnt"]));
                }

                // 统一采用直观清晰的高级柱状图
                ChartRenderer.RenderBar(plot, labels, values);

                chartStatus.Refresh();
            }
            catch (Exception ex)
            {
                if (version == _chartVersion && (_isViewLoaded || IsLoaded))
                {
                    MessageBox.Show("图表渲染失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void CmbAnalyze_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            await RenderChartAsync();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDashboardAsync();
        }
    }
}