using System;
using System.Windows;
using System.Windows.Controls;

namespace ITAssetManager.Wpf
{
    public partial class AuthorizedUsbAddDialog : Window
    {
        public AuthorizedUsbDevice ResultDevice { get; private set; } = new();

        public AuthorizedUsbAddDialog()
        {
            InitializeComponent();
            txtSerial.Focus();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string serial = txtSerial.Text.Trim();
            string name = txtName.Text.Trim();

            if (string.IsNullOrWhiteSpace(serial))
            {
                MessageBox.Show("请输入 U 盘硬件唯一序列号 (S/N)！", "验证失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtSerial.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("请输入 U 盘型号规格或名称！", "验证失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtName.Focus();
                return;
            }

            string sec = (cboSecurityLevel.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "受控读写";

            ResultDevice = new AuthorizedUsbDevice
            {
                DeviceSerial = serial,
                DeviceName = name,
                Capacity = txtCapacity.Text.Trim(),
                AssignedTo = txtOwner.Text.Trim(),
                Department = txtDept.Text.Trim(),
                SecurityLevel = sec,
                Operator = CurrentUser.RealName ?? "Admin",
                CreatedAt = DateTime.Now
            };

            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
