using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Renci.SshNet;

namespace ITAssetManager
{
    /// <summary>
    /// 异构网络资产多协议探测服务 (macOS / Linux / WinRM / 网络终端)
    /// 解决痛点：现代全球化企业中研发团队 Mac (30%+) 及 Linux 服务器混部，
    /// 传统 WMI 盲扫导致大量 135 端口超时或失败；本服务通过端口指纹预探测
    /// 智能分流至 SSH (22)、WinRM (5985/5986)、WMI/DCOM (135) 与 SNMP。
    /// </summary>
    public static class HeterogeneousDiscoveryService
    {
        public enum ProtocolEndpoint
        {
            Unknown,
            WindowsWmi,    // TCP 135 / 445
            WindowsWinRM,  // TCP 5985 / 5986
            LinuxOrMacSsh, // TCP 22
            NetworkDevice  // TCP 9100 / 80 / 443 / UDP 161
        }

        /// <summary>
        /// 快速嗅探目标主机的开放端口指纹（并发探测 135, 5985, 22），耗时通常在 300~800ms
        /// </summary>
        public static async Task<ProtocolEndpoint> SniffProtocolAsync(string host, int timeoutMs = 800, CancellationToken ct = default)
        {
            // 并行探测 5985 (WinRM), 135 (WMI), 22 (SSH)
            Task<bool> taskWinRM = ProbePortAsync(host, 5985, timeoutMs, ct);
            Task<bool> taskWmi = ProbePortAsync(host, 135, timeoutMs, ct);
            Task<bool> taskSsh = ProbePortAsync(host, 22, timeoutMs, ct);

            await Task.WhenAll(taskWinRM, taskWmi, taskSsh).ConfigureAwait(false);

            if (taskWinRM.Result) return ProtocolEndpoint.WindowsWinRM;
            if (taskWmi.Result) return ProtocolEndpoint.WindowsWmi;
            if (taskSsh.Result) return ProtocolEndpoint.LinuxOrMacSsh;

            // 并行快速探测 9100 / 80 判断是否为打印机/网络设备
            Task<bool> taskPrint = ProbePortAsync(host, 9100, 500, ct);
            Task<bool> taskHttp = ProbePortAsync(host, 80, 500, ct);
            await Task.WhenAll(taskPrint, taskHttp).ConfigureAwait(false);
            if (taskPrint.Result || taskHttp.Result)
            {
                return ProtocolEndpoint.NetworkDevice;
            }

            return ProtocolEndpoint.Unknown;
        }

        /// <summary>
        /// 探测单个 TCP 端口连通性
        /// </summary>
        public static async Task<bool> ProbePortAsync(string host, int port, int timeoutMs = 800, CancellationToken ct = default)
        {
            try
            {
                using var client = new TcpClient();
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeoutMs);
                await client.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);
                return client.Connected;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 测试 SSH 连通性与凭据鉴权
        /// </summary>
        public static async Task<MachineDiscoveryResult> TestSshConnectionAsync(
            string host,
            DiscoveryCredentials credentials,
            CancellationToken ct = default)
        {
            var res = new MachineDiscoveryResult { Host = host, Protocol = "SSH" };
            bool portOpen = await ProbePortAsync(host, 22, 1000, ct).ConfigureAwait(false);
            if (!portOpen)
            {
                res.Success = false;
                res.ErrorMessage = "SSH 连接失败：目标主机 22 端口不可达或防火墙拦截";
                return res;
            }

            if (string.IsNullOrWhiteSpace(credentials.Username) || string.IsNullOrWhiteSpace(credentials.Password))
            {
                string banner = await GrabSshBannerAsync(host, 22, 1000, ct).ConfigureAwait(false);
                res.Success = !string.IsNullOrEmpty(banner);
                res.ErrorMessage = res.Success ? string.Empty : "SSH 握手未响应";
                res.OS = banner;
                return res;
            }

            return await Task.Run(() =>
            {
                try
                {
                    var connInfo = new ConnectionInfo(host, 22, credentials.Username,
                        new PasswordAuthenticationMethod(credentials.Username, credentials.Password))
                    {
                        Timeout = TimeSpan.FromSeconds(5)
                    };

                    using var client = new SshClient(connInfo);
                    AttachTofuHostKeyVerification(client, host);
                    client.Connect();
                    res.Success = client.IsConnected;
                    if (res.Success)
                    {
                        res.HostName = RunCmd(client, "hostname").Trim();
                        client.Disconnect();
                    }
                    return res;
                }
                catch (Exception ex)
                {
                    res.Success = false;
                    res.ErrorMessage = $"SSH 鉴权失败：{ex.Message}";
                    return res;
                }
            }, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// 针对 macOS / Linux 主机通过 SSH 采集硬件与系统信息。
        /// 若有账号密码则登录读取详细硬件 (CPU/RAM/Disk/SN)；
        /// 若无凭据或连接被拒，则通过 SSH 服务端 Banner 特征自动识别操作系统。
        /// </summary>
        public static async Task<MachineDiscoveryResult> CollectViaSshAsync(
            string host,
            DiscoveryCredentials credentials,
            CancellationToken ct = default)
        {
            var result = new MachineDiscoveryResult
            {
                Host = host,
                Protocol = "SSH",
                DeviceType = "电脑终端",
                IPAddress = System.Net.IPAddress.TryParse(host, out _) ? host : string.Empty
            };

            // 1. 如果没有提供明确账号或密码，尝试读取 SSH Banner 做轻量级无凭据指纹识别
            if (string.IsNullOrWhiteSpace(credentials.Username) || string.IsNullOrWhiteSpace(credentials.Password))
            {
                string banner = await GrabSshBannerAsync(host, 22, 1200, ct).ConfigureAwait(false);
                if (!string.IsNullOrEmpty(banner))
                {
                    result.Success = true;
                    result.HostName = host;
                    result.SwNo = host;
                    if (banner.Contains("Darwin", StringComparison.OrdinalIgnoreCase) ||
                        banner.Contains("Apple", StringComparison.OrdinalIgnoreCase))
                    {
                        result.Brand = "Apple";
                        result.DeviceType = "苹果电脑 (Mac)";
                        result.OS = "macOS (由 SSH 指纹识别)";
                    }
                    else if (banner.Contains("Ubuntu", StringComparison.OrdinalIgnoreCase))
                    {
                        result.DeviceType = "Linux 服务器";
                        result.OS = "Ubuntu Linux (SSH 指纹)";
                    }
                    else if (banner.Contains("Debian", StringComparison.OrdinalIgnoreCase))
                    {
                        result.DeviceType = "Linux 服务器";
                        result.OS = "Debian Linux (SSH 指纹)";
                    }
                    else
                    {
                        result.DeviceType = "Linux/Unix 终端";
                        result.OS = banner;
                    }
                    result.ErrorMessage = string.Empty;
                    return result;
                }

                result.Success = false;
                result.ErrorMessage = "SSH 未提供有效账号密码，且无法获取 22 端口服务 Banner";
                return result;
            }

            // 2. 有账号密码，执行安全 SSH 登录采集详细硬件
            return await Task.Run(() =>
            {
                try
                {
                    ct.ThrowIfCancellationRequested();
                    var connInfo = new ConnectionInfo(host, 22, credentials.Username,
                        new PasswordAuthenticationMethod(credentials.Username, credentials.Password))
                    {
                        Timeout = TimeSpan.FromSeconds(8)
                    };

                    using var client = new SshClient(connInfo);
                    using var cancelReg = ct.Register(() => { try { client.Dispose(); } catch { } });
                    AttachTofuHostKeyVerification(client, host);
                    client.Connect();

                    if (!client.IsConnected)
                    {
                        result.Success = false;
                        result.ErrorMessage = "SSH 连接失败";
                        return result;
                    }

                    ct.ThrowIfCancellationRequested();
                    // 判断是 macOS 还是 Linux
                    string uname = RunCmd(client, "uname -s").Trim();
                    if (uname.Equals("Darwin", StringComparison.OrdinalIgnoreCase))
                    {
                        // ===== macOS 资产采集 =====
                        result.Brand = "Apple";
                        result.DeviceType = "苹果笔记本/工作站 (Mac)";
                        result.HostName = RunCmd(client, "scutil --get ComputerName").Trim();
                        if (string.IsNullOrEmpty(result.HostName)) result.HostName = RunCmd(client, "hostname").Trim();

                        string osVer = RunCmd(client, "sw_vers -productVersion").Trim();
                        string osBuild = RunCmd(client, "sw_vers -buildVersion").Trim();
                        result.OS = $"macOS {osVer} ({osBuild})";

                        ct.ThrowIfCancellationRequested();
                        // 硬件型号与序列号
                        string hwModel = RunCmd(client, "sysctl -n hw.model").Trim();
                        result.Model = hwModel;

                        string hwMem = RunCmd(client, "sysctl -n hw.memsize").Trim();
                        if (long.TryParse(hwMem, out long bytes))
                        {
                            result.RAM = $"{Math.Round((double)bytes / 1024 / 1024 / 1024, 1)} GB";
                        }

                        string cpuName = RunCmd(client, "sysctl -n machdep.cpu.brand_string").Trim();
                        result.Processor = cpuName;

                        string sn = RunCmd(client, "system_profiler SPHardwareDataType | awk '/Serial/ {print $4}'").Trim();
                        result.HostSN = sn;

                        string mac = RunCmd(client, "ifconfig en0 2>/dev/null | awk '/ether/ {print $2}'").Trim();
                        if (!string.IsNullOrWhiteSpace(mac)) result.MacAddress = mac.ToUpperInvariant();

                        string disk = RunCmd(client, "df -Hg / 2>/dev/null | awk 'NR==2 {print $2\"GB (可用 \"$4\"GB)\"}'").Trim();
                        if (!string.IsNullOrWhiteSpace(disk)) result.HardDisk = disk;

                        result.OwnerName = RunCmd(client, "whoami").Trim();
                        result.SwNo = !string.IsNullOrWhiteSpace(result.HostName) ? result.HostName : host;
                        result.Success = true;
                    }
                    else
                    {
                        // ===== Linux 资产采集（强制 LC_ALL=C 规避非英文系统输出格式差异） =====
                        result.DeviceType = "Linux 服务器";
                        result.HostName = RunCmd(client, "hostname").Trim();
                        result.OwnerName = RunCmd(client, "whoami").Trim();

                        ct.ThrowIfCancellationRequested();
                        // OS 版本（排除换行防跨行污染）
                        string osRelease = RunCmd(client, "cat /etc/os-release 2>/dev/null");
                        var matchName = Regex.Match(osRelease, "PRETTY_NAME=\"?([^\"\\r\\n]+)\"?");
                        result.OS = matchName.Success ? matchName.Groups[1].Value.Trim() : $"Linux {uname}";

                        // CPU
                        string cpuInfo = RunCmd(client, "LC_ALL=C lscpu 2>/dev/null || cat /proc/cpuinfo 2>/dev/null");
                        var matchCpu = Regex.Match(cpuInfo, @"Model name:\s*([^\r\n]+)", RegexOptions.IgnoreCase);
                        result.Processor = matchCpu.Success ? matchCpu.Groups[1].Value.Trim() : "x86_64 CPU";

                        // RAM
                        string memInfo = RunCmd(client, "LC_ALL=C free -m 2>/dev/null | awk '/Mem:/ {print $2}'").Trim();
                        if (int.TryParse(memInfo, out int mb))
                        {
                            result.RAM = $"{Math.Round(mb / 1024.0, 1)} GB";
                        }

                        ct.ThrowIfCancellationRequested();
                        // 磁盘与物理 MAC
                        string disk = RunCmd(client, "LC_ALL=C df -BG --total 2>/dev/null | awk '/^total/ {print $2\" (可用 \"$4\")\"}'").Trim();
                        if (!string.IsNullOrWhiteSpace(disk)) result.HardDisk = disk;

                        string mac = RunCmd(client, "LC_ALL=C ip -o link show 2>/dev/null | awk '/link\\/ether/ && !/lo:/ {print $17; exit}'").Trim();
                        if (!string.IsNullOrWhiteSpace(mac)) result.MacAddress = mac.ToUpperInvariant();

                        // 主机 SN
                        string sn = RunCmd(client, "cat /sys/class/dmi/id/product_serial 2>/dev/null").Trim();
                        result.HostSN = !string.IsNullOrEmpty(sn) && !sn.Equals("None", StringComparison.OrdinalIgnoreCase) ? sn : string.Empty;

                        string brand = RunCmd(client, "cat /sys/class/dmi/id/sys_vendor 2>/dev/null").Trim();
                        result.Brand = !string.IsNullOrEmpty(brand) ? brand : "Linux PC";

                        string model = RunCmd(client, "cat /sys/class/dmi/id/product_name 2>/dev/null").Trim();
                        result.Model = !string.IsNullOrEmpty(model) ? model : "Generic Linux Host";

                        if (string.IsNullOrWhiteSpace(result.HostName)) result.HostName = host;
                        result.SwNo = result.HostName;
                        result.Success = true;
                    }

                    client.Disconnect();
                    return result;
                }
                catch (OperationCanceledException)
                {
                    result.Success = false;
                    result.ErrorMessage = "已取消";
                    return result;
                }
                catch (Exception ex)
                {
                    result.Success = false;
                    result.ErrorMessage = $"SSH 采集失败：{ex.Message}";
                    return result;
                }
            }, ct).ConfigureAwait(false);
        }

        // TOFU（首次信任并钉扎）SSH 主机指纹表：防止后续扫描遭遇 MITM 伪造主机窃取管理员 SSH 凭据
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> s_knownSshHostFingerprints = new(StringComparer.OrdinalIgnoreCase);

        private static void AttachTofuHostKeyVerification(SshClient client, string host)
        {
            client.HostKeyReceived += (_, e) =>
            {
                if (e.HostKey == null || e.HostKey.Length == 0)
                {
                    e.CanTrust = false;
                    return;
                }
                string sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(e.HostKey));
                string existing = s_knownSshHostFingerprints.GetOrAdd(host, sha256);
                if (!string.Equals(existing, sha256, StringComparison.Ordinal))
                {
                    AppLogger.Warn($"[SSH MITM 防护] 主机 {host} 公钥指纹发生变更（预期 {existing[..16]}...，实测 {sha256[..16]}...），已拦截连接。");
                    e.CanTrust = false;
                }
                else
                {
                    e.CanTrust = true;
                }
            };
        }

        private static string RunCmd(SshClient client, string cmd)
        {
            try
            {
                using var command = client.CreateCommand(cmd);
                command.CommandTimeout = TimeSpan.FromSeconds(10);
                return command.Execute() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// 抓取 TCP 22 端口服务端的初始握手 Banner（例如 "SSH-2.0-OpenSSH_9.6 Darwin"）
        /// </summary>
        public static async Task<string> GrabSshBannerAsync(string host, int port = 22, int timeoutMs = 1200, CancellationToken ct = default)
        {
            try
            {
                using var client = new TcpClient();
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeoutMs);
                await client.ConnectAsync(host, port, cts.Token).ConfigureAwait(false);
                using var stream = client.GetStream();
                byte[] buffer = new byte[256];
                int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, cts.Token).ConfigureAwait(false);
                if (bytesRead > 0)
                {
                    return Encoding.UTF8.GetString(buffer, 0, bytesRead).Trim();
                }
            }
            catch
            {
                // ignored
            }
            return string.Empty;
        }
    }
}
