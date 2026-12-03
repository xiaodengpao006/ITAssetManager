using System.Windows;
using System.Windows.Media;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// 2026 统一按钮矢量图标附加属性：
    /// 在任意 Button 上设置 utils:UiIcon.Data="{StaticResource IconPlus}" 即可自动渲染左侧线性图标，
    /// 无需在各窗口重复手写 StackPanel + Path。
    /// </summary>
    public static class UiIcon
    {
        public static readonly DependencyProperty DataProperty =
            DependencyProperty.RegisterAttached(
                "Data",
                typeof(Geometry),
                typeof(UiIcon),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static Geometry? GetData(DependencyObject obj) => (Geometry?)obj.GetValue(DataProperty);
        public static void SetData(DependencyObject obj, Geometry? value) => obj.SetValue(DataProperty, value);

        /// <summary>导航项 / KPI 过滤卡激活态附加属性（驱动高亮胶囊与左侧指示条）</summary>
        public static readonly DependencyProperty IsActiveProperty =
            DependencyProperty.RegisterAttached(
                "IsActive",
                typeof(bool),
                typeof(UiIcon),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        public static bool GetIsActive(DependencyObject obj) => (bool)obj.GetValue(IsActiveProperty);
        public static void SetIsActive(DependencyObject obj, bool value) => obj.SetValue(IsActiveProperty, value);
    }
}
