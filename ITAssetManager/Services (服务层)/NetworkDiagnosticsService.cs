using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>单端口探测结果</summary>
    public class PortProbeResult
    {
        public int Port { get; set; }
        public bool Open { get; set; }
    }

    /// <summary>单台网络设备一次检测的结果（Ping + DNS + TCP 端口）</summary>
    public class NetworkDiagResult
    {
        public bool Online { get; set; }
        public int? PingMs { get; set; }
        public bool DnsOk { get; set; }
        public List<PortProbeResult> Ports { get; set; } = new();

        /// <summary>依据结果推导网络状态（在线/离线/异常），纯逻辑可单测</summary>
        public string Status => NetworkDiagnosticsService.ClassifyStatus(Online, Ports);

        /// <summary>端口摘要文本（落库 Tcp_Ports 列），如 “22:开放;80:关闭;443:开放”</summary>
        public string PortsText => NetworkDiagnosticsService.FormatPorts(Ports);

        /// <summary>详情页结果面板可读文本</summary>
        public string SummaryText
        {
            get
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine(Online
                    ? $"Ping：正常（{PingMs ?? 0} ms）"
                    : "Ping：无响应（离线）");
                sb.AppendLine($"DNS：{(DnsOk ? "正常" : "失败")}");
                if (Ports.Count > 0)
                {
                    sb.AppendLine(string.Join(" / ", Ports.Select(p => $"TCP {p.Port}：{(p.Open ? "开放" : "关闭")}")));
                }
                return sb.ToString().TrimEnd();
            }
        }
    }

    /// <summary>
    /// 网络诊断统一入口（系统内唯一 Ping/DNS/TCP 封装，禁止各模块重复实现）：
    /// - Ping：复用 <see cref="LanScanner.PingOnceAsync"/>（600ms 超时、异常安全、返回延迟）
    /// - DNS：Dns.GetHostEntryAsync 带 3s 超时
    /// - TCP：复用 <see cref="AssetDiscoveryService.ProbeTcpPort"/>（逐端口，1.5s 短超时）
    /// </summary>
    public static class NetworkDiagnosticsService
    {
        /// <summary>DNS 解析超时</summary>
        public static readonly TimeSpan DnsTimeout = TimeSpan.FromSeconds(3);

        /// <summary>默认探测端口（网络设备管理常见端口）</summary>
        public static readonly int[] DefaultPorts = { 22, 80, 443 };

        /// <summary>
        /// 对单台设备执行检测：Ping → DNS → 逐端口 TCP。
        /// host 可为 IP 或主机名；ports 为空时跳过 TCP 探测。
        /// </summary>
        public static async Task<NetworkDiagResult> CheckAsync(string host, int[]? ports, CancellationToken cancellationToken = default)
        {
            NetworkDiagResult result = new NetworkDiagResult();
            if (string.IsNullOrWhiteSpace(host))
            {
                result.Online = false;
                result.DnsOk = false;
                return result;
            }

            host = host.Trim();
            cancellationToken.ThrowIfCancellationRequested();

            IPAddress? targetIp = null;
            if (IPAddress.TryParse(host, out IPAddress? parsed))
            {
                if (parsed.AddressFamily == AddressFamily.InterNetwork)
                {
                    targetIp = parsed;
                }

                // IP 场景：DNS 正向/反向解析探测（带超时，不阻塞主结果）
                result.DnsOk = await ResolveDnsAsync(host, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                // 主机名场景：通过 DNS 解析出实际目标 IPv4
                try
                {
                    IPHostEntry entry = await Dns.GetHostEntryAsync(host)
                        .WaitAsync(DnsTimeout, cancellationToken)
                        .ConfigureAwait(false);
                    if (entry.AddressList != null && entry.AddressList.Length > 0)
                    {
                        result.DnsOk = true;
                        targetIp = entry.AddressList.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
                    }
                    else
                    {
                        result.DnsOk = false;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex) when (ex is SocketException or OperationCanceledException or TimeoutException or ArgumentException)
                {
                    result.DnsOk = false;
                }
            }

            // 1) Ping（目标 IP 存在时发起真实 Ping；无法解析到 IP 则直接判定为离线）
            if (targetIp != null)
            {
                (bool alive, int? pingMs) = await LanScanner.PingOnceAsync(targetIp, cancellationToken).ConfigureAwait(false);
                result.Online = alive;
                result.PingMs = pingMs;
            }
            else
            {
                result.Online = false;
                result.PingMs = null;
            }

            // 2) TCP 端口（真正异步并行探测，支持取消；DNS 解析失败时跳过避免无意义阻塞）
            if (ports != null && ports.Length > 0 && targetIp != null)
            {
                string probeTarget = targetIp.ToString();
                int[] distinctPorts = ports.Distinct().ToArray();
                var probeTasks = distinctPorts.Select(async port => new PortProbeResult
                {
                    Port = port,
                    Open = await AssetDiscoveryService.ProbeTcpPortAsync(probeTarget, port, 1500, cancellationToken).ConfigureAwait(false)
                });
                PortProbeResult[] probed = await Task.WhenAll(probeTasks).ConfigureAwait(false);
                result.Ports.AddRange(probed);
            }

            return result;
        }

        /// <summary>DNS 正向解析（3s 超时；外部取消传播，超时/解析失败视为失败）</summary>
        public static async Task<bool> ResolveDnsAsync(string host, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            try
            {
                IPHostEntry entry = await Dns.GetHostEntryAsync(host.Trim())
                    .WaitAsync(DnsTimeout, cancellationToken)
                    .ConfigureAwait(false);
                return entry.AddressList != null && entry.AddressList.Length > 0;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException or TimeoutException or ArgumentException)
            {
                return false;
            }
        }

        /// <summary>
        /// 探测单台主机的多个端口（逐端口短超时，复用 <see cref="AssetDiscoveryService.ProbeTcpPort"/>），
        /// 返回按端口号排序的结果。阻塞调用——调用方应在 Task.Run 后台线程使用（扫描窗口按主机并行）。
        /// </summary>
        public static List<PortProbeResult> ProbePorts(string host, IEnumerable<int> ports, int timeoutMs = 1500)
        {
            return ports.Distinct().OrderBy(p => p)
                .Select(port => new PortProbeResult
                {
                    Port = port,
                    Open = AssetDiscoveryService.ProbeTcpPort(host, port, timeoutMs)
                })
                .ToList();
        }

        /// <summary>
        /// 状态分类：
        /// 1. Ping 不通 → 离线；
        /// 2. Ping 正常且探测端口中至少有 1 个开放（如 Web 80/443 或 SSH 22）或未测端口 → 在线；
        /// 3. Ping 正常但所有探测端口全部关闭（管理服务未开启或被防火墙拦截）→ 端口异常。
        /// </summary>
        public static string ClassifyStatus(bool online, IReadOnlyList<PortProbeResult> ports)
        {
            if (!online) return NetStatus.Offline;
            if (ports != null && ports.Count > 0)
            {
                bool anyOpen = ports.Any(p => p.Open);
                if (!anyOpen)
                {
                    return NetStatus.Abnormal;
                }
            }
            return NetStatus.Online;
        }

        /// <summary>端口摘要文本（如 “22:开放;80:关闭;443:开放”），供 Network_Check_Logs.Tcp_Ports 落库</summary>
        public static string FormatPorts(IReadOnlyList<PortProbeResult> ports)
        {
            if (ports == null || ports.Count == 0) return string.Empty;
            return string.Join(";", ports.Select(p => $"{p.Port}:{(p.Open ? "开放" : "关闭")}"));
        }

        /// <summary>从可能含分号/逗号/空格/CIDR/端口的 IP 字段中取第一个有效 IPv4 地址</summary>
        public static string FirstIp(string? ipField)
        {
            if (string.IsNullOrWhiteSpace(ipField)) return string.Empty;
            foreach (string rawPart in ipField.Split(new[] { ';', ',', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = rawPart.Trim();
                int slashIdx = candidate.IndexOf('/');
                if (slashIdx > 0) candidate = candidate[..slashIdx];
                int colonIdx = candidate.IndexOf(':');
                if (colonIdx > 0 && candidate.IndexOf(':', colonIdx + 1) < 0)
                {
                    candidate = candidate[..colonIdx];
                }

                if (IPAddress.TryParse(candidate, out IPAddress? parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
                {
                    return parsed.ToString();
                }
            }
            return string.Empty;
        }
    }
}
