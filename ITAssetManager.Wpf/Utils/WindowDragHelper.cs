using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// Excel / Office 365 级原生物理拖拽与全标题栏自适应调度器：
    /// 1. 支持在任何界面顶栏、模块主标头空白区随手点击即自由拖拽视窗；
    /// 2. 彻底解决最大化下拉脱离（Un-maximize on Drag）顿挫跳动问题：按按下时的水平百分比平滑解脱与跟手居中；
    /// 3. 支持顶栏任意空白处双击自适应切换【最大化 / 向下还原】；
    /// 4. 移交 Windows DWM 操作系统级 WM_NCLBUTTONDOWN + HTCAPTION 硬件加速模态循环，
    ///    100% 触发 Windows 11 Aero Snap 分屏边缘吸附、Aero Shake 甩动最小化与多屏自适应 DPI 漫游。
    /// </summary>
    public static class WindowDragHelper
    {
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        public static readonly DependencyProperty EnableDragProperty =
            DependencyProperty.RegisterAttached(
                "EnableDrag",
                typeof(bool),
                typeof(WindowDragHelper),
                new PropertyMetadata(false, OnEnableDragChanged));

        public static bool GetEnableDrag(UIElement element) => (bool)element.GetValue(EnableDragProperty);
        public static void SetEnableDrag(UIElement element, bool value) => element.SetValue(EnableDragProperty, value);

        public static readonly DependencyProperty IsCloseButtonProperty =
            DependencyProperty.RegisterAttached(
                "IsCloseButton",
                typeof(bool),
                typeof(WindowDragHelper),
                new PropertyMetadata(false, OnIsCloseButtonChanged));

        public static bool GetIsCloseButton(UIElement element) => (bool)element.GetValue(IsCloseButtonProperty);
        public static void SetIsCloseButton(UIElement element, bool value) => element.SetValue(IsCloseButtonProperty, value);

        private static void OnIsCloseButtonChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is System.Windows.Controls.Primitives.ButtonBase btn)
            {
                if ((bool)e.NewValue)
                    btn.Click += CloseButton_Click;
                else
                    btn.Click -= CloseButton_Click;
            }
        }

        private static void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is DependencyObject dep)
            {
                Window.GetWindow(dep)?.Close();
            }
        }

        private static void OnEnableDragChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is UIElement element)
            {
                if ((bool)e.NewValue)
                {
                    element.MouseLeftButtonDown += Element_MouseLeftButtonDown;
                }
                else
                {
                    element.MouseLeftButtonDown -= Element_MouseLeftButtonDown;
                }
            }
        }

        public static void Element_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // 忽略交互控件（按钮、输入框、下拉框、滑块等），仅响应空白区与纯文本/修饰区
            if (IsInteractiveControl(e.OriginalSource as DependencyObject))
            {
                return;
            }

            if (sender is not DependencyObject dep) return;
            var window = Window.GetWindow(dep);
            if (window == null) return;

            // 1. 双击任意空白区：切换最大化与向下还原
            if (e.ClickCount == 2)
            {
                if (window.ResizeMode != ResizeMode.NoResize)
                {
                    window.WindowState = window.WindowState == WindowState.Maximized
                        ? WindowState.Normal
                        : WindowState.Maximized;
                    e.Handled = true;
                    return;
                }
            }

            // 2. 拖拽开始：单指左键按下
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                // 若当前为最大化状态：像 Excel 一样按相对比例平滑还原并立即保持拖动
                if (window.WindowState == WindowState.Maximized)
                {
                    if (GetCursorPos(out var pt))
                    {
                        double ratioX = (double)pt.X / Math.Max(1, window.ActualWidth);

                        // 临时退回正常态
                        window.WindowState = WindowState.Normal;

                        // 根据比例重置 Left，使鼠标依然悬停在窗口刚才按住的相对位置
                        double restoreWidth = window.RestoreBounds.Width > 0 ? window.RestoreBounds.Width : window.ActualWidth;
                        double newLeft = pt.X - (restoreWidth * ratioX);
                        double newTop = Math.Max(0, pt.Y - 20);

                        window.Left = Math.Max(0, newLeft);
                        window.Top = newTop;
                    }
                }

                // 3. 移交 Windows DWM 硬件加速原生拖拽循环（彻底达到 Excel 的物理质感与 Aero Snap 贴靠）
                var helper = new WindowInteropHelper(window);
                if (helper.Handle != IntPtr.Zero)
                {
                    ReleaseCapture();
                    SendMessage(helper.Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
                    e.Handled = true;
                }
            }
        }

        private static bool IsInteractiveControl(DependencyObject? source)
        {
            while (source != null)
            {
                if (source is System.Windows.Controls.Primitives.ButtonBase
                    or System.Windows.Controls.TextBox
                    or System.Windows.Controls.ComboBox
                    or System.Windows.Controls.PasswordBox
                    or System.Windows.Controls.CheckBox
                    or System.Windows.Controls.RadioButton
                    or System.Windows.Controls.ListBox
                    or System.Windows.Controls.DataGrid
                    or System.Windows.Controls.Primitives.ScrollBar
                    or System.Windows.Controls.Primitives.Thumb
                    or System.Windows.Controls.Slider
                    or System.Windows.Controls.Menu
                    or System.Windows.Controls.MenuItem)
                {
                    return true;
                }
                source = VisualTreeHelper.GetParent(source);
            }
            return false;
        }
    }
}
