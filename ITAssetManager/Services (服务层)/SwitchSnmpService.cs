using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Lextm.SharpSnmpLib;
using Lextm.SharpSnmpLib.Messaging;

namespace ITAssetManager
{
    /// <summary>
    /// 工业级交换机与路由器 SNMP 端口与设备监控服务：
    /// 参考 Zabbix 网管标准，遵循 IF-MIB (RFC 2863 / RFC 1213) 与 Bridge-MIB (RFC 1493 / RFC 4133)。
    /// 采集各端口物理 Link 状态 (Up/Down)、协商速率 (10M/100M/1G/10G)、端口别名描述、
    /// 双向收发流量与错包率 (InErrors/OutErrors)、MAC-to-Port 转发表终端定位与端口利用率。
    /// </summary>
    public static class SwitchSnmpService
    {
        // 标量 OID
        public const string OidSysDescr = "1.3.6.1.2.1.1.1.0";
        public const string OidSysName = "1.3.6.1.2.1.1.5.0";
        public const string OidSysUpTime = "1.3.6.1.2.1.1.3.0";
        public const string OidSysLocation = "1.3.6.1.2.1.1.6.0";
        public const string OidSysContact = "1.3.6.1.2.1.1.4.0";

        // IF-MIB (RFC 2863) 表格根 OID
        public const string OidIfTableRoot = "1.3.6.1.2.1.2.2.1";
        public const string OidIfXTableRoot = "1.3.6.1.2.1.31.1.1.1";

        // Bridge-MIB 转发表根 OID (MAC 寻址)
        public const string OidDot1dTpFdbTableRoot = "1.3.6.1.2.1.17.4.3.1";
        public const string OidDot1dBasePortRoot = "1.3.6.1.2.1.17.1.4.1.2";

        /// <summary>
        /// 异步探测与采集指定交换机/路由器的完整 SNMP 端口数据
        /// </summary>
        public static async Task<SwitchSnmpData> QuerySwitchAsync(
            string ip,
            string community = "public",
            int port = 161,
            int timeoutMs = 3000,
            CancellationToken ct = default)
        {
            var data = new SwitchSnmpData
            {
                IpAddress = ip,
                SampleTime = DateTime.Now
            };

            if (!IPAddress.TryParse(ip, out var targetIp) || targetIp == null)
            {
                data.ErrorMessage = "无效的目标 IP 地址";
                return data;
            }

            if (string.IsNullOrWhiteSpace(community)) community = "public";

            var endpoint = new IPEndPoint(targetIp, port);
            var comm = new OctetString(community);

            try
            {
                // 1) 查询基本系统标量 OID
                var getOids = new List<Variable>
                {
                    new(new ObjectIdentifier(OidSysDescr)),
                    new(new ObjectIdentifier(OidSysName)),
                    new(new ObjectIdentifier(OidSysUpTime)),
                    new(new ObjectIdentifier(OidSysLocation)),
                    new(new ObjectIdentifier(OidSysContact))
                };

                IList<Variable>? response = null;
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    cts.CancelAfter(timeoutMs);

                    response = await Messenger.GetAsync(
                        VersionCode.V2,
                        endpoint,
                        comm,
                        getOids
                    ).WaitAsync(cts.Token);
                }
                catch
                {
                    // 降级尝试 SNMP v1
                    try
                    {
                        using var ctsV1 = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        ctsV1.CancelAfter(timeoutMs);

                        response = await Messenger.GetAsync(
                            VersionCode.V1,
                            endpoint,
                            comm,
                            getOids
                        ).WaitAsync(ctsV1.Token);
                    }
                    catch (Exception ex)
                    {
                        data.ErrorMessage = "目标未响应 SNMP 请求：" + ex.Message;
                        return data;
                    }
                }

                if (response == null || response.Count == 0)
                {
                    data.ErrorMessage = "未收到 SNMP 响应数据";
                    return data;
                }

                data.Success = true;

                // 解析系统标量
                foreach (var v in response)
                {
                    string oidStr = v.Id.ToString();
                    if (v.Data == null) continue;

                    if (oidStr == OidSysDescr)
                    {
                        data.SysDescr = CleanString(v.Data.ToString());
                    }
                    else if (oidStr == OidSysName)
                    {
                        data.SysName = CleanString(v.Data.ToString());
                    }
                    else if (oidStr == OidSysLocation)
                    {
                        data.SysLocation = CleanString(v.Data.ToString());
                    }
                    else if (oidStr == OidSysContact)
                    {
                        data.SysContact = CleanString(v.Data.ToString());
                    }
                    else if (oidStr == OidSysUpTime)
                    {
                        if (v.Data is TimeTicks tt)
                        {
                            data.SysUpTime = FormatTimeTicks(tt.ToTimeSpan());
                        }
                        else
                        {
                            data.SysUpTime = v.Data.ToString();
                        }
                    }
                }

                // 2) 遍历 ifTable (RFC 2863) 端口基础表格
                var portMap = new Dictionary<int, SwitchPortItem>();
                try
                {
                    var ifWalk = new List<Variable>();
                    using var ctsIf = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    ctsIf.CancelAfter(timeoutMs);

                    await Messenger.WalkAsync(
                        VersionCode.V2,
                        endpoint,
                        comm,
                        new ObjectIdentifier(OidIfTableRoot),
                        ifWalk,
                        WalkMode.WithinSubtree
                    ).WaitAsync(ctsIf.Token);

                    ParseIfTable(ifWalk, portMap);
                }
                catch
                {
                    // ifTable 遍历降级
                }

                // 3) 遍历 ifXTable (RFC 2863 扩展表，提取 ifName, ifHighSpeed, ifAlias)
                try
                {
                    var ifXWalk = new List<Variable>();
                    using var ctsIfX = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    ctsIfX.CancelAfter(timeoutMs);

                    await Messenger.WalkAsync(
                        VersionCode.V2,
                        endpoint,
                        comm,
                        new ObjectIdentifier(OidIfXTableRoot),
                        ifXWalk,
                        WalkMode.WithinSubtree
                    ).WaitAsync(ctsIfX.Token);

                    ParseIfXTable(ifXWalk, portMap);
                }
                catch
                {
                    // ifXTable 扩展表忽略
                }

                // 4) 尝试遍历 Bridge-MIB 端口转发表 (MAC 寻址)
                try
                {
                    var bridgePortToIfIndex = new Dictionary<int, int>();
                    var fdbWalk = new List<Variable>();
                    using var ctsFdb = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    ctsFdb.CancelAfter(timeoutMs);

                    // 获取 bridge port 到 ifIndex 的映射
                    var basePortWalk = new List<Variable>();
                    await Messenger.WalkAsync(
                        VersionCode.V2,
                        endpoint,
                        comm,
                        new ObjectIdentifier(OidDot1dBasePortRoot),
                        basePortWalk,
                        WalkMode.WithinSubtree
                    ).WaitAsync(ctsFdb.Token);

                    foreach (var v in basePortWalk)
                    {
                        uint[] ids = v.Id.ToNumerical();
                        if (ids.Length > 0 && int.TryParse(v.Data.ToString(), out int ifIdx))
                        {
                            int bridgePort = (int)ids[^1];
                            bridgePortToIfIndex[bridgePort] = ifIdx;
                        }
                    }

                    // 获取 MAC 地址对应 bridge port
                    await Messenger.WalkAsync(
                        VersionCode.V2,
                        endpoint,
                        comm,
                        new ObjectIdentifier(OidDot1dTpFdbTableRoot),
                        fdbWalk,
                        WalkMode.WithinSubtree
                    ).WaitAsync(ctsFdb.Token);

                    ParseBridgeFdbTable(fdbWalk, bridgePortToIfIndex, portMap);
                }
                catch
                {
                    // 转发表若不支持则忽略
                }

                // 5) 过滤并整理物理网口列表
                var physicalPorts = portMap.Values
                    .Where(p => p.IsPhysical)
                    .OrderBy(p => p.PortIndex)
                    .ToList();

                // 若过滤后为空但原始表有记录，保留全部非 Loopback 接口
                if (physicalPorts.Count == 0 && portMap.Count > 0)
                {
                    physicalPorts = portMap.Values
                        .Where(p => !p.PortName.Contains("Loop", StringComparison.OrdinalIgnoreCase))
                        .OrderBy(p => p.PortIndex)
                        .ToList();
                }

                data.Ports = physicalPorts;
                data.TotalPorts = physicalPorts.Count;
                data.UpPorts = physicalPorts.Count(p => p.IsUp);
                data.DownPorts = data.TotalPorts - data.UpPorts;
            }
            catch (Exception ex)
            {
                data.ErrorMessage = ex.Message;
            }

            return data;
        }

        private static void ParseIfTable(List<Variable> vars, Dictionary<int, SwitchPortItem> portMap)
        {
            // ifTable: 1.3.6.1.2.1.2.2.1.{field}.{ifIndex}
            foreach (var v in vars)
            {
                uint[] ids = v.Id.ToNumerical();
                if (ids.Length < 11) continue;

                int field = (int)ids[10];
                int ifIndex = (int)ids[^1];

                if (!portMap.TryGetValue(ifIndex, out var port))
                {
                    port = new SwitchPortItem
                    {
                        PortIndex = ifIndex,
                        PortName = $"Port {ifIndex}"
                    };
                    portMap[ifIndex] = port;
                }

                string valStr = v.Data?.ToString() ?? "";

                switch (field)
                {
                    case 2: // ifDescr
                        port.PortName = CleanString(valStr);
                        CheckPortPhysical(port);
                        break;

                    case 3: // ifType
                        if (int.TryParse(valStr, out int ifType))
                        {
                            port.PortType = ResolveIfType(ifType);
                            if (ifType == 24 || ifType == 131) // softwareLoopback, tunnel
                            {
                                port.IsPhysical = false;
                            }
                        }
                        break;

                    case 5: // ifSpeed (bps)
                        if (long.TryParse(valStr, out long speed) && speed > 0)
                        {
                            if (port.SpeedBps == 0)
                            {
                                port.SpeedBps = speed;
                                port.SpeedDisplay = FormatSpeed(speed);
                            }
                        }
                        break;

                    case 6: // ifPhysAddress (MAC)
                        if (v.Data is OctetString octets)
                        {
                            port.MacAddress = FormatMac(octets.GetRaw());
                        }
                        break;

                    case 7: // ifAdminStatus
                        if (int.TryParse(valStr, out int adminStatus))
                        {
                            port.AdminStatus = adminStatus == 1 ? "UP" : "DOWN";
                        }
                        break;

                    case 8: // ifOperStatus (1=up, 2=down)
                        if (int.TryParse(valStr, out int operStatus))
                        {
                            port.IsUp = (operStatus == 1);
                            port.OperStatus = operStatus == 1 ? "UP" : (operStatus == 2 ? "DOWN" : "Testing");
                        }
                        break;

                    case 10: // ifInOctets
                        if (long.TryParse(valStr, out long inBytes)) port.InBytes = inBytes;
                        break;

                    case 14: // ifInErrors
                        if (long.TryParse(valStr, out long inErr)) port.InErrors = inErr;
                        break;

                    case 16: // ifOutOctets
                        if (long.TryParse(valStr, out long outBytes)) port.OutBytes = outBytes;
                        break;

                    case 20: // ifOutErrors
                        if (long.TryParse(valStr, out long outErr)) port.OutErrors = outErr;
                        break;
                }
            }
        }

        private static void ParseIfXTable(List<Variable> vars, Dictionary<int, SwitchPortItem> portMap)
        {
            // ifXTable: 1.3.6.1.2.1.31.1.1.1.{field}.{ifIndex}
            foreach (var v in vars)
            {
                uint[] ids = v.Id.ToNumerical();
                if (ids.Length < 12) continue;

                int field = (int)ids[11];
                int ifIndex = (int)ids[^1];

                if (!portMap.TryGetValue(ifIndex, out var port)) continue;

                string valStr = v.Data?.ToString() ?? "";

                switch (field)
                {
                    case 1: // ifName (如 GE0/0/1, Fa0/1)
                        string name = CleanString(valStr);
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            port.PortName = name;
                            CheckPortPhysical(port);
                        }
                        break;

                    case 15: // ifHighSpeed (单位: Mbps)
                        if (long.TryParse(valStr, out long highSpeed) && highSpeed > 0)
                        {
                            port.SpeedBps = highSpeed * 1_000_000L;
                            port.SpeedDisplay = FormatHighSpeed(highSpeed);
                        }
                        break;

                    case 18: // ifAlias (网管备注)
                        port.Alias = CleanString(valStr);
                        break;
                }
            }
        }

        private static void ParseBridgeFdbTable(List<Variable> vars, Dictionary<int, int> bridgePortToIfIndex, Dictionary<int, SwitchPortItem> portMap)
        {
            // dot1dTpFdbPort: 1.3.6.1.2.1.17.4.3.1.2.{m1}.{m2}.{m3}.{m4}.{m5}.{m6}
            foreach (var v in vars)
            {
                uint[] ids = v.Id.ToNumerical();
                if (ids.Length >= 18 && ids[11] == 2)
                {
                    // 提取 MAC
                    byte[] macBytes = new byte[6];
                    for (int i = 0; i < 6; i++)
                    {
                        macBytes[i] = (byte)ids[12 + i];
                    }
                    string mac = FormatMac(macBytes);

                    if (int.TryParse(v.Data?.ToString(), out int bPort))
                    {
                        int ifIdx = bridgePortToIfIndex.TryGetValue(bPort, out int mapped) ? mapped : bPort;
                        if (portMap.TryGetValue(ifIdx, out var port))
                        {
                            if (string.IsNullOrEmpty(port.ConnectedMac))
                            {
                                port.ConnectedMac = mac;
                            }
                            else if (!port.ConnectedMac.Contains(mac))
                            {
                                port.ConnectedMac += $", {mac}";
                            }
                        }
                    }
                }
            }
        }

        private static void CheckPortPhysical(SwitchPortItem port)
        {
            string name = port.PortName.ToLowerInvariant();
            if (name.Contains("loopback") || name.Contains("null") || name.Contains("vlan") ||
                name.Contains("tunnel") || name.Contains("mgmt") || name.Contains("stack"))
            {
                port.IsPhysical = false;
            }
            else
            {
                port.IsPhysical = true;
            }
        }

        private static string ResolveIfType(int type) => type switch
        {
            6 => "以太网",
            62 => "快速以太网",
            117 => "千兆以太网",
            24 => "环回口",
            53 => "VLAN接口",
            131 => "隧道接口",
            _ => "接口"
        };

        private static string FormatSpeed(long bps)
        {
            if (bps >= 10_000_000_000L) return $"{bps / 1_000_000_000L} Gbps (万兆)";
            if (bps >= 1_000_000_000L) return $"{bps / 1_000_000_000L} Gbps (千兆)";
            if (bps >= 1_000_000L) return $"{bps / 1_000_000L} Mbps (百兆)";
            return $"{bps / 1_000L} Kbps";
        }

        private static string FormatHighSpeed(long mbps)
        {
            if (mbps >= 10_000) return $"{mbps / 1000} Gbps (万兆)";
            if (mbps >= 1_000) return $"{mbps / 1000} Gbps (千兆)";
            if (mbps > 0) return $"{mbps} Mbps";
            return "—";
        }

        private static string FormatMac(byte[] bytes)
        {
            if (bytes == null || bytes.Length != 6) return string.Empty;
            return string.Format("{0:X2}:{1:X2}:{2:X2}:{3:X2}:{4:X2}:{5:X2}",
                bytes[0], bytes[1], bytes[2], bytes[3], bytes[4], bytes[5]);
        }

        private static string CleanString(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            return input.Replace("\r", " ").Replace("\n", " ").Replace("\0", "").Trim();
        }

        private static string FormatTimeTicks(TimeSpan ts)
        {
            if (ts.TotalDays >= 1)
                return $"{(int)ts.TotalDays} 天 {ts.Hours} 小时 {ts.Minutes} 分";
            if (ts.TotalHours >= 1)
                return $"{ts.Hours} 小时 {ts.Minutes} 分 {ts.Seconds} 秒";
            return $"{ts.Minutes} 分 {ts.Seconds} 秒";
        }
    }
}
