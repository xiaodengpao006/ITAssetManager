using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace ITAssetManager
{
    /// <summary>
    /// 资产收集核心服务：通过 WMI 远程读取单台 Windows 电脑的硬件、系统与软件信息。
    /// WMI 为同步阻塞调用，由调用方用 Task.Run + 超时包装。
    /// </summary>
    public class AssetDiscoveryService
    {
        /// <summary>采集模式：快速（核心硬件，跳过防毒/显示器/电池/软件）</summary>
        public const string CollectModeQuick = "快速";

        /// <summary>采集模式：标准（全部硬件，跳过软件清单）——默认</summary>
        public const string CollectModeStandard = "标准";

        /// <summary>采集模式：完整（全部硬件 + 软件清单，最慢）</summary>
        public const string CollectModeFull = "完整";

        /// <summary>采集模式：自定义（按 CollectOptions 勾选的可选慢项采集）</summary>
        public const string CollectModeCustom = "自定义";

        /// <summary>全部合法采集模式（UI 下拉与设置校验共用）</summary>
        public static readonly string[] CollectModes = { CollectModeQuick, CollectModeStandard, CollectModeFull, CollectModeCustom };

        /// <summary>单台机器采集超时时间</summary>
        public static readonly TimeSpan MachineTimeout = TimeSpan.FromSeconds(30);

        /// <summary>采集失败最大重试次数（指数退避）</summary>
        public const int MaxRetries = 2;

        /// <summary>重试基础延迟（第 1 次重试前等待）</summary>
        public static readonly TimeSpan RetryBaseDelay = TimeSpan.FromSeconds(1);

        /// <summary>重试延迟上限（防止退避过长）</summary>
        public static readonly TimeSpan RetryMaxDelay = TimeSpan.FromSeconds(15);

        /// <summary>
        /// 指数退避延迟：第 1 次重试等 1s、第 2 次等 2s、第 3 次等 4s……上限 <see cref="RetryMaxDelay"/>。
        /// attempt 从 1 开始（表示第几次重试）。纯逻辑，可单元测试。
        /// </summary>
        public static TimeSpan ComputeRetryDelay(int attempt)
        {
            if (attempt <= 1) return RetryBaseDelay;
            double seconds = RetryBaseDelay.TotalSeconds * Math.Pow(2, attempt - 1);
            return TimeSpan.FromSeconds(Math.Min(seconds, RetryMaxDelay.TotalSeconds));
        }

        /// <summary>
        /// 带自动重试的采集：失败（非取消）按指数退避重试最多 <paramref name="maxRetries"/> 次，
        /// 每次重试前通过 <paramref name="onRetry"/> 回调记录重试日志（可能从后台线程调用）。
        /// 最终失败时返回最后一次的结果（含最新失败原因）。
        /// </summary>
        public static async Task<MachineDiscoveryResult> CollectWithRetryAsync(
            string host,
            DiscoveryCredentials credentials,
            Action<string>? onRetry = null,
            int maxRetries = MaxRetries,
            CancellationToken cancellationToken = default,
            CollectOptions? options = null)
        {
            MachineDiscoveryResult last = new MachineDiscoveryResult
            {
                Host = host,
                Success = false,
                ErrorMessage = "未执行"
            };

            for (int attempt = 0; attempt <= maxRetries; attempt++)
            {
                if (cancellationToken.IsCancellationRequested) break;

                last = await CollectWithTimeoutAsync(host, credentials, cancellationToken, options);
                if (last.Success || last.ErrorMessage == "已取消") return last;

                // 仅对瞬时性失败重试（超时/其他）：RPC不可达、权限不足、离线是确定性失败，
                // 重试无益且会拖慢整体进度（每台最多白等 (maxRetries+1) 倍时间）。
                if (attempt >= maxRetries || !IsTransientFailure(last.ErrorMessage)) return last;

                TimeSpan delay = ComputeRetryDelay(attempt + 1);
                onRetry?.Invoke($"{host} 第 {attempt + 1}/{maxRetries} 次采集失败（{last.ErrorMessage}），{delay.TotalSeconds:0} 秒后自动重试…");
                try { await Task.Delay(delay, cancellationToken); }
                catch (OperationCanceledException) { break; }
            }

            return last;
        }

        /// <summary>
        /// 混合网段多凭据轮询采集：在首选凭据认证被拒（0x80070005/拒绝访问/密码错误）时，
        /// 自动依序轮询尝试备选凭据池（如脱域本地管理员、LAPS、Linux SSH凭据等），避免混合网段多次重复手工重扫。
        /// </summary>
        public static async Task<MachineDiscoveryResult> CollectWithCredentialPoolAsync(
            string host,
            IReadOnlyList<DiscoveryCredentials> credentialPool,
            Action<string>? onRetry = null,
            int maxRetries = MaxRetries,
            CancellationToken cancellationToken = default,
            CollectOptions? options = null)
        {
            if (credentialPool == null || credentialPool.Count == 0)
            {
                return await CollectWithRetryAsync(host, new DiscoveryCredentials(), onRetry, maxRetries, cancellationToken, options);
            }

            MachineDiscoveryResult last = new MachineDiscoveryResult
            {
                Host = host,
                Success = false,
                ErrorMessage = "未执行"
            };

            for (int i = 0; i < credentialPool.Count; i++)
            {
                if (cancellationToken.IsCancellationRequested) break;
                var cred = credentialPool[i];

                last = await CollectWithRetryAsync(host, cred, onRetry, maxRetries, cancellationToken, options);
                if (last.Success || last.ErrorMessage == "已取消")
                {
                    if (last.Success && i > 0 && !string.IsNullOrEmpty(cred.Username))
                    {
                        last.Notes += $" [通过凭据池切换 {cred.Username} 成功采集]";
                    }
                    return last;
                }

                // 统一使用 ClassifyFailure 判断认证/权限类错误（兼容 FriendlyError 翻译后的中文错误文案），
                // 仅认证失败才继续轮询下一个凭据；离线或网络不可达直接返回不再徒劳轮询
                bool isAuthFailure = !last.Success && ClassifyFailure(last.ErrorMessage) == FailureAccessDenied;

                if (!isAuthFailure)
                {
                    break;
                }

                if (i < credentialPool.Count - 1)
                {
                    var next = credentialPool[i + 1];
                    string nextName = string.IsNullOrEmpty(next.Username) ? "当前登录用户" : next.Username;
                    onRetry?.Invoke($"{host} 凭据【{cred.Username}】认证被拒，正在尝试轮询池备选凭据【{nextName}】...");
                }
            }

            return last;
        }

        /// <summary>
        /// 判断失败是否为瞬时性（超时/其他）：此类失败重试可能成功；RPC 不可达、权限不足、离线为确定性失败，不值得重试。
        /// </summary>
        private static bool IsTransientFailure(string? errorMessage)
        {
            string category = ClassifyFailure(errorMessage);
            return category == FailureTimeout || category == FailureOther;
        }

        /// <summary>
        /// 构建远程连接选项：默认使用当前 Windows 凭据；也可指定域账号或本地(非域)账号。
        /// 域账号填 域+账号+密码；本地账号(工作组/非域机器)将“域”留空即可，
        /// 该账号需在目标机 Administrators 组，且目标机需设置 LocalAccountTokenFilterPolicy=1。
        /// </summary>
        [SupportedOSPlatform("windows")]
        private static ConnectionOptions BuildConnectionOptions(DiscoveryCredentials credentials)
        {
            ConnectionOptions options = new ConnectionOptions { Timeout = TimeSpan.FromSeconds(15) };

            if (credentials != null && !credentials.UseCurrentUser)
            {
                options.Username = credentials.Username;
                options.Password = credentials.Password;
                if (!string.IsNullOrWhiteSpace(credentials.Domain))
                {
                    options.Authority = "ntlmdomain:" + credentials.Domain;
                }
                options.Authentication = AuthenticationLevel.PacketPrivacy;
            }

            return options;
        }

        /// <summary>
        /// 解析 Windows 登录格式的账号：支持「域\账号」(DOMAIN\admin)、「账号@域」(admin@DOMAIN)、
        /// 以及纯账号（域留空=本地账号），与 Windows 11 登录界面的输入习惯一致。纯逻辑，可单元测试。
        /// </summary>
        public static (string Domain, string Username) SplitAccount(string account)
        {
            string a = (account ?? string.Empty).Trim();
            int slash = a.IndexOf('\\');
            if (slash > 0 && slash < a.Length - 1)
            {
                return (a.Substring(0, slash).Trim(), a.Substring(slash + 1).Trim());
            }
            int at = a.IndexOf('@');
            if (at > 0 && at < a.Length - 1)
            {
                return (a.Substring(at + 1).Trim(), a.Substring(0, at).Trim());
            }
            return (string.Empty, a);
        }

        /// <summary>把 域+账号 组合成 Windows 登录格式（域非空时 域\账号），供界面回显/凭据模板填充使用</summary>
        public static string CombineAccount(string domain, string username)
        {
            string d = (domain ?? string.Empty).Trim();
            string u = (username ?? string.Empty).Trim();
            if (d.Length == 0) return u;
            return u.Length == 0 ? d : d + "\\" + u;
        }

        /// <summary>
        /// 构建 WMI 命名空间路径：形如 \\主机名\root\cimv2（wmiNamespace 不含开头反斜杠）。
        /// 单独抽出便于单元测试，防止反斜杠数量回归导致 WMI 连接失败。
        /// </summary>
        public static string BuildScopePath(string host, string wmiNamespace = @"root\cimv2")
        {
            return @"\\" + host + @"\" + wmiNamespace;
        }

        /// <summary>
        /// 针对启用 Windows LAPS 动态凭据的场景，在发起远程连接前动态解析对应主机的管理员密码
        /// </summary>
        public static DiscoveryCredentials ResolveEffectiveCredentials(string host, DiscoveryCredentials credentials)
        {
            if (!OperatingSystem.IsWindows() || !credentials.UseLaps || string.IsNullOrWhiteSpace(host) || IsLocalHost(host))
                return credentials;

            try
            {
                var lapsRes = LapsCredentialService.QueryLapsPasswordAsync(host).GetAwaiter().GetResult();
                if (lapsRes.Success && !string.IsNullOrWhiteSpace(lapsRes.Password))
                {
                    return new DiscoveryCredentials
                    {
                        Username = string.IsNullOrWhiteSpace(credentials.LapsAccount) ? "Administrator" : credentials.LapsAccount,
                        Password = lapsRes.Password,
                        Domain = credentials.Domain,
                        ProtocolMode = credentials.ProtocolMode,
                        UseLaps = true,
                        LapsAccount = credentials.LapsAccount
                    };
                }
            }
            catch
            {
                // 若 LAPS 查询异常（如非域环境），优雅回退到用户手工填写的密码
            }
            return credentials;
        }

        /// <summary>
        /// 快速测试单台机器的 WMI 连通性与凭据（只建连，不采集数据，用于“测试连接”/“批量预检”）
        /// </summary>
        public static MachineDiscoveryResult TestConnection(string host, DiscoveryCredentials credentials)
        {
            MachineDiscoveryResult result = new MachineDiscoveryResult { Host = host };
            if (!OperatingSystem.IsWindows())
            {
                result.ErrorMessage = "仅 Windows 平台支持 WMI 连通性探测";
                return result;
            }

            try
            {
                DiscoveryCredentials effectiveCredentials = ResolveEffectiveCredentials(host, credentials);
                ConnectionOptions options = BuildConnectionOptions(effectiveCredentials);
                ManagementScope scope = new ManagementScope(BuildScopePath(host), options);
                scope.Connect();
                result.Success = true;
            }
            catch (Exception ex)
            {
                result.Success = false;
                if (IsRpcUnavailableError(ex.Message))
                {
                    result.ErrorMessage = "WMI 连接失败（0x800706BA RPC 服务器不可达）：" +
                        DescribeRpcFailure(ProbeTcpPort(host, 135));
                }
                else
                {
                    result.ErrorMessage = FriendlyError(ex, credentials);
                }
            }

            return result;
        }

        /// <summary>
        /// 带超时的异步连通性预检（只建连，速度快；批量预检用，支持 Windows LAPS 与 SSH/WinRM/WMI 多协议自适应）
        /// </summary>
        public static async Task<MachineDiscoveryResult> TestConnectionWithTimeoutAsync(
            string host, DiscoveryCredentials credentials, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return new MachineDiscoveryResult { Host = host, Success = false, ErrorMessage = "已取消" };

            DiscoveryCredentials effectiveCredentials = credentials;
            if (OperatingSystem.IsWindows() && credentials.UseLaps && !string.IsNullOrWhiteSpace(host) && !IsLocalHost(host))
            {
                var lapsRes = await LapsCredentialService.QueryLapsPasswordAsync(host).ConfigureAwait(false);
                if (lapsRes.Success && !string.IsNullOrWhiteSpace(lapsRes.Password))
                {
                    effectiveCredentials = new DiscoveryCredentials
                    {
                        Username = string.IsNullOrWhiteSpace(credentials.LapsAccount) ? "Administrator" : credentials.LapsAccount,
                        Password = lapsRes.Password,
                        Domain = credentials.Domain,
                        ProtocolMode = credentials.ProtocolMode,
                        UseLaps = true,
                        LapsAccount = credentials.LapsAccount
                    };
                }
            }

            string mode = credentials.ProtocolMode ?? "Auto";
            if (!IsLocalHost(host))
            {
                if (mode.Equals("SSH", StringComparison.OrdinalIgnoreCase))
                {
                    return await HeterogeneousDiscoveryService.TestSshConnectionAsync(host, effectiveCredentials, cancellationToken).ConfigureAwait(false);
                }

                if (mode.Equals("Auto", StringComparison.OrdinalIgnoreCase))
                {
                    var endpoint = await HeterogeneousDiscoveryService.SniffProtocolAsync(host, 600, cancellationToken).ConfigureAwait(false);
                    if (endpoint == HeterogeneousDiscoveryService.ProtocolEndpoint.LinuxOrMacSsh)
                    {
                        return await HeterogeneousDiscoveryService.TestSshConnectionAsync(host, effectiveCredentials, cancellationToken).ConfigureAwait(false);
                    }
                }

                // 非本机先做快速 TCP 135 探测（1.2s 超时）；若 135 不通，检查 22 是否开放
                if (!await ProbeTcpPortAsync(host, 135, 1200, cancellationToken).ConfigureAwait(false))
                {
                    if (await ProbeTcpPortAsync(host, 22, 600, cancellationToken).ConfigureAwait(false))
                    {
                        return await HeterogeneousDiscoveryService.TestSshConnectionAsync(host, effectiveCredentials, cancellationToken).ConfigureAwait(false);
                    }

                    return new MachineDiscoveryResult
                    {
                        Host = host,
                        Success = false,
                        ErrorMessage = "远程连接失败：135(WMI)、5985(WinRM) 与 22(SSH) 端口均不通（防火墙拦截或主机离线）"
                    };
                }
            }

            CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(8));

            Task<MachineDiscoveryResult> work = Task.Run(() => TestConnection(host, effectiveCredentials));
            // 仅在后台阻塞任务彻底完成后再释放 timeoutCts，杜绝超时返回后后台任务触发 ObjectDisposedException
            _ = work.ContinueWith(_ => timeoutCts.Dispose(), TaskScheduler.Default);

            try
            {
                return await work.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return new MachineDiscoveryResult
                {
                    Host = host,
                    Success = false,
                    ErrorMessage = cancellationToken.IsCancellationRequested ? "已取消" :
                        "预检超时（目标机不可达或 WMI 端口未开放）"
                };
            }
        }

        /// <summary>
        /// 四探针分离预检：Ping / TCP 135 / WMI 连接 / WMI 查询权限 各自独立判定，
        /// 任一环节失败不影响其他环节探测（尽可能给出全部探针结果，精确定位失败环节：
        /// 离线？防火墙拦 135？凭据被拒？权限不足？）。整体带 8 秒上限，避免单台长时间阻塞批量预检。
        /// </summary>
        public static async Task<HostProbeResult> ProbeHostAsync(
            string host, DiscoveryCredentials credentials, CancellationToken cancellationToken = default)
        {
            HostProbeResult result = new HostProbeResult { Host = host };
            List<string> issues = new List<string>();

            using (CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(8));

                // 1) Ping（主机名先做正向 DNS 解析）
                try
                {
                    System.Net.IPAddress? ip = null;
                    if (System.Net.IPAddress.TryParse(host, out System.Net.IPAddress? parsed))
                    {
                        if (parsed.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                        {
                            ip = parsed;
                        }
                        // [未来升级预留] 支持 IPv6 探测
                        // else if (parsed.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6) { ip = parsed; }
                    }
                    else
                    {
                        var addresses = await System.Net.Dns.GetHostAddressesAsync(host, timeoutCts.Token).ConfigureAwait(false);
                        ip = addresses.FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);
                        // [未来升级预留] 支持 IPv6 双栈解析回退
                        // ip ??= addresses.FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6);
                    }
                    if (ip != null)
                    {
                        (bool alive, int? ms) = await LanScanner.PingOnceAsync(ip, timeoutCts.Token).ConfigureAwait(false);
                        result.PingOk = alive;
                        result.PingMs = ms;
                        if (!alive) issues.Add("主机离线/未响应 Ping");
                    }
                    else
                    {
                        issues.Add("主机名解析失败");
                    }
                }
                catch (System.Net.Sockets.SocketException) { issues.Add("主机名解析失败"); }
                catch (OperationCanceledException) { issues.Add("预检超时"); }
                catch { issues.Add("Ping 探测失败"); }

                // 2) TCP 135（WMI 远程端点，纯异步非阻塞探测）
                try
                {
                    result.Tcp135Ok = IsLocalHost(host) || await ProbeTcpPortAsync(host, 135, 1500, timeoutCts.Token).ConfigureAwait(false);
                    if (!result.Tcp135Ok) issues.Add("135 端口不通（防火墙拦截或未放行 WMI）");
                }
                catch (OperationCanceledException) { issues.Add("预检超时"); }
                catch { issues.Add("135 端口探测失败"); }

                // 3) WMI 连接（若 135 端口不通且非本机，直接短路跳过；使用 WaitAsync 强制落实 8 秒上限）
                if (result.Tcp135Ok || IsLocalHost(host))
                {
                    try
                    {
                        MachineDiscoveryResult conn = await Task.Run(() => TestConnection(host, credentials)).WaitAsync(timeoutCts.Token).ConfigureAwait(false);
                        result.WmiOk = conn.Success;
                        if (!result.WmiOk) issues.Add("WMI 连接失败：" + conn.ErrorMessage);
                    }
                    catch (OperationCanceledException)
                    {
                        result.WmiOk = false;
                        issues.Add("WMI 连接预检超时");
                    }
                }
                else
                {
                    result.WmiOk = false;
                }

                // 4) WMI 查询权限（连接成功但查询被拒 = 权限不足，与 RPC 不可达/离线区分开；完整支持 LAPS 动态凭据）
                if (result.WmiOk && OperatingSystem.IsWindows())
                {
                    try
                    {
                        result.PermissionOk = await Task.Run(() =>
                        {
                            if (!OperatingSystem.IsWindows()) return false;
                            DiscoveryCredentials effectiveCreds = ResolveEffectiveCredentials(host, credentials);
                            ConnectionOptions options = BuildConnectionOptions(effectiveCreds);
                            bool isLocal = IsLocalHost(host);
                            if (isLocal)
                            {
                                options.Username = null;
                                options.Password = null;
                                options.Authority = null;
                            }
                            ManagementScope scope = BuildScope(host, @"root\cimv2", options, isLocal);
                            scope.Connect();
                            _ = QueryScalar(scope, "Win32_BIOS", "SerialNumber");
                            return true;
                        }).WaitAsync(timeoutCts.Token).ConfigureAwait(false);
                        if (!result.PermissionOk) issues.Add("WMI 可连接但查询被拒（权限不足）");
                    }
                    catch (OperationCanceledException) { issues.Add("预检超时"); }
                    catch (Exception ex)
                    {
                        result.PermissionOk = false;
                        issues.Add(ClassifyFailure(ex.Message) == FailureAccessDenied
                            ? "WMI 可连接但查询被拒（0x80070005 权限不足）"
                            : "WMI 查询失败：" + ex.Message);
                    }
                }

                result.Detail = string.Join("；", issues);
                return result;
            }
        }

        /// <summary>
        /// 四探针预检日志行（纯逻辑，可单元测试）：Ping 延迟 / TCP 135 / WMI / 权限 分离展示，附失败原因。
        /// 全通前缀 OK，任一失败前缀 FAIL；WMI 未连接时权限显示“未测”。
        /// </summary>
        public static string BuildProbeLine(HostProbeResult p)
        {
            string ping = p.PingOk ? (p.PingMs.HasValue ? $"Ping {p.PingMs}ms" : "Ping OK") : "Ping FAIL";
            string tcp = p.Tcp135Ok ? "135 OK" : "135 FAIL";
            string wmi = p.WmiOk ? "WMI OK" : "WMI FAIL";
            string perm = !p.WmiOk ? "权限 未测" : (p.PermissionOk ? "权限 OK" : "权限不足");
            string detail = string.IsNullOrWhiteSpace(p.Detail) ? string.Empty : " - " + p.Detail;
            return $"{(p.IsHealthy ? "OK " : "FAIL ")}{p.Host}  {ping} | {tcp} | {wmi} | {perm}{detail}";
        }

        /// <summary>
        /// 判断目标是否为“本机”（运行本程序的机器）：匹配 主机名（忽略大小写/域后缀）、
        /// localhost、127.0.0.1、本机 IPv4 地址。纯逻辑，可单元测试；
        /// localIps/machineName 可注入（默认取本机真实环境）。
        /// </summary>
        public static bool IsLocalHost(string host, IReadOnlyCollection<string>? localIps = null, string? machineName = null)
        {
            string h = (host ?? string.Empty).Trim();
            if (h.Length == 0) return false;
            if (h == "." || h.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                h == "127.0.0.1" || h == "::1")
            {
                return true;
            }

            string mn = machineName ?? Environment.MachineName;
            if (h.Equals(mn, StringComparison.OrdinalIgnoreCase)) return true;

            // 带/不带域后缀的主机名互相匹配（PC-01 ⇄ PC-01.company.com）
            if (mn.IndexOf('.') < 0 && h.StartsWith(mn + ".", StringComparison.OrdinalIgnoreCase)) return true;
            if (h.IndexOf('.') < 0 && mn.StartsWith(h + ".", StringComparison.OrdinalIgnoreCase)) return true;

            IEnumerable<string> ips = localIps ?? LanScanner.GetLocalIPv4Addresses();
            return ips.Any(ip => ip.Equals(h, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>构建 WMI 作用域：本机用本地路径（无需远程 RPC/防火墙/凭据），远程用 \\主机\命名空间</summary>
        [SupportedOSPlatform("windows")]
        private static ManagementScope BuildScope(string host, string wmiNamespace, ConnectionOptions options, bool local)
        {
            return local
                ? new ManagementScope(wmiNamespace, options)
                : new ManagementScope(BuildScopePath(host, wmiNamespace), options);
        }

        /// <summary>
        /// 采集单台机器（阻塞；请用 <see cref="CollectWithTimeoutAsync"/> 在 UI 侧调用）。
        /// 支持 Windows LAPS 动态管理员凭据与 SSH / WinRM / WMI 异构协议自动路由。
        /// cancellationToken 用于在超时/取消时尽早中止后续查询（WMI 单个调用仍不可中断）。
        /// </summary>
        public static MachineDiscoveryResult Collect(string host, DiscoveryCredentials credentials,
            CancellationToken cancellationToken = default, CollectOptions? options = null)
        {
            MachineDiscoveryResult result = new MachineDiscoveryResult { Host = host };
            bool local = IsLocalHost(host);
            CollectOptions o = options ?? CollectOptions.FromMode(CollectModeStandard);

            DiscoveryCredentials effectiveCredentials = ResolveEffectiveCredentials(host, credentials);
            string mode = credentials.ProtocolMode ?? "Auto";

            PreflightTriageResult triage = PreflightTriageResult.WmiDcom;
            if (!local)
            {
                if (mode.Equals("SSH", StringComparison.OrdinalIgnoreCase))
                {
                    return HeterogeneousDiscoveryService.CollectViaSshAsync(host, effectiveCredentials, cancellationToken).GetAwaiter().GetResult();
                }

                // 全球IT经理级前置探活嗅探分流：600ms 并发探活 5985/135/22/445（兼顾跨 VLAN/VPN 延迟），离线主机极速跳过
                triage = PreflightTriageAsync(host, 600, cancellationToken).GetAwaiter().GetResult();
                if (triage == PreflightTriageResult.OfflineOrBlocked)
                {
                    result.Success = false;
                    result.ErrorMessage = "目标机离线或管理端口（5985/135/22/445）均未开放，前置嗅探极速跳过";
                    return result;
                }

                // 仅在 Auto 模式下才将纯 SSH 端点自动分流至 SSH；若用户显式指定 WMI/WinRM 则严格尊重协议选择
                if (mode.Equals("Auto", StringComparison.OrdinalIgnoreCase) && triage == PreflightTriageResult.LinuxOrMacSsh)
                {
                    return HeterogeneousDiscoveryService.CollectViaSshAsync(host, effectiveCredentials, cancellationToken).GetAwaiter().GetResult();
                }

                result.Protocol = triage == PreflightTriageResult.WinRmPreferred ? "WinRM/WMI" : "WMI";
            }
            else
            {
                result.Protocol = "本地WMI";
            }

            if (!OperatingSystem.IsWindows())
            {
                result.Success = false;
                result.ErrorMessage = "仅 Windows 平台支持 WMI 硬件采集";
                return result;
            }

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                ConnectionOptions connOptions = BuildConnectionOptions(effectiveCredentials);
                if (local)
                {
                    // 本机采集走本地 WMI（本地路径 root\cimv2），不要求域凭据：
                    // 指定账号时若携带 Username/Password，System.Management 会抛
                    // “用户凭据不能用于本地连接”（0x80041064），导致本机采集必然失败。
                    connOptions.Username = null;
                    connOptions.Password = null;
                    connOptions.Authority = null;
                }
                ManagementScope scope = BuildScope(host, @"root\cimv2", connOptions, local);
                scope.Connect();

                // —— 核心硬件（全部模式必采；单项失败不影响其他项）——
                result.HostName = QueryScalar(scope, "Win32_ComputerSystem", "Name") ?? host;
                result.Brand = CleanVendorValue(QueryScalar(scope, "Win32_ComputerSystem", "Manufacturer"));
                result.Model = CleanVendorValue(QueryScalar(scope, "Win32_ComputerSystem", "Model"));
                string rawLogon = QueryScalar(scope, "Win32_ComputerSystem", "UserName") ?? string.Empty;
                result.RawLogonAccount = rawLogon;
                result.OwnerName = StripDomain(rawLogon);
                result.HostSN = CleanVendorValue(QueryScalar(scope, "Win32_BIOS", "SerialNumber"));
                result.DeviceUuid = CleanDeviceUuid(QueryScalar(scope, "Win32_ComputerSystemProduct", "UUID"));
                cancellationToken.ThrowIfCancellationRequested();
                result.Processor = QueryCpu(scope);
                var memInfo = QueryDetailedMemoryInfo(scope);
                result.RAM = memInfo.RamSummary;
                result.MemoryType = memInfo.MemoryType;
                result.MemorySlots = memInfo.MemorySlots;
                result.MemoryDetail = memInfo.MemoryDetail;
                result.OS = BuildOsString(scope);
                result.DeviceType = DetectDeviceType(scope, result.Brand, result.Model, result.HostName);

                // 网络（IP/MAC，过滤虚拟网卡）/ 上次开机（全部模式必采，速度快）
                (List<string> ips, List<string> macs) = QueryNetwork(scope);
                result.IPAddress = string.Join("; ", ips);
                result.MacAddress = string.Join("; ", macs);
                result.LastBootTime = QueryLastBootTime(scope);
                cancellationToken.ThrowIfCancellationRequested();

                // —— 合规与变更比对字段（查询快，全部模式必采）——
                result.DiskSerials = QueryDiskSerials(scope);
                result.VideoController = QueryVideoController(scope);
                var diskInfo = QueryDetailedDiskInfo(scope);
                result.HardDisk = diskInfo.HardDiskSummary;
                result.DiskInterfaceType = diskInfo.DiskType;
                result.DiskModel = diskInfo.DiskModel;
                result.DiskFreePercent = diskInfo.DiskFreePercent;
                result.LastPatchDate = QueryLastPatchDate(scope);

                // —— 端点管理与准入检测（深信服、InTune、Automox）——
                QuerySecurityAndManagementAgents(scope, host, local,
                    out string sangfor, out string inTune, out string automox, out string automoxRemark);
                result.SangforClient = sangfor;
                result.InTune = inTune;
                result.Automox = automox;
                result.AutomoxRemark = automoxRemark;

                result.PatchStale = IsPatchStale(result.LastPatchDate);
                result.SecurityBaseline = BuildSecurityBaseline(result.LastPatchDate, result.PatchStale, result.SangforClient);
                cancellationToken.ThrowIfCancellationRequested();

                // —— Windows 11 升级硬件兼容性综合评估 ——
                (result.CanupgradeToWin11, result.UpgradeToWin11Remark) = EvaluateWin11Compatibility(
                    result.OS, result.Processor, result.RAM, result.HardDisk, host, connOptions, local);
                cancellationToken.ThrowIfCancellationRequested();

                // 可选慢项按 CollectOptions 精确控制（快速/标准/完整由预设生成，自定义由用户勾选）
                if (o.Antivirus)
                {
                    result.Antivirus = QueryAntivirus(host, connOptions, local);
                    result.SecurityHealth = ReadSecurityHealth(host, connOptions, local, result.Antivirus);
                }
                if (o.Battery) result.BatteryHealth = QueryBattery(scope);
                if (o.Monitor) result.Monitor = QueryMonitor(scope);
                cancellationToken.ThrowIfCancellationRequested();

                // 软件清单是最慢的采集项（远程注册表逐项枚举），仅勾选时执行；并同步提取系统已装补丁
                if (o.Software)
                {
                    result.Software = ReadInstalledSoftware(host, connOptions, local, cancellationToken);
                    result.Hotfixes = ReadHotfixes(scope);
                }

                // 资产编号默认取主机名（必须在 USB 取证前赋值，避免取证记录 SwNo 为空）
                result.SwNo = string.IsNullOrWhiteSpace(result.HostName) ? host : result.HostName;

                // —— 移动存储与 U 盘插拔底层取证 (USBSTOR 痕迹) ——
                try
                {
                    if (local)
                    {
                        result.UsbHistories = UsbForensicsService.CollectLocalUsbHistories(result.SwNo, result.HostName);
                    }
                    else
                    {
                        result.UsbHistories = UsbForensicsService.CollectRemoteUsbHistories(host, connOptions, result.SwNo);
                    }
                }
                catch { /* 忽略个别机器取证失败，不影响整机资产入库 */ }

                // —— Agent 本机实机遥测采集（SSD SMART 寿命 / 近30天蓝屏 / 近14天主使用人）——
                if (local)
                {
                    CollectLocalTelemetry(result);
                }

                result.Success = true;
            }
            catch (OperationCanceledException)
            {
                // 超时/取消时尽早返回，避免后续无谓的阻塞查询
                result.Success = false;
                result.ErrorMessage = "已取消";
            }
            catch (Exception ex)
            {
                result.Success = false;
                if (local)
                {
                    // 本机采集失败给本地环境排查提示（WMI 服务/权限）
                    result.ErrorMessage = FriendlyLocalError(ex);
                }
                else if (IsRpcUnavailableError(ex.Message))
                {
                    // “RPC 服务器不可达”是采集失败的常见大头：探测 135 端口，给出可执行的处置建议
                    result.ErrorMessage = "WMI 连接失败（0x800706BA RPC 服务器不可达）：" +
                        DescribeRpcFailure(ProbeTcpPort(host, 135));
                }
                else
                {
                    result.ErrorMessage = FriendlyError(ex, credentials);
                }
            }

            return result;
        }

        /// <summary>
        /// 带超时的异步采集入口（UI 调用）
        /// </summary>
        public static async Task<MachineDiscoveryResult> CollectWithTimeoutAsync(
            string host, DiscoveryCredentials credentials, CancellationToken cancellationToken = default,
            CollectOptions? options = null)
        {
            CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(MachineTimeout);

            // 把超时令牌传进阻塞采集：超时后僵尸任务会在下一个查询边界尽早退出，待任务彻底结束后再释放 timeoutCts 防 ObjectDisposedException
            Task<MachineDiscoveryResult> work = Task.Run(() => Collect(host, credentials, timeoutCts.Token, options));
            _ = work.ContinueWith(_ => timeoutCts.Dispose(), TaskScheduler.Default);

            try
            {
                return await work.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return new MachineDiscoveryResult
                {
                    Host = host,
                    Success = false,
                    ErrorMessage = cancellationToken.IsCancellationRequested ? "已取消" :
                        "采集超时（超过 " + (int)MachineTimeout.TotalSeconds + " 秒）"
                };
            }
        }

        /// <summary>采集报告表头（含失败主机，供一键导出报告）</summary>
        public static readonly string[] ReportHeaders =
        {
            "主机", "主机名", "在线状态", "资产编号", "设备类型", "序列号", "台账比对", "失败原因"
        };

        /// <summary>
        /// 构建采集报告 CSV 文本（表头 + 全部行，含失败主机与原因；不含 BOM）。
        /// 纯逻辑，可单元测试；落盘由调用方负责。
        /// </summary>
        public static string BuildReportCsv(IEnumerable<MachineDiscoveryResult>? results)
        {
            if (results == null) return string.Empty;
            var list = results.ToList();
            if (list.Count == 0) return string.Empty;

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine(string.Join(",", ReportHeaders.Select(h => CsvUtils.Escape(h))));
            foreach (MachineDiscoveryResult r in list.OrderBy(x => x.Host, StringComparer.OrdinalIgnoreCase))
            {
                sb.AppendLine(string.Join(",", BuildReportRow(r).Select(v => CsvUtils.Escape(v))));
            }

            // 尾部追加失败原因分类统计段（RPC不可达/离线/权限不足/超时/其他），报告自含汇总
            var failures = CountFailures(list);
            sb.AppendLine();
            sb.AppendLine(string.Join(",", CsvUtils.Escape("==失败原因统计==")));
            sb.AppendLine(string.Join(",", CsvUtils.Escape(FailureRpc), failures.Rpc));
            sb.AppendLine(string.Join(",", CsvUtils.Escape(FailureOffline), failures.Offline));
            sb.AppendLine(string.Join(",", CsvUtils.Escape(FailureAccessDenied), failures.AccessDenied));
            sb.AppendLine(string.Join(",", CsvUtils.Escape(FailureTimeout), failures.Timeout));
            sb.AppendLine(string.Join(",", CsvUtils.Escape(FailureOther), failures.Other));
            return sb.ToString();
        }

        /// <summary>
        /// 生成「目标机 WMI 放行」批处理脚本内容：筛选失败原因归为 RPC不可达 的主机，
        /// 生成可下发到目标机的 .bat（放行 WMI/远程注册表防火墙规则、启动服务、
        /// 补 135/445/DCOM 动态端口规则、本地账号 Token 策略），并附 PsExec 批量下发示例。
        /// 无可放行主机时返回空串。纯逻辑，可单元测试。
        /// </summary>
        /// <summary>
        /// 提取 RPC 不可达（需放行 WMI）的主机列表（去重、按 IP 排序）。纯逻辑，可单元测试；
        /// WMI 放行脚本生成与审计记录共用同一口径，避免两处各自过滤导致不一致。
        /// </summary>
        public static List<string> GetRpcFailedHosts(IEnumerable<MachineDiscoveryResult>? results)
        {
            if (results == null) return new List<string>();
            return results
                .Where(r => !r.Success && ClassifyFailure(r.ErrorMessage) == FailureRpc)
                .Select(r => r.Host.Trim())
                .Where(h => h.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(h => h, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static string BuildWmiEnableScript(IEnumerable<MachineDiscoveryResult>? results)
        {
            List<string> hosts = GetRpcFailedHosts(results);
            if (hosts.Count == 0) return string.Empty;
            return BuildWmiEnableScriptForHosts(hosts);
        }

        public static string BuildWmiEnableScriptForHosts(IEnumerable<string>? targetHosts)
        {
            // 白名单清洗主机标识，杜绝换行符或批处理元字符注入 .bat 脚本
            List<string> hosts = (targetHosts ?? Enumerable.Empty<string>())
                .Select(h => LanScanner.CleanHostLine(h ?? string.Empty))
                .Where(h => h.Length > 0 && h.All(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' or ':'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(h => h, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (hosts.Count == 0) return string.Empty;

            string hostList = string.Join(" ", hosts);
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("rem ============================================================");
            sb.AppendLine("rem  目标机 WMI / 远程注册表 放行脚本（请以管理员身份运行）");
            sb.AppendLine("rem  生成时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            sb.AppendLine("rem  需放行主机: " + hosts.Count + " 台");
            sb.AppendLine("rem  主机列表: " + hostList);
            sb.AppendLine("rem ============================================================");
            sb.AppendLine("echo.");
            sb.AppendLine();
            sb.AppendLine("rem ---------- 方式一：本机放行（复制本脚本到目标机，右键-以管理员身份运行） ----------");
            sb.AppendLine("echo [1/4] 设置并启动 WMI 服务（Winmgmt）...");
            sb.AppendLine("sc config winmgmt start= auto >nul 2>&1");
            sb.AppendLine("sc start winmgmt >nul 2>&1");
            sb.AppendLine("echo [2/4] 设置并启动远程注册表服务（采集软件清单需要）...");
            sb.AppendLine("sc config RemoteRegistry start= auto >nul 2>&1");
            sb.AppendLine("sc start RemoteRegistry >nul 2>&1");
            sb.AppendLine("echo [3/4] 放行 Windows 防火墙内置 WMI 规则...");
            sb.AppendLine("netsh advfirewall firewall set rule group=\"windows management instrumentation (wmi)\" new enable=yes >nul 2>&1");
            sb.AppendLine("netsh advfirewall firewall set rule group=\"remote volume management\" new enable=yes >nul 2>&1");
            sb.AppendLine("echo [4/4] 补放行端口规则（与系统语言无关的兜底）...");
            sb.AppendLine("netsh advfirewall firewall add rule name=\"ITAM-WMI-TCP-135\" dir=in action=allow protocol=TCP localport=135 >nul 2>&1");
            sb.AppendLine("netsh advfirewall firewall add rule name=\"ITAM-WMI-RPC-Dynamic\" dir=in action=allow protocol=TCP localport=49152-65535 >nul 2>&1");
            sb.AppendLine("netsh advfirewall firewall add rule name=\"ITAM-RemoteRegistry-TCP-445\" dir=in action=allow protocol=TCP localport=445 >nul 2>&1");
            sb.AppendLine("echo 放行本地账号远程访问策略（仅使用非域账号采集时需要）...");
            sb.AppendLine("reg add \"HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\System\" /v LocalAccountTokenFilterPolicy /t REG_DWORD /d 1 /f >nul 2>&1");
            sb.AppendLine("echo.");
            sb.AppendLine("echo 本机放行完成！可在采集端重新采集该主机。");
            sb.AppendLine("echo.");
            sb.AppendLine();
            sb.AppendLine("rem ---------- 方式二：从本机批量下发（需已安装 PsExec，取消下面注释生效） ----------");
            sb.AppendLine("rem for %%H in (" + hostList + ") do (");
            sb.AppendLine("rem   psexec \\\\%%H -s -d netsh advfirewall firewall set rule group=\"windows management instrumentation (wmi)\" new enable=yes");
            sb.AppendLine("rem   psexec \\\\%%H -s -d sc config winmgmt start= auto ^&^& sc start winmgmt");
            sb.AppendLine("rem )");
            sb.AppendLine("pause");
            return sb.ToString();
        }

        /// <summary>批量脚本使用系统 ANSI 代码页（中文 Windows 即 GBK/936），保证中文注释在目标机 cmd 正常显示</summary>
        public static System.Text.Encoding WmiScriptEncoding
        {
            get
            {
                System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
                try { return System.Text.Encoding.GetEncoding(936); }
                catch { return System.Text.Encoding.UTF8; }
            }
        }

        /// <summary>失败原因分类（供状态栏汇总统计）</summary>
        public const string FailureRpc = "RPC不可达";
        public const string FailureOffline = "离线/网络";
        public const string FailureAccessDenied = "权限不足";
        public const string FailureTimeout = "超时";
        public const string FailureOther = "其他";

        /// <summary>
        /// 按关键词把失败原因归类：RPC不可达、离线/网络、权限不足、超时、其他。
        /// RPC 错误（0x800706BA/BE，目标机未放行 WMI/防火墙拦截）单拆一类，便于批量处置；
        /// 纯逻辑，可单元测试（与 FriendlyError 的中文输出及常见 WMI 错误码对齐）。
        /// </summary>
        public static string ClassifyFailure(string? errorMessage)
        {
            if (string.IsNullOrWhiteSpace(errorMessage)) return FailureOther;
            string m = errorMessage;

            if (m.Contains("0x800706BA") || m.Contains("0x800706BE") ||
                m.Contains("0x800706D3") || m.Contains("0x800706D8") ||
                m.Contains("0x80010108") ||
                m.IndexOf("RPC server is unavailable", StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.Contains("RPC 服务器不可用") || m.Contains("RPC 服务器不可达") ||
                m.Contains("远程 RPC 连接中断"))
            {
                return FailureRpc;
            }
            if (m.Contains("0x80070005") || m.IndexOf("Access denied", StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.IndexOf("Access is denied", StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.IndexOf("Authentication failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.IndexOf("Permission denied", StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.Contains("UnauthorizedAccess") || m.Contains("0x8007052E") || m.Contains("0x80041064") ||
                m.Contains("0x80041003") || m.Contains("用户名或密码错误") || m.Contains("密码错误") ||
                m.Contains("登录失败") || m.Contains("鉴权失败") ||
                m.Contains("本地连接无法指定远程凭据") || m.Contains("权限不足") || m.Contains("拒绝访问"))
            {
                return FailureAccessDenied;
            }
            if (m.Contains("0x80070035") || m.Contains("0x80070033") || m.Contains("0x800704B3") ||
                m.Contains("离线") || m.Contains("未开放") ||
                m.Contains("不可达") || m.Contains("找不到网络路径") || m.Contains("找不到网络名") ||
                m.IndexOf("network path", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return FailureOffline;
            }
            if (m.Contains("超时") || m.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.IndexOf("Timeout", StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.Contains("0x80070079") || m.Contains("0x80041065"))
            {
                return FailureTimeout;
            }
            return FailureOther;
        }

        /// <summary>
        /// 采集比对差异摘要（纯逻辑，可单元测试）：
        /// 无差异 → “与台账一致”；有差异 → 序列号变更判定为“疑似换机”（与 KPI 的
        /// Discovery_Compare LIKE '%疑似换机%' 口径对齐），其余为“配置变化”，均附明细
        /// “字段 [旧值 -> 新值]”（changes 由 AddChange 格式生成）。
        /// 该摘要会写入 Discovery_Compare 并在落库变化时记入资产变更履历（P0-1）。
        /// </summary>
        public static string BuildCompareSummary(IReadOnlyList<string> changes)
        {
            if (changes == null || changes.Count == 0) return "与台账一致";
            bool serialChanged = changes.Any(c => c.StartsWith("序列号", StringComparison.Ordinal));
            bool hardwareWarning = changes.Any(c => c.Contains("私拆") || c.Contains("拔除") || c.Contains("调包"));
            if (hardwareWarning)
            {
                return "配置变化(疑似硬件私拆/调包): " + string.Join("; ", changes);
            }
            return (serialChanged ? "疑似换机" : "配置变化") + ": " + string.Join("; ", changes);
        }

        /// <summary>
        /// 从内存文本中解析 GB 数值（如 “16 GB”、“16.00 GB”、“8192 MB” → 16 / 8192 MB→8）。
        /// 解析失败返回 null（不参与硬件变更判定）。纯逻辑，可单元测试。
        /// </summary>
        public static double? ParseRamGb(string? ramText)
        {
            if (string.IsNullOrWhiteSpace(ramText)) return null;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(
                ramText.ToUpperInvariant(), @"(\d+(?:\.\d+)?)\s*(GB|TB|MB)");
            if (!m.Success) return null;
            if (!double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double v))
            {
                return null;
            }
            return m.Groups[2].Value switch
            {
                "TB" => v * 1024,
                "MB" => v / 1024,
                _ => v
            };
        }

        /// <summary>硬件列表归一化（大写、去空白、排序、去重），消除枚举顺序/大小写差异导致的误报</summary>
        private static string NormalizeHardwareList(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            return string.Join(";", text.Split(';')
                .Select(x => x.Trim())
                .Where(x => x.Length > 0)
                .Select(x => x.ToUpperInvariant())
                .Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal));
        }

        /// <summary>
        /// 硬件变更判定（纯逻辑，可单元测试）：内存容量减少 / 内存插槽减少 / 硬盘序列号变更 / 硬盘型号变更 / 显卡被拔除。
        /// 返回空列表=无硬件变更；否则每项为一条中文描述（供“🚨 硬件发生变更”明细）。
        /// 台账无历史值（首次采集建立基线）时不判变更，避免首采即误报。
        /// </summary>
        public static List<string> BuildHardwareDiff(string? oldRam, string? newRam,
            string? oldDiskSerials, string? newDiskSerials,
            string? oldVideo, string? newVideo,
            string? oldDiskModel = null, string? newDiskModel = null,
            string? oldMemorySlots = null, string? newMemorySlots = null)
        {
            List<string> changes = new List<string>();

            double? oldGb = ParseRamGb(oldRam), newGb = ParseRamGb(newRam);
            if (oldGb.HasValue && newGb.HasValue && newGb.Value < oldGb.Value - 0.05)
            {
                changes.Add($"疑似内存被私拆（容量由 {oldGb.Value:0.#}GB 减少至 {newGb.Value:0.#}GB）");
            }

            int oldUsed = ParseUsedSlots(oldMemorySlots);
            int newUsed = ParseUsedSlots(newMemorySlots);
            if (oldUsed > 0 && newUsed > 0 && newUsed < oldUsed)
            {
                changes.Add($"疑似内存条被拔除（插槽由 已用{oldUsed}条 减少至 已用{newUsed}条）");
            }

            string oldDisk = NormalizeHardwareList(oldDiskSerials);
            string newDisk = NormalizeHardwareList(newDiskSerials);
            if (oldDisk.Length > 0 && newDisk.Length > 0 && !string.Equals(oldDisk, newDisk, StringComparison.Ordinal))
            {
                changes.Add("疑似硬盘被调包/更换（序列号 " + oldDisk + " → " + newDisk + "）");
            }
            else if (!string.IsNullOrWhiteSpace(oldDiskModel) && !string.IsNullOrWhiteSpace(newDiskModel))
            {
                string oldM = NormalizeHardwareList(oldDiskModel);
                string newM = NormalizeHardwareList(newDiskModel);
                if (!string.Equals(oldM, newM, StringComparison.OrdinalIgnoreCase))
                {
                    changes.Add($"硬盘型号变更（{oldDiskModel.Trim()} → {newDiskModel.Trim()}）");
                }
            }

            string oldVid = NormalizeHardwareList(oldVideo);
            string newVid = NormalizeHardwareList(newVideo);
            if (oldVid.Length > 0)
            {
                if (newVid.Length == 0)
                {
                    changes.Add("显卡被拔除（原 " + oldVid + "）");
                }
                else if (!string.Equals(oldVid, newVid, StringComparison.Ordinal))
                {
                    changes.Add("显卡变更（" + oldVid + " → " + newVid + "）");
                }
            }
            return changes;
        }

        private static int ParseUsedSlots(string? slotText)
        {
            if (string.IsNullOrWhiteSpace(slotText)) return 0;
            var m = System.Text.RegularExpressions.Regex.Match(slotText, @"已用\s*(\d+)");
            if (m.Success && int.TryParse(m.Groups[1].Value, out int v)) return v;
            return 0;
        }

        /// <summary>补丁是否超期（最近补丁距今 &gt; 90 天）；无法解析日期返回 false。纯逻辑，可单元测试。</summary>
        public static bool IsPatchStale(string? lastPatchDate, DateTime? today = null)
        {
            if (!DateTime.TryParse(lastPatchDate, out DateTime dt)) return false;
            return ((today ?? DateTime.Now) - dt).TotalDays > 90;
        }

        /// <summary>
        /// 安全基线摘要（纯逻辑，可单元测试）：补丁时间（含超期标记） + 深信服准入客户端状态，
        /// 如 “补丁 2026-07-30；准入 已安装（SangforAccessClient）”。
        /// </summary>
        public static string BuildSecurityBaseline(string? lastPatchDate, bool patchStale, string? sangforClient)
        {
            List<string> parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(lastPatchDate))
            {
                parts.Add("补丁 " + lastPatchDate + (patchStale ? "（超90天）" : string.Empty));
            }
            parts.Add(string.IsNullOrWhiteSpace(sangforClient) ? "准入 未装" : "准入 " + sangforClient);
            return string.Join("；", parts);
        }

        /// <summary>
        /// 失败统计：按 RPC不可达、离线/网络、权限不足、超时、其他 五类汇总。
        /// 成功结果不参与统计。纯逻辑，可单元测试。
        /// </summary>
        public static (int Rpc, int Offline, int AccessDenied, int Timeout, int Other) CountFailures(
            IEnumerable<MachineDiscoveryResult>? results)
        {
            int rpc = 0, offline = 0, denied = 0, timeout = 0, other = 0;
            if (results == null) return (0, 0, 0, 0, 0);

            foreach (MachineDiscoveryResult r in results)
            {
                if (r.Success) continue;
                switch (ClassifyFailure(r.ErrorMessage))
                {
                    case FailureRpc: rpc++; break;
                    case FailureOffline: offline++; break;
                    case FailureAccessDenied: denied++; break;
                    case FailureTimeout: timeout++; break;
                    default: other++; break;
                }
            }
            return (rpc, offline, denied, timeout, other);
        }

        /// <summary>
        /// 采集报告行：成功时“在线状态=成功、失败原因为空”；失败时“在线状态=失败、
        /// 失败原因=ErrorMessage”。纯逻辑，可单元测试。
        /// </summary>
        public static string[] BuildReportRow(MachineDiscoveryResult r)
        {
            return new[]
            {
                r.Host,
                r.HostName,
                r.Success ? "成功" : "失败",
                r.SwNo,
                r.DeviceType,
                r.HostSN,
                r.CompareResult,
                r.Success ? string.Empty : r.ErrorMessage
            };
        }

        // ───────────────────────── 内部辅助 ─────────────────────────

        [SupportedOSPlatform("windows")]
        private static string? QueryScalar(ManagementScope scope, string className, string property)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT " + property + " FROM " + className)))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            object? value = obj[property];
                            if (value != null) return value.ToString();
                        }
                    }
                }
            }
            catch { /* 单项失败忽略 */ }
            return null;
        }

        [SupportedOSPlatform("windows")]
        private static List<string> QueryStringList(ManagementScope scope, string className, string property)
        {
            List<string> list = new List<string>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT " + property + " FROM " + className)))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            object? value = obj[property];
                            if (value != null) list.Add(value.ToString() ?? string.Empty);
                        }
                    }
                }
            }
            catch { /* 单项失败忽略 */ }
            return list;
        }

        [SupportedOSPlatform("windows")]
        private static ulong QuerySum(ManagementScope scope, string className, string property)
        {
            ulong sum = 0;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT " + property + " FROM " + className)))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            object? value = obj[property];
                            if (value != null && ulong.TryParse(value.ToString(), out ulong v))
                            {
                                sum += v;
                            }
                        }
                    }
                }
            }
            catch { /* 单项失败忽略 */ }
            return sum;
        }

        [SupportedOSPlatform("windows")]
        private static string QueryCpu(ManagementScope scope)
        {
            HashSet<string> unique = new HashSet<string>(
                QueryStringList(scope, "Win32_Processor", "Name")
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0));
            string names = string.Join(" / ", unique);

            // 核数/线程数（多路 CPU 时累加）
            int cores = 0, threads = 0;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            cores += ToInt(obj["NumberOfCores"]);
                            threads += ToInt(obj["NumberOfLogicalProcessors"]);
                        }
                    }
                }
            }
            catch { /* 核线程数缺失不影响 */ }

            if (cores > 0)
            {
                names += $"（{cores}核{threads}线程）";
            }
            return names;
        }

        #region —— 硬件精细化探测：内存（DDR代数/插槽/频率）与硬盘（介质/型号清洗）——

        public class MemoryStickInfo
        {
            public ulong CapacityBytes { get; set; }
            public int CapacityGb { get; set; }
            public uint SpeedMhz { get; set; }
            public string Type { get; set; } = string.Empty;
            public string Manufacturer { get; set; } = string.Empty;
            public string Locator { get; set; } = string.Empty;
            public string PartNumber { get; set; } = string.Empty;
        }

        public class DiskDriveInfo
        {
            public string Model { get; set; } = string.Empty;
            public string CleanModel { get; set; } = string.Empty;
            public ulong SizeBytes { get; set; }
            public string CapacityText { get; set; } = string.Empty;
            public string InterfaceType { get; set; } = string.Empty;
            public string DiskType { get; set; } = string.Empty;
            public string SerialNumber { get; set; } = string.Empty;
        }

        private static uint ToUInt32(object? value)
        {
            if (value == null) return 0;
            try { return Convert.ToUInt32(value); } catch { return 0; }
        }

        /// <summary>
        /// 内存深度采集：代数识别（SMBIOS + 频率反推 DDR3/DDR4/DDR5）、各插槽单条规格、主板总插槽与扩容状态
        /// </summary>
        [SupportedOSPlatform("windows")]
        public static (string RamSummary, string MemoryType, string MemorySlots, string MemoryDetail) QueryDetailedMemoryInfo(ManagementScope scope)
        {
            List<MemoryStickInfo> sticks = new();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType, MemoryType, Manufacturer, DeviceLocator, BankLabel, PartNumber FROM Win32_PhysicalMemory")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            ulong cap = ToUInt64(obj["Capacity"]);
                            if (cap == 0) continue;

                            int gb = (int)Math.Round(cap / (1024.0 * 1024.0 * 1024.0));
                            if (gb == 0 && cap > 0) gb = 1;

                            uint speed = ToUInt32(obj["ConfiguredClockSpeed"]);
                            if (speed == 0) speed = ToUInt32(obj["Speed"]);

                            uint smbiosType = ToUInt32(obj["SMBIOSMemoryType"]);
                            uint legacyType = ToUInt32(obj["MemoryType"]);
                            string memType = ResolveMemoryGeneration(smbiosType, legacyType, speed);

                            string mfg = CleanMemoryManufacturer(obj["Manufacturer"]?.ToString());
                            string locator = obj["DeviceLocator"]?.ToString()?.Trim() ?? obj["BankLabel"]?.ToString()?.Trim() ?? "";
                            string part = obj["PartNumber"]?.ToString()?.Trim() ?? "";

                            sticks.Add(new MemoryStickInfo
                            {
                                CapacityBytes = cap,
                                CapacityGb = gb,
                                SpeedMhz = speed,
                                Type = memType,
                                Manufacturer = mfg,
                                Locator = locator,
                                PartNumber = part
                            });
                        }
                    }
                }
            }
            catch { /* WMI 异常容错 */ }

            // 查询主板总物理插槽数
            int totalSlots = 0;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT MemoryDevices FROM Win32_PhysicalMemoryArray")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            int md = (int)ToUInt32(obj["MemoryDevices"]);
                            if (md > totalSlots) totalSlots = md;
                        }
                    }
                }
            }
            catch { /* 异常容错 */ }

            if (sticks.Count == 0)
            {
                ulong fallbackBytes = QuerySum(scope, "Win32_PhysicalMemory", "Capacity");
                if (fallbackBytes > 0)
                {
                    string capStr = FormatBytes(fallbackBytes);
                    return (capStr, "", totalSlots > 0 ? $"已用 0/{totalSlots} 槽" : "", "");
                }
                ulong csBytes = ToUInt64(QueryScalar(scope, "Win32_ComputerSystem", "TotalPhysicalMemory"));
                if (csBytes > 0)
                {
                    string capStr = FormatBytes(csBytes);
                    return (capStr, "虚拟内存", "虚拟机虚拟分配", "");
                }
            }

            if (totalSlots < sticks.Count)
            {
                totalSlots = sticks.Count > 0 ? sticks.Count : 2;
            }

            return BuildMemorySummary(sticks, totalSlots);
        }

        public static string ResolveMemoryGeneration(uint smbiosType, uint legacyType, uint speed)
        {
            switch (smbiosType)
            {
                case 24: return "DDR3";
                case 26: return "DDR4";
                case 34: return "DDR5";
                case 30: return "LPDDR4";
                case 35: return "LPDDR5";
                case 20: return "DDR";
                case 21: return "DDR2";
            }

            switch (legacyType)
            {
                case 20: return "DDR";
                case 21: return "DDR2";
                case 24: return "DDR3";
            }

            if (speed >= 4000) return "DDR5";
            if (speed >= 2133) return "DDR4";
            if (speed >= 1066) return "DDR3";
            if (speed >= 400) return "DDR2";

            return "DDR4";
        }

        public static string CleanMemoryManufacturer(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw.Trim();
            string upper = s.ToUpperInvariant();

            if (upper.Contains("SAMSUNG") || upper == "SEC" || upper.StartsWith("04CB") || upper.StartsWith("00CE")) return "三星";
            if (upper.Contains("HYNIX") || upper.StartsWith("0198") || upper.StartsWith("0AD0") || upper.Contains("HYUNDAI")) return "海力士";
            if (upper.Contains("MICRON") || upper.StartsWith("002C") || upper.Contains("CRUCIAL")) return "美光";
            if (upper.Contains("KINGSTON") || upper.Contains("金士顿")) return "金士顿";
            if (upper.Contains("CORSAIR") || upper.Contains("海盗船")) return "海盗船";
            if (upper.Contains("ADATA") || upper.Contains("威刚")) return "威刚";
            if (upper.Contains("ASGARD") || upper.Contains("阿斯加特")) return "阿斯加特";
            if (upper.Contains("GLOWAY") || upper.Contains("光威")) return "光威";
            if (upper.Contains("RAMAXEL") || upper.Contains("记忆科技")) return "记忆科技";
            if (upper.Contains("KIMTIGO") || upper.Contains("金泰克")) return "金泰克";
            if (upper.Contains("LEXAR") || upper.Contains("雷克沙")) return "雷克沙";
            if (upper.Contains("YMTC") || upper.Contains("长江存储")) return "长江存储";
            if (upper.Contains("TEAM") || upper.Contains("十铨")) return "十铨";
            if (upper.Contains("MAXSUN") || upper.Contains("铭瑄")) return "铭瑄";
            if (upper.Contains("GALAXY") || upper.Contains("影驰")) return "影驰";
            if (upper.Contains("COLORFUL") || upper.Contains("七彩虹")) return "七彩虹";
            if (upper.Contains("APACER") || upper.Contains("宇瞻")) return "宇瞻";

            if (upper.All(c => c == '0' || c == 'F' || c == '-' || c == 'X') || upper == "UNKNOWN")
                return "";

            return s;
        }

        public static (string RamSummary, string MemoryType, string MemorySlots, string MemoryDetail) BuildMemorySummary(List<MemoryStickInfo> sticks, int totalSlots)
        {
            if (sticks == null || sticks.Count == 0)
            {
                return ("", "", totalSlots > 0 ? $"已用 0/{totalSlots} 槽" : "", "");
            }

            int totalGb = sticks.Sum(s => s.CapacityGb);
            string dominantType = sticks.GroupBy(s => s.Type).OrderByDescending(g => g.Count()).First().Key;
            if (string.IsNullOrWhiteSpace(dominantType)) dominantType = "DDR4";

            uint maxSpeed = sticks.Max(s => s.SpeedMhz);
            string speedStr = maxSpeed > 0 ? $"{maxSpeed}MHz" : "";

            string specSummary;
            bool allSameCap = sticks.All(s => s.CapacityGb == sticks[0].CapacityGb);
            if (allSameCap)
            {
                string speedPart = string.IsNullOrEmpty(speedStr) ? "" : $" {speedStr}";
                specSummary = $"({sticks.Count}×{sticks[0].CapacityGb}GB{speedPart})";
            }
            else
            {
                string capBreakdown = string.Join("+", sticks.Select(s => $"{s.CapacityGb}G"));
                string speedPart = string.IsNullOrEmpty(speedStr) ? "" : $" {speedStr}";
                specSummary = $"({capBreakdown}{speedPart})";
            }

            string ramSummary = $"{totalGb} GB {dominantType} {specSummary}";

            string slotStatus;
            if (sticks.Count >= totalSlots && totalSlots > 0)
            {
                slotStatus = $"已用 {sticks.Count}/{totalSlots} 槽 (已插满)";
            }
            else if (totalSlots > sticks.Count)
            {
                slotStatus = $"已用 {sticks.Count}/{totalSlots} 槽 (尚有 {totalSlots - sticks.Count} 槽可扩容)";
            }
            else
            {
                slotStatus = $"已用 {sticks.Count} 槽";
            }

            List<string> details = new();
            for (int i = 0; i < sticks.Count; i++)
            {
                var s = sticks[i];
                string slotName = !string.IsNullOrWhiteSpace(s.Locator) ? s.Locator : $"插槽{i + 1}";
                string speedText = s.SpeedMhz > 0 ? $" {s.SpeedMhz}MHz" : "";
                string mfgText = !string.IsNullOrWhiteSpace(s.Manufacturer) ? $" ({s.Manufacturer})" : "";
                details.Add($"[{slotName}] {s.CapacityGb}GB {s.Type}{speedText}{mfgText}");
            }
            string memDetail = string.Join("; ", details);

            return (ramSummary, dominantType, slotStatus, memDetail);
        }

        /// <summary>
        /// 硬盘深度采集：接口/介质判断（NVMe SSD / SATA SSD / SATA HDD）、商业型号清洗、系统盘剩余空间及多盘组合
        /// </summary>
        [SupportedOSPlatform("windows")]
        public static (string HardDiskSummary, string DiskType, string DiskModel, int? DiskFreePercent) QueryDetailedDiskInfo(ManagementScope scope)
        {
            List<DiskDriveInfo> disks = new();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT DeviceID, Model, Size, InterfaceType, MediaType, PNPDeviceID, SerialNumber FROM Win32_DiskDrive")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            string? iface = obj["InterfaceType"]?.ToString();
                            if (iface != null && iface.Equals("USB", StringComparison.OrdinalIgnoreCase)) continue;

                            ulong size = ToUInt64(obj["Size"]);
                            if (size == 0) continue;

                            string rawModel = obj["Model"]?.ToString()?.Trim() ?? "";
                            string media = obj["MediaType"]?.ToString()?.Trim() ?? "";
                            string pnp = obj["PNPDeviceID"]?.ToString()?.Trim() ?? "";
                            string sn = obj["SerialNumber"]?.ToString()?.Trim() ?? "";

                            string diskType = DetermineDiskType(rawModel, iface, media, pnp);
                            string cleanModel = CleanDiskModel(rawModel);
                            string capText = FormatDiskCapacity(size);

                            disks.Add(new DiskDriveInfo
                            {
                                Model = rawModel,
                                CleanModel = cleanModel,
                                SizeBytes = size,
                                CapacityText = capText,
                                InterfaceType = iface ?? "",
                                DiskType = diskType,
                                SerialNumber = sn
                            });
                        }
                    }
                }
            }
            catch { /* 异常容错 */ }

            (string freeText, int? percent) = QuerySystemDriveInfo(scope);

            if (disks.Count == 0)
            {
                ulong totalDisk = QuerySum(scope, "Win32_DiskDrive", "Size");
                string totalStr = totalDisk > 0 ? FormatBytes(totalDisk) : "";
                string diskSum = string.IsNullOrEmpty(freeText) ? totalStr : (totalStr + "（" + freeText + "）");
                return (diskSum, "", "", percent);
            }

            return BuildDiskSummary(disks, freeText, percent);
        }

        public static string DetermineDiskType(string model, string? iface, string media, string pnp)
        {
            string m = model.ToUpperInvariant();
            string i = (iface ?? "").ToUpperInvariant();
            string p = pnp.ToUpperInvariant();
            string med = media.ToUpperInvariant();

            if (m.Contains("NVME") || i.Contains("NVME") || p.Contains("NVME"))
            {
                return "NVMe SSD";
            }

            if (m.Contains("SSD") || med.Contains("SSD") || med.Contains("SOLID STATE") || m.Contains("SOLID STATE"))
            {
                return "SATA SSD";
            }

            if (i.Contains("SCSI")) return "SCSI HDD";
            if (i.Contains("IDE")) return "IDE HDD";
            return "SATA HDD";
        }

        public static string CleanDiskModel(string rawModel)
        {
            if (string.IsNullOrWhiteSpace(rawModel)) return "";
            string s = rawModel.Trim();

            s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+SCSI\s+Disk\s+Device$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+ATA\s+Device$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+USB\s+Device$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            s = System.Text.RegularExpressions.Regex.Replace(s, @"^NVMe\s+", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            if (s.StartsWith("WDC WD", StringComparison.OrdinalIgnoreCase) || s.StartsWith("WDC ", StringComparison.OrdinalIgnoreCase))
            {
                return s.Replace("WDC ", "WD ");
            }
            if (s.StartsWith("SAMSUNG ", StringComparison.OrdinalIgnoreCase))
            {
                return s;
            }
            if (s.StartsWith("ST", StringComparison.OrdinalIgnoreCase) && System.Text.RegularExpressions.Regex.IsMatch(s, @"^ST\d{3,4}"))
            {
                return "希捷 " + s;
            }
            if (s.StartsWith("CT", StringComparison.OrdinalIgnoreCase) && s.Contains("SSD"))
            {
                return "英睿达 " + s;
            }

            return s;
        }

        private static string FormatDiskCapacity(ulong bytes)
        {
            if (bytes == 0) return "";
            double gb = bytes / 1024.0 / 1024.0 / 1024.0;
            if (gb >= 900)
            {
                double tb = Math.Round(gb / 1000.0);
                if (tb >= 1) return $"{tb:0}TB";
            }
            int roundGb = (int)Math.Round(gb);
            if (roundGb >= 930 && roundGb <= 1024) return "1TB";
            if (roundGb >= 460 && roundGb <= 512) return roundGb > 490 ? "512GB" : "500GB";
            if (roundGb >= 230 && roundGb <= 256) return "256GB";
            if (roundGb >= 115 && roundGb <= 128) return "128GB";
            return $"{roundGb}GB";
        }

        public static (string HardDiskSummary, string DiskType, string DiskModel, int? DiskFreePercent) BuildDiskSummary(
            List<DiskDriveInfo> disks, string freeText, int? percent)
        {
            if (disks == null || disks.Count == 0)
            {
                string fallback = string.IsNullOrEmpty(freeText) ? "" : $"（{freeText}）";
                return (fallback, "", "", percent);
            }

            List<string> typeList = disks.Select(d => d.DiskType).Distinct().ToList();
            string diskType = string.Join("; ", typeList);

            List<string> modelList = disks.Select(d => d.CleanModel).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct().ToList();
            string diskModel = string.Join("; ", modelList);

            List<string> diskParts = new();
            foreach (var d in disks)
            {
                string shortModel = d.CleanModel;
                if (shortModel.Length > 20)
                {
                    shortModel = shortModel.Substring(0, 18) + "...";
                }
                string modelTag = !string.IsNullOrEmpty(shortModel) ? $" ({shortModel})" : "";
                string kindTag = d.DiskType.Replace(" SSD", "").Replace("SATA ", "");
                diskParts.Add($"{d.CapacityText} {kindTag}{modelTag}".Trim());
            }

            string diskSummary = string.Join(" + ", diskParts);
            if (!string.IsNullOrEmpty(freeText))
            {
                diskSummary += $"（{freeText}）";
            }

            return (diskSummary, diskType, diskModel, percent);
        }

        #endregion

        /// <summary>硬盘：总容量 + 系统盘（C:）剩余空间与百分比，如 “512 GB（C: 剩余 120 GB / 512 GB（23%））”；同时返回剩余百分比供爆满预警</summary>
        [SupportedOSPlatform("windows")]
        private static (string Text, int? Percent) BuildDiskString(ManagementScope scope)
        {
            string total = FormatBytes(QuerySum(scope, "Win32_DiskDrive", "Size"));
            (string freeText, int? percent) = QuerySystemDriveInfo(scope);
            string text = string.IsNullOrEmpty(freeText) ? total : (total + "（" + freeText + "）");
            return (text, percent);
        }

        [SupportedOSPlatform("windows")]
        private static (string Text, int? Percent) QuerySystemDriveInfo(ManagementScope scope)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT DeviceID, Size, FreeSpace FROM Win32_LogicalDisk WHERE DriveType = 3")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            string? id = obj["DeviceID"]?.ToString();
                            ulong size = ToUInt64(obj["Size"]);
                            ulong free = ToUInt64(obj["FreeSpace"]);
                            if (!string.IsNullOrWhiteSpace(id) && id.StartsWith("C", StringComparison.OrdinalIgnoreCase) && size > 0)
                            {
                                int percent = (int)(free * 100.0 / size);
                                string freeDisplay = free > 0 ? FormatBytes(free) : "0 GB";
                                string text = id + " 剩余 " + freeDisplay + " / " + FormatBytes(size) + "（" + percent + "%）";
                                return (text, percent);
                            }
                        }
                    }
                }
            }
            catch { /* 磁盘剩余缺失不影响 */ }
            return (string.Empty, null);
        }

        /// <summary>硬盘序列号（Win32_DiskDrive.SerialNumber；过滤 USB 移动盘，去重后分号拼接）——硬件变更比对/防盗用</summary>
        [SupportedOSPlatform("windows")]
        private static string QueryDiskSerials(ManagementScope scope)
        {
            List<string> serials = new List<string>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT SerialNumber, InterfaceType FROM Win32_DiskDrive")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            string? iface = obj["InterfaceType"]?.ToString();
                            if (iface != null && iface.Equals("USB", StringComparison.OrdinalIgnoreCase)) continue; // 过滤 U 盘/移动硬盘
                            string? sn = obj["SerialNumber"]?.ToString();
                            if (string.IsNullOrWhiteSpace(sn)) continue;
                            sn = sn.Trim();
                            if (sn.Length == 0) continue;
                            if (!serials.Contains(sn)) serials.Add(sn);
                        }
                    }
                }
            }
            catch { /* 单项失败忽略 */ }
            return string.Join("; ", serials);
        }

        /// <summary>显卡/显示适配器（Win32_VideoController.Name；过滤无驱动的微软基本显示适配器，去重后分号拼接）</summary>
        [SupportedOSPlatform("windows")]
        private static string QueryVideoController(ManagementScope scope)
        {
            List<string> gpus = new List<string>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT Name FROM Win32_VideoController")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            string? name = obj["Name"]?.ToString();
                            if (string.IsNullOrWhiteSpace(name)) continue;
                            if (name.Contains("Microsoft Basic Display", StringComparison.OrdinalIgnoreCase) ||
                                name.Contains("Microsoft 基本显示适配器", StringComparison.OrdinalIgnoreCase))
                            {
                                continue; // 无显卡驱动的兜底适配器，不算真实显卡
                            }
                            if (!gpus.Contains(name)) gpus.Add(name);
                        }
                    }
                }
            }
            catch { /* 单项失败忽略 */ }
            return string.Join("; ", gpus);
        }

        /// <summary>最近一次 Windows 补丁安装日期（Win32_QuickFixEngineering.InstalledOn 的最大值，yyyy-MM-dd）</summary>
        [SupportedOSPlatform("windows")]
        private static string QueryLastPatchDate(ManagementScope scope)
        {
            DateTime? latest = null;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT InstalledOn FROM Win32_QuickFixEngineering")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            string? raw = obj["InstalledOn"]?.ToString();
                            if (string.IsNullOrWhiteSpace(raw)) continue;
                            if (DateTime.TryParse(raw, out DateTime dt) && (!latest.HasValue || dt > latest.Value))
                            {
                                latest = dt;
                            }
                        }
                    }
                }
            }
            catch { /* 单项失败忽略 */ }
            return latest.HasValue ? latest.Value.ToString("yyyy-MM-dd") : string.Empty;
        }

        /// <summary>
        /// 统一检测端点安全与管控客户端（深信服准入、Microsoft Intune、Automox）：
        /// 单次 WMI Win32_Service 枚举完成多服务判定，结合注册表辅助探测，避免重复查询。
        /// </summary>
        [SupportedOSPlatform("windows")]
        private static void QuerySecurityAndManagementAgents(
            ManagementScope scope, string host, bool local,
            out string sangfor, out string inTune, out string automox, out string automoxRemark)
        {
            sangfor = string.Empty;
            inTune = "No";
            automox = "No";
            automoxRemark = string.Empty;

            bool foundIntuneService = false;
            bool foundAutomoxService = false;

            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT Name, DisplayName, State FROM Win32_Service")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            string name = obj["Name"]?.ToString() ?? string.Empty;
                            string display = obj["DisplayName"]?.ToString() ?? string.Empty;
                            string state = obj["State"]?.ToString() ?? string.Empty;

                            // 1. 深信服准入
                            if (string.IsNullOrEmpty(sangfor) &&
                                (name.Contains("sangfor", StringComparison.OrdinalIgnoreCase) ||
                                 display.Contains("sangfor", StringComparison.OrdinalIgnoreCase) ||
                                 display.Contains("深信服", StringComparison.OrdinalIgnoreCase)))
                            {
                                sangfor = "已安装（" + (string.IsNullOrWhiteSpace(display) ? name : display) + "）";
                            }

                            // 2. Microsoft Intune
                            if (!foundIntuneService &&
                                (name.Equals("IntuneManagementExtension", StringComparison.OrdinalIgnoreCase) ||
                                 name.Contains("intunewindowsagent", StringComparison.OrdinalIgnoreCase) ||
                                 display.Contains("Microsoft Intune", StringComparison.OrdinalIgnoreCase)))
                            {
                                foundIntuneService = true;
                                inTune = "Yes";
                            }

                            // 3. Automox
                            if (!foundAutomoxService &&
                                (name.Equals("amagent", StringComparison.OrdinalIgnoreCase) ||
                                 name.Contains("Automox", StringComparison.OrdinalIgnoreCase) ||
                                 display.Contains("Automox", StringComparison.OrdinalIgnoreCase)))
                            {
                                foundAutomoxService = true;
                                automox = "Yes";
                                automoxRemark = state.Equals("Running", StringComparison.OrdinalIgnoreCase) ? "运行中" : state;
                            }
                        }
                    }
                }
            }
            catch { /* 服务查询失败视为未检测到 */ }

            // 注册表辅助校验与版本号提取
            try
            {
                using (RegistryKey? hklm = local
                    ? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                    : RegistryKey.OpenRemoteBaseKey(RegistryHive.LocalMachine, host, RegistryView.Registry64))
                {
                    if (hklm != null)
                    {
                        // 若服务未命中 Intune，检查注册表 MDM 注册
                        if (!foundIntuneService)
                        {
                            using (var enrollments = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Enrollments"))
                            {
                                if (enrollments != null && enrollments.GetSubKeyNames().Length > 0)
                                {
                                    foreach (var sub in enrollments.GetSubKeyNames())
                                    {
                                        using var subKey = enrollments.OpenSubKey(sub);
                                        var prov = subKey?.GetValue("ProviderID")?.ToString() ?? string.Empty;
                                        if (prov.Contains("MS DM Server", StringComparison.OrdinalIgnoreCase) ||
                                            prov.Contains("Intune", StringComparison.OrdinalIgnoreCase))
                                        {
                                            inTune = "Yes";
                                            break;
                                        }
                                    }
                                }
                            }
                        }

                        // Automox 注册表版本号提取
                        using (var axKey = hklm.OpenSubKey(@"SOFTWARE\Automox"))
                        {
                            if (axKey != null)
                            {
                                automox = "Yes";
                                var ver = axKey.GetValue("Version")?.ToString();
                                if (!string.IsNullOrWhiteSpace(ver))
                                {
                                    automoxRemark = string.IsNullOrWhiteSpace(automoxRemark)
                                        ? $"v{ver}"
                                        : $"v{ver} ({automoxRemark})";
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            if (automox == "No" && string.IsNullOrEmpty(automoxRemark))
            {
                automoxRemark = "未安装";
            }
            else if (automox == "Yes" && string.IsNullOrEmpty(automoxRemark))
            {
                automoxRemark = "已安装";
            }
        }

        /// <summary>
        /// Windows 11 硬件兼容性合规评估：
        /// 综合评估当前系统版本、CPU 代际、TPM 2.0、内存/磁盘容量及微软官方升级指示器，
        /// 输出精准判定 (Yes / No / Already Win 11) 及阻碍瓶颈归因。
        /// </summary>
        [SupportedOSPlatform("windows")]
        public static (string CanUpgrade, string Remark) EvaluateWin11Compatibility(
            string? os, string? processor, string? ram, string? hardDisk,
            string host, ConnectionOptions connOptions, bool local)
        {
            // 1. 若当前本身已是 Windows 11
            if (!string.IsNullOrWhiteSpace(os) &&
                (os.Contains("Windows 11", StringComparison.OrdinalIgnoreCase) ||
                 os.Contains("Win 11", StringComparison.OrdinalIgnoreCase)))
            {
                return ("Already Win 11", "当前已运行 Windows 11");
            }

            // 2. 检查微软官方 Upgrade Experience Indicators 注册表评估缓存
            try
            {
                using (RegistryKey? hklm = local
                    ? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                    : RegistryKey.OpenRemoteBaseKey(RegistryHive.LocalMachine, host, RegistryView.Registry64))
                {
                    if (hklm != null)
                    {
                        string[] indicatorPaths = new[]
                        {
                            @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\TargetVersionUpgradeExperienceIndicators\NI22H2",
                            @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\TargetVersionUpgradeExperienceIndicators\CO21H2",
                            @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\TargetVersionUpgradeExperienceIndicators\22H2"
                        };

                        foreach (var path in indicatorPaths)
                        {
                            using var key = hklm.OpenSubKey(path);
                            if (key != null)
                            {
                                object? upgradableVal = key.GetValue("Upgradable");
                                if (upgradableVal != null && int.TryParse(upgradableVal.ToString(), out int up))
                                {
                                    if (up == 1)
                                    {
                                        return ("Yes", "满足微软官方 Win11 升级标准 (系统评估)");
                                    }
                                    else
                                    {
                                        string redReason = key.GetValue("RedReason")?.ToString() ?? string.Empty;
                                        string friendlyReason = ParseRedReason(redReason);
                                        return ("No", !string.IsNullOrEmpty(friendlyReason) ? friendlyReason : "未通过微软官方升级兼容性评估");
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            // 3. 硬件指标多维自主评估（CPU、RAM、硬盘、TPM）
            List<string> blockers = new List<string>();

            // 3.1 CPU 检查
            bool cpuOk = EvaluateCpuForWin11(processor, out string cpuDetail);
            if (!cpuOk)
            {
                blockers.Add(cpuDetail);
            }

            // 3.2 内存检查 (≥ 4 GB)
            if (!string.IsNullOrWhiteSpace(ram))
            {
                double ramGb = ParseMemoryGb(ram);
                if (ramGb > 0 && ramGb < 3.8)
                {
                    blockers.Add($"内存不足 4GB (当前 {ramGb:0.#}GB)");
                }
            }

            // 3.3 硬盘容量检查 (≥ 64 GB)
            if (!string.IsNullOrWhiteSpace(hardDisk))
            {
                double diskGb = ParseDiskGb(hardDisk);
                if (diskGb > 0 && diskGb < 60)
                {
                    blockers.Add($"磁盘容量不足 64GB (当前 {diskGb:0.#}GB)");
                }
            }

            // 3.4 TPM 2.0 检查
            bool tpmOk = CheckTpm2(host, connOptions, local, out string tpmDetail);
            if (!tpmOk)
            {
                blockers.Add(tpmDetail);
            }

            if (blockers.Count == 0)
            {
                return ("Yes", "满足 TPM 2.0 / 8代+ CPU / 硬件门槛");
            }
            else
            {
                return ("No", string.Join("；", blockers));
            }
        }

        public static bool EvaluateCpuForWin11(string? cpu, out string reason)
        {
            reason = string.Empty;
            if (string.IsNullOrWhiteSpace(cpu))
            {
                reason = "CPU 型号未知";
                return false;
            }

            string c = cpu.ToUpperInvariant();

            // Core Ultra 架构 -> 兼容
            if (c.Contains("CORE") && c.Contains("ULTRA"))
            {
                return true;
            }

            // Intel Core 系列：I3/I5/I7/I9-8xxx 及以上
            var intelMatch = System.Text.RegularExpressions.Regex.Match(c, @"I[3579]-(\d{1,2})(\d{3})");
            if (intelMatch.Success)
            {
                string genStr = intelMatch.Groups[1].Value;
                if (int.TryParse(genStr, out int gen))
                {
                    if (gen >= 8) return true;
                    reason = $"CPU 不支持 (Intel {gen}代 {intelMatch.Value}，低于8代门槛)";
                    return false;
                }
            }

            // Intel Core 系列空格写法 (如 i5 6500)
            var intelSpaceMatch = System.Text.RegularExpressions.Regex.Match(c, @"I[3579]\s+(\d{1,2})(\d{3})");
            if (intelSpaceMatch.Success)
            {
                string genStr = intelSpaceMatch.Groups[1].Value;
                if (int.TryParse(genStr, out int gen))
                {
                    if (gen >= 8) return true;
                    reason = $"CPU 不支持 (Intel {gen}代，低于8代门槛)";
                    return false;
                }
            }

            // AMD Ryzen 系列：Ryzen 3000 及以上
            var ryzenMatch = System.Text.RegularExpressions.Regex.Match(c, @"RYZEN\s+[3579]\s+(\d)(\d{3})");
            if (ryzenMatch.Success)
            {
                string genStr = ryzenMatch.Groups[1].Value;
                if (int.TryParse(genStr, out int gen))
                {
                    if (gen >= 3) return true;
                    if (gen == 2) return true;
                    reason = $"CPU 不支持 (AMD 锐龙 1代 {ryzenMatch.Value})";
                    return false;
                }
            }

            // 老架构 CPU
            if (c.Contains("PENTIUM") || c.Contains("CELERON") || c.Contains("CORE(TM)2") || c.Contains("ATHLON"))
            {
                reason = $"CPU 架构过老不满足 Win11 门槛 ({cpu.Trim()})";
                return false;
            }

            return true;
        }

        [SupportedOSPlatform("windows")]
        private static bool CheckTpm2(string host, ConnectionOptions connOptions, bool local, out string detail)
        {
            detail = string.Empty;
            try
            {
                string path = local ? @"\\.\root\CIMV2\Security\MicrosoftTpm" : $@"\\{host}\root\CIMV2\Security\MicrosoftTpm";
                ManagementScope tpmScope = local ? new ManagementScope(path) : new ManagementScope(path, connOptions);
                tpmScope.Connect();

                using var searcher = new ManagementObjectSearcher(tpmScope, new ObjectQuery("SELECT SpecVersion FROM Win32_Tpm"));
                using var results = searcher.Get();
                foreach (ManagementObject obj in results)
                {
                    using (obj)
                    {
                        string spec = obj["SpecVersion"]?.ToString() ?? string.Empty;
                        if (spec.Contains("2.0"))
                        {
                            return true;
                        }
                        if (spec.Contains("1.2"))
                        {
                            detail = "缺少 TPM 2.0 (当前为 TPM 1.2)";
                            return false;
                        }
                    }
                }
            }
            catch { }

            detail = "缺少或未启用 TPM 2.0 安全芯片";
            return false;
        }

        private static string ParseRedReason(string redReason)
        {
            if (string.IsNullOrWhiteSpace(redReason)) return string.Empty;
            List<string> items = new List<string>();
            if (redReason.Contains("Cpu", StringComparison.OrdinalIgnoreCase)) items.Add("CPU 不支持");
            if (redReason.Contains("TPM", StringComparison.OrdinalIgnoreCase)) items.Add("缺少或未启用 TPM 2.0");
            if (redReason.Contains("SystemDrive", StringComparison.OrdinalIgnoreCase)) items.Add("系统盘空间不足");
            if (redReason.Contains("Memory", StringComparison.OrdinalIgnoreCase)) items.Add("内存不足 4GB");
            if (redReason.Contains("SecureBoot", StringComparison.OrdinalIgnoreCase)) items.Add("未启用安全启动 (Secure Boot)");
            if (redReason.Contains("Uefi", StringComparison.OrdinalIgnoreCase) || redReason.Contains("Gpt", StringComparison.OrdinalIgnoreCase)) items.Add("未启用 UEFI / GPT 引导");

            return items.Count > 0 ? string.Join("；", items) : $"未达升级标准 ({redReason})";
        }

        private static double ParseMemoryGb(string ramStr)
        {
            return ParseRamGb(ramStr) ?? 0;
        }

        private static double ParseDiskGb(string diskStr)
        {
            try
            {
                var m = System.Text.RegularExpressions.Regex.Match(diskStr, @"(\d+(\.\d+)?)\s*(GB|TB|G|T)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (m.Success && double.TryParse(m.Groups[1].Value, out double val))
                {
                    string unit = m.Groups[3].Value.ToUpperInvariant();
                    if (unit.StartsWith("T")) return val * 1024.0;
                    return val;
                }
            }
            catch { }
            return 0;
        }

        /// <summary>
        /// 网络采集：启用且非虚拟网卡的 IPv4 与 MAC（过滤 Docker/VMware/VPN 等，与局域网扫描同口径）。
        /// <summary>
        /// 网络采集与多网卡指纹裁决算法 (Multi-Homing Physical Resolution)：
        /// 针对开发与运维终端安装 VMware/VirtualBox/WSL2/Docker/VPN 导致的多网卡并存痛点，
        /// 实施物理网卡特征过滤与有效默认网关裁决打分，确保物理有线/主Wi-Fi真实网络指纹排在首位入库。
        /// </summary>
        [SupportedOSPlatform("windows")]
        private static (List<string> Ips, List<string> Macs) QueryNetwork(ManagementScope scope)
        {
            List<string> ips = new List<string>();
            List<string> macs = new List<string>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT IPAddress, MACAddress, Description, IPEnabled, DefaultIPGateway, DHCPEnabled FROM Win32_NetworkAdapterConfiguration")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    var candidates = new List<CandidatePhysicalAdapter>();

                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            if (obj["IPEnabled"] is not bool enabled || !enabled) continue;
                            string? desc = obj["Description"]?.ToString();
                            if (LanScanner.IsVirtualDescription(desc)) continue;

                            string? mac = obj["MACAddress"]?.ToString();
                            bool dhcp = obj["DHCPEnabled"] is bool d && d;
                            bool hasGw = false;
                            if (obj["DefaultIPGateway"] is string[] gateways && gateways.Length > 0)
                            {
                                hasGw = gateways.Any(g => !string.IsNullOrWhiteSpace(g) && g != "0.0.0.0");
                            }

                            var nic = new CandidatePhysicalAdapter
                            {
                                Description = desc,
                                MacAddress = mac,
                                HasDefaultGateway = hasGw,
                                DhcpEnabled = dhcp
                            };

                            if (obj["IPAddress"] is string[] arr)
                            {
                                foreach (string ip in arr)
                                {
                                    if (System.Net.IPAddress.TryParse(ip, out System.Net.IPAddress? parsedIp))
                                    {
                                        if (parsedIp.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                                        {
                                            nic.IPv4List.Add(ip);
                                        }
                                    }
                                }
                            }

                            if (nic.IPv4List.Count > 0 || !string.IsNullOrWhiteSpace(nic.MacAddress))
                            {
                                nic.Score = ScoreNetworkAdapter(nic);
                                candidates.Add(nic);
                            }
                        }
                    }

                    // 按裁决得分降序排列：物理主网卡（带默认网关与物理芯片特征）优先
                    foreach (var c in candidates.OrderByDescending(x => x.Score))
                    {
                        if (!string.IsNullOrWhiteSpace(c.MacAddress) && !macs.Contains(c.MacAddress))
                        {
                            macs.Add(c.MacAddress);
                        }
                        foreach (var ip in c.IPv4List)
                        {
                            if (!ips.Contains(ip))
                            {
                                ips.Add(ip);
                            }
                        }
                    }
                }
            }
            catch { /* 网络信息缺失不影响 */ }
            return (ips, macs);
        }

        private class CandidatePhysicalAdapter
        {
            public string? Description { get; set; }
            public string? MacAddress { get; set; }
            public List<string> IPv4List { get; set; } = new();
            public bool HasDefaultGateway { get; set; }
            public bool DhcpEnabled { get; set; }
            public int Score { get; set; }
        }

        private static int ScoreNetworkAdapter(CandidatePhysicalAdapter nic)
        {
            int score = 10;

            // 1. 具有活动默认网关 (+50 分)：路由主通道
            if (nic.HasDefaultGateway) score += 50;

            // 2. 物理硬件厂商与接口特征 (+30 分)
            string desc = (nic.Description ?? "").ToLowerInvariant();
            string[] physicalKeywords = { "intel", "realtek", "broadcom", "qualcomm", "atheros", "killer", "marvell", "ethernet", "gigabit", "wi-fi", "wireless", "802.11" };
            if (physicalKeywords.Any(kw => desc.Contains(kw))) score += 30;

            // 3. 有效局域网段 (+20 分，排除 169.254.x 与 Docker 默认 172.17.0.x 与环回)
            bool hasValidRoutableIp = nic.IPv4List.Any(ip =>
                !ip.StartsWith("127.") &&
                !ip.StartsWith("169.254.") &&
                !ip.StartsWith("172.17.0.") &&
                !ip.StartsWith("172.18.0.") &&
                (ip.StartsWith("10.") || ip.StartsWith("192.168.") || (ip.StartsWith("172.") && !ip.EndsWith(".1"))));
            if (hasValidRoutableIp) score += 20;

            // 4. DHCP 启用 (+5 分)
            if (nic.DhcpEnabled) score += 5;

            return score;
        }

        /// <summary>电池健康度：当前电量 + 健康度（FullChargeCapacity/DesignCapacity）；台式机/无电池返回空</summary>
        [SupportedOSPlatform("windows")]
        private static string QueryBattery(ManagementScope scope)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT EstimatedChargeRemaining, DesignCapacity, FullChargeCapacity FROM Win32_Battery")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            ulong design = ToUInt64(obj["DesignCapacity"]);
                            ulong full = ToUInt64(obj["FullChargeCapacity"]);
                            int charge = ToInt(obj["EstimatedChargeRemaining"]);

                            StringBuilder sb = new StringBuilder();
                            if (charge >= 0) sb.Append("当前电量 " + charge + "%");
                            if (design > 0 && full > 0)
                            {
                                int health = (int)(full * 100.0 / design);
                                if (health > 100) health = 100;
                                if (sb.Length > 0) sb.Append("，");
                                sb.Append("健康度 " + health + "%");
                            }
                            return sb.Length > 0 ? sb.ToString() : "存在电池（信息不可用）";
                        }
                    }
                }
            }
            catch { /* 台式机无电池返回空 */ }
            return string.Empty;
        }

        /// <summary>
        /// 硬盘接口/介质类型：按 Win32_DiskDrive 的 InterfaceType + Model/MediaType 判断 SSD / NVMe / HDD，
        /// 过滤 USB 移动盘；多盘去重后分号拼接，如 “SATA SSD; NVMe”。
        /// </summary>
        [SupportedOSPlatform("windows")]
        private static string QueryDiskInterfaceType(ManagementScope scope)
        {
            HashSet<string> types = new HashSet<string>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT InterfaceType, Model, MediaType FROM Win32_DiskDrive")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            string? iface = obj["InterfaceType"]?.ToString();
                            string? model = obj["Model"]?.ToString() ?? string.Empty;
                            string? media = obj["MediaType"]?.ToString() ?? string.Empty;
                            if (string.IsNullOrWhiteSpace(iface)) continue;
                            if (iface.Equals("USB", StringComparison.OrdinalIgnoreCase)) continue; // 过滤 U 盘/移动硬盘

                            // 介质判断：NVMe 型号 → NVMe；型号/介质含 SSD → SSD；否则按接口类型
                            string kind;
                            if (model.Contains("NVMe", StringComparison.OrdinalIgnoreCase) ||
                                iface.Contains("NVMe", StringComparison.OrdinalIgnoreCase))
                            {
                                kind = "NVMe";
                            }
                            else if (model.Contains("SSD", StringComparison.OrdinalIgnoreCase) ||
                                     media.Contains("SSD", StringComparison.OrdinalIgnoreCase))
                            {
                                kind = "SSD";
                            }
                            else if (media.Contains("SSD") || model.Contains("Solid State", StringComparison.OrdinalIgnoreCase))
                            {
                                kind = "SSD";
                            }
                            else
                            {
                                // 常规机械盘：接口类型（SATA/SCSI/IDE） + HDD
                                kind = iface.Trim() + " HDD";
                            }
                            types.Add(kind);
                        }
                    }
                }
            }
            catch { /* 硬盘类型缺失不影响 */ }
            return string.Join("; ", types);
        }

        /// <summary>上次开机时间：Win32_OperatingSystem.LastBootUpTime → “yyyy-MM-dd HH:mm（N 天前）”</summary>
        [SupportedOSPlatform("windows")]
        private static string QueryLastBootTime(ManagementScope scope)
        {
            string? raw = QueryScalar(scope, "Win32_OperatingSystem", "LastBootUpTime");
            if (!TryFormatDmtfDate(raw, out string formatted)) return string.Empty;

            try
            {
                DateTime boot = ManagementDateTimeConverter.ToDateTime(raw);
                int days = (DateTime.Now - boot).Days;
                if (days < 0) days = 0;
                return formatted + $"（{days} 天前）";
            }
            catch { return formatted; }
        }

        /// <summary>
        /// 显示器型号：Win32_PnPEntity 中 PNPClass=Monitor 的 Name，
        /// 过滤 “通用即插即用监视器 / Generic PnP Monitor” 等无型号条目，去重后分号拼接。
        /// </summary>
        [SupportedOSPlatform("windows")]
        private static string QueryMonitor(ManagementScope scope)
        {
            List<string> monitors = new List<string>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT Name FROM Win32_PnPEntity WHERE PNPClass = 'Monitor'")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            string? name = obj["Name"]?.ToString();
                            if (string.IsNullOrWhiteSpace(name)) continue;
                            if (name.Contains("通用", StringComparison.OrdinalIgnoreCase) ||
                                name.Contains("即插即用", StringComparison.OrdinalIgnoreCase) ||
                                name.Contains("Generic", StringComparison.OrdinalIgnoreCase) ||
                                name.Contains("PnP", StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }
                            if (!monitors.Contains(name))
                            {
                                monitors.Add(name);
                            }
                        }
                    }
                }
            }
            catch { /* 显示器缺失不影响 */ }
            return string.Join("; ", monitors);
        }

        private static int ToInt(object? value)
        {
            if (value == null) return 0;
            try { return Convert.ToInt32(value); } catch { return 0; }
        }

        private static ulong ToUInt64(object? value)
        {
            if (value == null) return 0;
            try { return Convert.ToUInt64(value); } catch { return 0; }
        }

        [SupportedOSPlatform("windows")]
        private static string BuildOsString(ManagementScope scope)
        {
            string caption = QueryScalar(scope, "Win32_OperatingSystem", "Caption")?.Trim() ?? "";
            string version = QueryScalar(scope, "Win32_OperatingSystem", "Version") ?? "";
            string build = QueryScalar(scope, "Win32_OperatingSystem", "BuildNumber") ?? "";
            string arch = QueryScalar(scope, "Win32_OperatingSystem", "OSArchitecture") ?? "";

            string s = caption;
            if (!string.IsNullOrEmpty(version))
            {
                s += " (" + version + (string.IsNullOrEmpty(build) ? "" : "." + build) + ")";
            }
            if (!string.IsNullOrEmpty(arch))
            {
                s += " " + arch;
            }
            if (TryFormatDmtfDate(QueryScalar(scope, "Win32_OperatingSystem", "InstallDate"), out string installDate))
            {
                s += "（安装于 " + installDate + "）";
            }
            return s;
        }

        /// <summary>把 WMI DMTF 时间（如 20230501103000.000000+480）转成 yyyy-MM-dd</summary>
        [SupportedOSPlatform("windows")]
        private static bool TryFormatDmtfDate(string? dmtf, out string formatted)
        {
            formatted = string.Empty;
            if (string.IsNullOrWhiteSpace(dmtf)) return false;
            try
            {
                DateTime dt = ManagementDateTimeConverter.ToDateTime(dmtf);
                if (dt.Year < 1900) return false;
                formatted = dt.ToString("yyyy-MM-dd");
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// 设备类型判定：按 Win32_SystemEnclosure.ChassisTypes 归类为台账规范中文值
        /// （台式电脑/笔记本电脑/服务器），与 AssetDeviceTypes 字典、筛选、统计口径一致。
        /// 采集端直接产出中文规范值，避免英文值（Desktop/Laptop）入库后与字典值并存、
        /// 要等下次启动迁移才统一的口径分裂。
        /// </summary>
        [SupportedOSPlatform("windows")]
        private static string DetectDeviceType(ManagementScope scope, string brand = "", string model = "", string hostname = "", string ip = "", string mac = "")
        {
            ushort[]? chassisTypes = null;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT ChassisTypes FROM Win32_SystemEnclosure")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            if (obj["ChassisTypes"] is ushort[] types)
                            {
                                chassisTypes = types;
                                break;
                            }
                        }
                    }
                }
            }
            catch { /* 忽略查询异常 */ }

            var ctx = new AssetClassificationContext
            {
                HostName = hostname,
                Manufacturer = brand,
                Model = model,
                IPAddress = ip,
                MacAddress = mac,
                ChassisTypes = chassisTypes
            };

            // 优先调用系统分类引擎规则，解耦硬编码
            try
            {
                var repo = new ClassificationRepository();
                var rules = repo.GetAllRulesAsync(enabledOnly: true).GetAwaiter().GetResult();
                if (rules != null && rules.Count > 0)
                {
                    var decision = AssetClassificationEngine.Evaluate(ctx, rules);
                    if (!string.IsNullOrEmpty(decision.DeviceType)) return decision.DeviceType;
                }
            }
            catch { }

            // 兜底机箱判定
            if (chassisTypes != null)
            {
                foreach (ushort t in chassisTypes)
                {
                    switch (t)
                    {
                        case 8: case 9: case 10: case 14: case 30: case 31: case 32:
                            return AssetDeviceTypes.Laptop;
                        case 17: case 23: case 28:
                            return AssetDeviceTypes.Server;
                    }
                }
            }

            if (model.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || brand.Contains("VMware", StringComparison.OrdinalIgnoreCase))
                return "虚拟机·计算节点";

            return AssetDeviceTypes.Desktop;
        }

        [SupportedOSPlatform("windows")]
        private static string QueryAntivirus(string host, ConnectionOptions options, bool local)
        {
            try
            {
                ManagementScope avScope = BuildScope(host, @"root\SecurityCenter2", options, local);
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    avScope, new ObjectQuery("SELECT displayName FROM AntiVirusProduct")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    HashSet<string> names = new HashSet<string>();
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            object? value = obj["displayName"];
                            if (value != null) names.Add(value.ToString() ?? string.Empty);
                        }
                    }
                    return string.Join("; ", names);
                }
            }
            catch { return string.Empty; }
        }

        [SupportedOSPlatform("windows")]
        private static List<SoftwareInfo> ReadInstalledSoftware(string host, ConnectionOptions options, bool local, CancellationToken cancellationToken = default)
        {
            List<SoftwareInfo> list = new List<SoftwareInfo>();

            try
            {
                if (local)
                {
                    // 本机直接读本地注册表（不走远程 RPC，极速）
                    AddFromUninstallKey(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", list, "HKLM", "x64");
                    AddFromUninstallKey(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", list, "HKLM", "x86");
                    // 深度穿透：扫描当前用户注册表 HKCU（覆盖新版 VSCode User, Teams, Zoom, 百度网盘等用户级应用）
                    try
                    {
                        AddFromUninstallKey(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall", list, "HKCU", "x64");
                    }
                    catch { }
                }
                else
                {
                    // 当使用指定远程凭据时，OpenRemoteBaseKey 只能使用本地进程令牌，优先使用认证后的 WMI StdRegProv
                    bool useSpecifiedCreds = !string.IsNullOrWhiteSpace(options.Username);
                    bool remoteRegSuccess = false;
                    if (!useSpecifiedCreds)
                    {
                        try
                        {
                            using (RegistryKey remote = RegistryKey.OpenRemoteBaseKey(RegistryHive.LocalMachine, host))
                            {
                                AddFromUninstallKey(remote, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", list, "HKLM", "x64");
                                AddFromUninstallKey(remote, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", list, "HKLM", "x86");
                                remoteRegSuccess = list.Count > 0;
                            }
                        }
                        catch { /* 远程注册表服务默认未开启，回退到 WMI 标准注册表接口 */ }
                    }

                    // 2) 回退到 WMI 标准注册表提供程序 StdRegProv（Windows 内置，无需开启 RemoteRegistry 服务，复用凭据与 135/RPC 通道）
                    if (!remoteRegSuccess || list.Count == 0)
                    {
                        List<SoftwareInfo> wmiList = ReadSoftwareViaStdRegProv(host, options, local, cancellationToken);
                        if (wmiList.Count > 0)
                        {
                            list = wmiList;
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                /* 读取失败返回空列表 */
            }

            return FilterSoftwareList(list);
        }

        /// <summary>
        /// 软件清单去重与过滤：剔除空名/过短条目与 Windows 更新补丁（KB 开头且版本 6.x），
        /// 按 名称|版本 去重（保留首条）。单独抽出便于单元测试，防止回归。
        /// </summary>
        public static List<SoftwareInfo> FilterSoftwareList(IEnumerable<SoftwareInfo>? list)
        {
            if (list == null) return new List<SoftwareInfo>();

            HashSet<string> seen = new HashSet<string>();
            List<SoftwareInfo> deduped = new List<SoftwareInfo>();
            foreach (SoftwareInfo s in list)
            {
                if (string.IsNullOrWhiteSpace(s.DisplayName)) continue;
                if (s.DisplayName.Length < 2) continue;
                if (s.DisplayName.StartsWith("KB", StringComparison.OrdinalIgnoreCase) &&
                    s.DisplayName.Length <= 12 && s.DisplayVersion.StartsWith("6.", StringComparison.OrdinalIgnoreCase))
                {
                    continue; // 跳过 Windows 更新补丁（由专门的 Assets_Hotfixes 表承载）
                }
                if (seen.Add(s.DisplayName + "|" + s.DisplayVersion))
                {
                    deduped.Add(s);
                }
            }
            return deduped;
        }

        [SupportedOSPlatform("windows")]
        private static void AddFromUninstallKey(RegistryKey baseKey, string path, List<SoftwareInfo> list, string source = "HKLM", string arch = "x64")
        {
            using (RegistryKey? uninstall = baseKey.OpenSubKey(path))
            {
                if (uninstall == null) return;

                foreach (string subName in uninstall.GetSubKeyNames())
                {
                    try
                    {
                        using (RegistryKey? sub = uninstall.OpenSubKey(subName))
                        {
                            if (sub == null) continue;
                            object? display = sub.GetValue("DisplayName");
                            if (display == null) continue;

                            string displayName = display.ToString()?.Trim() ?? string.Empty;
                            if (string.IsNullOrWhiteSpace(displayName)) continue;

                            // 过滤系统组件与依赖包
                            object? sysComp = sub.GetValue("SystemComponent");
                            if (sysComp is int sysInt && sysInt == 1) continue;

                            object? parentKey = sub.GetValue("ParentKeyName");
                            if (parentKey != null && !string.IsNullOrWhiteSpace(parentKey.ToString())) continue;

                            // 估算占用体积（KB 换算为 MB）
                            double? sizeMb = null;
                            object? rawSize = sub.GetValue("EstimatedSize");
                            if (rawSize != null && double.TryParse(rawSize.ToString(), out double sizeKb) && sizeKb > 0)
                            {
                                sizeMb = Math.Round(sizeKb / 1024.0, 2);
                            }

                            string installLoc = sub.GetValue("InstallLocation")?.ToString()?.Trim() ?? string.Empty;
                            string installDate = sub.GetValue("InstallDate")?.ToString()?.Trim() ?? string.Empty;
                            if (installDate.Length == 8 && int.TryParse(installDate, out _))
                            {
                                installDate = $"{installDate.Substring(0, 4)}-{installDate.Substring(4, 2)}-{installDate.Substring(6, 2)}";
                            }
                            string uninstallStr = sub.GetValue("UninstallString")?.ToString()?.Trim() ?? string.Empty;

                            list.Add(new SoftwareInfo
                            {
                                DisplayName = displayName,
                                DisplayVersion = sub.GetValue("DisplayVersion")?.ToString()?.Trim() ?? string.Empty,
                                Publisher = sub.GetValue("Publisher")?.ToString()?.Trim() ?? string.Empty,
                                InstallDate = installDate,
                                InstallLocation = installLoc,
                                EstimatedSizeMB = sizeMb,
                                InstallSource = source,
                                Architecture = arch,
                                UninstallString = uninstallStr
                            });
                        }
                    }
                    catch { /* 单项读取失败忽略 */ }
                }
            }
        }

        /// <summary>
        /// 通过 WMI 内置标准注册表提供程序 (root\default:StdRegProv) 远程枚举已安装软件。
        /// 只要目标机开放 WMI（135 端口），即可直接读取 64 位与 32 位 Uninstall 注册表项。
        /// </summary>
        [SupportedOSPlatform("windows")]
        private static List<SoftwareInfo> ReadSoftwareViaStdRegProv(string host, ConnectionOptions options, bool local, CancellationToken cancellationToken = default)
        {
            List<SoftwareInfo> list = new List<SoftwareInfo>();
            try
            {
                ManagementScope defaultScope = BuildScope(host, @"root\default", options, local);
                if (!defaultScope.IsConnected) defaultScope.Connect();

                using ManagementClass regClass = new ManagementClass(defaultScope, new ManagementPath("StdRegProv"), null);

                var searchPaths = new[]
                {
                    (Path: @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", Arch: "x64"),
                    (Path: @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", Arch: "x86")
                };

                const uint HKLM = 0x80000002; // HKEY_LOCAL_MACHINE

                foreach (var item in searchPaths)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        using ManagementBaseObject inParams = regClass.GetMethodParameters("EnumKey");
                        inParams["hDefKey"] = HKLM;
                        inParams["sSubKeyName"] = item.Path;
                        using ManagementBaseObject outParams = regClass.InvokeMethod("EnumKey", inParams, null);
                        if (outParams["sNames"] is string[] subKeys && subKeys != null)
                        {
                            foreach (string subKey in subKeys)
                            {
                                cancellationToken.ThrowIfCancellationRequested();
                                if (string.IsNullOrWhiteSpace(subKey)) continue;
                                string fullSubKeyPath = item.Path + "\\" + subKey;

                                string displayName = GetRegStringValue(regClass, HKLM, fullSubKeyPath, "DisplayName");
                                if (string.IsNullOrWhiteSpace(displayName)) continue;

                                // 与本地注册表过滤口径一致：剔除系统组件与附属补丁子项
                                uint? sysComp = GetRegDwordValue(regClass, HKLM, fullSubKeyPath, "SystemComponent");
                                if (sysComp.HasValue && sysComp.Value == 1) continue;
                                string parentKey = GetRegStringValue(regClass, HKLM, fullSubKeyPath, "ParentKeyName");
                                if (!string.IsNullOrWhiteSpace(parentKey)) continue;

                                string displayVersion = GetRegStringValue(regClass, HKLM, fullSubKeyPath, "DisplayVersion");
                                string publisher = GetRegStringValue(regClass, HKLM, fullSubKeyPath, "Publisher");
                                string installLoc = GetRegStringValue(regClass, HKLM, fullSubKeyPath, "InstallLocation");
                                string installDate = GetRegStringValue(regClass, HKLM, fullSubKeyPath, "InstallDate");
                                if (installDate.Length == 8 && int.TryParse(installDate, out _))
                                {
                                    installDate = $"{installDate.Substring(0, 4)}-{installDate.Substring(4, 2)}-{installDate.Substring(6, 2)}";
                                }

                                uint? rawSize = GetRegDwordValue(regClass, HKLM, fullSubKeyPath, "EstimatedSize");
                                double? sizeMb = rawSize.HasValue && rawSize.Value > 0 ? Math.Round(rawSize.Value / 1024.0, 2) : null;

                                list.Add(new SoftwareInfo
                                {
                                    DisplayName = displayName,
                                    DisplayVersion = displayVersion,
                                    Publisher = publisher,
                                    InstallLocation = installLoc,
                                    InstallDate = installDate,
                                    EstimatedSizeMB = sizeMb,
                                    InstallSource = "HKLM",
                                    Architecture = item.Arch
                                });
                            }
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch { /* 忽略单个分支读取失败 */ }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { /* StdRegProv 不可用时返回空列表 */ }
            return list;
        }

        [SupportedOSPlatform("windows")]
        private static string GetRegStringValue(ManagementClass regClass, uint hDefKey, string subKeyPath, string valueName)
        {
            try
            {
                using ManagementBaseObject inParams = regClass.GetMethodParameters("GetStringValue");
                inParams["hDefKey"] = hDefKey;
                inParams["sSubKeyName"] = subKeyPath;
                inParams["sValueName"] = valueName;
                using ManagementBaseObject outParams = regClass.InvokeMethod("GetStringValue", inParams, null);
                return outParams["sValue"]?.ToString() ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        [SupportedOSPlatform("windows")]
        private static uint? GetRegDwordValue(ManagementClass regClass, uint hDefKey, string subKeyPath, string valueName)
        {
            try
            {
                using ManagementBaseObject inParams = regClass.GetMethodParameters("GetDWORDValue");
                inParams["hDefKey"] = hDefKey;
                inParams["sSubKeyName"] = subKeyPath;
                inParams["sValueName"] = valueName;
                using ManagementBaseObject outParams = regClass.InvokeMethod("GetDWORDValue", inParams, null);
                if (outParams["uValue"] is uint val) return val;
                if (outParams["uValue"] != null && uint.TryParse(outParams["uValue"].ToString(), out uint parsed)) return parsed;
                return null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 深度提取系统已安装补丁（QFE / Win32_QuickFixEngineering，直接复用已建连的 root\cimv2 Scope）
        /// </summary>
        [SupportedOSPlatform("windows")]
        private static List<HotfixInfo> ReadHotfixes(ManagementScope scope)
        {
            List<HotfixInfo> hotfixes = new List<HotfixInfo>();
            try
            {
                if (!scope.IsConnected) scope.Connect();
                using ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT HotFixID, Description, InstalledOn, InstalledBy FROM Win32_QuickFixEngineering"));
                using ManagementObjectCollection results = searcher.Get();
                foreach (ManagementObject obj in results)
                {
                    using (obj)
                    {
                        string id = obj["HotFixID"]?.ToString()?.Trim() ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(id)) continue;
                        hotfixes.Add(new HotfixInfo
                        {
                            HotfixCode = id,
                            Description = obj["Description"]?.ToString()?.Trim() ?? string.Empty,
                            InstalledOn = obj["InstalledOn"]?.ToString()?.Trim() ?? string.Empty,
                            InstalledBy = obj["InstalledBy"]?.ToString()?.Trim() ?? string.Empty
                        });
                    }
                }
            }
            catch { }
            return hotfixes;
        }

        /// <summary>
        /// 深度采集防病毒软件运行状态与系统防火墙健康度（root\SecurityCenter2）
        /// </summary>
        [SupportedOSPlatform("windows")]
        private static SecurityHealthInfo ReadSecurityHealth(string host, ConnectionOptions options, bool local, string avProduct)
        {
            SecurityHealthInfo health = new SecurityHealthInfo
            {
                AntivirusProduct = avProduct,
                LastScanTime = DateTime.Now
            };

            try
            {
                ManagementScope avScope = BuildScope(host, @"root\SecurityCenter2", options, local);
                if (!avScope.IsConnected) avScope.Connect();

                // 1) 杀毒软件实时防护与病毒库状态
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    avScope, new ObjectQuery("SELECT displayName, productState FROM AntiVirusProduct")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            string name = obj["displayName"]?.ToString() ?? string.Empty;
                            if (!string.IsNullOrEmpty(name) && string.IsNullOrEmpty(health.AntivirusProduct))
                            {
                                health.AntivirusProduct = name;
                            }

                            if (obj["productState"] is object rawState && uint.TryParse(rawState.ToString(), out uint state))
                            {
                                // 提取实时防护状态位
                                uint rtStatus = (state >> 8) & 0xFF;
                                health.IsRealTimeProtectionEnabled = (rtStatus & 0x10) != 0;
                                // 提取病毒库最新状态位 (0x00 为最新，0x10 为过期)
                                uint defStatus = state & 0xF0;
                                health.IsDefinitionsUpToDate = (defStatus == 0x00);
                            }
                        }
                    }
                }

                // 2) 防火墙运行状态
                using (ManagementObjectSearcher fwSearcher = new ManagementObjectSearcher(
                    avScope, new ObjectQuery("SELECT displayName, productState FROM FirewallProduct")))
                using (ManagementObjectCollection fwResults = fwSearcher.Get())
                {
                    foreach (ManagementObject obj in fwResults)
                    {
                        using (obj)
                        {
                            if (obj["productState"] is object rawState && uint.TryParse(rawState.ToString(), out uint state))
                            {
                                uint rtStatus = (state >> 8) & 0xFF;
                                if ((rtStatus & 0x10) != 0) health.IsFirewallEnabled = true;
                            }
                        }
                    }
                }
            }
            catch
            {
                // 若 SecurityCenter2 不可用（例如 Windows Server 操作系统），采用安全预设
                if (!string.IsNullOrEmpty(health.AntivirusProduct))
                {
                    health.IsRealTimeProtectionEnabled = true;
                    health.IsDefinitionsUpToDate = true;
                }
            }

            return health;
        }

        private static string FormatBytes(ulong bytes)
        {
            if (bytes == 0) return string.Empty;
            double gb = bytes / 1024.0 / 1024.0 / 1024.0;
            if (gb >= 1024) return (gb / 1024.0).ToString("0.00") + " TB";
            return gb.ToString("0") + " GB";
        }

        /// <summary>
        /// 异步探测指定主机的 TCP 端口是否开放（非阻塞连接，超时/异常均视为关闭）。
        /// </summary>
        public static async Task<bool> ProbeTcpPortAsync(string host, int port, int timeoutMs = 1500, CancellationToken cancellationToken = default)
        {
            try
            {
                using System.Net.Sockets.TcpClient client = new System.Net.Sockets.TcpClient();
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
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
        /// 全球IT经理级前置探活分流分类结果
        /// </summary>
        public enum PreflightTriageResult
        {
            OfflineOrBlocked,
            WinRmPreferred,
            WmiDcom,
            LinuxOrMacSsh,
            SmbOnly
        }

        /// <summary>
        /// 全球IT经理级前置高速探活嗅探矩阵 (Pre-flight Triage)
        /// 并发嗅探 5985(WinRM), 135(WMI), 22(SSH), 445(SMB)，单端口超时仅 150ms。
        /// 若全不通，0秒耗时直接判定主机离线或全端口封锁，彻底免疫长等待超时！
        /// </summary>
        public static async Task<PreflightTriageResult> PreflightTriageAsync(string host, int timeoutMs = 150, CancellationToken cancellationToken = default)
        {
            if (IsLocalHost(host)) return PreflightTriageResult.WmiDcom;

            var tWinRm = ProbeTcpPortAsync(host, 5985, timeoutMs, cancellationToken);
            var tWmi = ProbeTcpPortAsync(host, 135, timeoutMs, cancellationToken);
            var tSsh = ProbeTcpPortAsync(host, 22, timeoutMs, cancellationToken);
            var tSmb = ProbeTcpPortAsync(host, 445, timeoutMs, cancellationToken);

            await Task.WhenAll(tWinRm, tWmi, tSsh, tSmb).ConfigureAwait(false);

            bool winRmOpen = await tWinRm;
            bool wmiOpen = await tWmi;
            bool sshOpen = await tSsh;
            bool smbOpen = await tSmb;

            if (winRmOpen) return PreflightTriageResult.WinRmPreferred;
            if (sshOpen && !wmiOpen) return PreflightTriageResult.LinuxOrMacSsh;
            if (wmiOpen) return PreflightTriageResult.WmiDcom;
            if (smbOpen) return PreflightTriageResult.SmbOnly;

            return PreflightTriageResult.OfflineOrBlocked;
        }


        private static string StripDomain(string? user)
        {
            if (string.IsNullOrWhiteSpace(user)) return string.Empty;
            int idx = user.IndexOf('\\');
            return idx >= 0 ? user.Substring(idx + 1) : user;
        }

        private static string CleanDeviceUuid(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string u = raw.Trim().ToUpperInvariant();
            if (u == "00000000-0000-0000-0000-000000000000" ||
                u == "FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF" ||
                u == "03000200-0400-0500-0006-000700080009")
            {
                return string.Empty;
            }
            return u;
        }

        private static string CleanVendorValue(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            string v = value.Trim();
            if (v.Contains("To Be Filled", StringComparison.OrdinalIgnoreCase) ||
                v.Contains("System Product", StringComparison.OrdinalIgnoreCase) ||
                v.Contains("Default string", StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }
            return v;
        }

        /// <summary>
        /// 快速探测 TCP 端口是否开放（用于区分“目标机离线”与“目标机在线但 WMI 被防火墙拦截”）。
        /// 连接成功返回 true；拒连/超时/异常返回 false。阻塞调用（内部短超时，仅用于失败后的诊断）。
        /// </summary>
        public static bool ProbeTcpPort(string host, int port, int timeoutMs = 1500)
        {
            try
            {
                return Task.Run(async () => await ProbeTcpPortAsync(host, port, timeoutMs).ConfigureAwait(false)).GetAwaiter().GetResult();
            }
            catch
            {
                return false;
            }
        }

        /// <summary>判断错误是否为“RPC 服务器不可达”类（0x800706BA/BE 或英文/中文 RPC 文案）</summary>
        public static bool IsRpcUnavailableError(string? message)
        {
            if (string.IsNullOrWhiteSpace(message)) return false;
            return message.Contains("0x800706BA") || message.Contains("0x800706BE") ||
                message.IndexOf("RPC server is unavailable", StringComparison.OrdinalIgnoreCase) >= 0 ||
                message.Contains("RPC 服务器不可用") || message.Contains("RPC 服务器不可达");
        }

        /// <summary>
        /// 构建 RPC 类失败（0x800706BA）的可读诊断：结合 TCP 135 探测结果给出具体处置建议。
        /// port135Open：true=端口已开放、false=未开放（离线或防火墙拦截）。纯逻辑，可单元测试。
        /// </summary>
        public static string DescribeRpcFailure(bool port135Open)
        {
            if (port135Open)
            {
                return "目标机 WMI 端口(135)已开放但连接失败：请检查目标机 Winmgmt 服务是否运行、" +
                    "DCOM 动态端口(49152-65535)是否放行、以及采集账号是否在目标机 Administrators 组";
            }
            return "目标机未开放 WMI（135 端口不通，可能离线或防火墙拦截）：请确认目标机在线，并放行其防火墙的 " +
                "Windows Management Instrumentation (WMI) 入站规则；域内多台可 GPO 下发：" +
                "netsh advfirewall firewall set rule group=\"windows management instrumentation (wmi)\" new enable=yes";
        }

        /// <summary>
        /// 本机采集失败的排查提示（纯逻辑，可测试）：WMI 服务未启动 / 权限不足 / 仓库异常等本地原因。
        /// </summary>
        public static string FriendlyLocalError(Exception ex)
        {
            string msg = ex.Message ?? string.Empty;

            if (ex is UnauthorizedAccessException || msg.Contains("0x80070005") ||
                msg.Contains("Access denied", StringComparison.OrdinalIgnoreCase) ||
                msg.Contains("拒绝访问"))
            {
                return "权限不足：请以管理员身份重新运行本程序后再采集本机。";
            }
            if (msg.Contains("0x800706BA") || msg.Contains("0x800706BE") ||
                msg.Contains("RPC server is unavailable", StringComparison.OrdinalIgnoreCase))
            {
                return "WMI 服务（Winmgmt）未运行或异常。请以管理员身份打开命令行执行：sc start winmgmt，然后重试。";
            }
            if (msg.Contains("0x8004100E") || msg.Contains("0x80041002") ||
                msg.Contains("0x80041010") || msg.Contains("0x80041003"))
            {
                return "本机 WMI 仓库异常或类缺失。请以管理员身份执行：winmgmt /salvagerepository，然后重试。";
            }
            return "本机采集失败：" + msg;
        }

        private static string FriendlyError(Exception ex, DiscoveryCredentials? credentials)
        {
            string msg = ex.Message ?? string.Empty;

            // 是否使用“指定账号”（非当前 Windows 凭据），且未填域 → 本地(非域)账号场景
            bool localAccount = credentials != null && !credentials.UseCurrentUser
                && string.IsNullOrWhiteSpace(credentials.Domain);

            if (msg.Contains("0x8007052E") ||
                msg.IndexOf("Logon failure", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.Contains("登录失败") || msg.Contains("密码错误"))
            {
                return "用户名或密码错误，请检查凭据设置";
            }

            if (msg.Contains("0x80041064") ||
                msg.IndexOf("User credentials cannot be used for local connections", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.Contains("本地连接"))
            {
                return "本地连接无法指定远程凭据（采集本机请勾选“使用当前登录身份”）";
            }

            if (ex is UnauthorizedAccessException || msg.Contains("0x80070005") ||
                msg.IndexOf("Access is denied", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.IndexOf("Access denied", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.Contains("拒绝访问"))
            {
                if (localAccount)
                {
                    return "权限不足：本地(非域)账号远程访问受 UAC 限制。请在目标机注册表设置 " +
                        "HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\System\\" +
                        "LocalAccountTokenFilterPolicy = 1（DWORD）后重启目标机，或改用域账号 / 目标机内置 Administrator。";
                }
                return "权限不足（当前账号需对目标机有管理员权限）";
            }

            if (msg.Contains("0x800706BA") || msg.Contains("0x800706BE") ||
                msg.Contains("0x800706D3") || msg.Contains("0x800706D8") ||
                msg.IndexOf("RPC server is unavailable", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.Contains("RPC 服务器不可用"))
            {
                return "目标机离线或未开放 WMI（需开放 135/445 端口，建议域内 GPO 放开）";
            }

            if (msg.Contains("0x80010108") ||
                msg.IndexOf("disconnected from its clients", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.Contains("断开连接"))
            {
                return "远程 RPC 连接中断（目标机可能已关机、重启或服务中止）";
            }

            if (msg.Contains("0x80070079") ||
                msg.IndexOf("semaphore timeout", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.Contains("信号灯超时"))
            {
                return "网络连接响应超时（目标机网络延迟过高或被防火墙丢包）";
            }

            if (msg.Contains("0x80070035") ||
                msg.IndexOf("network path was not found", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.Contains("找不到网络路径"))
            {
                return "找不到网络路径（目标机离线或不可达）";
            }

            if (msg.Contains("0x80070033") || msg.Contains("0x800704B3") ||
                msg.IndexOf("network name cannot be found", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.Contains("找不到网络名"))
            {
                return "找不到网络名或路径不可达（请检查 DNS 解析与 IP 设置）";
            }

            if (msg.Contains("0x8004100E") ||
                msg.IndexOf("Invalid namespace", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.Contains("命名空间无效"))
            {
                return "命名空间无效（目标机非 Windows 系统或 WMI 损坏）";
            }

            if (msg.Contains("0x80041010") ||
                msg.IndexOf("Invalid class", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.Contains("无效类"))
            {
                return "目标机 WMI 类缺失或损坏（可能需在目标机执行 winmgmt /salvagerepository）";
            }

            if (msg.Contains("0x80041003"))
            {
                return "WMI 命名空间访问拒绝（请检查目标机 DCOM 与 WMI 安全权限）";
            }

            if (ex is TaskCanceledException || ex is OperationCanceledException ||
                msg.IndexOf("task was canceled", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "采集操作超时或已取消";
            }

            if (ex is TimeoutException || msg.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "采集响应超时";
            }

            return string.IsNullOrWhiteSpace(msg) ? "未知采集异常" : "采集失败: " + msg;
        }

        /// <summary>
        /// 本机实机遥测采集（供 Agent 上报）：
        /// 1. SSD SMART 磨损剩余寿命百分比（MSFT_StorageReliabilityCounter.Wear）；
        /// 2. 近 30 天系统蓝屏/BugCheck 次数（System Event ID 1001）；
        /// 3. 近 14 天高频交互式登录主使用人（Security Event ID 4624，LogonType 2/10/11，剔除 IT/服务账号）。
        /// 任何单项受权限或驱动限制失败时均静默降级为 null/空串，绝不影响主流程。
        /// </summary>
        [SupportedOSPlatform("windows")]
        private static void CollectLocalTelemetry(MachineDiscoveryResult result)
        {
            result.SsdRemainingLifePercent = QueryLocalSsdRemainingLifePercent();
            result.BsodCount30d = QueryLocalBsodCount30d();
            result.PrimaryUser14d = QueryLocalPrimaryUser14d();
        }

        [SupportedOSPlatform("windows")]
        private static int? QueryLocalSsdRemainingLifePercent()
        {
            try
            {
                var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
                scope.Connect();
                using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT Wear FROM MSFT_StorageReliabilityCounter"));
                using ManagementObjectCollection results = searcher.Get();
                int? minRemaining = null;
                foreach (ManagementObject obj in results)
                {
                    using (obj)
                    {
                        var wearObj = obj["Wear"];
                        if (wearObj == null) continue;
                        if (int.TryParse(wearObj.ToString(), out int wear) && wear >= 0 && wear <= 100)
                        {
                            int remaining = Math.Clamp(100 - wear, 0, 100);
                            if (!minRemaining.HasValue || remaining < minRemaining.Value)
                                minRemaining = remaining;
                        }
                    }
                }
                return minRemaining;
            }
            catch
            {
                return null;
            }
        }

        [SupportedOSPlatform("windows")]
        private static int? QueryLocalBsodCount30d()
        {
            try
            {
                string since = ManagementDateTimeConverter.ToDmtfDateTime(DateTime.Now.AddDays(-30));
                var scope = new ManagementScope(@"\\.\root\cimv2");
                scope.Connect();
                string query = $"SELECT EventCode, SourceName FROM Win32_NTLogEvent WHERE Logfile='System' AND EventCode=1001 AND TimeGenerated >= '{since}'";
                using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery(query));
                using ManagementObjectCollection results = searcher.Get();
                int count = 0;
                foreach (ManagementObject obj in results)
                {
                    using (obj)
                    {
                        string src = obj["SourceName"]?.ToString() ?? string.Empty;
                        if (src.Contains("BugCheck", StringComparison.OrdinalIgnoreCase) ||
                            src.Contains("WER-SystemErrorReporting", StringComparison.OrdinalIgnoreCase))
                        {
                            count++;
                        }
                    }
                }
                return count;
            }
            catch
            {
                return null;
            }
        }

        [SupportedOSPlatform("windows")]
        private static string QueryLocalPrimaryUser14d()
        {
            try
            {
                string since = ManagementDateTimeConverter.ToDmtfDateTime(DateTime.Now.AddDays(-14));
                var scope = new ManagementScope(@"\\.\root\cimv2");
                scope.Connect();
                string query = $"SELECT InsertionStrings, TimeGenerated FROM Win32_NTLogEvent WHERE Logfile='Security' AND EventCode=4624 AND TimeGenerated >= '{since}'";
                using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery(query));
                using ManagementObjectCollection results = searcher.Get();
                var userCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                int scanned = 0;
                foreach (ManagementObject obj in results)
                {
                    using (obj)
                    {
                        if (++scanned > 2000) break;
                        if (obj["InsertionStrings"] is not string[] args || args.Length < 9) continue;

                        // Event 4624 InsertionStrings: [5]=TargetUserName, [8]=LogonType
                        string logonType = args[8]?.Trim() ?? string.Empty;
                        if (logonType != "2" && logonType != "10" && logonType != "11") continue;

                        string user = args[5]?.Trim() ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(user) ||
                            user.EndsWith("$", StringComparison.Ordinal) ||
                            user.Equals("SYSTEM", StringComparison.OrdinalIgnoreCase) ||
                            user.StartsWith("DWM-", StringComparison.OrdinalIgnoreCase) ||
                            user.StartsWith("UMFD-", StringComparison.OrdinalIgnoreCase) ||
                            AutonomousOwnerDetectionService.IsAdminOrServiceAccount(user))
                        {
                            continue;
                        }

                        userCounts[user] = userCounts.TryGetValue(user, out int c) ? c + 1 : 1;
                    }
                }
                return userCounts.Count == 0
                    ? string.Empty
                    : userCounts.OrderByDescending(kv => kv.Value).First().Key;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
