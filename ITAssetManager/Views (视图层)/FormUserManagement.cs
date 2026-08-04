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

            this.Text = "系统用户与权限管理中心 (Admin 专属)";
            this.StartPosition = FormStartPosition.CenterParent;
            this.Width = 850;
            this.Height = 500;
        }

        private void FormUserManagement_Load(object sender, EventArgs e)
        {
            cmbRole.Items.Clear();
            cmbRole.Items.Add("User");
            cmbRole.Items.Add("Admin");
            cmbRole.SelectedIndex = 0;

            LoadUserData();
        }

        private void LoadUserData()
        {
            try
            {
                string sql = "SELECT User_ID AS '用户ID', Username AS '登录账号', Real_Name AS '真实姓名', Role AS '角色权限' FROM Users ORDER BY User_ID DESC";
                DataTable dt = SqlHelper.ExecuteTable(sql);
                dgvUsers.DataSource = dt;

                if (dgvUsers.Columns.Count > 0 && dgvUsers.Columns.Contains("真实姓名"))
                {
                    dgvUsers.Columns["真实姓名"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载用户数据失败：" + ex.Message, "报错");
            }
        }

        private void btnAddUser_Click(object sender, EventArgs e)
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

            try
            {
                string checkSql = "SELECT COUNT(*) FROM Users WHERE Username = @user";
                DataTable dtCheck = SqlHelper.ExecuteTable(checkSql, new SqlParameter("@user", username));

                if (Convert.ToInt32(dtCheck.Rows[0][0]) > 0)
                {
                    MessageBox.Show("该登录账号已存在，请换一个账号名！", "错误");
                    return;
                }

                string insertSql = "INSERT INTO Users (Username, Password, Real_Name, Role) VALUES (@user, @pwd, @realName, @role)";
                SqlParameter[] parameters = new SqlParameter[]
                {
                    new SqlParameter("@user", username),
                    new SqlParameter("@pwd", password),
                    new SqlParameter("@realName", realName),
                    new SqlParameter("@role", role)
                };

                int rows = SqlHelper.ExecuteNonQuery(insertSql, parameters);
                if (rows > 0)
                {
                    MessageBox.Show($"用户【{realName}】创建成功！", "成功");
                    txtUsername.Clear();
                    txtPassword.Clear();
                    txtRealName.Clear();
                    LoadUserData();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("创建用户失败：" + ex.Message, "报错");
            }
        }

        // 🌟 补全异常保护
        private void btnResetPwd_Click(object sender, EventArgs e)
        {
            if (dgvUsers.CurrentRow == null)
            {
                MessageBox.Show("请先在表格中选中需要重置密码的用户！", "提示");
                return;
            }

            string targetUser = dgvUsers.CurrentRow.Cells["登录账号"].Value.ToString();
            string realName = dgvUsers.CurrentRow.Cells["真实姓名"].Value.ToString();

            DialogResult result = MessageBox.Show($"确定要将用户【{realName} ({targetUser})】的密码重置为 123456 吗？", "确认重置", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                try
                {
                    string updateSql = "UPDATE Users SET Password = '123456' WHERE Username = @user";
                    SqlHelper.ExecuteNonQuery(updateSql, new SqlParameter("@user", targetUser));
                    MessageBox.Show($"用户【{realName}】的密码已重置为：123456", "成功");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("重置密码失败：" + ex.Message, "报错");
                }
            }
        }

        // 🌟 补全异常保护
        private void btnDeleteUser_Click(object sender, EventArgs e)
        {
            if (dgvUsers.CurrentRow == null)
            {
                MessageBox.Show("请先选中需要删除的用户！", "提示");
                return;
            }

            string targetUser = dgvUsers.CurrentRow.Cells["登录账号"].Value.ToString();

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
                    string deleteSql = "DELETE FROM Users WHERE Username = @user";
                    SqlHelper.ExecuteNonQuery(deleteSql, new SqlParameter("@user", targetUser));
                    MessageBox.Show("用户删除成功！", "提示");
                    LoadUserData();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("删除用户失败：" + ex.Message, "报错");
                }
            }
        }
    }
}