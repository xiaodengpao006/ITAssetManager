using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// 可编辑 ComboBox 交互扩展：点击文本区也能展开下拉列表（默认只有右侧切换按钮可展开），
    /// 同时保留直接输入自定义值的能力。
    /// 用法：&lt;ComboBox IsEditable="True" utils:ComboBehavior.OpenOnClick="True" /&gt;
    /// </summary>
    public static class ComboBehavior
    {
        public static readonly DependencyProperty OpenOnClickProperty =
            DependencyProperty.RegisterAttached(
                "OpenOnClick", typeof(bool), typeof(ComboBehavior),
                new PropertyMetadata(false, OnOpenOnClickChanged));

        public static bool GetOpenOnClick(DependencyObject d) => (bool)d.GetValue(OpenOnClickProperty);
        public static void SetOpenOnClick(DependencyObject d, bool value) => d.SetValue(OpenOnClickProperty, value);

        private static void OnOpenOnClickChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not ComboBox combo) return;
            if ((bool)e.NewValue)
                combo.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
            else
                combo.PreviewMouseLeftButtonDown -= OnPreviewMouseLeftButtonDown;
        }

        private static void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 只处理落在可编辑文本框上的点击；切换按钮区走系统默认逻辑
            if (sender is not ComboBox combo || !combo.IsEditable || e.OriginalSource is not TextBox) return;

            if (!combo.IsDropDownOpen) combo.IsDropDownOpen = true;
            // 不设置 e.Handled：TextBox 的焦点获取与光标定位照常执行，展开后仍可直接输入
        }
    }
}
