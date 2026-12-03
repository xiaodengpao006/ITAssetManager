using System;
using System.Windows;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    public partial class KnowledgeImageViewerWindow : Window
    {
        private readonly string _base64Image;

        public KnowledgeImageViewerWindow() : this("", "实战操作截图查看")
        {
        }

        public KnowledgeImageViewerWindow(string base64Image, string title = "实战操作截图查看")
        {
            InitializeComponent();
            _base64Image = base64Image;
            txtTitle.Text = title;

            var bmp = KnowledgeImageHelper.LoadBitmapFromBase64(base64Image);
            if (bmp != null)
            {
                imgFull.Source = bmp;
                txtSubtitle.Text = $"分辨率：{bmp.PixelWidth} × {bmp.PixelHeight} 像素 · 滚轮可滚动浏览";
            }
            else
            {
                txtSubtitle.Text = "图片数据加载失败";
            }
        }

        private void BtnCopy_Click(object sender, RoutedEventArgs e)
        {
            if (KnowledgeImageHelper.CopyImageToClipboard(_base64Image))
            {
                MessageBox.Show("图片已成功复制到 Windows 剪贴板，可直接在微信/Teams/Word中粘贴！", "复制成功",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("复制图片失败", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
