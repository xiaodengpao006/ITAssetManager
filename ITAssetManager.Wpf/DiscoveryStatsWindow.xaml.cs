using System.Collections.Generic;
using System.Linq;
using System.Windows;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 采集结果统计：基于本次采集的内存结果，按 硬盘类型/显示器品牌/设备类型/操作系统/电池健康
    /// 维度画饼图或柱状图（ScottPlot 5）。统计口径与导出报告一致（只统计采集成功的主机）。
    /// </summary>
    public partial class DiscoveryStatsWindow : Window
    {
        private readonly IReadOnlyList<MachineDiscoveryResult> _results;

        public DiscoveryStatsWindow(IReadOnlyList<MachineDiscoveryResult> results)
        {
            InitializeComponent();
            _results = results ?? new List<MachineDiscoveryResult>();

            cmbDimension.ItemsSource = new[] { "硬盘类型", "显示器品牌", "设备类型", "操作系统", "电池健康", "失败原因" }.ToList();
            cmbChartType.ItemsSource = new[] { "饼图", "柱状图" };

            // 先挂载事件再设选中项：避免 SelectedIndex 赋值时过早触发渲染，
            // 否则异步渲染在窗口首帧前添加 plottable，触发 ScottPlot 轴空引用崩溃
            cmbDimension.SelectionChanged += CmbDimension_SelectionChanged;
            cmbChartType.SelectionChanged += CmbChartType_SelectionChanged;
            cmbDimension.SelectedIndex = 0;
            cmbChartType.SelectedIndex = 0;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            RenderChart();
        }

        private void RenderChart()
        {
            List<DiscoveryStats.Entry> entries = SelectedEntries();
            string chartType = cmbChartType.SelectedItem?.ToString() ?? "饼图";

            string dimension = cmbDimension.SelectedItem?.ToString() ?? "硬盘类型";
            lblHint.Text = dimension == "失败原因"
                ? $"共统计 {_results.Count(x => !x.Success)} 台采集失败主机"
                : $"共统计 {_results.Count(x => x.Success)} 台采集成功主机";

            ScottPlot.Plot plot = chartStats.Plot;
            plot.Clear();
            ChartTheme.Apply(plot); // 暗色主题（背景/坐标轴/刻度文字）

            if (entries.Count == 0)
            {
                // 采集成功但该维度无数据（如全台式机队伍看电池健康）时同样适用
                ChartTheme.ShowEmptyTitle(plot, "该维度暂无数据");
                chartStats.Refresh();
                return;
            }

            List<string> labels = entries.Select(e => e.Label).ToList();
            List<double> values = entries.Select(e => (double)e.Count).ToList();

            if (chartType == "饼图")
            {
                ChartRenderer.RenderPie(plot, labels, values);
            }
            else
            {
                ChartRenderer.RenderBar(plot, labels, values);
            }

            chartStats.Refresh();
        }

        private List<DiscoveryStats.Entry> SelectedEntries()
        {
            string dimension = cmbDimension.SelectedItem?.ToString() ?? "硬盘类型";
            return dimension switch
            {
                "显示器品牌" => DiscoveryStats.ByMonitorBrand(_results),
                "设备类型" => DiscoveryStats.ByDeviceType(_results),
                "操作系统" => DiscoveryStats.ByOsFamily(_results),
                "电池健康" => DiscoveryStats.ByBatteryHealth(_results),
                "失败原因" => DiscoveryStats.ByFailureCategory(_results),
                _ => DiscoveryStats.ByDiskType(_results)
            };
        }

        private void CmbDimension_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            RenderChart();
        }

        private void CmbChartType_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            RenderChart();
        }
    }
}
