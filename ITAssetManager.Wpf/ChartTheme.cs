using ScottPlot;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// ScottPlot 图表浅色主题：与全局「清新可爱」配色保持一致。
    /// 图表面板=窗口底、数据区=卡片白、坐标轴/文字用梅子灰，浅底上保持可读。
    /// </summary>
    public static class ChartTheme
    {
        /// <summary>
        /// 图表中文字体：委托 CjkFontResolver（回退链单点维护，图表与 WPF 控件共用同一套候选）。
        /// SkiaSharp 不做系统字体回退、ScottPlot 5.1.59 的解析门槛是 FontFamilies 枚举（会漏掉
        /// Microsoft YaHei 等 TTC 字体）——解析细节见 CjkFontResolver.ChartFontName。
        /// </summary>
        public static string ChineseFontName => CjkFontResolver.ChartFontName;

        // 与主题令牌保持一致：窗口底 #F8F5FC / 卡片表面 #FFFFFF / 文字层级 #7A7085·#3B3242
        public static readonly ScottPlot.Color FigureBackground = ScottPlot.Color.FromHex("#F8F5FC");
        public static readonly ScottPlot.Color DataBackground = ScottPlot.Color.FromHex("#FFFFFF");
        public static readonly ScottPlot.Color AxisColor = ScottPlot.Color.FromHex("#7A7085");
        public static readonly ScottPlot.Color TextColor = ScottPlot.Color.FromHex("#3B3242");
        public static readonly ScottPlot.Color ValueLabelColor = ScottPlot.Color.FromHex("#7A7085");
        // 图例面板：白色底 + 淡紫边框，浅色主题下保持整洁
        public static readonly ScottPlot.Color LegendBackground = ScottPlot.Color.FromHex("#FFFFFF");
        public static readonly ScottPlot.Color LegendBorder = ScottPlot.Color.FromHex("#D9C9E8");

        /// <summary>把浅色主题应用到 Plot 的基础元素（背景/坐标轴/刻度文字），并设置中文字体</summary>
        public static void Apply(Plot plot)
        {
            if (plot == null) return;
            plot.FigureBackground.Color = FigureBackground;
            plot.DataBackground.Color = DataBackground;
            plot.Axes.Color(AxisColor); // 坐标轴框线/刻度/刻度文字一并上色
            plot.Font.Set(ChineseFontName); // 中文字体，避免图表文字显示为方框
        }

        /// <summary>空数据提示标题（浅色主题深色文字）</summary>
        public static void ShowEmptyTitle(Plot plot, string text)
        {
            plot.Title(text);
            plot.Axes.Title.Label.ForeColor = TextColor;
        }

        /// <summary>
        /// 图例样式（饼图）：白色面板 + 梅子色文字 + 中文字体。
        /// ScottPlot 图例默认是白底且不继承 plot.Font 的中文字体，
        /// 不显式覆盖会出现「白底 + 浅灰文字几乎不可读 + 中文方框」三个问题。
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
            ("ColorPrimary",          "#10B981"),
            ("ColorPrimaryHover",     "#34D399"),
            ("ColorSemanticIdle",     "#3B82F6"),
            ("ColorSemanticWarning",  "#F59E0B"),
            (null,                    "#8B5CF6"), // 紫（强调）
            ("ColorSemanticDanger",   "#EF4444"),
            (null,                    "#06B6D4"), // 青（强调）
            (null,                    "#EC4899"), // 粉（强调）
            (null,                    "#84CC16"), // 黄绿（强调）
            (null,                    "#F97316"), // 橙（强调）
            (null,                    "#64748B"), // 灰（强调）
            (null,                    "#14B8A6"), // 蓝绿（强调）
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
