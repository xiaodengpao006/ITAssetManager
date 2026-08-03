using System;
using System.Windows.Forms;

namespace ITAssetManager
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 🌟 1. 先弹出登录界面
            FormLogin loginForm = new FormLogin();

            // 🌟 2. 只有当登录成功 (DialogResult.OK) 时，才正式启动主界面 Form1
            if (loginForm.ShowDialog() == DialogResult.OK)
            {
                Application.Run(new Form1());
            }
        }
    }
}