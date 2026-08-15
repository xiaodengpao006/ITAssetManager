using Microsoft.Data.SqlClient;
using Sunny.UI;
using System;
using System.Data;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormUserManagement : UIForm
    {
        public FormUserManagement()
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 15]
            UITheme.StyleCard(pnlCard); // 白色圆角卡片

            this.Text = "系统用户与权限管理中心 (Admin 专属)";
            this.StartPosition = FormStartPosition.CenterParent;
        }

        private readonly UserRepository _userRepository = new UserRepository();

        private async void FormUserManagement_Load(object sender, EventArgs e)
        {
            cmbRole.Items.Clear();
            cmbRole.Items.Add("User");
            cmbRole.Items.Add("Admin");
            cmbRole.SelectedIndex = 0;

            await LoadUserDataAsync();
        }

        private async Task LoadUserDataAsync()
        {
            try
            {
                List<User> userList = await _userRepository.GetUsersAsync();
                dgvUsers.DataSource = userList;

                if (dgvUsers.Columns.Count > 0 && dgvUsers.Columns.Contains("RealName"))
                {
                    dgvUsers.Columns["RealName"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载用户数据失败：" + ex.Message, "报错");
            }
        }

        private async void btnAddUser_Click(object sender, EventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text.Trim();
            string realName = txtRealName.Text.Trim();
            string role = cmbRole.Text;

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password) || string.IsNullOrEmpty(realName))
            {
                MessageBox.Show("请完整填写账号、密码和真实姓名！", "提示");
                return;
            }

            btnAddUser.Enabled = false;

            try
            {
                bool exists = await _userRepository.IsUsernameExistsAsync(username);
                if (exists)
                {
                    MessageBox.Show("该登录账号已存在，请换一个账号名！", "错误");
                    return;
                }

                User newUser = new User
                {
                    Username = username,
                    Password = password,
                    RealName = realName,
                    Role = role
                };

                bool success = await _userRepository.AddUserAsync(newUser);
                if (success)
                {
                    MessageBox.Show($"用户【{realName}】创建成功！", "成功");
                    txtUsername.Clear();
                    txtPassword.Clear();
                    txtRealName.Clear();
                    await LoadUserDataAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("创建用户失败：" + ex.Message, "报错");
            }
            finally
            {
                btnAddUser.Enabled = true;
            }
        }

        private async void btnResetPwd_Click(object sender, EventArgs e)
        {
            if (dgvUsers.CurrentRow == null)
            {
                MessageBox.Show("请先在表格中选中需要重置密码的用户！", "提示");
                return;
            }

            string targetUser = dgvUsers.CurrentRow.Cells["登录账号"].Value?.ToString() ?? "";
            string realName = dgvUsers.CurrentRow.Cells["真实姓名"].Value?.ToString() ?? "";

            DialogResult result = MessageBox.Show($"确定要将用户【{realName} ({targetUser})】的密码重置为 123456 吗？", "确认重置", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                try
                {
                    bool success = await _userRepository.ResetPasswordAsync(targetUser);
                    if (success)
                    {
                        MessageBox.Show($"用户【{realName}】的密码已重置为：123456", "成功");
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("重置密码失败：" + ex.Message, "报错");
                }
            }
        }

        private async void btnDeleteUser_Click(object sender, EventArgs e)
        {
            if (dgvUsers.CurrentRow == null)
            {
                MessageBox.Show("请先选中需要删除的用户！", "提示");
                return;
            }

            string targetUser = dgvUsers.CurrentRow.Cells["登录账号"].Value?.ToString() ?? "";

            if (targetUser.Equals(CurrentUser.Username, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("不能删除当前正在登录的管理员账号自己！", "警告", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                return;
            }

            DialogResult result = MessageBox.Show($"确定要永久删除用户账号【{targetUser}】吗？", "删除确认", MessageBoxButtons.YesNo, MessageBoxIcon.Error);

            if (result == DialogResult.Yes)
            {
                try
                {
                    bool success = await _userRepository.DeleteUserAsync(targetUser);
                    if (success)
                    {
                        MessageBox.Show("用户删除成功！", "提示");
                        await LoadUserDataAsync();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("删除用户失败：" + ex.Message, "报错");
                }
            }
        }
    }
}