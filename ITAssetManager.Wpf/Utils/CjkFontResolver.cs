using System;
using System.IO;
using System.Linq;
using System.Windows.Media;
using ScottPlot;
using SkiaSharp;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 全应用中文字体解析的唯一入口（回退链单点维护）：
    /// 图表（ScottPlot / SkiaSharp）与 WPF 控件共用同一条候选链，杜绝两套字体配置漂移。
    ///
    /// 背景：SkiaSharp 不做系统字体回退（不同于 WPF 的字体链接），且 ScottPlot 5.1.59 的解析门槛
    /// 是 SKFontManager.FontFamilies 枚举——本机实测该枚举漏掉 Microsoft YaHei / SimSun 等 TTC 中文字体
    /// （只枚举出 Microsoft YaHei UI），导致图表中文静默回退到无中文字形的默认字体出方框。
    /// 因此内置 Noto Sans SC（SIL OFL 许可，随应用分发）作为两条路径的最终兜底：
    ///   - ScottPlot：AddFontFile 注册 → FileFontResolver（纯文件解析，完全绕过系统枚举）
    ///   - WPF：以「字体文件路径#族名」形式（如 C:\app\Fonts\NotoSansSC-Regular.otf#Noto Sans SC）
    ///     参与复合 FontFamily 回退链殿后（WPF 必须带 #族名 后缀才能按文件解析）
    /// </summary>
    public static class CjkFontResolver
    {
        /// <summary>内置字体文件名（随构建复制到输出目录，供 ScottPlot 文件解析）。</summary>
        public const string BundledFontFileName = "NotoSansSC-Regular.otf";

        /// <summary>内置字体族名（ScottPlot 注册名 = 字体内部族名 = WPF 文件引用“#族名”的 # 名）。</summary>
        public const string BundledFontFamilyName = "Noto Sans SC";

        /// <summary>
        /// 回退链（单点维护）：西文 → 符号/Emoji → 中文字体 → 内置兜底。
        /// WPF 复合 FontFamily 按字符沿链回退；ScottPlot 取其「中文字体段」逐个解析首个可用者。
        /// </summary>
        public static readonly string[] FallbackChain =
        {
            "Segoe UI", "Segoe UI Symbol", "Segoe UI Emoji",
            "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC",
            "SimSun", "SimHei", "DengXian", "KaiTi", "宋体", "黑体", "NSimSun",
            BundledFontFamilyName
        };

        private static string? _chartFont;
        private static FontFamily? _wpfFamily;

        /// <summary>内置字体文件绝对路径（随构建复制到输出目录，ScottPlot 与 WPF 共用同一文件）。</summary>
        public static string BundledFontPath =>
            Path.Combine(AppContext.BaseDirectory, "Fonts", BundledFontFileName);

        static CjkFontResolver()
        {
            // ScottPlot：把内置字体注册为可解析字体（FileFontResolver，不经过系统枚举）
            if (File.Exists(BundledFontPath))
            {
                try { ScottPlot.Fonts.AddFontFile(BundledFontFamilyName, BundledFontPath); }
                catch { /* 注册失败静默：候选链仍可走系统字体 */ }
            }
        }

        /// <summary>
        /// 图表字体名（ScottPlot）：候选链中首个「ScottPlot 实际能解析且含中文字形」的字体。
        /// 系统候选必须先过 FontFamilies 枚举门槛（ScottPlot 5.1.59 的真实解析路径，不是 MatchFamily——
        /// 两者结果可能不一致，本机实测枚举漏掉 Microsoft YaHei / SimSun 等）；“Noto Sans SC” 由
        /// FileFontResolver 解析，不受系统枚举影响，必可命中。结果缓存；全部失败回退 Microsoft YaHei UI。
        /// </summary>
        public static string ChartFontName
        {
            get
            {
                if (_chartFont != null) return _chartFont;

                foreach (string name in FallbackChain)
                {
                    if (IsLatinOrSymbolFont(name)) continue; // 图表只需要中文字体段
                    try
                    {
                        bool bundled = string.Equals(name, BundledFontFamilyName, StringComparison.OrdinalIgnoreCase);
                        if (!bundled && !SKFontManager.Default.FontFamilies.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;

                        // 注意：ScottPlot.Fonts.GetTypeface 返回的 typeface 是全局缓存的共享实例
                        // （Fonts.TypefaceCache），绝不能 dispose——否则后续渲染命中缓存实例会因“已释放”
                        // 而异常/花屏。只释放我们自建的 SKFont。
                        SKTypeface typeface = ScottPlot.Fonts.GetTypeface(
                            name, FontWeight.Normal, FontSlant.Upright, FontSpacing.Normal);
                        using (SKFont font = new SKFont(typeface))
                        {
                            ushort[] glyphs = font.GetGlyphs("中文测试");
                            if (glyphs.Length == 4 && glyphs.All(g => g != 0))
                            {
                                _chartFont = name;
                                return _chartFont;
                            }
                        }
                    }
                    catch
                    {
                        // 单个候选失败继续下一个
                    }
                }

                _chartFont = "Microsoft YaHei UI"; // 兜底：全部失败也保持可渲染行为，不抛异常
                return _chartFont;
            }
        }

        /// <summary>
        /// WPF 复合 FontFamily：完整回退链 + 内置 Noto Sans SC 兜底。
        /// 内置字体以「文件路径#族名」形式殿后（WPF 按文件解析必须带 #族名，已实测），
        /// 任何机器——哪怕未装任何中文字体——都能渲染中文；文件缺失时省略该项（仍走系统字体）。
        /// 结果缓存。
        /// </summary>
        public static FontFamily WpfFontFamily
        {
            get
            {
                if (_wpfFamily != null) return _wpfFamily;

                string? bundledRef = File.Exists(BundledFontPath)
                    ? $"{BundledFontPath}#{BundledFontFamilyName}"
                    : null;

                string composite = string.Join(", ", FallbackChain.Select(n =>
                    string.Equals(n, BundledFontFamilyName, StringComparison.OrdinalIgnoreCase)
                        ? (bundledRef ?? n) // 文件缺失时保留族名（若系统恰好装了 Noto 也能命中）
                        : n));

                _wpfFamily = new FontFamily(composite);
                return _wpfFamily;
            }
        }

        private static bool IsLatinOrSymbolFont(string name) =>
            name.Equals("Segoe UI", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Segoe UI Symbol", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Segoe UI Emoji", StringComparison.OrdinalIgnoreCase);
    }
}
