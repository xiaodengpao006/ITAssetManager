using Sunny.UI;
using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormTransfer : UIForm
    {
        private string swNo;

        public FormTransfer(string targetSwNo)
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 16]
            UITheme.StyleCard(pnlCard); // 白色圆角卡片

            this.swNo = targetSwNo;
            this.Text = $"设备转移办理 - [{swNo}]";
            this.StartPosition = FormStartPosition.CenterParent;
        }

        private async void FormTransfer_Load(object sender, EventArgs e)
        {
            try
            {
                Asset? asset = await _assetRepository.GetAssetBySwNoAsync(swNo);
                if (asset != null)
                {
                    txtSWNo.Text = asset.SwNo;
                    txtHostName.Text = asset.HostName;
                    txtFromOwner.Text = asset.OwnerName;
                    txtFromDept.Text = asset.Department;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载资产信息失败：" + ex.Message, "错误");
            }
        }

        // 实例化仓储层对象
        private readonly AssetRepository _assetRepository = new AssetRepository();

        private async void btnSubmit_Click(object sender, EventArgs e)
        {
            string toOwner = txtToOwner.Text.Trim();
            string toDept = cmbToDept.Text.Trim();

            if (string.IsNullOrEmpty(toOwner))
            {
                MessageBox.Show("请输入接收人姓名！", "提示");
                return;
            }

            btnSubmit.Enabled = false;

            try
            {
                bool success = await _assetRepository.TransferAssetAsync(
                    swNo: txtSWNo.Text,
                    hostName: txtHostName.Text,
                    fromOwner: txtFromOwner.Text,
                    fromEmpNo: txtFromEmpNo.Text.Trim(),
                    fromDept: txtFromDept.Text,
                    fromDate: dtpFromDate.Value,
                    toOwner: toOwner,
                    toEmpNo: txtToEmpNo.Text.Trim(),
                    toTitle: txtToTitle.Text.Trim(),
                    toDept: toDept,
                    toDate: dtpToDate.Value,
                    remark: txtRemark.Text.Trim(),
                    operatorName: CurrentUser.RealName ?? "Admin"
                );

                if (success)
                {
                    MessageBox.Show("设备转移办理成功！", "成功");
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("转移办理失败（事务已安全回滚）：" + ex.Message, "系统错误");
            }
            finally
            {
                btnSubmit.Enabled = true;
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}