using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using ITAssetManager.Wpf.Services;
using Xunit;

namespace ITAssetManager.Tests
{
    [Collection("CurrentUserSerial")]
    public class InventorySubsystemTests
    {
        [Fact]
        public void ScanParser_ResolvesUrlCardSwNoAndHostSn_NeverMatchesModel()
        {
            var candidates = new[]
            {
                new InventoryLookupCandidate("BGX001", "PF4X98A1"),
                new InventoryLookupCandidate("BGX002", "DL889912"),
                new InventoryLookupCandidate("BGX003", "未填写")
            };

            // 1. Mobile URL 路由与查询参数解析
            Assert.Equal("BGX001", InventoryScanParser.ResolveSwNo("http://192.168.1.10:5188/m/asset/bgx001", candidates));
            Assert.Equal("BGX002", InventoryScanParser.ResolveSwNo("https://assets.corp/mobile/inventory?swNo=BGX002&foo=1", candidates));

            // 2. 离线中文名片卡文本解析
            string cardText = "固定资产管理标签\r\n资产编号：bgx003\r\n责任人：Danny kwan\r\n部门：ME";
            Assert.Equal("BGX003", InventoryScanParser.ResolveSwNo(cardText, candidates));

            // 3. 大小写归一化与控制字符清理
            Assert.Equal("BGX001", InventoryScanParser.ResolveSwNo("\u0002bgx001\r\n", candidates));

            // 4. 原厂序列号 SN 精准反查
            Assert.Equal("BGX001", InventoryScanParser.ResolveSwNo("pf4x98a1", candidates));
            Assert.Equal("BGX002", InventoryScanParser.ResolveSwNo("DL889912", candidates));

            // 5. 占位序列号“未填写”不应误命中，型号字符串也不应误命中任何资产
            Assert.Equal("未填写", InventoryScanParser.ResolveSwNo("未填写", candidates));
            Assert.Equal("ThinkPad E14", InventoryScanParser.ResolveSwNo("ThinkPad E14", candidates));
        }

        [Fact]
        public void ScanParser_ComputeKpi_SeparatesSurplusAndClampsRate()
        {
            var statuses = new string?[]
            {
                "已盘点", "已盘点", "已盘点",
                "待盘点", "", null,
                "疑丢失", "异常",
                "盘盈", "盘盈"
            };

            var kpi = InventoryScanParser.ComputeKpi(statuses);

            Assert.Equal(8, kpi.PlannedTotal);   // 3 已盘 + 3 待盘 + 2 异常（不含 2 台盘盈）
            Assert.Equal(3, kpi.Inventoried);
            Assert.Equal(3, kpi.Pending);
            Assert.Equal(2, kpi.Missing);
            Assert.Equal(2, kpi.Surplus);
            Assert.Equal(10, kpi.TotalRecords);
            Assert.Equal(38, kpi.CompletionPercent); // 3/8 = 37.5% -> 38%
            Assert.InRange(kpi.CompletionRate, 0.0, 1.0);

            // 全部计划资产已盘 + 额外盘盈时，完成率严格封顶 100%
            var fullKpi = InventoryScanParser.ComputeKpi(new[] { "已盘点", "已盘点", "盘盈", "盘盈", "盘盈" });
            Assert.Equal(2, fullKpi.PlannedTotal);
            Assert.Equal(3, fullKpi.Surplus);
            Assert.Equal(100, fullKpi.CompletionPercent);
            Assert.Equal(1.0, fullKpi.CompletionRate);
        }

        [Fact]
        public void ScanParser_SanitizeFileSegment_StripsTraversalAndInvalidChars()
        {
            string cleaned = InventoryScanParser.SanitizeFileSegment("..\\..\\BPS/2026:Q4*?", "ALL");
            Assert.DoesNotContain("..", cleaned);
            Assert.DoesNotContain("/", cleaned);
            Assert.DoesNotContain("\\", cleaned);
            Assert.DoesNotContain(":", cleaned);
            Assert.DoesNotContain("*", cleaned);
            Assert.False(string.IsNullOrWhiteSpace(cleaned));

            Assert.Equal("FALLBACK", InventoryScanParser.SanitizeFileSegment("   ...   ", "FALLBACK"));
        }

        [Fact]
        public async Task InventoryRepository_FailClosedRbac_BlocksReadOnlyAndNonAdmin()
        {
            var repo = new InventoryRepository();
            try
            {
                // 1. 未登录 / Fail-Closed 态必须全部拒绝写操作
                CurrentUser.Reset();
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.CreateTaskAsync("Test", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.ScanAssetAsync(1, "SW001", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.AddProfitAssetAsync(1, "SW001", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.MarkInventoriedAsync(1, "SW001", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.ResetToPendingAsync(1, "SW001"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.MarkMissingAsync(1, "SW001", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.RemoveDetailAsync(1, "SW001"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.CorrectOwnerAndDeptAsync("SW001", "A", "B", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.FinishTaskAsync(1));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.DeleteTaskBatchAsync(1));

                // 2. 普通只读用户同样被全部拒绝
                CurrentUser.Username = "auditor";
                CurrentUser.RealName = "审计员";
                CurrentUser.Role = "User";
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.ScanAssetAsync(1, "SW001", "审计员"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.DeleteTaskBatchAsync(1));

                // 3. Helpdesk 可编辑但非 Admin，删除整个盘点批次必须被拒绝
                CurrentUser.Role = "Helpdesk";
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.DeleteTaskBatchAsync(1));
            }
            finally
            {
                CurrentUser.Reset();
            }
        }

        [Fact]
        public async Task WorkOrderRepository_AddWorkOrder_EnforcesFailClosedRbac()
        {
            var woRepo = new WorkOrderRepository();
            try
            {
                CurrentUser.Reset();
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    woRepo.AddWorkOrderAsync("SW001", "盘点组", "资产盘点差异", "未找到设备", false, "", "盘亏", "Op", autoSetInRepair: false));
            }
            finally
            {
                CurrentUser.Reset();
            }
        }

        [Fact]
        public void OfflineWorkingSet_RetainFailedRecords_PreservesOnlyUnsyncedItems()
        {
            var queue = new List<OfflineSyncRecord>
            {
                new() { TaskId = 1, SwNo = "BGX001", ScanStatus = "已盘点" },
                new() { TaskId = 1, SwNo = "BGX002", ScanStatus = "已盘点" },
                new() { TaskId = 2, SwNo = "BGX001", ScanStatus = "疑丢失" }
            };

            var succeeded = new HashSet<int> { 0 }; // 仅第 0 条成功
            var remaining = OfflineWorkingSetService.RetainFailedRecords(queue, succeeded);

            Assert.Equal(2, remaining.Count);
            Assert.Equal("BGX002", remaining[0].SwNo);
            Assert.Equal(1, remaining[0].TaskId);
            Assert.Equal("BGX001", remaining[1].SwNo);
            Assert.Equal(2, remaining[1].TaskId);
        }

        [Fact]
        public void InventoryExcelExporter_ExportInventoryReport_CreatesTwoSheetsAndNeutralizesFormulas()
        {
            var rows = new List<InventoryReportRow>
            {
                new("BGX001", "=CMD|' /C calc'!A0", "ICT", "BGX", "3F", "笔记本电脑", "ThinkPad E14", "PF4X98A1", "已盘点", "2026-12-02 10:00", "张明远", "+1+1"),
                new("BGX002", "王杰", "Buyer", "BGX", "2F", "台式电脑", "OptiPlex 5000", "DL889912", "待盘点", "", "", ""),
                new("BGX999", "未登记", "未知部门", "BGX", "", "笔记本电脑", "未知型号", "", "盘盈", "2026-12-02 10:05", "张明远", "@SUM(A1:A2)")
            };

            string tmpXlsx = Path.Combine(Path.GetTempPath(), $"inv_report_test_{Guid.NewGuid():N}.xlsx");
            string tmpCsv = Path.Combine(Path.GetTempPath(), $"inv_report_test_{Guid.NewGuid():N}.csv");
            try
            {
                InventoryExcelExporter.ExportInventoryReport("2026Q4 盘点", 7, "进行中", rows, tmpXlsx);
                Assert.True(File.Exists(tmpXlsx));

                using (var wb = new XLWorkbook(tmpXlsx))
                {
                    Assert.True(wb.Worksheets.Contains("盘点总览"));
                    Assert.True(wb.Worksheets.Contains("盘点明细"));

                    var wsSum = wb.Worksheet("盘点总览");
                    Assert.Equal("2", wsSum.Cell(5, 1).GetString());   // 计划应盘 = 2（不含盘盈）
                    Assert.Equal("1", wsSum.Cell(5, 2).GetString());   // 已盘 = 1
                    Assert.Equal("1", wsSum.Cell(5, 3).GetString());   // 盘盈 = 1
                    Assert.Equal("50%", wsSum.Cell(5, 6).GetString()); // 完成率 = 50%

                    var wsDet = wb.Worksheet("盘点明细");
                    // 公式注入防御：以 = / + / @ 开头的字段绝不可解析为公式（ClosedXML 以 IncludeQuotePrefix 或单引号前缀中和）
                    var cOwner = wsDet.Cell(2, 2);
                    var cRem1 = wsDet.Cell(2, 12);
                    var cRem3 = wsDet.Cell(4, 12);
                    Assert.False(cOwner.HasFormula);
                    Assert.False(cRem1.HasFormula);
                    Assert.False(cRem3.HasFormula);
                    Assert.True(cOwner.Style.IncludeQuotePrefix || cOwner.GetString().StartsWith("'"));
                    Assert.True(cRem1.Style.IncludeQuotePrefix || cRem1.GetString().StartsWith("'"));
                    Assert.True(cRem3.Style.IncludeQuotePrefix || cRem3.GetString().StartsWith("'"));
                }

                InventoryExcelExporter.ExportInventoryReport("2026Q4 盘点", 7, "进行中", rows, tmpCsv);
                Assert.True(File.Exists(tmpCsv));
                string csvText = File.ReadAllText(tmpCsv);
                Assert.Contains("资产编号,责任人,使用部门,厂区,位置,设备类型,规格型号,序列号,盘点状态,盘点时间,盘点人,差异备注", csvText);
                Assert.Contains("BGX999", csvText);
            }
            finally
            {
                if (File.Exists(tmpXlsx)) File.Delete(tmpXlsx);
                if (File.Exists(tmpCsv)) File.Delete(tmpCsv);
            }
        }
    }
}
