using Microsoft.Data.SqlClient;
using Sunny.UI;
using System;
using System.Data;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormLogin : UIForm
    {
        public FormLogin()
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 13]

            this.StartPosition = FormStartPosition.CenterScreen;
            this.Text = "BGX IT 资产管理系统 - 系统登录";

            // 🌟 设置默认响应按键：回车键直接触发登录，Esc 直接退出
            this.AcceptButton = btnLogin;
            this.CancelButton = btnCancel;
        }

        private async void btnLogin_Click(object sender, EventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text.Trim();

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("请输入账号和密码！", "提示");
                return;
            }

            btnLogin.Enabled = false;
            btnLogin.Text = "登录中...";

            try
            {
                DataTable dt = await Task.Run(() =>
                {
                    string sql = "SELECT * FROM Users WHERE Username = @user AND Password = @pwd";
                    SqlParameter[] parameters = new SqlParameter[]
                    {
                        new SqlParameter("@user", username),
                        new SqlParameter("@pwd", password)
                    };

                    return SqlHelper.ExecuteTable(sql, parameters);
                });

                if (dt != null && dt.Rows.Count > 0)
                {
                    DataRow row = dt.Rows[0];

                    CurrentUser.Username = row["Username"].ToString();
                    CurrentUser.RealName = row["Real_Name"]?.ToString() ?? username;
                    CurrentUser.Role = row["Role"]?.ToString() ?? "User";

                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
                else
                {
                    MessageBox.Show("账号或密码错误，请重新输入！", "登录失败");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("登录过程发生错误：" + ex.Message, "系统错误");
            }
            finally
            {
                btnLogin.Enabled = true;
                btnLogin.Text = "登 录";
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }
    }
}