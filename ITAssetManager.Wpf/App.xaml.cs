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
        /// <summary>
        /// 自动化测试/宿主模式标志：为 true 时仅装载全局资源与主题，不执行登录弹窗与主流程阻断
        /// </summary>
        public static bool IsTestMode { get; set; } = false;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 全局公文字体族注册（GB/T 9704-1999 规范）
            Resources["FontFamilyDocumentTitle"] = CjkFontResolver.DocumentTitleFontFamily;
            Resources["FontFamilyHeading1"] = CjkFontResolver.Heading1FontFamily;
            Resources["FontFamilyHeading2"] = CjkFontResolver.Heading2FontFamily;
            Resources["FontFamilyDocumentBody"] = CjkFontResolver.DocumentBodyFontFamily;
            Resources["FontFamilyMonospace"] = CjkFontResolver.MonospaceFontFamily;
            Resources["CjkFontFamily"] = CjkFontResolver.DocumentBodyFontFamily;

            // 全局主题系统初始化（加载用户上次保存的主题偏好）
            ITAssetManager.Wpf.Themes.ThemeManager.Initialize();

            // 7×24 内存与显存长期挂机物理回收中枢启动
            MemoryReclamationService.StartMonitoring();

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

            // 全局鼠标侧键与导航指令支持：
            // 侧键1 (XButton1 / 后退键)：主窗口触发「返回上一层工作台/关闭抽屉」，子窗口触发「返回上一层/关闭弹窗」。
            // 侧键2 (XButton2 / 前进键)：主窗口触发「前进至下一工作台」。
            EventManager.RegisterClassHandler(typeof(Window), Mouse.PreviewMouseUpEvent,
                new MouseButtonEventHandler(OnGlobalWindowMouseUp), true);

            CommandManager.RegisterClassCommandBinding(typeof(Window),
                new CommandBinding(NavigationCommands.BrowseBack, OnGlobalBrowseBack));
            CommandManager.RegisterClassCommandBinding(typeof(Window),
                new CommandBinding(NavigationCommands.BrowseForward, OnGlobalBrowseForward));

            // 未捕获异常兜底（UI 调度器 + 应用程序域 + 异步任务调度器）
            DispatcherUnhandledException += App_DispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;

            // 自动化冒烟测试或宿主模式：仅需资源字典与主题注册，无需启动建库探活与登录弹窗阻断进程
            if (IsTestMode || AppDomain.CurrentDomain.FriendlyName.Contains("smoke", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // 命令行模式：仅初始化数据库后退出（部署脚本用）
            if (e.Args.Length > 0 && string.Equals(e.Args[0], "--init-db", StringComparison.OrdinalIgnoreCase))
            {
                string? dbArg = e.Args.Length > 1 ? e.Args[1] : null;
                Environment.Exit(DatabaseInitializer.EnsureDatabase(dbArg) ? 0 : 1);
            }

            // 若用户在登录界面配置过自定义连接串，提前载入并应用
            try
            {
                var savedPrefs = ITAssetManager.Wpf.Services.LoginPreferencesService.Load();
                if (!string.IsNullOrWhiteSpace(savedPrefs.CustomConnectionString))
                {
                    SqlHelper.UpdateConnectionString(savedPrefs.CustomConnectionString);
                }
            }
            catch { /* 静默回退 */ }

            // 数据库连接池后台提前预热（消除首次查询的 TCP 握手与 TLS 协商冷启动延迟）
            _ = Task.Run(SqlHelper.WarmupPoolAsync);

            // 极速秒启：直接展现登录窗口（数据库探活在 LoginWindow 后台异步并行执行，彻底消除启动白屏与等待）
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

        private static void OnGlobalWindowMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.XButton1)
            {
                if (HandleWindowBack(sender as Window))
                {
                    e.Handled = true;
                }
            }
            else if (e.ChangedButton == MouseButton.XButton2)
            {
                if (HandleWindowForward(sender as Window))
                {
                    e.Handled = true;
                }
            }
        }

        private static void OnGlobalBrowseBack(object sender, ExecutedRoutedEventArgs e)
        {
            if (HandleWindowBack(sender as Window))
            {
                e.Handled = true;
            }
        }

        private static void OnGlobalBrowseForward(object sender, ExecutedRoutedEventArgs e)
        {
            if (HandleWindowForward(sender as Window))
            {
                e.Handled = true;
            }
        }

        private static bool HandleWindowBack(Window? win)
        {
            if (win == null) return false;

            // 1. 若为主窗口，由主窗口完备的路由器执行后退（关闭抽屉/工作台历史栈）
            if (win is MainWindow mainWin)
            {
                return mainWin.HandleNavigateBack();
            }

            // 2. 登录窗口不响应鼠标侧键关闭，避免误触退出程序
            if (win is LoginWindow) return false;

            // 3. 正在展开的下拉框先收起
            if (Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true } cb)
            {
                cb.IsDropDownOpen = false;
                return true;
            }

            // 4. 其余子窗口与对话框（标签中心、排障手册编辑、大图查看器、设备详情等），后退键代表「返回上一层/关闭弹窗」
            try
            {
                win.Close();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool HandleWindowForward(Window? win)
        {
            if (win is MainWindow mainWin)
            {
                return mainWin.HandleNavigateForward();
            }
            return false;
        }

        private static bool _isShowingUnhandledError = false;

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            AppLogger.Error("未捕获异常", e.Exception); // 落盘保留堆栈，弹窗只给用户摘要
            e.Handled = true;

            // 防重入互斥锁：防止在 MeasureOverride/Layout 渲染异常时模态消息泵引发阶梯式连续级联弹窗
            if (_isShowingUnhandledError) return;
            _isShowingUnhandledError = true;
            try
            {
                MessageBox.Show($"系统发生未捕获异常：\n{e.Exception.Message}\n（错误详情已记录到 Logs\\error.log）", "系统防护",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _ = System.Threading.Tasks.Task.Delay(1000).ContinueWith(_ => _isShowingUnhandledError = false);
            }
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

        /// <summary>
        /// 应用退出：强制将缓冲日志落盘，避免最后不足阈值（FlushEveryNWrites）的日志丢失。
        /// </summary>
        protected override void OnExit(ExitEventArgs e)
        {
            AppLogger.Flush();
            base.OnExit(e);
        }
    }
}
