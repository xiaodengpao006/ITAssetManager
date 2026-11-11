using System;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    public partial class ClassificationRuleEditWindow : Window
    {
        private readonly ClassificationRule _rule;
        private readonly ClassificationRepository _repo = new();

        public ClassificationRuleEditWindow(ClassificationRule? rule = null)
        {
            InitializeComponent();
            _rule = rule ?? new ClassificationRule();
            LoadRuleData();
        }

        private void LoadRuleData()
        {
            TxtRuleName.Text = _rule.RuleName;
            TxtPriority.Text = _rule.Priority.ToString();
            ChkIsEnabled.IsChecked = _rule.IsEnabled;
            TxtDescription.Text = _rule.Description;

            TxtManufacturer.Text = _rule.ManufacturerPattern ?? "";
            TxtModel.Text = _rule.ModelPattern ?? "";
            TxtHostname.Text = _rule.HostnamePattern ?? "";
            TxtMacOui.Text = _rule.MacOuiPattern ?? "";
            TxtPorts.Text = _rule.PortsPattern ?? "";
            TxtChassis.Text = _rule.ChassisTypesPattern ?? "";
            TxtSubnetCidr.Text = _rule.SubnetCidr ?? "";
            TxtSnmp.Text = _rule.SnmpDescrPattern ?? "";

            CmbTargetDeviceType.Text = _rule.TargetDeviceType ?? "";
            if (!string.IsNullOrEmpty(_rule.TargetNetworkMode))
            {
                SelectComboItem(CmbTargetNetworkMode, _rule.TargetNetworkMode);
            }

            if (_rule.TargetIsVirtual.HasValue)
            {
                CmbTargetIsVirtual.SelectedIndex = _rule.TargetIsVirtual.Value ? 2 : 1;
            }
            else
            {
                CmbTargetIsVirtual.SelectedIndex = 0;
            }

            CmbTargetPlatform.Text = _rule.TargetVirtualPlatform ?? "物理机";
            SldConfidence.Value = _rule.Confidence > 0 ? _rule.Confidence : 95;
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
            if (string.IsNullOrWhiteSpace(TxtRuleName.Text))
            {
                MessageBox.Show("规则名称不能为空！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(TxtPriority.Text.Trim(), out int priority))
            {
                priority = 100;
            }

            _rule.RuleName = TxtRuleName.Text.Trim();
            _rule.Priority = priority;
            _rule.IsEnabled = ChkIsEnabled.IsChecked == true;
            _rule.Description = TxtDescription.Text.Trim();

            _rule.ManufacturerPattern = NullIfEmpty(TxtManufacturer.Text);
            _rule.ModelPattern = NullIfEmpty(TxtModel.Text);
            _rule.HostnamePattern = NullIfEmpty(TxtHostname.Text);
            _rule.MacOuiPattern = NullIfEmpty(TxtMacOui.Text);
            _rule.PortsPattern = NullIfEmpty(TxtPorts.Text);
            _rule.ChassisTypesPattern = NullIfEmpty(TxtChassis.Text);
            _rule.SubnetCidr = NullIfEmpty(TxtSubnetCidr.Text);
            _rule.SnmpDescrPattern = NullIfEmpty(TxtSnmp.Text);

            _rule.TargetDeviceType = NullIfEmpty(CmbTargetDeviceType.Text);

            string netMode = (CmbTargetNetworkMode.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";
            _rule.TargetNetworkMode = netMode.Contains("保持") ? null : NullIfEmpty(netMode);

            if (CmbTargetIsVirtual.SelectedIndex == 1)
            {
                _rule.TargetIsVirtual = false;
                _rule.TargetVirtualPlatform = "物理机";
            }
            else if (CmbTargetIsVirtual.SelectedIndex == 2)
            {
                _rule.TargetIsVirtual = true;
                _rule.TargetVirtualPlatform = NullIfEmpty(CmbTargetPlatform.Text) ?? "VM";
            }
            else
            {
                _rule.TargetIsVirtual = null;
                _rule.TargetVirtualPlatform = null;
            }

            _rule.Confidence = (int)SldConfidence.Value;

            try
            {
                await _repo.SaveRuleAsync(_rule);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存规则失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private static string? NullIfEmpty(string? s)
        {
            return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        }
    }
}
