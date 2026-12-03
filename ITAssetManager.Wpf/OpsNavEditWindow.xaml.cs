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

            // 非管理员禁止编辑密码字段（后端亦已保护绝不覆写已存密码）
            if (!CurrentUser.IsAdmin)
            {
                txtPassword.IsEnabled = false;
                txtPassword.ToolTip = "仅系统管理员可查看与修改设备管理密码";
            }

            if (_editingItem != null)
            {
                lblHeader.Text = "编辑运维导航项与凭据";
                txtTitle.Text = _editingItem.Title;
                txtUrl.Text = _editingItem.Url;
                txtIp.Text = _editingItem.IpAddress;
                txtUsername.Text = _editingItem.Username;
                txtPassword.Text = CurrentUser.IsAdmin ? _editingItem.Password : string.Empty;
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

                string normProto = OpsNavigationItem.IsAutoProtocol(_editingItem.ProbeProtocol) ? "Auto" : _editingItem.ProbeProtocol.Trim();
                foreach (ComboBoxItem cbItem in cmbProbeProtocol.Items)
                {
                    if (string.Equals(cbItem.Tag?.ToString(), normProto, StringComparison.OrdinalIgnoreCase))
                    {
                        cbItem.IsSelected = true;
                        break;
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
            string rawProto = (cmbProbeProtocol.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Auto";
            string probeProto = OpsNavigationItem.IsAutoProtocol(rawProto) ? "自动" : rawProto;

            int? probePort = null;
            string portRaw = txtProbePort.Text.Trim();
            if (!string.IsNullOrEmpty(portRaw))
            {
                if (!int.TryParse(portRaw, out int portVal) || portVal <= 0 || portVal > 65535)
                {
                    MessageBox.Show("探测端口号必须为 1 至 65535 之间的有效整数（留空则自动识别）。", "输入校验", MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtProbePort.Focus();
                    return;
                }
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
                    // 先使用临时 DTO 提交数据库，成功后再回写界面实体，防止失败或取消时污染主列表状态
                    var draft = new OpsNavigationItem
                    {
                        NavId = _editingItem.NavId,
                        Title = title,
                        Category = category,
                        Url = url,
                        IpAddress = ip,
                        ProbeProtocol = probeProto,
                        ProbePort = probePort,
                        Username = txtUsername.Text.Trim(),
                        Password = CurrentUser.IsAdmin ? txtPassword.Text.Trim() : _editingItem.Password,
                        Description = txtDesc.Text.Trim(),
                        IconType = _editingItem.IconType,
                        SortOrder = _editingItem.SortOrder,
                        IsPinned = chkPinned.IsChecked == true
                    };

                    bool ok = await _repo.UpdateNavItemAsync(draft, CurrentUser.RealName ?? "Admin");
                    if (ok)
                    {
                        _editingItem.Title = draft.Title;
                        _editingItem.Category = draft.Category;
                        _editingItem.Url = draft.Url;
                        _editingItem.IpAddress = draft.IpAddress;
                        _editingItem.ProbeProtocol = draft.ProbeProtocol;
                        _editingItem.ProbePort = draft.ProbePort;
                        _editingItem.Username = draft.Username;
                        if (CurrentUser.IsAdmin) _editingItem.Password = draft.Password;
                        _editingItem.Description = draft.Description;
                        _editingItem.IsPinned = draft.IsPinned;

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
                        Password = CurrentUser.IsAdmin ? txtPassword.Text.Trim() : string.Empty,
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