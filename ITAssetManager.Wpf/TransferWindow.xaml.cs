using System;
using System.Collections.Generic;
using System.Data;
using System.Windows;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 设备转移办理：按权限厂区加载原设备信息，填写接收信息后调用仓储事务完成转移并写日志。
    /// </summary>
    public partial class TransferWindow : Window
    {
        private readonly string _swNo;
        private readonly AssetRepository _assetRepository = new AssetRepository();

        public TransferWindow(string targetSwNo)
        {
            InitializeComponent();
            _swNo = targetSwNo;
            Title = $"设备转移办理 - [{targetSwNo}]";
            lblTitle.Text = $"设备转移办理 - [{targetSwNo}]";
            btnSubmit.IsEnabled = CurrentUser.CanEditAssets;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                List<string> depts = new List<string>();
                try
                {
                    DataTable dt = await _assetRepository.GetDistinctOptionsAsync("Department");
                    foreach (DataRow row in dt.Rows)
                    {
                        string? v = row["OptionValue"]?.ToString();
                        if (!string.IsNullOrEmpty(v) && !depts.Contains(v)) depts.Add(v);
                    }
                }
                catch { }
                cmbToDept.ItemsSource = depts.ToArray();

                dpFromDate.SelectedDate = DateTime.Today;
                dpToDate.SelectedDate = DateTime.Today;

                // 统一通过仓储读取原设备（自动应用 ScopedSite 厂区隔离与软删除过滤）
                Asset? asset = await _assetRepository.GetAssetBySwNoAsync(_swNo);
                if (asset != null)
                {
                    txtSWNo.Text = asset.SwNo ?? "";
                    txtHostName.Text = asset.HostName ?? "";
                    txtFromOwner.Text = asset.OwnerName ?? "";
                    txtFromDept.Text = asset.Department ?? "";
                    cmbToDept.Text = asset.Department ?? "";
                }
                else
                {
                    txtSWNo.Text = _swNo;
                    btnSubmit.IsEnabled = false;
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("TransferWindow.Window_Loaded", ex);
                MessageBox.Show("加载资产信息失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnSubmit_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前账号为只读权限，无法办理设备转移。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string toOwner = txtToOwner.Text.Trim();
            string toDept = cmbToDept.Text.Trim();

            if (string.IsNullOrEmpty(toOwner))
            {
                MessageBox.Show("请输入接收人姓名！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                txtToOwner.Focus();
                return;
            }

            btnSubmit.IsEnabled = false;
            try
            {
                bool success = await _assetRepository.TransferAssetAsync(
                    swNo: txtSWNo.Text,
                    hostName: txtHostName.Text,
                    fromOwner: txtFromOwner.Text,
                    fromEmpNo: txtFromEmpNo.Text.Trim(),
                    fromDept: txtFromDept.Text,
                    fromDate: dpFromDate.SelectedDate ?? DateTime.Today,
                    toOwner: toOwner,
                    toEmpNo: txtToEmpNo.Text.Trim(),
                    toTitle: txtToTitle.Text.Trim(),
                    toDept: toDept,
                    toDate: dpToDate.SelectedDate ?? DateTime.Today,
                    remark: txtRemark.Text.Trim(),
                    operatorName: CurrentUser.RealName ?? "Admin");

                if (success)
                {
                    MessageBox.Show("设备转移办理成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    DialogResult = true;
                    Close();
                }
                else
                {
                    MessageBox.Show("转移办理失败：资产不存在、已删除、已【报废】或无权跨厂区操作。", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("TransferWindow.BtnSubmit_Click", ex);
                MessageBox.Show("转移办理失败（事务已安全回滚）：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSubmit.IsEnabled = CurrentUser.CanEditAssets;
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
