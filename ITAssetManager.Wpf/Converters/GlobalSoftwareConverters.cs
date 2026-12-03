using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace ITAssetManager.Wpf
{
    /// <summary>双主题冻结半透明画刷工厂（Light / CyberDark 双主题均保持高对比度，零滚动 GC 分配）</summary>
    internal static class DualThemeBadgePalette
    {
        public static readonly SolidColorBrush SuccessBg = Make(0x22, 0x10, 0xB9, 0x81);
        public static readonly SolidColorBrush SuccessFg = Make(0xFF, 0x10, 0xB9, 0x81);
        public static readonly SolidColorBrush DangerBg = Make(0x22, 0xEF, 0x44, 0x44);
        public static readonly SolidColorBrush DangerFg = Make(0xFF, 0xEF, 0x44, 0x44);
        public static readonly SolidColorBrush WarningBg = Make(0x22, 0xF5, 0x9E, 0x0B);
        public static readonly SolidColorBrush WarningFg = Make(0xFF, 0xD9, 0x77, 0x06);
        public static readonly SolidColorBrush InfoBg = Make(0x22, 0x3B, 0x82, 0xF6);
        public static readonly SolidColorBrush InfoFg = Make(0xFF, 0x3B, 0x82, 0xF6);
        public static readonly SolidColorBrush PurpleBg = Make(0x22, 0x8B, 0x5C, 0xF6);
        public static readonly SolidColorBrush PurpleFg = Make(0xFF, 0x8B, 0x5C, 0xF6);
        public static readonly SolidColorBrush NeutralBg = Make(0x1E, 0x64, 0x74, 0x8B);
        public static readonly SolidColorBrush NeutralFg = Make(0xFF, 0x64, 0x74, 0x8B);

        private static SolidColorBrush Make(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }
    }

    /// <summary>软件变更动作类型背景色转换器 (INSTALL / UNINSTALL / UPDATE)</summary>
    public class ActionTypeBgConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string act = value?.ToString()?.ToUpperInvariant() ?? string.Empty;
            if ((act.Contains("INSTALL") && !act.Contains("UNINSTALL")) || act.Contains("安装")) return DualThemeBadgePalette.SuccessBg;
            if (act.Contains("UNINSTALL") || act.Contains("卸载")) return DualThemeBadgePalette.DangerBg;
            if (act.Contains("UPDATE") || act.Contains("升级")) return DualThemeBadgePalette.InfoBg;
            return DualThemeBadgePalette.NeutralBg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>软件变更动作类型前景色转换器</summary>
    public class ActionTypeFgConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string act = value?.ToString()?.ToUpperInvariant() ?? string.Empty;
            if ((act.Contains("INSTALL") && !act.Contains("UNINSTALL")) || act.Contains("安装")) return DualThemeBadgePalette.SuccessFg;
            if (act.Contains("UNINSTALL") || act.Contains("卸载")) return DualThemeBadgePalette.DangerFg;
            if (act.Contains("UPDATE") || act.Contains("升级")) return DualThemeBadgePalette.InfoFg;
            return DualThemeBadgePalette.NeutralFg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>许可证到期状态背景色转换器</summary>
    public class ExpiryStatusBgConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string status = value?.ToString() ?? string.Empty;
            if (status.Contains("过期")) return DualThemeBadgePalette.DangerBg;
            if (status.Contains("即将到期") || status.Contains("临期")) return DualThemeBadgePalette.WarningBg;
            if (status.Contains("永久")) return DualThemeBadgePalette.PurpleBg;
            if (status.Contains("正常")) return DualThemeBadgePalette.SuccessBg;
            return DualThemeBadgePalette.NeutralBg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>许可证到期状态前景色转换器</summary>
    public class ExpiryStatusFgConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string status = value?.ToString() ?? string.Empty;
            if (status.Contains("过期")) return DualThemeBadgePalette.DangerFg;
            if (status.Contains("即将到期") || status.Contains("临期")) return DualThemeBadgePalette.WarningFg;
            if (status.Contains("永久")) return DualThemeBadgePalette.PurpleFg;
            if (status.Contains("正常")) return DualThemeBadgePalette.SuccessFg;
            return DualThemeBadgePalette.NeutralFg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>终端安全健康度背景色转换器（精确覆盖「高风险 / 待更新 / 安全合规」）</summary>
    public class HealthLevelBgConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string lvl = value?.ToString() ?? string.Empty;
            if (lvl.Contains("高风险") || lvl.Contains("高危") || lvl.Contains("危险") || lvl.Contains("异常")) return DualThemeBadgePalette.DangerBg;
            if (lvl.Contains("待更新") || lvl.Contains("中风险") || lvl.Contains("低风险") || lvl.Contains("警告") || lvl.Contains("提示")) return DualThemeBadgePalette.WarningBg;
            if (lvl.Contains("安全") || lvl.Contains("正常") || lvl.Contains("健康") || lvl.Contains("合规")) return DualThemeBadgePalette.SuccessBg;
            return DualThemeBadgePalette.NeutralBg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>终端安全健康度前景色转换器</summary>
    public class HealthLevelFgConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string lvl = value?.ToString() ?? string.Empty;
            if (lvl.Contains("高风险") || lvl.Contains("高危") || lvl.Contains("危险") || lvl.Contains("异常")) return DualThemeBadgePalette.DangerFg;
            if (lvl.Contains("待更新") || lvl.Contains("中风险") || lvl.Contains("低风险") || lvl.Contains("警告") || lvl.Contains("提示")) return DualThemeBadgePalette.WarningFg;
            if (lvl.Contains("安全") || lvl.Contains("正常") || lvl.Contains("健康") || lvl.Contains("合规")) return DualThemeBadgePalette.SuccessFg;
            return DualThemeBadgePalette.NeutralFg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>布尔/实机检测状态背景色转换器</summary>
    public class BoolStatusBgConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b) return b ? DualThemeBadgePalette.SuccessBg : DualThemeBadgePalette.DangerBg;
            string str = value?.ToString() ?? string.Empty;
            if (str == "已安装" || str == "开启" || str == "最新" || str == "正常" || str == "是" || str == "生效中" || str == "True") return DualThemeBadgePalette.SuccessBg;
            if (str == "未安装" || str == "未开启" || str == "已关闭" || str == "已过期" || str == "异常" || str == "否" || str == "已禁用" || str == "False") return DualThemeBadgePalette.DangerBg;
            return DualThemeBadgePalette.NeutralBg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>布尔/实机检测状态前景色/文字转换器</summary>
    public class BoolStatusFgConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (targetType == typeof(Brush))
            {
                if (value is bool b) return b ? DualThemeBadgePalette.SuccessFg : DualThemeBadgePalette.DangerFg;
                string str = value?.ToString() ?? string.Empty;
                if (str == "已安装" || str == "开启" || str == "最新" || str == "正常" || str == "是" || str == "生效中" || str == "True") return DualThemeBadgePalette.SuccessFg;
                return DualThemeBadgePalette.DangerFg;
            }

            if (value is bool val) return val ? "已安装" : "未安装(闲置)";
            return value?.ToString() ?? string.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
