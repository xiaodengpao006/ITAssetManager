using System.Collections.Generic;
using System.Linq;
using ScottPlot;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// ScottPlot 图表渲染（饼图/柱状图）：DashboardWindow 与 DiscoveryStatsWindow 共用，
    /// 消除两处逐字重复的渲染代码；配色统一走 ChartTheme.Palette。
    /// </summary>
    public static class ChartRenderer
    {
        public static void RenderPie(Plot plot, List<string> labels, List<double> values)
        {
            double total = values.Sum();

            List<PieSlice> slices = new List<PieSlice>();
            for (int i = 0; i < values.Count; i++)
            {
                // 切片标签 = 类别 + 占比（如 “在用 45%”）；图例保持不变（类别 (数量)）
                string pct = (values[i] / total * 100).ToString("0.#");
                slices.Add(new PieSlice
                {
                    Value = values[i],
                    Label = labels[i] + " " + pct + "%",
                    LegendText = $"{labels[i]} ({values[i]})",
                    FillColor = Palette(i),
                    // 饼图标签持有独立字体对象，不继承 plot.Font，必须显式指定中文字体，否则中文显示为方框
                    LabelFontName = ChartTheme.ChineseFontName,
                    LabelFontColor = ChartTheme.ValueLabelColor
                });
            }

            var pie = plot.Add.Pie(slices);
            // ScottPlot 5.1.59 的 Add.Pie 未给 plottable 分配轴，RegenerateTicks 遇 null 轴会崩溃
            pie.Axes.XAxis = plot.Axes.Bottom;
            pie.Axes.YAxis = plot.Axes.Left;
            // 放大饼图：外缘留白 0.2 → 0.05，并去掉默认轴边距（默认 0.1/边，合计吃掉约 20% 面积）
            pie.Padding = 0.05;
            pie.SliceLabelDistance = 1.05; // 标签贴近饼身，右上角让位给图例
            plot.Axes.Margins(0, 0, 0, 0);
            // 等比缩放由 Pie 的 SquareZoomOut 轴规则保证：饼图保持正圆并填满数据区短边，
            // 窗口拉伸时随最小维度等比放大；图例固定右上角，宽版卡片下位于饼图右侧空档，互不遮挡
            plot.ShowLegend(Alignment.UpperRight);
            ChartTheme.StyleLegend(plot);
            plot.Axes.Frameless();
            plot.HideGrid();
        }

        public static void RenderBar(Plot plot, List<string> labels, List<double> values)
        {
            var barPlot = plot.Add.Bars(values.ToArray());
            // ScottPlot 5.1.59 的 Add.Bars 未给 plottable 分配轴，RegenerateTicks 遇 null 轴会崩溃
            barPlot.Axes.XAxis = plot.Axes.Bottom;
            barPlot.Axes.YAxis = plot.Axes.Left;
            for (int i = 0; i < barPlot.Bars.Count; i++)
            {
                barPlot.Bars[i].FillColor = Palette(i);
                barPlot.Bars[i].Label = values[i].ToString("0");
            }

            // 柱顶数值标签同样持有独立字体对象，需显式指定中文字体（虽然数值是数字，但保持口径一致）
            barPlot.ValueLabelStyle.FontName = ChartTheme.ChineseFontName;

            // X 轴刻度标签
            List<Tick> ticks = new List<Tick>();
            for (int i = 0; i < labels.Count; i++)
            {
                ticks.Add(new Tick(i + 1, labels[i]));
            }
            plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericManual(ticks.ToArray());
            plot.Axes.Bottom.MajorTickStyle.Length = 0;
            barPlot.ValueLabelStyle.ForeColor = ChartTheme.ValueLabelColor;
            plot.HideGrid();
            plot.Axes.Margins(bottom: 0, top: 0.15);
        }

        /// <summary>图表配色（统一走 ChartTheme.Palette：语义色联动主题令牌）</summary>
        private static ScottPlot.Color Palette(int index) => ChartTheme.Palette(index);
    }
}
