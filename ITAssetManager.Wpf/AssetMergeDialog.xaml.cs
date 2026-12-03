using System;
using System.Windows;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 资产合并与去重治理窗口：支持两台重复资产（主台账与副台账）属性比对、主副调换与合并注销归档。
    /// 解决【一机双账】幽灵资产痛点。
    /// </summary>
    public partial class AssetMergeDialog : Window
    {
        private readonly AssetRepository _assetRepository = new();

        public Asset? MasterAsset { get; private set; }
        public Asset? DuplicateAsset { get; private set; }

        public AssetMergeDialog() : this(null, null) { }

        public AssetMergeDialog(Asset? master, Asset? duplicate)
        {
            InitializeComponent();
            MasterAsset = master;
            DuplicateAsset = duplicate;
            Loaded += (_, _) => RefreshDisplay();
        }

        private void RefreshDisplay()
        {
            if (MasterAsset == null || DuplicateAsset == null)
            {
                lblMasterSwNo.Text = "(未选择)";
                lblDupSwNo.Text = "(未选择)";
                return;
            }

            // 主台账显示
            lblMasterSwNo.Text = MasterAsset.SwNo;
            lblMasterName.Text = string.IsNullOrWhiteSpace(MasterAsset.DeviceTag) ? "-" : MasterAsset.DeviceTag;
            lblMasterOwner.Text = $"{(string.IsNullOrWhiteSpace(MasterAsset.OwnerName) ? "无使用人" : MasterAsset.OwnerName)} / {(string.IsNullOrWhiteSpace(MasterAsset.Department) ? "未分配" : MasterAsset.Department)}";
            lblMasterNet.Text = $"IP: {MasterAsset.IPAddressDisplay} | SN: {(string.IsNullOrWhiteSpace(MasterAsset.HostSN) ? "无" : MasterAsset.HostSN)}";
            lblMasterSpecs.Text = $"{MasterAsset.Processor} | {MasterAsset.RAM} | {MasterAsset.HardDisk}";
            lblMasterFinance.Text = $"购买: {(string.IsNullOrWhiteSpace(MasterAsset.BuyDate) ? "未记录" : MasterAsset.BuyDate)} | 原值: {(MasterAsset.BuyPrice.HasValue && MasterAsset.BuyPrice > 0 ? MasterAsset.BuyPrice.Value.ToString("C") : "未记录")}";
            lblMasterStatus.Text = $"{MasterAsset.Status} · {MasterAsset.NetworkMode}";

            // 副台账显示
            lblDupSwNo.Text = DuplicateAsset.SwNo;
            lblDupName.Text = string.IsNullOrWhiteSpace(DuplicateAsset.DeviceTag) ? "-" : DuplicateAsset.DeviceTag;
            lblDupOwner.Text = $"{(string.IsNullOrWhiteSpace(DuplicateAsset.OwnerName) ? "无使用人" : DuplicateAsset.OwnerName)} / {(string.IsNullOrWhiteSpace(DuplicateAsset.Department) ? "未分配" : DuplicateAsset.Department)}";
            lblDupNet.Text = $"IP: {DuplicateAsset.IPAddressDisplay} | SN: {(string.IsNullOrWhiteSpace(DuplicateAsset.HostSN) ? "无" : DuplicateAsset.HostSN)}";
            lblDupSpecs.Text = $"{DuplicateAsset.Processor} | {DuplicateAsset.RAM} | {DuplicateAsset.HardDisk}";
            lblDupFinance.Text = $"购买: {(string.IsNullOrWhiteSpace(DuplicateAsset.BuyDate) ? "未记录" : DuplicateAsset.BuyDate)} | 原值: {(DuplicateAsset.BuyPrice.HasValue && DuplicateAsset.BuyPrice > 0 ? DuplicateAsset.BuyPrice.Value.ToString("C") : "未记录")}";
            lblDupStatus.Text = $"{DuplicateAsset.Status} · {DuplicateAsset.NetworkMode}";
        }

        private void BtnSwap_Click(object sender, RoutedEventArgs e)
        {
            (MasterAsset, DuplicateAsset) = (DuplicateAsset, MasterAsset);
            RefreshDisplay();
        }

        private async void BtnConfirm_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("仅管理员可执行重复资产合并与归档操作。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (MasterAsset == null || DuplicateAsset == null)
            {
                MessageBox.Show("请先指定主资产与副资产后再执行合并！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirmResult = MessageBox.Show(
                $"确定将副资产 [{DuplicateAsset.SwNo}] ({DuplicateAsset.DeviceTag}) 合并入主资产 [{MasterAsset.SwNo}] ({MasterAsset.DeviceTag}) 吗？\n\n" +
                $"• 主资产将保留在线状态与硬件配置，并吸收副资产的缺失采购历史。\n" +
                $"• 副资产将被标记为【已报废】并移入回收站归档，不再占用台账总数。\n\n" +
                $"此操作将写入双向审计履历并生成 CMDB 关联，是否继续？",
                "确认执行资产合并",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirmResult != MessageBoxResult.Yes) return;

            btnConfirm.IsEnabled = false;
            try
            {
                var (success, msg) = await _assetRepository.MergeDuplicateAssetsAsync(
                    MasterAsset.SwNo, DuplicateAsset.SwNo, CurrentUser.RealName ?? "IT管理员");

                if (success)
                {
                    MessageBox.Show(msg, "合并成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    DialogResult = true;
                    Close();
                }
                else
                {
                    MessageBox.Show("合并失败：" + msg, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("合并过程发生系统异常：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnConfirm.IsEnabled = true;
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
