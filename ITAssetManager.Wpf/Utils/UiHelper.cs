using System.Windows;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// 窗口辅助：让功能弹窗始终以主窗口为 Owner，从而按 WindowStartupLocation=CenterOwner 居中于主界面。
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
    }
}
