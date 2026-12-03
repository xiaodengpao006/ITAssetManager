using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 资产软件清单明细弹窗：支持空集合防崩与即时关键字检索。
    /// </summary>
    public partial class SoftwareListWindow : Window
    {
        private readonly List<SoftwareInfo> _allSoftware;

        public SoftwareListWindow(string swNo, List<SoftwareInfo>? softwareList)
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            _allSoftware = softwareList ?? new List<SoftwareInfo>();
            string safeSwNo = swNo ?? string.Empty;
            Title = $"软件清单明细 - {safeSwNo}";
            lblTitle.Text = $"资产【{safeSwNo}】已入库软件清单（共 {_allSoftware.Count} 项）";
            dgvSoftware.ItemsSource = _allSoftware;
        }

        private void TxtFilter_TextChanged(object sender, TextChangedEventArgs e)
        {
            string kw = txtFilter.Text.Trim();
            if (string.IsNullOrEmpty(kw))
            {
                dgvSoftware.ItemsSource = _allSoftware;
                return;
            }
            dgvSoftware.ItemsSource = _allSoftware.Where(s =>
                (s.DisplayName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (s.DisplayVersion?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (s.Publisher?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
