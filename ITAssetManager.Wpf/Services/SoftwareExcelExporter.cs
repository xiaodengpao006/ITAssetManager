using System;
using System.Collections.Generic;
using System.IO;
using ClosedXML.Excel;

namespace ITAssetManager.Wpf.Services
{
    /// <summary>
    /// 专业级软件台账与合规安全审计 Excel 导出引擎（基于 ClosedXML）
    /// 支持软件分布大表、终端反查明细、正版商业授权合规报告及违规软件安全整改单导出。
    /// </summary>
    public static class SoftwareExcelExporter
    {
        private static readonly XLColor PrimaryBlue = XLColor.FromArgb(2, 132, 199);       // #0284C7
        private static readonly XLColor DarkHeader = XLColor.FromArgb(15, 23, 42);         // #0F172A
        private static readonly XLColor SubHeaderBg = XLColor.FromArgb(241, 245, 249);     // #F1F5F9
        private static readonly XLColor ZebraBg = XLColor.FromArgb(248, 250, 252);        // #F8FAFC
        private static readonly XLColor BorderGray = XLColor.FromArgb(203, 213, 225);     // #CBD5E1

        /// <summary>
        /// 导出全网软件分布台账大表
        /// </summary>
        public static void ExportSummary(List<GlobalSoftwareSummary> data, string filePath)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("全网软件分布台账");

            string title = "企业 IT 资产管理系统 - 全网软件资产分布台账";
            string subtitle = $"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}  |  软件种类: {data.Count} 款  |  累计安装席位: {data.Sum(x => x.InstallCount)} 台次";

            ApplyHeader(ws, title, subtitle, 5);

            string[] headers = { "序号", "软件名称", "发布商 (Publisher)", "安装终端数", "代表版本", "最新采集时间" };
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = ws.Cell(4, i + 1);
                cell.Value = headers[i];
                StyleHeaderCell(cell);
            }

            int row = 5;
            for (int i = 0; i < data.Count; i++)
            {
                var item = data[i];
                ws.Cell(row, 1).Value = i + 1;
                ws.Cell(row, 2).Value = item.DisplayName;
                ws.Cell(row, 3).Value = item.Publisher;
                ws.Cell(row, 4).Value = item.InstallCount;
                ws.Cell(row, 5).Value = item.SampleVersion;
                ws.Cell(row, 6).Value = item.LatestCollectedAt;

                StyleDataRow(ws, row, 6, i % 2 == 1);
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                ws.Cell(row, 5).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                row++;
            }

            FinalizeWorksheet(ws, row - 1, 6);
            wb.SaveAs(filePath);
        }

        /// <summary>
        /// 导出特定软件的安装终端反查清单
        /// </summary>
        public static void ExportMachines(string softwareName, List<SoftwareInstalledAsset> data, string filePath)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("安装终端明细");

            string title = $"软件安装终端反查清单 - 【{softwareName}】";
            string subtitle = $"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}  |  已部署终端: {data.Count} 台";

            ApplyHeader(ws, title, subtitle, 11);

            string[] headers = { "序号", "资产编号", "主机名", "使用人", "使用部门", "厂区", "IP 地址", "安装版本", "安装日期", "安装路径", "采集时间" };
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = ws.Cell(4, i + 1);
                cell.Value = headers[i];
                StyleHeaderCell(cell);
            }

            int row = 5;
            for (int i = 0; i < data.Count; i++)
            {
                var item = data[i];
                ws.Cell(row, 1).Value = i + 1;
                ws.Cell(row, 2).Value = item.SwNo;
                ws.Cell(row, 3).Value = item.HostName;
                ws.Cell(row, 4).Value = item.OwnerName;
                ws.Cell(row, 5).Value = item.Department;
                ws.Cell(row, 6).Value = item.Site;
                ws.Cell(row, 7).Value = item.IPAddress;
                ws.Cell(row, 8).Value = item.DisplayVersion;
                ws.Cell(row, 9).Value = item.InstallDate;
                ws.Cell(row, 10).Value = item.InstallLocation;
                ws.Cell(row, 11).Value = item.CollectedAt;

                StyleDataRow(ws, row, 11, i % 2 == 1);
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 11).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                row++;
            }

            FinalizeWorksheet(ws, row - 1, 11);
            wb.SaveAs(filePath);
        }

        /// <summary>
        /// 导出企业商用正版授权席位合规报告
        /// </summary>
        public static void ExportCompliance(List<LicenseComplianceItem> data, string filePath)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("商用授权席位合规");

            int overCount = data.Count(x => x.InstalledSeats > x.MaxSeats);
            string title = "企业商业软件正版授权合规透视报告";
            string subtitle = $"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}  |  管控软件: {data.Count} 款  |  超配违规风险: {overCount} 项";

            ApplyHeader(ws, title, subtitle, 8);

            string[] headers = { "序号", "商业管控软件", "采购授权席位", "实装终端席位", "剩余可用席位", "合规装机率", "合规状态", "策略说明 / 备注" };
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = ws.Cell(4, i + 1);
                cell.Value = headers[i];
                StyleHeaderCell(cell);
            }

            int row = 5;
            for (int i = 0; i < data.Count; i++)
            {
                var item = data[i];
                ws.Cell(row, 1).Value = i + 1;
                ws.Cell(row, 2).Value = item.SoftwarePattern;
                ws.Cell(row, 3).Value = item.MaxSeats;
                ws.Cell(row, 4).Value = item.InstalledSeats;
                ws.Cell(row, 5).Value = item.RemainingSeats;
                ws.Cell(row, 6).Value = item.ComplianceRate;
                ws.Cell(row, 7).Value = item.Status;
                ws.Cell(row, 8).Value = item.Remark;

                StyleDataRow(ws, row, 8, i % 2 == 1);
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                ws.Cell(row, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                ws.Cell(row, 5).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                ws.Cell(row, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                ws.Cell(row, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                // 超配状态高亮
                if (item.InstalledSeats > item.MaxSeats)
                {
                    ws.Cell(row, 7).Style.Fill.BackgroundColor = XLColor.FromArgb(254, 226, 226); // #FEE2E2
                    ws.Cell(row, 7).Style.Font.FontColor = XLColor.FromArgb(220, 38, 38);         // #DC2626
                    ws.Cell(row, 7).Style.Font.Bold = true;
                }
                else if (item.InstalledSeats == item.MaxSeats)
                {
                    ws.Cell(row, 7).Style.Fill.BackgroundColor = XLColor.FromArgb(220, 252, 231); // #DCFCE7
                    ws.Cell(row, 7).Style.Font.FontColor = XLColor.FromArgb(22, 101, 52);          // #166534
                }
                row++;
            }

            FinalizeWorksheet(ws, row - 1, 8);
            wb.SaveAs(filePath);
        }

        /// <summary>
        /// 导出高危违规软件安全审计整改单
        /// </summary>
        public static void ExportRiskAudit(List<RiskSoftwareAssetItem> data, string filePath)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("高危违规安全审计");

            int highCount = data.Count(x => x.RiskLevel == RiskLevels.High);
            string title = "企业内网违规/黑名单软件安全审计整改单";
            string subtitle = $"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}  |  检出违规设备: {data.Count} 台次  |  高危风险项: {highCount} 项";

            ApplyHeader(ws, title, subtitle, 12);

            string[] headers = { "序号", "风险等级", "违规软件", "版本", "资产编号", "主机名", "使用人", "部门", "厂区", "IP 地址", "违规原因 / 策略要求", "安装路径" };
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = ws.Cell(4, i + 1);
                cell.Value = headers[i];
                StyleHeaderCell(cell);
            }

            int row = 5;
            for (int i = 0; i < data.Count; i++)
            {
                var item = data[i];
                ws.Cell(row, 1).Value = i + 1;
                ws.Cell(row, 2).Value = item.RiskLevel;
                ws.Cell(row, 3).Value = item.SoftwareName;
                ws.Cell(row, 4).Value = item.DisplayVersion;
                ws.Cell(row, 5).Value = item.SwNo;
                ws.Cell(row, 6).Value = item.HostName;
                ws.Cell(row, 7).Value = item.OwnerName;
                ws.Cell(row, 8).Value = item.Department;
                ws.Cell(row, 9).Value = item.Site;
                ws.Cell(row, 10).Value = item.IPAddress;
                ws.Cell(row, 11).Value = item.RiskReason;
                ws.Cell(row, 12).Value = item.InstallLocation;

                StyleDataRow(ws, row, 12, i % 2 == 1);
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 5).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                // 风险等级徽章着色
                if (item.RiskLevel == RiskLevels.High)
                {
                    ws.Cell(row, 2).Style.Fill.BackgroundColor = XLColor.FromArgb(254, 226, 226);
                    ws.Cell(row, 2).Style.Font.FontColor = XLColor.FromArgb(220, 38, 38);
                    ws.Cell(row, 2).Style.Font.Bold = true;
                }
                else if (item.RiskLevel == RiskLevels.Medium)
                {
                    ws.Cell(row, 2).Style.Fill.BackgroundColor = XLColor.FromArgb(254, 243, 199);
                    ws.Cell(row, 2).Style.Font.FontColor = XLColor.FromArgb(180, 83, 9);
                }
                row++;
            }

            FinalizeWorksheet(ws, row - 1, 12);
            wb.SaveAs(filePath);
        }

        private static void ApplyHeader(IXLWorksheet ws, string title, string subtitle, int colCount)
        {
            // Row 1: Title
            var titleRange = ws.Range(1, 1, 1, colCount);
            titleRange.Merge();
            titleRange.Value = title;
            titleRange.Style.Font.Bold = true;
            titleRange.Style.Font.FontSize = 14;
            titleRange.Style.Font.FontColor = XLColor.White;
            titleRange.Style.Fill.BackgroundColor = DarkHeader;
            titleRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            titleRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            ws.Row(1).Height = 36;

            // Row 2: Subtitle
            var subRange = ws.Range(2, 1, 2, colCount);
            subRange.Merge();
            subRange.Value = subtitle;
            subRange.Style.Font.FontSize = 9.5;
            subRange.Style.Font.FontColor = XLColor.FromArgb(71, 85, 105);
            subRange.Style.Fill.BackgroundColor = SubHeaderBg;
            subRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
            subRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            subRange.Style.Alignment.Indent = 1;
            ws.Row(2).Height = 22;

            // Row 3: Blank separator
            ws.Row(3).Height = 8;
        }

        private static void StyleHeaderCell(IXLCell cell)
        {
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontSize = 10.5;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = PrimaryBlue;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.OutsideBorderColor = BorderGray;
        }

        private static void StyleDataRow(IXLWorksheet ws, int row, int colCount, bool isZebra)
        {
            ws.Row(row).Height = 22;
            var range = ws.Range(row, 1, row, colCount);
            range.Style.Font.FontSize = 9.5;
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            range.Style.Border.OutsideBorderColor = BorderGray;
            range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            range.Style.Border.InsideBorderColor = BorderGray;

            if (isZebra)
            {
                range.Style.Fill.BackgroundColor = ZebraBg;
            }
        }

        private static void FinalizeWorksheet(IXLWorksheet ws, int endRow, int colCount)
        {
            ws.Row(4).Height = 26;
            ws.SheetView.FreezeRows(4);

            if (endRow >= 4)
            {
                ws.Range(4, 1, endRow, colCount).SetAutoFilter();
            }

            ws.Columns(1, colCount).AdjustToContents(10.0, 50.0);
        }
    }
}
