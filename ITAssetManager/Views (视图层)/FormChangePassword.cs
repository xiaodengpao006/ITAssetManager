using Microsoft.Data.SqlClient;
using Sunny.UI;
using System;
using System.Data;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormChangePassword : UIForm
    {
        public FormChangePassword()
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 9]

            this.Text = "修改个人登录密码";
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            string oldPwd = txtOldPassword.Text.Trim();
            string newPwd = txtNewPassword.Text.Trim();
            string confirmPwd = txtConfirmPassword.Text.Trim();

            // 1. 基础校验
            if (string.IsNullOrEmpty(oldPwd) || string.IsNullOrEmpty(newPwd))
            {
                MessageBox.Show("旧密码和新密码不能为空！", "提示");
                return;
            }

            if (newPwd != confirmPwd)
            {
                MessageBox.Show("两次输入的【新密码】不一致，请重新输入！", "提示");
                return;
            }

            // 2. 校验旧密码是否正确
            string checkSql = "SELECT COUNT(*) FROM Users WHERE Username = @user AND Password = @oldPwd";
            SqlParameter[] checkParams = new SqlParameter[]
            {
                new SqlParameter("@user", CurrentUser.Username),
                new SqlParameter("@oldPwd", oldPwd)
            };

            DataTable dt = SqlHelper.ExecuteTable(checkSql, checkParams);
            if (Convert.ToInt32(dt.Rows[0][0]) == 0)
            {
                MessageBox.Show("【原密码】输入错误，请重新确认！", "错误");
                return;
            }

            // 3. 执行密码更新
            string updateSql = "UPDATE Users SET Password = @newPwd WHERE Username = @user";
            SqlParameter[] updateParams = new SqlParameter[]
            {
                new SqlParameter("@newPwd", newPwd),
                new SqlParameter("@user", CurrentUser.Username)
            };

            try
            {
                int rows = SqlHelper.ExecuteNonQuery(updateSql, updateParams);
                if (rows > 0)
                {
                    MessageBox.Show("密码修改成功！下次登录请使用新密码。", "成功");
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("密码修改失败：" + ex.Message, "报错");
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void FormChangePassword_Load(object sender, EventArgs e)
        {

        }
    }
}