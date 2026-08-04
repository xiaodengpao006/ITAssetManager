using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Threading.Tasks; // 引入异步命名空间
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormLogin : Form
    {
        public FormLogin()
        {
            InitializeComponent();
            this.StartPosition = FormStartPosition.CenterScreen; // 居中显示
            this.Text = "BGX IT 资产管理系统 - 系统登录";
        }

        // 🌟 异步登录按钮点击事件（严格匹配 txtUsername、txtPassword、Real_Name）
        private async void btnLogin_Click(object sender, EventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text.Trim();

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("请输入账号和密码！", "提示");
                return;
            }

            // 1. 改变按钮状态给用户实时反馈，防止重复点击
            btnLogin.Enabled = false;
            btnLogin.Text = "登录中...";

            try
            {
                // 2. 使用 Task.Run 异步连接数据库，UI 线程绝不卡顿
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

                    // 核心：登录成功，将用户信息存入 CurrentUser 记忆库
                    CurrentUser.Username = row["Username"].ToString();
                    CurrentUser.RealName = row["Real_Name"]?.ToString() ?? username; // 精准匹配 Real_Name
                    CurrentUser.Role = row["Role"]?.ToString() ?? "User";

                    MessageBox.Show("登录成功！");

                    this.DialogResult = DialogResult.OK; // 标记登录成功
                    this.Close(); // 关闭登录界面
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
                // 恢复按钮状态
                btnLogin.Enabled = true;
                btnLogin.Text = "登 录";
            }
        }

        // 取消按钮点击事件
        private void btnCancel_Click(object sender, EventArgs e)
        {
            Application.Exit(); // 直接退出程序
        }

        private void label2_Click(object sender, EventArgs e)
        {

        }

        private void FormLogin_Load(object sender, EventArgs e)
        {

        }
    }
}