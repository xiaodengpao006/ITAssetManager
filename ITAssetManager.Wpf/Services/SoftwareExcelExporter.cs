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

            string title = "IT管理系统 - 全网软件资产分布台账";
            string subtitle = $"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}  |  软件种类: {data.Count} 款  |  累计安装席位: {data.Sum(x => x.InstallCount)} 台次";

            ApplyHeader(ws, title, subtitle, 6);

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
                ws.Cell(row, 2).Value = Sanitize(item.DisplayName);
                ws.Cell(row, 3).Value = Sanitize(item.Publisher);
                ws.Cell(row, 4).Value = item.InstallCount;
                ws.Cell(row, 5).Value = Sanitize(item.SampleVersion);
                ws.Cell(row, 6).Value = Sanitize(item.LatestCollectedAt);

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
                ws.Cell(row, 2).Value = Sanitize(item.SwNo);
                ws.Cell(row, 3).Value = Sanitize(item.HostName);
                ws.Cell(row, 4).Value = Sanitize(item.OwnerName);
                ws.Cell(row, 5).Value = Sanitize(item.Department);
                ws.Cell(row, 6).Value = Sanitize(item.Site);
                ws.Cell(row, 7).Value = Sanitize(item.IPAddress);
                ws.Cell(row, 8).Value = Sanitize(item.DisplayVersion);
                ws.Cell(row, 9).Value = Sanitize(item.InstallDate);
                ws.Cell(row, 10).Value = Sanitize(item.InstallLocation);
                ws.Cell(row, 11).Value = Sanitize(item.CollectedAt);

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
                ws.Cell(row, 2).Value = Sanitize(item.SoftwarePattern);
                ws.Cell(row, 3).Value = item.MaxSeats;
                ws.Cell(row, 4).Value = item.InstalledSeats;
                ws.Cell(row, 5).Value = item.RemainingSeats;
                ws.Cell(row, 6).Value = item.ComplianceRate;
                ws.Cell(row, 7).Value = Sanitize(item.Status);
                ws.Cell(row, 8).Value = Sanitize(item.Remark);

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
                ws.Cell(row, 2).Value = Sanitize(item.RiskLevel);
                ws.Cell(row, 3).Value = Sanitize(item.SoftwareName);
                ws.Cell(row, 4).Value = Sanitize(item.DisplayVersion);
                ws.Cell(row, 5).Value = Sanitize(item.SwNo);
                ws.Cell(row, 6).Value = Sanitize(item.HostName);
                ws.Cell(row, 7).Value = Sanitize(item.OwnerName);
                ws.Cell(row, 8).Value = Sanitize(item.Department);
                ws.Cell(row, 9).Value = Sanitize(item.Site);
                ws.Cell(row, 10).Value = Sanitize(item.IPAddress);
                ws.Cell(row, 11).Value = Sanitize(item.RiskReason);
                ws.Cell(row, 12).Value = Sanitize(item.InstallLocation);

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

        
        /// <summary>
        /// 导出商业许可证与席位主档报表
        /// </summary>
        public static void ExportLicenses(List<SoftwareLicense> data, string filePath)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("商业许可证资产");

            string title = "IT管理系统 - 商业软件许可证与席位主档";
            string subtitle = $"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}  |  许可证种类: {data.Count} 项  |  总采购成本: {data.Sum(x => x.PurchaseCost):C2}";

            ApplyHeader(ws, title, subtitle, 12);

            string[] headers = { "序号", "软件名称", "发布商", "授权模式", "总席位数", "已分配席位", "可用席位", "使用率", "采购成本", "到期日", "到期状态", "供应商/合同号" };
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
                ws.Cell(row, 2).Value = Sanitize(item.SoftwareName);
                ws.Cell(row, 3).Value = Sanitize(item.Publisher);
                ws.Cell(row, 4).Value = Sanitize(item.LicenseType);
                ws.Cell(row, 5).Value = item.TotalSeats;
                ws.Cell(row, 6).Value = item.AssignedSeats;
                ws.Cell(row, 7).Value = item.AvailableSeats;
                ws.Cell(row, 8).Value = Sanitize(item.UsageRateText);
                ws.Cell(row, 9).Value = item.PurchaseCost;
                ws.Cell(row, 10).Value = item.ExpireDate.HasValue ? item.ExpireDate.Value.ToString("yyyy-MM-dd") : "永久";
                ws.Cell(row, 11).Value = Sanitize(item.ExpiryStatus);
                ws.Cell(row, 12).Value = Sanitize($"{item.Supplier} {item.ContractNo}".Trim());

                StyleDataRow(ws, row, 12, i % 2 == 1);
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 5).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                ws.Cell(row, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                ws.Cell(row, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                ws.Cell(row, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                ws.Cell(row, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                ws.Cell(row, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 11).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                row++;
            }

            FinalizeWorksheet(ws, row - 1, 12);
            wb.SaveAs(filePath);
        }

        /// <summary>
        /// 导出全网软件变更审计流水日志
        /// </summary>
        public static void ExportHistory(List<SoftwareChangeHistory> data, string filePath)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("软件变更审计流水");

            string title = "IT管理系统 - 全网软件变更审计流水日志";
            string subtitle = $"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}  |  变动记录条数: {data.Count} 条";

            ApplyHeader(ws, title, subtitle, 9);

            string[] headers = { "序号", "检测变动时间", "动作类型", "资产编号", "主机名", "使用人", "部门", "软件名称", "版本与发布商" };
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
                ws.Cell(row, 2).Value = item.DetectedAt.ToString("yyyy-MM-dd HH:mm:ss");
                ws.Cell(row, 3).Value = Sanitize(item.ActionTypeText);
                ws.Cell(row, 4).Value = Sanitize(item.SwNo);
                ws.Cell(row, 5).Value = Sanitize(item.HostName);
                ws.Cell(row, 6).Value = Sanitize(item.OwnerName);
                ws.Cell(row, 7).Value = Sanitize(item.Department);
                ws.Cell(row, 8).Value = Sanitize(item.SoftwareName);
                ws.Cell(row, 9).Value = Sanitize($"{item.SoftwareVersion} ({item.Publisher})".Trim());

                StyleDataRow(ws, row, 9, i % 2 == 1);
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                row++;
            }

            FinalizeWorksheet(ws, row - 1, 9);
            wb.SaveAs(filePath);
        }

        /// <summary>
        /// 导出系统补丁清点清单
        /// </summary>
        public static void ExportHotfixes(List<HotfixAssetItem> data, string filePath)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("系统已装补丁");

            string title = "IT管理系统 - 全网 Windows 系统补丁安装清单";
            string subtitle = $"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}  |  已提取补丁条目: {data.Count} 条";

            ApplyHeader(ws, title, subtitle, 8);

            string[] headers = { "序号", "资产编号", "主机名", "部门", "使用人", "补丁编号", "补丁描述", "安装日期" };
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
                ws.Cell(row, 2).Value = Sanitize(item.SwNo);
                ws.Cell(row, 3).Value = Sanitize(item.HostName);
                ws.Cell(row, 4).Value = Sanitize(item.Department);
                ws.Cell(row, 5).Value = Sanitize(item.OwnerName);
                ws.Cell(row, 6).Value = Sanitize(item.HotfixCode);
                ws.Cell(row, 7).Value = Sanitize(item.Description);
                ws.Cell(row, 8).Value = Sanitize(item.InstalledOn);

                StyleDataRow(ws, row, 8, i % 2 == 1);
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                row++;
            }

            FinalizeWorksheet(ws, row - 1, 8);
            wb.SaveAs(filePath);
        }

        /// <summary>
        /// 导出终端防病毒与安全健康度清单
        /// </summary>
        public static void ExportSecurity(List<SecurityAssetItem> data, string filePath)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("终端安全健康度");

            string title = "IT管理系统 - 全网终端防病毒与安全合规审计清单";
            string subtitle = $"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}  |  审计终端: {data.Count} 台";

            ApplyHeader(ws, title, subtitle, 10);

            string[] headers = { "序号", "资产编号", "主机名", "部门", "使用人", "IP 地址", "防病毒软件名称", "实时防护", "病毒库状态", "综合健康度" };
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
                ws.Cell(row, 2).Value = Sanitize(item.SwNo);
                ws.Cell(row, 3).Value = Sanitize(item.HostName);
                ws.Cell(row, 4).Value = Sanitize(item.Department);
                ws.Cell(row, 5).Value = Sanitize(item.OwnerName);
                ws.Cell(row, 6).Value = Sanitize(item.IPAddress);
                ws.Cell(row, 7).Value = Sanitize(item.AntivirusProduct);
                ws.Cell(row, 8).Value = Sanitize(item.RealTimeProtectionText);
                ws.Cell(row, 9).Value = Sanitize(item.DefinitionsText);
                ws.Cell(row, 10).Value = Sanitize(item.HealthLevel);

                StyleDataRow(ws, row, 10, i % 2 == 1);
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 10).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                row++;
            }

            FinalizeWorksheet(ws, row - 1, 10);
            wb.SaveAs(filePath);
        }

        /// <summary>
        /// 导出违规黑名单管控规则库
        /// </summary>
        public static void ExportPolicies(List<SoftwarePolicy> data, string filePath)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("管控策略规则");

            string title = "IT管理系统 - 软件管控与违规排查策略规则库";
            string subtitle = $"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}  |  规则条数: {data.Count} 条";

            ApplyHeader(ws, title, subtitle, 6);

            string[] headers = { "规则 ID", "软件匹配特征词", "策略类型", "风险等级", "管控原因 / 处置说明", "更新时间" };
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
                ws.Cell(row, 1).Value = item.PolicyId;
                ws.Cell(row, 2).Value = Sanitize(item.SoftwarePattern);
                ws.Cell(row, 3).Value = Sanitize(item.PolicyTypeDisplay);
                ws.Cell(row, 4).Value = Sanitize(item.RiskLevel);
                ws.Cell(row, 5).Value = Sanitize(item.Remark);
                ws.Cell(row, 6).Value = item.UpdatedAt.ToString("yyyy-MM-dd HH:mm");

                StyleDataRow(ws, row, 6, i % 2 == 1);
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 3).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                row++;
            }

            FinalizeWorksheet(ws, row - 1, 6);
            wb.SaveAs(filePath);
        }

        /// <summary>
        /// 导出软件名称归一化清洗规则库 (GLPI 字典)
        /// </summary>
        public static void ExportCatalogRules(List<SoftwareCatalogRule> data, string filePath)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("归一化清洗规则库");

            string title = "IT管理系统 - 软件名称归一化与分类清洗规则库 (GLPI 标准字典)";
            string subtitle = $"导出时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}  |  规则条目: {data.Count} 条";

            ApplyHeader(ws, title, subtitle, 7);

            string[] headers = { "规则 ID", "匹配正则表达式 (Pattern)", "归一化规范产品名", "所属分类", "默认发布商", "生效状态", "创建时间" };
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
                ws.Cell(row, 1).Value = item.RuleId;
                ws.Cell(row, 2).Value = Sanitize(item.MatchPattern);
                ws.Cell(row, 3).Value = Sanitize(item.CanonicalName);
                ws.Cell(row, 4).Value = Sanitize(item.Category);
                ws.Cell(row, 5).Value = Sanitize(item.DefaultPublisher);
                ws.Cell(row, 6).Value = item.IsActive ? "生效中" : "已禁用";
                ws.Cell(row, 7).Value = item.CreatedAt.ToString("yyyy-MM-dd HH:mm");

                StyleDataRow(ws, row, 7, i % 2 == 1);
                ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                ws.Cell(row, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                row++;
            }

            FinalizeWorksheet(ws, row - 1, 7);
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

        private static string Sanitize(string? val) => InventoryExcelExporter.SanitizeFormula(val);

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
