using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using ITAssetManager;
using ITAssetManager.Wpf;
using ITAssetManager.Wpf.Converters;
using ITAssetManager.Wpf.Services;
using ITAssetManager.Wpf.Utils;
using ITAssetManager.Wpf.ViewModels;
using Xunit;

namespace ITAssetManager.Tests
{
    public sealed class SecurityAndCryptoTests
    {
        [Fact]
        public void CryptoHelper_HashPassword_Uses600kVersionedFormatAndVerifies()
        {
            string h1 = CryptoHelper.HashPassword("Str0ng!Pass#2026");
            string h2 = CryptoHelper.HashPassword("Str0ng!Pass#2026");

            Assert.StartsWith("PBKDF2$600000$", h1, StringComparison.Ordinal);
            Assert.NotEqual(h1, h2); // 随机盐防彩虹表
            Assert.True(CryptoHelper.VerifyPassword("Str0ng!Pass#2026", h1));
            Assert.False(CryptoHelper.VerifyPassword("WrongPassword", h1));
            Assert.False(CryptoHelper.NeedsRehash(h1));
        }

        [Fact]
        public void CryptoHelper_VerifyPassword_SupportsLegacy100kAndFlagsNeedsRehash()
        {
            byte[] salt = new byte[16];
            RandomNumberGenerator.Fill(salt);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2("LegacyPass!", salt, 100_000, HashAlgorithmName.SHA256, 32);
            string legacy3Part = $"PBKDF2${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";

            Assert.True(CryptoHelper.VerifyPassword("LegacyPass!", legacy3Part));
            Assert.False(CryptoHelper.VerifyPassword("OtherPass", legacy3Part));
            Assert.True(CryptoHelper.NeedsRehash(legacy3Part));
        }

        [Theory]
        [InlineData("PBKDF2$10$AAAA$BBBB")]          // 迭代次数低于下限
        [InlineData("PBKDF2$99999999$AAAA$BBBB")]    // 迭代次数高于上限
        [InlineData("PBKDF2$600000$notbase64!$***")] // 非法 Base64
        [InlineData("PBKDF2$600000$AAAA$BBBB")]      // 盐/哈希长度不合法
        [InlineData("PBKDF2$onlyTwo")]               // 段数不合法
        public void CryptoHelper_VerifyPassword_RejectsMalformedHashes(string malformed)
        {
            Assert.False(CryptoHelper.VerifyPassword("anything", malformed));
        }

        [Fact]
        public void CryptoHelper_AesRoundtrip_Succeeds()
        {
            const string plain = "Server=10.0.0.1;Database=ITAssetDb;User Id=sa;";
            string cipher = CryptoHelper.Encrypt(plain);

            Assert.NotEqual(plain, cipher);
            Assert.Equal(plain, CryptoHelper.Decrypt(cipher));
        }

        [Theory]
        [InlineData("false", true, false)]
        [InlineData("0", false, false)]
        [InlineData("true", true, true)]
        [InlineData("1", false, true)]
        [InlineData("", true, false)]   // 有 App.config 密文配置时默认禁明文覆写
        [InlineData(null, true, false)]
        [InlineData("", false, true)]   // 无 App.config 的独立测试/服务端回退允许
        public void SqlHelper_EvaluatePlaintextOverrideFlag_MatchesPolicy(
            string? rawSetting, bool hasConfiguredDbConnStr, bool expected)
        {
            Assert.Equal(expected, SqlHelper.EvaluatePlaintextOverrideFlag(rawSetting, hasConfiguredDbConnStr));
        }

        [Fact]
        public void LapsAndAd_EscapeLdapFilter_EscapesRfc4515SpecialCharsIncludingNull()
        {
            const string payload = "admin*)(|(cn=\\test\0";
            const string expected = @"admin\2a\29\28|\28cn=\5ctest\00";

            Assert.Equal(expected, LapsCredentialService.EscapeLdapFilterValue(payload));
            Assert.Equal(expected, AdDirectoryService.EscapeLdap(payload));
        }

        [Theory]
        [InlineData("PC-FIN-001", true)]
        [InlineData("SRV_APP_01", true)]
        [InlineData("PC*)(|(objectClass=*)", false)]
        [InlineData("host;whoami", false)]
        [InlineData("", false)]
        public void LapsCredentialService_IsValidHostToken_FiltersInjection(string host, bool expected)
        {
            Assert.Equal(expected, LapsCredentialService.IsValidHostToken(host));
        }

        [Theory]
        [InlineData("https://qyapi.weixin.qq.com/cgi-bin/webhook/send?key=abc", "WeCom", true)]
        [InlineData("https://open.feishu.cn/open-apis/bot/v2/hook/abc", "Feishu", true)]
        [InlineData("https://oapi.dingtalk.com/robot/send?access_token=abc", "DingTalk", true)]
        [InlineData("http://qyapi.weixin.qq.com/cgi-bin/webhook/send?key=abc", "WeCom", false)] // 明文 HTTP 拒绝
        [InlineData("https://evil.example.com/hook", "WeCom", false)]                             // 渠道域名白名单拒绝
        [InlineData("https://localhost/hook", "Custom", false)]                                   // Loopback SSRF 拒绝
        [InlineData("https://127.0.0.1/hook", "Custom", false)]                                   // 127.0.0.1 拒绝
        [InlineData("https://169.254.169.254/latest/meta-data/", "Custom", false)]                // 云元数据 SSRF 拒绝
        [InlineData("file:///C:/Windows/win.ini", "Custom", false)]                               // 非 HTTPS 协议拒绝
        public void WebhookNotificationService_IsSafeWebhookUrl_BlocksSsrfAndHttp(
            string url, string channel, bool expected)
        {
            Assert.Equal(expected, WebhookNotificationService.IsSafeWebhookUrl(url, channel));
        }

        [Fact]
        public void AssetHandoverDocumentGenerator_HtmlEncodesXssPayloads()
        {
            var assets = new List<Asset>
            {
                new Asset
                {
                    SwNo = "SW<script>alert(1)</script>",
                    AssetName = "Laptop\"><img src=x onerror=alert(2)>",
                    OwnerName = "<b>Alice</b>",
                    Department = "IT & Security",
                    DeviceType = "笔记本电脑",
                    Brand = "Lenovo",
                    Model = "ThinkPad",
                    HostSN = "SN'001"
                }
            };

            string filePath = AssetHandoverDocumentGenerator.GenerateHandoverDocument(
                assets,
                docType: "领用",
                recipientName: "<script>evil()</script>",
                department: "R&D <Lab>",
                operatorName: "Admin & Co",
                remark: "<img src=1 onerror=alert(9)>");

            try
            {
                string html = File.ReadAllText(filePath, Encoding.UTF8);
                Assert.DoesNotContain("<script>alert(1)</script>", html, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("<script>evil()</script>", html, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("<img src=x onerror=alert(2)>", html, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("<img src=1 onerror=alert(9)>", html, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("&lt;script&gt;evil()&lt;/script&gt;", html, StringComparison.Ordinal);
                Assert.Contains("R&amp;D &lt;Lab&gt;", html, StringComparison.Ordinal);
            }
            finally
            {
                if (File.Exists(filePath)) File.Delete(filePath);
            }
        }
    }

    [Collection("CurrentUserSerial")]
    public sealed class CurrentUserAndLoggerTests
    {
        [Fact]
        public void CurrentUser_FailClosedWhenEmptyOrRegularUser_AndPassesForAdminAndSystem()
        {
            try
            {
                CurrentUser.Reset();
                Assert.False(CurrentUser.IsAdmin);
                Assert.False(CurrentUser.CanEditAssets);
                Assert.Throws<UnauthorizedAccessException>(() => CurrentUser.EnsureAdmin("删除用户"));
                Assert.Throws<UnauthorizedAccessException>(() => CurrentUser.EnsureCanEdit("修改资产"));

                CurrentUser.Role = "User";
                Assert.False(CurrentUser.IsAdmin);
                Assert.False(CurrentUser.CanEditAssets);
                Assert.Throws<UnauthorizedAccessException>(() => CurrentUser.EnsureAdmin("删除用户"));
                Assert.Throws<UnauthorizedAccessException>(() => CurrentUser.EnsureCanEdit("修改资产"));

                CurrentUser.Role = "SiteAdmin";
                CurrentUser.AssignedSite = "苏州工厂";
                Assert.False(CurrentUser.IsAdmin);
                Assert.True(CurrentUser.CanEditAssets);
                Assert.Equal("苏州工厂", CurrentUser.ScopedSite);
                CurrentUser.EnsureCanEdit("站点编辑");
                Assert.Throws<UnauthorizedAccessException>(() => CurrentUser.EnsureAdmin("全局配置"));

                CurrentUser.Role = "Admin";
                Assert.True(CurrentUser.IsAdmin);
                Assert.True(CurrentUser.CanEditAssets);
                Assert.Equal(string.Empty, CurrentUser.ScopedSite);
                CurrentUser.EnsureAdmin("全局配置");

                CurrentUser.Role = "System";
                Assert.True(CurrentUser.IsAdmin);
                Assert.True(CurrentUser.CanEditAssets);
                CurrentUser.EnsureAdmin("服务端任务");
            }
            finally
            {
                CurrentUser.Reset();
            }
        }

        [Fact]
        public void AppLogger_ErrorPreservesInnerExceptionAndFlushesImmediately()
        {
            string marker = "XUNIT_INNER_EX_" + Guid.NewGuid().ToString("N");
            var inner = new InvalidOperationException("INNER_" + marker);
            var outer = new ApplicationException("OUTER_" + marker, inner);

            AppLogger.Error("UnitTest_" + marker, outer);

            Assert.True(File.Exists(AppLogger.LogFilePath));
            using var fs = new FileStream(AppLogger.LogFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs, Encoding.UTF8);
            string content = sr.ReadToEnd();
            Assert.Contains("OUTER_" + marker, content, StringComparison.Ordinal);
            Assert.Contains("INNER_" + marker, content, StringComparison.Ordinal);
        }
    }

    public sealed class WpfCollectionsConvertersAndVmTests
    {
        [Fact]
        public void ObservableRangeCollection_ReplaceAll_SelfReferenceAndDeferredLinqSafeWithSingleReset()
        {
            var col = new ObservableRangeCollection<int> { 1, 2, 3, 4 };
            int resetEvents = 0;
            col.CollectionChanged += (_, e) =>
            {
                if (e.Action == NotifyCollectionChangedAction.Reset) resetEvents++;
            };

            // 自引用与延迟 LINQ 过滤：若不先快照即 Clear() 会导致集合变空
            col.ReplaceAll(col.Where(x => x % 2 == 0));

            Assert.Equal(new[] { 2, 4 }, col.ToArray());
            Assert.Equal(1, resetEvents);

            col.AddRange(new[] { 6, 8 });
            Assert.Equal(new[] { 2, 4, 6, 8 }, col.ToArray());
            Assert.Equal(2, resetEvents);
        }

        [Fact]
        public void ChartRenderer_RenderPie_HandlesZeroTotalsAndMismatchedCountsSafely()
        {
            var plot = new ScottPlot.Plot();
            ChartRenderer.RenderPie(plot, new List<string> { "A", "B" }, new List<double> { 0, 0 });
            ChartRenderer.RenderPie(plot, new List<string> { "A", "B", "C" }, new List<double> { 10 });
            ChartRenderer.RenderPie(plot, new List<string>(), new List<double>());

            var normalPlot = new ScottPlot.Plot();
            ChartRenderer.RenderPie(normalPlot, new List<string> { "在用", "闲置" }, new List<double> { 6, 4 });
            Assert.NotEmpty(normalPlot.GetPlottables());
        }

        [Fact]
        public void HexToBrushConverter_ReturnsCachedFrozenBrushAndFallback()
        {
            var conv = new HexToBrushConverter();
            var b1 = Assert.IsType<SolidColorBrush>(conv.Convert("#2563EB", typeof(Brush), null!, CultureInfo.InvariantCulture));
            var b2 = Assert.IsType<SolidColorBrush>(conv.Convert("#2563eb", typeof(Brush), null!, CultureInfo.InvariantCulture));
            var fallback = Assert.IsType<SolidColorBrush>(conv.Convert("not-a-color", typeof(Brush), null!, CultureInfo.InvariantCulture));

            Assert.True(b1.IsFrozen);
            Assert.Same(b1, b2);
            Assert.True(fallback.IsFrozen);
        }

        [Fact]
        public void HeartbeatsToSparklineConverter_ReturnsFrozenPointCollection()
        {
            var conv = new HeartbeatsToSparklineConverter();
            var ticks = new[]
            {
                new HeartbeatTick { IsUp = true, LatencyMs = 12 },
                new HeartbeatTick { IsUp = true, LatencyMs = 45 },
                new HeartbeatTick { IsUp = false, LatencyMs = 0 }
            };

            var empty = Assert.IsType<PointCollection>(conv.Convert(Array.Empty<HeartbeatTick>(), typeof(PointCollection), null!, CultureInfo.InvariantCulture));
            var single = Assert.IsType<PointCollection>(conv.Convert(ticks.Take(1), typeof(PointCollection), null!, CultureInfo.InvariantCulture));
            var multi = Assert.IsType<PointCollection>(conv.Convert(ticks, typeof(PointCollection), null!, CultureInfo.InvariantCulture));

            Assert.True(empty.IsFrozen);
            Assert.True(single.IsFrozen);
            Assert.True(multi.IsFrozen);
            Assert.Equal(3, multi.Count);
        }

        [Fact]
        public void AssetEditViewModel_BuyDateRaisesDepreciationNotificationsAndCancelReturnsFalse()
        {
            var vm = new AssetEditViewModel();
            var changed = new List<string>();
            vm.PropertyChanged += (_, e) =>
            {
                if (!string.IsNullOrEmpty(e.PropertyName)) changed.Add(e.PropertyName);
            };

            vm.BuyPrice = 10000m;
            changed.Clear();
            vm.BuyDate = DateTime.Today.AddYears(-2);

            Assert.Contains(nameof(AssetEditViewModel.AccumulatedDepreciationDisplay), changed);
            Assert.Contains(nameof(AssetEditViewModel.NetBookValueDisplay), changed);

            bool? closeResult = null;
            vm.RequestClose += saved => closeResult = saved;
            vm.CancelCommand.Execute(null);
            Assert.Equal(false, closeResult);
        }
    }
}
