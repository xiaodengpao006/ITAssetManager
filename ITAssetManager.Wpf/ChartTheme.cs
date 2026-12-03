using ScottPlot;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// ScottPlot 图表主题：深度联动主题管理器（浅色工程钛银 / 深色黑曜极客）。
    /// 图表面板自适应底色、数据区卡片色、坐标轴与刻度文字跟随高对比度规范。
    /// </summary>
    public static class ChartTheme
    {
        /// <summary>
        /// 图表中文字体：委托 CjkFontResolver（回退链单点维护，图表与 WPF 控件共用同一套候选）。
        /// </summary>
        public static string ChineseFontName => CjkFontResolver.ChartFontName;

        public static ScottPlot.Color FigureBackground => Themes.ThemeManager.CurrentTheme == Themes.AppTheme.CyberDark
            ? ScottPlot.Color.FromHex("#111827")
            : ScottPlot.Color.FromHex("#FFFFFF");

        public static ScottPlot.Color DataBackground => Themes.ThemeManager.CurrentTheme == Themes.AppTheme.CyberDark
            ? ScottPlot.Color.FromHex("#111827")
            : ScottPlot.Color.FromHex("#FFFFFF");

        public static ScottPlot.Color GridLineColor => Themes.ThemeManager.CurrentTheme == Themes.AppTheme.CyberDark
            ? ScottPlot.Color.FromHex("#1E2B42")
            : ScottPlot.Color.FromHex("#EEF2F7");

        public static ScottPlot.Color AxisColor => Themes.ThemeManager.CurrentTheme == Themes.AppTheme.CyberDark
            ? ScottPlot.Color.FromHex("#64748B")
            : ScottPlot.Color.FromHex("#94A3B8");

        public static ScottPlot.Color TextColor => Themes.ThemeManager.CurrentTheme == Themes.AppTheme.CyberDark
            ? ScottPlot.Color.FromHex("#F8FAFC")
            : ScottPlot.Color.FromHex("#0F172A");

        public static ScottPlot.Color ValueLabelColor => Themes.ThemeManager.CurrentTheme == Themes.AppTheme.CyberDark
            ? ScottPlot.Color.FromHex("#CBD5E1")
            : ScottPlot.Color.FromHex("#334155");

        public static ScottPlot.Color LegendBackground => Themes.ThemeManager.CurrentTheme == Themes.AppTheme.CyberDark
            ? ScottPlot.Color.FromHex("#151E30")
            : ScottPlot.Color.FromHex("#FFFFFF");

        public static ScottPlot.Color LegendBorder => Themes.ThemeManager.CurrentTheme == Themes.AppTheme.CyberDark
            ? ScottPlot.Color.FromHex("#24324D")
            : ScottPlot.Color.FromHex("#E5EBF3");

        /// <summary>把主题应用到 Plot 的基础元素（并彻底重置饼图/柱图切换残留的坐标轴、网格、图例、标题与缩放规则）</summary>
        public static void Apply(Plot plot)
        {
            if (plot == null) return;
            plot.FigureBackground.Color = FigureBackground;
            plot.DataBackground.Color = DataBackground;

            // 彻底重置饼图 RenderPie 可能残留的无框/隐藏网格/图例/等比规则/空标题状态
            plot.Title("");
            plot.HideLegend();
            plot.Axes.Rules.Clear();
            plot.Axes.Left.IsVisible = true;
            plot.Axes.Bottom.IsVisible = true;
            plot.Axes.Top.IsVisible = false;
            plot.Axes.Right.IsVisible = false;
            plot.Axes.Left.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic();
            plot.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericAutomatic();
            plot.Axes.Margins(0.05, 0.05, 0.05, 0.15);

            plot.Axes.Color(AxisColor);
            plot.Axes.Left.FrameLineStyle.IsVisible = false;
            plot.Axes.Left.MinorTickStyle.Length = 0;
            plot.Axes.Left.MajorTickStyle.Length = 0;
            plot.Axes.Left.TickLabelStyle.FontName = ChineseFontName;
            plot.Axes.Left.TickLabelStyle.ForeColor = ValueLabelColor;
            plot.Axes.Left.TickLabelStyle.FontSize = 11f;

            plot.Axes.Bottom.MinorTickStyle.Length = 0;
            plot.Axes.Bottom.MajorTickStyle.Length = 0;
            plot.Axes.Bottom.FrameLineStyle.IsVisible = true;
            plot.Axes.Bottom.FrameLineStyle.Color = GridLineColor;
            plot.Axes.Bottom.FrameLineStyle.Width = 1;

            plot.ShowGrid();
            plot.Grid.XAxisStyle.IsVisible = false;
            plot.Grid.YAxisStyle.IsVisible = true;
            plot.Grid.YAxisStyle.MajorLineStyle.Color = GridLineColor;
            plot.Grid.YAxisStyle.MajorLineStyle.Width = 1;
            plot.Grid.YAxisStyle.MajorLineStyle.Pattern = LinePattern.Dashed;
            plot.Grid.YAxisStyle.MinorLineStyle.IsVisible = false;
            plot.Font.Set(ChineseFontName);
        }

        /// <summary>空数据提示标题（自适应主题文字色）</summary>
        public static void ShowEmptyTitle(Plot plot, string text)
        {
            plot.Title(text);
            plot.Axes.Title.Label.ForeColor = TextColor;
        }

        /// <summary>
        /// 图例样式（饼图）：自适应面板 + 边框 + 中文字体。
        /// </summary>
        public static void StyleLegend(Plot plot)
        {
            if (plot == null || plot.Legend == null) return;
            plot.Legend.BackgroundColor = LegendBackground;
            plot.Legend.OutlineColor = LegendBorder;
            plot.Legend.ShadowColor = ScottPlot.Colors.Transparent;
            plot.Legend.FontColor = TextColor;
            plot.Legend.FontName = ChineseFontName;
        }

        // 图表系列配色：与主题令牌精确等值的槽位从 Theme.xaml 读取（主题换肤自动联动），
        // 其余为专用强调色（主题语义色之外的色相扩展），主题无对应令牌。
        private static readonly (string? Token, string Hex)[] Series =
        {
            ("ColorPrimary",          "#2563EB"),
            ("ColorSemanticSuccess",  "#059669"),
            ("ColorSemanticIdle",     "#0284C7"),
            ("ColorSemanticWarning",  "#D97706"),
            (null,                    "#7C3AED"), // 靛紫（强调）
            ("ColorSemanticDanger",   "#DC2626"),
            (null,                    "#0D9488"), // 青绿（强调）
            (null,                    "#E11D48"), // 玫瑰（强调）
            (null,                    "#65A30D"), // 黄绿（强调）
            (null,                    "#EA580C"), // 活力橙（强调）
            (null,                    "#64748B"), // 板岩灰（强调）
            (null,                    "#0891B2"), // 深青（强调）
        };

        /// <summary>
        /// 图表系列配色（12 色循环）：带主题令牌的槽位跟随主题，其余用固定强调色。
        /// </summary>
        public static ScottPlot.Color Palette(int index)
        {
            var (token, hex) = Series[index % Series.Length];
            if (token != null && System.Windows.Application.Current != null &&
                System.Windows.Application.Current.TryFindResource(token) is System.Windows.Media.Color c)
            {
                return ScottPlot.Color.FromHex($"#{c.R:X2}{c.G:X2}{c.B:X2}");
            }
            return ScottPlot.Color.FromHex(hex);
        }
    }
}
