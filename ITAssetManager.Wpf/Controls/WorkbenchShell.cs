using System.Windows;
using System.Windows.Controls;

namespace ITAssetManager.Wpf.Controls
{
    /// <summary>
    /// 2026 全软件统一工作台母版壳（WorkbenchShell）：
    /// 统一管理所有业务工作台的「KPI 摘要槽 → 浮岛指令控制台 → 12px 标高主内容卡片 → 底部状态/悬浮动作坞」空间结构。
    /// 修改 Themes/ModernTokens.xaml 中的 WorkbenchShell 样式模板，即可一步同步全软件所有工作台布局。
    /// </summary>
    public class WorkbenchShell : ContentControl
    {
        public static readonly DependencyProperty KpiContentProperty =
            DependencyProperty.Register(nameof(KpiContent), typeof(object), typeof(WorkbenchShell), new PropertyMetadata(null));

        public static readonly DependencyProperty FilterContentProperty =
            DependencyProperty.Register(nameof(FilterContent), typeof(object), typeof(WorkbenchShell), new PropertyMetadata(null));

        public static readonly DependencyProperty ActionContentProperty =
            DependencyProperty.Register(nameof(ActionContent), typeof(object), typeof(WorkbenchShell), new PropertyMetadata(null));

        public static readonly DependencyProperty ToolbarExtraContentProperty =
            DependencyProperty.Register(nameof(ToolbarExtraContent), typeof(object), typeof(WorkbenchShell), new PropertyMetadata(null));

        public static readonly DependencyProperty MainContentProperty =
            DependencyProperty.Register(nameof(MainContent), typeof(object), typeof(WorkbenchShell), new PropertyMetadata(null));

        public static readonly DependencyProperty FloatingDockContentProperty =
            DependencyProperty.Register(nameof(FloatingDockContent), typeof(object), typeof(WorkbenchShell), new PropertyMetadata(null));

        public static readonly DependencyProperty FooterContentProperty =
            DependencyProperty.Register(nameof(FooterContent), typeof(object), typeof(WorkbenchShell), new PropertyMetadata(null));

        public static readonly DependencyProperty ShowMainCardBorderProperty =
            DependencyProperty.Register(nameof(ShowMainCardBorder), typeof(bool), typeof(WorkbenchShell), new PropertyMetadata(true));

        public static readonly DependencyProperty ShellMarginProperty =
            DependencyProperty.Register(nameof(ShellMargin), typeof(Thickness), typeof(WorkbenchShell), new PropertyMetadata(new Thickness(16, 12, 16, 14)));

        public object? KpiContent
        {
            get => GetValue(KpiContentProperty);
            set => SetValue(KpiContentProperty, value);
        }

        public object? FilterContent
        {
            get => GetValue(FilterContentProperty);
            set => SetValue(FilterContentProperty, value);
        }

        public object? ActionContent
        {
            get => GetValue(ActionContentProperty);
            set => SetValue(ActionContentProperty, value);
        }

        public object? ToolbarExtraContent
        {
            get => GetValue(ToolbarExtraContentProperty);
            set => SetValue(ToolbarExtraContentProperty, value);
        }

        public object? MainContent
        {
            get => GetValue(MainContentProperty);
            set => SetValue(MainContentProperty, value);
        }

        public object? FloatingDockContent
        {
            get => GetValue(FloatingDockContentProperty);
            set => SetValue(FloatingDockContentProperty, value);
        }

        public object? FooterContent
        {
            get => GetValue(FooterContentProperty);
            set => SetValue(FooterContentProperty, value);
        }

        public bool ShowMainCardBorder
        {
            get => (bool)GetValue(ShowMainCardBorderProperty);
            set => SetValue(ShowMainCardBorderProperty, value);
        }

        public Thickness ShellMargin
        {
            get => (Thickness)GetValue(ShellMarginProperty);
            set => SetValue(ShellMarginProperty, value);
        }
    }
}
