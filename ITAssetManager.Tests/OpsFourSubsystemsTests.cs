using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media;
using ClosedXML.Excel;
using ITAssetManager.Wpf;
using ITAssetManager.Wpf.Services;
using ScottPlot;
using Xunit;

namespace ITAssetManager.Tests
{
    [Collection("CurrentUserSerial")]
    public class OpsFourSubsystemsTests
    {
        private static async Task WithUserAsync(string? username, string? role, Func<Task> action)
        {
            string oldUser = CurrentUser.Username;
            string oldRole = CurrentUser.Role;
            string oldRealName = CurrentUser.RealName;
            string oldSite = CurrentUser.AssignedSite;
            try
            {
                CurrentUser.Username = username ?? string.Empty;
                CurrentUser.Role = role ?? string.Empty;
                CurrentUser.RealName = username ?? string.Empty;
                CurrentUser.AssignedSite = "全部";
                await action();
            }
            finally
            {
                CurrentUser.Username = oldUser;
                CurrentUser.Role = oldRole;
                CurrentUser.RealName = oldRealName;
                CurrentUser.AssignedSite = oldSite;
            }
        }

        [Fact]
        public async Task WorkOrderRepository_AllMutators_FailClosed_WhenUnauthenticatedOrReadOnly()
        {
            var repo = new WorkOrderRepository();
            var sampleRecs = new List<StatusRecommendationItem>
            {
                new() { SwNo = "SW-001", OwnerName = "张三", Reason = "核查测试" }
            };

            foreach (var (user, role) in new[] { ("", ""), ("viewer1", "Auditor") })
            {
                await WithUserAsync(user, role, async () =>
                {
                    await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                        repo.AddWorkOrderAsync("SW-001", "软件报错", "张三", "无法启动", false, "", "IT", "", false));
                    await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                        repo.ResolveWorkOrderAsync(1, "已修复", "IT"));
                    await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                        repo.CreateVerificationWorkOrdersAsync(sampleRecs, "IT"));
                    await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                        repo.CreateHighRiskDriftWorkOrdersAsync(sampleRecs, "IT"));
                });
            }
        }

        [Fact]
        public async Task OffboardingMutators_FailClosed_WhenReadOnly()
        {
            var assetRepo = new AssetRepository();
            var consumableRepo = new ConsumableRepository();

            await WithUserAsync("viewer1", "Auditor", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    assetRepo.BatchReturnAssetsAsync(new List<string> { "SW-001" }, "张三", "IT"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    consumableRepo.HarvestUpgradedPartsAsync(
                        new List<(string, int, int, string)> { ("SW-001", 1, 1, "DDR4 16GB") },
                        "IT"));
            });
        }

        [Fact]
        public async Task SoftwareRepository_AndAutoReclaim_FailClosed_WhenReadOnlyOrNonAdmin()
        {
            var softRepo = new SoftwareRepository();
            var reclaimSvc = SoftwareLicenseAutoReclaimService.Instance;

            // 只读账号拒绝全部写操作
            await WithUserAsync("viewer1", "Auditor", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    softRepo.AddLicenseAsync(new SoftwareLicense { SoftwareName = "TestSoft", TotalSeats = 5 }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    softRepo.UpdateLicenseAsync(new SoftwareLicense { LicenseId = 1, SoftwareName = "TestSoft", TotalSeats = 5 }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    softRepo.DeleteLicenseAsync(1));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    softRepo.AssignSeatAsync(1, "SW-001"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    softRepo.RemoveSeatAsync(1));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    softRepo.AddCatalogRuleAsync(new SoftwareCatalogRule { MatchPattern = "test", CanonicalName = "Test" }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    softRepo.DeleteCatalogRuleAsync(1));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    softRepo.AddPolicyAsync(new SoftwarePolicy { SoftwarePattern = "p2p" }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    softRepo.DeletePolicyAsync(1));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    reclaimSvc.ExecuteAutoReclaimAsync("SW-001", "AutoCAD", "IT"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    reclaimSvc.SetLeaveExemptionAsync("SW-001", true, "IT"));
            });

            // 普通 Helpdesk 不可修改许可证/规则/策略（仅 Admin 可维护）
            await WithUserAsync("helpdesk1", "Helpdesk", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    softRepo.AddLicenseAsync(new SoftwareLicense { SoftwareName = "TestSoft", TotalSeats = 5 }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    softRepo.AddCatalogRuleAsync(new SoftwareCatalogRule { MatchPattern = "test", CanonicalName = "Test" }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    softRepo.AddPolicyAsync(new SoftwarePolicy { SoftwarePattern = "p2p" }));
            });
        }

        [Fact]
        public void SoftwarePolicy_AndLicenseModels_AreZeroEmojiAndDivisionSafe()
        {
            var zeroSeatPolicy = new LicenseComplianceItem
            {
                SoftwarePattern = "Adobe",
                MaxSeats = 0,
                InstalledSeats = 3
            };
            Assert.Equal("超配", zeroSeatPolicy.ComplianceRate);
            Assert.Equal("超配违规", zeroSeatPolicy.Status);
            Assert.DoesNotContain("⚠", zeroSeatPolicy.Status);

            var blPolicy = new SoftwarePolicy { PolicyType = SoftwarePolicyTypes.Blacklist };
            Assert.Equal("黑名单", blPolicy.PolicyTypeDisplay);

            var expiringLic = new SoftwareLicense
            {
                SoftwareName = "AutoCAD",
                TotalSeats = 10,
                AssignedSeats = 8,
                ExpireDate = DateTime.Today.AddDays(10)
            };
            Assert.Contains("临期", expiringLic.ExpiryStatus);
            Assert.DoesNotContain("⚠", expiringLic.ExpiryStatus);
        }

        [Fact]
        public void SoftwareLicenseAutoReclaimService_CalculatesSavingsAndSanitizesCsv()
        {
            var svc = SoftwareLicenseAutoReclaimService.Instance;
            var summary = svc.EvaluateIdleLicenseReclaims(new List<Asset>
            {
                new()
                {
                    SwNo = "SW-IDLE-1",
                    AssetName = "研发工作站",
                    OwnerName = "张三",
                    Department = "研发部",
                    Status = "闲置",
                    UpdatedAt = DateTime.Now.AddDays(-20)
                }
            });
            Assert.True(summary.TotalReclaimedSeats > 0);
            Assert.True(summary.TotalAnnualSavings > 0m);

            var formulaSummary = new LicenseReclaimSummary
            {
                TotalIdleDevices = 1,
                TotalReclaimedSeats = 1,
                TotalAnnualSavings = 12000m,
                Items = new List<LicenseReclaimItem>
                {
                    new()
                    {
                        SwNo = "=CMD|' /C calc'!A0",
                        AssetName = "+Host",
                        OwnerName = "@evil",
                        Department = "-Finance",
                        LicenseType = "=AutoCAD",
                        AnnualSeatCost = 12000m,
                        ReclaimStatus = "待释放 (已满14天)",
                        Reason = "=inject"
                    }
                }
            };

            string path = Path.Combine(Path.GetTempPath(), $"reclaim_test_{Guid.NewGuid():N}.csv");
            try
            {
                svc.ExportReclaimReport(formulaSummary, path);
                string content = File.ReadAllText(path);
                Assert.Contains("'=CMD", content);
                Assert.Contains("'+Host", content);
                Assert.Contains("'@evil", content);
                Assert.Contains("'-Finance", content);
                Assert.Contains("'=AutoCAD", content);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Fact]
        public void GlobalSoftwareConverters_ReturnFrozenDualThemeBrushesAndMatchExactHealthLabels()
        {
            var bgConv = new HealthLevelBgConverter();
            var fgConv = new HealthLevelFgConverter();
            var boolFgConv = new BoolStatusFgConverter();

            var highBg = Assert.IsType<SolidColorBrush>(bgConv.Convert("高风险", typeof(Brush), null!, CultureInfo.InvariantCulture));
            var warnBg = Assert.IsType<SolidColorBrush>(bgConv.Convert("待更新", typeof(Brush), null!, CultureInfo.InvariantCulture));
            var okBg = Assert.IsType<SolidColorBrush>(bgConv.Convert("安全合规", typeof(Brush), null!, CultureInfo.InvariantCulture));
            var highFg = Assert.IsType<SolidColorBrush>(fgConv.Convert("高风险", typeof(Brush), null!, CultureInfo.InvariantCulture));

            Assert.True(highBg.IsFrozen);
            Assert.True(warnBg.IsFrozen);
            Assert.True(okBg.IsFrozen);
            Assert.True(highFg.IsFrozen);
            Assert.NotEqual(highBg.Color, okBg.Color);
            Assert.NotEqual(warnBg.Color, okBg.Color);

            var boolBrush = Assert.IsType<SolidColorBrush>(boolFgConv.Convert(true, typeof(Brush), null!, CultureInfo.InvariantCulture));
            var boolText = Assert.IsType<string>(boolFgConv.Convert(true, typeof(string), null!, CultureInfo.InvariantCulture));
            Assert.True(boolBrush.IsFrozen);
            Assert.Equal("已安装", boolText);
        }

        [Fact]
        public void SoftwareExcelExporter_SanitizesFormulaCells_InAllSheets()
        {
            string secPath = Path.Combine(Path.GetTempPath(), $"sec_test_{Guid.NewGuid():N}.xlsx");
            string polPath = Path.Combine(Path.GetTempPath(), $"pol_test_{Guid.NewGuid():N}.xlsx");
            string rulePath = Path.Combine(Path.GetTempPath(), $"rule_test_{Guid.NewGuid():N}.xlsx");
            string sumPath = Path.Combine(Path.GetTempPath(), $"sum_test_{Guid.NewGuid():N}.xlsx");

            try
            {
                SoftwareExcelExporter.ExportSecurity(new List<SecurityAssetItem>
                {
                    new() { SwNo = "=1+1", HostName = "@HOST", OwnerName = "+Admin", Department = "-IT", AntivirusProduct = "=Defender" }
                }, secPath);

                SoftwareExcelExporter.ExportPolicies(new List<SoftwarePolicy>
                {
                    new() { PolicyId = 1, SoftwarePattern = "=p2p", PolicyType = "Blacklist", RiskLevel = "高危", Remark = "@banned" }
                }, polPath);

                SoftwareExcelExporter.ExportCatalogRules(new List<SoftwareCatalogRule>
                {
                    new() { RuleId = 1, MatchPattern = "=regex", CanonicalName = "+App", Category = "-Tool", DefaultPublisher = "@Pub", IsActive = true }
                }, rulePath);

                SoftwareExcelExporter.ExportSummary(new List<GlobalSoftwareSummary>
                {
                    new() { DisplayName = "=Chrome", CanonicalName = "Chrome", Category = "浏览器", Publisher = "@Google", SampleVersion = "120", InstallCount = 5 }
                }, sumPath);

                static void AssertFormulaNeutralized(IXLCell cell)
                {
                    Assert.False(cell.HasFormula);
                    Assert.True(cell.Style.IncludeQuotePrefix || cell.GetString().StartsWith("'"),
                        $"Expected quotePrefix or leading apostrophe on cell {cell.Address}, got '{cell.GetString()}' (IncludeQuotePrefix={cell.Style.IncludeQuotePrefix}).");
                }

                using (var wb = new XLWorkbook(secPath))
                {
                    var ws = wb.Worksheet(1);
                    AssertFormulaNeutralized(ws.Cell(5, 2));
                    AssertFormulaNeutralized(ws.Cell(5, 7));
                }
                using (var wb = new XLWorkbook(polPath))
                {
                    var ws = wb.Worksheet(1);
                    AssertFormulaNeutralized(ws.Cell(5, 2));
                    AssertFormulaNeutralized(ws.Cell(5, 5));
                }
                using (var wb = new XLWorkbook(rulePath))
                {
                    var ws = wb.Worksheet(1);
                    AssertFormulaNeutralized(ws.Cell(5, 2));
                    AssertFormulaNeutralized(ws.Cell(5, 3));
                    AssertFormulaNeutralized(ws.Cell(5, 5));
                }
                using (var wb = new XLWorkbook(sumPath))
                {
                    var ws = wb.Worksheet(1);
                    Assert.Equal("最新采集时间", ws.Cell(4, 6).GetString());
                    AssertFormulaNeutralized(ws.Cell(5, 2));
                    AssertFormulaNeutralized(ws.Cell(5, 3));
                }
            }
            finally
            {
                foreach (var p in new[] { secPath, polPath, rulePath, sumPath })
                {
                    if (File.Exists(p)) File.Delete(p);
                }
            }
        }

        [Fact]
        public void ChartRenderer_BarToPieToBar_RestoresAxesGridLegendAndEmptyTitle()
        {
            var plot = new Plot();
            var labels = new List<string> { "在用", "闲置", "维修中" };
            var values = new List<double> { 42, 10, 3 };

            ChartTheme.Apply(plot);
            ChartRenderer.RenderBar(plot, labels, values);
            Assert.True(plot.Axes.Left.IsVisible);
            Assert.True(plot.Axes.Bottom.IsVisible);
            Assert.False(plot.Legend.IsVisible);

            plot.Clear();
            ChartTheme.Apply(plot);
            ChartRenderer.RenderPie(plot, labels, values);
            Assert.True(plot.Legend.IsVisible);
            Assert.False(plot.Axes.Left.IsVisible);

            plot.Clear();
            ChartTheme.Apply(plot);
            ChartRenderer.RenderBar(plot, labels, values);
            Assert.True(plot.Axes.Left.IsVisible);
            Assert.True(plot.Axes.Bottom.IsVisible);
            Assert.False(plot.Legend.IsVisible);
            Assert.Empty(plot.Axes.Rules);
            Assert.Equal("", plot.Axes.Title.Label.Text);

            plot.Clear();
            ChartTheme.Apply(plot);
            ChartRenderer.RenderPie(plot, labels, new List<double> { 0, 0, 0 });
            Assert.False(string.IsNullOrWhiteSpace(plot.Axes.Title.Label.Text));
        }

        [Fact]
        public void DashboardExecutiveKpi_ClampsDepreciationAndHasZeroEmojiDefault()
        {
            var kpi = new DashboardExecutiveKpi
            {
                TotalBuyPrice = 10000m,
                TotalNetBookValue = 12000m
            };
            Assert.Equal(0.0, kpi.DepreciationProgress);
            Assert.DoesNotContain("🟢", kpi.HealthRating);

            var negativeNet = new DashboardExecutiveKpi
            {
                TotalBuyPrice = 10000m,
                TotalNetBookValue = -500m
            };
            Assert.Equal(100.0, negativeNet.DepreciationProgress);
        }
    }
}
