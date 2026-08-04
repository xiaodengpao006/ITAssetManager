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

        private void button1_Click(object sender, EventArgs e)
        {
            string swNo = txtSWNo.Text.Trim();
            string site = cmbSite.Text;
            string deviceType = cmbDeviceType.Text;
            string ownerCN = txtOwnerCN.Text.Trim();
            string hostSN = txtHostSN.Text.Trim();
            string hostName = txtHostName.Text.Trim(); // 🌟 修复：绑定正确的控件 txtHostName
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

            // 🌟 修复：统一使用 Host_SN 字段名
            string sql = @"
                INSERT INTO Assets_Master 
                (SW_No, Site, Device_Type, Owner_Chinese_Name, Host_SN, Host_Name, Processor, RAM, Hard_disk, OS, Buy_Date, STATUS, UpdatedAt)
                VALUES 
                (@swNo, @site, @deviceType, @ownerCN, @hostSN, @hostName, @cpu, @ram, @disk, @os, @buyDate, @status, GETDATE())";

            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@site", site),
                new SqlParameter("@deviceType", deviceType),
                new SqlParameter("@ownerCN", ownerCN),
                new SqlParameter("@hostSN", hostSN),
                new SqlParameter("@hostName", hostName),
                new SqlParameter("@cpu", cpu),
                new SqlParameter("@ram", ram),
                new SqlParameter("@disk", disk),
                new SqlParameter("@os", os),
                new SqlParameter("@buyDate", buyDate),
                new SqlParameter("@status", string.IsNullOrEmpty(status) ? "In Stock" : status)
            };

            try
            {
                int rows = SqlHelper.ExecuteNonQuery(sql, parameters);

                if (rows > 0)
                {
                    string deviceTag = $"【{deviceType} | 主机名:{hostName}】";
                    // 🌟 修复：去除双引号，传入动态当前用户名
                    string operatorName = CurrentUser.RealName ?? "IT管理员";
                    SqlHelper.WriteLog(swNo, "新增设备", $"新设备入库 {deviceTag}，姓名:[{ownerCN}]", operatorName);

                    MessageBox.Show("设备信息完整录入成功！", "入库成功");
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存失败，具体原因：" + ex.Message, "系统错误");
            }
        }

        private void Form2_Load(object sender, EventArgs e)
        {

        }
    }
}