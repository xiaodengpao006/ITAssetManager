using System;
using System.Collections.Generic;
using System.Net;
using ITAssetManager;
using Xunit;

namespace ITAssetManager.Tests
{
    public class DiscoverySubsystemTests
    {
        // ==================== LanScanner 清洗 / 去重 / 边界防溢出 ====================

        [Theory]
        [InlineData("10.10.1.5 [Dell] (PC-001)", "10.10.1.5")]
        [InlineData("10.10.1.5 [Dell]", "10.10.1.5")]
        [InlineData("10.10.1.5 (PC-001)", "10.10.1.5")]
        [InlineData("XIAODENGPAO（本机）", "XIAODENGPAO")]
        [InlineData("10.10.1.8 【华为】 （核心交换机）", "10.10.1.8")]
        [InlineData("  192.168.1.20  ", "192.168.1.20")]
        public void CleanHostLine_StripsVendorBracketsAndParentheses(string raw, string expected)
        {
            Assert.Equal(expected, LanScanner.CleanHostLine(raw));
        }

        [Fact]
        public void MergeHostLines_DeduplicatesByCleanedHost()
        {
            var existing = new[] { "10.10.1.5", "10.10.1.6 (OLD-NAME)" };
            var groups = new List<(string Subnet, List<LanScanEntry> Hosts)>
            {
                ("10.10.1.0/24", new List<LanScanEntry>
                {
                    new() { Ip = "10.10.1.5", Vendor = "Dell", DnsName = "PC-05" },
                    new() { Ip = "10.10.1.6", Vendor = "HP", DnsName = "PC-06" },
                    new() { Ip = "10.10.1.7", Vendor = "Lenovo", DnsName = "PC-07" }
                })
            };

            var merged = LanScanner.MergeHostLines(existing, groups, includeArpOnly: false);

            Assert.Equal(3, merged.Count);
            Assert.Equal("10.10.1.5", merged[0]);
            Assert.Equal("10.10.1.6 (OLD-NAME)", merged[1]);
            Assert.Equal("10.10.1.7 [Lenovo] (PC-07)", merged[2]);
        }

        [Fact]
        public void EnumerateRange_NearUInt32Max_DoesNotOverflowOrHang()
        {
            var start = IPAddress.Parse("255.255.255.252");
            var end = IPAddress.Parse("255.255.255.255");

            var list = LanScanner.EnumerateRange(start, end, maxHosts: 1024);

            Assert.Equal(4, list.Count);
            Assert.Equal("255.255.255.252", list[0].ToString());
            Assert.Equal("255.255.255.255", list[3].ToString());
            Assert.Empty(LanScanner.EnumerateRange(start, end, maxHosts: 0));
        }

        // ==================== AssetDiscoveryService 认证分类与脚本注入防护 ====================

        [Theory]
        [InlineData("用户名或密码错误，请检查凭据设置")]
        [InlineData("权限不足（当前账号需对目标机有管理员权限）")]
        [InlineData("SSH 鉴权失败：Permission denied (password)")]
        [InlineData("SSH 采集失败：Authentication failed")]
        [InlineData("0x80070005 Access is denied")]
        public void ClassifyFailure_RecognizesFriendlyAndSshAuthFailures(string errorMessage)
        {
            Assert.Equal(AssetDiscoveryService.FailureAccessDenied, AssetDiscoveryService.ClassifyFailure(errorMessage));
        }

        [Fact]
        public void BuildWmiEnableScriptForHosts_BlocksBatchMetacharacterInjection()
        {
            string script = AssetDiscoveryService.BuildWmiEnableScriptForHosts(new[]
            {
                "10.10.1.5 [Dell]",
                "10.10.1.6 & calc.exe",
                "10.10.1.7\r\nwhoami"
            });

            Assert.Contains("10.10.1.5", script);
            Assert.DoesNotContain("calc.exe", script);
            Assert.DoesNotContain("whoami", script);
        }

        // ==================== SnmpDiscoveryService BER 结构解析与防误判 ====================

        [Fact]
        public void SnmpParseValue_RejectsNoSuchObjectAndErrorStatus()
        {
            // SNMPv2c GetResponse with ErrorStatus = 2 (noSuchName)
            byte[] errorResp =
            {
                0x30, 0x22,
                  0x02, 0x01, 0x01,
                  0x04, 0x06, (byte)'p', (byte)'u', (byte)'b', (byte)'l', (byte)'i', (byte)'c',
                  0xA2, 0x15,
                    0x02, 0x01, 0x01,
                    0x02, 0x01, 0x02, // ErrorStatus = 2
                    0x02, 0x01, 0x01,
                    0x30, 0x0A,
                      0x30, 0x08,
                        0x06, 0x04, 0x2B, 0x06, 0x01, 0x02,
                        0x05, 0x00
            };
            Assert.Null(SnmpDiscoveryService.ParseSnmpValue(errorResp));

            // SNMPv2c GetResponse with ErrorStatus = 0 but value tag = 0x80 (noSuchObject)
            byte[] noSuchObjResp =
            {
                0x30, 0x22,
                  0x02, 0x01, 0x01,
                  0x04, 0x06, (byte)'p', (byte)'u', (byte)'b', (byte)'l', (byte)'i', (byte)'c',
                  0xA2, 0x15,
                    0x02, 0x01, 0x01,
                    0x02, 0x01, 0x00,
                    0x02, 0x01, 0x00,
                    0x30, 0x0A,
                      0x30, 0x08,
                        0x06, 0x04, 0x2B, 0x06, 0x01, 0x02,
                        0x80, 0x00
            };
            Assert.Null(SnmpDiscoveryService.ParseSnmpValue(noSuchObjResp));
        }

        [Fact]
        public void SnmpParseValue_HandlesCommunityContaining0xA2Byte()
        {
            // Community bytes include 0xA2; structural BER parser must skip community and decode "H3C"
            byte[] validResp =
            {
                0x30, 0x22,
                  0x02, 0x01, 0x01,
                  0x04, 0x03, 0x61, 0xA2, 0x62, // community contains 0xA2!
                  0xA2, 0x18,
                    0x02, 0x01, 0x07,
                    0x02, 0x01, 0x00,
                    0x02, 0x01, 0x00,
                    0x30, 0x0D,
                      0x30, 0x0B,
                        0x06, 0x04, 0x2B, 0x06, 0x01, 0x02,
                        0x04, 0x03, (byte)'H', (byte)'3', (byte)'C'
            };
            Assert.Equal("H3C", SnmpDiscoveryService.ParseSnmpValue(validResp));
        }

        // ==================== AssetReconciliationEngine 多维对账防误报 ====================

        [Fact]
        public void Reconciliation_IgnoresDummyUuidAndVirtualMacs()
        {
            var existing = new List<Asset>
            {
                new()
                {
                    SwNo = "SW001",
                    HostName = "PC-A",
                    MacAddress = "00:15:5D:01:02:03", // Hyper-V virtual MAC
                    Remark = "UUID: 00000000-0000-0000-0000-000000000000"
                }
            };
            var disc = new MachineDiscoveryResult
            {
                Host = "10.10.1.99",
                HostName = "PC-B",
                MacAddress = "00:15:5D:01:02:03",
                DeviceUuid = "00000000-0000-0000-0000-000000000000"
            };

            var rec = AssetReconciliationEngine.Reconcile(disc, existing);

            Assert.Equal(AssetReconciliationEngine.ReconciliationStatus.ShadowIT, rec.Status);
            Assert.True(rec.MatchScore < 70);
        }

        [Fact]
        public void Reconciliation_NoFalseCpuOrMemoryDriftOnFormattedSpecs()
        {
            var existing = new List<Asset>
            {
                new()
                {
                    SwNo = "SW100",
                    HostSN = "SN987654321",
                    HostName = "DEV-01",
                    IPAddress = "10.10.1.10",
                    RAM = "16 GB",
                    Processor = "Intel(R) Core(TM) i7-12700 @ 2.10GHz"
                }
            };
            var disc = new MachineDiscoveryResult
            {
                Host = "10.10.1.10",
                HostSN = "SN987654321",
                HostName = "DEV-01",
                IPAddress = "10.10.1.10",
                RAM = "16 GB DDR4 (2×8GB 3200MHz)",
                Processor = "Intel(R) Core(TM) i7-12700（12核20线程）",
                IsUnauthorizedDowngrade = true,
                HardwareChange = "stale"
            };

            var rec = AssetReconciliationEngine.Reconcile(disc, existing);

            Assert.Equal(AssetReconciliationEngine.ReconciliationStatus.MatchAndConsistent, rec.Status);
            Assert.False(rec.IsUnauthorizedDowngrade);
            Assert.False(disc.IsUnauthorizedDowngrade);
            Assert.Equal(string.Empty, disc.HardwareChange);
        }

        // ==================== NetworkFingerprintService 词边界防误分类 ====================

        [Fact]
        public void NetworkFingerprint_WordBoundariesPreventFalseRouterOrApClassification()
        {
            var ldapFp = new NetworkDeviceFingerprint { Ip = "10.10.1.20", DeviceName = "LDAP01" };
            NetworkFingerprintService.ClassifyDevice(ldapFp, new HashSet<int> { 22 }, null, "Linux Server", "", "LDAP01");
            Assert.NotEqual("无线AP", ldapFp.DeviceType);

            var srvFp = new NetworkDeviceFingerprint { Ip = "10.10.1.21", DeviceName = "server01" };
            NetworkFingerprintService.ClassifyDevice(srvFp, new HashSet<int> { 22 }, null, "Ubuntu", "", "server01");
            Assert.NotEqual("路由器", srvFp.DeviceType);

            var printerFp = new NetworkDeviceFingerprint { Ip = "10.10.1.30", DeviceName = "PRN-HP-01" };
            NetworkFingerprintService.ClassifyDevice(printerFp, new HashSet<int> { 80, 9100 }, null, "HP LaserJet Pro", "", "PRN-HP-01");
            Assert.Equal("网络打印机", printerFp.DeviceType);
            Assert.False(printerFp.IsTerminalPc);
        }
    }
}
