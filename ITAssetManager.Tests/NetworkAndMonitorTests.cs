using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using ITAssetManager.Wpf;
using ITAssetManager.Wpf.Services;
using Lextm.SharpSnmpLib;
using Xunit;

namespace ITAssetManager.Tests
{
    [Collection("CurrentUserSerial")]
    public class NetworkAndMonitorTests
    {
        [Fact]
        public void SwitchSnmp_ParseTables_ExtractsIfTable_IfXTable64Bit_AndBridgeFdbMacs()
        {
            var portMap = new Dictionary<int, SwitchPortItem>();

            // RFC 2863 ifTable: 1.3.6.1.2.1.2.2.1.{field}.{ifIndex} (11 arcs)
            var ifVars = new List<Variable>
            {
                new(new ObjectIdentifier("1.3.6.1.2.1.2.2.1.2.10101"), new OctetString("GigabitEthernet1/0/1")),
                new(new ObjectIdentifier("1.3.6.1.2.1.2.2.1.3.10101"), new Integer32(6)),     // ethernetCsmacd
                new(new ObjectIdentifier("1.3.6.1.2.1.2.2.1.7.10101"), new Integer32(1)),     // admin UP
                new(new ObjectIdentifier("1.3.6.1.2.1.2.2.1.8.10101"), new Integer32(1)),     // oper UP
                new(new ObjectIdentifier("1.3.6.1.2.1.2.2.1.14.10101"), new Counter32(3)),    // inErrors
                new(new ObjectIdentifier("1.3.6.1.2.1.2.2.1.2.24"), new OctetString("lo0")),
                new(new ObjectIdentifier("1.3.6.1.2.1.2.2.1.3.24"), new Integer32(24))        // softwareLoopback
            };

            SwitchSnmpService.ParseIfTable(ifVars, portMap);

            Assert.Equal(2, portMap.Count);
            Assert.True(portMap[10101].IsUp);
            Assert.True(portMap[10101].IsPhysical);
            Assert.Equal(3, portMap[10101].InErrors);
            Assert.False(portMap[24].IsPhysical);

            // RFC 2863 ifXTable: 1.3.6.1.2.1.31.1.1.1.{field}.{ifIndex} (12 arcs)
            var ifXVars = new List<Variable>
            {
                new(new ObjectIdentifier("1.3.6.1.2.1.31.1.1.1.1.10101"), new OctetString("GE1/0/1")),
                new(new ObjectIdentifier("1.3.6.1.2.1.31.1.1.1.6.10101"), new Counter64(5_000_000_000UL)),
                new(new ObjectIdentifier("1.3.6.1.2.1.31.1.1.1.10.10101"), new Counter64(8_000_000_000UL)),
                new(new ObjectIdentifier("1.3.6.1.2.1.31.1.1.1.15.10101"), new Gauge32(1000)),
                new(new ObjectIdentifier("1.3.6.1.2.1.31.1.1.1.18.10101"), new OctetString("Uplink-Core")),
                // Loopback ifName must NOT re-enable IsPhysical when ifType==24
                new(new ObjectIdentifier("1.3.6.1.2.1.31.1.1.1.1.24"), new OctetString("CustomInternal0"))
            };

            SwitchSnmpService.ParseIfXTable(ifXVars, portMap);

            Assert.Equal("GE1/0/1", portMap[10101].PortName);
            Assert.Equal(5_000_000_000L, portMap[10101].InBytes);
            Assert.Equal(8_000_000_000L, portMap[10101].OutBytes);
            Assert.Equal("Uplink-Core", portMap[10101].Alias);
            Assert.Equal(1_000_000_000L, portMap[10101].SpeedBps);
            Assert.False(portMap[24].IsPhysical);

            // Bridge-MIB dot1dTpFdbPort: 1.3.6.1.2.1.17.4.3.1.2.{m1..m6} (17 arcs)
            var fdbVars = new List<Variable>
            {
                new(new ObjectIdentifier("1.3.6.1.2.1.17.4.3.1.2.0.26.43.60.77.94"), new Integer32(1))
            };
            var bridgeMap = new Dictionary<int, int> { [1] = 10101 };

            SwitchSnmpService.ParseBridgeFdbTable(fdbVars, bridgeMap, portMap);

            Assert.Equal("00:1A:2B:3C:4D:5E", portMap[10101].ConnectedMac);
        }

        [Fact]
        public void PrinterSnmp_ParseTables_PreservesAllCmykSuppliesTraysAndWasteBoxSemantics()
        {
            var data = new PrinterSnmpData();
            // RFC 3805 double-indexed (hrDeviceIndex=1, supplyIndex=1..5)
            var supplyVars = new List<Variable>
            {
                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.4.1.1"), new Integer32(3)), // consumed
                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.6.1.1"), new OctetString("Black Toner")),
                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.8.1.1"), new Integer32(100)),
                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.9.1.1"), new Integer32(80)),

                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.4.1.2"), new Integer32(3)),
                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.6.1.2"), new OctetString("Cyan Toner")),
                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.8.1.2"), new Integer32(100)),
                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.9.1.2"), new Integer32(10)),

                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.4.1.3"), new Integer32(4)), // receptacle (waste box)
                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.5.1.3"), new Integer32(4)),
                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.6.1.3"), new OctetString("Waste Toner Box")),
                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.8.1.3"), new Integer32(100)),
                new(new ObjectIdentifier("1.3.6.1.2.1.43.11.1.1.9.1.3"), new Integer32(0)) // brand new empty waste box
            };

            PrinterSnmpService.ParseSuppliesTable(supplyVars, data);

            Assert.Equal(3, data.Supplies.Count);
            Assert.Equal(80, data.Supplies[0].Percent);
            Assert.False(data.Supplies[0].IsLow);
            Assert.True(data.Supplies[1].IsLow);

            // Empty waste box (0% full) must NOT trigger low/empty failure
            var waste = data.Supplies[2];
            Assert.True(waste.IsReceptacle);
            Assert.False(waste.IsLow);
            Assert.False(waste.IsEmpty);

            // 2 trays under hrDeviceIndex=1
            var trayVars = new List<Variable>
            {
                new(new ObjectIdentifier("1.3.6.1.2.1.43.8.2.1.18.1.1"), new OctetString("Tray 1")),
                new(new ObjectIdentifier("1.3.6.1.2.1.43.8.2.1.9.1.1"), new Integer32(-3)),
                new(new ObjectIdentifier("1.3.6.1.2.1.43.8.2.1.18.1.2"), new OctetString("Tray 2")),
                new(new ObjectIdentifier("1.3.6.1.2.1.43.8.2.1.9.1.2"), new Integer32(0))
            };
            PrinterSnmpService.ParseInputTable(trayVars, data);

            Assert.Equal(2, data.Trays.Count);
            Assert.Equal("纸量充足", data.Trays[0].StatusText);
            Assert.Equal("缺纸", data.Trays[1].StatusText);

            // RFC 2790 2-byte error bitmap
            PrinterSnmpService.ParseErrorStates(new OctetString(new byte[] { 0x04, 0x08 }), data);
            Assert.Contains(data.Alerts, a => a.Contains("卡纸"));
            Assert.Contains(data.Alerts, a => a.Contains("出纸盘已满"));
        }

        [Fact]
        public async Task NetworkDiagnostics_EmptyHostDoesNotSelfPing_AndFirstIpHandlesDelimiters()
        {
            var res = await NetworkDiagnosticsService.CheckAsync("   ", new[] { 80 });
            Assert.False(res.Online);
            Assert.False(res.DnsOk);
            Assert.Empty(res.Ports);

            Assert.Equal("192.168.10.5", NetworkDiagnosticsService.FirstIp("192.168.10.5/24; 10.0.0.1"));
            Assert.Equal("10.1.2.3", NetworkDiagnosticsService.FirstIp("DHCP, 10.1.2.3:8080"));
            Assert.Equal(string.Empty, NetworkDiagnosticsService.FirstIp("未分配"));
        }

        [Fact]
        public async Task NetworkTopology_ConnectsAll4Tiers_HandlesDuplicateSwNo_AndPreservesOfflineLinks()
        {
            var devices = new List<NetworkDeviceTarget>
            {
                new() { SwNo = "CORE-1", AssetName = "核心交换机", DeviceType = "交换机", IpAddress = "", NetStatus = "在线" },
                new() { SwNo = "AGG-1", AssetName = "汇聚交换机", DeviceType = "交换机", IpAddress = "", NetStatus = "在线" },
                new() { SwNo = "ACC-1", AssetName = "1F接入交换机", DeviceType = "交换机", IpAddress = "", NetStatus = "离线" },
                new() { SwNo = "PRN-1", AssetName = "财务打印机", DeviceType = "打印机", IpAddress = "", NetStatus = "在线" },
                new() { SwNo = "PRN-1", AssetName = "重复编号测试", DeviceType = "打印机", IpAddress = "", NetStatus = "在线" }
            };

            var graph = await NetworkTopologyService.BuildTopologyGraphAsync(devices, 1200, 700);

            Assert.Equal(5, graph.Nodes.Count);
            Assert.Contains(graph.Links, l => l.SourceSwNo == "CORE-1" && l.TargetSwNo == "AGG-1");
            Assert.Contains(graph.Links, l => l.SourceSwNo == "AGG-1" && l.TargetSwNo == "ACC-1");
            Assert.Contains(graph.Links, l => l.SourceSwNo == "ACC-1" && l.TargetSwNo == "PRN-1");

            // Offline access switch links must remain inactive & "中断" after EnrichDynamicLinkHealth
            var brokenLink = graph.Links.First(l => l.TargetSwNo == "ACC-1");
            Assert.False(brokenLink.IsActive);
            Assert.Equal("中断", brokenLink.BandwidthStatus);
            Assert.Equal(0, brokenLink.BandwidthUsagePercent);
        }

        [Fact]
        public async Task NetworkAudit_HandlesNullList_AndSkipsMaintenanceDevices()
        {
            var emptyReport = await NetworkAuditService.RunAuditAsync(null);
            Assert.Equal(0, emptyReport.TotalDevices);
            Assert.Equal(100, emptyReport.HealthScore);

            var maintReport = await NetworkAuditService.RunAuditAsync(new List<NetworkDeviceTarget>
            {
                new() { SwNo = "M-1", AssetName = "维护中交换机", DeviceType = "交换机", IpAddress = "", NetStatus = NetStatus.Maintenance }
            });
            Assert.Empty(maintReport.Alerts);
            Assert.Equal(100, maintReport.HealthScore);
        }

        [Fact]
        public async Task SwitchPortLocator_EnforcesAdminRbac_RejectsUnverifiedPort_AndFixesLocationDrift()
        {
            string prevRole = CurrentUser.Role;
            try
            {
                CurrentUser.Role = "User";
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    SwitchPortLocatorService.Instance.QuarantinePortAsync("192.168.1.1", "GE1/0/5", "AA:BB:CC:DD:EE:FF", verifiedIfIndex: 10105, isSnmpVerified: true));

                CurrentUser.Role = "Admin";
                var blocked = await SwitchPortLocatorService.Instance.QuarantinePortAsync("192.168.1.1", "GE1/0/5", "AA:BB:CC:DD:EE:FF", verifiedIfIndex: null, isSnmpVerified: false);
                Assert.False(blocked.IsSuccess);
                Assert.Contains("安全拦截", blocked.Message);
            }
            finally
            {
                CurrentUser.Role = prevRole;
            }

            // Same non-hardcoded site ("C栋 3F") must NOT falsely flag drift
            var sameLoc = new SwitchPortLocationItem { AssignedLocation = "C栋 3F", SwitchLocation = "C栋 3F" };
            SwitchPortLocatorService.EvaluateLocationDrift(sameLoc);
            Assert.False(sameLoc.IsLocationDrift);

            // Different buildings must flag drift
            var drifted = new SwitchPortLocationItem { AssignedLocation = "财务楼 2F", SwitchLocation = "生产车间 1F" };
            SwitchPortLocatorService.EvaluateLocationDrift(drifted);
            Assert.True(drifted.IsLocationDrift);
        }

        [Fact]
        public void ConfigUnifiedDiff_InsertingTopLineDoesNotShiftAllSubsequentLines()
        {
            string oldCfg = "hostname SW-01\nvlan 10\ninterface Gi0/1\n description Uplink\nend";
            string newCfg = "! backup header\nhostname SW-01\nvlan 10\ninterface Gi0/1\n description Uplink\nend";

            string diff = NetworkDeviceDetailWindow.GenerateUnifiedDiff(oldCfg, newCfg);

            Assert.Contains("+ ! backup header", diff);
            Assert.Contains("+1 行新增 / -0 行删除", diff);
        }

        [Fact]
        public void OpsNavigationItem_EndpointParsingAndAutoProtocolNormalization()
        {
            Assert.True(OpsNavigationItem.IsAutoProtocol("Auto"));
            Assert.True(OpsNavigationItem.IsAutoProtocol("自动"));
            Assert.True(OpsNavigationItem.IsAutoProtocol(""));

            var httpsItem = new OpsNavigationItem
            {
                Title = "防火墙",
                Url = "https://10.10.1.1",
                IpAddress = "10.10.1.1",
                ProbeProtocol = "Auto"
            };
            var ep = httpsItem.ParseTargetEndpoint();
            Assert.Equal("HTTPS", ep.Protocol);
            Assert.Equal(443, ep.Port);
            Assert.Equal("HTTPS", httpsItem.MonitorProtocol);

            var explicitPing = new OpsNavigationItem
            {
                Url = "https://10.10.1.1",
                IpAddress = "10.10.1.1",
                ProbeProtocol = "Ping"
            };
            Assert.Equal(("10.10.1.1", (int?)null, "PING"), explicitPing.ParseTargetEndpoint());

            var lowSla = new OpsNavigationItem { TotalChecks = 100, SuccessChecks = 72 };
            Assert.Equal("#EF4444", lowSla.SlaColor);
            Assert.Equal("#18EF4444", lowSla.SlaBg);
        }

        [Fact]
        public void WebhookSecurity_BlocksSsrfDomainSuffixesMappedIpv6AndApiErrors()
        {
            // Domain suffix bypasses MUST be blocked
            Assert.False(WebhookNotificationService.IsSafeWebhookUrl("https://evil-weixin.qq.com/hook", "WeCom"));
            Assert.False(WebhookNotificationService.IsSafeWebhookUrl("https://myfeishu.cn/hook", "Feishu"));
            Assert.False(WebhookNotificationService.IsSafeWebhookUrl("https://fake-dingtalk.com/hook", "DingTalk"));

            // Legitimate official channels MUST pass
            Assert.True(WebhookNotificationService.IsSafeWebhookUrl("https://qyapi.weixin.qq.com/cgi-bin/webhook/send?key=abc", "WeCom"));
            Assert.True(WebhookNotificationService.IsSafeWebhookUrl("https://open.feishu.cn/open-apis/bot/v2/hook/abc", "Feishu"));
            Assert.True(WebhookNotificationService.IsSafeWebhookUrl("https://oapi.dingtalk.com/robot/send?access_token=abc", "DingTalk"));

            // Private / loopback / metadata / IPv4-mapped IPv6 MUST be blocked
            Assert.False(WebhookNotificationService.IsSafeWebhookUrl("https://[::ffff:127.0.0.1]/hook", "Custom"));
            Assert.False(WebhookNotificationService.IsSafeWebhookUrl("https://[::ffff:169.254.169.254]/latest/meta-data", "Custom"));
            Assert.False(WebhookNotificationService.IsSafeWebhookUrl("https://10.0.0.5/hook", "Custom"));
            Assert.False(WebhookNotificationService.IsSafeWebhookUrl("https://192.168.1.1/hook", "Custom"));
            Assert.False(WebhookNotificationService.IsSafeWebhookUrl("https://100.100.100.200/latest", "Custom"));
            Assert.False(WebhookNotificationService.IsSafeWebhookUrl("https://[fc00::1]/hook", "Custom"));
            Assert.True(WebhookNotificationService.IsBlockedIpAddress(IPAddress.Parse("::ffff:127.0.0.1")));
            Assert.False(WebhookNotificationService.IsBlockedIpAddress(IPAddress.Parse("8.8.8.8")));

            // HTTP 200 API business error detection
            Assert.True(WebhookNotificationService.IsWebhookApiSuccess("{\"errcode\":0,\"errmsg\":\"ok\"}"));
            Assert.False(WebhookNotificationService.IsWebhookApiSuccess("{\"errcode\":93000,\"errmsg\":\"invalid webhook\"}"));
            Assert.False(WebhookNotificationService.IsWebhookApiSuccess("{\"code\":19024,\"msg\":\"Key Words Not Found\"}"));
        }
    }
}
