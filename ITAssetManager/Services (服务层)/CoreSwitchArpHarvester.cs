using System;
using System.Collections.Concurrent;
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
    /// 核心路由器/三层交换机 ARP 表抓取条目
    /// </summary>
    public class RouterArpEntry
    {
        public string IpAddress { get; set; } = string.Empty;
        public string MacAddress { get; set; } = string.Empty;
        public int InterfaceIndex { get; set; }
        public string Vendor { get; set; } = "未知厂商";
        public string DeviceCategory { get; set; } = "通用设备";
        public bool IsRandomizedMac { get; set; }
        public DateTime HarvestedAt { get; set; } = DateTime.Now;

        public string DisplayLine => $"{IpAddress} -> {MacAddress} [{Vendor} - {DeviceCategory}]";
    }

    /// <summary>
    /// 企业级核心交换机 / L3 网关 ARP 表穿透抓取服务 (Core Switch ARP Harvester)
    /// 解决痛点：跨 VLAN 局域网扫描时由于二层隔离，无法获取对端真实的物理 MAC 地址（抓到全是网关 MAC 或为空）。
    /// 本服务直接通过 SNMP v2c/v1 抓取三层核心网关上的权威 ARP 路由表（ipNetToMediaTable / inetNetToMediaTable），
    /// 穿透广播域限制，精准映射全网跨网段 IP 对应的真实物理 MAC 与厂商 OUI 指纹。
    /// </summary>
    public static class CoreSwitchArpHarvester
    {
        // RFC 1213 / RFC 2011 MIB-II ipNetToMediaPhysAddress
        public const string OidIpNetToMediaPhysAddress = "1.3.6.1.2.1.4.22.1.2";
        // RFC 4293 IP-MIB inetNetToMediaPhysAddress
        public const string OidInetNetToMediaPhysAddress = "1.3.6.1.2.1.4.35.1.4";

        // 全局静态缓存：IP -> 真实硬件 MAC 与指纹信息
        private static readonly ConcurrentDictionary<string, RouterArpEntry> HarvestedCache = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// 获取缓存中指定 IP 的硬件 MAC（若已抓取）
        /// </summary>
        public static RouterArpEntry? GetCachedArp(string ip)
        {
            if (string.IsNullOrWhiteSpace(ip)) return null;
            return HarvestedCache.TryGetValue(ip.Trim(), out var entry) ? entry : null;
        }

        /// <summary>
        /// 获取当前全部已抓取的三层 ARP 字典（只读快照）
        /// </summary>
        public static IReadOnlyDictionary<string, RouterArpEntry> GetAllCached() => HarvestedCache;

        /// <summary>
        /// 清空或重置 ARP 缓存
        /// </summary>
        public static void ClearCache() => HarvestedCache.Clear();

        /// <summary>
        /// 针对指定核心交换机/网关 IP，通过 SNMP 遍历抓取全部 VLAN 下的 ARP 表
        /// </summary>
        public static async Task<List<RouterArpEntry>> HarvestArpEntriesAsync(
            string switchIp,
            string community = "public",
            int port = 161,
            int timeoutMs = 3000,
            CancellationToken ct = default)
        {
            var results = new List<RouterArpEntry>();
            if (!IPAddress.TryParse(switchIp, out var targetIp) || targetIp == null)
            {
                return results;
            }

            if (string.IsNullOrWhiteSpace(community)) community = "public";

            var endpoint = new IPEndPoint(targetIp, port);
            var comm = new OctetString(community);

            // 1. 优先尝试 RFC 1213 ipNetToMediaPhysAddress
            var walkVariables = new List<Variable>();
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeoutMs);

                await Messenger.WalkAsync(
                    VersionCode.V2,
                    endpoint,
                    comm,
                    new ObjectIdentifier(OidIpNetToMediaPhysAddress),
                    walkVariables,
                    WalkMode.WithinSubtree
                ).WaitAsync(cts.Token);
            }
            catch
            {
                // 若 v2 超时或失败，降级尝试 SNMP v1
                try
                {
                    walkVariables.Clear();
                    using var ctsV1 = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    ctsV1.CancelAfter(timeoutMs);

                    await Messenger.WalkAsync(
                        VersionCode.V1,
                        endpoint,
                        comm,
                        new ObjectIdentifier(OidIpNetToMediaPhysAddress),
                        walkVariables,
                        WalkMode.WithinSubtree
                    ).WaitAsync(ctsV1.Token);
                }
                catch
                {
                    // RFC 1213 不可用，准备尝试 RFC 4293
                }
            }

            // 解析 RFC 1213 结果
            if (walkVariables.Count > 0)
            {
                foreach (var v in walkVariables)
                {
                    var entry = ParseRfc1213ArpVariable(v);
                    if (entry != null)
                    {
                        results.Add(entry);
                        HarvestedCache[entry.IpAddress] = entry;
                    }
                }
            }

            // 2. 若 RFC 1213 无结果，尝试 RFC 4293 inetNetToMediaPhysAddress (较新设备)
            if (results.Count == 0)
            {
                try
                {
                    walkVariables.Clear();
                    using var ctsRfc4293 = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    ctsRfc4293.CancelAfter(timeoutMs);

                    await Messenger.WalkAsync(
                        VersionCode.V2,
                        endpoint,
                        comm,
                        new ObjectIdentifier(OidInetNetToMediaPhysAddress),
                        walkVariables,
                        WalkMode.WithinSubtree
                    ).WaitAsync(ctsRfc4293.Token);

                    foreach (var v in walkVariables)
                    {
                        var entry = ParseRfc4293ArpVariable(v);
                        if (entry != null)
                        {
                            results.Add(entry);
                            HarvestedCache[entry.IpAddress] = entry;
                        }
                    }
                }
                catch
                {
                    // 忽略
                }
            }

            return results;
        }

        /// <summary>
        /// 解析 RFC 1213 条目：OID 为 1.3.6.1.2.1.4.22.1.2.<ifIndex>.<ip1>.<ip2>.<ip3>.<ip4>
        /// </summary>
        private static RouterArpEntry? ParseRfc1213ArpVariable(Variable v)
        {
            try
            {
                uint[] ids = v.Id.ToNumerical();
                if (ids.Length < 11) return null; // 1.3.6.1.2.1.4.22.1.2 长度为 10，后跟 ifIndex + 4 个 IP 节点

                // 末尾 4 个节点为 IPv4 地址
                string ip = $"{ids[^4]}.{ids[^3]}.{ids[^2]}.{ids[^1]}";
                int ifIdx = (int)ids[^5];

                string mac = FormatMacBytes(v.Data);
                if (string.IsNullOrWhiteSpace(mac) || mac == "00:00:00:00:00:00") return null;

                var vInfo = NetworkVendorFingerprintService.ResolveVendor(mac);
                return new RouterArpEntry
                {
                    IpAddress = ip,
                    MacAddress = mac,
                    InterfaceIndex = ifIdx,
                    Vendor = vInfo.Vendor,
                    DeviceCategory = vInfo.Category,
                    IsRandomizedMac = vInfo.IsRandomized,
                    HarvestedAt = DateTime.Now
                };
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 解析 RFC 4293 条目：OID 为 1.3.6.1.2.1.4.35.1.4.<ifIndex>.<ipType=1>.<ipLen=4>.<ip1>.<ip2>.<ip3>.<ip4>
        /// </summary>
        private static RouterArpEntry? ParseRfc4293ArpVariable(Variable v)
        {
            try
            {
                uint[] ids = v.Id.ToNumerical();
                if (ids.Length < 13) return null;

                // 末尾 4 节点为 IPv4
                string ip = $"{ids[^4]}.{ids[^3]}.{ids[^2]}.{ids[^1]}";
                int ifIdx = (int)ids[^7];

                string mac = FormatMacBytes(v.Data);
                if (string.IsNullOrWhiteSpace(mac) || mac == "00:00:00:00:00:00") return null;

                var vInfo = NetworkVendorFingerprintService.ResolveVendor(mac);
                return new RouterArpEntry
                {
                    IpAddress = ip,
                    MacAddress = mac,
                    InterfaceIndex = ifIdx,
                    Vendor = vInfo.Vendor,
                    DeviceCategory = vInfo.Category,
                    IsRandomizedMac = vInfo.IsRandomized,
                    HarvestedAt = DateTime.Now
                };
            }
            catch
            {
                return null;
            }
        }

        private static string FormatMacBytes(ISnmpData data)
        {
            if (data is OctetString octets)
            {
                byte[] raw = octets.GetRaw();
                if (raw != null && raw.Length == 6)
                {
                    return BitConverter.ToString(raw).Replace('-', ':');
                }
            }
            return string.Empty;
        }

        /// <summary>
        /// 使用已抓取的路由 ARP 表穿透填充 LanScanEntry 列表，自动弥补跨网段导致的 MAC 丢失
        /// </summary>
        public static int EnrichLanScanEntries(IEnumerable<LanScanEntry> entries)
        {
            if (entries == null || HarvestedCache.IsEmpty) return 0;
            int count = 0;

            foreach (var entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry.Ip)) continue;

                if (HarvestedCache.TryGetValue(entry.Ip, out var routerEntry))
                {
                    // 若此前 MAC 为空，或者原 MAC 被判定为网关广播 MAC，则用权威三层 ARP 替换
                    if (string.IsNullOrWhiteSpace(entry.MacAddress) || entry.IsArpOnly)
                    {
                        entry.MacAddress = routerEntry.MacAddress;
                        entry.Vendor = routerEntry.Vendor;
                        entry.DeviceCategory = routerEntry.DeviceCategory;
                        entry.IsRandomizedMac = routerEntry.IsRandomizedMac;
                        entry.IsRouterHarvested = true;
                        count++;
                    }
                }
            }
            return count;
        }
    }
}
