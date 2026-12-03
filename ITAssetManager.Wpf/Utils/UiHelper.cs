using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 为对话框窗口统一初始化 Owner，从而使 WindowStartupLocation=CenterOwner 生效。
    /// 并提供统一的 DataGrid 双击交互与列宽自适应辅助。
    /// </summary>
    public static class UiHelper
    {
        /// <summary>
        /// 安全设置窗口 Owner。
        /// 针对 SPA 工作台容器架构中，子窗口由 WorkbenchHost 仅提取 Content 而未真正 Show()，
        /// 若将此类未显示的窗口直接设为其他窗口的 Owner，WPF 会抛出 InvalidOperationException:
        /// "无法将 Owner 属性设置为之前未显示的 Window"。
        /// 本方法自动安全检测并回退到主窗口或置空，并确保居中显示，彻底杜绝崩溃。
        /// </summary>
        public static void SetSafeOwner(this Window window, Window? preferredOwner = null)
        {
            if (window == null) return;

            // 防御性清理：如果当前 window.Owner 已被错误设置成了未展示或句柄无效的 Window，先行清理
            try
            {
                if (window.Owner != null)
                {
                    var curHelper = new WindowInteropHelper(window.Owner);
                    if (curHelper.Handle == IntPtr.Zero || !window.Owner.IsVisible)
                    {
                        window.Owner = null;
                    }
                }
            }
            catch
            {
                try { window.Owner = null; } catch { }
            }

            // 1. 优先尝试指定的 preferredOwner
            if (preferredOwner != null && !ReferenceEquals(window, preferredOwner))
            {
                try
                {
                    var helper = new WindowInteropHelper(preferredOwner);
                    if (helper.Handle != IntPtr.Zero && preferredOwner.IsVisible)
                    {
                        window.Owner = preferredOwner;
                        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                        return;
                    }
                }
                catch (Exception)
                {
                    // 忽略“无法将 Owner 属性设置为之前未显示的 Window”，静默降级
                }
            }

            // 2. 回退到全局主窗口 Application.Current.MainWindow
            if (Application.Current?.MainWindow is { } main && !ReferenceEquals(window, main))
            {
                try
                {
                    var helper = new WindowInteropHelper(main);
                    if (helper.Handle != IntPtr.Zero && main.IsVisible)
                    {
                        window.Owner = main;
                        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                        return;
                    }
                }
                catch (Exception)
                {
                }
            }

            // 3. 兜底策略：Owner 置空，居中屏幕显示
            try
            {
                window.Owner = null;
            }
            catch (Exception)
            {
            }
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        public static bool? ShowDialogCentered(this Window window, Window? preferredOwner = null)
        {
            window.SetSafeOwner(preferredOwner);
            try
            {
                return window.ShowDialog();
            }
            catch (InvalidOperationException)
            {
                // 二重保险：若因不可预期的 Owner 异常抛出，强制清空 Owner 并居中屏幕重试
                try
                {
                    window.Owner = null;
                    window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                    return window.ShowDialog();
                }
                catch
                {
                    return false;
                }
            }
        }

        /// <summary>在可视化树向上查找指定类型的元素，null 表示未找到</summary>
        public static T? FindVisualParent<T>(DependencyObject? node) where T : DependencyObject
        {
            while (node != null)
            {
                if (node is T t) return t;
                node = VisualTreeHelper.GetParent(node);
            }
            return null;
        }

        /// <summary>在可视化树向下递归查找指定类型的子元素，null 表示未找到</summary>
        public static T? FindVisualChild<T>(DependencyObject? parent) where T : DependencyObject
        {
            if (parent == null) return null;
            int childCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childCount; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typed) return typed;
                var found = FindVisualChild<T>(child);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>
        /// 自适应列宽：按当前可见内容与表头在 60~450 像素范围弹性计算。
        /// 解决 WPF 默认 Auto 属性列可能过宽或截断表头的问题。
        /// </summary>
        public static void AutoFitColumn(DataGrid? dataGrid, DataGridColumn? column, double minWidth = 60, double maxWidth = 450)
        {
            if (column == null || !column.CanUserResize) return;
            if (column is DataGridCheckBoxColumn)
            {
                column.Width = new DataGridLength(45);
                return;
            }

            column.Width = DataGridLength.Auto;
            if (dataGrid != null)
            {
                dataGrid.UpdateLayout();
                double desired = Math.Ceiling(column.ActualWidth) + 12;
                column.Width = new DataGridLength(Math.Clamp(desired, minWidth, maxWidth));
            }
        }

        /// <summary>
        /// 统一处理 DataGrid 的 MouseDoubleClick 事件：
        /// 1. 若双击在列表头（DataGridColumnHeader）及列分割线上，直接触发对应列宽自动适应（类似 Excel 双击列分割线）
        /// 2. 排除滚动条等非数据区域
        /// 3. 排除行内的复选框、按钮等交互控件（防止勾选或点击时误触发详情抽屉）
        /// 4. 命中有效行（DataGridRow）且非空时，执行业务回调
        /// </summary>
        public static void HandleDataGridDoubleClick<T>(
            DataGrid dataGrid,
            MouseButtonEventArgs e,
            System.Action<T> onRowDoubleClicked) where T : class
        {
            if (e.OriginalSource is not DependencyObject src) return;

            // 1. 若双击在表头或列宽调整手柄，直接执行列宽自适应并阻止冒泡
            var header = FindVisualParent<DataGridColumnHeader>(src);
            if (header != null)
            {
                AutoFitColumn(dataGrid, header.Column);
                e.Handled = true;
                return;
            }

            // 2. 排除滚动条
            if (FindVisualParent<ScrollBar>(src) != null) return;

            // 3. 排除行内的复选框、按钮等交互控件（防止勾选或操作时误触发整行双击）
            if (FindVisualParent<CheckBox>(src) != null) return;
            if (FindVisualParent<Button>(src) != null) return;

            // 4. 命中行并回调
            var row = FindVisualParent<DataGridRow>(src);
            if (row == null) return;

            T? item = (row.Item as T) ?? (row.DataContext as T);
            if (item != null)
            {
                e.Handled = true;
                onRowDoubleClicked(item);
            }
        }
    }
}
