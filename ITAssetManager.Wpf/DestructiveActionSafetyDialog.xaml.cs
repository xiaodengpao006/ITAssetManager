using System;
using System.Windows;
using System.Windows.Controls;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 高危不可逆破坏性操作安全气囊对话框 (Destructive Action Safety Gate Dialog)
    /// 强制操作者手动键入指定确认词（如“彻底删除”）与操作事由，终结弹窗疲劳与回车误触。
    /// </summary>
    public partial class DestructiveActionSafetyDialog : Window
    {
        private readonly string _requiredPhrase;

        public bool IsConfirmed { get; private set; }
        public string OperationReason { get; private set; } = string.Empty;

        public DestructiveActionSafetyDialog() : this("高危操作测试", 1, "彻底删除") { }

        public DestructiveActionSafetyDialog(string actionName, int targetCount, string requiredPhrase = "彻底删除")
        {
            InitializeComponent();
            _requiredPhrase = requiredPhrase;

            lblTargetSummary.Text = $"操作目标：{actionName}，涉及共 {targetCount} 项资产";
            lblPromptPhrase.Text = $"请在下方手动输入指定校验词：【{_requiredPhrase}】";
        }

        public static (bool Confirmed, string Reason) ShowGate(Window? owner, string actionName, int targetCount, string requiredPhrase = "彻底删除")
        {
            var dialog = new DestructiveActionSafetyDialog(actionName, targetCount, requiredPhrase);
            if (owner != null)
            {
                dialog.Owner = owner;
            }
            dialog.ShowDialog();
            return (dialog.IsConfirmed, dialog.OperationReason);
        }

        private void TxtConfirmPhrase_TextChanged(object sender, TextChangedEventArgs e)
        {
            btnConfirm.IsEnabled = string.Equals(txtConfirmPhrase.Text.Trim(), _requiredPhrase, StringComparison.Ordinal);
        }

        private void BtnConfirm_Click(object sender, RoutedEventArgs e)
        {
            IsConfirmed = true;
            OperationReason = txtReason.Text.Trim();
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            IsConfirmed = false;
            DialogResult = false;
            Close();
        }
    }
}
