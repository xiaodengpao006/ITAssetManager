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



    /// <summary>从应用资源（主题令牌）解析画刷，缺失时回退中性灰，避免转换器硬编码颜色。</summary>

    internal static class ThemeBrush

    {

        public static Brush Resolve(string key) =>

            Application.Current?.TryFindResource(key) as Brush

            ?? new SolidColorBrush(Color.FromRgb(0x7A, 0x70, 0x85)); // 回退：梅子灰（浅色主题文字中层级）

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



    /// <summary>

    /// 台账比对文本 → 前置小图标（采集比对列，轻量提示而非整行着色）。

    /// </summary>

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

            return Application.Current.TryFindResource(key) ?? System.Windows.Media.Geometry.Empty;

        }



        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)

            => throw new NotSupportedException();

    }



    /// <summary>

    /// 字符串空值 → Visibility：为空或仅空白时返回 Visible（用于搜索框水印占位），否则 Collapsed。

    /// </summary>

    public class StringNullOrEmptyToVisibilityConverter : IValueConverter

    {

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)

            => string.IsNullOrWhiteSpace(value as string) ? Visibility.Visible : Visibility.Collapsed;



        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)

            => throw new NotSupportedException();

    }



    /// <summary>
    /// 字符串非空且非纯空白时返回 Visible，否则 Collapsed
    /// </summary>
    public class StringNotNullOrEmptyToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => !string.IsNullOrWhiteSpace(value as string) ? Visibility.Visible : Visibility.Collapsed;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }



    /// <summary>

    /// 字符串非空且不是 "-" 时返回 Visible，否则 Collapsed（用于离线时长等警示条显隐）

    /// </summary>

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



    /// <summary>

    /// 软件安全风险等级 → 背景画刷（高危红、中危橙、提示浅蓝）

    /// </summary>

    public class RiskLevelBackgroundConverter : IValueConverter

    {

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)

        {

            string level = value?.ToString() ?? "";

            if (level.Contains("高危")) return new SolidColorBrush(Color.FromRgb(0xFE, 0xE2, 0xE2)); // #FEE2E2

            if (level.Contains("中危")) return new SolidColorBrush(Color.FromRgb(0xFE, 0xF3, 0xC7)); // #FEF3C7

            if (level.Contains("提示")) return new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE)); // #E0F2FE

            return new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9));                             // #F1F5F9

        }



        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    }



    /// <summary>

    /// 软件安全风险等级 → 文字前景画刷

    /// </summary>

    public class RiskLevelForegroundConverter : IValueConverter

    {

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)

        {

            string level = value?.ToString() ?? "";

            if (level.Contains("高危")) return new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26)); // #DC2626

            if (level.Contains("中危")) return new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x06)); // #D97706

            if (level.Contains("提示")) return new SolidColorBrush(Color.FromRgb(0x02, 0x84, 0xC7)); // #0284C7

            return new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69));                             // #475569

        }



        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    }



    /// <summary>

    /// 正版商用授权合规状态 → 背景画刷（超配红、满额绿、闲置黄、正常浅蓝）

    /// </summary>

    public class LicenseStatusBackgroundConverter : IValueConverter

    {

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)

        {

            string s = value?.ToString() ?? "";

            if (s.Contains("超配")) return new SolidColorBrush(Color.FromRgb(0xFE, 0xE2, 0xE2));     // #FEE2E2

            if (s.Contains("满额") || s.Contains("达标")) return new SolidColorBrush(Color.FromRgb(0xDC, 0xFC, 0xE7)); // #DCFCE7

            if (s.Contains("闲置") || s.Contains("富余")) return new SolidColorBrush(Color.FromRgb(0xFE, 0xF3, 0xC7)); // #FEF3C7

            return new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE));                             // #E0F2FE

        }



        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    }



    /// <summary>

    /// 正版商用授权合规状态 → 前景文字画刷

    /// </summary>

    public class LicenseStatusForegroundConverter : IValueConverter

    {

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)

        {

            string s = value?.ToString() ?? "";

            if (s.Contains("超配")) return new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26));     // #DC2626

            if (s.Contains("满额") || s.Contains("达标")) return new SolidColorBrush(Color.FromRgb(0x16, 0x65, 0x34)); // #166534

            if (s.Contains("闲置") || s.Contains("富余")) return new SolidColorBrush(Color.FromRgb(0xD9, 0x77, 0x06)); // #D97706

            return new SolidColorBrush(Color.FromRgb(0x02, 0x84, 0xC7));                             // #0284C7

        }



        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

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

    /// <summary>十六进制颜色字符串（如 #0EA5E9）→ SolidColorBrush</summary>
    public class HexToBrushConverter : IValueConverter
    {
        private static readonly BrushConverter _brushConverter = new();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string hex && !string.IsNullOrWhiteSpace(hex))
            {
                try
                {
                    return (SolidColorBrush)_brushConverter.ConvertFromString(hex)!;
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





