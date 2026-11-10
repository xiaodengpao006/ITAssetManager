using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace ITAssetManager.Wpf
{
    public partial class LabelPrintWindow : Window
    {
        private readonly List<Asset> _assets = new();
        private int _currentIndex = 0;

        public LabelPrintWindow(List<Asset>? assets = null)
        {
            InitializeComponent();
            if (assets != null && assets.Count > 0)
            {
                _assets.AddRange(assets);
            }
            else
            {
                // 示例占位资产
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
            lblSwNo.Text = a.SwNo;
            lblModel.Text = $"{a.Brand} {a.Model}".Trim();
            lblSn.Text = string.IsNullOrWhiteSpace(a.HostSN) ? "(无序列号)" : a.HostSN;
            lblOwner.Text = string.IsNullOrWhiteSpace(a.OwnerName) ? "未分配" : $"{a.OwnerName} ({a.Department})";
            lblPageInfo.Text = $"第 {_currentIndex + 1} / {_assets.Count} 张";
            btnPrev.IsEnabled = _currentIndex > 0;
            btnNext.IsEnabled = _currentIndex < _assets.Count - 1;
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
            if (cboSize.SelectedIndex == 1) // 60x40
            {
                bdLabelVisual.Width = 440;
                bdLabelVisual.Height = 280;
            }
            else // 50x30
            {
                bdLabelVisual.Width = 380;
                bdLabelVisual.Height = 220;
            }
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            PrintDialog printDialog = new();
            if (printDialog.ShowDialog() == true)
            {
                try
                {
                    // 循环打印全部选中的资产标签
                    for (int i = 0; i < _assets.Count; i++)
                    {
                        _currentIndex = i;
                        UpdatePreview();
                        bdLabelVisual.UpdateLayout();
                        printDialog.PrintVisual(bdLabelVisual, $"IT_Asset_Tag_{_assets[i].SwNo}");
                    }
                    MessageBox.Show($"成功发送 {_assets.Count} 张资产标签到打印机队列！", "打印成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("打印失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
