using System.Windows;
using System.Windows.Input;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 修改个人登录密码（迁移自 FormChangePassword）：
    /// 校验旧密码 → 两次新密码一致 → 更新密码。
    /// </summary>
    public partial class ChangePasswordWindow : Window
    {
        private readonly UserRepository _userRepository = new();

        public ChangePasswordWindow()
        {
            InitializeComponent();
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string oldPwd = txtOldPassword.Password.Trim();
            string newPwd = txtNewPassword.Password.Trim();
            string confirmPwd = txtConfirmPassword.Password.Trim();

            if (string.IsNullOrEmpty(oldPwd) || string.IsNullOrEmpty(newPwd))
            {
                MessageBox.Show("旧密码和新密码不能为空！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (newPwd.Length < 6)
            {
                MessageBox.Show("新密码长度不能少于 6 位！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (newPwd == oldPwd)
            {
                MessageBox.Show("新密码不能与原密码相同！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (newPwd != confirmPwd)
            {
                MessageBox.Show("两次输入的【新密码】不一致，请重新输入！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            btnSave.IsEnabled = false;
            try
            {
                bool isOldPwdValid = await _userRepository.VerifyPasswordAsync(CurrentUser.Username, oldPwd);
                if (!isOldPwdValid)
                {
                    MessageBox.Show("【原密码】输入错误，请重新确认！", "错误",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                bool success = await _userRepository.ChangePasswordAsync(CurrentUser.Username, newPwd);
                if (success)
                {
                    MessageBox.Show("密码修改成功！下次登录请使用新密码。", "成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("密码修改失败：" + ex.Message, "报错",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSave.IsEnabled = true;
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void TxtNewPassword_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                BtnSave_Click(sender, e);
            }
        }
    }
}
