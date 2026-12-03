using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 系统用户与权限管理中心 (Admin 专属) - 全新旗舰版
    /// </summary>
    public partial class UserManagementWindow : Window
    {
        private readonly UserRepository _userRepository = new();
        private List<User> _fullUserList = new();
        private string _selectedRoleFilter = "全部";
        private bool _isEditingMode = false;
        private string _editingUsername = "";

        public UserManagementWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);

            cmbRole.ItemsSource = new[] { "SuperAdmin", "Admin", "SiteAdmin", "Helpdesk", "Auditor", "User" };
            cmbRole.SelectedIndex = 5;
            cmbSite.ItemsSource = new[] { "全部厂区 (不限)", "BGX", "TRP", "BPS" };
            cmbSite.SelectedIndex = 0;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadUserDataAsync();
        }

        private async Task LoadUserDataAsync()
        {
            try
            {
                _fullUserList = await _userRepository.GetUsersAsync();
                
                int total = _fullUserList.Count;
                int admins = _fullUserList.Count(u => UserRepository.IsAdminRole(u.Role));
                int users = total - admins;

                lblTotalUsers.Text = total.ToString();
                lblAdminCount.Text = admins.ToString();
                lblUserCount.Text = users.ToString();

                ApplyFilterAndSearch();
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载用户数据失败：" + ex.Message, "报错",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ApplyFilterAndSearch()
        {
            if (dgvUsers == null) return;
            string keyword = txtSearch?.Text?.Trim() ?? "";

            var filtered = _fullUserList.AsEnumerable();

            if (_selectedRoleFilter == "Admin")
            {
                filtered = filtered.Where(u => UserRepository.IsAdminRole(u.Role));
            }
            else if (_selectedRoleFilter == "User")
            {
                filtered = filtered.Where(u => !UserRepository.IsAdminRole(u.Role));
            }

            if (!string.IsNullOrEmpty(keyword))
            {
                filtered = filtered.Where(u =>
                    u.Username.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    u.RealName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    u.Role.Contains(keyword, StringComparison.OrdinalIgnoreCase));
            }

            var result = filtered.ToList();
            dgvUsers.ItemsSource = result;
            if (lblBottomSummary != null)
            {
                lblBottomSummary.Text = $"共 {_fullUserList.Count} 名用户 · 当前显示 {result.Count} 名";
            }
        }

        private void RoleFilter_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag)
            {
                _selectedRoleFilter = tag;
                ApplyFilterAndSearch();
            }
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilterAndSearch();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadUserDataAsync();
        }

        // ==================== 抽屉新建/编辑面板 ====================

        private void BtnToggleAddForm_Click(object sender, RoutedEventArgs e)
        {
            _isEditingMode = false;
            _editingUsername = "";
            lblFormTitle.Text = "新建系统用户";
            txtUsername.IsEnabled = true;
            txtUsername.Text = "";
            txtPassword.IsEnabled = true;
            txtPassword.Text = UserRepository.GenerateTemporaryPassword();
            txtRealName.Text = "";
            cmbRole.SelectedItem = "User";
            cmbSite.SelectedIndex = 0;

            bdFormDrawer.Visibility = Visibility.Visible;
            txtUsername.Focus();
        }

        private void BtnCloseForm_Click(object sender, RoutedEventArgs e)
        {
            bdFormDrawer.Visibility = Visibility.Collapsed;
        }

        private void CmbRole_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
        }

        private async void BtnSaveUser_Click(object sender, RoutedEventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text.Trim();
            string realName = txtRealName.Text.Trim();
            string role = cmbRole.SelectedItem?.ToString() ?? "User";
            string siteChoice = cmbSite.SelectedItem?.ToString() ?? "全部厂区 (不限)";
            string assignedSite = siteChoice.StartsWith("全部") ? "" : siteChoice;

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(realName))
            {
                MessageBox.Show("请完整填写登录账号和真实姓名！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnSaveForm.IsEnabled = false;
            try
            {
                if (_isEditingMode)
                {
                    // 更新资料
                    bool success = await _userRepository.UpdateUserAsync(_editingUsername, realName, role, assignedSite);
                    if (success)
                    {
                        MessageBox.Show($"用户【{realName}】资料已更新！", "成功",
                            MessageBoxButton.OK, MessageBoxImage.Information);
                        bdFormDrawer.Visibility = Visibility.Collapsed;
                        await LoadUserDataAsync();
                    }
                }
                else
                {
                    // 新建用户：留空时自动生成 12 位加密随机临时密码
                    if (string.IsNullOrEmpty(password)) password = UserRepository.GenerateTemporaryPassword();

                    bool exists = await _userRepository.IsUsernameExistsAsync(username);
                    if (exists)
                    {
                        MessageBox.Show("该登录账号已存在，请换一个账号名！", "错误",
                            MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }

                    User newUser = new User
                    {
                        Username = username,
                        Password = password,
                        RealName = realName,
                        Role = role,
                        AssignedSite = assignedSite
                    };

                    bool success = await _userRepository.AddUserAsync(newUser);
                    if (success)
                    {
                        MessageBox.Show($"用户【{realName}】创建成功！初始密码为：{password}", "成功",
                            MessageBoxButton.OK, MessageBoxImage.Information);
                        bdFormDrawer.Visibility = Visibility.Collapsed;
                        await LoadUserDataAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存失败：" + ex.Message, "报错",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSaveForm.IsEnabled = true;
            }
        }

        // ==================== 一键快捷新建用户 ====================

        private async void BtnQuickAdd_Click(object sender, RoutedEventArgs e)
        {
            string? name = InputDialog.Show(this, "【一键快捷新建用户】\n请输入员工的真实姓名（系统将自动生成拼音账号与 12 位随机临时密码）：", "");
            if (string.IsNullOrEmpty(name)) return;
            name = name.Trim();

            // 生成简易账号建议
            string suggestedUsername = GeneratePinyinAccount(name);
            string? username = InputDialog.Show(this, $"请确认或修改登录账号：", suggestedUsername);
            if (string.IsNullOrEmpty(username)) return;
            username = username.Trim();

            try
            {
                if (await _userRepository.IsUsernameExistsAsync(username))
                {
                    MessageBox.Show($"登录账号【{username}】已存在，请换一个账号名！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string tempPwd = UserRepository.GenerateTemporaryPassword();
                User u = new User
                {
                    Username = username,
                    Password = tempPwd,
                    RealName = name,
                    Role = "User"
                };

                bool success = await _userRepository.AddUserAsync(u);
                if (success)
                {
                    try { Clipboard.SetText($"{username}\t{tempPwd}"); } catch { }
                    MessageBox.Show($"用户【{name}】已一键创建完成！\n\n登录账号：{username}\n随机临时密码：{tempPwd}\n角色权限：标准用户\n（账号与临时密码已复制到剪贴板，请提醒用户首次登录后尽快修改）",
                        "一键创建成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadUserDataAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("UserManagementWindow.BtnQuickAdd_Click", ex);
                MessageBox.Show("快捷新建用户失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 从资产台账使用人中扫描未开通账号人员，并一键批量开通
        /// </summary>
        private async void BtnImportFromLedger_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var candidates = await _userRepository.GetAssetOwnersWithoutAccountAsync();
                if (candidates.Count == 0)
                {
                    MessageBox.Show("资产台账中的所有设备使用人均已拥有系统登录账号，无需重复开通！", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                string preview = string.Join("、", candidates.Select(c => c.realName).Take(12));
                if (candidates.Count > 12) preview += $" 等共 {candidates.Count} 人";

                MessageBoxResult ask = MessageBox.Show(
                    $"扫描到资产台账中有以下 {candidates.Count} 名设备使用人尚未开通登录账号：\n\n{preview}\n\n是否一键为他们全部批量开通系统登录账号？\n（系统将为每名员工生成独立 12 位随机临时密码，角色为标准用户）",
                    "一键批量生成用户", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (ask != MessageBoxResult.Yes) return;

                var batchList = candidates.Select(c => (c.suggestedUsername, c.realName, "User")).ToList();
                var created = await _userRepository.BatchCreateUsersWithTempPasswordsAsync(batchList);

                if (created.Count > 0)
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("账号\t姓名\t随机临时密码");
                    foreach (var item in created)
                    {
                        sb.AppendLine($"{item.Username}\t{item.RealName}\t{item.TempPassword}");
                    }
                    try { Clipboard.SetText(sb.ToString()); } catch { }

                    string sampleLines = string.Join("\n", created.Take(8).Select(c => $"• {c.RealName} ({c.Username})：{c.TempPassword}"));
                    if (created.Count > 8) sampleLines += $"\n... 其余 {created.Count - 8} 条已完整复制到剪贴板";

                    MessageBox.Show(
                        $"批量开通完成！成功为 {created.Count} 名员工建立了系统登录账号。\n\n{sampleLines}\n\n完整【账号-临时密码】清单已复制到剪贴板，请安全分发并提醒首次登录修改密码。",
                        "批量开通成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("未新增任何账号（可能均已存在）。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                }

                await LoadUserDataAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("UserManagementWindow.BtnImportFromLedger_Click", ex);
                MessageBox.Show("批量开通失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string GeneratePinyinAccount(string chineseName)
        {
            if (string.IsNullOrEmpty(chineseName)) return "user_" + DateTime.Now.ToString("HHmmss");
            // 简单安全字符过滤或生成
            var sb = new StringBuilder();
            foreach (char c in chineseName)
            {
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                {
                    sb.Append(char.ToLower(c));
                }
            }
            if (sb.Length >= 2) return sb.ToString();

            // 如果是纯汉字，生成简易格式 name_xxxx
            return "user_" + Math.Abs(chineseName.GetHashCode() % 10000).ToString("D4");
        }

        // ==================== 表格行内操作 ====================

        private void BtnRowEdit_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is User user)
            {
                _isEditingMode = true;
                _editingUsername = user.Username;
                lblFormTitle.Text = $"编辑用户：{user.RealName} ({user.Username})";
                txtUsername.Text = user.Username;
                txtUsername.IsEnabled = false; // 账号不可更改
                txtPassword.Text = "(密码保持原样不变)";
                txtPassword.IsEnabled = false;
                txtRealName.Text = user.RealName;
                cmbRole.SelectedItem = user.Role;
                cmbSite.SelectedItem = string.IsNullOrWhiteSpace(user.AssignedSite) ? "全部厂区 (不限)" : user.AssignedSite;

                bdFormDrawer.Visibility = Visibility.Visible;
                txtRealName.Focus();
            }
        }

        private async void BtnRowResetPwd_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is User user)
            {
                await DoResetPasswordDefault(user);
            }
        }

        private async void BtnRowDelete_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is User user)
            {
                await DoDeleteUser(user);
            }
        }

        // ==================== 右键操作 ====================

        private User? SelectedUser()
        {
            if (dgvUsers.SelectedItem is User u) return u;
            MessageBox.Show("请先在表格中选中一个用户！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return null;
        }

        private async void MiResetPwdDefault_Click(object sender, RoutedEventArgs e)
        {
            User? u = SelectedUser();
            if (u != null) await DoResetPasswordDefault(u);
        }

        private async void MiResetPwdRandom_Click(object sender, RoutedEventArgs e)
        {
            User? u = SelectedUser();
            if (u == null) return;

            MessageBoxResult ask = MessageBox.Show($"确定要为用户【{u.RealName} ({u.Username})】生成随机临时密码吗？",
                "重置密码", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ask != MessageBoxResult.Yes) return;

            try
            {
                string? temp = await _userRepository.ResetPasswordAsync(u.Username);
                if (temp != null)
                {
                    try { Clipboard.SetText(temp); } catch { }
                    MessageBox.Show($"用户【{u.RealName}】的临时密码已生成：{temp}\n（已复制到剪贴板，请告知用户登录后尽快修改密码）", "重置成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("UserManagementWindow.MiResetPwdRandom_Click", ex);
                MessageBox.Show("重置密码失败：" + ex.Message, "报错", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void MiEditUser_Click(object sender, RoutedEventArgs e)
        {
            User? u = SelectedUser();
            if (u != null)
            {
                _isEditingMode = true;
                _editingUsername = u.Username;
                lblFormTitle.Text = $"编辑用户：{u.RealName} ({u.Username})";
                txtUsername.Text = u.Username;
                txtUsername.IsEnabled = false;
                txtPassword.Text = "(密码保持原样不变)";
                txtPassword.IsEnabled = false;
                txtRealName.Text = u.RealName;
                cmbRole.SelectedItem = u.Role;
                cmbSite.SelectedItem = string.IsNullOrWhiteSpace(u.AssignedSite) ? "全部厂区 (不限)" : u.AssignedSite;

                bdFormDrawer.Visibility = Visibility.Visible;
                txtRealName.Focus();
            }
        }

        private async void MiDeleteUser_Click(object sender, RoutedEventArgs e)
        {
            User? u = SelectedUser();
            if (u != null) await DoDeleteUser(u);
        }

        private async Task DoResetPasswordDefault(User user)
        {
            MessageBoxResult result = MessageBox.Show(
                $"确定要为用户【{user.RealName} ({user.Username})】重置为 12 位随机临时密码吗？",
                "确认重置密码", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes) return;

            try
            {
                string? tempPwd = await _userRepository.ResetPasswordAsync(user.Username);
                if (!string.IsNullOrEmpty(tempPwd))
                {
                    try { Clipboard.SetText(tempPwd); } catch { }
                    MessageBox.Show($"用户【{user.RealName}】的新随机临时密码为：{tempPwd}\n（已复制到剪贴板，请提醒用户登录后尽快修改）", "重置成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("UserManagementWindow.DoResetPasswordDefault", ex);
                MessageBox.Show("重置密码失败：" + ex.Message, "报错", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task DoDeleteUser(User user)
        {
            if (user.Username.Equals(CurrentUser.Username, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("不能删除当前正在登录的管理员账号自己！", "警告",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            MessageBoxResult result = MessageBox.Show(
                $"确定要永久删除用户账号【{user.Username} - {user.RealName}】吗？删除后该员工将无法再登录系统。",
                "删除确认", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;

            try
            {
                bool success = await _userRepository.DeleteUserAsync(user.Username);
                if (success)
                {
                    MessageBox.Show("用户删除成功！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadUserDataAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("删除失败：" + ex.Message, "报错", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}