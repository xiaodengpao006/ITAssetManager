using System.Windows;
using System.Windows.Input;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 通用单行文本输入对话框（WPF 没有 WinForms 的 InputBox，这里做一个替代）。
    /// 用法：string? value = InputDialog.Show(this, "提示文字", "默认值");
    /// </summary>
    public partial class InputDialog : Window
    {
        public string? ResultValue { get; private set; }
        private readonly bool _allowEmpty;

        public InputDialog(string prompt, string defaultValue = "", string title = "输入", bool allowEmpty = false)
        {
            InitializeComponent();
            Title = string.IsNullOrWhiteSpace(title) ? "输入" : title;
            lblPrompt.Text = prompt;
            txtInput.Text = defaultValue;
            _allowEmpty = allowEmpty;
            Loaded += (_, _) =>
            {
                txtInput.Focus();
                txtInput.SelectAll();
            };
        }

        /// <summary>显示输入框；用户点确定且输入有效时返回内容，取消返回 null</summary>
        public static string? Show(Window? owner, string prompt, string defaultValue = "", string title = "输入", bool allowEmpty = false)
        {
            InputDialog dlg = new InputDialog(prompt, defaultValue, title, allowEmpty);
            dlg.SetSafeOwner(owner);
            return dlg.ShowDialog() == true ? dlg.ResultValue : null;
        }

        /// <summary>快捷显示输入框（自动居中主窗口或屏幕）</summary>
        public static string? Show(string prompt, string defaultValue = "", string title = "输入", bool allowEmpty = false)
        {
            return Show(null, prompt, defaultValue, title, allowEmpty);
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
                BtnOk_Click(sender, e);
            }
        }
    }
}
