using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    public partial class AssetHandoverPrintWindow : Window
    {
        private readonly string _htmlPath;

        public AssetHandoverPrintWindow() : this(string.Empty, "IT 资产流转交接确认单")
        {
        }

        public AssetHandoverPrintWindow(string htmlPath, string docTitle = "IT 资产流转交接确认单")
        {
            InitializeComponent();
            _htmlPath = htmlPath ?? string.Empty;
            lblDocTitle.Text = docTitle;
            Title = $"{docTitle} (打印与凭据签署)";

            if (IsSafeLocalHtmlPath(_htmlPath))
            {
                wbDocument.Navigate(new Uri(Path.GetFullPath(_htmlPath)));
            }

            Closed += (_, _) =>
            {
                try { wbDocument.Dispose(); } catch { }
            };
        }

        private static bool IsSafeLocalHtmlPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
            try
            {
                string full = Path.GetFullPath(path);
                if (!full.EndsWith(".html", StringComparison.OrdinalIgnoreCase) &&
                    !full.EndsWith(".htm", StringComparison.OrdinalIgnoreCase))
                    return false;

                string sep = Path.DirectorySeparatorChar.ToString();
                string allowedAppData = Path.GetFullPath(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ITAssetManager"))
                    .TrimEnd(Path.DirectorySeparatorChar) + sep;
                string allowedTemp = Path.GetFullPath(Path.GetTempPath())
                    .TrimEnd(Path.DirectorySeparatorChar) + sep;

                return full.StartsWith(allowedAppData, StringComparison.OrdinalIgnoreCase) ||
                       full.StartsWith(allowedTemp, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private void OpenInBrowser()
        {
            if (!IsSafeLocalHtmlPath(_htmlPath))
            {
                MessageBox.Show("单据文件无效或不在受信任目录内，已拒绝打开。", "安全校验失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            Process.Start(new ProcessStartInfo
            {
                FileName = Path.GetFullPath(_htmlPath),
                UseShellExecute = true
            });
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                OpenInBrowser();
            }
            catch (Exception ex)
            {
                MessageBox.Show("启动打印失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnOpenBrowser_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                OpenInBrowser();
            }
            catch (Exception ex)
            {
                MessageBox.Show("打开浏览器失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSaveAs_Click(object sender, RoutedEventArgs e)
        {
            if (!IsSafeLocalHtmlPath(_htmlPath))
            {
                MessageBox.Show("单据源文件无效或不存在，无法另存。", "安全校验失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "HTML 文件 (*.html)|*.html|所有文件 (*.*)|*.*",
                FileName = Path.GetFileName(_htmlPath)
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    File.Copy(Path.GetFullPath(_htmlPath), sfd.FileName, true);
                    MessageBox.Show("确认单已成功导出保存！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("保存文件失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
