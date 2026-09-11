using System.Collections.Generic;
using System.Windows;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 资产软件清单明细弹窗（迁移自 FormSoftwareList，读取 Assets_Software 已入库软件）。
    /// </summary>
    public partial class SoftwareListWindow : Window
    {
        public SoftwareListWindow(string swNo, List<SoftwareInfo> softwareList)
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            Title = $"软件清单明细 - {swNo}";
            lblTitle.Text = $"资产【{swNo}】已入库软件清单（共 {softwareList.Count} 项）";
            dgvSoftware.ItemsSource = softwareList;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
