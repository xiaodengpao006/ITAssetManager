using System;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 批量操作窗口：对多台选中的资产统一执行「改状态」或「转移」。
    /// 状态模式改 STATUS；转移模式统一变更责任人/部门并写转移日志，均逐台写履历（事务内）。
    /// </summary>
    public partial class BatchAssetWindow : Window
    {
        public enum BatchMode { Status, Transfer }

        private readonly BatchMode _mode;
        private readonly string[] _swNos;
        private readonly AssetRepository _assetRepository = new();

        public BatchAssetWindow(BatchMode mode, string[] swNos)
        {
            InitializeComponent();
            _mode = mode;
            _swNos = swNos;

            pnlTransfer.Visibility = mode == BatchMode.Transfer ? Visibility.Visible : Visibility.Collapsed;
            pnlStatus.Visibility = mode == BatchMode.Status ? Visibility.Visible : Visibility.Collapsed;

            if (mode == BatchMode.Status)
            {
                Title = "批量修改状态";
                lblTitle.Text = "批量修改状态";
                cmbStatus.ItemsSource = new[] { AssetStatus.InUse, AssetStatus.InStock, AssetStatus.Spare, AssetStatus.InRepair, AssetStatus.Borrowed, AssetStatus.Retired };
                cmbStatus.SelectedIndex = 0;
            }
            else
            {
                Title = "批量转移";
                lblTitle.Text = "批量转移";
                dpToDate.SelectedDate = DateTime.Today;
            }

            lblCount.Text = $"将对 {_swNos.Length} 台设备执行本次操作：";
            txtPreview.Text = string.Join("、", _swNos.Take(30)) + (_swNos.Length > 30 ? $" 等共 {_swNos.Length} 台" : "");

            Loaded += async (_, _) =>
            {
                if (mode == BatchMode.Transfer)
                {
                    try
                    {
                        DataTable dt = await _assetRepository.GetDistinctOptionsAsync("Department");
                        cmbToDept.ItemsSource = dt.Rows.Cast<DataRow>()
                            .Select(r => r[0]?.ToString() ?? "").Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
                    }
                    catch { /* 部门选项加载失败不阻断 */ }
                    txtToOwner.Focus();
                }
                else
                {
                    cmbStatus.Focus();
                }
            };
        }

        private async void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前账号为只读权限，无法执行批量资产修改。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (sender is Button btn) btn.IsEnabled = false;
            try
            {
                if (_mode == BatchMode.Status)
                {
                    string newStatus = cmbStatus.SelectedItem?.ToString() ?? "";
                    if (string.IsNullOrEmpty(newStatus))
                    {
                        MessageBox.Show("请选择目标状态。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }
                    await _assetRepository.BatchUpdateStatusAsync(_swNos, newStatus, CurrentUser.RealName ?? "IT管理员");
                }
                else
                {
                    string owner = txtToOwner.Text.Trim();
                    string dept = cmbToDept.Text.Trim();
                    if (string.IsNullOrEmpty(owner))
                    {
                        MessageBox.Show("请填写接收责任人。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }
                    DateTime date = dpToDate.SelectedDate ?? DateTime.Today;
                    await _assetRepository.BatchTransferAsync(_swNos, owner, dept, date, CurrentUser.RealName ?? "IT管理员");
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                AppLogger.Error("BatchAssetWindow.BtnOk_Click", ex);
                MessageBox.Show("批量操作失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (sender is Button b) b.IsEnabled = true;
            }
        }
    }
}