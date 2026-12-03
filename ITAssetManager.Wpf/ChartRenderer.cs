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
            if (plot == null || labels == null || values == null) return;
            int count = Math.Min(labels.Count, values.Count);
            if (count == 0) return;

            double total = 0;
            for (int i = 0; i < count; i++)
            {
                if (values[i] > 0) total += values[i];
            }
            if (total <= 0)
            {
                plot.Axes.Frameless();
                plot.HideGrid();
                ChartTheme.ShowEmptyTitle(plot, "暂无有效统计数据");
                return;
            }

            List<PieSlice> slices = new List<PieSlice>(count);
            for (int i = 0; i < count; i++)
            {
                if (values[i] <= 0) continue;
                // 切片标签 = 类别 + 占比（如 “在用 45%”）；图例保持不变（类别 (数量)）
                string pct = (values[i] / total * 100).ToString("0.#");
                slices.Add(new PieSlice
                {
                    Value = values[i],
                    Label = labels[i] + " " + pct + "%",
                    LegendText = $"{labels[i]} ({values[i]:0})",
                    FillColor = Palette(i),
                    // 饼图标签持有独立字体对象，不继承 plot.Font，必须显式指定中文字体，否则中文显示为方框
                    LabelFontName = ChartTheme.ChineseFontName,
                    LabelFontColor = ChartTheme.ValueLabelColor
                });
            }
            if (slices.Count == 0)
            {
                plot.Axes.Frameless();
                plot.HideGrid();
                ChartTheme.ShowEmptyTitle(plot, "暂无有效统计数据");
                return;
            }

            var pie = plot.Add.Pie(slices);
            // ScottPlot 5.1.59 的 Add.Pie 未给 plottable 分配轴，RegenerateTicks 遇 null 轴会崩溃
            pie.Axes.XAxis = plot.Axes.Bottom;
            pie.Axes.YAxis = plot.Axes.Left;
            pie.LineWidth = 1.5f;
            pie.LineColor = ChartTheme.DataBackground;
            pie.DonutFraction = 0.42;
            // 放大饼图：外缘留白 0.2 → 0.05，并去掉默认轴边距（默认 0.1/边，合计吃掉约 20% 面积）
            pie.Padding = 0.05;
            pie.SliceLabelDistance = 1.08; // 标签贴近饼身，右上角让位给图例
            plot.Axes.Margins(0, 0, 0, 0);
            plot.Axes.AutoScale();
            // 等比缩放由 Pie 的 SquareZoomOut 轴规则保证：饼图保持正圆并填满数据区短边，
            // 窗口拉伸时随最小维度等比放大；图例固定右上角，宽版卡片下位于饼图右侧空档，互不遮挡
            plot.ShowLegend(Alignment.UpperRight);
            ChartTheme.StyleLegend(plot);
            plot.Axes.Frameless();
            plot.HideGrid();
        }

        public static void RenderBar(Plot plot, List<string> labels, List<double> values)
        {
            if (labels == null || values == null || labels.Count == 0) return;

            // 1. 显式创建现代无黑边柱体 Bar 对象（Stripe / Apple Charts 风格）
            List<Bar> bars = new();
            double maxValue = 0;
            for (int i = 0; i < values.Count; i++)
            {
                double val = values[i];
                if (val > maxValue) maxValue = val;
                bars.Add(new Bar
                {
                    Position = i,
                    Value = val,
                    Size = 0.52,
                    FillColor = Palette(i),
                    LineWidth = 0,
                    Label = val > 0 ? val.ToString("0") : ""
                });
            }

            var barPlot = plot.Add.Bars(bars);
            barPlot.Axes.XAxis = plot.Axes.Bottom;
            barPlot.Axes.YAxis = plot.Axes.Left;

            // 柱顶数值标签字体与颜色
            barPlot.ValueLabelStyle.FontName = ChartTheme.ChineseFontName;
            barPlot.ValueLabelStyle.ForeColor = ChartTheme.TextColor;
            barPlot.ValueLabelStyle.FontSize = 12;
            barPlot.ValueLabelStyle.Bold = true;

            // 2. X 轴刻度标签（严格对齐 Position = i）
            List<Tick> ticks = new();
            for (int i = 0; i < labels.Count; i++)
            {
                ticks.Add(new Tick(i, labels[i]));
            }
            plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericManual(ticks.ToArray());
            plot.Axes.Bottom.TickLabelStyle.FontName = ChartTheme.ChineseFontName;
            plot.Axes.Bottom.TickLabelStyle.ForeColor = ChartTheme.ValueLabelColor;
            plot.Axes.Bottom.TickLabelStyle.FontSize = 11.5f;
            plot.Axes.Bottom.MajorTickStyle.Length = 0;
            plot.Axes.Bottom.MinorTickStyle.Length = 0;

            // 若标签数量较多或文本较长，轻微倾斜避免字体重叠
            if (labels.Count > 5 || labels.Any(l => l.Length > 6))
            {
                plot.Axes.Bottom.TickLabelStyle.Rotation = -18;
                plot.Axes.Bottom.TickLabelStyle.Alignment = Alignment.MiddleRight;
            }
            else
            {
                plot.Axes.Bottom.TickLabelStyle.Rotation = 0;
                plot.Axes.Bottom.TickLabelStyle.Alignment = Alignment.UpperCenter;
            }

            // 3. 显式锁定可视边界并保留优雅的水平虚线网格（无顶/右黑框）
            plot.Axes.SetLimitsX(-0.55, labels.Count - 0.45);
            plot.Axes.SetLimitsY(0, maxValue > 0 ? maxValue * 1.18 : 10);
            plot.Grid.XAxisStyle.IsVisible = false;
            plot.Grid.YAxisStyle.IsVisible = true;
        }

        /// <summary>图表配色（统一走 ChartTheme.Palette：语义色联动主题令牌）</summary>
        private static ScottPlot.Color Palette(int index) => ChartTheme.Palette(index);
    }
}
