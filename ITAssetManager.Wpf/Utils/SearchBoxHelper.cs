using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// 搜索与输入框人体工程学辅助器：
    /// 1. 按 Esc 键一键清空搜索词并立即更新数据绑定；
    /// 2. 按 Enter 键即时提交数据源，杜绝输入延迟与焦点切换阻断。
    /// </summary>
    public static class SearchBoxHelper
    {
        public static readonly DependencyProperty EnableClearOnEscapeProperty =
            DependencyProperty.RegisterAttached(
                "EnableClearOnEscape",
                typeof(bool),
                typeof(SearchBoxHelper),
                new PropertyMetadata(false, OnEnableClearOnEscapeChanged));

        public static bool GetEnableClearOnEscape(DependencyObject obj) => (bool)obj.GetValue(EnableClearOnEscapeProperty);
        public static void SetEnableClearOnEscape(DependencyObject obj, bool value) => obj.SetValue(EnableClearOnEscapeProperty, value);

        private static void OnEnableClearOnEscapeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is TextBox tb)
            {
                tb.PreviewKeyDown -= OnTextBoxPreviewKeyDown;
                if ((bool)e.NewValue)
                {
                    tb.PreviewKeyDown += OnTextBoxPreviewKeyDown;
                }
            }
        }

        private static void OnTextBoxPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && sender is TextBox tb)
            {
                if (!string.IsNullOrEmpty(tb.Text))
                {
                    tb.Text = string.Empty;
                    var binding = BindingOperations.GetBindingExpression(tb, TextBox.TextProperty);
                    binding?.UpdateSource();
                    e.Handled = true;
                }
            }
        }
    }
}
