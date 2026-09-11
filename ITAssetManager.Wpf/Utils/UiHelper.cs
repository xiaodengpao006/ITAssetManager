using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// 为对话框窗口统一初始化 Owner，从而使 WindowStartupLocation=CenterOwner 生效。
    /// 并提供统一的 DataGrid 双击交互与列宽自适应辅助。
    /// </summary>
    public static class UiHelper
    {
        public static bool? ShowDialogCentered(this Window window)
        {
            if (window.Owner is null
                && Application.Current.MainWindow is { } main
                && !ReferenceEquals(window, main))
            {
                window.Owner = main;
            }
            return window.ShowDialog();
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
