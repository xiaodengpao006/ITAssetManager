using System;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    public partial class OpsNavEditWindow : Window
    {
        private readonly OpsNavigationRepository _repo = new();
        private readonly OpsNavigationItem? _editingItem;

        public OpsNavEditWindow(OpsNavigationItem? item = null)
        {
            InitializeComponent();
            _editingItem = item;

            if (_editingItem != null)
            {
                lblHeader.Text = "编辑运维导航项与凭据";
                txtTitle.Text = _editingItem.Title;
                txtUrl.Text = _editingItem.Url;
                txtIp.Text = _editingItem.IpAddress;
                txtUsername.Text = _editingItem.Username;
                txtPassword.Text = _editingItem.Password;
                txtDesc.Text = _editingItem.Description;
                chkPinned.IsChecked = _editingItem.IsPinned;

                foreach (ComboBoxItem cbItem in cmbCategory.Items)
                {
                    if (cbItem.Content?.ToString() == _editingItem.Category)
                    {
                        cbItem.IsSelected = true;
                        break;
                    }
                }

                if (!string.IsNullOrWhiteSpace(_editingItem.ProbeProtocol))
                {
                    foreach (ComboBoxItem cbItem in cmbProbeProtocol.Items)
                    {
                        if (string.Equals(cbItem.Tag?.ToString(), _editingItem.ProbeProtocol, StringComparison.OrdinalIgnoreCase))
                        {
                            cbItem.IsSelected = true;
                            break;
                        }
                    }
                }

                if (_editingItem.ProbePort.HasValue && _editingItem.ProbePort.Value > 0)
                {
                    txtProbePort.Text = _editingItem.ProbePort.Value.ToString();
                }
            }
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string title = txtTitle.Text.Trim();
            string url = txtUrl.Text.Trim();
            string ip = txtIp.Text.Trim();
            string category = (cmbCategory.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "网络设备";
            string probeProto = (cmbProbeProtocol.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Auto";
            int? probePort = null;
            if (int.TryParse(txtProbePort.Text.Trim(), out int portVal) && portVal > 0 && portVal <= 65535)
            {
                probePort = portVal;
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                MessageBox.Show("请填写系统或设备名称！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                txtTitle.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(ip))
            {
                MessageBox.Show("请至少填写 Web 访问网址 或 IP 地址！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                txtUrl.Focus();
                return;
            }

            btnSave.IsEnabled = false;

            try
            {
                if (_editingItem != null)
                {
                    _editingItem.Title = title;
                    _editingItem.Category = category;
                    _editingItem.Url = url;
                    _editingItem.IpAddress = ip;
                    _editingItem.ProbeProtocol = probeProto;
                    _editingItem.ProbePort = probePort;
                    _editingItem.Username = txtUsername.Text.Trim();
                    _editingItem.Password = txtPassword.Text.Trim();
                    _editingItem.Description = txtDesc.Text.Trim();
                    _editingItem.IsPinned = chkPinned.IsChecked == true;

                    bool ok = await _repo.UpdateNavItemAsync(_editingItem, CurrentUser.RealName ?? "Admin");
                    if (ok)
                    {
                        DialogResult = true;
                        Close();
                    }
                    else
                    {
                        MessageBox.Show("更新失败，请重试。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                else
                {
                    var newItem = new OpsNavigationItem
                    {
                        Title = title,
                        Category = category,
                        Url = url,
                        IpAddress = ip,
                        ProbeProtocol = probeProto,
                        ProbePort = probePort,
                        Username = txtUsername.Text.Trim(),
                        Password = txtPassword.Text.Trim(),
                        Description = txtDesc.Text.Trim(),
                        IsPinned = chkPinned.IsChecked == true
                    };

                    bool ok = await _repo.AddNavItemAsync(newItem, CurrentUser.RealName ?? "Admin");
                    if (ok)
                    {
                        DialogResult = true;
                        Close();
                    }
                    else
                    {
                        MessageBox.Show("添加失败，请重试。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存异常：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSave.IsEnabled = true;
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}