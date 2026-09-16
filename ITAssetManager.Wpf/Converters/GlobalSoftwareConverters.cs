using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 软件变更动作类型背景色转换器 (INSTALL / UNINSTALL / UPDATE)
    /// </summary>
    public class ActionTypeBgConverter : IValueConverter
    {
        private static readonly SolidColorBrush InstallBg = CreateBrush("#E8F5E9"); // 浅绿
        private static readonly SolidColorBrush UninstallBg = CreateBrush("#FFEBEE"); // 浅红
        private static readonly SolidColorBrush UpdateBg = CreateBrush("#E3F2FD"); // 浅蓝
        private static readonly SolidColorBrush DefaultBg = CreateBrush("#F5F5F5");

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string act = value?.ToString()?.ToUpperInvariant() ?? string.Empty;
            if (act.Contains("INSTALL") && !act.Contains("UNINSTALL")) return InstallBg;
            if (act.Contains("UNINSTALL")) return UninstallBg;
            if (act.Contains("UPDATE")) return UpdateBg;
            return DefaultBg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

        private static SolidColorBrush CreateBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }

    /// <summary>
    /// 软件变更动作类型前景色转换器
    /// </summary>
    public class ActionTypeFgConverter : IValueConverter
    {
        private static readonly SolidColorBrush InstallFg = CreateBrush("#2E7D32");
        private static readonly SolidColorBrush UninstallFg = CreateBrush("#C62828");
        private static readonly SolidColorBrush UpdateFg = CreateBrush("#1565C0");
        private static readonly SolidColorBrush DefaultFg = CreateBrush("#424242");

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string act = value?.ToString()?.ToUpperInvariant() ?? string.Empty;
            if (act.Contains("INSTALL") && !act.Contains("UNINSTALL")) return InstallFg;
            if (act.Contains("UNINSTALL")) return UninstallFg;
            if (act.Contains("UPDATE")) return UpdateFg;
            return DefaultFg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

        private static SolidColorBrush CreateBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }

    /// <summary>
    /// 许可证到期状态背景色转换器
    /// </summary>
    public class ExpiryStatusBgConverter : IValueConverter
    {
        private static readonly SolidColorBrush ExpiredBg = CreateBrush("#FFEBEE");  // 浅红
        private static readonly SolidColorBrush ExpiringBg = CreateBrush("#FFF3E0"); // 浅橙
        private static readonly SolidColorBrush ValidBg = CreateBrush("#E8F5E9");    // 浅绿
        private static readonly SolidColorBrush ForeverBg = CreateBrush("#F3E5F5");  // 浅紫
        private static readonly SolidColorBrush DefaultBg = CreateBrush("#F5F5F5");

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string status = value?.ToString() ?? string.Empty;
            if (status.Contains("过期")) return ExpiredBg;
            if (status.Contains("即将到期") || status.Contains("临期")) return ExpiringBg;
            if (status.Contains("永久")) return ForeverBg;
            if (status.Contains("正常")) return ValidBg;
            return DefaultBg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

        private static SolidColorBrush CreateBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }

    /// <summary>
    /// 许可证到期状态前景色转换器
    /// </summary>
    public class ExpiryStatusFgConverter : IValueConverter
    {
        private static readonly SolidColorBrush ExpiredFg = CreateBrush("#C62828");
        private static readonly SolidColorBrush ExpiringFg = CreateBrush("#E65100");
        private static readonly SolidColorBrush ValidFg = CreateBrush("#2E7D32");
        private static readonly SolidColorBrush ForeverFg = CreateBrush("#6A1B9A");
        private static readonly SolidColorBrush DefaultFg = CreateBrush("#424242");

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string status = value?.ToString() ?? string.Empty;
            if (status.Contains("过期")) return ExpiredFg;
            if (status.Contains("即将到期") || status.Contains("临期")) return ExpiringFg;
            if (status.Contains("永久")) return ForeverFg;
            if (status.Contains("正常")) return ValidFg;
            return DefaultFg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

        private static SolidColorBrush CreateBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }

    /// <summary>
    /// 终端安全健康度背景色转换器
    /// </summary>
    public class HealthLevelBgConverter : IValueConverter
    {
        private static readonly SolidColorBrush DangerBg = CreateBrush("#FFEBEE");
        private static readonly SolidColorBrush WarningBg = CreateBrush("#FFF3E0");
        private static readonly SolidColorBrush OkBg = CreateBrush("#E8F5E9");
        private static readonly SolidColorBrush DefaultBg = CreateBrush("#F5F5F5");

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string lvl = value?.ToString() ?? string.Empty;
            if (lvl.Contains("高危") || lvl.Contains("危险") || lvl.Contains("异常")) return DangerBg;
            if (lvl.Contains("低风险") || lvl.Contains("警告") || lvl.Contains("提示")) return WarningBg;
            if (lvl.Contains("正常") || lvl.Contains("安全") || lvl.Contains("健康")) return OkBg;
            return DefaultBg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

        private static SolidColorBrush CreateBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }

    /// <summary>
    /// 终端安全健康度前景色转换器
    /// </summary>
    public class HealthLevelFgConverter : IValueConverter
    {
        private static readonly SolidColorBrush DangerFg = CreateBrush("#C62828");
        private static readonly SolidColorBrush WarningFg = CreateBrush("#E65100");
        private static readonly SolidColorBrush OkFg = CreateBrush("#2E7D32");
        private static readonly SolidColorBrush DefaultFg = CreateBrush("#424242");

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string lvl = value?.ToString() ?? string.Empty;
            if (lvl.Contains("高危") || lvl.Contains("危险") || lvl.Contains("异常")) return DangerFg;
            if (lvl.Contains("低风险") || lvl.Contains("警告") || lvl.Contains("提示")) return WarningFg;
            if (lvl.Contains("正常") || lvl.Contains("安全") || lvl.Contains("健康")) return OkFg;
            return DefaultFg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

        private static SolidColorBrush CreateBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }

    /// <summary>
    /// 布尔/实机检测状态背景色转换器
    /// </summary>
    public class BoolStatusBgConverter : IValueConverter
    {
        private static readonly SolidColorBrush TrueBg = CreateBrush("#E8F5E9");
        private static readonly SolidColorBrush FalseBg = CreateBrush("#FFEBEE");
        private static readonly SolidColorBrush DefaultBg = CreateBrush("#F5F5F5");

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b) return b ? TrueBg : FalseBg;
            string str = value?.ToString() ?? string.Empty;
            if (str == "已安装" || str == "开启" || str == "正常" || str == "是" || str == "True") return TrueBg;
            if (str == "未安装" || str == "未开启" || str == "异常" || str == "否" || str == "False") return FalseBg;
            return DefaultBg;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

        private static SolidColorBrush CreateBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }

    /// <summary>
    /// 布尔/实机检测状态前景色/文字转换器
    /// </summary>
    public class BoolStatusFgConverter : IValueConverter
    {
        private static readonly SolidColorBrush TrueFg = CreateBrush("#2E7D32");
        private static readonly SolidColorBrush FalseFg = CreateBrush("#C62828");

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (targetType == typeof(Brush))
            {
                if (value is bool b) return b ? TrueFg : FalseFg;
                string str = value?.ToString() ?? string.Empty;
                if (str == "已安装" || str == "开启" || str == "正常" || str == "是" || str == "True") return TrueFg;
                return FalseFg;
            }

            // 若目标是 string (如 Text="{Binding IsDetectedInstalled, Converter={StaticResource BoolStatusFg}}")
            if (value is bool val) return val ? "已安装" : "未安装(闲置)";
            return value?.ToString() ?? string.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

        private static SolidColorBrush CreateBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }
}
