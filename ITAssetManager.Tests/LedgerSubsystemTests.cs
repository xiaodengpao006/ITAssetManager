using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media;
using ITAssetManager.Wpf;
using ITAssetManager.Wpf.Converters;
using ITAssetManager.Wpf.Utils;
using ITAssetManager.Wpf.ViewModels;
using Xunit;

namespace ITAssetManager.Tests
{
    [Collection("CurrentUserSerial")]
    public class LedgerSubsystemTests
    {
        [Fact]
        public void Asset_Depreciation_ClampsSalvageRateAndParsesCompactDate()
        {
            var normal = new Asset
            {
                BuyPrice = 10000m,
                SalvageRate = 5.0m,
                DepreciationYears = 3,
                BuyDate = "20200101"
            };
            Assert.Equal(9500m, normal.AccumulatedDepreciation);
            Assert.Equal(500m, normal.NetBookValue);
            Assert.Equal(100.0, normal.DepreciationProgress);

            var overSalvage = new Asset
            {
                BuyPrice = 8000m,
                SalvageRate = 250m, // 越界应钳位至 100%
                DepreciationYears = 3,
                BuyDate = "2020-01-01"
            };
            Assert.Equal(0m, overSalvage.AccumulatedDepreciation);
            Assert.Equal(8000m, overSalvage.NetBookValue);

            var negativeSalvage = new Asset
            {
                BuyPrice = 8000m,
                SalvageRate = -25m, // 负值应钳位至 0%
                DepreciationYears = 3,
                BuyDate = "2020-01-01"
            };
            Assert.Equal(8000m, negativeSalvage.AccumulatedDepreciation);
            Assert.Equal(0m, negativeSalvage.NetBookValue);
        }

        [Fact]
        public void Asset_Vitality_PrioritizesTelemetryOverUpdatedAt_AndHasNoEmojis()
        {
            var staleTelemetryAsset = new Asset
            {
                SwNo = "BGX9001",
                Status = AssetStatus.InUse,
                NetworkMode = "办公网在线",
                AgentLastSeen = DateTime.Now.AddDays(-120),
                LastNetworkSeen = DateTime.Now.AddDays(-110),
                UpdatedAt = DateTime.Now // 人工编辑 UpdatedAt 不应伪造在线心跳
            };

            Assert.True(staleTelemetryAsset.DaysSinceLastSeen >= 109);
            Assert.DoesNotContain("🟢", staleTelemetryAsset.VitalityBadge);
            Assert.DoesNotContain("🟡", staleTelemetryAsset.VitalityBadge);
            Assert.DoesNotContain("🔴", staleTelemetryAsset.VitalityBadge);
            Assert.DoesNotContain("🏭", staleTelemetryAsset.VitalityBadge);

            var vmAsset = new Asset { IsVirtual = true, VirtualPlatform = "VMware", Brand = "VMware, Inc.", Model = "VMware Virtual Platform" };
            Assert.Equal("VMware", vmAsset.VirtualBadge);
            var vmDefault = new Asset { IsVirtual = true };
            Assert.Equal("虚拟机", vmDefault.VirtualBadge);
        }

        [Fact]
        public async Task AssetRepository_FailClosedRbac_BlocksReadOnlyAndNonAdmin()
        {
            var repo = new AssetRepository();
            var sampleAsset = new Asset { SwNo = "SW-TEST-001", AssetName = "Test", Site = "BGX" };

            try
            {
                // 1. 未登录 Fail-Closed 态拒绝全部写接口
                CurrentUser.Reset();
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.SoftDeleteAssetAsync("SW-TEST-001"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.RestoreAssetAsync("SW-TEST-001"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.PurgeAssetAsync("SW-TEST-001"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.RetireAssetAsync("SW-TEST-001", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.MergeDuplicateAssetsAsync("SW-A", "SW-B", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.TransferAssetAsync("SW-TEST-001", "A", "B", "Dept", "2026-01-01", DateTime.Today, "Op", "from", "to", "Dept", DateTime.Today, "Op", "reason"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.UpdateAssetAsync(sampleAsset, "edit", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.PatchAssetAsync("SW-TEST-001", new Dictionary<string, object?> { ["Remark"] = "x" }, "patch", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.UpdateOwnerAsync("SW-TEST-001", "NewOwner", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.AddAssetAsync(sampleAsset, "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.ApplyHardwareUpgradeAsync("SW-TEST-001", 1, 1, "内存", "16GB", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.BatchUpdateStatusAsync(new[] { "SW-TEST-001" }, "闲置", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.BatchTransferAsync(new[] { "SW-TEST-001" }, "A", "Dept", DateTime.Today, "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.BatchRetireAsync(new[] { "SW-TEST-001" }, "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.BatchSoftDeleteAsync(new[] { "SW-TEST-001" }, "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.BatchReturnAssetsAsync(new List<string> { "SW-TEST-001" }, "Op", "归还"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.BatchUpdateNetworkModeAsync(new List<string> { "SW-TEST-001" }, "生产网隔离", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.BatchMarkAuditedAsync(new List<string> { "SW-TEST-001" }, "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.AddAssetRelationAsync("SW-A", "SW-B", "配套", "", "Op"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.RemoveAssetRelationAsync(1, "Op"));

                // 2. 普通只读用户 (User) 拒绝所有写操作
                CurrentUser.Username = "viewer";
                CurrentUser.RealName = "只读审计";
                CurrentUser.Role = "User";
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.UpdateAssetAsync(sampleAsset, "edit", "只读审计"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.TransferAssetAsync("SW-TEST-001", "A", "B", "Dept", "2026-01-01", DateTime.Today, "Op", "from", "to", "Dept", DateTime.Today, "只读审计", "reason"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.SoftDeleteAssetAsync("SW-TEST-001"));

                // 3. Helpdesk 不可执行高危管理员动作（软删/恢复/彻底清除/报废/合并）
                CurrentUser.Role = "Helpdesk";
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.SoftDeleteAssetAsync("SW-TEST-001"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.RestoreAssetAsync("SW-TEST-001"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.PurgeAssetAsync("SW-TEST-001"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.RetireAssetAsync("SW-TEST-001", "Helpdesk"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.MergeDuplicateAssetsAsync("SW-A", "SW-B", "Helpdesk"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.BatchRetireAsync(new[] { "SW-TEST-001" }, "Helpdesk"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => repo.BatchSoftDeleteAsync(new[] { "SW-TEST-001" }, "Helpdesk"));
            }
            finally
            {
                CurrentUser.Reset();
            }
        }

        [Fact]
        public void AssetHandoverDocumentGenerator_EscapesUsbForensicXssAndGeneratesUniqueDocNo()
        {
            var assets = new List<Asset>
            {
                new()
                {
                    SwNo = "BGX1001",
                    AssetName = "Workstation",
                    DeviceType = "台式机",
                    Brand = "Dell",
                    Model = "OptiPlex 7010",
                    HostSN = "SN123456"
                }
            };
            var usbRisk = new UsbRiskAssessment
            {
                HasRecentUncontrolledUsb = true,
                RecentDays = 30,
                UncontrolledUsbCount = 1,
                RiskyDevices = new List<UsbHistoryRecord>
                {
                    new()
                    {
                        DeviceName = "<script>alert('xss')</script>SanDisk",
                        DeviceSerial = "\"><img src=x onerror=alert(1)>",
                        DriveLetter = "<b>E:</b>",
                        LastConnected = new DateTime(2026, 6, 1, 10, 30, 0),
                        IsAuthorized = false
                    }
                }
            };

            string path1 = AssetHandoverDocumentGenerator.GenerateHandoverDocument(
                assets, "退库", "张三", "研发部", "IT管理员", null, null, usbRisk);
            string path2 = AssetHandoverDocumentGenerator.GenerateHandoverDocument(
                assets, "退库", "张三", "研发部", "IT管理员", null, null, usbRisk);

            try
            {
                Assert.True(File.Exists(path1));
                Assert.True(File.Exists(path2));
                Assert.NotEqual(path1, path2);

                string html = File.ReadAllText(path1);
                Assert.DoesNotContain("<script>alert('xss')</script>", html);
                Assert.DoesNotContain("<img src=x onerror=alert(1)>", html);
                Assert.Contains("&lt;script&gt;alert(&#39;xss&#39;)&lt;/script&gt;", html);
                Assert.Contains("&quot;&gt;&lt;img src=x onerror=alert(1)&gt;", html);
            }
            finally
            {
                try { if (File.Exists(path1)) File.Delete(path1); } catch { }
                try { if (File.Exists(path2)) File.Delete(path2); } catch { }
            }
        }

        [Fact]
        public void MainViewModel_BoardAlertPredicate_ExcludesNormalMatchedAssets()
        {
            // 正常已比对一致设备不得进入「巡检异常」列
            var normalMatched = new Asset { SwNo = "BGX001", Status = "在用", DiscoveryCompare = "与台账一致" };
            var normalEmpty = new Asset { SwNo = "BGX002", Status = "在用", DiscoveryCompare = "" };
            Assert.False(MainViewModel.IsBoardAlertAsset(normalMatched));
            Assert.False(MainViewModel.IsBoardAlertAsset(normalEmpty));

            // 真实异常/维修/借出/配置漂移/硬件私拆设备必须进入「巡检异常」列
            Assert.True(MainViewModel.IsBoardAlertAsset(new Asset { SwNo = "BGX003", Status = "维修中" }));
            Assert.True(MainViewModel.IsBoardAlertAsset(new Asset { SwNo = "BGX004", Status = "借出" }));
            Assert.True(MainViewModel.IsBoardAlertAsset(new Asset { SwNo = "BGX005", Status = "在用", DiscoveryCompare = "疑似换机" }));
            Assert.True(MainViewModel.IsBoardAlertAsset(new Asset { SwNo = "BGX006", Status = "在用", DiscoveryCompare = "配置变化 (内存缩水)" }));
            Assert.True(MainViewModel.IsBoardAlertAsset(new Asset { SwNo = "BGX007", Status = "在用", DiscoveryCompare = "与台账不一致" }));
            Assert.True(MainViewModel.IsBoardAlertAsset(new Asset { SwNo = "BGX008", Status = "在用", DiscoveryCompare = "疑似硬件私拆" }));
        }

        [Fact]
        public void RiskLevelConverters_MatchWarningAndReturnTranslucentFrozenBrushes()
        {
            var bgConv = new RiskLevelBackgroundConverter();
            var fgConv = new RiskLevelForegroundConverter();

            var highBg = Assert.IsType<SolidColorBrush>(bgConv.Convert("高危阻断", typeof(Brush), null!, CultureInfo.InvariantCulture));
            var warnBg = Assert.IsType<SolidColorBrush>(bgConv.Convert("一般警告", typeof(Brush), null!, CultureInfo.InvariantCulture));
            var warnFg = Assert.IsType<SolidColorBrush>(fgConv.Convert("一般警告", typeof(Brush), null!, CultureInfo.InvariantCulture));

            Assert.True(highBg.IsFrozen);
            Assert.True(warnBg.IsFrozen);
            Assert.True(highBg.Color.A < 255); // 半透明以兼容浅色/深色双主题
            Assert.True(warnBg.Color.A < 255);
            Assert.NotEqual(highBg.Color, warnBg.Color);
            Assert.Equal(Color.FromRgb(0xD9, 0x77, 0x06), warnFg.Color);
        }
    }
}
