using System;
using System.IO;
using System.Linq;
using System.Windows.Media;
using ScottPlot;
using SkiaSharp;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 全局中文字体解析器（ScottPlot 5 与 WPF 深度集成）：
    /// 解决在 Windows 纯净系统、精简系统或未预装特定中文字体时，
    /// 现代图表（ScottPlot）与现代化工作台界面出现中文乱码、问号框（豆腐块 □）或布局撕裂的问题。
    /// 
    /// 本解析器实现了两套并行的字体解析与降级链路：
    /// 1. ScottPlot 图表文字：通过 SkiaSharp 与 FileFontResolver，直接从构建自带的阿里巴巴普惠体 3.0 字体文件或系统安装字体中
    ///    解析出首个包含完整中文字符集（含常用汉字与符号）的有效字体，提供给所有 ScottPlot 绘图对象。
    /// 2. WPF 界面控件文字：构建复合 FontFamily，优先回退到系统最高清晰度的 ClearType 字体（Microsoft YaHei UI / Segoe UI），
    ///    同时将自带的阿里巴巴普惠体作为终极保底字体。
    /// </summary>
    public static class CjkFontResolver
    {
        public const string BundledFontFileName = "AlibabaPuHuiTi-3-55-Regular.ttf";
        public const string BundledBoldFontFileName = "AlibabaPuHuiTi-3-85-Bold.ttf";

        /// <summary>内置字体族名（ScottPlot 注册名 = 字体内部族名 = WPF 文件引用“#族名”的 # 名）。</summary>
        public const string BundledFontFamilyName = "Alibaba PuHuiTi 3.0";

        /// <summary>
        /// 回退链（单点维护）：Windows 原生高清晰度 ClearType 字体（Microsoft YaHei UI / Segoe UI）优先，
        /// 随软件内置的阿里巴巴普惠体 3.0 兜底，确保在所有 Windows 平台上获得极限清晰度的像素对齐与字形表现。
        /// </summary>
        public static readonly string[] FallbackChain =
        {
            "Microsoft YaHei UI",
            "Microsoft YaHei",
            "Segoe UI",
            BundledFontFamilyName,
            "Alibaba PuHuiTi 3.0 65 Medium", "Alibaba PuHuiTi 3.0 55 Regular", "Alibaba PuHuiTi", "Alibaba-PuHuiTi", "阿里巴巴普惠体 3.0", "阿里巴巴普惠体",
            "Segoe UI Symbol", "Segoe UI Emoji",
            "PingFang SC",
            "SimSun", "SimHei", "DengXian", "KaiTi", "宋体", "黑体", "NSimSun"
        };

        private static string? _chartFont;
        private static FontFamily? _wpfFamily;

        /// <summary>内置正文字体文件绝对路径（随构建复制到输出目录，ScottPlot 与 WPF 共用同一文件）。</summary>
        public static string BundledFontPath =>
            Path.Combine(AppContext.BaseDirectory, "Fonts", BundledFontFileName);

        /// <summary>内置粗体字体文件绝对路径（随构建复制到输出目录）。</summary>
        public static string BundledBoldFontPath =>
            Path.Combine(AppContext.BaseDirectory, "Fonts", BundledBoldFontFileName);

        /// <summary>内置字体目录绝对路径。</summary>
        public static string BundledFontsDirectory =>
            Path.Combine(AppContext.BaseDirectory, "Fonts");

        static CjkFontResolver()
        {
            // ScottPlot：把内置字体注册为可解析字体（FileFontResolver，不经过系统枚举）
            if (File.Exists(BundledFontPath))
            {
                try
                {
                    ScottPlot.Fonts.AddFontFile(BundledFontFamilyName, BundledFontPath);
                    ScottPlot.Fonts.AddFontFile("Alibaba PuHuiTi 3.0 65 Medium", BundledFontPath);
                    ScottPlot.Fonts.AddFontFile("阿里巴巴普惠体 3.0", BundledFontPath);
                }
                catch { /* 注册失败静默：候选链仍可走系统字体 */ }
            }

            if (File.Exists(BundledBoldFontPath))
            {
                try
                {
                    ScottPlot.Fonts.AddFontFile("Alibaba PuHuiTi 3.0 85 Bold", BundledBoldFontPath);
                }
                catch { }
            }
        }

        /// <summary>
        /// 图表字体名（ScottPlot）：优先解析已注册的“Alibaba PuHuiTi 3.0”，
        /// 由 FileFontResolver 解析，不受系统枚举影响，确保图表无中文字形缺失。
        /// </summary>
        public static string ChartFontName
        {
            get
            {
                if (_chartFont != null) return _chartFont;

                string[] chartCandidates = new[]
                {
                    BundledFontFamilyName,
                    "Alibaba PuHuiTi 3.0 65 Medium",
                    "Alibaba PuHuiTi 3.0 55 Regular",
                    "阿里巴巴普惠体 3.0",
                    "Microsoft YaHei UI",
                    "Microsoft YaHei"
                };

                foreach (string name in chartCandidates)
                {
                    try
                    {
                        bool bundled = string.Equals(name, BundledFontFamilyName, StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(name, "Alibaba PuHuiTi 3.0 65 Medium", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(name, "Alibaba PuHuiTi 3.0 55 Regular", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(name, "阿里巴巴普惠体 3.0", StringComparison.OrdinalIgnoreCase);

                        if (!bundled && !SKFontManager.Default.FontFamilies.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;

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

                _chartFont = "Microsoft YaHei UI";
                return _chartFont;
            }
        }

        /// <summary>
        /// WPF 复合 FontFamily：完整回退链 + 内置阿里巴巴普惠体 3.0 优先解析与兜底。
        /// 内置字体以「文件路径#族名」形式注入，
        /// 即使当前 Windows 系统未安装该字体，WPF 也可直接从软件目录加载渲染，确保跨设备零缺字。
        /// </summary>
        public static FontFamily WpfFontFamily
        {
            get
            {
                if (_wpfFamily != null) return _wpfFamily;

                string chain = string.Join(", ", FallbackChain);
                if (File.Exists(BundledFontPath))
                {
                    string localEntry = BundledFontPath + "#" + BundledFontFamilyName;
                    chain = localEntry + ", " + chain;
                }

                _wpfFamily = new FontFamily(chain);
                return _wpfFamily;
            }
        }
    }
}
