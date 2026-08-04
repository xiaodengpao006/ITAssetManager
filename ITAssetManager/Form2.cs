using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class Form2 : Form
    {
        public Form2()
        {
            InitializeComponent();
        }

        private void textBox1_TextChanged(object sender, EventArgs e)
        {

        }

        private void button1_Click(object sender, EventArgs e)
        {
            // 1. 获取界面控件上的输入值
            string swNo = txtSWNo.Text.Trim(); // 假设你的资产编号输入框叫 txtSwNo
            string site = cmbSite.Text;
            string deviceType = cmbDeviceType.Text;
            string ownerCN = txtOwnerCN.Text.Trim();
            string hostSN = txtHostSN.Text.Trim();
            string hostName = txtHostSN.Text.Trim();
            string cpu = txtCPU.Text.Trim();
            string ram = txtRAM.Text.Trim();
            string disk = txtDisk.Text.Trim();
            string os = txtOS.Text.Trim();
            string buyDate = dateTimePicker1.Value.ToString("yyyy-MM-dd");
            string status = cmbStatus.Text;

            // 非空基础校验
            if (string.IsNullOrEmpty(swNo))
            {
                MessageBox.Show("请输入资产编号！", "提示");
                return;
            }

            // 2. 编写精简的 INSERT 语句（使用 GETDATE() 自动记录录入时间）
            string sql = @"
        INSERT INTO Assets_Master 
        (SW_No, Site, Device_Type, Owner_Chinese_Name, [Host_S/N], Host_Name, Processor, RAM, Hard_disk, OS, Buy_Date, STATUS, UpdatedAt)
        VALUES 
        (@swNo, @site, @deviceType, @ownerCN, @hostSN, @hostName, @cpu, @ram, @disk, @os, @buyDate, @status, GETDATE())";

            // 3. 参数打包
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
        new SqlParameter("@status", status)
            };

            try
            {
                // 🌟 4. 使用 SqlHelper 一行代码搞定数据插入！
                int rows = SqlHelper.ExecuteNonQuery(sql, parameters);

                if (rows > 0)
                {
                    // 🌟 5. 写入详细的新增设备日志（带设备类型和主机名）
                    string deviceTag = $"【{deviceType} | 主机名:{hostName}】";
                    SqlHelper.WriteLog(swNo, "新增设备", $"新设备入库 {deviceTag}，责任人:[{ownerCN}]", "CurrentUser.RealName");

                    MessageBox.Show("设备信息完整录入成功！", "入库成功");
                    this.Close(); // 关闭窗口
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存失败，具体原因：" + ex.Message, "系统错误");
            }
        }

        private void label6_Click(object sender, EventArgs e)
        {

        }

        private void label7_Click(object sender, EventArgs e)
        {

        }

        private void textBox5_TextChanged(object sender, EventArgs e)
        {

        }

        private void label9_Click(object sender, EventArgs e)
        {

        }

        private void label10_Click(object sender, EventArgs e)
        {

        }

        private void textBox3_TextChanged(object sender, EventArgs e)
        {

        }

        private void dateTimePicker1_ValueChanged(object sender, EventArgs e)
        {

        }

        private void textBox12_TextChanged(object sender, EventArgs e)
        {

        }

        private void Form2_Load(object sender, EventArgs e)
        {

        }
    }
}
