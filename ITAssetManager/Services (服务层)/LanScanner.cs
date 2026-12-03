using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>单台扫描结果：IP + 反向 DNS 名（可选）+ Ping 延迟（可选）+ MAC 地址（可选）</summary>
    public class LanScanEntry
    {
        public string Ip { get; set; } = string.Empty;
        public string? DnsName { get; set; }
        public int? RoundTripMs { get; set; }
        public string? MacAddress { get; set; }

        /// <summary>MAC 硬件厂商（来自 IEEE OUI 离线指纹库）</summary>
        public string? Vendor { get; set; }

        /// <summary>设备分类（计算机终端/网络设施/打印机/安防监控等）</summary>
        public string? DeviceCategory { get; set; }

        /// <summary>是否为随机私有 MAC（iOS/Android 隐私地址）</summary>
        public bool IsRandomizedMac { get; set; }

        /// <summary>是否由三层核心交换机 SNMP ARP 表穿透补充（解决跨 VLAN 抓不到真实 MAC 的痛点）</summary>
        public bool IsRouterHarvested { get; set; }

        /// <summary>
        /// 是否仅凭 ARP 缓存判定在线（未回应 Ping）。ARP 缓存可能含已关机/残留的幽灵条目，
        /// 资产收集默认排除（避免把离线残留误采入台账）；网络扫描窗口保留展示。
        /// </summary>
        public bool IsArpOnly { get; set; }

        /// <summary>用于主机列表展示：带厂商标识与主机名，方便人工辨认</summary>
        public string DisplayLine
        {
            get
            {
                string vTag = !string.IsNullOrWhiteSpace(Vendor) && Vendor != "未知厂商" ? $" [{Vendor}]" : "";
                return string.IsNullOrWhiteSpace(DnsName) ? $"{Ip}{vTag}" : $"{Ip}{vTag} ({DnsName})";
            }
        }
    }

    /// <summary>
    /// 企业级探测特征模式：平衡探测速度与网络/SOC/EDR 安全性
    /// </summary>
    public enum ScanProfile
    {
        /// <summary>企业标准模式：16 并发，800ms 超时，带适度平滑</summary>
        Standard,
        /// <summary>极速抢修模式：64 并发，500ms 超时，快速出结果</summary>
        Aggressive,
        /// <summary>安全巡检模式（防 EDR/SOC 告警）：4 并发，1200ms 超时，随机抖动时延，杜绝高频端口 SYN 扫描</summary>
        Stealth,
        /// <summary>纯被动嗅探模式：零主动发包，仅通过核心网关 ARP 表与 DHCP 租约提取在线资产</summary>
        PassiveOnly
    }

    /// <summary>ARP 邻居状态（NL_NEIGHBOR_STATE，来自 GetIpNetTable2）</summary>
    public enum NeighborState
    {
        Unreachable = 0,   // 不可达（含组播等无邻居条目）
        Incomplete = 1,    // 地址解析进行中，尚无 MAC
        Probe = 2,         // 正在主动探测验证
        Delay = 3,         // 等待延迟验证
        Stale = 4,         // 超过可达时间未验证（缓存残留）
        Reachable = 5,     // 最近确认可达
        Permanent = 6      // 静态配置条目
    }

    /// <summary>ARP 表条目：IP + MAC + 邻居状态（MAC 可能为 null，如未解析/无效）</summary>
    public class ArpEntry
    {
        public IPAddress Ip { get; set; } = null!;
        public string? Mac { get; set; }
        public NeighborState State { get; set; }
    }

    /// <summary>
    /// 局域网 IP 自动发现：枚举本机所有 IPv4 网段（自动过滤虚拟网卡）→ 并行 Ping 探测 →
    /// 读取 ARP 缓存补充（可捕捉禁 ICMP 但仍在线的主机）→ 反向 DNS 解析 → 排除本机自身 IP。
    /// 纯逻辑（网段计算/子网判断/注释解析/虚拟网卡识别）单独抽出，便于单元测试。
    /// </summary>
    public static class LanScanner
    {
        /// <summary>单台主机 Ping 超时（毫秒）</summary>
        public static readonly TimeSpan PingTimeout = TimeSpan.FromMilliseconds(600);

        /// <summary>并发 Ping 数</summary>
        public const int MaxConcurrency = 64;

        /// <summary>单个网段最多探测地址数（防止误扫 /8 /16 超大网段）</summary>
        public const int MaxHostsPerSubnet = 1024;

        // ───────────────────────── 网段计算（纯逻辑，可测试） ─────────────────────────

        /// <summary>
        /// 枚举网段内全部主机地址（排除网络地址与广播地址；/31、/32 无可用主机返回空）。
        /// 地址数超过 <paramref name="maxHosts"/> 时只返回前 maxHosts 个（调用方应提示用户）。
        /// 非法输入（IPv6 / 前缀越界）返回空列表。
        /// </summary>
        public static List<IPAddress> GetSubnetHosts(IPAddress ip, int prefixLength, int maxHosts = MaxHostsPerSubnet)
        {
            List<IPAddress> hosts = new List<IPAddress>();
            if (ip.AddressFamily != AddressFamily.InterNetwork) return hosts;
            if (prefixLength < 1 || prefixLength > 30) return hosts; // /31 /32 无可用主机地址

            uint ipInt = ToUInt32(ip);
            uint mask = 0xFFFFFFFFu << (32 - prefixLength);
            uint network = ipInt & mask;
            ulong hostCount = (1UL << (32 - prefixLength)) - 2UL;
            if (maxHosts <= 0 || hostCount == 0) return hosts;

            ulong start = (ulong)network + 1UL;
            ulong end = (ulong)network + hostCount;
            ulong last = Math.Min(end, start + (ulong)maxHosts - 1UL);

            for (ulong a = start; a <= last; a++)
            {
                hosts.Add(FromUInt32((uint)a));
            }
            return hosts;
        }

        /// <summary>
        /// 判断地址是否属于某子网（network 为该子网内的任意地址，用前缀长度归一化比较）。
        /// </summary>
        public static bool IsInSubnet(IPAddress ip, IPAddress network, int prefixLength)
        {
            if (ip.AddressFamily != AddressFamily.InterNetwork || network.AddressFamily != AddressFamily.InterNetwork) return false;
            if (prefixLength < 0 || prefixLength > 32) return false;

            uint mask = prefixLength == 0 ? 0u : 0xFFFFFFFFu << (32 - prefixLength);
            return (ToUInt32(ip) & mask) == (ToUInt32(network) & mask);
        }

        /// <summary>
        /// 枚举本机处于 Up 状态网卡的 IPv4 网段（排除回环 / APIPA / 虚拟网卡 / 前缀非法）。
        /// 返回 (本机IP, 前缀长度) 列表，用于确定扫描范围。
        /// </summary>
        public static List<(IPAddress Ip, int Prefix)> GetLocalNetworks()
        {
            List<(IPAddress, int)> result = new List<(IPAddress, int)>();

            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (IsVirtualOrUnwanted(ni)) continue;

                foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    int prefix = ua.PrefixLength;
                    if (prefix < 1 || prefix > 32) continue;

                    byte[] b = ua.Address.GetAddressBytes();
                    // 跳过回环(127/8) 与 APIPA(169.254/16)
                    if (b[0] == 127) continue;
                    if (b[0] == 169 && b[1] == 254) continue;

                    result.Add((ua.Address, prefix));
                }
            }
            return result;
        }

        /// <summary>本机全部 IPv4 地址（字符串，用于扫描结果排除自身；同样跳过虚拟网卡）</summary>
        public static List<string> GetLocalIPv4Addresses()
        {
            List<string> list = new List<string>();
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (IsVirtualOrUnwanted(ni)) continue;
                foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                    {
                        list.Add(ua.Address.ToString());
                    }
                }
            }
            return list;
        }

        /// <summary>
        /// 虚拟网卡 / 无用网卡识别（按类型 + 描述关键词黑名单）。
        /// 防止 Docker / VMware / Hyper-V / VPN / WSL 等虚拟网卡被误当作局域网扫描范围。
        /// </summary>
        private static bool IsVirtualOrUnwanted(NetworkInterface ni)
        {
            if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel ||
                ni.NetworkInterfaceType == NetworkInterfaceType.Ppp)
            {
                return true;
            }
            return IsVirtualDescription(ni.Description);
        }

        /// <summary>虚拟网卡描述关键词黑名单（小写匹配）</summary>
        internal static readonly string[] VirtualAdapterKeywords =
        {
            "docker", "virtualbox", "vmware", "hyper-v", "wsl", "tap-", "wintun",
            "wireguard", "tailscale", "zerotier", "vpn", "npcap", "loopback",
            "virtual", "wi-fi direct", "蓝牙", "bluetooth"
        };

        /// <summary>按描述判断是否为虚拟/无用网卡（纯逻辑，可测试）</summary>
        public static bool IsVirtualDescription(string? description)
        {
            if (string.IsNullOrWhiteSpace(description)) return false;
            string lower = description.ToLowerInvariant();
            foreach (string kw in VirtualAdapterKeywords)
            {
                if (lower.Contains(kw)) return true;
            }
            return false;
        }

        /// <summary>
        /// 解析自定义网段列表（跨 VLAN 扫描用）：支持逗号/分号/换行/空格分隔的 “IP/前缀” CIDR 写法，
        /// 如 “10.190.48.0/24,10.190.49.0/24”。忽略空项；非法项记入 <paramref name="errors"/> 并跳过。
        /// 纯逻辑，可单元测试。
        /// </summary>
        public static List<(IPAddress Ip, int Prefix)> ParseSubnets(string? input, out List<string> errors)
        {
            errors = new List<string>();
            List<(IPAddress, int)> result = new List<(IPAddress, int)>();
            if (string.IsNullOrWhiteSpace(input)) return result;

            string[] parts = input.Split(new[] { ',', ';', '\n', '\r', ' ', '　' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
            {
                string token = part.Trim();
                if (token.Length == 0) continue;

                int slash = token.IndexOf('/');
                string ipText = slash >= 0 ? token.Substring(0, slash).Trim() : token.Trim();
                string prefixText = slash >= 0 ? token.Substring(slash + 1).Trim() : string.Empty;

                if (!IPAddress.TryParse(ipText, out IPAddress? ip) || ip.AddressFamily != AddressFamily.InterNetwork)
                {
                    errors.Add($"“{token}”：不是有效的 IPv4 地址");
                    continue;
                }
                if (!int.TryParse(prefixText, out int prefix) || prefix < 1 || prefix > 30)
                {
                    errors.Add($"“{token}”：前缀长度无效（应为 1-30）");
                    continue;
                }

                result.Add((ip, prefix));
            }
            return result;
        }

        /// <summary>
        /// 解析主机列表的一行：支持 “IP [厂商] (备注)” / “IP [厂商]” / “IP（备注）” 等行尾注释写法，
        /// 循环剥离尾部括号与方括号标签，返回真正的目标主机名或 IP。
        /// </summary>
        public static string CleanHostLine(string line)
        {
            string t = (line ?? string.Empty).Trim();
            if (t.Length == 0) return t;

            // 反复剥离末尾的 " (...)" / "（...）" / " [...]" / "【...】"，支持组合如 "10.0.0.5 [Dell] (PC-01)"
            bool stripped = true;
            while (stripped && t.Length > 0)
            {
                stripped = false;
                if (t.EndsWith(")") || t.EndsWith("）"))
                {
                    int idx = t.LastIndexOf(" (", StringComparison.Ordinal);
                    int full = t.LastIndexOf('（');
                    if (full > idx) idx = full;
                    if (idx > 0)
                    {
                        t = t.Substring(0, idx).TrimEnd();
                        stripped = true;
                        continue;
                    }
                }
                if (t.EndsWith("]") || t.EndsWith("】"))
                {
                    int idx = t.LastIndexOf(" [", StringComparison.Ordinal);
                    int full = t.LastIndexOf('【');
                    if (full > idx) idx = full;
                    if (idx > 0)
                    {
                        t = t.Substring(0, idx).TrimEnd();
                        stripped = true;
                    }
                }
            }
            return t;
        }

        /// <summary>
        /// 把扫描到的在线主机按网段（VLAN）分组：返回 (网段CIDR, 该网段内主机列表)，
        /// 网段按地址升序、网段内主机按 IP 升序。无法归属到任何网段的主机归入“其他”。
        /// 纯逻辑，可单元测试；用于跨多 VLAN 巡检时按网段定位。
        /// </summary>
        public static List<(string Subnet, List<LanScanEntry> Hosts)> GroupBySubnet(
            IReadOnlyList<LanScanEntry>? entries,
            IReadOnlyList<(IPAddress Ip, int Prefix)>? subnets)
        {
            List<(string, List<LanScanEntry>)> groups = new List<(string, List<LanScanEntry>)>();
            if (entries == null || entries.Count == 0) return groups;

            // 网段排序键：network uint
            Dictionary<string, uint> networkKeys = new Dictionary<string, uint>();
            if (subnets != null)
            {
                foreach ((IPAddress ip, int prefix) in subnets)
                {
                    if (prefix < 0 || prefix > 32) continue;
                    uint mask = prefix == 0 ? 0u : 0xFFFFFFFFu << (32 - prefix);
                    networkKeys[ip + "/" + prefix] = ToUInt32(ip) & mask;
                }
            }

            Dictionary<string, List<LanScanEntry>> buckets = new Dictionary<string, List<LanScanEntry>>();
            foreach (LanScanEntry entry in entries)
            {
                if (!IPAddress.TryParse(entry.Ip, out IPAddress? ip)) continue;
                string bucket = "其他";
                if (subnets != null)
                {
                    foreach ((IPAddress nip, int nprefix) in subnets)
                    {
                        if (IsInSubnet(ip, nip, nprefix))
                        {
                            bucket = nip + "/" + nprefix;
                            break;
                        }
                    }
                }
                if (!buckets.TryGetValue(bucket, out List<LanScanEntry>? list))
                {
                    list = new List<LanScanEntry>();
                    buckets[bucket] = list;
                }
                list.Add(entry);
            }

            List<string> ordered = buckets.Keys
                .OrderBy(k => k == "其他" ? uint.MaxValue : networkKeys.TryGetValue(k, out uint v) ? v : uint.MaxValue)
                .ThenBy(k => k, StringComparer.Ordinal)
                .ToList();

            foreach (string key in ordered)
            {
                List<LanScanEntry> hosts = buckets[key]
                    .OrderBy(h => TryParseIpUint(h.Ip))
                    .ToList();
                groups.Add((key, hosts));
            }
            return groups;
        }

        private static uint TryParseIpUint(string ip)
        {
            return IPAddress.TryParse(ip, out IPAddress? a) && a.AddressFamily == AddressFamily.InterNetwork
                ? ToUInt32(a)
                : uint.MaxValue;
        }

        /// <summary>
        /// 把已有主机行与扫描结果合并成最终主机列表：保留原有行（保持原顺序），
        /// 新增的在线主机按网段分组、网段内按 IP 排序追加（分组顺序来自 <paramref name="groups"/>），
        /// 大小写不敏感去重。纯逻辑，可单元测试。
        /// </summary>
        /// <summary>
        /// 合并扫描结果到主机列表（保留原有行 + 按网段追加新行，去重）。
        /// includeArpOnly=false 时跳过仅凭 ARP 缓存判定的主机（资产收集默认排除幽灵残留）。
        /// </summary>
        public static List<string> MergeHostLines(
            IEnumerable<string>? existingLines,
            IReadOnlyList<(string Subnet, List<LanScanEntry> Hosts)>? groups,
            bool includeArpOnly = true)
        {
            List<string> result = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (existingLines != null)
            {
                foreach (string line in existingLines)
                {
                    string t = line.Trim();
                    if (t.Length == 0) continue;
                    string key = CleanHostLine(t);
                    if (key.Length == 0) continue;
                    if (seen.Add(key)) result.Add(t);
                }
            }

            if (groups != null)
            {
                foreach ((_, List<LanScanEntry> hosts) in groups)
                {
                    foreach (LanScanEntry entry in hosts)
                    {
                        if (!includeArpOnly && entry.IsArpOnly) continue;
                        string key = CleanHostLine(entry.Ip);
                        if (key.Length == 0) continue;
                        if (seen.Add(key)) result.Add(entry.DisplayLine);
                    }
                }
            }
            return result;
        }

        // ───────────────────────── 探测 ─────────────────────────

        /// <summary>
        /// 扫描指定网段：并行 Ping 探测 + ARP 缓存补充 + 反向 DNS 解析 + 三层路由穿透 + OUI 厂商识别，
        /// 返回排序去重后的在线主机条目（IP + DNS 名 + 厂商 + 来源）。
        /// onLog 回调用于逐条输出进度/结果（内部可能从后台线程调用）。
        /// excludeSelf=false 时保留本机自身 IP（默认排除，用于扫描其他在线主机）。
        /// </summary>
        public static async Task<List<LanScanEntry>> ScanSubnetsAsync(
            IReadOnlyList<(IPAddress Ip, int Prefix)> subnets,
            Action<string>? onLog = null,
            CancellationToken cancellationToken = default,
            bool excludeSelf = true,
            bool arpOnlineOnly = true,
            ScanProfile scanProfile = ScanProfile.Standard,
            string? coreSwitchIp = null,
            string coreSwitchCommunity = "public")
        {
            if (subnets == null || subnets.Count == 0) return new List<LanScanEntry>();

            // 1. 若配置了核心三层网关/交换机，且尚未抓取 ARP 表，预先抓取以穿透跨 VLAN 限制
            if (!string.IsNullOrWhiteSpace(coreSwitchIp))
            {
                try
                {
                    onLog?.Invoke($"[三层路由穿透] 正在通过 SNMP 抓取核心网关 {coreSwitchIp} 的 ARP 表…");
                    var harvested = await CoreSwitchArpHarvester.HarvestArpEntriesAsync(coreSwitchIp, coreSwitchCommunity, ct: cancellationToken);
                    if (harvested.Count > 0)
                    {
                        onLog?.Invoke($"[三层路由穿透] 成功从核心网关提取 {harvested.Count} 条跨 VLAN 真实硬件 ARP 映射。");
                    }
                }
                catch (Exception ex)
                {
                    onLog?.Invoke($"[三层路由穿透] 核心网关 ARP 抓取跳过（{ex.Message}）");
                }
            }

            // 汇总候选地址（跨网段去重）
            HashSet<uint> candidates = new HashSet<uint>();
            foreach ((IPAddress ip, int prefix) in subnets)
            {
                List<IPAddress> hosts = GetSubnetHosts(ip, prefix);
                if (hosts.Count >= MaxHostsPerSubnet)
                {
                    onLog?.Invoke($"[警告] 网段 {ip}/{prefix} 地址数超过上限 {MaxHostsPerSubnet}，仅探测前 {MaxHostsPerSubnet} 个地址。");
                }
                foreach (IPAddress h in hosts) candidates.Add(ToUInt32(h));
            }

            string profileDesc = scanProfile switch
            {
                ScanProfile.Aggressive => "极速抢修模式 (并发 64)",
                ScanProfile.Stealth => "安全巡检模式 (并发 4，平滑抖动，防 EDR/SOC 告警)",
                ScanProfile.PassiveOnly => "纯被动嗅探模式 (零主动发包，仅依据 ARP/租约)",
                _ => "企业标准模式 (并发 16)"
            };

            onLog?.Invoke($"扫描范围：{subnets.Count} 个网段，共 {candidates.Count} 个候选地址（{profileDesc}）…");
            return await ScanCandidatesAsync(candidates, addr => subnets.Any(s => IsInSubnet(addr, s.Ip, s.Prefix)), onLog, cancellationToken, excludeSelf, arpOnlineOnly, scanProfile);
        }

        /// <summary>
        /// 扫描任意起止 IP 范围（网络运维中心“扫描网络”入口）：与网段扫描共用同一并行管线（Ping + ARP + 反向 DNS）。
        /// 地址数超过 <see cref="MaxHostsPerSubnet"/> 时只探测前 N 个并警告。
        /// </summary>
        public static async Task<List<LanScanEntry>> ScanRangeAsync(
            IPAddress start, IPAddress end,
            Action<string>? onLog = null,
            CancellationToken cancellationToken = default,
            bool excludeSelf = true,
            bool arpOnlineOnly = true,
            ScanProfile scanProfile = ScanProfile.Standard)
        {
            List<IPAddress> hosts = EnumerateRange(start, end);
            if (hosts.Count == 0)
            {
                onLog?.Invoke("扫描范围无效（起止地址非法或结束地址小于开始地址）。");
                return new List<LanScanEntry>();
            }
            if (hosts.Count >= MaxHostsPerSubnet)
            {
                onLog?.Invoke($"[警告] 范围 {start} - {end} 地址数超过上限 {MaxHostsPerSubnet}，仅探测前 {MaxHostsPerSubnet} 个地址。");
            }
            onLog?.Invoke($"扫描范围：{start} - {end}，共 {hosts.Count} 个候选地址（模式: {scanProfile}）…");
            return await ScanCandidatesAsync(hosts.Select(ToUInt32).ToList(), addr => IsInRange(addr, start, end), onLog, cancellationToken, excludeSelf, arpOnlineOnly, scanProfile);
        }

        /// <summary>
        /// 公共扫描管线（ScanSubnetsAsync / ScanRangeAsync 共用，杜绝重复实现）：
        /// 并行 Ping → ARP 缓存补充（arpFilter 判定归属）→ 并行反向 DNS → 排除本机 → 排序组装。
        /// </summary>
        private static async Task<List<LanScanEntry>> ScanCandidatesAsync(
            IReadOnlyCollection<uint> candidates,
            Func<IPAddress, bool> arpFilter,
            Action<string>? onLog,
            CancellationToken cancellationToken,
            bool excludeSelf,
            bool arpOnlineOnly = true,
            ScanProfile scanProfile = ScanProfile.Standard)
        {
            int concurrency = scanProfile switch
            {
                ScanProfile.Aggressive => 64,
                ScanProfile.Stealth => 4,
                ScanProfile.PassiveOnly => 1,
                _ => 16
            };

            // 并行 Ping (纯被动模式下跳过主动发包)
            ConcurrentDictionary<uint, byte> alive = new ConcurrentDictionary<uint, byte>();
            ConcurrentDictionary<uint, int> latencies = new ConcurrentDictionary<uint, int>();

            if (scanProfile != ScanProfile.PassiveOnly)
            {
                using (SemaphoreSlim semaphore = new SemaphoreSlim(concurrency))
                {
                    List<Task> tasks = candidates.Select(addr => Task.Run(async () =>
                    {
                        await semaphore.WaitAsync(cancellationToken);
                        try
                        {
                            if (scanProfile == ScanProfile.Stealth)
                            {
                                // 安全隐身模式：随机微小时延抖动，规避安全网关与 EDR 的横向扫描特征检测
                                await Task.Delay(Random.Shared.Next(20, 80), cancellationToken);
                            }

                            IPAddress ip = FromUInt32(addr);
                            (bool isAlive, int? ms) = await PingOnceAsync(ip, cancellationToken);
                            if (isAlive)
                            {
                                alive[addr] = 1;
                                if (ms.HasValue) latencies[addr] = ms.Value;
                                onLog?.Invoke($"OK {ip} 在线");
                            }
                        }
                        catch (OperationCanceledException) { throw; }
                        catch { /* 单项探测失败忽略 */ }
                        finally { semaphore.Release(); }
                    }, cancellationToken)).ToList();

                    try
                    {
                        await Task.WhenAll(tasks);
                    }
                    catch (OperationCanceledException)
                    {
                        onLog?.Invoke("扫描已取消。");
                        throw;
                    }
                }
            }

            // ARP 缓存补充（捕捉禁 ICMP 但仍在线的主机）；记录补充来源，供调用方区分“仅 ARP 判定”的主机。
            // arpOnlineOnly=true 时仅采纳「疑似在线」状态（Reachable/Delay/Probe/Permanent），
            // Stale/Unreachable/Incomplete 是缓存残留或未确认，跳过以减少幽灵主机；
            // 取消勾选（false）则纳入全部条目（可捕捉 Stale 但真实在线的静默设备）。
            int arpAdded = 0;
            int arpSkipped = 0;
            HashSet<uint> arpOnly = new HashSet<uint>();
            List<ArpEntry> arpSnapshot = new List<ArpEntry>();
            try
            {
                arpSnapshot = GetArpTable();
                if (!arpOnlineOnly)
                {
                    onLog?.Invoke("ARP 缓存补充：已关闭缓存残留过滤，将纳入 Stale/Unreachable 等状态条目。");
                }
                foreach (ArpEntry arpEntry in arpSnapshot)
                {
                    if (arpOnlineOnly && !IsCandidateOnline(arpEntry.State)) { arpSkipped++; continue; }
                    uint v = ToUInt32(arpEntry.Ip);
                    if (alive.ContainsKey(v)) continue;
                    if (arpFilter(arpEntry.Ip))
                    {
                        alive[v] = 1;
                        arpOnly.Add(v);
                        arpAdded++;
                        onLog?.Invoke($"OK {arpEntry.Ip} 在线（ARP 缓存）");
                    }
                }
                if (arpSkipped > 0)
                {
                    onLog?.Invoke($"ARP 缓存补充：跳过缓存残留（Stale/Unreachable/Incomplete）{arpSkipped} 条。");
                }
            }
            catch { /* ARP 读取失败不影响结果 */ }

            // 复用单次 ARP 快照构建 MAC 索引（消除冗余 P/Invoke 调用）
            Dictionary<uint, string?> arpMacs = new Dictionary<uint, string?>();
            foreach (ArpEntry e in arpSnapshot)
            {
                arpMacs[ToUInt32(e.Ip)] = e.Mac;
            }

            // 反向 DNS + MAC 解析（并行、短超时，失败不影响结果；MAC 优先 ARP 表，未命中再 SendARP）
            List<string> self = GetLocalIPv4Addresses();
            Dictionary<uint, string?> dnsNames = new Dictionary<uint, string?>();
            Dictionary<uint, string?> macs = new Dictionary<uint, string?>();
            using (SemaphoreSlim dnsSemaphore = new SemaphoreSlim(MaxConcurrency))
            {
                List<Task> dnsTasks = alive.Keys.Select(addr => Task.Run(async () =>
                {
                    await dnsSemaphore.WaitAsync(cancellationToken);
                    try
                    {
                        IPAddress ip = FromUInt32(addr);
                        bool isSelf = self.Contains(ip.ToString(), StringComparer.OrdinalIgnoreCase);
                        if (!isSelf)
                        {
                            string? name = await ResolveHostNameAsync(ip, cancellationToken: cancellationToken);
                            lock (dnsNames) dnsNames[addr] = name;
                        }

                        string? mac = arpMacs.TryGetValue(addr, out string? am) ? am : null;
                        mac ??= GetMacAddress(ip);
                        lock (macs) macs[addr] = mac;
                    }
                    catch (OperationCanceledException) { throw; }
                    catch { /* 单条解析失败忽略 */ }
                    finally { dnsSemaphore.Release(); }
                }, cancellationToken)).ToList();

                try
                {
                    await Task.WhenAll(dnsTasks);
                }
                catch (OperationCanceledException)
                {
                    onLog?.Invoke("扫描已取消。");
                    throw;
                }
            }

            // 默认排除本机自身 IP（可保留），按数值排序组装结果并融合 OUI 厂商指纹
            List<LanScanEntry> result = alive.Keys
                .Select(FromUInt32)
                .Where(a => !excludeSelf || !self.Contains(a.ToString(), StringComparer.OrdinalIgnoreCase))
                .OrderBy(ToUInt32)
                .Select(a =>
                {
                    string? mac = macs.TryGetValue(ToUInt32(a), out string? m) ? m : null;
                    var vInfo = NetworkVendorFingerprintService.ResolveVendor(mac);
                    return new LanScanEntry
                    {
                        Ip = a.ToString(),
                        DnsName = dnsNames.TryGetValue(ToUInt32(a), out string? n) ? n : null,
                        RoundTripMs = latencies.TryGetValue(ToUInt32(a), out int lat) ? lat : null,
                        MacAddress = mac,
                        Vendor = vInfo.Vendor,
                        DeviceCategory = vInfo.Category,
                        IsRandomizedMac = vInfo.IsRandomized,
                        IsArpOnly = arpOnly.Contains(ToUInt32(a))
                    };
                })
                .ToList();

            // 三层核心交换机权威 ARP 穿透补充 (自动利用已抓取的网关 ARP 缓存消除跨 VLAN 盲区)
            int routerEnriched = CoreSwitchArpHarvester.EnrichLanScanEntries(result);
            if (routerEnriched > 0)
            {
                onLog?.Invoke($"[三层路由穿透] 已自动从核心网关 ARP 表补全 {routerEnriched} 台跨网段终端的真实物理 MAC 与厂商指纹。");
            }

            int resolved = result.Count(x => !string.IsNullOrWhiteSpace(x.DnsName));
            string selfNote = excludeSelf ? "，排除本机后共" : "（含本机）共";
            onLog?.Invoke($"探测完成：Ping 发现 {alive.Count - arpAdded} 台，ARP 补充 {arpAdded} 台{selfNote} {result.Count} 台在线主机（{resolved} 台解析到主机名，{result.Count(x => !string.IsNullOrEmpty(x.MacAddress))} 台包含硬件 MAC）。");
            return result;
        }

        /// <summary>
        /// 枚举起止 IP 之间的全部地址（含两端；IPv6/非法输入返回空；超过 maxHosts 只取前 N 个）。
        /// 纯逻辑，可单元测试。
        /// </summary>
        public static List<IPAddress> EnumerateRange(IPAddress start, IPAddress end, int maxHosts = MaxHostsPerSubnet)
        {
            List<IPAddress> hosts = new List<IPAddress>();
            if (maxHosts <= 0) return hosts;
            if (start.AddressFamily != AddressFamily.InterNetwork || end.AddressFamily != AddressFamily.InterNetwork) return hosts;

            ulong s = ToUInt32(start);
            ulong e = ToUInt32(end);
            if (e < s) return hosts;

            ulong last = Math.Min(e, s + (ulong)maxHosts - 1UL);
            for (ulong a = s; a <= last; a++)
            {
                hosts.Add(FromUInt32((uint)a));
            }
            return hosts;
        }

        /// <summary>判断地址是否落在 [start, end] 闭区间（纯逻辑，供范围扫描 ARP 补充判定）。</summary>
        public static bool IsInRange(IPAddress ip, IPAddress start, IPAddress end)
        {
            if (ip.AddressFamily != AddressFamily.InterNetwork) return false;
            uint v = ToUInt32(ip);
            return v >= ToUInt32(start) && v <= ToUInt32(end);
        }

        /// <summary>
        /// 反向 DNS（PTR）解析：返回主机名；无记录/超时/异常返回 null。
        /// </summary>
        public static async Task<string?> ResolveHostNameAsync(
            IPAddress ip,
            TimeSpan? timeout = null,
            CancellationToken cancellationToken = default)
        {
            TimeSpan t = timeout ?? TimeSpan.FromMilliseconds(1500);
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                cts.CancelAfter(t);
                try
                {
                    IPHostEntry entry = await Dns.GetHostEntryAsync(ip).WaitAsync(cts.Token).ConfigureAwait(false);
                    string name = entry.HostName;
                    if (string.IsNullOrWhiteSpace(name)) return null;
                    if (IPAddress.TryParse(name, out _)) return null; // 解析回 IP 说明没有 PTR 记录
                    return name;
                }
                catch (Exception ex) when (ex is SocketException or OperationCanceledException or ArgumentException)
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// Ping 单台主机：返回 (是否在线, 往返延迟ms)。超时/异常/取消均视为离线（延迟 null）。
        /// 系统内 Ping 的唯一实现——网络设备检测（NetworkDiagnosticsService）与网段扫描共用。
        /// </summary>
        public static async Task<(bool Alive, int? RoundTripMs)> PingOnceAsync(IPAddress ip, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using (Ping ping = new Ping())
            {
                try
                {
                    using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                    {
                        cts.CancelAfter(PingTimeout);
                        PingReply reply = await ping.SendPingAsync(ip, PingTimeout, cancellationToken: cts.Token).ConfigureAwait(false);
                        return reply.Status == IPStatus.Success
                            ? (true, (int)reply.RoundtripTime)
                            : (false, (int?)null);
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex) when (ex is PingException or OperationCanceledException or SocketException)
                {
                    return (false, null);
                }
            }
        }

        /// <summary>Ping 单台主机是否在线（薄封装，超时/异常均视为离线）</summary>
        public static async Task<bool> IsAliveAsync(IPAddress ip, CancellationToken cancellationToken = default)
        {
            (bool alive, _) = await PingOnceAsync(ip, cancellationToken).ConfigureAwait(false);
            return alive;
        }

        /// <summary>
        /// 读取本机 ARP 缓存中的 IPv4 邻居地址（iphlpapi GetIpNetTable2）。
        /// onlineOnly=true（默认）只返回「疑似在线」状态（Reachable/Delay/Probe/Permanent），
        /// 跳过 Stale/Unreachable/Incomplete 缓存残留——扫描补充时减少幽灵主机。
        /// 读取失败返回空列表。
        /// </summary>
        public static List<IPAddress> GetArpEntries(bool onlineOnly = true)
            => GetArpTable().Where(e => !onlineOnly || IsCandidateOnline(e.State)).Select(e => e.Ip).ToList();

        /// <summary>
        /// 判定 ARP 邻居状态是否算「疑似在线」。Reachable=已确认可达、Delay/Probe=验证中、Permanent=静态配置
        /// 视为在线候选；Stale=过期未验证、Unreachable=不可达、Incomplete=未完成解析，是缓存残留，跳过。
        /// 纯逻辑，可单元测试。
        /// </summary>
        public static bool IsCandidateOnline(NeighborState state)
            => state is NeighborState.Reachable or NeighborState.Delay or NeighborState.Probe or NeighborState.Permanent;

        /// <summary>
        /// 读取本机 ARP 缓存，返回 IP + MAC + 状态（GetIpNetTable2；MAC 未解析/无效时为 null）。
        /// 读取失败返回空列表。
        /// </summary>
        public static List<ArpEntry> GetArpTable()
        {
            List<ArpEntry> result = new List<ArpEntry>();
            try
            {
                if (GetIpNetTable2((ushort)AF_INET, out IntPtr table) != NoError || table == IntPtr.Zero) return result;
                try
                {
                    // MIB_IPNET_TABLE2：NumEntries(4) + 4 字节对齐填充（MIB_IPNET_ROW2 含 ULONG64 InterfaceLuid，x86/x64 均按 8 字节对齐）
                    const int rowsOffset = 8;
                    uint count = (uint)Marshal.ReadInt32(table);
                    int rowSize = Marshal.SizeOf<MibIpnetRow2>(); // 96 字节（含尾部 ReachabilityTime + 对齐填充）
                    for (uint i = 0; i < count; i++)
                    {
                        IntPtr row = table + rowsOffset + (int)i * rowSize;
                        MibIpnetRow2 r = Marshal.PtrToStructure<MibIpnetRow2>(row);
                        if (r.SiFamily != AF_INET) continue;

                        IPAddress ip = new IPAddress(r.AddressBytes);
                        if (ip.AddressFamily != AddressFamily.InterNetwork) continue;

                        string? mac = r.PhysicalAddressLength >= 6 ? FormatMacAddress(r.PhysicalAddress) : null;
                        result.Add(new ArpEntry { Ip = ip, Mac = mac, State = (NeighborState)r.State });
                    }
                }
                finally
                {
                    FreeMibTable(table);
                }
            }
            catch { /* 读取失败返回空列表 */ }
            return result;
        }

        /// <summary>
        /// 解析邻居表条目的地址字节序（Windows 已知问题：同表混存网络序与反转序条目，
        /// GetIpNetTable / GetIpNetTable2 均受影响）。消歧规则：取「落在本机 /24 网段内」的解析——
        /// ARP 邻居按定义与本机同网段，命中唯一解析的取之；两者都命中/都不命中（如组播 224.x）时
        /// 取网络序（组播实测恒为网络序）。纯逻辑，可单元测试。
        /// </summary>
        public static byte[] ResolveArpAddressBytes(byte[] networkOrder, byte[] reversed, ISet<string> ownSubnetPrefixes)
        {
            if (networkOrder == null || networkOrder.Length != 4) return networkOrder ?? Array.Empty<byte>();
            if (reversed == null || reversed.Length != 4) return networkOrder;
            string net = ToDotted(networkOrder);
            string rev = ToDotted(reversed);
            bool netIn = ownSubnetPrefixes != null && ownSubnetPrefixes.Contains(GetPrefix24(net));
            bool revIn = ownSubnetPrefixes != null && ownSubnetPrefixes.Contains(GetPrefix24(rev));
            if (revIn && !netIn) return reversed;
            return networkOrder;
        }

        /// <summary>取 IPv4 的前三段（/24 前缀）；非 IPv4 原样返回（不会命中任何前缀，安全兜底）。</summary>
        private static string GetPrefix24(string ip)
        {
            int k = ip.LastIndexOf('.');
            return k <= 0 ? ip : ip.Substring(0, k);
        }

        /// <summary>本机各网卡的 /24 前缀集（供 ARP 字节序消歧）。</summary>
        private static HashSet<string> GetOwnSubnetPrefixes()
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string ip in GetLocalIPv4Addresses())
            {
                if (ip.IndexOf('.') > 0) set.Add(GetPrefix24(ip));
            }
            return set;
        }

        private static string ToDotted(byte[] b)
            => b[0] + "." + b[1] + "." + b[2] + "." + b[3];

        /// <summary>
        /// SendARP 查询单台主机的 MAC（快速，走本机 ARP 缓存，不产生网络流量）；失败/无记录返回 null。
        /// </summary>
        public static string? GetMacAddress(IPAddress ip)
        {
            if (ip.AddressFamily != AddressFamily.InterNetwork) return null;

            byte[] mac = new byte[6];
            uint len = (uint)mac.Length;
            // Win32 SendARP 接收 in_addr（在 x86/x64 Windows 上为小端序内存布局），需传 Little-Endian
            int hr = SendARP(BitConverter.ToUInt32(ip.GetAddressBytes(), 0), 0, mac, ref len);
            if (hr != 0 || len < 6) return null;
            return FormatMacAddress(mac);
        }

        /// <summary>
        /// MAC 字节 → “AA-BB-CC-DD-EE-FF”（纯逻辑，可单测）；
        /// 长度不足 6 或全零（未解析占位）返回 null。
        /// </summary>
        public static string? FormatMacAddress(byte[] mac)
        {
            if (mac == null || mac.Length < 6) return null;
            byte[] six = new byte[6];
            Array.Copy(mac, six, 6);
            if (six.All(b => b == 0)) return null;
            return string.Join("-", six.Select(b => b.ToString("X2")));
        }

        // ───────────────────────── 内部辅助 ─────────────────────────

        private const int NoError = 0;            // NO_ERROR
        private const int AF_INET = 2;            // AddressFamily.InterNetwork

        /// <summary>MIB_IPNET_ROW2（GetIpNetTable2 行）：严格对齐 Windows SDK 96 字节布局（含尾部 ReachabilityTime + 4 字节填充）。</summary>
#pragma warning disable CS0649 // 由本机 iphlpapi.dll Marshal.PtrToStructure 填充字段
        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        private struct MibIpnetRow2
        {
            public ushort SiFamily;                                                                 // 0
            public ushort SiPort;                                                                   // 2
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)] public byte[] AddressBytes;        // 4（网络序）
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 24)] public byte[] AddressPad;         // 8-31（SOCKADDR_INET 其余）
            public ulong InterfaceLuid;                                                             // 32
            public uint InterfaceIndex;                                                             // 40
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] PhysicalAddress;    // 44
            public uint PhysicalAddressLength;                                                      // 76
            public uint State;                                                                      // 80
            public uint Flags;                                                                      // 84
            public uint ReachabilityTime;                                                           // 88 (Union LastReachable / LastUnreachable)
            public uint TailPad;                                                                    // 92 (对齐至 96 字节)
        }
#pragma warning restore CS0649

        [DllImport("iphlpapi.dll")]
        private static extern uint GetIpNetTable2(ushort family, out IntPtr table);

        [DllImport("iphlpapi.dll")]
        private static extern void FreeMibTable(IntPtr table);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern int SendARP(uint destIp, uint srcIp, byte[] macAddr, ref uint macAddrLen);

        private static uint ToUInt32(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        }

        private static IPAddress FromUInt32(uint v)
        {
            return new IPAddress(new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v });
        }
    }
}
