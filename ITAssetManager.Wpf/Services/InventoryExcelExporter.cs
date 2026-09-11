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
    /// 100% 对齐企业标准模板《IT Inventory - BGX.xlsx》的双层表头结构与 38 个标准字段定义。
    /// </summary>
    public static class InventoryExcelExporter
    {
        public static readonly string[] Headers = new[]
        {
            "STATUS",                       // 1 (A)
            "Usage",                        // 2 (B)
            "Job Grade",                    // 3 (C)
            "二级部门",                     // 4 (D)
            "所属部门",                     // 5 (E)
            "位置",                         // 6 (F)
            "Owner(English Name)",          // 7 (G)
            "使用者姓名",                   // 8 (H)
            "Comment",                      // 9 (I)
            "HOST NAME",                    // 10 (J)
            "Login Account",                // 11 (K)
            "Host S/N",                     // 12 (L)
            "Asset Number",                 // 13 (M)
            "Buy Date",                     // 14 (N)
            "Warranty",                     // 15 (O)
            "Maintennance Plan",            // 16 (P)
            "Update Date",                  // 17 (Q)
            "Desktop/Laptop",               // 18 (R)
            "Brand",                        // 19 (S)
            "Model",                        // 20 (T)
            "Processor",                    // 21 (U)
            "RAM",                          // 22 (V)
            "Hard disk",                    // 23 (W)
            "Monitor",                      // 24 (X)
            "OS",                           // 25 (Y)
            "Admin",                        // 26 (Z)
            "Domain",                       // 27 (AA)
            "Network",                      // 28 (AB)
            "Lock",                         // 29 (AC)
            "IP Address",                   // 30 (AD)
            "MAC Address",                  // 31 (AE)
            "Wireless MAC",                 // 32 (AF)
            "Local Admin",                  // 33 (AG)
            "Antivirus",                    // 34 (AH)
            "MS Office",                    // 35 (AI)
            "MS Project",                   // 36 (AJ)
            "MS Visio",                     // 37 (AK)
            "User Level Password Of HD"     // 38 (AL)
        };

        public static void Export(IList<Asset> assets, string filePath)
        {
            if (filePath.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            {
                ExportCsv(assets, filePath);
            }
            else
            {
                ExportXlsx(assets, filePath);
            }
        }

        private static void ExportXlsx(IList<Asset> assets, string filePath)
        {
            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Sheet1");

            // ==================== 第 1 行：大类分组标题 (带合并单元格与企业配色) ====================
            ws.Row(1).Height = 26;
            ws.Row(2).Height = 24;

            // 1. PC Inventory - Key I (A1:I1)
            ws.Range("A1:I1").Merge().Value = "PC Inventory - Key I";
            StyleGroupHeader(ws.Range("A1:I1"), XLColor.FromHtml("#4F81BD")); // 柔和商务蓝

            // 2. PC Inventory - Key II (J1:Q1)
            ws.Range("J1:Q1").Merge().Value = "PC Inventory - Key II";
            StyleGroupHeader(ws.Range("J1:Q1"), XLColor.FromHtml("#366092")); // 深商务蓝

            // 3. Hard Ware Configuration (R1:AG1)
            ws.Range("R1:AG1").Merge().Value = "Hard Ware Configuration";
            StyleGroupHeader(ws.Range("R1:AG1"), XLColor.FromHtml("#1F497D")); // 科技蓝

            // 4. Software Installation Record (AH1:AK1)
            ws.Range("AH1:AK1").Merge().Value = "Software Installation Record";
            StyleGroupHeader(ws.Range("AH1:AK1"), XLColor.FromHtml("#595959")); // 质感灰

            // 5. User Level Password Of HD (AL1)
            ws.Cell("AL1").Value = "User Level Password Of HD";
            StyleGroupHeader(ws.Range("AL1:AL1"), XLColor.FromHtml("#404040")); // 深灰

            // ==================== 第 2 行：38 个标准字段明细列头 ====================
            for (int col = 1; col <= Headers.Length; col++)
            {
                var cell = ws.Cell(2, col);
                cell.Value = Headers[col - 1];
                cell.Style.Font.Bold = true;
                cell.Style.Font.FontSize = 10;
                cell.Style.Font.FontName = "Calibri";
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F2F4F8");
                cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");
            }

            // ==================== 第 3 行起：填充数据行 ====================
            int rowIdx = 3;
            foreach (var a in assets)
            {
                var rowVals = GetAssetRowValues(a);
                for (int col = 1; col <= rowVals.Length; col++)
                {
                    var cell = ws.Cell(rowIdx, col);
                    cell.Value = rowVals[col - 1];
                    cell.Style.Font.FontSize = 9.5;
                    cell.Style.Font.FontName = "Calibri";
                    cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                    cell.Style.Border.OutsideBorderColor = XLColor.FromHtml("#E2E8F0");

                    // 状态、日期、居中列
                    if (col == 1 || col == 2 || col == 6 || col == 14 || col == 17 || col == 28)
                    {
                        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    }
                }
                ws.Row(rowIdx).Height = 20;
                rowIdx++;
            }

            // 视图配置：冻结前 2 行、开启自动筛选、自适应列宽
            ws.SheetView.FreezeRows(2);
            if (assets.Count > 0)
            {
                ws.Range(2, 1, 2, Headers.Length).SetAutoFilter();
            }

            // 自适应列宽，并设置合理最小值与最大值
            ws.Columns().AdjustToContents(8, 45);

            workbook.SaveAs(filePath);
        }

        private static void StyleGroupHeader(IXLRange range, XLColor bgColor)
        {
            range.Style.Font.Bold = true;
            range.Style.Font.FontSize = 11;
            range.Style.Font.FontName = "Calibri";
            range.Style.Font.FontColor = XLColor.White;
            range.Style.Fill.BackgroundColor = bgColor;
            range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            range.Style.Border.OutsideBorder = XLBorderStyleValues.Medium;
            range.Style.Border.OutsideBorderColor = XLColor.White;
        }

        public static string[] GetAssetRowValues(Asset a)
        {
            // Login Account 规范：BELF\Louis.Tse 或 BELF\HostName
            string loginAcc = !string.IsNullOrWhiteSpace(a.OwnerEnglishName)
                ? "BELF\\" + a.OwnerEnglishName.Trim().Replace(" ", ".")
                : (!string.IsNullOrWhiteSpace(a.HostName) ? "BELF\\" + a.HostName.Trim() : "");

            string usage = !string.IsNullOrWhiteSpace(a.Usage) ? a.Usage : "Office";
            string comment = !string.IsNullOrWhiteSpace(a.Remark) ? a.Remark : a.DiscoveryCompare;
            string updateDate = a.UpdatedAt?.ToString("yyyy/M/d") ?? DateTime.Now.ToString("yyyy/M/d");
            string domain = !string.IsNullOrWhiteSpace(a.HostName) ? "CN" : "";

            return new[]
            {
                a.Status ?? "",                                 // 1: STATUS
                usage,                                          // 2: Usage
                "",                                             // 3: Job Grade
                a.Department ?? "",                             // 4: 二级部门
                !string.IsNullOrWhiteSpace(a.Site) ? a.Site : (a.Department ?? ""), // 5: 所属部门
                a.Floor ?? "",                                  // 6: 位置
                a.OwnerEnglishName ?? "",                       // 7: Owner(English Name)
                a.OwnerName ?? "",                              // 8: 使用者姓名
                comment ?? "",                                  // 9: Comment
                a.HostName ?? "",                               // 10: HOST NAME
                loginAcc,                                       // 11: Login Account
                a.HostSN ?? "",                                 // 12: Host S/N
                a.SwNo ?? "",                                   // 13: Asset Number
                a.BuyDate ?? "",                                // 14: Buy Date
                a.Warranty ?? "",                               // 15: Warranty
                "",                                             // 16: Maintennance Plan
                updateDate,                                     // 17: Update Date
                a.DeviceType ?? "",                             // 18: Desktop/Laptop
                a.Brand ?? "",                                  // 19: Brand
                a.Model ?? "",                                  // 20: Model
                a.Processor ?? "",                              // 21: Processor
                a.RAM ?? "",                                    // 22: RAM
                a.HardDisk ?? "",                               // 23: Hard disk
                a.Monitor ?? "",                                // 24: Monitor
                a.OS ?? "",                                     // 25: OS
                "",                                             // 26: Admin
                domain,                                         // 27: Domain
                "Y",                                            // 28: Network
                "",                                             // 29: Lock
                a.IPAddress ?? "",                              // 30: IP Address
                a.MacAddress ?? "",                             // 31: MAC Address
                "",                                             // 32: Wireless MAC
                "",                                             // 33: Local Admin
                a.Antivirus ?? "",                              // 34: Antivirus
                "Office365",                                    // 35: MS Office
                "",                                             // 36: MS Project
                "",                                             // 37: MS Visio
                ""                                              // 38: User Level Password Of HD
            };
        }

        private static void ExportCsv(IList<Asset> assets, string filePath)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", Headers.Select(CsvUtils.Escape)));

            foreach (var a in assets)
            {
                var row = GetAssetRowValues(a);
                sb.AppendLine(string.Join(",", row.Select(CsvUtils.Escape)));
            }

            File.WriteAllText(filePath, sb.ToString(), CsvUtils.Utf8Bom);
        }
    }
}