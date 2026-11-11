using ITAssetManager.Wpf.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    public partial class AuthorizedUsbWindow : Window
    {
        private readonly UsbRepository _usbRepository = new();
        private List<AuthorizedUsbDevice> _devices = new();

        public AuthorizedUsbWindow()
        {
            InitializeComponent();
            Loaded += async (_, _) => await LoadDataAsync();
        }

        private async Task LoadDataAsync()
        {
            try
            {
                _devices = await _usbRepository.GetAuthorizedUsbDevicesAsync();
                dgvAuthorized.ItemsSource = _devices;
                lblStatus.Text = $"已登记 {_devices.Count} 个企业合规受信 U 盘设备";
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载白名单数据失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnAddDevice_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new AuthorizedUsbAddDialog();
            if (dlg.ShowDialogCentered(this) == true)
            {
                bool ok = await _usbRepository.SaveAuthorizedUsbDeviceAsync(dlg.ResultDevice, CurrentUser.RealName ?? "Admin");
                if (ok)
                {
                    MessageBox.Show("企业受信 U 盘已成功录入白名单！", "登记成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadDataAsync();
                }
                else
                {
                    MessageBox.Show("保存失败，请检查序列号是否重复或数据库连接。", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void BtnDeleteDevice_Click(object sender, RoutedEventArgs e)
        {
            if (dgvAuthorized.SelectedItem is not AuthorizedUsbDevice item)
            {
                MessageBox.Show("请先在列表中选中要移除的白名单设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show($"确定要将【{item.DeviceName} (SN: {item.DeviceSerial})】从受信白名单中移除吗？\n移除后，该 U 盘再次插入电脑时将触发未受控报警！",
                "确认移除", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (confirm == MessageBoxResult.Yes)
            {
                bool ok = await _usbRepository.DeleteAuthorizedUsbDeviceAsync(item.Id);
                if (ok)
                {
                    await LoadDataAsync();
                }
            }
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_devices.Count == 0)
            {
                MessageBox.Show("暂无数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"企业受信U盘白名单_{DateTime.Now:yyyyMMdd_HHmm}.csv"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("硬件序列号(S/N),型号规格,标称容量,领用保管人,归属部门,安全级别,登记时间,经办人,备注");
                    foreach (var d in _devices)
                    {
                        sb.AppendLine($"\"{d.DeviceSerial}\",\"{d.DeviceName}\",\"{d.Capacity}\",\"{d.AssignedTo}\",\"{d.Department}\",\"{d.SecurityLevel}\",\"{d.CreatedAt:yyyy-MM-dd HH:mm}\",\"{d.Operator}\",\"{d.Remark}\"");
                    }
                    File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
                    MessageBox.Show("白名单已成功导出！", "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
