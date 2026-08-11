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
            this.StartPosition = FormStartPosition.CenterParent;
        }

        private readonly AssetRepository _assetRepository = new AssetRepository();

        private async void button1_Click(object sender, EventArgs e)
        {
            string swNo = txtSWNo.Text.Trim();
            string site = cmbSite.Text;
            string deviceType = cmbDeviceType.Text;
            string ownerCN = txtOwnerCN.Text.Trim();
            string hostSN = txtHostSN.Text.Trim();
            string hostName = txtHostName.Text.Trim();
            string cpu = txtCPU.Text.Trim();
            string ram = txtRAM.Text.Trim();
            string disk = txtDisk.Text.Trim();
            string os = txtOS.Text.Trim();
            string buyDate = dateTimePicker1.Value.ToString("yyyy-MM-dd");
            string status = cmbStatus.Text;

            if (string.IsNullOrEmpty(swNo))
            {
                MessageBox.Show("请输入资产编号！", "提示");
                return;
            }

            button1.Enabled = false;

            try
            {
                bool success = await _assetRepository.AddAssetAsync(
                    swNo, site, deviceType, ownerCN, hostSN, hostName,
                    cpu, ram, disk, os, buyDate, status,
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

        private void Form2_Load(object sender, EventArgs e)
        {

        }
    }
}