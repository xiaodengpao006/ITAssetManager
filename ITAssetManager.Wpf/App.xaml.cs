using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// WPF 版入口：数据库初始化（自动建库建表）→ 登录 → 主窗口。
    /// 支持命令行模式：ITAssetManager.Wpf.exe --init-db [库名]（退出码 0/1）。
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 全局中文字体（共享回退链，图表与 WPF 控件同源，见 CjkFontResolver）：
            // 必须在任何窗口渲染前注册，App.xaml 的 Window/Control/TextBlock 隐式样式经
            // DynamicResource 引用（单点维护，不再在 XAML 里硬编码字体串）。
            Resources["CjkFontFamily"] = CjkFontResolver.WpfFontFamily;

            // 全局主题系统初始化（加载用户上次保存的主题偏好）
            ITAssetManager.Wpf.Themes.ThemeManager.Initialize();

            // 系统级浅色：所有窗口加载后强制浅色原生标题栏（与浅色主题一致，避免内容浅色 + 标题栏深色的割裂）
            EventManager.RegisterClassHandler(typeof(Window), Window.LoadedEvent,
                new RoutedEventHandler((_, _) =>
                {
                    if (System.Windows.Application.Current?.Windows != null)
                    {
                        foreach (Window w in System.Windows.Application.Current.Windows)
                        {
                            if (w.IsLoaded) ApplyLightTitleBar(w);
                        }
                    }
                }), true);

            // 全局 Esc = 关闭弹窗：所有功能窗口按 Esc 即可关闭（无需点「关闭/取消」按钮）。
            // 例外：主窗口自有「取消选中」语义；登录页保留自身行为；下拉框展开时只收起下拉不关窗。
            EventManager.RegisterClassHandler(typeof(Window), Keyboard.PreviewKeyDownEvent,
                new KeyEventHandler(OnWindowEscToClose), true);

            // 未捕获异常兜底（UI 调度器 + 应用程序域 + 异步任务调度器）
            DispatcherUnhandledException += App_DispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;

            // 命令行模式：仅初始化数据库后退出（部署脚本用）
            if (e.Args.Length > 0 && string.Equals(e.Args[0], "--init-db", StringComparison.OrdinalIgnoreCase))
            {
                string? dbArg = e.Args.Length > 1 ? e.Args[1] : null;
                Environment.Exit(DatabaseInitializer.EnsureDatabase(dbArg) ? 0 : 1);
            }

            // 启动前自动初始化数据库（幂等；新机器装好 SQL Server 后直接运行即可自动建库建表）
            if (!DatabaseInitializer.EnsureDatabase())
            {
                AppLogger.Error("数据库初始化失败（详见 Logs\\error.log）");
                MessageBox.Show("数据库初始化失败！\n请确认本机已安装并启动 SQL Server，且连接配置正确。\n程序将继续启动，登录时将再次尝试连接。\n（错误详情已记录到 Logs\\error.log）",
                    "数据库初始化", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            // 登录 → 主窗口
            LoginWindow login = new LoginWindow();
            if (login.ShowDialog() == true)
            {
                MainWindow main = new MainWindow();
                main.Show();
            }
            else
            {
                Shutdown();
            }
        }

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        /// <summary>强制浅色原生标题栏：关闭沉浸式暗色模式（DWMWA_USE_IMMERSIVE_DARK_MODE，Win10 1809+）</summary>
        private static void ApplyLightTitleBar(Window window)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).EnsureHandle();
                if (hwnd == IntPtr.Zero) return;
                int enabled = 0; // 0 = 禁用暗色标题栏（浅色）
                DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int));
                DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));
            }
            catch { /* 旧系统不支持时静默 */ }
        }

        /// <summary>全局 Esc 关闭弹窗；主窗口/登录页除外，下拉框展开时不拦截</summary>
        private static void OnWindowEscToClose(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || e.Handled) return;
            if (sender is not Window win) return;
            if (ReferenceEquals(win, Application.Current.MainWindow)) return; // 主窗口 Esc 已有「取消选中」语义
            if (win is LoginWindow) return; // 登录页按 Esc 不关闭（避免误触退出应用）
            if (Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true }) return; // 收起下拉而非关窗

            e.Handled = true;
            win.Close();
        }

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            AppLogger.Error("未捕获异常", e.Exception); // 落盘保留堆栈，弹窗只给用户摘要
            MessageBox.Show($"系统发生未捕获异常：\n{e.Exception.Message}\n（错误详情已记录到 Logs\\error.log）", "系统防护",
                MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
            {
                AppLogger.Error("致命异常", ex);
                MessageBox.Show($"发生严重的底层异常：\n{ex.Message}\n（错误详情已记录到 Logs\\error.log）", "致命报错",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void TaskScheduler_UnobservedTaskException(object? sender, System.Threading.Tasks.UnobservedTaskExceptionEventArgs e)
        {
            AppLogger.Error("后台任务未捕获异常", e.Exception);
            e.SetObserved(); // 标记为已观察，阻断 GC 回收 Task 终结器导致的进程崩溃
        }
    }
}
