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
    }
}
