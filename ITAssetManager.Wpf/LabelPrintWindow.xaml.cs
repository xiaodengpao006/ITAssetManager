using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using ITAssetManager.Wpf.Utils;
using QRCoder;

namespace ITAssetManager.Wpf
{
    public partial class LabelPrintWindow : Window
    {
        private readonly List<Asset> _assets = new();
        private int _currentIndex;

        public LabelPrintWindow(List<Asset>? assets = null)
        {
            InitializeComponent();
            if (assets != null && assets.Count > 0)
            {
                _assets.AddRange(assets);
            }
            else
            {
                _assets.Add(new Asset
                {
                    SwNo = "SW-SAMPLE-001",
                    Brand = "Lenovo",
                    Model = "ThinkPad P16 Gen2",
                    HostSN = "PF4X98A1",
                    OwnerName = "张三",
                    Department = "基础架构研发部"
                });
            }
            lblTotalPrintCount.Text = $"待打 {_assets.Count} 张";
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            if (_assets.Count == 0) return;
            if (_currentIndex < 0) _currentIndex = 0;
            if (_currentIndex >= _assets.Count) _currentIndex = _assets.Count - 1;

            var a = _assets[_currentIndex];
            string swNo = string.IsNullOrWhiteSpace(a.SwNo) ? "UNKNOWN" : a.SwNo.Trim();
            lblSwNo.Text = swNo;
            lblModel.Text = $"{a.Brand} {a.Model}".Trim();
            if (string.IsNullOrWhiteSpace(lblModel.Text)) lblModel.Text = "未填写型号";
            lblSn.Text = string.IsNullOrWhiteSpace(a.HostSN) ? "未填写" : a.HostSN.Trim();
            lblOwner.Text = string.IsNullOrWhiteSpace(a.OwnerName)
                ? "未分配"
                : (string.IsNullOrWhiteSpace(a.Department) ? a.OwnerName : $"{a.OwnerName} ({a.Department})");
            lblPageInfo.Text = $"第 {_currentIndex + 1} / {_assets.Count} 张";
            btnPrev.IsEnabled = _currentIndex > 0;
            btnNext.IsEnabled = _currentIndex < _assets.Count - 1;

            // 生成真实可扫码的 QRCoder 矢量位图（彻底消除假占位方块）
            imgQrCode.Source = BuildRealQrBitmap(BuildQrPayload(a));
        }

        private static string BuildQrPayload(Asset a)
        {
            string sw = string.IsNullOrWhiteSpace(a.SwNo) ? "UNKNOWN" : a.SwNo.Trim();
            var lines = new List<string> { $"资产编号：{sw}" };
            if (!string.IsNullOrWhiteSpace(a.HostSN)) lines.Add($"序列号：{a.HostSN.Trim()}");
            if (!string.IsNullOrWhiteSpace(a.OwnerName)) lines.Add($"责任人：{a.OwnerName.Trim()}");
            if (!string.IsNullOrWhiteSpace(a.Department)) lines.Add($"部门：{a.Department.Trim()}");
            return string.Join("\n", lines);
        }

        private static BitmapImage? BuildRealQrBitmap(string payload)
        {
            try
            {
                using var generator = new QRCodeGenerator();
                using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
                var pngQr = new PngByteQRCode(data);
                byte[] bytes = pngQr.GetGraphic(8);
                using var ms = new MemoryStream(bytes);
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch (Exception ex)
            {
                AppLogger.Error("LabelPrintWindow.BuildRealQrBitmap", ex);
                return null;
            }
        }

        private void BtnPrev_Click(object sender, RoutedEventArgs e)
        {
            if (_currentIndex > 0)
            {
                _currentIndex--;
                UpdatePreview();
            }
        }

        private void BtnNext_Click(object sender, RoutedEventArgs e)
        {
            if (_currentIndex < _assets.Count - 1)
            {
                _currentIndex++;
                UpdatePreview();
            }
        }

        private void CboSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || bdLabelVisual == null) return;
            if (cboSize.SelectedIndex == 1)
            {
                bdLabelVisual.Width = 456;
                bdLabelVisual.Height = 296;
                lblPreviewHint.Text = "实体标签实时预览 · 60 × 40 mm 哑银防撕规格";
            }
            else
            {
                bdLabelVisual.Width = 400;
                bdLabelVisual.Height = 240;
                lblPreviewHint.Text = "实体标签实时预览 · 50 × 30 mm 哑银防撕规格";
            }
        }

        private void BtnStudio_Click(object sender, RoutedEventArgs e)
        {
            var swNos = _assets.Select(a => a.SwNo).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
            if (swNos.Count == 0) return;
            new QrCodeWindow(swNos).ShowDialogCentered(this);
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            if (_assets.Count > 30)
            {
                var ask = MessageBox.Show(
                    $"当前共有 {_assets.Count} 张标签将依次送入打印机，建议大量打标使用「高级排版」以 A4 多联拼版或热敏单文档队列输出。\n\n是否仍继续逐张打印？",
                    "批量打印提示", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (ask != MessageBoxResult.Yes) return;
            }

            PrintDialog printDialog = new();
            if (printDialog.ShowDialog() == true)
            {
                int prevIdx = _currentIndex;
                try
                {
                    for (int i = 0; i < _assets.Count; i++)
                    {
                        _currentIndex = i;
                        UpdatePreview();
                        bdLabelVisual.UpdateLayout();
                        printDialog.PrintVisual(bdLabelVisual, $"IT_Asset_Tag_{_assets[i].SwNo}");
                    }
                    MessageBox.Show($"已成功发送 {_assets.Count} 张资产标签到打印机队列。", "打印成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    AppLogger.Error("LabelPrintWindow.BtnPrint_Click", ex);
                    MessageBox.Show("打印失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    _currentIndex = prevIdx;
                    UpdatePreview();
                }
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
