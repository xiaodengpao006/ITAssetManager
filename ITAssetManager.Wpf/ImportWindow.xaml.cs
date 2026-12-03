using ClosedXML.Excel;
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
        private readonly List<ImportDryRunIssue> _dryRunIssues = new();

        
        private static readonly Dictionary<string, string[]> ColumnSynonyms = new(StringComparer.OrdinalIgnoreCase)
        {
            ["资产编号"] = new[] { "资产编号", "资产号", "编号", "AssetNo", "Asset_No", "设备编号", "SW_No", "SWNo", "资产编码", "标签号" },
            ["序列号"] = new[] { "序列号", "SN", "主机SN", "Host_SN", "Serial", "服务编号", "出厂序列号", "ServiceTag", "主机序列号" },
            ["姓名"] = new[] { "姓名", "使用人", "使用者", "领用人", "责任人", "User", "Owner", "员工姓名", "保管人", "使用人姓名", "操作人" },
            ["使用部门"] = new[] { "使用部门", "部门", "所属部门", "Department", "Dept", "领用部门", "车间/部门", "科室" },
            ["厂区"] = new[] { "厂区", "园区", "站点", "Site", "分支", "所属厂区", "工厂" },
            ["设备类型"] = new[] { "设备类型", "类型", "资产类型", "类别", "Device_Type", "DeviceType", "设备种类", "设备大类" },
            ["品牌"] = new[] { "品牌", "厂商", "Brand", "Manufacturer", "生产商", "设备品牌" },
            ["型号"] = new[] { "型号", "规格型号", "Model", "设备型号", "规格" },
            ["主机名"] = new[] { "主机名", "设备名称", "电脑名", "Host_Name", "HostName", "ComputerName", "计算机名" },
            ["处理器"] = new[] { "处理器", "CPU", "Processor", "处理器型号", "CPU型号" },
            ["内存"] = new[] { "内存", "RAM", "Memory", "内存容量", "运行内存" },
            ["硬盘"] = new[] { "硬盘", "存储", "HardDisk", "Disk", "硬盘容量", "SSD", "主硬盘" },
            ["操作系统"] = new[] { "操作系统", "系统", "OS", "Operating_System", "OS版本", "系统版本" },
            ["防毒软件"] = new[] { "防毒软件", "杀毒软件", "Antivirus", "安全卫士", "EDR" },
            ["状态"] = new[] { "状态", "资产状态", "使用状态", "Status", "设备状态", "当前状态" },
            ["名称"] = new[] { "名称", "备注名称", "Asset_Name", "资产名", "资产描述" },
            ["IP地址"] = new[] { "IP地址", "IP", "IP_Address", "网络地址", "IPAddress", "内网IP" },
            ["楼层"] = new[] { "楼层", "存放位置", "办公室", "Floor", "房间", "位置", "工位" }
        };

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
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx|CSV 逗号分隔文件 (*.csv)|*.csv",
                FileName = "IT资产批量导入模板.xlsx"
            };
            if (sfd.ShowDialog() != true) return;

            try
            {
                if (sfd.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                {
                    using var wb = new XLWorkbook();
                    var ws = wb.Worksheets.Add("资产导入模板");
                    for (int c = 0; c < RequiredColumns.Length; c++)
                    {
                        var cell = ws.Cell(1, c + 1);
                        cell.Value = RequiredColumns[c];
                        cell.Style.Font.Bold = true;
                        cell.Style.Font.FontColor = XLColor.White;
                        cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#2563EB");
                        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    }

                    // 填充示例行
                    object[] sample = { "BGX-TEST-001", "BGX", "ICT", "台式电脑", "DELL", "OptiPlex 7090", "SN12345678", "PC-ICT-001", "i7-11700", "16GB", "512GB SSD", "Windows 11", "Kaspersky", "张三", "在用", "研发工作站", "192.168.1.100", "3F" };
                    for (int c = 0; c < sample.Length; c++)
                    {
                        ws.Cell(2, c + 1).Value = sample[c]?.ToString() ?? "";
                    }
                    ws.Columns().AdjustToContents();
                    wb.SaveAs(sfd.FileName);
                }
                else
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine(string.Join(",", RequiredColumns));
                    sb.AppendLine("BGX-TEST-001,BGX,ICT,台式电脑,DELL,OptiPlex 7090,SN12345678,PC-ICT-001,i7-11700,16GB,512GB SSD,Windows 11,Kaspersky,张三,在用,研发工作站,192.168.1.100,3F");
                    File.WriteAllText(sfd.FileName, sb.ToString(), CsvUtils.Utf8Bom);
                }
                MessageBox.Show("模板下载成功！支持在 Excel 中直接编辑并回传导入。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("模板保存失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==================== 2. 选择文件并解析预览 ====================

        private async void BtnSelectFile_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "支持的数据文件 (*.xlsx;*.csv)|*.xlsx;*.csv|Excel 工作簿 (*.xlsx)|*.xlsx|CSV 逗号分隔文件 (*.csv)|*.csv"
            };
            if (ofd.ShowDialog() != true) return;

            lblFilePath.Text = ofd.FileName;
            await ParseDataFileAsync(ofd.FileName);
        }

        private void UpdateImportProgress(int percent, string message, bool isIndeterminate = false)
        {
            pnlProgress.Visibility = Visibility.Visible;
            pbImportProgress.IsIndeterminate = isIndeterminate;
            if (!isIndeterminate)
            {
                int clamped = Math.Clamp(percent, 0, 100);
                pbImportProgress.Value = clamped;
                lblImportPercent.Text = $"{clamped}%";
            }
            lblImportStep.Text = message;
        }

        private async Task ParseDataFileAsync(string filePath)
        {
            try
            {
                long fileSize = new FileInfo(filePath).Length;
                if (fileSize > MaxImportFileBytes)
                {
                    MessageBox.Show($"文件过大（{fileSize / 1024.0 / 1024.0:0.0} MB），超过单次导入上限 {MaxImportFileBytes / 1024 / 1024} MB。\n请拆分后分批导入。",
                        "文件过大", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                UpdateImportProgress(10, "正在读取并智能解析数据文件...", isIndeterminate: true);

                DataTable? dt = await Task.Run(() =>
                {
                    if (filePath.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || filePath.EndsWith(".xls", StringComparison.OrdinalIgnoreCase))
                    {
                        return ParseExcelFile(filePath);
                    }
                    else
                    {
                        return ParseCsvFile(filePath);
                    }
                });

                if (dt == null || dt.Rows.Count == 0)
                {
                    UpdateImportProgress(0, "选中的文件没有数据记录！");
                    MessageBox.Show("选中的文件没有数据记录！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (dt.Rows.Count > MaxImportRows)
                {
                    UpdateImportProgress(0, "数据量过大");
                    MessageBox.Show($"数据行数（{dt.Rows.Count} 条）超过单次导入上限 {MaxImportRows:N0} 条。\n请拆分后分批导入。",
                        "数据量过大", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                _importTable = dt;
                dgvPreview.ItemsSource = _importTable.DefaultView;
                btnDryRun.IsEnabled = _importTable.Rows.Count > 0;
                UpdateImportProgress(100, $"成功读取 {_importTable.Rows.Count} 条记录，正在自动执行沙箱预检校验...");

                await RunDryRunValidationAsync();
            }
            catch (Exception ex)
            {
                UpdateImportProgress(0, "解析失败：" + ex.Message);
                MessageBox.Show("解析文件失败，请检查文件是否被 Excel 打开占用。\n错误信息：" + ex.Message, "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static DataTable ParseExcelFile(string filePath)
        {
            using var wb = new XLWorkbook(filePath);
            var ws = wb.Worksheets.FirstOrDefault();
            if (ws == null) throw new InvalidDataException("工作簿中未包含任何工作表。");

            var firstRow = ws.FirstRowUsed();
            var lastRow = ws.LastRowUsed();
            if (firstRow == null || lastRow == null) return new DataTable();

            var rawHeaders = new List<string>();
            int headerCols = firstRow.LastCellUsed()?.Address.ColumnNumber ?? 1;
            int usedCols = ws.RangeUsed()?.LastColumnUsed()?.ColumnNumber() ?? 1;
            int colCount = Math.Max(headerCols, usedCols);

            for (int col = 1; col <= colCount; col++)
            {
                string header = ws.Cell(firstRow.RowNumber(), col).GetString().Trim();
                rawHeaders.Add(header);
            }

            var table = BuildStandardizedTable(rawHeaders);

            for (int row = firstRow.RowNumber() + 1; row <= lastRow.RowNumber(); row++)
            {
                var rowData = new string[table.Columns.Count];
                bool allEmpty = true;

                for (int col = 1; col <= colCount; col++)
                {
                    string rawVal = ws.Cell(row, col).GetString().Trim();
                    if (!string.IsNullOrEmpty(rawVal)) allEmpty = false;

                    string rawHeader = col - 1 < rawHeaders.Count ? rawHeaders[col - 1] : "";
                    string stdCol = MapToStandardColumn(rawHeader);
                    if (!string.IsNullOrEmpty(stdCol) && table.Columns.Contains(stdCol))
                    {
                        int targetIdx = table.Columns.IndexOf(stdCol);
                        if (targetIdx >= 0 && string.IsNullOrEmpty(rowData[targetIdx]))
                            rowData[targetIdx] = rawVal;
                    }
                }

                if (!allEmpty)
                {
                    for (int k = 0; k < rowData.Length; k++) rowData[k] ??= "";
                    table.Rows.Add(rowData);
                }
            }

            return table;
        }

        private static DataTable ParseCsvFile(string filePath)
        {
            List<string[]> recs = ParseCsv(CsvUtils.ReadAllTextSmart(filePath));
            if (recs.Count <= 1) return new DataTable();

            string[] rawHeaders = recs[0];
            var table = BuildStandardizedTable(rawHeaders);

            for (int i = 1; i < recs.Count; i++)
            {
                string[] fields = recs[i];
                if (fields.All(string.IsNullOrWhiteSpace)) continue;

                string[] rowData = new string[table.Columns.Count];
                for (int j = 0; j < fields.Length; j++)
                {
                    string rawHeader = j < rawHeaders.Length ? rawHeaders[j].Trim() : "";
                    string stdCol = MapToStandardColumn(rawHeader);
                    if (!string.IsNullOrEmpty(stdCol) && table.Columns.Contains(stdCol))
                    {
                        int targetIdx = table.Columns.IndexOf(stdCol);
                        if (targetIdx >= 0 && string.IsNullOrEmpty(rowData[targetIdx]))
                            rowData[targetIdx] = fields[j].Trim();
                    }
                }
                for (int k = 0; k < rowData.Length; k++) rowData[k] ??= "";
                table.Rows.Add(rowData);
            }

            return table;
        }

        private static string MapToStandardColumn(string rawHeader)
        {
            if (string.IsNullOrWhiteSpace(rawHeader)) return "";
            string trimmed = rawHeader.Trim();

            if (RequiredColumns.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
                return RequiredColumns.First(c => c.Equals(trimmed, StringComparison.OrdinalIgnoreCase));

            foreach (var kvp in ColumnSynonyms)
            {
                if (kvp.Value.Any(syn => syn.Equals(trimmed, StringComparison.OrdinalIgnoreCase) || trimmed.Contains(syn, StringComparison.OrdinalIgnoreCase)))
                {
                    return kvp.Key;
                }
            }
            return "";
        }

        private static DataTable BuildStandardizedTable(IEnumerable<string> rawHeaders)
        {
            var table = new DataTable();
            foreach (var col in RequiredColumns)
            {
                table.Columns.Add(col, typeof(string));
            }

            var mapped = rawHeaders.Select(MapToStandardColumn).Where(s => !string.IsNullOrEmpty(s)).ToHashSet();
            if (!mapped.Contains("资产编号") && !mapped.Contains("序列号"))
            {
                throw new InvalidDataException("导入文件必须至少包含【资产编号】或【序列号】主键列！已解析表头：" + string.Join("、", rawHeaders.Where(h => !string.IsNullOrWhiteSpace(h))));
            }

            return table;
        }

        // ==================== 2.5 导入沙箱预检校验 ====================

                private async void BtnDryRun_Click(object sender, RoutedEventArgs e)
        {
            await RunDryRunValidationAsync();
        }

        private async Task RunDryRunValidationAsync()
        {
            if (_importTable == null || _importTable.Rows.Count == 0) return;

            UpdateImportProgress(20, "正在执行导入沙箱预检校验...", isIndeterminate: true);
            _dryRunIssues.Clear();

            int totalRows = _importTable.Rows.Count;
            HashSet<string> seenSwNos = new(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenSNs = new(StringComparer.OrdinalIgnoreCase);

            var swNoList = new List<string>();
            foreach (DataRow r in _importTable.Rows)
            {
                string sw = Cell(r, "资产编号");
                if (!string.IsNullOrEmpty(sw)) swNoList.Add(sw);
            }

            HashSet<string> dbExisting = await _assetRepository.GetExistingSwNosAsync(swNoList);

            int errorCount = 0;
            int warningCount = 0;

            for (int i = 0; i < totalRows; i++)
            {
                DataRow r = _importTable.Rows[i];
                int lineNo = i + 2;
                string swNo = Cell(r, "资产编号");
                string sn = Cell(r, "序列号");
                string status = Cell(r, "状态");
                string dept = Cell(r, "使用部门");
                string devType = Cell(r, "设备类型");
                string owner = Cell(r, "姓名");

                // 字段超长行级阻断检测
                string? lenErr = ValidateImportRow(r);
                if (lenErr != null)
                {
                    errorCount++;
                    _dryRunIssues.Add(new ImportDryRunIssue
                    {
                        RowIndex = lineNo,
                        SwNo = swNo,
                        Severity = "高危阻断",
                        IssueItem = "字段长度超限",
                        Reason = lenErr,
                        Suggestion = "缩短该字段字符长度至数据库字段规范以内"
                    });
                }

                if (string.IsNullOrWhiteSpace(swNo))
                {
                    errorCount++;
                    _dryRunIssues.Add(new ImportDryRunIssue
                    {
                        RowIndex = lineNo,
                        SwNo = "-",
                        Severity = "高危阻断",
                        IssueItem = "资产编号缺失",
                        Reason = "未填写资产编号，无法作为台账唯一主键",
                        Suggestion = "请补齐符合编码规范的资产编号（如 BGX-PC-001）"
                    });
                    continue;
                }

                if (!seenSwNos.Add(swNo))
                {
                    errorCount++;
                    _dryRunIssues.Add(new ImportDryRunIssue
                    {
                        RowIndex = lineNo,
                        SwNo = swNo,
                        Severity = "高危阻断",
                        IssueItem = "文件内编号重复",
                        Reason = $"资产编号【{swNo}】在当前导入文件中多次出现",
                        Suggestion = "请核实并删除重复行，确保编号唯一"
                    });
                }

                if (dbExisting.Contains(swNo))
                {
                    // 增量补丁 / 跳过已有 / 强制覆盖模式专门用于处理已存在编号，记为一般提示/警告而非阻断错误
                    string strategyLabel = rbDeltaPatch?.IsChecked == true
                        ? "增量补丁（将仅更新有变更的非空字段）"
                        : (rbSkipExisting?.IsChecked == true ? "跳过已有（将保留现有台账记录）" : "强制覆盖（将覆盖现有台账记录）");
                    warningCount++;
                    _dryRunIssues.Add(new ImportDryRunIssue
                    {
                        RowIndex = lineNo,
                        SwNo = swNo,
                        Severity = "一般警告",
                        IssueItem = "主账已存在记录",
                        Reason = $"资产编号【{swNo}】在主台账中已存在，导入策略：{strategyLabel}",
                        Suggestion = "如确认按所选策略执行对账合并，可直接点击开始导入"
                    });
                }

                if (!string.IsNullOrWhiteSpace(sn) && sn != "-" && !seenSNs.Add(sn))
                {
                    warningCount++;
                    _dryRunIssues.Add(new ImportDryRunIssue
                    {
                        RowIndex = lineNo,
                        SwNo = swNo,
                        Severity = "一般警告",
                        IssueItem = "硬件序列号重号",
                        Reason = $"硬件序列号【{sn}】在文件中重复出现",
                        Suggestion = "请核对是否将同一台电脑或批次序列号误填"
                    });
                }

                if ((status.Contains("在用") || status.Equals("In Use", StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrWhiteSpace(dept) || string.IsNullOrWhiteSpace(owner)))
                {
                    warningCount++;
                    _dryRunIssues.Add(new ImportDryRunIssue
                    {
                        RowIndex = lineNo,
                        SwNo = swNo,
                        Severity = "一般警告",
                        IssueItem = "在用归属缺失",
                        Reason = "设备状态为【在用】，但未填写使用部门或使用人",
                        Suggestion = "建议补齐部门与姓名，避免产生账实不明设备"
                    });
                }

                if (string.IsNullOrWhiteSpace(devType))
                {
                    warningCount++;
                    _dryRunIssues.Add(new ImportDryRunIssue
                    {
                        RowIndex = lineNo,
                        SwNo = swNo,
                        Severity = "一般警告",
                        IssueItem = "设备类型未填",
                        Reason = "未填写设备类型（台式电脑/笔记本/服务器等）",
                        Suggestion = "建议填写标准设备类型便于分类治理"
                    });
                }
            }

            int blockedRows = _dryRunIssues.Where(x => x.Severity == "高危阻断").Select(x => x.RowIndex).Distinct().Count();
            int validCount = Math.Max(0, totalRows - blockedRows);

            lblStatTotal.Text = $"总计读取: {totalRows}";
            lblStatValid.Text = $"预检合格: {validCount}";
            lblStatWarnings.Text = $"存在警告: {warningCount}";
            lblStatErrors.Text = $"阻断错误: {errorCount}";

            dgvDryRunIssues.ItemsSource = null;
            dgvDryRunIssues.ItemsSource = _dryRunIssues;

            btnExportReport.IsEnabled = _dryRunIssues.Count > 0;
            btnImport.IsEnabled = totalRows > 0 && errorCount == 0;

            if (errorCount > 0)
            {
                tabDryRun.IsSelected = true;
                UpdateImportProgress(0, $"预检沙箱拦截：发现 {errorCount} 处阻断错误，{warningCount} 处警告，请查看预检报告修复后再导入。");
            }
            else
            {
                UpdateImportProgress(100, $"预检通过！共 {validCount} 台资产可安全入库（存在 {warningCount} 处非阻断警告）。");
            }
        }

        private async void BtnExportReport_Click(object sender, RoutedEventArgs e)
        {
            if (_dryRunIssues.Count == 0)
            {
                MessageBox.Show("当前没有预检问题需要导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "CSV 校验报告 (*.csv)|*.csv",
                FileName = $"资产导入沙箱预检报告_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };
            if (sfd.ShowDialog() != true) return;

            var snapshot = _dryRunIssues.ToList();
            string targetFile = sfd.FileName;
            btnExportReport.IsEnabled = false;
            try
            {
                await Task.Run(() =>
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("行号,资产编号,严重级别,检查项目,详细原因,修复建议");
                    foreach (var issue in snapshot)
                    {
                        sb.AppendLine(string.Join(",",
                            CsvUtils.Escape(issue.RowIndex.ToString()),
                            CsvUtils.Escape(issue.SwNo),
                            CsvUtils.Escape(issue.Severity),
                            CsvUtils.Escape(issue.IssueItem),
                            CsvUtils.Escape(issue.Reason),
                            CsvUtils.Escape(issue.Suggestion)));
                    }
                    File.WriteAllText(targetFile, sb.ToString(), CsvUtils.Utf8Bom);
                });
                MessageBox.Show($"预检报告已成功导出！共 {snapshot.Count} 条问题项。", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnExportReport.IsEnabled = _dryRunIssues.Count > 0;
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
                // 1) 收集待入库行 (阶段 1: 0% -> 25%)
                UpdateImportProgress(25, "[1/4] 正在分析待入库数据行与去重查重...");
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

                // 2) 批量查重（下沉至仓储层） (阶段 2: 25% -> 50%)
                UpdateImportProgress(50, $"[2/4] 正在检索数据库中已存在的资产编号 (共 {toInsert.Count} 条)...");
                HashSet<string> existingSwNos = await _assetRepository.GetExistingSwNosAsync(toInsert.Select(r => Cell(r, "资产编号")));

                // 3) 行级校验 (阶段 3: 50% -> 75%)
                UpdateImportProgress(75, "[3/4] 正在执行字段格式与合法性行级校验...");
                DataTable masterTable = BuildMasterBulkTable();
                DataTable logTable = BuildLogBulkTable();
                List<DataRow> toPatchRows = new();
                List<string> failures = new();
                int failedCount = 0;
                int patchedCount = 0;
                bool doPatch = rbDeltaPatch.IsChecked == true;
                bool doOverwrite = rbOverwrite.IsChecked == true;

                foreach (DataRow row in toInsert)
                {
                    string swNo = Cell(row, "资产编号");
                    if (existingSwNos.Contains(swNo))
                    {
                        if (doPatch || doOverwrite)
                        {
                            toPatchRows.Add(row);
                        }
                        else
                        {
                            skipCount++;
                        }
                        continue;
                    }

                    string? error = ValidateImportRow(row);
                    if (error != null)
                    {
                        failedCount++;
                        failures.Add($"第 {row.Table.Rows.IndexOf(row) + 1} 行 [{swNo}]：{error}");
                        continue;
                    }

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

                // 3.5) 已有资产执行增量对账补丁更新 (Delta Patch)
                if (toPatchRows.Count > 0 && (doPatch || doOverwrite))
                {
                    UpdateImportProgress(80, $"[3/4] 正在对 {toPatchRows.Count} 台已有资产执行增量对账补丁合并...");
                    var existingAssets = await _assetRepository.GetAssetsBySwNosBatchAsync(toPatchRows.Select(r => Cell(r, "资产编号")));
                    string op = CurrentUser.RealName ?? "系统管理员";

                    foreach (var row in toPatchRows)
                    {
                        string swNo = Cell(row, "资产编号");
                        if (!existingAssets.TryGetValue(swNo, out var existingAsset) || existingAsset == null)
                        {
                            skipCount++;
                            continue;
                        }

                        var changedFields = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

                        void CheckAndPatch(string fieldKey, string excelVal, string? currentDbVal, bool isHardware = false)
                        {
                            if (string.IsNullOrWhiteSpace(excelVal)) return;

                            if (doOverwrite)
                            {
                                if (!string.Equals(excelVal, currentDbVal, StringComparison.OrdinalIgnoreCase))
                                {
                                    changedFields[fieldKey] = excelVal;
                                }
                            }
                            else if (doPatch)
                            {
                                // 增量补丁模式 (Delta Patch)
                                if (string.IsNullOrWhiteSpace(currentDbVal))
                                {
                                    changedFields[fieldKey] = excelVal;
                                }
                                else if (isHardware)
                                {
                                    // 硬件防降级保护：若数据库已有在线探针规格，防止被 Excel 陈旧低配覆盖
                                    if (currentDbVal.Contains("未知") || currentDbVal.Contains("Default") || currentDbVal.Length < 3)
                                    {
                                        changedFields[fieldKey] = excelVal;
                                    }
                                }
                                else
                                {
                                    // 业务属性、位置等字段：若有有效补充且不相等，进行合并更新
                                    if (!string.Equals(excelVal, currentDbVal, StringComparison.OrdinalIgnoreCase))
                                    {
                                        changedFields[fieldKey] = excelVal;
                                    }
                                }
                            }
                        }

                        CheckAndPatch("Site", Cell(row, "厂区"), existingAsset.Site);
                        CheckAndPatch("Department", Cell(row, "使用部门"), existingAsset.Department);
                        CheckAndPatch("DeviceType", Cell(row, "设备类型"), existingAsset.DeviceType);
                        CheckAndPatch("Brand", Cell(row, "品牌"), existingAsset.Brand);
                        CheckAndPatch("Model", Cell(row, "型号"), existingAsset.Model);
                        CheckAndPatch("HostSN", Cell(row, "序列号"), existingAsset.HostSN);
                        CheckAndPatch("HostName", Cell(row, "主机名"), existingAsset.HostName);
                        CheckAndPatch("Processor", Cell(row, "处理器"), existingAsset.Processor, isHardware: true);
                        CheckAndPatch("RAM", Cell(row, "内存"), existingAsset.RAM, isHardware: true);
                        CheckAndPatch("HardDisk", Cell(row, "硬盘"), existingAsset.HardDisk, isHardware: true);
                        CheckAndPatch("OS", Cell(row, "操作系统"), existingAsset.OS, isHardware: true);
                        CheckAndPatch("Antivirus", Cell(row, "防毒软件"), existingAsset.Antivirus);
                        CheckAndPatch("OwnerName", Cell(row, "姓名"), existingAsset.OwnerName);
                        CheckAndPatch("AssetName", Cell(row, "名称"), existingAsset.AssetName);
                        CheckAndPatch("IPAddress", Cell(row, "IP地址"), existingAsset.IPAddress);
                        CheckAndPatch("Floor", Cell(row, "楼层"), existingAsset.Floor);

                        if (row.Table.Columns.Contains("购买日期")) CheckAndPatch("BuyDate", Cell(row, "购买日期"), existingAsset.BuyDate);
                        if (row.Table.Columns.Contains("采购原值")) CheckAndPatch("BuyPrice", Cell(row, "采购原值"), existingAsset.BuyPriceDisplay);
                        if (row.Table.Columns.Contains("采购PO号")) CheckAndPatch("PoNumber", Cell(row, "采购PO号"), "");
                        if (row.Table.Columns.Contains("供应商")) CheckAndPatch("Vendor", Cell(row, "供应商"), "");

                        if (changedFields.Count > 0)
                        {
                            string patchModeName = doOverwrite ? "管理员强制覆盖" : "智能增量补丁(保护探针硬件)";
                            bool ok = await _assetRepository.PatchAssetAsync(swNo, changedFields, $"Excel对账导入[{patchModeName}]：增量更新 {changedFields.Count} 个属性", op);
                            if (ok)
                            {
                                patchedCount++;
                            }
                            else
                            {
                                failedCount++;
                                failures.Add($"资产 [{swNo}] 补丁写入失败");
                            }
                        }
                        else
                        {
                            skipCount++; // 属性完全一致，无须补丁
                        }
                    }
                }

                // 4) 仓储层单事务 + SqlBulkCopy 整批写入 (阶段 4: 75% -> 100%)
                UpdateImportProgress(90, $"[4/4] 正在执行 SqlBulkCopy 高速批量写入 (待入库新资产 {masterTable.Rows.Count} 台)...");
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

                UpdateImportProgress(100, "[4/4] 批量入库与对账补丁完成！");

                string msg = $"批量导入与对账补丁完成！\n" +
                             $"• 成功新增入库：{successCount} 台\n" +
                             $"• 成功对账补丁：{patchedCount} 台（安全补全空缺属性，保护实时硬件配置）\n" +
                             $"• 重复无变更跳过：{skipCount} 条\n" +
                             $"• 异常失败：{failedCount} 条";
                if (failedCount > 0)
                {
                    msg += "\n\n失败明细：\n" + string.Join("\n", failures.Take(20));
                    if (failures.Count > 20)
                    {
                        msg += $"\n…等共 {failures.Count} 条";
                    }
                }

                MessageBox.Show(msg, "导入与对账结果", MessageBoxButton.OK, MessageBoxImage.Information);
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

    /// <summary>
    /// 导入沙箱预检问题条目
    /// </summary>
    public class ImportDryRunIssue
    {
        public int RowIndex { get; set; }
        public string SwNo { get; set; } = string.Empty;
        public string Severity { get; set; } = "一般警告";
        public string IssueItem { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string Suggestion { get; set; } = string.Empty;
    }
}
