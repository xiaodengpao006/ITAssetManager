using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// WPF 版入口：单实例保护 → 主题与字体初始化 → 数据库探活与登录 → 主窗口。
    /// 支持命令行模式：ITAssetManager.Wpf.exe --init-db [库名]（退出码 0/1）。
    /// </summary>
    public partial class App : Application
    {
        /// <summary>
        /// 自动化测试/宿主模式标志：为 true 时仅装载全局资源与主题，不执行登录弹窗与主流程阻断
        /// </summary>
        public static bool IsTestMode { get; set; } = false;

        private Mutex? _singleInstanceMutex;
        private long _lastActivityReportMs;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            bool isSmokeOrTest = IsTestMode || AppDomain.CurrentDomain.FriendlyName.Contains("smoke", StringComparison.OrdinalIgnoreCase);
            bool isInitDbCli = e.Args.Length > 0 && string.Equals(e.Args[0], "--init-db", StringComparison.OrdinalIgnoreCase);

            // 桌面交互模式单实例保护（防用户重复双击并发争抢本地配置文件/日志/网络轮询）
            if (!isSmokeOrTest && !isInitDbCli)
            {
                _singleInstanceMutex = new Mutex(true, @"Local\ITAssetManager_Wpf_SingleInstance_Mutex", out bool createdNew);
                if (!createdNew)
                {
                    MessageBox.Show("IT 资产管理系统已在运行中，请切换至已打开的窗口。", "单实例提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    _singleInstanceMutex.Dispose();
                    _singleInstanceMutex = null;
                    Shutdown();
                    return;
                }
            }

            // 全局公文字体族注册（GB/T 9704-1999 规范）
            Resources["FontFamilyDocumentTitle"] = CjkFontResolver.DocumentTitleFontFamily;
            Resources["FontFamilyHeading1"] = CjkFontResolver.Heading1FontFamily;
            Resources["FontFamilyHeading2"] = CjkFontResolver.Heading2FontFamily;
            Resources["FontFamilyDocumentBody"] = CjkFontResolver.DocumentBodyFontFamily;
            Resources["FontFamilyMonospace"] = CjkFontResolver.MonospaceFontFamily;
            Resources["CjkFontFamily"] = CjkFontResolver.DocumentBodyFontFamily;

            // 全局主题系统初始化（加载用户上次保存的主题偏好）
            ITAssetManager.Wpf.Themes.ThemeManager.Initialize();
            ITAssetManager.Wpf.Themes.ThemeManager.ThemeChanged += OnGlobalThemeChanged;

            // 7×24 空闲托管堆温和整理服务 + 节流用户交互探针（30 秒节流一次，零高频开销）
            MemoryReclamationService.StartMonitoring();
            if (!isSmokeOrTest)
            {
                InputManager.Current.PreProcessInput += OnGlobalPreProcessInput;
            }

            // 原生标题栏随全局主题（浅色/暗黑极客）动态自适应
            EventManager.RegisterClassHandler(typeof(Window), Window.LoadedEvent,
                new RoutedEventHandler((sender, _) =>
                {
                    if (sender is Window w && w.IsLoaded)
                    {
                        ApplyThemeTitleBar(w, ITAssetManager.Wpf.Themes.ThemeManager.CurrentTheme);
                    }
                }), true);

            // 全局 Esc = 关闭弹窗：所有功能窗口按 Esc 即可关闭（主窗口、登录页、导出进度框除外）
            EventManager.RegisterClassHandler(typeof(Window), Keyboard.PreviewKeyDownEvent,
                new KeyEventHandler(OnWindowEscToClose), true);

            // 全局鼠标侧键与导航指令支持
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

            // 自动化冒烟测试或宿主模式：仅需资源字典与主题注册
            if (isSmokeOrTest)
            {
                return;
            }

            // 命令行模式：仅初始化数据库后退出（部署脚本用）
            if (isInitDbCli)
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
            catch (Exception ex)
            {
                AppLogger.Warn("App.OnStartup 加载自定义连接串失败", ex);
            }

            // 数据库连接池后台提前预热（消除首次查询的 TCP 握手与 TLS 协商冷启动延迟）
            _ = Task.Run(SqlHelper.WarmupPoolAsync);

            // 极速秒启：直接展现登录窗口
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

        private void OnGlobalPreProcessInput(object sender, PreProcessInputEventArgs e)
        {
            long now = Environment.TickCount64;
            if (now - _lastActivityReportMs >= 30_000)
            {
                _lastActivityReportMs = now;
                MemoryReclamationService.RecordUserActivity();
            }
        }

        private static void OnGlobalThemeChanged(ITAssetManager.Wpf.Themes.AppTheme theme)
        {
            if (Current?.Windows == null) return;
            foreach (Window w in Current.Windows)
            {
                if (w.IsLoaded) ApplyThemeTitleBar(w, theme);
            }
        }

        [LibraryImport("dwmapi.dll")]
        private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        /// <summary>原生标题栏深浅色联动（DWMWA_USE_IMMERSIVE_DARK_MODE，Win10 1809+）</summary>
        private static void ApplyThemeTitleBar(Window window, ITAssetManager.Wpf.Themes.AppTheme theme)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).EnsureHandle();
                if (hwnd == IntPtr.Zero) return;
                int enabled = theme == ITAssetManager.Wpf.Themes.AppTheme.CyberDark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int));
                DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));
            }
            catch { /* 旧系统不支持时静默 */ }
        }

        /// <summary>全局 Esc 关闭弹窗；主窗口/登录页/进度框除外，下拉框展开时不拦截</summary>
        private static void OnWindowEscToClose(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape || e.Handled) return;
            if (sender is not Window win) return;
            if (ReferenceEquals(win, Application.Current.MainWindow)) return;
            if (win is LoginWindow or ProgressDialog) return;
            if (Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true }) return;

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

        private static int _isShowingUnhandledError = 0;

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            AppLogger.Error("未捕获异常", e.Exception);
            AppLogger.Flush();

            // 致命内存/进程状态损坏异常不吞没，避免进程带伤运行破坏数据
            if (e.Exception is OutOfMemoryException or AccessViolationException)
            {
                e.Handled = false;
                return;
            }

            e.Handled = true;

            // 原子防重入互斥：防止 Layout/Measure 渲染异常引发连续级联弹窗
            if (Interlocked.CompareExchange(ref _isShowingUnhandledError, 1, 0) != 0) return;
            try
            {
                MessageBox.Show($"系统发生未捕获异常：\n{e.Exception.Message}\n（错误详情已记录到 {AppLogger.LogFilePath}）", "系统防护",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _ = Task.Delay(1000).ContinueWith(_ => Interlocked.Exchange(ref _isShowingUnhandledError, 0), TaskScheduler.Default);
            }
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
            {
                AppLogger.Error("致命异常", ex);
                AppLogger.Flush();
                // 仅在 STA UI 线程直接弹窗；后台致命崩溃禁止跨线程同步弹窗以防死锁
                if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
                {
                    try
                    {
                        MessageBox.Show($"发生严重的底层异常：\n{ex.Message}\n（错误详情已记录到 {AppLogger.LogFilePath}）", "致命报错",
                            MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    catch { }
                }
            }
        }

        private void TaskScheduler_UnobservedTaskException(object? sender, System.Threading.Tasks.UnobservedTaskExceptionEventArgs e)
        {
            AppLogger.Error("后台任务未捕获异常", e.Exception);
            e.SetObserved(); // 标记为已观察，阻断 GC 回收 Task 终结器导致的进程崩溃
        }

        /// <summary>
        /// 应用退出：停止后台回收探针、退订全局事件、释放单实例互斥量并强制落盘关闭日志流。
        /// </summary>
        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                ITAssetManager.Wpf.Themes.ThemeManager.ThemeChanged -= OnGlobalThemeChanged;
                InputManager.Current.PreProcessInput -= OnGlobalPreProcessInput;
            }
            catch { }

            MemoryReclamationService.StopMonitoring();
            AppLogger.Shutdown();

            if (_singleInstanceMutex != null)
            {
                try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
            }
            base.OnExit(e);
        }
    }
}
