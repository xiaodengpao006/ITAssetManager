using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Data.SqlClient;
using ITAssetManager;
using ITAssetManager.Wpf.Services;

namespace ITAssetManager.Wpf
{
    public partial class LoginWindow : Window
    {
        private readonly UserRepository _userRepository = new();
        private bool _isPasswordRevealed = false;

        private readonly bool? _explicitDbConnected;
        private Task<bool>? _dbProbeTask;
        private readonly System.Threading.CancellationTokenSource _windowCts = new();

        private static readonly SolidColorBrush BrushAmber = FreezeBrush(Color.FromRgb(245, 158, 11));
        private static readonly SolidColorBrush BrushRed = FreezeBrush(Color.FromRgb(239, 68, 68));
        private static readonly SolidColorBrush BrushGreen = FreezeBrush(Color.FromRgb(16, 185, 129));
        private static readonly SolidColorBrush BrushBlue = FreezeBrush(Color.FromRgb(2, 132, 199));
        private static readonly SolidColorBrush BrushGreenBg = FreezeBrush(Color.FromArgb(20, 16, 185, 129));

        private static SolidColorBrush FreezeBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public LoginWindow()
        {
            _explicitDbConnected = null;
            InitializeComponent();
        }

        public LoginWindow(bool isDbConnected)
        {
            _explicitDbConnected = isDbConnected;
            InitializeComponent();
        }

        protected override void OnClosed(EventArgs e)
        {
            _windowCts.Cancel();
            _windowCts.Dispose();
            base.OnClosed(e);
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            PopulateDbConfigFields();
            LoadSavedPreferences();
            CheckCapsLock();

            if (_explicitDbConnected.HasValue)
            {
                UpdateDbStatusUi(_explicitDbConnected.Value);
                return;
            }

            // 零阻塞极速秒启：初始显示动态检测中，后台异步探活与初始化（窗口关闭自动取消）
            dotDbStatus.Fill = BrushAmber;
            lblDbStatus.Text = "正在检测数据库连接...";

            var token = _windowCts.Token;
            _dbProbeTask = Task.Run(() =>
            {
                try
                {
                    return DatabaseInitializer.EnsureDatabase();
                }
                catch (Exception ex)
                {
                    AppLogger.Error("启动探活数据库异常", ex);
                    return false;
                }
            }, token);

            try
            {
                bool ok = await _dbProbeTask;
                if (!token.IsCancellationRequested && IsLoaded)
                {
                    UpdateDbStatusUi(ok);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                AppLogger.Warn("LoginWindow.Window_Loaded 探活回调异常", ex);
            }
        }

        private void UpdateDbStatusUi(bool isConnected)
        {
            if (!isConnected)
            {
                // 未检测到数据库或连通失败：直接以配置向导模式展开，消灭阻断性系统弹窗
                dotDbStatus.Fill = BrushRed;
                lblDbStatus.Text = "数据库未连接 (请配置)";

                viewLogin.Visibility = Visibility.Collapsed;
                viewDbConfig.Visibility = Visibility.Visible;
                lblDbTestResult.Visibility = Visibility.Visible;
                lblDbTestResult.Text = "尚未连通 SQL Server 服务器，请确认服务器 IP 地址并点击【测试连接】与【保存并应用】。";
                lblDbTestResult.Foreground = BrushBlue;
            }
            else
            {
                dotDbStatus.Fill = BrushGreen;
                lblDbStatus.Text = "SQL Server 已连接";
            }
        }

        #region 窗口原生拖拽与系统按钮

        private void DragWindow_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        #endregion

        #region 凭据首选项（加载与记住）

        private void LoadSavedPreferences()
        {
            try
            {
                var prefs = LoginPreferencesService.Load();

                if (!string.IsNullOrWhiteSpace(prefs.CustomConnectionString))
                {
                    SqlHelper.UpdateConnectionString(prefs.CustomConnectionString);
                    PopulateDbConfigFields();
                }

                if (prefs.RememberUsername && !string.IsNullOrWhiteSpace(prefs.Username))
                {
                    txtUsername.Text = prefs.Username;
                    chkRememberUser.IsChecked = true;
                }

                if (prefs.RememberPassword && !string.IsNullOrWhiteSpace(prefs.EncryptedPassword))
                {
                    string password = LoginPreferencesService.DecryptPassword(prefs.EncryptedPassword);
                    txtPassword.Password = password;
                    chkRememberPass.IsChecked = true;
                }

                // 智能焦点聚焦
                if (!string.IsNullOrWhiteSpace(txtUsername.Text) && !string.IsNullOrWhiteSpace(txtPassword.Password))
                {
                    btnLogin.Focus();
                }
                else if (!string.IsNullOrWhiteSpace(txtUsername.Text))
                {
                    txtPassword.Focus();
                }
                else
                {
                    txtUsername.Focus();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("加载登录首选项失败", ex);
            }
        }

        private void ChkRememberPass_Checked(object sender, RoutedEventArgs e)
        {
            // 勾选记住密码时，自动勾选记住账号
            chkRememberUser.IsChecked = true;
        }

        #endregion

        #region 密码显隐与大写锁定侦测

        private void BtnTogglePassword_Click(object sender, RoutedEventArgs e)
        {
            _isPasswordRevealed = !_isPasswordRevealed;
            if (_isPasswordRevealed)
            {
                txtPasswordVisible.Text = txtPassword.Password;
                txtPassword.Visibility = Visibility.Collapsed;
                txtPasswordVisible.Visibility = Visibility.Visible;
                if (FindName("pathPasswordEye") is System.Windows.Shapes.Path path)
                {
                    path.Data = (Geometry)FindResource("IconEyeOff");
                }
                btnTogglePassword.ToolTip = "隐藏密码";
                txtPasswordVisible.Focus();
                txtPasswordVisible.CaretIndex = txtPasswordVisible.Text.Length;
            }
            else
            {
                txtPassword.Password = txtPasswordVisible.Text;
                txtPasswordVisible.Text = string.Empty; // 隐藏明文态立即清空内存中明文副本
                txtPasswordVisible.Visibility = Visibility.Collapsed;
                txtPassword.Visibility = Visibility.Visible;
                if (FindName("pathPasswordEye") is System.Windows.Shapes.Path path)
                {
                    path.Data = (Geometry)FindResource("IconEye");
                }
                btnTogglePassword.ToolTip = "显示密码";
                txtPassword.Focus();
            }
        }

        private void TxtPassword_PasswordChanged(object sender, RoutedEventArgs e)
        {
            HideError();
        }

        private void TxtPasswordVisible_TextChanged(object sender, TextChangedEventArgs e)
        {
            HideError();
            if (_isPasswordRevealed)
            {
                txtPassword.Password = txtPasswordVisible.Text;
            }
        }

        private void CheckCapsLock()
        {
            try
            {
                bool isCapsLockOn = Console.CapsLock || Keyboard.IsKeyToggled(Key.CapsLock);
                lblCapsLockWarning.Visibility = isCapsLockOn ? Visibility.Visible : Visibility.Collapsed;
            }
            catch
            {
                lblCapsLockWarning.Visibility = Visibility.Collapsed;
            }
        }

        private void Password_GotFocus(object sender, RoutedEventArgs e) => CheckCapsLock();
        private void Password_LostFocus(object sender, RoutedEventArgs e) => lblCapsLockWarning.Visibility = Visibility.Collapsed;
        private void Password_PreviewKeyDown(object sender, KeyEventArgs e) => CheckCapsLock();
        private void Password_PreviewKeyUp(object sender, KeyEventArgs e) => CheckCapsLock();

        #endregion

        #region 行内错误通知条

        private void ShowError(string message)
        {
            lblErrorMessage.Text = message;
            pnlErrorBanner.Visibility = Visibility.Visible;
        }

        private void HideError()
        {
            if (pnlErrorBanner != null && pnlErrorBanner.Visibility != Visibility.Collapsed)
            {
                pnlErrorBanner.Visibility = Visibility.Collapsed;
            }
        }

        private void BtnDismissError_Click(object sender, RoutedEventArgs e) => HideError();
        private void Input_TextChanged(object sender, TextChangedEventArgs e) => HideError();

        #endregion

        #region 登录核心逻辑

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
            string password = _isPasswordRevealed ? txtPasswordVisible.Text.Trim() : txtPassword.Password.Trim();

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                ShowError("请输入账号和密码！");
                return;
            }

            btnLogin.IsEnabled = false;
            pbLoginProgress.Visibility = Visibility.Visible;
            txtLoginLabel.Text = "登录验证中...";
            HideError();

            // 若后台数据库探活尚未完成，平滑等待探活结果
            if (_dbProbeTask != null && !_dbProbeTask.IsCompleted)
            {
                txtLoginLabel.Text = "连接数据库中...";
                bool probeOk = false;
                try
                {
                    probeOk = await _dbProbeTask;
                }
                catch { }

                if (!probeOk)
                {
                    btnLogin.IsEnabled = true;
                    pbLoginProgress.Visibility = Visibility.Collapsed;
                    txtLoginLabel.Text = "登  录";
                    ShowError("尚未连通数据库，请点击下方【配置网络】检查服务器地址与网络！");
                    return;
                }
                txtLoginLabel.Text = "登录验证中...";
            }

            try
            {
                User? user = await _userRepository.AuthenticateAsync(username, password);

                if (user != null)
                {
                    CurrentUser.Username = user.Username;
                    CurrentUser.RealName = user.RealName;
                    CurrentUser.Role = user.Role;
                    CurrentUser.AssignedSite = string.IsNullOrWhiteSpace(user.AssignedSite) ? "全部" : user.AssignedSite;

                    // 持久化记住凭证
                    LoginPreferencesService.Save(
                        username,
                        password,
                        chkRememberUser.IsChecked == true,
                        chkRememberPass.IsChecked == true);

                    DialogResult = true;
                    Close();
                }
                else
                {
                    ShowError("账号或密码错误，请核对后重新输入！");
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("登录异常", ex);
                ShowError("连接数据库异常：" + ex.Message);
            }
            finally
            {
                btnLogin.IsEnabled = true;
                pbLoginProgress.Visibility = Visibility.Collapsed;
                txtLoginLabel.Text = "登  录";
            }
        }

        #endregion

        #region 行内数据库与网络配置面板

        private void BtnDbConfigToggle_Click(object sender, RoutedEventArgs e)
        {
            viewLogin.Visibility = Visibility.Collapsed;
            viewDbConfig.Visibility = Visibility.Visible;
            lblDbTestResult.Visibility = Visibility.Collapsed;
        }

        private void BtnBackToLogin_Click(object sender, RoutedEventArgs e)
        {
            viewDbConfig.Visibility = Visibility.Collapsed;
            viewLogin.Visibility = Visibility.Visible;
        }

        private void PopulateDbConfigFields()
        {
            try
            {
                var builder = new SqlConnectionStringBuilder(SqlHelper.ConnectionString);
                string dataSource = builder.DataSource;
                if (dataSource.Contains(','))
                {
                    var parts = dataSource.Split(',');
                    txtDbServer.Text = parts[0].Trim();
                    txtDbPort.Text = parts.Length > 1 ? parts[1].Trim() : "1433";
                }
                else
                {
                    txtDbServer.Text = dataSource;
                    txtDbPort.Text = "1433";
                }

                txtDbName.Text = string.IsNullOrWhiteSpace(builder.InitialCatalog) ? "ITAssetManager" : builder.InitialCatalog;

                if (builder.IntegratedSecurity)
                {
                    cmbDbAuth.SelectedIndex = 1;
                    pnlSqlAuthFields.Visibility = Visibility.Collapsed;
                }
                else
                {
                    cmbDbAuth.SelectedIndex = 0;
                    pnlSqlAuthFields.Visibility = Visibility.Visible;
                    txtDbUser.Text = builder.UserID;
                    txtDbPass.Password = builder.Password;
                }
            }
            catch
            {
                txtDbServer.Text = "127.0.0.1";
                txtDbPort.Text = "1433";
                txtDbName.Text = "ITAssetManager";
                txtDbUser.Text = "sa";
            }
        }

        private void CmbDbAuth_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (pnlSqlAuthFields == null) return;
            pnlSqlAuthFields.Visibility = cmbDbAuth.SelectedIndex == 1 ? Visibility.Collapsed : Visibility.Visible;
        }

        private string BuildConnectionStringFromInputs()
        {
            string server = txtDbServer.Text.Trim();
            string port = txtDbPort.Text.Trim();
            string targetSource = (!string.IsNullOrEmpty(port) && port != "1433")
                ? $"{server},{port}"
                : server;

            var builder = new SqlConnectionStringBuilder
            {
                DataSource = targetSource,
                InitialCatalog = string.IsNullOrWhiteSpace(txtDbName.Text) ? "ITAssetManager" : txtDbName.Text.Trim(),
                TrustServerCertificate = true,
                ConnectTimeout = 8
            };

            if (cmbDbAuth.SelectedIndex == 1)
            {
                builder.IntegratedSecurity = true;
            }
            else
            {
                builder.IntegratedSecurity = false;
                builder.UserID = txtDbUser.Text.Trim();
                builder.Password = txtDbPass.Password;
            }

            return builder.ConnectionString;
        }

        private async void BtnTestDb_Click(object sender, RoutedEventArgs e)
        {
            btnTestDb.IsEnabled = false;
            btnTestDb.Content = "测试中...";
            lblDbTestResult.Visibility = Visibility.Visible;
            lblDbTestResult.Text = "正在连接目标 SQL Server 服务器...";
            lblDbTestResult.Foreground = BrushBlue;

            try
            {
                string connStr = BuildConnectionStringFromInputs();
                var (ok, msg) = await SqlHelper.TestConnectionAsync(connStr, timeoutSeconds: 6);

                if (ok)
                {
                    lblDbTestResult.Text = msg;
                    lblDbTestResult.Foreground = BrushGreen;
                }
                else
                {
                    lblDbTestResult.Text = "连接失败: " + msg;
                    lblDbTestResult.Foreground = BrushRed;
                }
            }
            catch (Exception ex)
            {
                lblDbTestResult.Text = "测试发生异常: " + ex.Message;
                lblDbTestResult.Foreground = BrushRed;
            }
            finally
            {
                btnTestDb.IsEnabled = true;
                btnTestDb.Content = "测试连接";
            }
        }

        private async void BtnSaveDb_Click(object sender, RoutedEventArgs e)
        {
            btnSaveDb.IsEnabled = false;
            btnSaveDb.Content = "正在初始化...";

            try
            {
                string connStr = BuildConnectionStringFromInputs();
                SqlHelper.UpdateConnectionString(connStr);
                LoginPreferencesService.SaveCustomConnectionString(connStr);

                // 异步验证并执行数据库表结构初始化（幂等）
                bool initOk = await Task.Run(() => DatabaseInitializer.EnsureDatabase());

                dotDbStatus.Fill = BrushGreen;
                lblDbStatus.Text = $"已连接: {txtDbServer.Text.Trim()}";

                viewDbConfig.Visibility = Visibility.Collapsed;
                viewLogin.Visibility = Visibility.Visible;

                if (initOk)
                {
                    lblErrorMessage.Text = "数据库连接成功并就绪，请输入账号密码登录！";
                    lblErrorMessage.Foreground = BrushGreen;
                    pnlErrorBanner.Background = BrushGreenBg;
                    pnlErrorBanner.BorderBrush = BrushGreen;
                    pnlErrorBanner.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存配置失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSaveDb.IsEnabled = true;
                btnSaveDb.Content = "保存应用";
            }
        }

        #endregion
    }
}
