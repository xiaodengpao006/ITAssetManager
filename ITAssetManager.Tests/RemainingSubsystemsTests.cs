using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace ITAssetManager.Tests
{
    [Collection("CurrentUserSerial")]
    public class RemainingSubsystemsTests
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
        public async Task ConsumableRepository_AllMutators_FailClosed_AndValidateInputs()
        {
            var repo = new ConsumableRepository();

            foreach (var (user, role) in new[] { ("", ""), ("viewer1", "Auditor") })
            {
                await WithUserAsync(user, role, async () =>
                {
                    await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                        repo.SaveConsumableAsync(new Consumable { Name = "网线", CurrentStock = 5, SafeStock = 2 }));
                    await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                        repo.InboundAsync(1, 5, 10m, "IT", "补库"));
                    await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                        repo.OutboundAsync(1, 1, "张三", "研发部", "", "IT", "领用"));
                    await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                        repo.DeleteConsumableAsync(1));
                });
            }

            await WithUserAsync("admin1", "Admin", async () =>
            {
                await Assert.ThrowsAsync<ArgumentException>(() =>
                    repo.SaveConsumableAsync(new Consumable { Name = "  " }));
                await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
                    repo.SaveConsumableAsync(new Consumable { Name = "硒鼓", CurrentStock = -1 }));
                await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
                    repo.SaveConsumableAsync(new Consumable { Name = "硒鼓", SafeStock = -2 }));
                await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
                    repo.SaveConsumableAsync(new Consumable { Name = "硒鼓", UnitPrice = -5m }));
            });

            var lowItem = new Consumable { Name = "硒鼓", CurrentStock = 2, SafeStock = 5 };
            Assert.Equal("库存不足", lowItem.StockStatus);
            Assert.DoesNotContain("⚠", lowItem.StockStatus);

            var emptyItem = new Consumable { Name = "硒鼓", CurrentStock = 0, SafeStock = 5 };
            Assert.Equal("已缺货", emptyItem.StockStatus);
        }

        [Fact]
        public async Task UsbRepository_AndModels_FailClosed_AndZeroEmoji()
        {
            var repo = new UsbRepository();
            var sampleLogs = new List<UsbHistoryRecord>
            {
                new() { DeviceSerial = "SN-USB-001", DeviceName = "SanDisk Ultra" }
            };
            var sampleAuth = new AuthorizedUsbDevice
            {
                DeviceSerial = "SN-USB-001",
                DeviceName = "企业加密U盘"
            };

            await WithUserAsync("viewer1", "Auditor", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.BatchSaveUsbLogsAsync("SW-001", "PC-01", sampleLogs));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.SaveAuthorizedUsbDeviceAsync(sampleAuth, "viewer1"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.DeleteAuthorizedUsbDeviceAsync(1));
            });

            await WithUserAsync("helpdesk1", "Helpdesk", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.SaveAuthorizedUsbDeviceAsync(sampleAuth, "helpdesk1"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.DeleteAuthorizedUsbDeviceAsync(1));
            });

            var hdd = new UsbAuditRecord
            {
                DeviceName = "Seagate Portable HDD",
                DriveLetter = "E:",
                IsAuthorized = false,
                LastConnected = DateTime.Now
            };
            Assert.Equal("私人外来", hdd.StatusBadge);
            Assert.Equal("移动硬盘", hdd.StorageTypeCategory);
            Assert.True(hdd.IsLargeExternalDrive);
            Assert.Equal("近期活跃/在线", hdd.MountStateBadge);
            Assert.DoesNotContain("🚨", hdd.StatusBadge);
            Assert.DoesNotContain("💽", hdd.StorageTypeCategory);
            Assert.DoesNotContain("🟢", hdd.MountStateBadge);
        }

        [Fact]
        public async Task AssetRepository_ReutilizationAndSnapshot_FailClosed()
        {
            var repo = new AssetRepository();

            await WithUserAsync("viewer1", "Auditor", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.AllocateIdleAssetAsync("SW-001", "张三", "研发部", "viewer1"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.CaptureCurrentSnapshotAsync("viewer1"));
            });

            // 厂区管理员/服务台不可覆盖全网月度封账快照
            await WithUserAsync("helpdesk1", "Helpdesk", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.CaptureCurrentSnapshotAsync("helpdesk1"));
            });
        }

        [Fact]
        public async Task KnowledgeBaseRepository_AllMutators_FailClosed_AndZeroEmoji()
        {
            var repo = new KnowledgeBaseRepository();

            await WithUserAsync("viewer1", "Auditor", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.SaveArticleAsync(new KnowledgeArticle { Title = "测试手册" }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.SaveAttachmentAsync(1, "fix.reg", new byte[] { 1, 2 }, "viewer1"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.DeleteAttachmentAsync(1));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.AddNoteAsync(1, "viewer1", "测试评论"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.DeleteNoteAsync(1));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.CreateRevisionSnapshotAsync(1, "标题", "[]", "摘要", "viewer1"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.RollbackToRevisionAsync(1, 1, "viewer1"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.DeleteArticleAsync(1));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.DeleteKnowledgeAsync("1"));
            });

            var art = new KnowledgeArticle
            {
                Steps = new List<KnowledgeStepItem>
                {
                    new() { ImageBase64 = "img1" },
                    new() { ImageBase64 = "img2" },
                    new() { ImageBase64 = "img3" }
                }
            };
            Assert.Equal("3图", art.ImageBadge);
            var att = new KnowledgeAttachmentItem { FileName = "fix.reg" };
            Assert.Equal("REG", att.FileIcon);
        }

        [Fact]
        public async Task AssetStatusRepository_AllMutators_FailClosed()
        {
            var repo = new AssetStatusRepository();

            await WithUserAsync("viewer1", "Auditor", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.SavePolicyAsync(new AssetStatusPolicy()));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.ResolveRecommendationsByTicketAsync(1, true, "viewer1"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.RecordStatusAuditLogAsync("SW-001", "在用", "闲置", "Manual", "原因", 90, "viewer1"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.AddRecommendationAsync(new StatusRecommendationItem { SwNo = "SW-001" }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.ApproveRecommendationAsync(1, "viewer1"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.DismissRecommendationAsync(1, "viewer1"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.BatchSetIsolatedModeAsync(new List<int> { 1 }, "viewer1"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.ExecuteZeroTouchActivationAsync("SW-001", "闲置", "alice", "10.0.0.1", true, "IT"));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.TryAutoCloseRepairAsync("SW-001", "IT"));
            });

            // 普通运维不可修改自动化治理规则策略（需 Admin）
            await WithUserAsync("helpdesk1", "Helpdesk", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.SavePolicyAsync(new AssetStatusPolicy()));
            });
        }

        [Fact]
        public async Task ClassificationRepository_AllMutators_FailClosed()
        {
            var repo = new ClassificationRepository();

            await WithUserAsync("viewer1", "Auditor", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.SyncStandardSubnetZoneRulesAsync());
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.SaveRuleAsync(new ClassificationRule { RuleName = "规则1" }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.DeleteRuleAsync(1));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.SaveSubnetRuleAsync(new SubnetZoneRule { SubnetCidr = "10.0.0.0/24" }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.DeleteSubnetRuleAsync(1));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.ApplyClassificationBatchAsync(new List<ClassificationChangeItem>(), "viewer1"));
            });

            await WithUserAsync("helpdesk1", "Helpdesk", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.SaveRuleAsync(new ClassificationRule { RuleName = "规则1" }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.DeleteRuleAsync(1));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.SaveSubnetRuleAsync(new SubnetZoneRule { SubnetCidr = "10.0.0.0/24" }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.DeleteSubnetRuleAsync(1));
            });
        }

        [Fact]
        public async Task UserRepository_Hardening_BlocksEmptyAuthSelfDeleteAndInvalidRole()
        {
            var repo = new UserRepository();

            // 未登录空用户名绕过防护
            await WithUserAsync("", "", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.ChangePasswordAsync("", "NewPass123!"));
            });

            // 跨账号改密防护与密码长度校验
            await WithUserAsync("alice", "User", async () =>
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    repo.ChangePasswordAsync("bob", "NewPass123!"));
                await Assert.ThrowsAsync<ArgumentException>(() =>
                    repo.ChangePasswordAsync("alice", "123"));
            });

            // 管理员自删 / 自降级 / 非法角色拦截
            await WithUserAsync("admin1", "SuperAdmin", async () =>
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    repo.DeleteUserAsync("admin1"));
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    repo.UpdateUserAsync("admin1", "管理员", "User"));
                await Assert.ThrowsAsync<ArgumentException>(() =>
                    repo.UpdateUserAsync("bob", "张三", "SuperHacker"));
                await Assert.ThrowsAsync<ArgumentException>(() =>
                    repo.AddUserAsync("newuser", "123", "新用户", "User"));
                await Assert.ThrowsAsync<ArgumentException>(() =>
                    repo.AddUserAsync("newuser", "Valid123!", "新用户", "SuperHacker"));
            });

            Assert.True(UserRepository.IsAdminRole("Admin"));
            Assert.True(UserRepository.IsAdminRole("SuperAdmin"));
            Assert.True(UserRepository.IsAdminRole("System"));
            Assert.False(UserRepository.IsAdminRole("Helpdesk"));
            Assert.False(UserRepository.IsAdminRole("Auditor"));
        }
    }
}
