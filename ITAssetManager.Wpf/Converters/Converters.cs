using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ITAssetManager;

namespace ITAssetManager.Wpf.Converters
{
    /// <summary>bool → Visibility：true 显示，false 折叠（MVVM 显隐控制的标准做法）</summary>
    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is true ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => value is Visibility.Visible;
    }

    /// <summary>bool → Visibility 取反：true 折叠，false 显示（用于"命令执行中禁用按钮"）</summary>
    public class InverseBoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is true ? Visibility.Collapsed : Visibility.Visible;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => value is not Visibility.Visible;
    }

    /// <summary>bool 取反：true→false，false→true（用于 IsEnabled 等 bool 属性）</summary>
    public class InverseBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is not true;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => value is not true;
    }

    /// <summary>集合 Count → Visibility：Count == 0 显示（用于空状态提示）</summary>
    public class CountToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is int count && count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>
    /// 主界面「名称」列：资产名称（网络设备专用字段）为空时回退显示主机名，
    /// 避免普通电脑资产该列大面积留白。绑定值应为 Asset 对象本身。
    /// </summary>
    public class AssetNameFallbackConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not Asset asset) return string.Empty;
            return string.IsNullOrWhiteSpace(asset.AssetName) ? asset.HostName : asset.AssetName;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>从应用资源（主题令牌）解析画刷，缺失时回退共享冻结灰，零重复分配。</summary>
    internal static class ThemeBrush
    {
        private static readonly SolidColorBrush FallbackBrush = CreateFrozen(0x7A, 0x70, 0x85);

        public static SolidColorBrush CreateFrozen(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        public static Brush Resolve(string key) =>
            Application.Current?.TryFindResource(key) as Brush ?? FallbackBrush;
    }

    /// <summary>
    /// 台账比对文本 → 前景色（采集比对列）。
    /// 与台账一致 = 绿；配置变化 = 琥珀；新资产 = 冰蓝；比对失败 = 珊瑚红；其余 = 灰。
    /// </summary>
    public class DiscoveryCompareBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string v = value?.ToString() ?? "";
            if (v.Contains("一致")) return ThemeBrush.Resolve("BrushStatusInUseFg");
            if (v.StartsWith("配置变化")) return ThemeBrush.Resolve("BrushStatusRepairFg");
            if (v.Contains("新资产")) return ThemeBrush.Resolve("BrushSemanticSpare");
            if (v.Contains("失败")) return ThemeBrush.Resolve("BrushFailureAccessFg");
            return ThemeBrush.Resolve("BrushTextMedium");
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>台账比对文本 → 前置小图标（采集比对列，轻量提示而非整行着色）。</summary>
    public class DiscoveryCompareIconConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string v = value?.ToString() ?? "";
            string key = v.Contains("一致") ? "IconCheckCircle"
                : v.StartsWith("配置变化") ? "IconAlert"
                : v.Contains("新资产") ? "IconPlusCircle"
                : v.Contains("失败") ? "IconXCircle"
                : "IconCircle";
            return Application.Current?.TryFindResource(key) ?? Geometry.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>字符串空值 → Visibility：为空或仅空白时返回 Visible（用于搜索框水印占位），否则 Collapsed。</summary>
    public class StringNullOrEmptyToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => string.IsNullOrWhiteSpace(value as string) ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>字符串非空且非纯空白时返回 Visible，否则 Collapsed</summary>
    public class StringNotNullOrEmptyToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => !string.IsNullOrWhiteSpace(value as string) ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>字符串非空且不是 "-" 时返回 Visible，否则 Collapsed（用于离线时长等警示条显隐）</summary>
    public class StringNotDashToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string? text = value as string;
            return (!string.IsNullOrWhiteSpace(text) && text != "-") ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>软件安全风险与校验等级 → 双主题自适应半透明冻结背景画刷（浅色/深色均清晰可读）</summary>
    public class RiskLevelBackgroundConverter : IValueConverter
    {
        private static readonly Brush HighBg = CreateAlphaFrozen(0x22, 0xEF, 0x44, 0x44);
        private static readonly Brush MedBg = CreateAlphaFrozen(0x22, 0xF5, 0x9E, 0x0B);
        private static readonly Brush InfoBg = CreateAlphaFrozen(0x22, 0x3B, 0x82, 0xF6);
        private static readonly Brush DefaultBg = CreateAlphaFrozen(0x1E, 0x64, 0x74, 0x8B);

        private static Brush CreateAlphaFrozen(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string level = value?.ToString() ?? "";
            if (level.Contains("高危") || level.Contains("阻断") || level.Contains("严重")) return HighBg;
            if (level.Contains("中危") || level.Contains("警告")) return MedBg;
            if (level.Contains("提示") || level.Contains("低危")) return InfoBg;
            return DefaultBg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>软件安全风险与校验等级 → 冻结文字前景画刷</summary>
    public class RiskLevelForegroundConverter : IValueConverter
    {
        private static readonly Brush HighFg = ThemeBrush.CreateFrozen(0xEF, 0x44, 0x44);
        private static readonly Brush MedFg = ThemeBrush.CreateFrozen(0xD9, 0x77, 0x06);
        private static readonly Brush InfoFg = ThemeBrush.CreateFrozen(0x02, 0x84, 0xC7);
        private static readonly Brush DefaultFg = ThemeBrush.CreateFrozen(0x64, 0x74, 0x8B);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string level = value?.ToString() ?? "";
            if (level.Contains("高危") || level.Contains("阻断") || level.Contains("严重")) return HighFg;
            if (level.Contains("中危") || level.Contains("警告")) return MedFg;
            if (level.Contains("提示") || level.Contains("低危")) return InfoFg;
            return DefaultFg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>正版商用授权合规状态 → 冻结背景画刷</summary>
    public class LicenseStatusBackgroundConverter : IValueConverter
    {
        private static readonly Brush OverBg = ThemeBrush.CreateFrozen(0xFE, 0xE2, 0xE2);
        private static readonly Brush FullBg = ThemeBrush.CreateFrozen(0xDC, 0xFC, 0xE7);
        private static readonly Brush IdleBg = ThemeBrush.CreateFrozen(0xFE, 0xF3, 0xC7);
        private static readonly Brush NormalBg = ThemeBrush.CreateFrozen(0xE0, 0xF2, 0xFE);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string s = value?.ToString() ?? "";
            if (s.Contains("超配")) return OverBg;
            if (s.Contains("满额") || s.Contains("达标")) return FullBg;
            if (s.Contains("闲置") || s.Contains("富余")) return IdleBg;
            return NormalBg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>正版商用授权合规状态 → 冻结前景文字画刷</summary>
    public class LicenseStatusForegroundConverter : IValueConverter
    {
        private static readonly Brush OverFg = ThemeBrush.CreateFrozen(0xDC, 0x26, 0x26);
        private static readonly Brush FullFg = ThemeBrush.CreateFrozen(0x16, 0x65, 0x34);
        private static readonly Brush IdleFg = ThemeBrush.CreateFrozen(0xD9, 0x77, 0x06);
        private static readonly Brush NormalFg = ThemeBrush.CreateFrozen(0x02, 0x84, 0xC7);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string s = value?.ToString() ?? "";
            if (s.Contains("超配")) return OverFg;
            if (s.Contains("满额") || s.Contains("达标")) return FullFg;
            if (s.Contains("闲置") || s.Contains("富余")) return IdleFg;
            return NormalFg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>字符串匹配比较 → Visibility（用于 SPA 视图切换，相等时显示）</summary>
    public class StringMatchToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string? strVal = value?.ToString();
            string? strParam = parameter?.ToString();
            return string.Equals(strVal, strParam, StringComparison.OrdinalIgnoreCase)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>字符串不匹配比较 → Visibility（用于 SPA 视图切换，不相等时显示）</summary>
    public class StringNotMatchToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string? strVal = value?.ToString();
            string? strParam = parameter?.ToString();
            return !string.Equals(strVal, strParam, StringComparison.OrdinalIgnoreCase)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>资源键字符串 → Geometry（用于动态标头业务图标解析）</summary>
    public class ResourceKeyToGeometryConverter : IValueConverter
    {
        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string key && !string.IsNullOrEmpty(key))
            {
                if (Application.Current?.TryFindResource(key) is Geometry geom)
                    return geom;
            }
            return null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }

    /// <summary>十六进制颜色字符串（如 #0EA5E9）→ 缓存冻结 SolidColorBrush（零重复分配，线程安全）</summary>
    public class HexToBrushConverter : IValueConverter
    {
        private static readonly ConcurrentDictionary<string, SolidColorBrush> s_cache = new(StringComparer.OrdinalIgnoreCase);

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string hex && !string.IsNullOrWhiteSpace(hex))
            {
                string key = hex.Trim();
                if (s_cache.TryGetValue(key, out var cached)) return cached;

                try
                {
                    if (ColorConverter.ConvertFromString(key) is Color color)
                    {
                        var brush = new SolidColorBrush(color);
                        brush.Freeze();
                        if (s_cache.Count < 256) s_cache.TryAdd(key, brush);
                        return brush;
                    }
                }
                catch
                {
                    // 格式异常时回退
                }
            }
            return Brushes.SlateGray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
