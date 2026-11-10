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
            _htmlPath = htmlPath;
            lblDocTitle.Text = docTitle;
            Title = $"{docTitle} (打印与凭据签署)";

            if (!string.IsNullOrWhiteSpace(_htmlPath) && File.Exists(_htmlPath))
            {
                wbDocument.Navigate(new Uri(_htmlPath));
            }
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 使用默认浏览器调用系统原生打印对话框，以获得最优排版与无纸化 PDF 打印支持
                Process.Start(new ProcessStartInfo
                {
                    FileName = _htmlPath,
                    UseShellExecute = true
                });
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
                Process.Start(new ProcessStartInfo
                {
                    FileName = _htmlPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show("打开浏览器失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSaveAs_Click(object sender, RoutedEventArgs e)
        {
            SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "HTML 文件 (*.html)|*.html|所有文件 (*.*)|*.*",
                FileName = Path.GetFileName(_htmlPath)
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    File.Copy(_htmlPath, sfd.FileName, true);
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
