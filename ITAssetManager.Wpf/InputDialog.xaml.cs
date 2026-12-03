using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 通用文本输入对话框（支持单行与多行 SOP 粘贴模式）。
    /// </summary>
    public partial class InputDialog : Window
    {
        public string? ResultValue { get; private set; }
        private readonly bool _allowEmpty;
        private readonly bool _multiline;

        public InputDialog(string prompt, string defaultValue = "", string title = "输入", bool allowEmpty = false, bool multiline = false)
        {
            InitializeComponent();
            Title = string.IsNullOrWhiteSpace(title) ? "输入" : title;
            lblPrompt.Text = prompt;
            txtInput.Text = defaultValue;
            _allowEmpty = allowEmpty;
            _multiline = multiline;

            if (multiline)
            {
                Width = 540;
                txtInput.Height = 148;
                txtInput.AcceptsReturn = true;
                txtInput.TextWrapping = TextWrapping.Wrap;
                txtInput.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                txtInput.VerticalContentAlignment = VerticalAlignment.Top;
                txtInput.Padding = new Thickness(8, 6, 8, 6);
                lblHint.Visibility = Visibility.Visible;
                btnOk.IsDefault = false;
            }

            Loaded += (_, _) =>
            {
                txtInput.Focus();
                txtInput.SelectAll();
            };
        }

        /// <summary>显示单行输入框；用户点确定且输入有效时返回内容，取消返回 null</summary>
        public static string? Show(Window? owner, string prompt, string defaultValue = "", string title = "输入", bool allowEmpty = false)
        {
            InputDialog dlg = new InputDialog(prompt, defaultValue, title, allowEmpty, multiline: false);
            return dlg.ShowDialogCentered(owner) == true ? dlg.ResultValue : null;
        }

        /// <summary>快捷显示单行输入框（自动居中主窗口或屏幕）</summary>
        public static string? Show(string prompt, string defaultValue = "", string title = "输入", bool allowEmpty = false)
        {
            return Show(null, prompt, defaultValue, title, allowEmpty);
        }

        /// <summary>显示多行文本输入框（支持粘贴完整多行 SOP 步骤，Ctrl+Enter 提交）</summary>
        public static string? ShowMultiline(Window? owner, string prompt, string defaultValue = "", string title = "录入说明", bool allowEmpty = false)
        {
            InputDialog dlg = new InputDialog(prompt, defaultValue, title, allowEmpty, multiline: true);
            return dlg.ShowDialogCentered(owner) == true ? dlg.ResultValue : null;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            string value = txtInput.Text.Trim();
            if (!_allowEmpty && string.IsNullOrEmpty(value))
            {
                MessageBox.Show("输入内容不能为空！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            ResultValue = value;
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void TxtInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (!_multiline || (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                {
                    e.Handled = true;
                    BtnOk_Click(sender, e);
                }
            }
        }
    }
}
