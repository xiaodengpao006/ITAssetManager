using Microsoft.Data.SqlClient;
using Sunny.UI;
using System;
using System.Data;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormImport : UIForm
    {
        private DataTable importTable;

        public FormImport()
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 10]

            this.Text = "批量资产数据导入";
            this.StartPosition = FormStartPosition.CenterParent;
            this.Width = 900;
            this.Height = 500;
        }

        // 🌟 1. 下载标准的导入 CSV 模板
        private void btnDownloadTemplate_Click(object sender, EventArgs e)
        {
            SaveFileDialog sfd = new SaveFileDialog();
            sfd.Filter = "CSV 文件 (*.csv)|*.csv";
            sfd.FileName = "IT资产批量导入模板.csv";

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    using (StreamWriter sw = new StreamWriter(sfd.FileName, false, Encoding.UTF8))
                    {
                        // 写入标准表头
                        sw.WriteLine("资产编号,厂区,使用部门,设备类型,品牌,型号,序列号,主机名,处理器,内存,硬盘,操作系统,防毒软件,姓名,状态");
                        // 写入一行示例数据
                        sw.WriteLine("BGX-TEST-001,BGX,ICT,Desktop,DELL,OptiPlex 7090,SN12345678,PC-ICT-001,i7-11700,16GB,512GB SSD,Windows 11,Kaspersky,张三,In Stock");
                    }
                    MessageBox.Show("模板下载成功！填写数据后另存为 UTF-8 CSV 格式即可导入。", "提示");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("模板保存失败：" + ex.Message, "错误");
                }
            }
        }

        // 🌟 2. 选择 CSV 文件并解析预览
        private void btnSelectFile_Click(object sender, EventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog();
            ofd.Filter = "CSV 文件 (*.csv)|*.csv";

            if (ofd.ShowDialog() == DialogResult.OK)
            {
                lblFilePath.Text = ofd.FileName;
                ParseCsvFile(ofd.FileName);
            }
        }

        // 🌟 3. 解析 CSV 文件到 DataGridView
        private void ParseCsvFile(string filePath)
        {
            try
            {
                importTable = new DataTable();
                string[] lines = File.ReadAllLines(filePath, Encoding.UTF8);

                if (lines.Length <= 1)
                {
                    MessageBox.Show("选中的 CSV 文件没有数据记录！", "提示");
                    return;
                }

                // 创建表头
                string[] headers = lines[0].Split(',');
                foreach (string header in headers)
                {
                    importTable.Columns.Add(header.Trim());
                }

                // 填充数据行（带列数对齐容错）
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    string[] fields = lines[i].Split(',');

                    // 补齐或截断，确保数组长度与列数一致，防止溢出崩溃
                    string[] rowData = new string[importTable.Columns.Count];
                    for (int j = 0; j < importTable.Columns.Count; j++)
                    {
                        rowData[j] = j < fields.Length ? fields[j].Trim() : "";
                    }
                    importTable.Rows.Add(rowData);
                }

                dgvPreview.DataSource = importTable;
                btnImport.Enabled = importTable.Rows.Count > 0;
                MessageBox.Show($"成功读取 {importTable.Rows.Count} 条记录，请核对预览无误后点击【确认批量导入】！", "读取成功");
            }
            catch (Exception ex)
            {
                MessageBox.Show("解析 CSV 文件失败，请检查文件是否被 Excel 打开占用了。\n错误信息：" + ex.Message, "错误");
            }
        }

        // 🌟 4. 确认批量导入数据库
        private void btnImport_Click(object sender, EventArgs e)
        {
            if (importTable == null || importTable.Rows.Count == 0) return;

            int successCount = 0;
            int skipCount = 0;

            foreach (DataRow row in importTable.Rows)
            {
                string swNo = row["资产编号"]?.ToString().Trim();
                if (string.IsNullOrEmpty(swNo)) continue;

                // 检查资产编号是否在数据库中已存在（重复校验）
                string checkSql = "SELECT COUNT(*) FROM Assets_Master WHERE SW_No = @swNo";
                DataTable dtCheck = SqlHelper.ExecuteTable(checkSql, new SqlParameter("@swNo", swNo));

                if (Convert.ToInt32(dtCheck.Rows[0][0]) > 0)
                {
                    skipCount++; // 已存在则跳过，防止主键冲突
                    continue;
                }

                // 插入新记录
                string insertSql = @"
                    INSERT INTO Assets_Master 
                    (SW_No, Site, Department, Device_Type, Brand, Model, [Host_SN], Host_Name, Processor, RAM, Hard_disk, OS, Antivirus, Owner_Chinese_Name, STATUS, UpdatedAt)
                    VALUES 
                    (@swNo, @site, @dept, @deviceType, @brand, @model, @hostSN, @hostName, @cpu, @ram, @disk, @os, @antivirus, @owner, @status, GETDATE())";

                SqlParameter[] parameters = new SqlParameter[]
                {
                    new SqlParameter("@swNo", swNo),
                    new SqlParameter("@site", row["厂区"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@dept", row["使用部门"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@deviceType", row["设备类型"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@brand", row["品牌"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@model", row["型号"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@hostSN", row["序列号"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@hostName", row["主机名"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@cpu", row["处理器"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@ram", row["内存"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@disk", row["硬盘"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@os", row["操作系统"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@antivirus", row["防毒软件"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@owner", row["姓名"]?.ToString().Trim() ?? ""),
                    new SqlParameter("@status", string.IsNullOrEmpty(row["状态"]?.ToString()) ? "In Stock" : row["状态"].ToString().Trim())
                };

                try
                {
                    int rows = SqlHelper.ExecuteNonQuery(insertSql, parameters);
                    if (rows > 0)
                    {
                        successCount++;
                        // 写入审计日志
                        SqlHelper.WriteLog(swNo, "批量导入", $"Excel 批量入库新资产，姓名:[{row["姓名"]}]", CurrentUser.RealName ?? "Admin");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"资产 {swNo} 导入失败：" + ex.Message);
                }
            }

            MessageBox.Show($"批量导入完成！\n成功导入：{successCount} 条\n重复跳过：{skipCount} 条", "导入结果");
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void dgvPreview_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {

        }
    }
}