using System.Windows;
using System.Windows.Input;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    public partial class LoginWindow : Window
    {
        private readonly UserRepository _userRepository = new();

        public LoginWindow()
        {
            InitializeComponent();
        }

        private async void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            await TryLoginAsync();
        }

        private async void TxtPassword_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await TryLoginAsync();
            }
        }

        private async Task TryLoginAsync()
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Password.Trim();

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("请输入账号和密码！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnLogin.IsEnabled = false;
            txtLoginLabel.Text = "登录中...";

            try
            {
                User? user = await _userRepository.AuthenticateAsync(username, password);

                if (user != null)
                {
                    CurrentUser.Username = user.Username;
                    CurrentUser.RealName = user.RealName;
                    CurrentUser.Role = user.Role;

                    DialogResult = true;
                    Close();
                }
                else
                {
                    MessageBox.Show("账号或密码错误，请重新输入！", "登录失败",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("登录", ex); // 登录是连接问题的高发口，落盘便于定位
                MessageBox.Show("登录过程发生错误：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnLogin.IsEnabled = true;
                txtLoginLabel.Text = "登录";
            }
        }
    }
}
