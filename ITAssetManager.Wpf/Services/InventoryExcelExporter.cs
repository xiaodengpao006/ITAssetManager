using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ClosedXML.Excel;

namespace ITAssetManager.Wpf.Services
{
    /// <summary>
    /// 资产台账 Excel 导出引擎：
    /// 采用《ComputerList_202607-更新.xlsx》标准企业模板为母版，
    /// 继承 34 项核心/扩展字段、黄底高亮样式、Age/Age_Class 使用年限折算及 ValueList 字典页。
    /// </summary>
    public static class InventoryExcelExporter
    {
        public static readonly string[] Headers = new[]
        {
            "SW_No",                    // 1 (A)
            "Site",                     // 2 (B)
            "Asset_Number",             // 3 (C)
            "D365_Asset_Number",        // 4 (D)
            "Device_Type",              // 5 (E)
            "STATUS",                   // 6 (F)
            "Usage",                    // 7 (G)
            "Department",               // 8 (H)
            "Owner(English_Name)",      // 9 (I)
            "Owner(Chinese_Name)",      // 10 (J)
            "Host_Name",                // 11 (K)
            "Host_SN",                  // 12 (L)
            "Brand",                    // 13 (M)
            "Model",                    // 14 (N)
            "Processor",                // 15 (O)
            "RAM",                      // 16 (P)
            "Hard_disk",                // 17 (Q)
            "Monitor",                  // 18 (R)
            "OS",                       // 19 (S)
            "Antivirus",                // 20 (T)
            "Buy_Date",                 // 21 (U)
            "Buy_Price",                // 22 (V)
            "Age",                      // 23 (W)
            "Age_Class",                // 24 (X)
            "Warranty",                 // 25 (Y)
            "Upgrade_Year",             // 26 (Z)
            "Maintennance_History",     // 27 (AA)
            "Remark",                   // 28 (AB)
            "CreatedDate",              // 29 (AC)
            "InTune",                   // 30 (AD)
            "Automox",                  // 31 (AE)
            "Automox_Remark",           // 32 (AF)
            "CanupgradeToWin11",        // 33 (AG)
            "UpgradeToWin11_Remark"     // 34 (AH)
        };

        private static readonly double[] ColumnWidths = new double[]
        {
            12.0, 10.0, 16.0, 20.0, 14.0, 10.0, 16.0, 12.0, 22.0, 14.0,
            18.0, 24.0, 12.0, 24.0, 45.0, 12.0, 15.0, 14.0, 14.0, 16.0,
            16.0, 10.0, 12.0, 14.0, 12.0, 14.0, 18.0, 24.0, 16.0, 12.0,
            12.0, 16.0, 18.0, 24.0
        };

        public static void Export(IList<Asset> assets, string filePath, IProgress<(int Percent, string Status)>? progress = null)
        {
            if (filePath.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            {
                ExportCsv(assets, filePath, progress);
            }
            else
            {
                ExportXlsx(assets, filePath, progress);
            }
        }

        /// <summary>
        /// 多级定位模板文件：
        /// 1. 程序运行目录 Templates/
        /// 2. 程序基目录与当前工作目录
        /// </summary>
        public static string? ResolveTemplatePath()
        {
            string[] candidates = new[]
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates", "ComputerList_202607-更新.xlsx"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ComputerList_202607-更新.xlsx"),
                Path.Combine(Environment.CurrentDirectory, "Templates", "ComputerList_202607-更新.xlsx"),
                Path.Combine(Environment.CurrentDirectory, "ComputerList_202607-更新.xlsx")
            };

            return candidates.FirstOrDefault(File.Exists);
        }

        private static void ExportXlsx(IList<Asset> assets, string filePath, IProgress<(int Percent, string Status)>? progress = null)
        {
            progress?.Report((5, "正在准备 Excel 母版与数据结构..."));
            string? templatePath = ResolveTemplatePath();

            if (!string.IsNullOrEmpty(templatePath))
            {
                progress?.Report((15, "正在载入企业母版模板并初始化工作表..."));
                // 使用 FileShare.ReadWrite 安全将母版流式复制至目标路径，确保即使模板在 Excel 中处于打开状态也不冲突
                using (var sourceStream = new FileStream(templatePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var destStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    sourceStream.CopyTo(destStream);
                }

                using var workbook = new XLWorkbook(filePath);
                ProcessWorkbookData(workbook, assets, progress);
                progress?.Report((92, "正在保存 Excel 工作簿文件..."));
                workbook.Save();
            }
            else
            {
                progress?.Report((15, "正在动态构建基础工作表与字段映射..."));
                using var workbook = CreateWorkbookFromScratch();
                ProcessWorkbookData(workbook, assets, progress);
                progress?.Report((92, "正在保存 Excel 工作簿文件..."));
                workbook.SaveAs(filePath);
            }
            progress?.Report((100, "导出完成！"));
        }

        private static void ProcessWorkbookData(XLWorkbook workbook, IList<Asset> assets, IProgress<(int Percent, string Status)>? progress = null)
        {
            var ws = workbook.Worksheets.FirstOrDefault(w => w.Name == "Sheet1") ?? workbook.Worksheets.First();

            // 若加载自模板，清空原模板内自带的旧数据行（保留第 1 行表头和样式、ValueList sheet）
            int lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
            if (lastRow >= 2)
            {
                ws.Rows(2, lastRow).Delete();
            }

            int total = assets.Count;
            int rowIdx = 2;
            for (int i = 0; i < total; i++)
            {
                PopulateAssetRow(ws, rowIdx, assets[i]);
                rowIdx++;

                if (total > 0 && (i % 25 == 0 || i == total - 1))
                {
                    int pct = 20 + (int)((i + 1.0) / total * 65); // 20% ~ 85%
                    progress?.Report((pct, $"正在写入资产数据: {i + 1} / {total} 台 ({pct}%)"));
                }
            }

            // 筛选器与冻结首行
            progress?.Report((88, "正在配置表头筛选与冻结首行..."));
            if (assets.Count > 0)
            {
                ws.Range(1, 1, Math.Max(2, rowIdx - 1), Headers.Length).SetAutoFilter();
            }
            ws.SheetView.FreezeRows(1);

            // 清理旧打印区域与可能残留的 #REF 定义名称（避免因删行产生 Sheet1!#REF 导致二次读取异常）
            try
            {
                ws.PageSetup.PrintAreas.Clear();
            }
            catch { }

            try
            {
                var namesToDelete = workbook.DefinedNames
                    .Where(n => n.Name == "_xlnm.Print_Area" || n.RefersTo.Contains("#REF"))
                    .Select(n => n.Name)
                    .Distinct()
                    .ToList();
                foreach (var name in namesToDelete)
                {
                    workbook.DefinedNames.Delete(name);
                }
            }
            catch { }
        }

        private static void PopulateAssetRow(IXLWorksheet ws, int rowIdx, Asset a)
        {
            var row = ws.Row(rowIdx);
            row.Height = 20;

            DateTime? buyDate = TryParseDate(a.BuyDate);
            double? age = buyDate.HasValue
                ? Math.Max(0, (DateTime.Today - buyDate.Value).TotalDays / 365.0)
                : null;
            string ageClass = age.HasValue ? GetAgeClass(age.Value) : string.Empty;
            DateTime createdDate = a.UpdatedAt?.Date ?? DateTime.Today;

            // 1. SW_No
            SetCell(ws, rowIdx, 1, a.SwNo, XLAlignmentHorizontalValues.Center);
            // 2. Site
            SetCell(ws, rowIdx, 2, a.Site, XLAlignmentHorizontalValues.Center);
            // 3. Asset_Number
            SetCell(ws, rowIdx, 3, a.AssetName);
            // 4. D365_Asset_Number
            SetCell(ws, rowIdx, 4, string.Empty);
            // 5. Device_Type
            SetCell(ws, rowIdx, 5, a.DeviceType, XLAlignmentHorizontalValues.Center);
            // 6. STATUS
            SetCell(ws, rowIdx, 6, a.Status, XLAlignmentHorizontalValues.Center);
            // 7. Usage
            SetCell(ws, rowIdx, 7, !string.IsNullOrWhiteSpace(a.Usage) ? a.Usage : "Office", XLAlignmentHorizontalValues.Center);
            // 8. Department
            SetCell(ws, rowIdx, 8, a.Department);
            // 9. Owner(English_Name)
            SetCell(ws, rowIdx, 9, a.OwnerEnglishName);
            // 10. Owner(Chinese_Name)
            SetCell(ws, rowIdx, 10, a.OwnerName);
            // 11. Host_Name
            SetCell(ws, rowIdx, 11, a.HostName);
            // 12. Host_SN
            SetCell(ws, rowIdx, 12, a.HostSN);
            // 13. Brand
            SetCell(ws, rowIdx, 13, a.Brand, XLAlignmentHorizontalValues.Center);
            // 14. Model
            SetCell(ws, rowIdx, 14, a.Model);
            // 15. Processor
            SetCell(ws, rowIdx, 15, a.Processor);
            // 16. RAM
            SetCell(ws, rowIdx, 16, a.RAM, XLAlignmentHorizontalValues.Center);
            // 17. Hard_disk
            SetCell(ws, rowIdx, 17, a.HardDisk);
            // 18. Monitor
            SetCell(ws, rowIdx, 18, a.Monitor);
            // 19. OS
            SetCell(ws, rowIdx, 19, a.OS);
            // 20. Antivirus
            SetCell(ws, rowIdx, 20, a.Antivirus);

            // 21. Buy_Date
            var cBuyDate = ws.Cell(rowIdx, 21);
            if (buyDate.HasValue)
            {
                cBuyDate.Value = buyDate.Value;
                cBuyDate.Style.DateFormat.Format = "yyyy-MM-dd";
            }
            else
            {
                cBuyDate.Value = a.BuyDate ?? string.Empty;
            }
            ApplyDataStyle(cBuyDate, XLAlignmentHorizontalValues.Center);

            // 22. Buy_Price
            SetCell(ws, rowIdx, 22, string.Empty, XLAlignmentHorizontalValues.Center);

            // 23. Age
            var cAge = ws.Cell(rowIdx, 23);
            if (age.HasValue)
            {
                cAge.Value = age.Value;
                cAge.Style.NumberFormat.Format = "0.0";
            }
            else
            {
                cAge.Value = string.Empty;
            }
            ApplyDataStyle(cAge, XLAlignmentHorizontalValues.Center);

            // 24. Age_Class
            SetCell(ws, rowIdx, 24, ageClass, XLAlignmentHorizontalValues.Center);
            // 25. Warranty
            SetCell(ws, rowIdx, 25, a.Warranty, XLAlignmentHorizontalValues.Center);
            // 26. Upgrade_Year
            SetCell(ws, rowIdx, 26, string.Empty, XLAlignmentHorizontalValues.Center);
            // 27. Maintennance_History
            SetCell(ws, rowIdx, 27, string.Empty);
            // 28. Remark
            SetCell(ws, rowIdx, 28, a.Remark);

            // 29. CreatedDate
            var cCreated = ws.Cell(rowIdx, 29);
            cCreated.Value = createdDate;
            cCreated.Style.DateFormat.Format = "yyyy-MM-dd";
            ApplyDataStyle(cCreated, XLAlignmentHorizontalValues.Center);

            // 30. InTune
            SetCell(ws, rowIdx, 30, a.InTune, XLAlignmentHorizontalValues.Center);
            // 31. Automox
            SetCell(ws, rowIdx, 31, a.Automox, XLAlignmentHorizontalValues.Center);
            // 32. Automox_Remark
            SetCell(ws, rowIdx, 32, a.AutomoxRemark);
            // 33. CanupgradeToWin11
            SetCell(ws, rowIdx, 33, a.CanupgradeToWin11, XLAlignmentHorizontalValues.Center);
            // 34. UpgradeToWin11_Remark
            SetCell(ws, rowIdx, 34, a.UpgradeToWin11Remark);
        }

        private static void SetCell(IXLWorksheet ws, int row, int col, string? val, XLAlignmentHorizontalValues align = XLAlignmentHorizontalValues.Left)
        {
            var cell = ws.Cell(row, col);
            cell.Value = SanitizeFormula(val);
            ApplyDataStyle(cell, align);
        }

        /// <summary>
        /// CSV/Excel 公式注入防御 (CWE-1236)：
        /// 若单元格以 =、+、-、@、\t、\r 开头，自动添加单引号转义，防止被当成公式或 DDE 执行
        /// </summary>
        public static string SanitizeFormula(string? val)
        {
            if (string.IsNullOrEmpty(val)) return string.Empty;
            if (val.Length > 0 && "=+-@\t\r".Contains(val[0]))
            {
                return "'" + val;
            }
            return val;
        }

        private static void ApplyDataStyle(IXLCell cell, XLAlignmentHorizontalValues align)
        {
            cell.Style.Font.FontName = "Calibri";
            cell.Style.Font.FontSize = 10;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Alignment.Horizontal = align;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#E2E8F0");
        }

        /// <summary>设备年限自动分级</summary>
        public static string GetAgeClass(double age)
        {
            if (age < 5.0) return "A:<5Y";
            if (age < 10.0) return "B:5-9Y";
            if (age < 15.0) return "C:10-14Y";
            return "D:>=15Y";
        }

        private static DateTime? TryParseDate(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;
            string s = input.Trim();
            if (DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime dt) ||
                DateTime.TryParse(s, out dt))
            {
                if (dt.Year >= 1970 && dt.Year <= 2099) return dt.Date;
            }
            if (s.Length == 8 && int.TryParse(s, out _) &&
                DateTime.TryParseExact(s, "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out dt))
            {
                return dt.Date;
            }
            return null;
        }

        /// <summary>
        /// 兜底容错：当磁盘上完全缺失模板文件时，编程方式重建 100% 对齐的 34 列母版及 ValueList 页
        /// </summary>
        public static XLWorkbook CreateWorkbookFromScratch()
        {
            var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Sheet1");

            ws.Row(1).Height = 22;
            int[] yellowCols = new[] { 2, 5, 6, 7, 11, 12, 13, 19, 20, 21, 29 };

            for (int i = 0; i < Headers.Length; i++)
            {
                var cell = ws.Cell(1, i + 1);
                cell.Value = Headers[i];
                cell.Style.Font.Bold = true;
                cell.Style.Font.FontName = "Calibri";
                cell.Style.Font.FontSize = 10.5;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");

                if (yellowCols.Contains(i + 1))
                {
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#FFFF00");
                }
                else
                {
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F8FAFC");
                }

                if (i < ColumnWidths.Length)
                {
                    ws.Column(i + 1).Width = ColumnWidths[i];
                }
            }

            // ValueList 页
            var vl = wb.Worksheets.Add("ValueList");
            string[][] vlData = new[]
            {
                new[] { "Site", "STATUS", "Usage", "Device_Type", "OS", "Antivirus" },
                new[] { "BPS", "In Use", "Office", "Desktop", "WIN 11", "CheckPoint" },
                new[] { "TRP", "On-Loan", "Test", "Tablet", "WIN 10", "ESET" },
                new[] { "BGX", "Spare - Non Office", "MES&Prod", "Laptop", "WIN 7", "E8860" },
                new[] { "HK", "Spare", "Server", "Workstation", "WIN XP", "Other" },
                new[] { "MC", "Retired", "Spare - Non Office", "Server", "WIN 8", "N/A" },
                new[] { "HZ", "", "Spare", "Others", "WIN 2012", "" },
                new[] { "TW", "", "Retired", "", "WIN 2022", "" },
                new[] { "Others", "", "", "", "WIN 2008", "" },
                new[] { "", "", "", "", "Android", "" },
                new[] { "", "", "", "", "Other", "" }
            };

            for (int r = 0; r < vlData.Length; r++)
            {
                for (int c = 0; c < vlData[r].Length; c++)
                {
                    var cell = vl.Cell(r + 1, c + 1);
                    cell.Value = vlData[r][c];
                    if (r == 0) cell.Style.Font.Bold = true;
                }
            }
            vl.Columns().AdjustToContents();

            return wb;
        }

        public static string[] GetAssetRowValues(Asset a)
        {
            DateTime? buyDate = TryParseDate(a.BuyDate);
            double? age = buyDate.HasValue
                ? Math.Max(0, (DateTime.Today - buyDate.Value).TotalDays / 365.0)
                : null;
            string ageClass = age.HasValue ? GetAgeClass(age.Value) : string.Empty;
            string buyDateStr = buyDate.HasValue ? buyDate.Value.ToString("yyyy-MM-dd") : (a.BuyDate ?? string.Empty);
            string createdDateStr = (a.UpdatedAt?.Date ?? DateTime.Today).ToString("yyyy-MM-dd");
            string ageStr = age.HasValue ? age.Value.ToString("0.0") : string.Empty;

            return new[]
            {
                a.SwNo ?? "",                                       // 1. SW_No
                a.Site ?? "",                                       // 2. Site
                a.AssetName ?? "",                                  // 3. Asset_Number
                "",                                                 // 4. D365_Asset_Number
                a.DeviceType ?? "",                                 // 5. Device_Type
                a.Status ?? "",                                     // 6. STATUS
                !string.IsNullOrWhiteSpace(a.Usage) ? a.Usage : "Office", // 7. Usage
                a.Department ?? "",                                 // 8. Department
                a.OwnerEnglishName ?? "",                           // 9. Owner(English_Name)
                a.OwnerName ?? "",                                  // 10. Owner(Chinese_Name)
                a.HostName ?? "",                                   // 11. Host_Name
                a.HostSN ?? "",                                     // 12. Host_SN
                a.Brand ?? "",                                      // 13. Brand
                a.Model ?? "",                                      // 14. Model
                a.Processor ?? "",                                  // 15. Processor
                a.RAM ?? "",                                        // 16. RAM
                a.HardDisk ?? "",                                   // 17. Hard_disk
                a.Monitor ?? "",                                    // 18. Monitor
                a.OS ?? "",                                         // 19. OS
                a.Antivirus ?? "",                                  // 20. Antivirus
                buyDateStr,                                         // 21. Buy_Date
                "",                                                 // 22. Buy_Price
                ageStr,                                             // 23. Age
                ageClass,                                           // 24. Age_Class
                a.Warranty ?? "",                                   // 25. Warranty
                "",                                                 // 26. Upgrade_Year
                "",                                                 // 27. Maintennance_History
                a.Remark ?? "",                                     // 28. Remark
                createdDateStr,                                     // 29. CreatedDate
                a.InTune ?? "",                                     // 30. InTune
                a.Automox ?? "",                                    // 31. Automox
                a.AutomoxRemark ?? "",                              // 32. Automox_Remark
                a.CanupgradeToWin11 ?? "",                          // 33. CanupgradeToWin11
                a.UpgradeToWin11Remark ?? ""                        // 34. UpgradeToWin11_Remark
            };
        }

        private static void ExportCsv(IList<Asset> assets, string filePath, IProgress<(int Percent, string Status)>? progress = null)
        {
            progress?.Report((10, "正在准备 CSV 表头与字段映射..."));
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", Headers.Select(CsvUtils.Escape)));

            int total = assets.Count;
            for (int i = 0; i < total; i++)
            {
                var row = GetAssetRowValues(assets[i]);
                sb.AppendLine(string.Join(",", row.Select(CsvUtils.Escape)));

                if (total > 0 && (i % 50 == 0 || i == total - 1))
                {
                    int pct = 10 + (int)((i + 1.0) / total * 80);
                    progress?.Report((pct, $"正在生成 CSV 记录: {i + 1} / {total} 条 ({pct}%)"));
                }
            }

            progress?.Report((95, "正在写入 CSV 文件..."));
            File.WriteAllText(filePath, sb.ToString(), CsvUtils.Utf8Bom);
            progress?.Report((100, "导出完成！"));
        }

        /// <summary>
        /// 导出企业级多工作表盘点报告（.xlsx：盘点总览 KPI + 部门统计 + 盘点明细表；或 .csv）
        /// </summary>
        public static void ExportInventoryReport(
            string taskName,
            int taskId,
            string taskStatus,
            IReadOnlyList<InventoryReportRow> rows,
            string filePath)
        {
            if (filePath.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            {
                var sb = new StringBuilder();
                sb.AppendLine("资产编号,责任人,使用部门,厂区,位置,设备类型,规格型号,序列号,盘点状态,盘点时间,盘点人,差异备注");
                foreach (var r in rows)
                {
                    sb.AppendLine(string.Join(",",
                        CsvUtils.Escape(r.SwNo), CsvUtils.Escape(r.OwnerName), CsvUtils.Escape(r.Department),
                        CsvUtils.Escape(r.Site), CsvUtils.Escape(r.Location), CsvUtils.Escape(r.DeviceType),
                        CsvUtils.Escape(r.Model), CsvUtils.Escape(r.HostSn), CsvUtils.Escape(r.ScanStatus),
                        CsvUtils.Escape(r.ScanTime), CsvUtils.Escape(r.Operator), CsvUtils.Escape(r.DiffRemark)));
                }
                File.WriteAllText(filePath, sb.ToString(), CsvUtils.Utf8Bom);
                return;
            }

            var kpi = InventoryScanParser.ComputeKpi(rows.Select(x => x.ScanStatus));

            using var wb = new XLWorkbook();

            // Sheet 1: 盘点总览
            var wsSum = wb.Worksheets.Add("盘点总览");
            wsSum.Cell(1, 1).Value = SanitizeFormula($"IT 资产盘点统计报告 — {taskName}");
            wsSum.Range(1, 1, 1, 6).Merge();
            wsSum.Cell(1, 1).Style.Font.Bold = true;
            wsSum.Cell(1, 1).Style.Font.FontSize = 15;
            wsSum.Cell(1, 1).Style.Font.FontColor = XLColor.FromHtml("#0F172A");
            wsSum.Row(1).Height = 28;

            wsSum.Cell(2, 1).Value = $"批次编号：#{taskId}   |   任务状态：{taskStatus}   |   导出时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}";
            wsSum.Range(2, 1, 2, 6).Merge();
            wsSum.Cell(2, 1).Style.Font.FontColor = XLColor.FromHtml("#64748B");
            wsSum.Cell(2, 1).Style.Font.FontSize = 10;

            string[] kpiLabels = { "计划应盘", "已盘核验", "盘盈登记", "待盘剩余", "盘亏异常", "计划完成率" };
            string[] kpiValues = { kpi.PlannedTotal.ToString(), kpi.Inventoried.ToString(), kpi.Surplus.ToString(), kpi.Pending.ToString(), kpi.Missing.ToString(), $"{kpi.CompletionPercent}%" };
            for (int i = 0; i < kpiLabels.Length; i++)
            {
                var lbl = wsSum.Cell(4, i + 1);
                lbl.Value = kpiLabels[i];
                lbl.Style.Font.Bold = true;
                lbl.Style.Fill.BackgroundColor = XLColor.FromHtml("#F1F5F9");
                lbl.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                lbl.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                lbl.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");

                var val = wsSum.Cell(5, i + 1);
                val.Value = kpiValues[i];
                val.Style.Font.Bold = true;
                val.Style.Font.FontSize = 13;
                val.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                val.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                val.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");
            }
            wsSum.Row(4).Height = 22;
            wsSum.Row(5).Height = 28;

            // 部门维度汇总表
            wsSum.Cell(7, 1).Value = "按部门盘点进度汇总";
            wsSum.Cell(7, 1).Style.Font.Bold = true;
            wsSum.Cell(7, 1).Style.Font.FontSize = 11.5;

            string[] deptHeaders = { "使用部门", "计划应盘", "已盘核验", "盘盈登记", "待盘剩余", "盘亏异常" };
            for (int i = 0; i < deptHeaders.Length; i++)
            {
                var h = wsSum.Cell(8, i + 1);
                h.Value = deptHeaders[i];
                h.Style.Font.Bold = true;
                h.Style.Fill.BackgroundColor = XLColor.FromHtml("#E2E8F0");
                h.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                h.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            }

            int dRow = 9;
            foreach (var grp in rows.GroupBy(r => string.IsNullOrWhiteSpace(r.Department) ? "未知部门" : r.Department).OrderByDescending(g => g.Count()))
            {
                var dk = InventoryScanParser.ComputeKpi(grp.Select(x => x.ScanStatus));
                wsSum.Cell(dRow, 1).Value = SanitizeFormula(grp.Key);
                wsSum.Cell(dRow, 2).Value = dk.PlannedTotal;
                wsSum.Cell(dRow, 3).Value = dk.Inventoried;
                wsSum.Cell(dRow, 4).Value = dk.Surplus;
                wsSum.Cell(dRow, 5).Value = dk.Pending;
                wsSum.Cell(dRow, 6).Value = dk.Missing;
                for (int c = 1; c <= 6; c++)
                {
                    ApplyDataStyle(wsSum.Cell(dRow, c), c == 1 ? XLAlignmentHorizontalValues.Left : XLAlignmentHorizontalValues.Center);
                }
                dRow++;
            }
            wsSum.Columns().AdjustToContents();

            // Sheet 2: 盘点明细清单
            var wsDet = wb.Worksheets.Add("盘点明细");
            string[] detHeaders = { "资产编号", "责任人", "使用部门", "厂区", "位置", "设备类型", "规格型号", "序列号", "盘点状态", "盘点时间", "盘点人", "差异备注" };
            wsDet.Row(1).Height = 24;
            for (int c = 0; c < detHeaders.Length; c++)
            {
                var cell = wsDet.Cell(1, c + 1);
                cell.Value = detHeaders[c];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E293B");
                cell.Style.Font.FontColor = XLColor.White;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            }

            int rIdx = 2;
            foreach (var r in rows)
            {
                wsDet.Row(rIdx).Height = 20;
                SetCell(wsDet, rIdx, 1, r.SwNo, XLAlignmentHorizontalValues.Center);
                SetCell(wsDet, rIdx, 2, r.OwnerName);
                SetCell(wsDet, rIdx, 3, r.Department);
                SetCell(wsDet, rIdx, 4, r.Site, XLAlignmentHorizontalValues.Center);
                SetCell(wsDet, rIdx, 5, r.Location);
                SetCell(wsDet, rIdx, 6, r.DeviceType, XLAlignmentHorizontalValues.Center);
                SetCell(wsDet, rIdx, 7, r.Model);
                SetCell(wsDet, rIdx, 8, r.HostSn);
                SetCell(wsDet, rIdx, 9, r.ScanStatus, XLAlignmentHorizontalValues.Center);
                SetCell(wsDet, rIdx, 10, r.ScanTime, XLAlignmentHorizontalValues.Center);
                SetCell(wsDet, rIdx, 11, r.Operator, XLAlignmentHorizontalValues.Center);
                SetCell(wsDet, rIdx, 12, r.DiffRemark);

                var statusCell = wsDet.Cell(rIdx, 9);
                statusCell.Style.Font.Bold = true;
                if (r.ScanStatus == "已盘点")
                {
                    statusCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#DCFCE7");
                    statusCell.Style.Font.FontColor = XLColor.FromHtml("#15803D");
                }
                else if (r.ScanStatus == "盘盈")
                {
                    statusCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#EDE9FE");
                    statusCell.Style.Font.FontColor = XLColor.FromHtml("#6D28D9");
                }
                else if (InventoryScanParser.IsMissingStatus(r.ScanStatus))
                {
                    statusCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#FEE2E2");
                    statusCell.Style.Font.FontColor = XLColor.FromHtml("#B91C1C");
                }
                else
                {
                    statusCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#FEF3C7");
                    statusCell.Style.Font.FontColor = XLColor.FromHtml("#B45309");
                }
                rIdx++;
            }

            if (rows.Count > 0)
            {
                wsDet.Range(1, 1, rIdx - 1, detHeaders.Length).SetAutoFilter();
            }
            wsDet.SheetView.FreezeRows(1);
            wsDet.Columns().AdjustToContents();

            wb.SaveAs(filePath);
        }
    }

    public sealed record InventoryReportRow(
        string SwNo,
        string OwnerName,
        string Department,
        string Site,
        string Location,
        string DeviceType,
        string Model,
        string HostSn,
        string ScanStatus,
        string ScanTime,
        string Operator,
        string DiffRemark);
}