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
        public const string BundledFontFileName = "NotoSansSC-Regular.otf";

        /// <summary>内置字体族名（ScottPlot 注册名 = 字体内部族名 = WPF 文件引用“#族名”的 # 名）。</summary>
        public const string BundledFontFamilyName = "Noto Sans SC";

        /// <summary>
        /// 回退链（单点维护）：
        /// 1. 西文字体：Segoe UI（比例端正、清晰利落、数字与英文字母现代规范）
        /// 2. 中文黑体：Microsoft YaHei UI / Microsoft YaHei（Windows 原生 ClearType 高清黑体，横平竖直、端正典雅）
        /// 3. 保底字体：Noto Sans SC、PingFang SC 等无衬线黑体
        /// </summary>
        public static readonly string[] FallbackChain =
        {
            "Segoe UI",
            "Microsoft YaHei UI",
            "Microsoft YaHei",
            "Noto Sans SC",
            "PingFang SC",
            "HarmonyOS Sans SC",
            "Segoe UI Variable Text",
            "Segoe UI Symbol",
            "Segoe UI Emoji"
        };

        /// <summary>大标题回退链（以红框基准 Microsoft YaHei UI 优先，加粗展示）</summary>
        public static readonly string[] DocumentTitleChain =
        {
            "Microsoft YaHei UI",
            "Microsoft YaHei",
            "Segoe UI",
            "PingFang SC",
            "HarmonyOS Sans SC",
            "Noto Sans SC"
        };

        /// <summary>一级标题回退链</summary>
        public static readonly string[] Heading1Chain =
        {
            "Microsoft YaHei UI",
            "Microsoft YaHei",
            "Segoe UI",
            "PingFang SC",
            "HarmonyOS Sans SC",
            "Noto Sans SC"
        };

        /// <summary>二级标题回退链</summary>
        public static readonly string[] Heading2Chain =
        {
            "Microsoft YaHei UI",
            "Microsoft YaHei",
            "Segoe UI",
            "PingFang SC",
            "HarmonyOS Sans SC",
            "Noto Sans SC"
        };

        /// <summary>标准正文回退链（以红框基准 Microsoft YaHei UI 优先）</summary>
        public static readonly string[] DocumentBodyChain =
        {
            "Microsoft YaHei UI",
            "Microsoft YaHei",
            "Segoe UI",
            "PingFang SC",
            "HarmonyOS Sans SC",
            "Noto Sans SC"
        };

        /// <summary>核心技术字段等宽回退链（Consolas + 微软雅黑 UI）</summary>
        public static readonly string[] MonospaceChain =
        {
            "Consolas",
            "Cascadia Code",
            "Courier New",
            "Microsoft YaHei UI",
            "Microsoft YaHei"
        };

        private static FontFamily? _docTitleFamily;
        private static FontFamily? _heading1Family;
        private static FontFamily? _heading2Family;
        private static FontFamily? _docBodyFamily;
        private static FontFamily? _monoFamily;

        private static FontFamily BuildFontFamilyWithBundledFallback(string[] chain)
        {
            string joined = string.Join(", ", chain);
            if (File.Exists(BundledFontPath))
            {
                joined = joined + ", " + BundledFontPath + "#" + BundledFontFamilyName;
            }
            return new FontFamily(joined);
        }

        public static FontFamily DocumentTitleFontFamily => _docTitleFamily ??= BuildFontFamilyWithBundledFallback(DocumentTitleChain);
        public static FontFamily Heading1FontFamily => _heading1Family ??= BuildFontFamilyWithBundledFallback(Heading1Chain);
        public static FontFamily Heading2FontFamily => _heading2Family ??= BuildFontFamilyWithBundledFallback(Heading2Chain);
        public static FontFamily DocumentBodyFontFamily => _docBodyFamily ??= BuildFontFamilyWithBundledFallback(DocumentBodyChain);
        public static FontFamily MonospaceFontFamily => _monoFamily ??= BuildFontFamilyWithBundledFallback(MonospaceChain);

        private static string? _chartFont;
        private static FontFamily? _wpfFamily;

        /// <summary>内置正文字体文件绝对路径（随构建复制到输出目录，ScottPlot 与 WPF 共用同一文件）。</summary>
        public static string BundledFontPath =>
            Path.Combine(AppContext.BaseDirectory, "Fonts", BundledFontFileName);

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
                }
                catch { /* 注册失败静默：候选链仍可走系统字体 */ }
            }
        }

        /// <summary>
        /// 图表字体名（ScottPlot）：优先解析清晰端正的微软雅黑 / 微软雅黑 UI，
        /// 确保图表无中文字形缺失且字形规整端正。
        /// </summary>
        public static string ChartFontName
        {
            get
            {
                if (_chartFont != null) return _chartFont;

                string[] chartCandidates = new[]
                {
                    "Microsoft YaHei UI",
                    "Microsoft YaHei",
                    BundledFontFamilyName,
                    "PingFang SC",
                    "SimHei"
                };

                foreach (string name in chartCandidates)
                {
                    try
                    {
                        bool bundled = string.Equals(name, BundledFontFamilyName, StringComparison.OrdinalIgnoreCase);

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
        /// WPF 复合 FontFamily：完整回退链（西文 Segoe UI + 中文 Microsoft YaHei UI 黄金组合）
        /// 确保跨设备获得极佳的清晰度、端正的排印布局与零缺字渲染。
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
                    chain = chain + ", " + localEntry;
                }

                _wpfFamily = new FontFamily(chain);
                return _wpfFamily;
            }
        }
    }
}
