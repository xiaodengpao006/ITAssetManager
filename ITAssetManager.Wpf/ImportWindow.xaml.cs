using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 批量资产数据导入（迁移自 FormImport）：
    /// 下载模板 → 选择 CSV → 解析预览 → 校验列 → 批量入库（重复跳过 + 字典未知值统计提示）。
    /// </summary>
    public partial class ImportWindow : Window
    {
        private DataTable? _importTable;
        private readonly AssetRepository _assetRepository = new();
        private readonly DictRepository _dictRepository = new();

        private static readonly string[] RequiredColumns =
        {
            "资产编号", "厂区", "使用部门", "设备类型", "品牌", "型号", "序列号", "主机名",
            "处理器", "内存", "硬盘", "操作系统", "防毒软件", "姓名", "状态", "名称", "IP地址", "楼层"
        };

        public ImportWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
        }

        // ==================== 1. 下载模板 ====================

        private void BtnDownloadTemplate_Click(object sender, RoutedEventArgs e)
        {
            SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = "IT资产批量导入模板.csv"
            };
            if (sfd.ShowDialog() != true) return;

            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("资产编号,厂区,使用部门,设备类型,品牌,型号,序列号,主机名,处理器,内存,硬盘,操作系统,防毒软件,姓名,状态,名称,IP地址,楼层");
                sb.AppendLine("BGX-TEST-001,BGX,ICT,台式电脑,DELL,OptiPlex 7090,SN12345678,PC-ICT-001,i7-11700,16GB,512GB SSD,Windows 11,Kaspersky,张三,闲置,,,");
                File.WriteAllText(sfd.FileName, sb.ToString(), CsvUtils.Utf8Bom);
                MessageBox.Show("模板下载成功！可直接在 Excel 中打开填写，支持各种保存格式导入。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("模板保存失败：" + ex.Message, "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==================== 2. 选择文件并解析预览 ====================

        private void BtnSelectFile_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog { Filter = "CSV 文件 (*.csv)|*.csv" };
            if (ofd.ShowDialog() != true) return;

            lblFilePath.Text = ofd.FileName;
            ParseCsvFile(ofd.FileName);
        }

        private void ParseCsvFile(string filePath)
        {
            try
            {
                // 超大文件防护：全量读入内存 + 预览 DataTable，超限直接拒绝并提示拆分（避免 OOM / UI 卡死）
                long fileSize = new FileInfo(filePath).Length;
                if (fileSize > MaxImportFileBytes)
                {
                    MessageBox.Show($"文件过大（{fileSize / 1024.0 / 1024.0:0.0} MB），超过单次导入上限 {MaxImportFileBytes / 1024 / 1024} MB。\n请拆分后分批导入。",
                        "文件过大", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                List<string[]> records = ParseCsv(CsvUtils.ReadAllTextSmart(filePath));
                if (records.Count <= 1)
                {
                    MessageBox.Show("选中的 CSV 文件没有数据记录！", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (records.Count - 1 > MaxImportRows)
                {
                    MessageBox.Show($"数据行数（{records.Count - 1} 条）超过单次导入上限 {MaxImportRows:N0} 条。\n请拆分后分批导入。",
                        "数据量过大", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                _importTable = new DataTable();
                string[] headers = records[0];
                foreach (string header in headers)
                {
                    string columnName = header.Trim();
                    if (string.IsNullOrEmpty(columnName) || _importTable.Columns.Contains(columnName))
                    {
                        throw new InvalidDataException("CSV 表头包含空列名或重复列名。");
                    }
                    _importTable.Columns.Add(columnName);
                }

                string[] missingColumns = RequiredColumns.Where(c => !_importTable.Columns.Contains(c)).ToArray();
                if (missingColumns.Length > 0)
                {
                    throw new InvalidDataException("CSV 缺少必需列：" + string.Join("、", missingColumns));
                }

                // 填充数据行（带列数对齐容错）
                for (int i = 1; i < records.Count; i++)
                {
                    string[] fields = records[i];
                    if (fields.All(string.IsNullOrWhiteSpace)) continue;

                    string[] rowData = new string[_importTable.Columns.Count];
                    for (int j = 0; j < _importTable.Columns.Count; j++)
                    {
                        rowData[j] = j < fields.Length ? fields[j].Trim() : "";
                    }
                    _importTable.Rows.Add(rowData);
                }

                dgvPreview.ItemsSource = _importTable.DefaultView;
                btnImport.IsEnabled = _importTable.Rows.Count > 0;
                MessageBox.Show($"成功读取 {_importTable.Rows.Count} 条记录，请核对预览无误后点击【确认批量导入】！", "读取成功",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("解析 CSV 文件失败，请检查文件是否被 Excel 打开占用了。\n错误信息：" + ex.Message, "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>标准 RFC4180 CSV 解析（支持引号包裹字段与转义引号，统一走 CsvUtils 可单元测试）</summary>
        private static List<string[]> ParseCsv(string content) => CsvUtils.Parse(content);

        // 导入上限（防超大文件 OOM/卡死；正常资产台账规模远低于此）
        private const long MaxImportFileBytes = 100L * 1024 * 1024;   // 100 MB
        private const int MaxImportRows = 100_000;                    // 10 万条数据行

        // ==================== 3. 批量导入 ====================

        private async void BtnImport_Click(object sender, RoutedEventArgs e)
        {
            if (_importTable == null || _importTable.Rows.Count == 0) return;

            btnImport.IsEnabled = false;
            try
            {
                // 导入前加载字典值，导入后提示未收录值（减少脏数据）
                Dictionary<string, HashSet<string>> dictValues = new()
                {
                    [DictRepository.TypeSite] = new HashSet<string>(await _dictRepository.GetItemsAsync(DictRepository.TypeSite), StringComparer.OrdinalIgnoreCase),
                    [DictRepository.TypeDepartment] = new HashSet<string>(await _dictRepository.GetItemsAsync(DictRepository.TypeDepartment), StringComparer.OrdinalIgnoreCase),
                    [DictRepository.TypeDeviceType] = new HashSet<string>(await _dictRepository.GetItemsAsync(DictRepository.TypeDeviceType), StringComparer.OrdinalIgnoreCase)
                };
                Dictionary<string, Dictionary<string, int>> unknownValues = new();

                // 1) 收集待入库行：跳过空资产编号；文件内重复的资产编号只保留首条，后续行计为重复跳过
                List<DataRow> toInsert = new();
                HashSet<string> seenInFile = new(StringComparer.OrdinalIgnoreCase);
                int skipCount = 0;
                foreach (DataRow row in _importTable.Rows)
                {
                    string swNo = Cell(row, "资产编号");
                    if (string.IsNullOrEmpty(swNo)) continue;
                    if (!seenInFile.Add(swNo))
                    {
                        skipCount++;
                        continue;
                    }
                    toInsert.Add(row);
                }

                // 2) 批量查重（下沉至仓储层）：一次 IN 查询拿回全部已存在的资产编号
                HashSet<string> existingSwNos = await _assetRepository.GetExistingSwNosAsync(toInsert.Select(r => Cell(r, "资产编号")));

                // 3) 行级校验（与库字段宽度对齐，避免 BulkCopy 因单行超长整批回滚）；
                //    通过校验的行进入批量写入表，失败行收集明细供结果对话框展示
                DataTable masterTable = BuildMasterBulkTable();
                DataTable logTable = BuildLogBulkTable();
                List<string> failures = new();
                int failedCount = 0;

                foreach (DataRow row in toInsert)
                {
                    string swNo = Cell(row, "资产编号");
                    if (existingSwNos.Contains(swNo))
                    {
                        skipCount++;
                        continue;
                    }

                    string? error = ValidateImportRow(row);
                    if (error != null)
                    {
                        failedCount++;
                        failures.Add($"第 {row.Table.Rows.IndexOf(row) + 1} 行 [{swNo}]：{error}");
                        continue;
                    }

                    TrackUnknown(unknownValues, "厂区", Cell(row, "厂区"), dictValues[DictRepository.TypeSite]);
                    TrackUnknown(unknownValues, "部门", Cell(row, "使用部门"), dictValues[DictRepository.TypeDepartment]);
                    TrackUnknown(unknownValues, "设备类型", Cell(row, "设备类型"), dictValues[DictRepository.TypeDeviceType]);

                    masterTable.Rows.Add(
                        swNo, Cell(row, "厂区"), Cell(row, "使用部门"), Cell(row, "设备类型"),
                        Cell(row, "品牌"), Cell(row, "型号"), Cell(row, "序列号"), Cell(row, "主机名"),
                        Cell(row, "处理器"), Cell(row, "内存"), Cell(row, "硬盘"), Cell(row, "操作系统"),
                        Cell(row, "防毒软件"), Cell(row, "姓名"),
                        string.IsNullOrEmpty(Cell(row, "状态")) ? AssetStatus.InStock : Cell(row, "状态"),
                        Cell(row, "名称"), Cell(row, "IP地址"), Cell(row, "楼层"), DateTime.Now);

                    logTable.Rows.Add(swNo, "批量导入",
                        $"Excel 批量入库新资产，姓名:[{Cell(row, "姓名")}]",
                        CurrentUser.RealName ?? "Admin", DateTime.Now);
                }

                // 4) 仓储层单事务 + SqlBulkCopy 整批写入（资产主表 + 操作日志），任一步失败整体回滚
                int successCount = 0;
                if (masterTable.Rows.Count > 0)
                {
                    var (ok, errorMsg, insertedCount) = await _assetRepository.BulkImportAssetsAsync(masterTable, logTable);
                    if (ok)
                    {
                        successCount = insertedCount;
                    }
                    else
                    {
                        failedCount += masterTable.Rows.Count;
                        failures.Insert(0, $"整批写入失败（已整体回滚，未写入任何数据）：{errorMsg}");
                    }
                }

                string msg = $"批量导入完成！\n成功导入：{successCount} 条\n重复跳过：{skipCount} 条\n失败：{failedCount} 条";
                if (failedCount > 0)
                {
                    msg += "\n\n失败明细：\n" + string.Join("\n", failures.Take(20));
                    if (failures.Count > 20)
                    {
                        msg += $"\n…等共 {failures.Count} 条";
                    }
                }

                string unknownMsg = BuildUnknownMessage(unknownValues);
                if (!string.IsNullOrEmpty(unknownMsg))
                {
                    msg += "\n\n以下值不在字典中（不影响本次导入，建议到【字典维护】添加/一键同步统一管理）：\n" + unknownMsg;
                }

                MessageBox.Show(msg, "导入结果", MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量导入失败：" + ex.Message, "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnImport.IsEnabled = true;
            }
        }

        /// <summary>Assets_Master 批量写入表（列名与库字段一一对应，供 SqlBulkCopy 映射）</summary>
        private static DataTable BuildMasterBulkTable()
        {
            DataTable dt = new DataTable("Assets_Master");
            dt.Columns.Add("SW_No", typeof(string));
            dt.Columns.Add("Site", typeof(string));
            dt.Columns.Add("Department", typeof(string));
            dt.Columns.Add("Device_Type", typeof(string));
            dt.Columns.Add("Brand", typeof(string));
            dt.Columns.Add("Model", typeof(string));
            dt.Columns.Add("Host_SN", typeof(string));
            dt.Columns.Add("Host_Name", typeof(string));
            dt.Columns.Add("Processor", typeof(string));
            dt.Columns.Add("RAM", typeof(string));
            dt.Columns.Add("Hard_disk", typeof(string));
            dt.Columns.Add("OS", typeof(string));
            dt.Columns.Add("Antivirus", typeof(string));
            dt.Columns.Add("Owner_Chinese_Name", typeof(string));
            dt.Columns.Add("STATUS", typeof(string));
            dt.Columns.Add("Asset_Name", typeof(string));
            dt.Columns.Add("IP_Address", typeof(string));
            dt.Columns.Add("Floor", typeof(string));
            dt.Columns.Add("UpdatedAt", typeof(DateTime));
            return dt;
        }

        /// <summary>Asset_Logs 批量写入表（与主表同一事务写入，保证“入库必有日志”）</summary>
        private static DataTable BuildLogBulkTable()
        {
            DataTable dt = new DataTable("Asset_Logs");
            dt.Columns.Add("SW_No", typeof(string));
            dt.Columns.Add("Action_Type", typeof(string));
            dt.Columns.Add("Change_Details", typeof(string));
            dt.Columns.Add("Operator", typeof(string));
            dt.Columns.Add("Log_Time", typeof(DateTime));
            return dt;
        }

        /// <summary>导入列 → 库字段最大宽度（与 Assets_Master 结构对齐；超长会触发整批回滚，故入库前预检）</summary>
        private static readonly Dictionary<string, int> ImportColumnMaxLength = new()
        {
            ["资产编号"] = 20,
            ["厂区"] = 50,
            ["使用部门"] = 100,
            ["设备类型"] = 50,
            ["品牌"] = 100,
            ["型号"] = 100,
            ["序列号"] = 100,
            ["主机名"] = 100,
            ["处理器"] = 300,
            ["内存"] = 50,
            ["硬盘"] = 50,
            ["操作系统"] = 100,
            ["防毒软件"] = 100,
            ["姓名"] = 100,
            ["状态"] = 30,
            ["名称"] = 200,
            ["IP地址"] = 255,
            ["楼层"] = 50
        };

        /// <summary>行级校验：任一非空单元格超过库字段宽度时返回错误描述（失败行只跳过，不影响其余行）</summary>
        private static string? ValidateImportRow(DataRow row)
        {
            foreach (var (column, maxLength) in ImportColumnMaxLength)
            {
                string value = Cell(row, column);
                if (value.Length > maxLength)
                {
                    return $"字段[{column}]长度 {value.Length} 超过上限 {maxLength}";
                }
            }
            return null;
        }

        private static string Cell(DataRow row, string column)
            => row[column]?.ToString()?.Trim() ?? "";

        private static void TrackUnknown(Dictionary<string, Dictionary<string, int>> map, string field, string value, HashSet<string> dictSet)
        {
            if (string.IsNullOrEmpty(value) || dictSet.Contains(value)) return;

            if (!map.TryGetValue(field, out Dictionary<string, int>? counts))
            {
                counts = new Dictionary<string, int>();
                map[field] = counts;
            }
            counts[value] = counts.TryGetValue(value, out int c) ? c + 1 : 1;
        }

        private static string BuildUnknownMessage(Dictionary<string, Dictionary<string, int>> map)
        {
            if (map.Count == 0) return "";

            List<string> lines = new();
            foreach (var (field, counts) in map)
            {
                var top = counts.OrderByDescending(kv => kv.Value).Take(8).ToList();
                string detail = string.Join(", ", top.Select(kv => $"{kv.Key}({kv.Value}条)"));
                if (counts.Count > top.Count)
                {
                    detail += $" 等 {counts.Count} 个值";
                }
                lines.Add($"{field}: {detail}");
            }
            return string.Join("\n", lines);
        }
    }
}
