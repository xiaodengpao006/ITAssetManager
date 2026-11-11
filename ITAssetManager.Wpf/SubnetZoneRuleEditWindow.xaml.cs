using System;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    public partial class SubnetZoneRuleEditWindow : Window
    {
        private readonly SubnetZoneRule _rule;
        private readonly ClassificationRepository _repo = new();

        public SubnetZoneRuleEditWindow(SubnetZoneRule? rule = null)
        {
            InitializeComponent();
            _rule = rule ?? new SubnetZoneRule();
            LoadData();
        }

        private void LoadData()
        {
            TxtSubnetCidr.Text = _rule.SubnetCidr;
            TxtZoneName.Text = _rule.ZoneName;
            TxtSite.Text = _rule.Site;
            TxtDept.Text = _rule.Dept;
            TxtRemark.Text = _rule.Remark;

            SelectComboItem(CmbNetworkMode, _rule.NetworkMode);
            CmbDefaultDeviceType.Text = _rule.DefaultDeviceType;
            CmbSecurityLevel.Text = _rule.SecurityLevel;
        }

        private void SelectComboItem(ComboBox cmb, string text)
        {
            foreach (ComboBoxItem item in cmb.Items)
            {
                if (item.Content?.ToString() == text)
                {
                    cmb.SelectedItem = item;
                    return;
                }
            }
            cmb.Text = text;
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtSubnetCidr.Text) || !TxtSubnetCidr.Text.Contains("/"))
            {
                MessageBox.Show("请输入合法的 CIDR 网段格式（例如 10.190.48.0/24）！", "格式提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(TxtZoneName.Text))
            {
                MessageBox.Show("请输入安全区域名称！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _rule.SubnetCidr = TxtSubnetCidr.Text.Trim();
            _rule.ZoneName = TxtZoneName.Text.Trim();
            _rule.Site = TxtSite.Text.Trim();
            _rule.Dept = TxtDept.Text.Trim();
            _rule.Remark = TxtRemark.Text.Trim();

            _rule.NetworkMode = (CmbNetworkMode.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? CmbNetworkMode.Text.Trim();
            _rule.DefaultDeviceType = CmbDefaultDeviceType.Text.Trim();
            _rule.SecurityLevel = CmbSecurityLevel.Text.Trim();

            try
            {
                await _repo.SaveSubnetRuleAsync(_rule);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存网段规则失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
