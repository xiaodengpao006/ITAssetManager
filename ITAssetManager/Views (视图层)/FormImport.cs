using Sunny.UI;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormImport : UIForm
    {
        private DataTable? importTable;
        private readonly AssetRepository _assetRepository = new AssetRepository();

        public FormImport()
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 10]

            this.Text = "批量资产数据导入";
            this.StartPosition = FormStartPosition.CenterParent;
        }

        // 🌟 1. 下载标准的导入 CSV 模板
        private void btnDownloadTemplate_Click(object sender, EventArgs e)
        {
            SaveFileDialog sfd = new SaveFileDialog();
            sfd.Filter = "CSV 文件 (*.csv)|*.csv";
            sfd.FileName = "IT资产批量导入模板.csv";
            DialogHelper.PrepareSave(sfd);

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                DialogHelper.Remember(sfd);
                try
                {
                    using (StreamWriter sw = new StreamWriter(sfd.FileName, false, CsvUtils.Utf8Bom))
                    {
                        // 写入标准表头
                        sw.WriteLine("资产编号,厂区,使用部门,设备类型,品牌,型号,序列号,主机名,处理器,内存,硬盘,操作系统,防毒软件,姓名,状态");
                        // 写入一行示例数据
                        sw.WriteLine("BGX-TEST-001,BGX,ICT,Desktop,DELL,OptiPlex 7090,SN12345678,PC-ICT-001,i7-11700,16GB,512GB SSD,Windows 11,Kaspersky,张三,In Stock");
                    }
                    MessageBox.Show("模板下载成功！可直接在 Excel 中打开填写，支持各种保存格式导入。", "提示");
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
            DialogHelper.PrepareOpen(ofd);

            if (ofd.ShowDialog() == DialogResult.OK)
            {
                DialogHelper.Remember(ofd);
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
                string[] lines = CsvUtils.ReadAllLinesSmart(filePath);

                if (lines.Length <= 1)
                {
                    MessageBox.Show("选中的 CSV 文件没有数据记录！", "提示");
                    return;
                }

                // 创建表头
                string[] headers = ParseCsvLine(lines[0]);
                foreach (string header in headers)
                {
                    importTable.Columns.Add(header.Trim());
                }

                // 填充数据行（带列数对齐容错）
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    string[] fields = ParseCsvLine(lines[i]);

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
                lblResult.Text = $"成功读取 {importTable.Rows.Count} 条记录，请核对预览无误后点击【确认批量导入】";
                MessageBox.Show($"成功读取 {importTable.Rows.Count} 条记录，请核对预览无误后点击【确认批量导入】！", "读取成功");
            }
            catch (Exception ex)
            {
                MessageBox.Show("解析 CSV 文件失败，请检查文件是否被 Excel 打开占用了。\n错误信息：" + ex.Message, "错误");
            }
        }

        // 🌟 4. 确认批量导入数据库
        private async void btnImport_Click(object sender, EventArgs e)
        {
            if (importTable == null || importTable.Rows.Count == 0) return;

            // 把预览表格的行转换为强类型 Asset 集合
            List<Asset> assets = new List<Asset>();
            foreach (DataRow row in importTable.Rows)
            {
                string swNo = row["资产编号"]?.ToString()?.Trim() ?? "";
                if (string.IsNullOrEmpty(swNo)) continue;

                assets.Add(new Asset
                {
                    SwNo = swNo,
                    Site = row["厂区"]?.ToString()?.Trim() ?? "",
                    Department = row["使用部门"]?.ToString()?.Trim() ?? "",
                    DeviceType = row["设备类型"]?.ToString()?.Trim() ?? "",
                    Brand = row["品牌"]?.ToString()?.Trim() ?? "",
                    Model = row["型号"]?.ToString()?.Trim() ?? "",
                    HostSN = row["序列号"]?.ToString()?.Trim() ?? "",
                    HostName = row["主机名"]?.ToString()?.Trim() ?? "",
                    Processor = row["处理器"]?.ToString()?.Trim() ?? "",
                    RAM = row["内存"]?.ToString()?.Trim() ?? "",
                    HardDisk = row["硬盘"]?.ToString()?.Trim() ?? "",
                    OS = row["操作系统"]?.ToString()?.Trim() ?? "",
                    Antivirus = row["防毒软件"]?.ToString()?.Trim() ?? "",
                    OwnerName = row["姓名"]?.ToString()?.Trim() ?? "",
                    Status = row["状态"]?.ToString()?.Trim() ?? ""
                });
            }

            var (successCount, skipCount) = await _assetRepository.BatchImportAssetsAsync(assets, CurrentUser.RealName ?? "Admin");

            MessageBox.Show($"批量导入完成！\n成功导入：{successCount} 条\n重复跳过：{skipCount} 条", "导入结果");
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void dgvPreview_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {

        }

        /// <summary>
        /// RFC4180 兼容的 CSV 单行解析：正确处理引号包裹、引号转义（""）以及字段内逗号。
        /// 与导出时的 CsvEscape 转义逻辑对称。
        /// </summary>
        private static string[] ParseCsvLine(string line)
        {
            List<string> fields = new List<string>();
            if (string.IsNullOrEmpty(line)) return fields.ToArray();

            StringBuilder field = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (inQuotes)
                {
                    if (c == '"')
                    {
                        // 连续两个引号表示转义的引号
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(c);
                    }
                }
                else
                {
                    if (c == '"' && field.Length == 0)
                    {
                        inQuotes = true; // 字段以引号开始
                    }
                    else if (c == ',')
                    {
                        fields.Add(field.ToString());
                        field.Clear();
                    }
                    else
                    {
                        field.Append(c);
                    }
                }
            }

            fields.Add(field.ToString()); // 最后一个字段
            return fields.ToArray();
        }
    }
}