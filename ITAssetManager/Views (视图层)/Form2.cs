using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Windows.Forms;
using Sunny.UI;

namespace ITAssetManager
{
    public partial class Form2 : UIForm
    {
        public Form2()
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 7]
            UITheme.StyleCard(pnlCard); // 白色圆角表单卡片
            this.StartPosition = FormStartPosition.CenterParent;
        }

        private readonly AssetRepository _assetRepository = new AssetRepository();

        private async void button1_Click(object sender, EventArgs e)
        {
            string swNo = txtSWNo.Text.Trim();
            string site = cmbSite.Text;
            string dept = cmbDept.Text.Trim();
            string deviceType = cmbDeviceType.Text;
            string brand = txtBrand.Text.Trim();
            string model = txtModel.Text.Trim();
            string ownerCN = txtOwnerCN.Text.Trim();
            string hostSN = txtHostSN.Text.Trim();
            string hostName = txtHostName.Text.Trim();
            string cpu = txtCPU.Text.Trim();
            string ram = txtRAM.Text.Trim();
            string disk = txtDisk.Text.Trim();
            string os = txtOS.Text.Trim();
            string antivirus = cmbAntivirus.Text;
            string buyDate = dateTimePicker1.Value.ToString("yyyy-MM-dd");
            string status = cmbStatus.Text;

            if (string.IsNullOrEmpty(swNo))
            {
                MessageBox.Show("请输入资产编号！", "提示");
                return;
            }

            if (string.IsNullOrEmpty(ownerCN))
            {
                MessageBox.Show("请输入姓名！", "提示");
                return;
            }

            button1.Enabled = false;

            try
            {
                bool success = await _assetRepository.AddAssetAsync(
                    swNo, site, dept, deviceType, brand, model, ownerCN, hostSN, hostName,
                    cpu, ram, disk, os, antivirus, buyDate, status,
                    CurrentUser.RealName ?? "IT管理员"
                );

                if (success)
                {
                    MessageBox.Show("设备信息完整录入成功！", "入库成功");
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存失败，具体原因：" + ex.Message, "系统错误");
            }
            finally
            {
                button1.Enabled = true;
            }
        }

        private async void Form2_Load(object sender, EventArgs e)
        {
            // 所有下拉框统一从数据库加载真实选项（与主界面筛选口径一致），失败时兜底常用选项
            await ComboHelper.LoadOptionsAsync(cmbSite, "Site", new[] { "BGX", "TRP", "BPS" });
            await ComboHelper.LoadOptionsAsync(cmbDept, "Department", new[] { "ADM", "ICT", "ME", "PROD", "QA", "WH" });
            await ComboHelper.LoadOptionsAsync(cmbDeviceType, "Device_Type", new[] { "Desktop", "Laptop", "Monitor", "Server" });
            await ComboHelper.LoadOptionsAsync(cmbAntivirus, "Antivirus", new[] { "ESET", "CheckPoint" });
            await ComboHelper.LoadOptionsAsync(cmbStatus, "STATUS", new[] { "In Use", "In Stock", "Spare", "In Repair", "Borrowed", "Retired" });

            if (cmbDept.Items.Count > 0 && cmbDept.SelectedIndex < 0)
            {
                cmbDept.SelectedIndex = 0;
            }
            if (cmbSite.Items.Count > 0 && cmbSite.SelectedIndex < 0)
            {
                cmbSite.SelectedIndex = 0;
            }
            if (cmbDeviceType.Items.Count > 0 && cmbDeviceType.SelectedIndex < 0)
            {
                cmbDeviceType.SelectedIndex = 0;
            }
            if (cmbAntivirus.Items.Count > 0 && cmbAntivirus.SelectedIndex < 0)
            {
                cmbAntivirus.SelectedIndex = 0;
            }
            if (cmbStatus.Items.Count > 0 && cmbStatus.SelectedIndex < 0)
            {
                cmbStatus.SelectedIndex = 0;
            }
        }
    }
}