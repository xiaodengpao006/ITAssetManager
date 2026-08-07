using System;
using System.Threading;
using System.Windows.Forms;

namespace ITAssetManager
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 🌟 1. 拦截 UI 线程未捕获的异常
            Application.ThreadException += new ThreadExceptionEventHandler(Application_ThreadException);

            // 🌟 2. 拦截非 UI 线程未捕获的异常
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CurrentDomain_UnhandledException);

            // 启动登录窗口，验证通过后再进入 Form1
            FormLogin login = new FormLogin();
            if (login.ShowDialog() == DialogResult.OK)
            {
                Application.Run(new Form1());
            }
        }

        private static void Application_ThreadException(object sender, ThreadExceptionEventArgs e)
        {
            MessageBox.Show($"系统发生未捕获异常：\n{e.Exception.Message}", "系统防护", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Exception ex = e.ExceptionObject as Exception;
            MessageBox.Show($"发生严重的底层异常：\n{ex?.Message}", "致命报错", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
