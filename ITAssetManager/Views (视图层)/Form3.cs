using Microsoft.Data.SqlClient;
using Sunny.UI;
using System;
using System.Collections.Generic;
using System.Data;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class Form3 : UIForm
    {
        // 保存传进来的资产编号
        string editSwNo = "";

        public Form3(string swNo)
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 8]
            editSwNo = swNo;
        }

        // 🌟 1. 窗口加载时，直接调用写好的 LoadAssetData 方法！
        private void Form3_Load(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(editSwNo))
            {
                LoadAssetData(editSwNo);
            }
        }

        // 🌟 2. 确认修改按钮事件
        private void button1_Click(object sender, EventArgs e)
        {
            // 保存前，先查出数据库里的【旧数据】
            string selectSql = "SELECT * FROM Assets_Master WHERE SW_No = @swNo";
            DataTable dtOld = SqlHelper.ExecuteTable(selectSql, new SqlParameter("@swNo", editSwNo));

            if (dtOld.Rows.Count == 0)
            {
                MessageBox.Show("错误：未找到该设备记录！", "提示");
                return;
            }

            DataRow oldRow = dtOld.Rows[0];

            // 对比新旧值，记录具体改了什么
            List<string> changeList = new List<string>();

            string oldOwner = oldRow["Owner_Chinese_Name"]?.ToString().Trim();
            string newOwner = txtOwnerCN.Text.Trim();
            if (oldOwner != newOwner) changeList.Add($"姓名:[{oldOwner}]->[{newOwner}]");

            string oldDept = oldRow["Department"]?.ToString().Trim();
            string newDept = cmbDepartment.Text.Trim();
            if (oldDept != newDept) changeList.Add($"部门:[{oldDept}]->[{newDept}]");

            string oldStatus = oldRow["STATUS"]?.ToString().Trim();
            string newStatus = cmbStatus.Text.Trim();
            if (oldStatus != newStatus) changeList.Add($"状态:[{oldStatus}]->[{newStatus}]");

            string oldModel = oldRow["Model"]?.ToString().Trim();
            string newModel = txtModel.Text.Trim();
            if (oldModel != newModel) changeList.Add($"型号:[{oldModel}]->[{newModel}]");

            // 拼接日志设备标识
            string devType = oldRow["Device_Type"]?.ToString().Trim();
            string model = oldRow["Model"]?.ToString().Trim();
            string hostName = oldRow["Host_Name"]?.ToString().Trim();
            string deviceTag = $"【{devType} {model} | 主机名:{hostName}】";

            string logDetails = changeList.Count > 0
                ? $"{deviceTag} 修改项：" + string.Join("; ", changeList)
                : $"{deviceTag} 未修改任何内容";

            // 执行数据库更新 SQL
            string sql = @"
                UPDATE Assets_Master 
                SET Site = @site, 
                    Department = @department,
                    Device_Type = @deviceType, 
                    Brand = @brand,
                    Model = @model,
                    Owner_Chinese_Name = @ownerCN, 
                    [Host_SN] = @hostSN, 
                    Host_Name = @hostName,
                    Processor = @cpu, 
                    RAM = @ram, 
                    Hard_disk = @disk, 
                    OS = @os, 
                    Antivirus = @antivirus,
                    STATUS = @status,
                    UpdatedAt = GETDATE()
                WHERE SW_No = @swNo";

            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@swNo", editSwNo),
                new SqlParameter("@site", cmbSite.Text),
                new SqlParameter("@department", cmbDepartment.Text),
                new SqlParameter("@deviceType", cmbDeviceType.Text),
                new SqlParameter("@brand", txtBrand.Text.Trim()),
                new SqlParameter("@model", txtModel.Text.Trim()),
                new SqlParameter("@ownerCN", txtOwnerCN.Text.Trim()),
                new SqlParameter("@hostSN", txtHostSN.Text.Trim()),
                new SqlParameter("@hostName", txtHostName.Text.Trim()),
                new SqlParameter("@cpu", txtCPU.Text.Trim()),
                new SqlParameter("@ram", txtRAM.Text.Trim()),
                new SqlParameter("@disk", txtDisk.Text.Trim()),
                new SqlParameter("@os", txtOS.Text.Trim()),
                new SqlParameter("@antivirus", cmbAntivirus.Text),
                new SqlParameter("@status", cmbStatus.Text)
            };

            try
            {
                int rows = SqlHelper.ExecuteNonQuery(sql, parameters);

                if (rows > 0)
                {
                    // 修改成功后写入日志（仅写入一次）
                    SqlHelper.WriteLog(editSwNo, "修改设备", logDetails, CurrentUser.RealName ?? "IT管理员");

                    MessageBox.Show("所有设备信息修改成功！", "成功");
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("修改失败，原因：" + ex.Message, "系统错误");
            }
        }

        // 🌟 3. 防变空辅助函数
        private void SetComboValue(ComboBox cmb, object dbValue)
        {
            if (dbValue == null || dbValue == DBNull.Value) return;

            string val = dbValue.ToString().Trim();
            if (string.IsNullOrEmpty(val)) return;

            if (!cmb.Items.Contains(val))
            {
                cmb.Items.Add(val);
            }
            cmb.Text = val;
        }

        // 🌟 4. 从数据库加载资产数据填入界面
        private void LoadAssetData(string swNo)
        {
            string sql = "SELECT * FROM Assets_Master WHERE SW_No = @swNo";
            DataTable dt = SqlHelper.ExecuteTable(sql, new SqlParameter("@swNo", swNo));

            if (dt.Rows.Count > 0)
            {
                DataRow row = dt.Rows[0];

                // 基础文本框
                txtSWNo.Text = row["SW_No"]?.ToString();
                txtHostSN.Text = row["Host_SN"]?.ToString(); // 注意字段名为 Host_SN
                txtOwnerCN.Text = row["Owner_Chinese_Name"]?.ToString();
                txtBrand.Text = row["Brand"]?.ToString();
                txtHostName.Text = row["Host_Name"]?.ToString();
                txtModel.Text = row["Model"]?.ToString();
                txtCPU.Text = row["Processor"]?.ToString();
                txtRAM.Text = row["RAM"]?.ToString();
                txtDisk.Text = row["Hard_disk"]?.ToString();
                txtOS.Text = row["OS"]?.ToString();

                // 下拉框防置空赋值
                SetComboValue(cmbSite, row["Site"]);
                SetComboValue(cmbDepartment, row["Department"]);
                SetComboValue(cmbDeviceType, row["Device_Type"]);
                SetComboValue(cmbAntivirus, row["Antivirus"]);
                SetComboValue(cmbStatus, row["STATUS"]);
            }
        }
    }
}