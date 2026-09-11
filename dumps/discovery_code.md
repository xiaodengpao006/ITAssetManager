This file is a merged representation of a subset of the codebase, containing specifically included files and files not matching ignore patterns, combined into a single document by Repomix.

# File Summary

## Purpose
This file contains a packed representation of a subset of the repository's contents that is considered the most important context.
It is designed to be easily consumable by AI systems for analysis, code review,
or other automated processes.

## File Format
The content is organized as follows:
1. This summary section
2. Repository information
3. Directory structure
4. Repository files (if enabled)
5. Multiple file entries, each consisting of:
  a. A header with the file path (## File: path/to/file)
  b. The full contents of the file in a code block

## Usage Guidelines
- This file should be treated as read-only. Any changes should be made to the
  original repository files, not this packed version.
- When processing this file, use the file path to distinguish
  between different files in the repository.
- Be aware that this file may contain sensitive information. Handle it with
  the same level of security as you would the original repository.

## Notes
- Some files may have been excluded based on .gitignore rules and Repomix's configuration
- Binary files are not included in this packed representation. Please refer to the Repository Structure section for a complete list of file paths, including binary files
- Only files matching these patterns are included: **/*Discover*, **/*Collect*, **/*Wmi*, **/*Ad*, **/*Ldap*, **/*Dhcp*, **/*Network*
- Files matching these patterns are excluded: **/bin/**, **/obj/**
- Files matching patterns in .gitignore are excluded
- Files matching default ignore patterns are excluded
- Files are sorted by Git change count (files with more changes are at the bottom)

# Directory Structure
```
ITAssetManager/
  Models (数据模型层)/
    AssetDiscoveryModels.cs
  Services (服务层)/
    AssetDiscoveryService.cs
    NetworkDiagnosticsService.cs
  Utils (工具层)/
    DiscoverySettings.cs
    DiscoveryStats.cs
    NetworkKpiCalculator.cs
ITAssetManager.Wpf/
  AdDirectoryService.cs
  AdOuSyncWindow.xaml
  AdOuSyncWindow.xaml.cs
  AssetDiscoveryWindow.xaml
  AssetDiscoveryWindow.xaml.cs
  DhcpLeaseWindow.xaml
  DhcpLeaseWindow.xaml.cs
  DhcpService.cs
  DiscoveryHistoryWindow.xaml
  DiscoveryHistoryWindow.xaml.cs
  DiscoveryStatsWindow.xaml
  DiscoveryStatsWindow.xaml.cs
  NetworkDeviceDetailWindow.xaml
  NetworkDeviceDetailWindow.xaml.cs
  NetworkDevicesWindow.xaml
  NetworkDevicesWindow.xaml.cs
  NetworkScanWindow.xaml
  NetworkScanWindow.xaml.cs
  WmiScriptAuditWindow.xaml
  WmiScriptAuditWindow.xaml.cs
```

# Files

## File: ITAssetManager/Models (数据模型层)/AssetDiscoveryModels.cs
```csharp
using System;
using System.Collections.Generic;

namespace ITAssetManager
{
    /// <summary>
    /// 远程连接凭据：默认使用当前 Windows 登录凭据；也可指定域账号
    /// </summary>
    public class DiscoveryCredentials
    {
        public bool UseCurrentUser { get; set; } = true;
        public string Domain { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    /// <summary>
    /// 单台机器的采集结果（Success=false 时为失败原因；字段与 Assets_Master 对齐，便于一键入库）
    /// </summary>
    public class MachineDiscoveryResult
    {
        public string Host { get; set; } = string.Empty;          // 用户输入的主机名/IP
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;  // 失败原因（离线/权限不足/超时等）
        public bool IsSelected { get; set; } = true;              // 结果表格勾选列（入库用）

        // —— 资产字段（映射 Assets_Master）——
        public string SwNo { get; set; } = string.Empty;          // 资产编号（采集后自动生成）
        public string Site { get; set; } = string.Empty;          // 厂区（入库前可填）
        public string DeviceType { get; set; } = string.Empty;    // 台式机/笔记本/服务器
        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string HostSN { get; set; } = string.Empty;        // BIOS 序列号
        public string HostName { get; set; } = string.Empty;
        public string Processor { get; set; } = string.Empty;
        public string RAM { get; set; } = string.Empty;
        public string HardDisk { get; set; } = string.Empty;
        public string OS { get; set; } = string.Empty;
        public string Antivirus { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;     // 当前登录用户（AD 反查前为域账号/本地账号；反查后为真实姓名）

        // —— AD 域反查（采集流程中由 AdDirectoryService 填充；非域/本地账户时为空）——
        /// <summary>采集到的原始登录账号（DOMAIN\user 或 本地主机\user），供 AD 反查使用</summary>
        public string RawLogonAccount { get; set; } = string.Empty;
        /// <summary>是否已成功从 AD 反查出人员/组织信息（导入台账时据此覆盖负责人/部门/厂区）</summary>
        public bool AdEnriched { get; set; }
        public string AdDisplayName { get; set; } = string.Empty;   // displayName：真实姓名（张三）
        public string AdSamAccountName { get; set; } = string.Empty; // sAMAccountName：登录名（zhangsan）
        public string AdDepartment { get; set; } = string.Empty;   // AD department -> 使用部门
        public string AdEmail { get; set; } = string.Empty;        // mail
        public string AdPhone { get; set; } = string.Empty;        // telephoneNumber / mobile
        public string AdOuPath { get; set; } = string.Empty;        // 计算机对象 distinguishedName（OU 路径）
        public string AdSite { get; set; } = string.Empty;         // 由 OU 链解析的厂区
        public string AdLastLogonText { get; set; } = string.Empty;// 域控最后活跃时间（yyyy-MM-dd 或 未知）
        /// <summary>域活跃状态：在线 / 30天未登录 / 未加域 / 本地账户</summary>
        public string AdDomainStatus { get; set; } = string.Empty;

        /// <summary>当前登录人展示：AD 反查成功显示“张三 (zhangsan)”，否则回退原始账号</summary>
        public string AdLoginDisplay
            => AdEnriched && !string.IsNullOrEmpty(AdDisplayName)
                ? $"{AdDisplayName} ({AdSamAccountName})"
                : (AdDomainStatus == "本地账户" && !string.IsNullOrEmpty(RawLogonAccount)
                    ? RawLogonAccount + " (本地)"
                    : (string.IsNullOrEmpty(RawLogonAccount) ? OwnerName : RawLogonAccount));

        public List<SoftwareInfo> Software { get; set; } = new List<SoftwareInfo>();

        // —— 网络 / 电池 / 硬盘 / 开机 / 显示器（新增采集）——
        public string IPAddress { get; set; } = string.Empty;      // 本机 IPv4 列表（分号分隔，过滤虚拟网卡）
        public string MacAddress { get; set; } = string.Empty;     // 本机 MAC 列表（分号分隔，过滤虚拟网卡）
        public string BatteryHealth { get; set; } = string.Empty;  // 电池健康度（笔记本；台式机为空）
        public string DiskInterfaceType { get; set; } = string.Empty; // 硬盘接口/介质类型（SATA SSD / NVMe / SATA HDD）
        public string LastBootTime { get; set; } = string.Empty;   // 上次开机时间（如 “2026-08-10 08:30（3 天前）”）
        public string Monitor { get; set; } = string.Empty;        // 显示器型号（分号分隔，过滤无型号的通用监视器）

        // —— 硬件变更比对（防盗/盘点：硬盘序列号 + 显卡，与台账历史比对）——
        public string DiskSerials { get; set; } = string.Empty;    // 硬盘序列号（分号分隔，过滤 USB 移动盘）
        public string VideoController { get; set; } = string.Empty; // 显卡/显示适配器（分号分隔）

        // —— 系统与安全合规 ——
        public int? DiskFreePercent { get; set; }                  // C 盘剩余百分比（null=不可得）
        public string LastPatchDate { get; set; } = string.Empty;  // 最近一次 Windows 补丁安装日期（yyyy-MM-dd）
        public string SangforClient { get; set; } = string.Empty;  // 深信服准入客户端（已安装/未安装）
        public string SecurityBaseline { get; set; } = string.Empty; // 安全基线摘要（补丁时间 + 准入客户端）

        // —— 表格显示辅助 ——
        public int SoftwareCount => Software.Count;

        /// <summary>状态列摘要：成功/失败（完整失败原因见 ErrorToolTip / 日志 / 导出报告）</summary>
        /// <summary>状态列摘要：成功=成功；失败=“失败 · 分类”，归因更直观（完整原因见 ToolTip/日志/导出报告）</summary>
        public string StatusText => Success ? "成功" : "失败 · " + FailureCategory;

        /// <summary>状态列 ToolTip：仅失败时展示完整错误原因（成功行无提示）</summary>
        public string? ErrorToolTip => Success ? null : ErrorMessage;

        /// <summary>
        /// 失败分类（成功=成功；失败按原因归类 RPC不可达/离线/权限不足/超时/其他），
        /// 供结果表格“失败分类”列与整行着色使用。纯逻辑，可单元测试。
        /// </summary>
        public string FailureCategory => Success ? "成功" : AssetDiscoveryService.ClassifyFailure(ErrorMessage);

        public string CompareResult { get; set; } = string.Empty; // 与台账比对结果(新机/疑似换机/配置变化/一致)

        /// <summary>
        /// 硬件变更标记（比对后由窗口填充）：空=无变更；否则如 “🚨 内存减少(16 GB→8 GB)；硬盘序列号变更”。
        /// 供结果表格“硬件变更”列标红展示，直接服务于资产防盗与盘点。
        /// </summary>
        public string HardwareChange { get; set; } = string.Empty;

        /// <summary>是否有硬件变更（表格整行标红触发条件；纯逻辑，可单元测试）</summary>
        public bool HasHardwareChange => !string.IsNullOrEmpty(HardwareChange);

        /// <summary>C 盘剩余空间偏低（&lt;10% 视为爆满预警，表格标红）</summary>
        public bool DiskFull => DiskFreePercent.HasValue && DiskFreePercent.Value < 10;

        /// <summary>最近补丁距今超过 90 天（安全合规预警）</summary>
        public bool PatchStale { get; set; }

        /// <summary>
        /// 机器唯一键（用于入库去重）：同一台电脑多 IP 采集会产生多条结果，
        /// 以 序列号 → 主机名 → 主机/IP 的优先级归一化，避免台账重复入库。
        /// </summary>
        public string MachineKey
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(HostSN)) return "SN:" + HostSN.Trim().ToUpperInvariant();
                if (!string.IsNullOrWhiteSpace(HostName)) return "HN:" + HostName.Trim().ToUpperInvariant();
                return "IP:" + Host.Trim().ToUpperInvariant();
            }
        }
    }

    /// <summary>
    /// 已安装软件条目（写入 Assets_Software 表）
    /// </summary>
    public class SoftwareInfo
    {
        public string DisplayName { get; set; } = string.Empty;
        public string DisplayVersion { get; set; } = string.Empty;
        public string Publisher { get; set; } = string.Empty;
    }

    /// <summary>
    /// 采集项选项（P3 自定义采集）：在模式预设基础上精确指定要采集的可选慢项。
    /// 核心硬件（序列号/品牌/型号/CPU/内存/硬盘/OS/设备类型/网络 IP/MAC/硬盘接口/上次开机）
    /// 始终采集、不参与勾选——它们是机器身份与入库必需字段，且查询开销小。
    /// </summary>
    public sealed class CollectOptions
    {
        /// <summary>模式显示名（快速/标准/完整/自定义），用于状态栏与设置持久化</summary>
        public string Mode { get; set; } = AssetDiscoveryService.CollectModeStandard;

        /// <summary>软件清单（最慢，需远程注册表逐项枚举）</summary>
        public bool Software { get; set; }

        /// <summary>防毒软件（SecurityCenter2 查询）</summary>
        public bool Antivirus { get; set; }

        /// <summary>显示器型号</summary>
        public bool Monitor { get; set; }

        /// <summary>电池健康度</summary>
        public bool Battery { get; set; }

        /// <summary>
        /// 由模式预设生成：快速=全不选；标准=防毒/显示器/电池（默认）；完整=全部含软件。
        /// 纯逻辑，可单元测试；未知模式按标准处理。
        /// </summary>
        public static CollectOptions FromMode(string mode)
        {
            switch (mode)
            {
                case AssetDiscoveryService.CollectModeQuick:
                    return new CollectOptions { Mode = mode };
                case AssetDiscoveryService.CollectModeFull:
                    return new CollectOptions { Mode = mode, Software = true, Antivirus = true, Monitor = true, Battery = true };
                default:
                    return new CollectOptions { Mode = mode, Antivirus = true, Monitor = true, Battery = true };
            }
        }
    }

    /// <summary>
    /// 四探针分离预检结果：Ping / TCP 135 / WMI 连接 / WMI 查询权限 各自独立判定。
    /// 用于批量预检时精确定位失败环节（离线？防火墙拦 135？凭据拒？权限不足？）。
    /// </summary>
    public class HostProbeResult
    {
        public string Host { get; set; } = string.Empty;
        public bool PingOk { get; set; }
        public int? PingMs { get; set; }
        public bool Tcp135Ok { get; set; }
        public bool WmiOk { get; set; }
        public bool PermissionOk { get; set; }

        /// <summary>失败原因汇总（成功为空；多环节失败时用“；”连接，供日志/详情展示）</summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>四探针全部通过才视为正常</summary>
        public bool IsHealthy => PingOk && Tcp135Ok && WmiOk && PermissionOk;
    }
}
```

## File: ITAssetManager/Services (服务层)/AssetDiscoveryService.cs
```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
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
        /// 解析 Windows 登录格式的账号：支持「域\账号」(BELF\feng.huang)、「账号@域」(feng.huang@BELF)、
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
        /// 快速测试单台机器的 WMI 连通性与凭据（只建连，不采集数据，用于“测试连接”/“批量预检”）
        /// </summary>
        public static MachineDiscoveryResult TestConnection(string host, DiscoveryCredentials credentials)
        {
            MachineDiscoveryResult result = new MachineDiscoveryResult { Host = host };

            try
            {
                ConnectionOptions options = BuildConnectionOptions(credentials);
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
        /// 带超时的异步连通性预检（只建连，速度快；批量预检用）
        /// </summary>
        public static async Task<MachineDiscoveryResult> TestConnectionWithTimeoutAsync(
            string host, DiscoveryCredentials credentials, CancellationToken cancellationToken = default)
        {
            using (CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(8));

                Task<MachineDiscoveryResult> work = Task.Run(() => TestConnection(host, credentials));

                try
                {
                    Task completed = await Task.WhenAny(work, Task.Delay(Timeout.Infinite, timeoutCts.Token));

                    if (completed != work)
                    {
                        return new MachineDiscoveryResult
                        {
                            Host = host,
                            Success = false,
                            ErrorMessage = cancellationToken.IsCancellationRequested ? "已取消" :
                                "预检超时（目标机不可达或 WMI 端口未开放）"
                        };
                    }

                    return await work;
                }
                catch (OperationCanceledException)
                {
                    return new MachineDiscoveryResult { Host = host, Success = false, ErrorMessage = "已取消" };
                }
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
                    System.Net.IPAddress? ip = System.Net.IPAddress.TryParse(host, out System.Net.IPAddress? parsed)
                        ? parsed
                        : (await System.Net.Dns.GetHostAddressesAsync(host).ConfigureAwait(false)).FirstOrDefault();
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

                // 2) TCP 135（WMI 远程端点；同步探测放入线程池）
                try
                {
                    result.Tcp135Ok = await Task.Run(() => ProbeTcpPort(host, 135), timeoutCts.Token).ConfigureAwait(false);
                    if (!result.Tcp135Ok) issues.Add("135 端口不通（防火墙拦截或未放行 WMI）");
                }
                catch (OperationCanceledException) { issues.Add("预检超时"); }
                catch { issues.Add("135 端口探测失败"); }

                // 3) WMI 连接
                MachineDiscoveryResult conn = await Task.Run(() => TestConnection(host, credentials), timeoutCts.Token).ConfigureAwait(false);
                result.WmiOk = conn.Success;
                if (!result.WmiOk) issues.Add("WMI 连接失败：" + conn.ErrorMessage);

                // 4) WMI 查询权限（连接成功但查询被拒 = 权限不足，与 RPC 不可达/离线区分开）
                if (result.WmiOk)
                {
                    try
                    {
                        result.PermissionOk = await Task.Run(() =>
                        {
                            ConnectionOptions options = BuildConnectionOptions(credentials);
                            ManagementScope scope = new ManagementScope(BuildScopePath(host), options);
                            scope.Connect();
                            _ = QueryScalar(scope, "Win32_BIOS", "SerialNumber");
                            return true;
                        }, timeoutCts.Token).ConfigureAwait(false);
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
        private static ManagementScope BuildScope(string host, string wmiNamespace, ConnectionOptions options, bool local)
        {
            return local
                ? new ManagementScope(wmiNamespace, options)
                : new ManagementScope(BuildScopePath(host, wmiNamespace), options);
        }

        /// <summary>
        /// 采集单台机器（阻塞；请用 <see cref="CollectWithTimeoutAsync"/> 在 UI 侧调用）。
        /// cancellationToken 用于在超时/取消时尽早中止后续查询（WMI 单个调用仍不可中断）。
        /// </summary>
        public static MachineDiscoveryResult Collect(string host, DiscoveryCredentials credentials,
            CancellationToken cancellationToken = default, CollectOptions? options = null)
        {
            MachineDiscoveryResult result = new MachineDiscoveryResult { Host = host };
            bool local = IsLocalHost(host);
            CollectOptions o = options ?? CollectOptions.FromMode(CollectModeStandard);

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                ConnectionOptions connOptions = BuildConnectionOptions(credentials);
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
                cancellationToken.ThrowIfCancellationRequested();
                result.Processor = QueryCpu(scope);
                result.RAM = FormatBytes(QuerySum(scope, "Win32_PhysicalMemory", "Capacity"));
                result.OS = BuildOsString(scope);
                result.DeviceType = DetectDeviceType(scope);

                // 网络（IP/MAC，过滤虚拟网卡）/ 硬盘接口 / 上次开机（全部模式必采，速度快）
                (List<string> ips, List<string> macs) = QueryNetwork(scope);
                result.IPAddress = string.Join("; ", ips);
                result.MacAddress = string.Join("; ", macs);
                result.DiskInterfaceType = QueryDiskInterfaceType(scope);
                result.LastBootTime = QueryLastBootTime(scope);
                cancellationToken.ThrowIfCancellationRequested();

                // —— 合规与变更比对字段（查询快，全部模式必采）——
                result.DiskSerials = QueryDiskSerials(scope);
                result.VideoController = QueryVideoController(scope);
                (result.HardDisk, result.DiskFreePercent) = BuildDiskString(scope);
                result.LastPatchDate = QueryLastPatchDate(scope);
                result.SangforClient = QuerySangforClient(scope);
                result.PatchStale = IsPatchStale(result.LastPatchDate);
                result.SecurityBaseline = BuildSecurityBaseline(result.LastPatchDate, result.PatchStale, result.SangforClient);
                cancellationToken.ThrowIfCancellationRequested();

                // 可选慢项按 CollectOptions 精确控制（快速/标准/完整由预设生成，自定义由用户勾选）
                if (o.Antivirus) result.Antivirus = QueryAntivirus(host, connOptions, local);
                if (o.Battery) result.BatteryHealth = QueryBattery(scope);
                if (o.Monitor) result.Monitor = QueryMonitor(scope);
                cancellationToken.ThrowIfCancellationRequested();

                // 软件清单是最慢的采集项（远程注册表逐项枚举），仅勾选时执行
                if (o.Software)
                {
                    result.Software = ReadInstalledSoftware(host, connOptions, local);
                }

                // 资产编号默认取主机名（入库前可在表格中修改）
                result.SwNo = string.IsNullOrWhiteSpace(result.HostName) ? host : result.HostName;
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
            using (CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeoutCts.CancelAfter(MachineTimeout);

                // 把超时令牌传进阻塞采集：超时后僵尸任务会在下一个查询边界尽早退出，减少线程占用
                Task<MachineDiscoveryResult> work = Task.Run(() => Collect(host, credentials, timeoutCts.Token, options));

                try
                {
                    Task completed = await Task.WhenAny(work, Task.Delay(Timeout.Infinite, timeoutCts.Token));

                    if (completed != work)
                    {
                        return new MachineDiscoveryResult
                        {
                            Host = host,
                            Success = false,
                            ErrorMessage = cancellationToken.IsCancellationRequested ? "已取消" :
                                "采集超时（超过 " + (int)MachineTimeout.TotalSeconds + " 秒）"
                        };
                    }

                    return await work;
                }
                catch (OperationCanceledException)
                {
                    return new MachineDiscoveryResult { Host = host, Success = false, ErrorMessage = "已取消" };
                }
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
                m.IndexOf("RPC server is unavailable", StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.Contains("RPC 服务器不可用") || m.Contains("RPC 服务器不可达"))
            {
                return FailureRpc;
            }
            if (m.Contains("0x80070005") || m.Contains("Access denied") || m.Contains("UnauthorizedAccess") ||
                m.Contains("权限不足") || m.Contains("拒绝访问"))
            {
                return FailureAccessDenied;
            }
            if (m.Contains("0x80070035") || m.Contains("离线") || m.Contains("未开放") ||
                m.Contains("不可达") || m.Contains("找不到网络路径") || m.Contains("network path"))
            {
                return FailureOffline;
            }
            if (m.Contains("超时") || m.Contains("timed out") || m.Contains("Timeout") ||
                m.Contains("0x80041064") || m.Contains("0x80041065"))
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
        /// 硬件变更判定（纯逻辑，可单元测试）：内存减少 / 硬盘序列号变更 / 显卡被拔除。
        /// 返回空列表=无硬件变更；否则每项为一条中文描述（供“🚨 硬件发生变更”明细）。
        /// 台账无历史值（首次采集建立基线）时不判变更，避免首采即误报。
        /// </summary>
        public static List<string> BuildHardwareDiff(string? oldRam, string? newRam,
            string? oldDiskSerials, string? newDiskSerials,
            string? oldVideo, string? newVideo)
        {
            List<string> changes = new List<string>();

            double? oldGb = ParseRamGb(oldRam), newGb = ParseRamGb(newRam);
            if (oldGb.HasValue && newGb.HasValue && newGb.Value < oldGb.Value - 0.05)
            {
                changes.Add("内存减少（" + oldRam + " → " + newRam + "）");
            }

            string oldDisk = NormalizeHardwareList(oldDiskSerials);
            string newDisk = NormalizeHardwareList(newDiskSerials);
            if (oldDisk.Length > 0 && newDisk.Length > 0 && !string.Equals(oldDisk, newDisk, StringComparison.Ordinal))
            {
                changes.Add("硬盘序列号变更（" + oldDisk + " → " + newDisk + "）");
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

        private static string QueryCpu(ManagementScope scope)
        {
            HashSet<string> unique = new HashSet<string>(QueryStringList(scope, "Win32_Processor", "Name"));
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

        /// <summary>硬盘：总容量 + 系统盘（C:）剩余空间与百分比，如 “512 GB（C: 剩余 120 GB / 512 GB（23%））”；同时返回剩余百分比供爆满预警</summary>
        private static (string Text, int? Percent) BuildDiskString(ManagementScope scope)
        {
            string total = FormatBytes(QuerySum(scope, "Win32_DiskDrive", "Size"));
            (string freeText, int? percent) = QuerySystemDriveInfo(scope);
            string text = string.IsNullOrEmpty(freeText) ? total : (total + "（" + freeText + "）");
            return (text, percent);
        }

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
                            if (!string.IsNullOrWhiteSpace(id) && id.StartsWith("C", StringComparison.OrdinalIgnoreCase) && free > 0)
                            {
                                int? percent = size > 0 ? (int)(free * 100.0 / size) : null;
                                string text = id + " 剩余 " + FormatBytes(free) + (size > 0 ? " / " + FormatBytes(size) : string.Empty) +
                                    (percent.HasValue ? "（" + percent.Value + "%）" : string.Empty);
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
        /// 深信服准入客户端检测：Win32_Service 中存在 Sangfor/深信服 相关服务即视为已安装。
        /// 返回 “已安装（服务名）” 或空串（未检测到）。WMI 服务查询快速，不触发注册表全量枚举。
        /// </summary>
        private static string QuerySangforClient(ManagementScope scope)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT Name, DisplayName FROM Win32_Service")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            string? name = obj["Name"]?.ToString() ?? string.Empty;
                            string? display = obj["DisplayName"]?.ToString() ?? string.Empty;
                            if (name.Contains("sangfor", StringComparison.OrdinalIgnoreCase) ||
                                display.Contains("sangfor", StringComparison.OrdinalIgnoreCase) ||
                                display.Contains("深信服", StringComparison.OrdinalIgnoreCase))
                            {
                                return "已安装（" + (string.IsNullOrWhiteSpace(display) ? name : display) + "）";
                            }
                        }
                    }
                }
            }
            catch { /* 检测失败视为未安装 */ }
            return string.Empty;
        }

        /// <summary>
        /// 网络采集：启用且非虚拟网卡的 IPv4 与 MAC（过滤 Docker/VMware/VPN 等，与局域网扫描同口径）。
        /// </summary>
        private static (List<string> Ips, List<string> Macs) QueryNetwork(ManagementScope scope)
        {
            List<string> ips = new List<string>();
            List<string> macs = new List<string>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT IPAddress, MACAddress, Description, IPEnabled FROM Win32_NetworkAdapterConfiguration")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            if (obj["IPEnabled"] is not bool enabled || !enabled) continue;
                            string? desc = obj["Description"]?.ToString();
                            if (LanScanner.IsVirtualDescription(desc)) continue;

                            if (obj["MACAddress"] is string mac && !string.IsNullOrWhiteSpace(mac) && !macs.Contains(mac))
                            {
                                macs.Add(mac);
                            }
                            if (obj["IPAddress"] is string[] arr)
                            {
                                foreach (string ip in arr)
                                {
                                    if (System.Net.IPAddress.TryParse(ip, out _) && !ips.Contains(ip))
                                    {
                                        ips.Add(ip);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { /* 网络信息缺失不影响 */ }
            return (ips, macs);
        }

        /// <summary>电池健康度：当前电量 + 健康度（FullChargeCapacity/DesignCapacity）；台式机/无电池返回空</summary>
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
        private static string DetectDeviceType(ManagementScope scope)
        {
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
                                foreach (ushort t in types)
                                {
                                    switch (t)
                                    {
                                        case 8: case 9: case 10: case 14: case 30: case 31: case 32:
                                            return AssetDeviceTypes.Laptop;
                                        case 17: case 23: case 28:
                                            return AssetDeviceTypes.Server;
                                        default:
                                            return AssetDeviceTypes.Desktop;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { /* 默认台式电脑 */ }
            return AssetDeviceTypes.Desktop;
        }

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

        private static List<SoftwareInfo> ReadInstalledSoftware(string host, ConnectionOptions options, bool local)
        {
            List<SoftwareInfo> list = new List<SoftwareInfo>();

            try
            {
                if (local)
                {
                    // 本机直接读本地注册表（不走远程 RPC）
                    AddFromUninstallKey(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", list);
                    AddFromUninstallKey(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", list);
                }
                else
                {
                    // 首选远程注册表（快、不触发 Win32_Product 重配置）
                    using (RegistryKey remote = RegistryKey.OpenRemoteBaseKey(RegistryHive.LocalMachine, host))
                    {
                        AddFromUninstallKey(remote, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", list);
                        AddFromUninstallKey(remote, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", list);
                    }
                }
            }
            catch
            {
                // 注册表不可达（端口 445 / 权限）时回退 WMI
                list = ReadSoftwareViaWmi(host, options, local);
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
                    continue; // 跳过 Windows 更新补丁
                }
                if (seen.Add(s.DisplayName + "|" + s.DisplayVersion))
                {
                    deduped.Add(s);
                }
            }
            return deduped;
        }

        private static void AddFromUninstallKey(RegistryKey baseKey, string path, List<SoftwareInfo> list)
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

                            list.Add(new SoftwareInfo
                            {
                                DisplayName = display.ToString() ?? string.Empty,
                                DisplayVersion = sub.GetValue("DisplayVersion")?.ToString() ?? string.Empty,
                                Publisher = sub.GetValue("Publisher")?.ToString() ?? string.Empty
                            });
                        }
                    }
                    catch { /* 单项读取失败忽略 */ }
                }
            }
        }

        private static List<SoftwareInfo> ReadSoftwareViaWmi(string host, ConnectionOptions options, bool local)
        {
            List<SoftwareInfo> list = new List<SoftwareInfo>();
            try
            {
                ManagementScope scope = BuildScope(host, @"root\cimv2", options, local);
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope, new ObjectQuery("SELECT DisplayName, DisplayVersion, Publisher FROM Win32Reg_AddRemovePrograms")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            list.Add(new SoftwareInfo
                            {
                                DisplayName = obj["DisplayName"]?.ToString() ?? string.Empty,
                                DisplayVersion = obj["DisplayVersion"]?.ToString() ?? string.Empty,
                                Publisher = obj["Publisher"]?.ToString() ?? string.Empty
                            });
                        }
                    }
                }
            }
            catch { /* 不可用时返回空列表 */ }
            return list;
        }

        private static string FormatBytes(ulong bytes)
        {
            if (bytes == 0) return string.Empty;
            double gb = bytes / 1024.0 / 1024.0 / 1024.0;
            if (gb >= 1024) return (gb / 1024.0).ToString("0.00") + " TB";
            return gb.ToString("0") + " GB";
        }

        private static string StripDomain(string? user)
        {
            if (string.IsNullOrWhiteSpace(user)) return string.Empty;
            int idx = user.IndexOf('\\');
            return idx >= 0 ? user.Substring(idx + 1) : user;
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
                using System.Net.Sockets.TcpClient client = new System.Net.Sockets.TcpClient();
                System.Threading.Tasks.Task connect = client.ConnectAsync(host, port);
                return connect.Wait(TimeSpan.FromMilliseconds(timeoutMs)) && client.Connected;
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

            if (ex is UnauthorizedAccessException || msg.Contains("0x80070005") || msg.Contains("Access denied"))
            {
                if (localAccount)
                {
                    return "权限不足：本地(非域)账号远程访问受 UAC 限制。请在目标机注册表设置 " +
                        "HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\System\\" +
                        "LocalAccountTokenFilterPolicy = 1（DWORD）后重启目标机，或改用域账号 / 目标机内置 Administrator。";
                }
                return "权限不足（当前账号需对目标机有管理员权限）";
            }
            if (msg.Contains("0x800706BA") || msg.Contains("0x800706BE"))
                return "目标机离线或未开放 WMI（需开放 135/445 端口，建议域内 GPO 放开）";
            if (msg.Contains("0x80070035"))
                return "找不到网络路径（目标机不可达）";
            if (msg.Contains("0x8004100E"))
                return "命名空间无效（目标机非 Windows 系统）";

            return msg;
        }
    }
}
```

## File: ITAssetManager/Services (服务层)/NetworkDiagnosticsService.cs
```csharp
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

            // 1) Ping（LanScanner 唯一实现，返回延迟）
            (bool alive, int? pingMs) = await LanScanner.PingOnceAsync(ParseHost(host), cancellationToken).ConfigureAwait(false);
            result.Online = alive;
            result.PingMs = pingMs;

            // 2) DNS 正向解析（带超时；离线时也尝试，不阻塞主结果）
            result.DnsOk = await ResolveDnsAsync(host, cancellationToken).ConfigureAwait(false);

            // 3) TCP 端口（短超时阻塞探测，逐端口）
            if (ports != null)
            {
                foreach (int port in ports.Distinct())
                {
                    result.Ports.Add(new PortProbeResult
                    {
                        Port = port,
                        Open = AssetDiscoveryService.ProbeTcpPort(host, port)
                    });
                }
            }

            return result;
        }

        /// <summary>DNS 正向解析（3s 超时；超时/取消/解析失败均视为失败）</summary>
        public static async Task<bool> ResolveDnsAsync(string host, CancellationToken cancellationToken = default)
        {
            try
            {
                IPHostEntry entry = await Dns.GetHostEntryAsync(host)
                    .WaitAsync(DnsTimeout, cancellationToken)
                    .ConfigureAwait(false);
                return entry.AddressList != null && entry.AddressList.Length > 0;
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
        /// 状态分类（纯逻辑，可单测）：Ping 不通 → 离线；通且全部探测端口开放（或未探测端口）→ 在线；
        /// 通但存在关闭端口 → 异常（在线但检测项不达标）。
        /// </summary>
        public static string ClassifyStatus(bool online, IReadOnlyList<PortProbeResult> ports)
        {
            if (!online) return NetStatus.Offline;
            if (ports != null && ports.Count > 0 && ports.Any(p => !p.Open)) return NetStatus.Abnormal;
            return NetStatus.Online;
        }

        /// <summary>端口摘要文本（如 “22:开放;80:关闭;443:开放”），供 Network_Check_Logs.Tcp_Ports 落库</summary>
        public static string FormatPorts(IReadOnlyList<PortProbeResult> ports)
        {
            if (ports == null || ports.Count == 0) return string.Empty;
            return string.Join(";", ports.Select(p => $"{p.Port}:{(p.Open ? "开放" : "关闭")}"));
        }

        /// <summary>从可能含分号的 IP 字段中取第一个有效地址（网络设备管理 IP；多 IP 分号拼接时取首个）</summary>
        public static string FirstIp(string? ipField)
        {
            if (string.IsNullOrWhiteSpace(ipField)) return string.Empty;
            foreach (string part in ipField.Split(';'))
            {
                string ip = part.Trim();
                if (IPAddress.TryParse(ip, out _)) return ip;
            }
            return string.Empty;
        }

        private static IPAddress ParseHost(string host)
        {
            if (IPAddress.TryParse(host, out IPAddress? addr)) return addr;
            // 主机名回退到回环地址（Ping 会失败，DNS 探测仍会尝试解析）
            return IPAddress.Loopback;
        }
    }
}
```

## File: ITAssetManager/Utils (工具层)/DiscoverySettings.cs
```csharp
using System;
using System.IO;
using System.Text.Json;

namespace ITAssetManager
{
    /// <summary>
    /// 资产收集窗体设置（厂区与凭据选择记忆；出于安全，密码不持久化）
    /// </summary>
    public class DiscoverySettings
    {
        public string Site { get; set; } = string.Empty;
        public bool UseCurrentUser { get; set; } = true;
        public string Domain { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;

        /// <summary>
        /// 自定义扫描网段（CIDR，逗号分隔；用于跨 VLAN 扫描，如 “10.190.48.0/24,10.190.49.0/24”）
        /// </summary>
        public string ExtraSubnets { get; set; } = string.Empty;

        /// <summary>采集模式：快速/标准/完整/自定义（见 AssetDiscoveryService.CollectMode*）</summary>
        public string CollectMode { get; set; } = AssetDiscoveryService.CollectModeStandard;

        /// <summary>并发采集数（1~32，默认 4）</summary>
        public int Concurrency { get; set; } = 4;

        // —— P3-1 自定义采集项（仅“自定义”模式生效）——
        public bool CustomSoftware { get; set; }
        public bool CustomAntivirus { get; set; }
        public bool CustomMonitor { get; set; }
        public bool CustomBattery { get; set; }

        /// <summary>定时巡检周期（分钟：30/60/180/360/720/1440，默认 60；是否启用不持久化，每次启动需手动开启）</summary>
        public int PatrolIntervalMinutes { get; set; } = 60;

        /// <summary>ARP 补充是否跳过缓存残留状态（Stale/Unreachable/Incomplete），默认开启减少幽灵主机</summary>
        public bool ArpOnlineOnly { get; set; } = true;

        /// <summary>凭据模板（域管凭据 / LAPS 本地管理员 / 访客网段 等场景预设，选择即自动填充采集账号）</summary>
        public List<CredentialTemplate> CredentialTemplates { get; set; } = new List<CredentialTemplate>();

        // —— 窗口几何（资产收集窗口位置与大小，下次打开自动还原）——
        public double? WindowLeft { get; set; }
        public double? WindowTop { get; set; }
        public double? WindowWidth { get; set; }
        public double? WindowHeight { get; set; }
    }

    /// <summary>
    /// 凭据配置模板：把常用的 域管/本地管理员/访客 账号组合保存下来，
    /// 采集时从下拉选择即自动填充域/账号/密码，避免每次手动输入。
    /// 密码随设置 JSON 明文保存（与旧版台账明文密码同一约定，仅本机可读）。
    /// </summary>
    public class CredentialTemplate
    {
        public string Name { get; set; } = string.Empty;
        public string Domain { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    /// <summary>
    /// 设置读写：持久化到 %LOCALAPPDATA%\ITAssetManager\discoverysettings.json
    /// </summary>
    public static class DiscoverySettingsStore
    {
        private static readonly string SettingsDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ITAssetManager");

        private static readonly string SettingsPath = Path.Combine(SettingsDir, "discoverysettings.json");

        /// <summary>采集报告自动落盘目录（%LOCALAPPDATA%\ITAssetManager\reports）</summary>
        public static readonly string ReportsDirectory = Path.Combine(SettingsDir, "reports");

        public static DiscoverySettings Load()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return new DiscoverySettings();

                string json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<DiscoverySettings>(json) ?? new DiscoverySettings();
            }
            catch
            {
                return new DiscoverySettings();
            }
        }

        public static void Save(DiscoverySettings settings)
        {
            try
            {
                if (!Directory.Exists(SettingsDir))
                {
                    Directory.CreateDirectory(SettingsDir);
                }

                string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsPath, json);
            }
            catch
            {
                // 保存失败不影响主流程
            }
        }
    }
}
```

## File: ITAssetManager/Utils (工具层)/DiscoveryStats.cs
```csharp
using System;
using System.Collections.Generic;
using System.Linq;

namespace ITAssetManager
{
    /// <summary>
    /// 采集结果统计（纯逻辑，可单元测试）：从本次采集的内存结果中按
    /// 硬盘类型 / 显示器品牌 / 设备类型 / 操作系统家族 / 电池健康 分组计数，
    /// 供 WinForms / WPF 的统计图表共用，保证两版口径一致。
    /// </summary>
    public static class DiscoveryStats
    {
        /// <summary>统计分组条目：名称 + 数量（按数量降序、名称升序排序）</summary>
        public class Entry
        {
            public string Label { get; set; } = string.Empty;
            public int Count { get; set; }
        }

        public static List<Entry> ByDiskType(IEnumerable<MachineDiscoveryResult>? results)
        {
            // 一台机器可能多块盘（"SATA SSD; NVMe"），按类型拆分统计
            return CountBy(results, r => SplitValues(r.DiskInterfaceType));
        }

        public static List<Entry> ByMonitorBrand(IEnumerable<MachineDiscoveryResult>? results)
        {
            // 显示器品牌 = 型号第一个词（"DELL U2419H" → "DELL"）；无型号项忽略
            return CountBy(results, r =>
                SplitValues(r.Monitor)
                    .Select(m => m.Split(new[] { ' ', '　' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault())
                    .Where(b => !string.IsNullOrWhiteSpace(b)));
        }

        public static List<Entry> ByDeviceType(IEnumerable<MachineDiscoveryResult>? results)
        {
            return CountBy(results, r => SplitValues(r.DeviceType));
        }

        public static List<Entry> ByOsFamily(IEnumerable<MachineDiscoveryResult>? results)
        {
            return CountBy(results, r => new[] { OsFamily(r.OS) });
        }

        public static List<Entry> ByBatteryHealth(IEnumerable<MachineDiscoveryResult>? results)
        {
            return CountBy(results, r => new[] { BatteryBucket(r.BatteryHealth) });
        }

        /// <summary>
        /// 失败原因分布：按 RPC不可达/离线/权限不足/超时/其他 五类统计失败主机数量。
        /// 只统计失败结果；成功主机不参与。零数量类别不输出。
        /// </summary>
        public static List<Entry> ByFailureCategory(IEnumerable<MachineDiscoveryResult>? results)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            if (results != null)
            {
                foreach (MachineDiscoveryResult r in results)
                {
                    if (r.Success) continue;
                    string category = AssetDiscoveryService.ClassifyFailure(r.ErrorMessage);
                    counts[category] = counts.TryGetValue(category, out int c) ? c + 1 : 1;
                }
            }

            return counts
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new Entry { Label = kv.Key, Count = kv.Value })
                .ToList();
        }

        /// <summary>操作系统家族归类：Windows 11 / Windows 10 / Windows Server / 其他</summary>
        public static string OsFamily(string? os)
        {
            string s = os ?? string.Empty;
            if (s.Contains("Windows 11", StringComparison.OrdinalIgnoreCase)) return "Windows 11";
            if (s.Contains("Windows 10", StringComparison.OrdinalIgnoreCase)) return "Windows 10";
            if (s.Contains("Windows 7", StringComparison.OrdinalIgnoreCase)) return "Windows 7";
            if (s.Contains("Server", StringComparison.OrdinalIgnoreCase)) return "Windows Server";
            if (s.Contains("Windows", StringComparison.OrdinalIgnoreCase)) return "其他 Windows";
            return string.IsNullOrWhiteSpace(s) ? "未知" : "其他系统";
        }

        /// <summary>电池健康分段：≥90 良好 / 80-89 一般 / &lt;80 建议更换 / 无电池或信息不全</summary>
        public static string BatteryBucket(string? battery)
        {
            if (string.IsNullOrWhiteSpace(battery)) return "无电池/未知";

            int idx = battery.IndexOf("健康度", StringComparison.Ordinal);
            if (idx >= 0)
            {
                string rest = battery.Substring(idx + 3).TrimStart();
                string numStr = new string(rest.TakeWhile(char.IsDigit).ToArray());
                if (int.TryParse(numStr, out int health))
                {
                    if (health >= 90) return "健康度≥90%（良好）";
                    if (health >= 80) return "健康度80-89%（一般）";
                    return "健康度<80%（建议更换）";
                }
            }
            return "有电池（信息不全）";
        }

        // ───────────────────────── 内部辅助 ─────────────────────────

        /// <summary>分号分隔的值拆分为条目（"A; B" → ["A","B"]），空值忽略</summary>
        private static IEnumerable<string> SplitValues(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) yield break;
            foreach (string part in value.Split(new[] { ';', '；' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = part.Trim();
                if (t.Length > 0) yield return t;
            }
        }

        private static List<Entry> CountBy(
            IEnumerable<MachineDiscoveryResult>? results,
            Func<MachineDiscoveryResult, IEnumerable<string>> extractor)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (results != null)
            {
                foreach (MachineDiscoveryResult r in results)
                {
                    if (!r.Success) continue; // 只统计采集成功的主机
                    foreach (string value in extractor(r))
                    {
                        string label = value.Trim();
                        if (label.Length == 0) continue;
                        counts[label] = counts.TryGetValue(label, out int c) ? c + 1 : 1;
                    }
                }
            }

            return counts
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new Entry { Label = kv.Key, Count = kv.Value })
                .ToList();
        }
    }
}
```

## File: ITAssetManager/Utils (工具层)/NetworkKpiCalculator.cs
```csharp
using System;

namespace ITAssetManager
{
    /// <summary>
    /// 网络设备 KPI 纯逻辑计算（在线率格式化 / 未知数推导），供 UI 与单元测试共用，不依赖数据库。
    ///
    /// 【空集语义契约】本类所有入参都是聚合后的非负整数，不会出现 NULL：
    /// 数据源 AssetRepository.GetNetworkDeviceKpiAsync 的 SQL 已用 ISNULL(SUM(...), 0) 兜底——
    /// 库里没有网络设备（WHERE 匹配 0 行）时，SQL Server 的 SUM 返回 NULL 而非 0（COUNT 才恒为 0），
    /// 不 ISNULL 会导致 UI 侧 Convert.ToInt32(row["Online"]) 抛
    /// “Object cannot be cast from DBNull to other types.”（历史线上事故，勿回退）。
    /// 修改该 SQL 或新增 KPI 聚合时，必须保持 ISNULL/COALESCE 兜底，并同步本类与 NetworkKpiTests。
    /// </summary>
    public static class NetworkKpiCalculator
    {
        /// <summary>
        /// 在线率 = 在线 / 总数，格式 “90.5%”（保留 1 位小数）。
        /// 总数 ≤ 0 时返回占位符 “—”（还没有设备时不显示误导性的 0%）。
        /// </summary>
        public static string FormatOnlineRate(int online, int total)
        {
            if (total <= 0) return "—";
            return (online * 100.0 / total).ToString("0.0") + "%";
        }

        /// <summary>
        /// 未知数 = 总数 − 已分类数（在线/离线/异常/维护中）。
        /// “未知”包含从未检测（Net_Status 为 NULL）的设备；结果不会小于 0。
        /// </summary>
        public static int UnknownCount(int total, int online, int offline, int abnormal, int maintenance)
            => Math.Max(0, total - online - offline - abnormal - maintenance);
    }
}
```

## File: ITAssetManager.Wpf/AdDirectoryService.cs
```csharp
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.DirectoryServices;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// AD 域（LDAP）反查服务：在资产采集结果上补充登录用户的真实姓名/工号/联系方式、
    /// 以及计算机对象的 OU 路径与厂区/部门映射、域活跃状态。
    /// 设计要点：
    ///   1. 全部为 async/await，UI 线程不被阻塞（DHCP/手动触发时尤其重要；
    ///      采集流程中本服务在后台采集线程调用，同样不阻塞 UI）。
    ///   2. 对同一用户/计算机的 LDAP 查询使用「按 key 去重的在途 Task 缓存」，
    ///      同一用户登录多台机器时只查一次域控，避免高并发 LDAP 请求风暴。
    ///   3. 任何 AD 异常都被吞掉并回退为“本地账户/未加域”，绝不中断采集主流程。
    /// </summary>
    public static class AdDirectoryService
    {
        // —— 在途任务缓存：相同 key 返回同一 Task，并发下只发起一次实际 LDAP 查询 ——
        private static readonly ConcurrentDictionary<string, Task<AdUserEntry?>> UserCache = new();
        private static readonly ConcurrentDictionary<string, Task<AdComputerEntry?>> ComputerCache = new();

        /// <summary>
        /// 对单台采集结果做 AD 增强。失败时仅设置域状态兜底，不抛异常。
        /// </summary>
        public static async Task EnrichAsync(MachineDiscoveryResult result)
        {
            if (result == null) return;
            try
            {
                string raw = result.RawLogonAccount ?? string.Empty;
                if (string.IsNullOrWhiteSpace(raw))
                {
                    result.AdDomainStatus = "本地账户";
                    return;
                }

                (string domain, string user) = AssetDiscoveryService.SplitAccount(raw);
                if (string.IsNullOrWhiteSpace(user))
                {
                    result.AdDomainStatus = "本地账户";
                    return;
                }

                // 本地账户兜底：域前缀等于本机名（如 COMPUTER\Administrator）视为本地账号，跳过 LDAP
                if (!string.IsNullOrWhiteSpace(domain)
                    && string.Equals(domain, result.HostName, StringComparison.OrdinalIgnoreCase))
                {
                    result.AdDomainStatus = "本地账户";
                    return;
                }

                // —— 反查登录用户 ——
                AdUserEntry? userEntry = await GetUserEntryAsync(user);
                if (userEntry != null)
                {
                    result.AdEnriched = true;
                    result.AdDisplayName = userEntry.DisplayName;
                    result.AdSamAccountName = user;
                    result.AdDepartment = userEntry.Department;
                    result.AdEmail = userEntry.Mail;
                    result.AdPhone = userEntry.Phone;
                }

                // —— 反查计算机对象 OU（厂区/部门/最后活跃时间）——
                AdComputerEntry? comp = await GetComputerEntryAsync(result.HostName);
                if (comp != null)
                {
                    result.AdOuPath = comp.OuPath;
                    result.AdSite = comp.Site;
                    if (string.IsNullOrEmpty(result.AdDepartment)) result.AdDepartment = comp.Department;

                    if (comp.LastLogon.HasValue)
                    {
                        result.AdLastLogonText = comp.LastLogon.Value.ToString("yyyy-MM-dd");
                        int days = (int)(DateTime.Now - comp.LastLogon.Value).TotalDays;
                        result.AdDomainStatus = days > 30 ? "30天未登录" : "在线";
                    }
                    else if (!result.AdEnriched)
                    {
                        result.AdDomainStatus = "未加域";
                    }
                }
                else if (!result.AdEnriched)
                {
                    result.AdDomainStatus = "未加域";
                }

                if (string.IsNullOrEmpty(result.AdDomainStatus))
                    result.AdDomainStatus = result.AdEnriched ? "在线" : "未加域";
            }
            catch
            {
                // 绝不因 AD 查询异常中断采集
                if (string.IsNullOrEmpty(result.AdDomainStatus))
                    result.AdDomainStatus = "未加域";
            }
        }

        // ==================== 缓存查询（去重） ====================

        private static Task<AdUserEntry?> GetUserEntryAsync(string sam)
            => UserCache.GetOrAdd(sam.ToLowerInvariant(), k => Task.Run(() => QueryUser(k)));

        private static Task<AdComputerEntry?> GetComputerEntryAsync(string host)
            => ComputerCache.GetOrAdd((host ?? string.Empty).ToLowerInvariant(), k => Task.Run(() => QueryComputer(k)));

        // ==================== 底层 LDAP ====================

        private static string? GetDomainDn()
        {
            try
            {
                using var rootDse = new DirectoryEntry("LDAP://RootDSE");
                object? nc = rootDse.Properties["defaultNamingContext"].Value;
                return nc?.ToString();
            }
            catch
            {
                return null;
            }
        }

        private static AdUserEntry? QueryUser(string sam)
        {
            try
            {
                string? domainDn = GetDomainDn();
                if (domainDn == null) return null;

                using var root = new DirectoryEntry("LDAP://" + domainDn);
                using var searcher = new DirectorySearcher(root)
                {
                    Filter = "(&(objectClass=user)(sAMAccountName=" + EscapeLdap(sam) + "))",
                    PageSize = 1000,
                    SizeLimit = 2
                };
                searcher.PropertiesToLoad.AddRange(new[]
                {
                    "displayName", "department", "telephoneNumber", "mobile", "mail", "distinguishedName"
                });

                SearchResult? sr = searcher.FindOne();
                if (sr == null) return null;

                return new AdUserEntry
                {
                    DisplayName = Prop(sr, "displayName"),
                    Department = Prop(sr, "department"),
                    Mail = Prop(sr, "mail"),
                    Phone = string.IsNullOrWhiteSpace(Prop(sr, "telephoneNumber"))
                        ? Prop(sr, "mobile")
                        : Prop(sr, "telephoneNumber")
                };
            }
            catch
            {
                return null;
            }
        }

        private static AdComputerEntry? QueryComputer(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return null;
            try
            {
                string? domainDn = GetDomainDn();
                if (domainDn == null) return null;

                using var root = new DirectoryEntry("LDAP://" + domainDn);
                using var searcher = new DirectorySearcher(root)
                {
                    // 计算机 sAMAccountName 以 $ 结尾
                    Filter = "(&(objectClass=computer)(sAMAccountName=" + EscapeLdap(host) + "$))",
                    PageSize = 1000,
                    SizeLimit = 2
                };
                searcher.PropertiesToLoad.AddRange(new[] { "distinguishedName", "lastLogonTimestamp" });

                SearchResult? sr = searcher.FindOne();
                if (sr == null) return null;

                string dn = Prop(sr, "distinguishedName");
                (string site, string dept, string ouPath) = ParseOu(dn);
                return new AdComputerEntry
                {
                    Site = site,
                    Department = dept,
                    OuPath = ouPath,
                    LastLogon = ParseLastLogon(sr.Properties["lastLogonTimestamp"]?.Count > 0 ? sr.Properties["lastLogonTimestamp"][0] : null)
                };
            }
            catch
            {
                return null;
            }
        }

        // ==================== 解析辅助 ====================

        /// <summary>
        /// 解析 distinguishedName 的 OU 链：DN 中 OU 顺序为「叶 -> 根」，
        /// 取末级 OU 为「部门」、父级 OU 为「厂区」（对应常见的 OU=部门,OU=厂区,DC=... 结构）。
        /// </summary>
        private static (string Site, string Department, string OuPath) ParseOu(string dn)
        {
            List<string> ouParts = new List<string>();
            foreach (Match m in Regex.Matches(dn ?? string.Empty, @"OU=([^,]+)", RegexOptions.IgnoreCase))
                ouParts.Add(m.Groups[1].Value.Trim());

            string dept = ouParts.Count > 0 ? ouParts[0] : string.Empty;
            string site = ouParts.Count > 1 ? ouParts[1] : string.Empty;
            return (site, dept, dn ?? string.Empty);
        }

        private static DateTime? ParseLastLogon(object? value)
        {
            if (value == null) return null;
            long ticks;
            try
            {
                // 常见情况：属性直接以 long 形式返回
                ticks = Convert.ToInt64(value);
            }
            catch
            {
                // ADSI 返回的是 IADsLargeInteger COM 对象（System.__ComObject），
                // 需用 HighPart / LowPart 拼成 64 位 FILETIME，否则 Convert.ToInt64 会抛 InvalidCastException
                try
                {
                    dynamic li = value;
                    int high = (int)li.HighPart;
                    int low = (int)li.LowPart;
                    ticks = (long)high << 32 | (uint)low;
                }
                catch
                {
                    return null;
                }
            }
            if (ticks <= 0) return null;
            try { return DateTime.FromFileTime(ticks); }
            catch { return null; }
        }

        private static string Prop(SearchResult sr, string name)
        {
            var col = sr.Properties[name];
            return col != null && col.Count > 0 ? (col[0]?.ToString() ?? string.Empty) : string.Empty;
        }

        /// <summary>LDAP 过滤值转义（防注入与特殊字符导致查询失败）</summary>
        private static string EscapeLdap(string value)
        {
            if (string.IsNullOrEmpty(value)) return value ?? string.Empty;
            return value
                .Replace("\\", "\\5c")
                .Replace("*", "\\2a")
                .Replace("(", "\\28")
                .Replace(")", "\\29")
                .Replace("&", "\\26")
                .Replace("/", "\\2f");
        }

        // ==================== 内部实体 ====================

        private sealed class AdUserEntry
        {
            public string DisplayName { get; set; } = string.Empty;
            public string Department { get; set; } = string.Empty;
            public string Mail { get; set; } = string.Empty;
            public string Phone { get; set; } = string.Empty;
        }

        private sealed class AdComputerEntry
        {
            public string Site { get; set; } = string.Empty;
            public string Department { get; set; } = string.Empty;
            public string OuPath { get; set; } = string.Empty;
            public DateTime? LastLogon { get; set; }
        }
    }
}
```

## File: ITAssetManager.Wpf/AdOuSyncWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.AdOuSyncWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:local="clr-namespace:ITAssetManager.Wpf"
        Title="从 AD 域同步（按 OU 勾选计算机）" Width="760" Height="640" MinWidth="560" MinHeight="460"
        WindowStartupLocation="CenterOwner"
        Background="{StaticResource WindowBgBrush}">
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />  <!-- 说明 + 连接状态 -->
            <RowDefinition Height="*" />     <!-- OU 树 -->
            <RowDefinition Height="Auto" />  <!-- 底部操作 -->
        </Grid.RowDefinitions>

        <Border Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="14" Padding="12,10" Margin="0,0,0,10">
            <Grid>
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="*" />
                    <ColumnDefinition Width="Auto" />
                </Grid.ColumnDefinitions>
                <StackPanel>
                    <TextBlock Text="AD 域组织架构（OU）树形勾选" FontSize="{StaticResource FontSizeBody}" FontWeight="SemiBold" />
                    <TextBlock Text="展开 OU 勾选计算机，点「填入主机列表」把选中主机合并到采集窗口，免去手动输入 IP 段。勾选 OU 会级联勾选其下全部计算机。"
                               FontSize="{StaticResource FontSizeSmall}" Foreground="{StaticResource MutedTextBrush}"
                               TextWrapping="Wrap" Margin="0,4,0,0" />
                    <TextBlock x:Name="lblDomain" FontSize="{StaticResource FontSizeSmall}"
                               Foreground="{StaticResource BrushTextLow}" Margin="0,4,0,0" Text="未连接" />
                </StackPanel>
                <Button x:Name="btnRefresh" Grid.Column="1" Style="{StaticResource SecondaryButton}"
                        Padding="10,6" VerticalAlignment="Top" Click="BtnRefresh_Click" Content="重新连接" />
            </Grid>
        </Border>

        <Border Grid.Row="1" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="14" Padding="8">
            <Grid>
                <TreeView x:Name="tvAd" BorderThickness="0" Background="Transparent"
                          VirtualizingStackPanel.IsVirtualizing="True"
                          ScrollViewer.HorizontalScrollBarVisibility="Auto"
                          ScrollViewer.VerticalScrollBarVisibility="Auto">
                    <TreeView.Resources>
                        <HierarchicalDataTemplate DataType="{x:Type local:AdOuNode}" ItemsSource="{Binding Children}">
                            <StackPanel Orientation="Horizontal" Margin="0,2">
                                <CheckBox IsChecked="{Binding IsChecked}" VerticalAlignment="Center"
                                          Click="OuCheck_Click" ToolTip="{Binding DistinguishedName}" />
                                <Path Data="{StaticResource IconFolder}" Style="{StaticResource IconPath}"
                                      Width="14" Height="14" Stroke="{StaticResource BrushSemanticWarning}" Margin="5,0,3,0" />
                                <TextBlock Text="{Binding Name}" VerticalAlignment="Center" FontSize="{StaticResource FontSizeSmall}" />
                                <TextBlock Text="{Binding ComputerCount, StringFormat=({0})}" VerticalAlignment="Center"
                                           FontSize="{StaticResource FontSizeTiny}" Foreground="{StaticResource BrushTextLow}" Margin="4,0,0,0" />
                            </StackPanel>
                        </HierarchicalDataTemplate>
                        <DataTemplate DataType="{x:Type local:AdComputerNode}">
                            <StackPanel Orientation="Horizontal" Margin="0,2">
                                <CheckBox IsChecked="{Binding IsChecked}" VerticalAlignment="Center"
                                          Click="ComputerCheck_Click" ToolTip="{Binding DnsHostName}" />
                                <Path Data="{StaticResource IconServer}" Style="{StaticResource IconPath}"
                                      Width="14" Height="14" Stroke="{StaticResource BrushPrimary}" Margin="5,0,3,0" />
                                <TextBlock Text="{Binding DisplayName}" VerticalAlignment="Center" FontSize="{StaticResource FontSizeSmall}" />
                            </StackPanel>
                        </DataTemplate>
                    </TreeView.Resources>
                </TreeView>
                <TextBlock x:Name="lblEmpty" Style="{StaticResource EmptyHint}" Text="正在连接域控制器，请稍候…"
                           Visibility="{Binding Items.Count, ElementName=tvAd, Converter={StaticResource CountToVis}}" />
            </Grid>
        </Border>

        <Grid Grid.Row="2" Margin="0,10,0,0">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="Auto" />
                <ColumnDefinition Width="Auto" />
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="Auto" />
            </Grid.ColumnDefinitions>
            <Button x:Name="btnSelectAll" Style="{StaticResource SecondaryButton}" Padding="10,6" Margin="0,0,8,0"
                    IsEnabled="False" Click="BtnSelectAll_Click" Content="全选" />
            <Button x:Name="btnClearAll" Style="{StaticResource SecondaryButton}" Padding="10,6" Margin="0,0,12,0"
                    IsEnabled="False" Click="BtnClearAll_Click" Content="清空" />
            <TextBlock x:Name="lblSelected" Grid.Column="2" VerticalAlignment="Center"
                       Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" Text="已选 0 台" />
            <Button Grid.Column="3" x:Name="btnOk" Style="{StaticResource PrimaryButton}" Padding="14,8"
                    IsEnabled="False" Click="BtnOk_Click" Content="填入主机列表" />
        </Grid>
    </Grid>
</Window>
```

## File: ITAssetManager.Wpf/AdOuSyncWindow.xaml.cs
```csharp
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.DirectoryServices;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace ITAssetManager.Wpf
{
    /// <summary>AD OU 树节点（含子 OU 与计算机，勾选级联）</summary>
    public class AdOuNode : INotifyPropertyChanged
    {
        public string Name { get; set; } = string.Empty;
        public string DistinguishedName { get; set; } = string.Empty;
        public List<object> Children { get; set; } = new List<object>();

        /// <summary>该 OU 及其子树下的计算机总数（展示用，加载时计算）</summary>
        public int ComputerCount { get; set; }

        private bool _isChecked;
        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked == value) return;
                _isChecked = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    /// <summary>AD 计算机叶子节点</summary>
    public class AdComputerNode : INotifyPropertyChanged
    {
        public string Name { get; set; } = string.Empty;
        public string DnsHostName { get; set; } = string.Empty;

        /// <summary>树中展示名：DNS 名优先（便于直接采集），无 DNS 时用计算机名</summary>
        public string DisplayName => string.IsNullOrWhiteSpace(DnsHostName) ? Name : DnsHostName;

        private bool _isChecked;
        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked == value) return;
                _isChecked = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    /// <summary>
    /// 从 AD 域同步：按厂区 OU（如 CNBYG、CNHKG）树形勾选计算机，免去手动输入 IP 段的繁琐。
    /// 通过 LDAP 读取当前域 OU 层级与各 OU 下计算机（objectCategory=computer），
    /// 勾选 OU 级联勾选其子树全部计算机；「填入主机列表」返回选中主机（DNS 名优先）。
    /// </summary>
    public partial class AdOuSyncWindow : Window
    {
        private List<AdOuNode> _rootNodes = new List<AdOuNode>();

        /// <summary>勾选中的主机列表（DNS 名优先，其次计算机名）；DialogResult=true 时有效</summary>
        public List<string> SelectedHosts { get; private set; } = new List<string>();

        public AdOuSyncWindow()
        {
            InitializeComponent();
            Loaded += async (_, _) => await LoadAdAsync();
        }

        private async Task LoadAdAsync()
        {
            tvAd.ItemsSource = null;
            _rootNodes = new List<AdOuNode>();
            lblDomain.Text = "正在连接域控制器…";
            btnRefresh.IsEnabled = false;
            btnOk.IsEnabled = false;
            btnSelectAll.IsEnabled = false;
            btnClearAll.IsEnabled = false;
            lblSelected.Text = "已选 0 台";

            try
            {
                string? error = null;
                string? domainName = null;
                List<AdOuNode> nodes = await Task.Run(() => LoadAdTree(out error, out domainName));
                if (nodes.Count == 0)
                {
                    lblDomain.Text = error ?? "未找到 OU 结构。";
                    MessageBox.Show(error ?? "未找到 OU 结构，请确认本机已加入域且能访问域控制器。",
                        "AD 同步", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                _rootNodes = nodes;
                tvAd.ItemsSource = _rootNodes;
                lblDomain.Text = "域：" + (domainName ?? "") + " ｜ OU 树已加载，可展开勾选";
                btnOk.IsEnabled = true;
                btnSelectAll.IsEnabled = true;
                btnClearAll.IsEnabled = true;
            }
            catch (Exception ex)
            {
                lblDomain.Text = "AD 连接失败：" + ex.Message;
                MessageBox.Show("AD 连接失败：" + ex.Message + "\n\n请确认本机已加入域、网络可达域控制器，且当前账号有域读取权限。",
                    "AD 同步", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnRefresh.IsEnabled = true;
            }
        }

        /// <summary>LDAP 读取当前域 OU 树与计算机（后台线程调用；out error 返回失败原因）</summary>
        private static List<AdOuNode> LoadAdTree(out string? error, out string? domainName)
        {
            error = null;
            domainName = null;
            try
            {
                // 1) 读域根（defaultNamingContext），兼容任何域名
                string rootDn;
                using (DirectoryEntry rootDse = new DirectoryEntry("LDAP://RootDSE"))
                {
                    object? nc = rootDse.Properties["defaultNamingContext"].Value;
                    if (nc == null)
                    {
                        error = "无法读取域根（defaultNamingContext）——本机可能未加入域或 DC 不可达。";
                        return new List<AdOuNode>();
                    }
                    rootDn = nc.ToString() ?? string.Empty;
                }
                domainName = rootDn;

                // 2) 从域根递归展开 OU 与计算机
                using (DirectoryEntry root = new DirectoryEntry("LDAP://" + rootDn))
                {
                    AdOuNode rootNode = new AdOuNode
                    {
                        Name = rootDn,
                        DistinguishedName = rootDn
                    };
                    LoadOuChildren(root, rootNode);
                    rootNode.ComputerCount = CountComputers(rootNode);
                    return new List<AdOuNode> { rootNode };
                }
            }
            catch (Exception ex)
            {
                error = "AD 连接失败：" + ex.Message;
                return new List<AdOuNode>();
            }
        }

        private static void LoadOuChildren(DirectoryEntry container, AdOuNode node)
        {
            // 子 OU（一层）——递归展开
            using (DirectorySearcher ouSearch = new DirectorySearcher(container)
            {
                Filter = "(objectClass=organizationalUnit)",
                SearchScope = SearchScope.OneLevel,
                PageSize = 1000,
                SizeLimit = 0
            })
            {
                ouSearch.PropertiesToLoad.Add("name");
                ouSearch.PropertiesToLoad.Add("distinguishedName");
                using (SearchResultCollection results = ouSearch.FindAll())
                {
                    foreach (SearchResult sr in results)
                    {
                        using (DirectoryEntry ouEntry = sr.GetDirectoryEntry())
                        {
                            AdOuNode child = new AdOuNode
                            {
                                Name = sr.Properties["name"]?.Count > 0 ? sr.Properties["name"][0]?.ToString() ?? string.Empty : ouEntry.Name,
                                DistinguishedName = sr.Properties["distinguishedName"]?.Count > 0
                                    ? sr.Properties["distinguishedName"][0]?.ToString() ?? string.Empty
                                    : ouEntry.Properties["distinguishedName"]?.Value?.ToString() ?? string.Empty
                            };
                            LoadOuChildren(ouEntry, child);
                            child.ComputerCount = CountComputers(child);
                            node.Children.Add(child);
                        }
                    }
                }
            }

            // 该 OU 直属计算机（objectCategory=computer）
            using (DirectorySearcher compSearch = new DirectorySearcher(container)
            {
                Filter = "(&(objectCategory=computer))",
                SearchScope = SearchScope.OneLevel,
                PageSize = 1000,
                SizeLimit = 0
            })
            {
                compSearch.PropertiesToLoad.Add("cn");
                compSearch.PropertiesToLoad.Add("dNSHostName");
                using (SearchResultCollection results = compSearch.FindAll())
                {
                    foreach (SearchResult sr in results)
                    {
                        string cn = sr.Properties["cn"]?.Count > 0 ? sr.Properties["cn"][0]?.ToString() ?? string.Empty : string.Empty;
                        string dns = sr.Properties["dNSHostName"]?.Count > 0 ? sr.Properties["dNSHostName"][0]?.ToString() ?? string.Empty : string.Empty;
                        if (string.IsNullOrWhiteSpace(cn) && string.IsNullOrWhiteSpace(dns)) continue;
                        node.Children.Add(new AdComputerNode { Name = cn, DnsHostName = dns });
                    }
                }
            }
        }

        private static int CountComputers(AdOuNode node)
        {
            int count = 0;
            foreach (object child in node.Children)
            {
                if (child is AdComputerNode) count++;
                else if (child is AdOuNode ou) count += ou.ComputerCount;
            }
            return count;
        }

        // ==================== 勾选级联 ====================

        private void OuCheck_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as CheckBox)?.DataContext is AdOuNode ou)
            {
                SetOuChecked(ou, ou.IsChecked);
            }
            UpdateSelectedCount();
        }

        private void ComputerCheck_Click(object sender, RoutedEventArgs e)
        {
            UpdateSelectedCount();
        }

        private static void SetOuChecked(AdOuNode ou, bool isChecked)
        {
            ou.IsChecked = isChecked;
            foreach (object child in ou.Children)
            {
                if (child is AdComputerNode computer) computer.IsChecked = isChecked;
                else if (child is AdOuNode childOu) SetOuChecked(childOu, isChecked);
            }
        }

        private void UpdateSelectedCount()
        {
            List<string> hosts = CollectChecked();
            lblSelected.Text = "已选 " + hosts.Count + " 台";
            btnOk.IsEnabled = hosts.Count > 0;
        }

        private List<string> CollectChecked()
        {
            List<string> hosts = new List<string>();
            foreach (AdOuNode root in _rootNodes)
            {
                CollectCheckedRecursive(root, hosts);
            }
            return hosts.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void CollectCheckedRecursive(AdOuNode node, List<string> hosts)
        {
            foreach (object child in node.Children)
            {
                if (child is AdComputerNode computer && computer.IsChecked)
                {
                    string host = string.IsNullOrWhiteSpace(computer.DnsHostName) ? computer.Name : computer.DnsHostName;
                    if (!string.IsNullOrWhiteSpace(host)) hosts.Add(host.Trim());
                }
                else if (child is AdOuNode childOu)
                {
                    CollectCheckedRecursive(childOu, hosts);
                }
            }
        }

        // ==================== 操作按钮 ====================

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e) => await LoadAdAsync();

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (AdOuNode root in _rootNodes) SetOuChecked(root, true);
            UpdateSelectedCount();
        }

        private void BtnClearAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (AdOuNode root in _rootNodes) SetOuChecked(root, false);
            UpdateSelectedCount();
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            SelectedHosts = CollectChecked();
            if (SelectedHosts.Count == 0)
            {
                MessageBox.Show("请先在左侧树中勾选至少一台计算机。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            DialogResult = true;
            Close();
        }
    }
}
```

## File: ITAssetManager.Wpf/AssetDiscoveryWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.AssetDiscoveryWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="资产自动收集" Width="1360" Height="820" MinWidth="1100"
        WindowStartupLocation="CenterOwner" Loaded="Window_Loaded"
        Background="{StaticResource WindowBgBrush}">
    <Window.Resources>
        <!-- 工具栏下拉菜单（Popup 容器） -->
        <Style x:Key="DropMenuPopup" TargetType="Popup">
            <Setter Property="AllowsTransparency" Value="True" />
            <Setter Property="Focusable" Value="False" />
            <Setter Property="Placement" Value="Bottom" />
            <Setter Property="VerticalOffset" Value="4" />
            <Setter Property="StaysOpen" Value="False" />
        </Style>
        <!-- 下拉菜单项：整宽左对齐，hover 高亮 -->
        <Style x:Key="DropMenuItem" TargetType="Button" BasedOn="{StaticResource ContextBarButton}">
            <Setter Property="HorizontalContentAlignment" Value="Left" />
            <Setter Property="Padding" Value="10,6" />
            <Setter Property="Margin" Value="2,1" />
            <Setter Property="FontSize" Value="{StaticResource FontSizeBody}" />
        </Style>
        <!-- 统计徽章（结果状态分布）：圆角胶囊 -->
        <Style x:Key="StatBadge" TargetType="Border">
            <Setter Property="CornerRadius" Value="999" />
            <Setter Property="Padding" Value="10,3" />
            <Setter Property="Margin" Value="0,0,6,0" />
            <Setter Property="VerticalAlignment" Value="Center" />
            <Setter Property="Background" Value="{StaticResource BrushSurfaceHover}" />
        </Style>
        <Style x:Key="StatBadgeText" TargetType="TextBlock">
            <Setter Property="FontSize" Value="{StaticResource FontSizeTiny}" />
            <Setter Property="Foreground" Value="{StaticResource BrushTextMedium}" />
            <Setter Property="VerticalAlignment" Value="Center" />
        </Style>
        <!-- 卡片标题 -->
        <Style x:Key="CardTitle" TargetType="TextBlock">
            <Setter Property="FontSize" Value="{StaticResource FontSizeMedium}" />
            <Setter Property="FontWeight" Value="Bold" />
            <Setter Property="Foreground" Value="{StaticResource TextBrush}" />
            <Setter Property="VerticalAlignment" Value="Center" />
        </Style>
        <Style x:Key="CardSubtitle" TargetType="TextBlock">
            <Setter Property="FontSize" Value="{StaticResource FontSizeTiny}" />
            <Setter Property="Foreground" Value="{StaticResource MutedTextBrush}" />
            <Setter Property="Margin" Value="0,2,0,0" />
        </Style>
        <!-- 表单标签：固定宽度、右对齐 -->
        <Style x:Key="FormLabel" TargetType="TextBlock">
            <Setter Property="Width" Value="78" />
            <Setter Property="TextAlignment" Value="Right" />
            <Setter Property="Margin" Value="0,0,8,0" />
            <Setter Property="VerticalAlignment" Value="Center" />
            <Setter Property="FontSize" Value="{StaticResource FontSizeSmall}" />
            <Setter Property="Foreground" Value="{StaticResource MutedTextBrush}" />
        </Style>
        <!-- 右上角「?」说明图标 -->
        <Style x:Key="HelpIcon" TargetType="TextBlock">
            <Setter Property="Width" Value="18" />
            <Setter Property="Height" Value="18" />
            <Setter Property="TextAlignment" Value="Center" />
            <Setter Property="Cursor" Value="Help" />
            <Setter Property="FontWeight" Value="Bold" />
            <Setter Property="Foreground" Value="{StaticResource BrushTextLow}" />
            <Setter Property="Background" Value="{StaticResource BrushSurfaceHover}" />
            <Setter Property="VerticalAlignment" Value="Center" />
        </Style>
        <!-- 工具栏竖向分隔 -->
        <Style x:Key="ToolSep" TargetType="Separator">
            <Setter Property="Width" Value="1" />
            <Setter Property="Height" Value="26" />
            <Setter Property="Margin" Value="6,0,10,0" />
            <Setter Property="Background" Value="{StaticResource BorderBrush}" />
        </Style>
    </Window.Resources>

    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />  <!-- 扫描目标（左）+ 凭据配置（右）双卡片 -->
            <RowDefinition Height="Auto" />  <!-- 操作工具栏（分组 + 下拉菜单 + 定时巡检） -->
            <RowDefinition Height="*" />     <!-- 结果表格 -->
            <RowDefinition Height="Auto" />  <!-- 状态栏：徽章 + 进度条 -->
            <RowDefinition Height="Auto" />  <!-- 日志（可折叠） -->
        </Grid.RowDefinitions>

        <!-- ==================== 顶部：双卡片 ==================== -->
        <Grid Grid.Row="0" Margin="0,0,0,10">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="2*" />
                <ColumnDefinition Width="3*" />
            </Grid.ColumnDefinitions>

            <!-- 左卡片【采集目标】 -->
            <Border Grid.Column="0" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                    BorderThickness="1" CornerRadius="10" Padding="12,10" Margin="0,0,8,0">
                <Grid>
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="*" />
                        <RowDefinition Height="Auto" />
                    </Grid.RowDefinitions>
                    <!-- 标题栏 -->
                    <Grid Grid.Row="0" Margin="0,0,0,8">
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="*" />
                            <ColumnDefinition Width="Auto" />
                        </Grid.ColumnDefinitions>
                        <StackPanel>
                            <TextBlock Style="{StaticResource CardTitle}" Text="目标主机 / IP" />
                            <TextBlock Style="{StaticResource CardSubtitle}" Text="支持单行输入，多台并发采集；本机已默认包含" />
                        </StackPanel>
                        <TextBlock Grid.Column="1" Style="{StaticResource HelpIcon}" Text="?">
                            <TextBlock.ToolTip>
                                <ToolTip>每行一个主机名或 IP，可同时采集多台。&#10;Ctrl+Enter 快捷开始采集。&#10;右侧「凭据与参数配置」可保存常用凭据模板；&#10;「更多 ▾ → 从 DHCP 租约导入」可批量拉取在线目标。</ToolTip>
                            </TextBlock.ToolTip>
                        </TextBlock>
                    </Grid>
                    <!-- 主体：多行输入 -->
                    <TextBox x:Name="txtHosts" Grid.Row="1" Height="150" AcceptsReturn="True"
                             TextWrapping="NoWrap" VerticalScrollBarVisibility="Auto"
                             FontSize="{StaticResource FontSizeSmall}" Padding="6,4"
                             BorderBrush="{StaticResource BorderBrush}" BorderThickness="1"
                             VerticalContentAlignment="Top"
                             KeyDown="TxtHosts_KeyDown" TextChanged="TxtHosts_TextChanged" />
                    <!-- 底部：快捷键提示 + 目标计数 -->
                    <Grid Grid.Row="2" Margin="0,6,0,0">
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="*" />
                            <ColumnDefinition Width="Auto" />
                        </Grid.ColumnDefinitions>
                        <TextBlock Text="Ctrl+Enter 开始采集" FontSize="{StaticResource FontSizeTiny}"
                                   Foreground="{StaticResource MutedTextBrush}" VerticalAlignment="Center" />
                        <TextBlock x:Name="lblHostCount" Grid.Column="1" Text="目标：0 台"
                                   FontSize="{StaticResource FontSizeTiny}"
                                   Foreground="{StaticResource MutedTextBrush}" VerticalAlignment="Center" />
                    </Grid>
                </Grid>
            </Border>

            <!-- 右卡片【凭据与参数配置】 -->
            <Border Grid.Column="1" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                    BorderThickness="1" CornerRadius="10" Padding="12,10" Margin="8,0,0,0">
                <Grid>
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="*" />
                    </Grid.RowDefinitions>
                    <!-- 标题栏 -->
                    <Grid Grid.Row="0" Margin="0,0,0,8">
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="*" />
                            <ColumnDefinition Width="Auto" />
                        </Grid.ColumnDefinitions>
                        <StackPanel>
                            <TextBlock Style="{StaticResource CardTitle}" Text="凭据与参数配置" />
                            <TextBlock Style="{StaticResource CardSubtitle}" Text="保存模板可一键复用账号组合；凭据类型决定本地/域采集权限" />
                        </StackPanel>
                        <TextBlock Grid.Column="1" Style="{StaticResource HelpIcon}" Text="?">
                            <TextBlock.ToolTip>
                                <ToolTip>凭据模板：保存常用账号组合（域管 / LAPS 本地管理员 / 访客网段）。&#10;厂区：资产归属厂区，用于入库分类。&#10;凭据类型：当前用户（用登录账号采集）/ 指定账号（域\账号）。&#10;扫描网段：跨 VLAN 的 CIDR，逗号分隔，留空仅扫本机网段。&#10;采集模式：快速 / 标准 / 完整 / 自定义；并发：同时采集主机数（1~32）。</ToolTip>
                            </TextBlock.ToolTip>
                        </TextBlock>
                    </Grid>
                    <!-- 表单体：标签固定宽右对齐，控件左对齐填充 -->
                    <Grid Grid.Row="1" Margin="0,2,0,0">
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="Auto" />  <!-- 标签 -->
                            <ColumnDefinition Width="*" />    <!-- 控件 -->
                        </Grid.ColumnDefinitions>
                        <Grid.RowDefinitions>
                            <RowDefinition Height="Auto" />
                            <RowDefinition Height="Auto" />
                            <RowDefinition Height="Auto" />
                            <RowDefinition Height="Auto" />
                            <RowDefinition Height="Auto" />
                        </Grid.RowDefinitions>

                        <!-- 行1：凭据模板 -->
                        <TextBlock Grid.Row="0" Grid.Column="0" Style="{StaticResource FormLabel}" Text="凭据模板" />
                        <Grid Grid.Row="0" Grid.Column="1" Margin="0,0,0,8">
                            <Grid.ColumnDefinitions>
                                <ColumnDefinition Width="*" />
                                <ColumnDefinition Width="Auto" />
                            </Grid.ColumnDefinitions>
                            <ComboBox x:Name="cmbCredTemplate" Grid.Column="0" Height="30"
                                      FontSize="{StaticResource FontSizeSmall}" Padding="6,3"
                                      SelectionChanged="CmbCredTemplate_SelectionChanged"
                                      ToolTip="保存常用账号组合（如 域管凭据 / LAPS 本地管理员 / 访客网段），选择后自动填充下方账号；先填好账号再点「存为模板」" />
                            <Button Grid.Column="1" Style="{StaticResource SecondaryButton}" Padding="10,5"
                                    Height="30" Margin="8,0,0,0" Click="BtnSaveTemplate_Click" Content="存为模板" />
                        </Grid>

                        <!-- 行2：厂区 + 凭据类型 -->
                        <TextBlock Grid.Row="1" Grid.Column="0" Style="{StaticResource FormLabel}" Text="厂区" />
                        <StackPanel Grid.Row="1" Grid.Column="1" Orientation="Horizontal" Margin="0,0,0,8">
                            <TextBox x:Name="txtSite" Width="90" Height="30" VerticalContentAlignment="Center"
                                     FontSize="{StaticResource FontSizeSmall}" Padding="6,3"
                                     BorderBrush="{StaticResource BorderBrush}" BorderThickness="1" />
                            <TextBlock Text="凭据类型" Margin="14,0,6,0" VerticalAlignment="Center"
                                       Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" />
                            <RadioButton x:Name="rbCurrentUser" Content="当前用户" FontSize="{StaticResource FontSizeSmall}"
                                         VerticalAlignment="Center" Checked="RbCurrentUser_CheckedChanged" />
                            <RadioButton x:Name="rbSpecified" Content="指定账号" FontSize="{StaticResource FontSizeSmall}"
                                         VerticalAlignment="Center" Margin="10,0,0,0"
                                         Checked="RbCurrentUser_CheckedChanged" />
                        </StackPanel>

                        <!-- 行3：域账号 + 密码 -->
                        <TextBlock Grid.Row="2" Grid.Column="0" Style="{StaticResource FormLabel}" Text="账号" />
                        <StackPanel Grid.Row="2" Grid.Column="1" Orientation="Horizontal" Margin="0,0,0,8">
                            <TextBox x:Name="txtAccount" Width="220" Height="30" VerticalContentAlignment="Center"
                                     FontSize="{StaticResource FontSizeSmall}" Padding="6,3" IsEnabled="False"
                                     BorderBrush="{StaticResource BorderBrush}" BorderThickness="1"
                                     ToolTip="Windows 登录格式：域\账号 或 账号@域（如 BELF\feng.huang）；不带域=本地账号" />
                            <PasswordBox x:Name="txtPassword" Width="120" Height="30" Margin="8,0,0,0"
                                         VerticalContentAlignment="Center" FontSize="{StaticResource FontSizeSmall}" Padding="6,3"
                                         IsEnabled="False" BorderBrush="{StaticResource BorderBrush}" BorderThickness="1"
                                         ToolTip="密码" />
                            <TextBlock Text="如 BELF\feng.huang" Margin="8,0,0,0" VerticalAlignment="Center"
                                       Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeTiny}" />
                        </StackPanel>

                        <!-- 行4：扫描网段 + 采集模式 + 并发数 -->
                        <TextBlock Grid.Row="3" Grid.Column="0" Style="{StaticResource FormLabel}" Text="扫描网段" />
                        <StackPanel Grid.Row="3" Grid.Column="1" Orientation="Horizontal" Margin="0,0,0,8">
                            <TextBox x:Name="txtExtraSubnets" Width="220" Height="30" VerticalContentAlignment="Center"
                                     FontSize="{StaticResource FontSizeTiny}" Padding="6,3"
                                     ToolTip="跨 VLAN 扫描网段（CIDR，逗号分隔）。留空则仅扫描本机网卡所在网段。"
                                     BorderBrush="{StaticResource BorderBrush}" BorderThickness="1" />
                            <TextBlock Text="模式" Margin="14,0,6,0" VerticalAlignment="Center"
                                       Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" />
                            <ComboBox x:Name="cmbMode" Width="80" Height="30" SelectedIndex="1"
                                      SelectionChanged="CmbMode_SelectionChanged"
                                      ToolTip="快速：核心硬件；标准：全部硬件（跳过软件清单）；完整：全部 + 软件清单（最慢）；自定义：按右侧勾选精确控制">
                                <ComboBoxItem Content="快速" />
                                <ComboBoxItem Content="标准" />
                                <ComboBoxItem Content="完整" />
                                <ComboBoxItem Content="自定义" />
                            </ComboBox>
                            <TextBlock Text="并发" Margin="14,0,6,0" VerticalAlignment="Center"
                                       Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" />
                            <ComboBox x:Name="cmbConcurrency" Width="64" Height="30" SelectedIndex="2"
                                      SelectionChanged="CmbConcurrency_SelectionChanged"
                                      ToolTip="同时采集的主机数（1~32）。局域网内建议 4~8，跨网段/低带宽适当调低">
                                <ComboBoxItem Content="1" />
                                <ComboBoxItem Content="2" />
                                <ComboBoxItem Content="4" />
                                <ComboBoxItem Content="8" />
                                <ComboBoxItem Content="16" />
                                <ComboBoxItem Content="24" />
                                <ComboBoxItem Content="32" />
                            </ComboBox>
                        </StackPanel>

                        <!-- 行5：自定义采集项 -->
                        <TextBlock Grid.Row="4" Grid.Column="0" x:Name="lblCustomItems" Style="{StaticResource FormLabel}"
                                   Text="自定义项" Visibility="Collapsed" />
                        <StackPanel Grid.Row="4" Grid.Column="1" Orientation="Horizontal" Margin="0,0,0,2">
                            <CheckBox x:Name="chkItemSoftware" Content="软件清单" Margin="0,0,12,0" VerticalAlignment="Center"
                                      FontSize="{StaticResource FontSizeSmall}" Visibility="Collapsed"
                                      ToolTip="远程注册表枚举已安装软件（最慢，完整模式默认采集）" />
                            <CheckBox x:Name="chkItemAntivirus" Content="防毒软件" Margin="0,0,12,0" VerticalAlignment="Center"
                                      FontSize="{StaticResource FontSizeSmall}" Visibility="Collapsed" />
                            <CheckBox x:Name="chkItemMonitor" Content="显示器" Margin="0,0,12,0" VerticalAlignment="Center"
                                      FontSize="{StaticResource FontSizeSmall}" Visibility="Collapsed" />
                            <CheckBox x:Name="chkItemBattery" Content="电池健康" VerticalAlignment="Center"
                                      FontSize="{StaticResource FontSizeSmall}" Visibility="Collapsed" />
                        </StackPanel>
                    </Grid>
                </Grid>
            </Border>
        </Grid>

        <!-- ==================== 操作工具栏：分组 + 下拉菜单 + 定时巡检 ==================== -->
        <Border Grid.Row="1" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="10" Padding="10,8" Margin="0,0,0,10">
            <DockPanel LastChildFill="False" VerticalAlignment="Center">
                <!-- 主操作区 -->
                <StackPanel DockPanel.Dock="Left" Orientation="Horizontal" VerticalAlignment="Center">
                    <Button x:Name="btnCollect" Style="{StaticResource PrimaryButton}"
                            Padding="20,9" Margin="0,0,8,0" Click="BtnCollect_Click"
                            Content="开始采集" FontSize="{StaticResource FontSizeMedium}" />
                    <Button x:Name="btnCancel" Style="{StaticResource ContextBarDangerButton}"
                            Padding="12,7" Margin="0,0,8,0" IsEnabled="False" Click="BtnCancel_Click"
                            Content="停止" />
                    <Button x:Name="btnRetryFailed" Style="{StaticResource SecondaryButton}"
                            Padding="12,7" IsEnabled="False" Click="BtnRetryFailed_Click"
                            Content="重采失败" />
                </StackPanel>

                <Separator DockPanel.Dock="Left" Style="{StaticResource ToolSep}" />

                <!-- 工具下拉区 -->
                <StackPanel DockPanel.Dock="Left" Orientation="Horizontal" VerticalAlignment="Center">
                    <Button x:Name="btnNetDiag" Style="{StaticResource SecondaryButton}" Padding="12,7"
                            Margin="0,0,8,0" Click="BtnNetDiag_Click" Content="网络诊断 ▾" />
                    <Popup x:Name="popNetDiag" Style="{StaticResource DropMenuPopup}" PlacementTarget="{Binding ElementName=btnNetDiag}">
                        <Border Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                                BorderThickness="1" CornerRadius="10" Padding="6" MinWidth="220">
                            <StackPanel>
                                <Button x:Name="btnTest" Style="{StaticResource DropMenuItem}" Click="BtnTest_Click"
                                        Content="测试连接（首台）" />
                                <Button x:Name="btnPreCheck" Style="{StaticResource DropMenuItem}" Click="BtnPreCheck_Click"
                                        Content="连通性预检（Ping/135/WMI/权限）" />
                                <Button x:Name="btnScanLan" Style="{StaticResource DropMenuItem}" Click="BtnScanLan_Click"
                                        Content="扫描局域网" />
                                <CheckBox x:Name="chkArpOnlineOnly" Content="ARP 跳过缓存残留" IsChecked="True"
                                          FontSize="{StaticResource FontSizeSmall}" Margin="10,5,0,5"
                                          ToolTip="勾选后 ARP 补充仅采纳活跃邻居（Reachable/Delay/Probe/Permanent），跳过 Stale/Unreachable/Incomplete 缓存残留，减少幽灵主机；取消勾选可纳入静默但在线的设备（Stale 条目）。" />
                                <Separator Background="{StaticResource BorderBrush}" Margin="4,4" />
                                <Button x:Name="btnWmiScript" Style="{StaticResource DropMenuItem}" IsEnabled="False" Click="BtnWmiScript_Click"
                                        Content="WMI 放行脚本（失败主机）" />
                                <Button Style="{StaticResource DropMenuItem}" Click="BtnWmiScriptAudit_Click"
                                        Content="脚本审计" />
                                <Separator Background="{StaticResource BorderBrush}" Margin="4,4" />
                                <Button Style="{StaticResource DropMenuItem}" Click="BtnAdSync_Click"
                                        Content="从 AD 域同步（按 OU 勾选）" />
                            </StackPanel>
                        </Border>
                    </Popup>

                    <Button x:Name="btnIo" Style="{StaticResource SecondaryButton}" Padding="12,7"
                            Margin="0,0,8,0" Click="BtnIo_Click" Content="数据导入/导出 ▾" />
                    <Popup x:Name="popIo" Style="{StaticResource DropMenuPopup}" PlacementTarget="{Binding ElementName=btnIo}">
                        <Border Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                                BorderThickness="1" CornerRadius="10" Padding="6" MinWidth="190">
                            <StackPanel>
                                <Button x:Name="btnImport" Style="{StaticResource DropMenuItem}" IsEnabled="False" Click="BtnImport_Click"
                                        Content="导入台账（勾选行入库）" />
                                <Button x:Name="btnExportCsv" Style="{StaticResource DropMenuItem}" IsEnabled="False" Click="BtnExportCsv_Click"
                                        Content="导出 CSV" />
                                <Button x:Name="btnExportExcel" Style="{StaticResource DropMenuItem}" IsEnabled="False" Click="BtnExportExcel_Click"
                                        Content="导出 Excel" />
                                <Button Style="{StaticResource DropMenuItem}" Click="BtnExportReport_Click"
                                        Content="导出报告（含失败原因）" />
                            </StackPanel>
                        </Border>
                    </Popup>

                    <Button x:Name="btnMore" Style="{StaticResource SecondaryButton}" Padding="12,7"
                            Click="BtnMore_Click" Content="更多 ▾" />
                    <Popup x:Name="popMore" Style="{StaticResource DropMenuPopup}" PlacementTarget="{Binding ElementName=btnMore}">
                        <Border Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                                BorderThickness="1" CornerRadius="10" Padding="6" MinWidth="180">
                            <StackPanel>
                                <Button Style="{StaticResource DropMenuItem}" Click="BtnStats_Click"
                                        Content="采集统计" />
                                <Button Style="{StaticResource DropMenuItem}" Click="BtnHistory_Click"
                                        Content="采集历史" />
                                <Separator Background="{StaticResource BorderBrush}" Margin="4,4" />
                                <Button Style="{StaticResource DropMenuItem}" Click="BtnSaveHosts_Click"
                                        Content="保存主机列表" />
                                <Button Style="{StaticResource DropMenuItem}" Click="BtnLoadHosts_Click"
                                        Content="载入主机列表" />
                                <Separator Background="{StaticResource BorderBrush}" Margin="4,4" />
                                <Button Style="{StaticResource DropMenuItem}" Click="BtnDhcpImport_Click"
                                        Content="从 DHCP 租约导入在线目标" />
                            </StackPanel>
                        </Border>
                    </Popup>
                </StackPanel>

                <Separator DockPanel.Dock="Left" Style="{StaticResource ToolSep}" />

                <!-- 表格操作区 -->
                <StackPanel DockPanel.Dock="Left" Orientation="Horizontal" VerticalAlignment="Center">
                    <Button x:Name="btnSelectAll" Style="{StaticResource SecondaryButton}"
                            Padding="12,7" Margin="0,0,6,0" Click="BtnSelectAll_Click" Content="全选" />
                    <Button x:Name="btnClearAll" Style="{StaticResource SecondaryButton}"
                            Padding="12,7" Margin="0,0,6,0" Click="BtnClearAll_Click" Content="清空" />
                    <Button x:Name="btnBatchImport" Style="{StaticResource SecondaryButton}"
                            Padding="12,7" Margin="0,0,6,0" Click="BtnImport_Click" Content="批量入库" />
                    <Button x:Name="btnDetail" Style="{StaticResource SecondaryButton}"
                            Padding="12,7" Margin="0,0,6,0" Click="BtnDetail_Click" Content="详情" />
                    <Button x:Name="btnHardwareDiff" Style="{StaticResource SecondaryButton}"
                            Padding="12,7" Click="BtnHardwareDiff_Click"
                            ToolTip="硬件变更明细：台账历史值 vs 本次采集值 逐字段对比（内存/硬盘序列号/显卡/CPU/OS）"
                            Content="变更明细" />
                </StackPanel>

                <!-- 定时巡检：右侧紧凑附加组件 -->
                <StackPanel DockPanel.Dock="Right" Orientation="Horizontal" VerticalAlignment="Center" Margin="10,0,0,0">
                    <TextBlock Text="定时巡检" Margin="0,0,8,0" VerticalAlignment="Center"
                               Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}"
                               ToolTip="按固定周期自动采集主机列表并比对台账：匹配资产自动写变更履历与回填硬件信息，新设备仅记录不自动入库" />
                    <ComboBox x:Name="cmbPatrolInterval" Width="84" Height="30" Margin="0,0,8,0"
                              FontSize="{StaticResource FontSizeSmall}" SelectedIndex="1">
                        <ComboBoxItem Content="30 分钟" />
                        <ComboBoxItem Content="1 小时" />
                        <ComboBoxItem Content="3 小时" />
                        <ComboBoxItem Content="6 小时" />
                        <ComboBoxItem Content="12 小时" />
                        <ComboBoxItem Content="每天" />
                    </ComboBox>
                    <Button x:Name="btnPatrol" Style="{StaticResource SecondaryButton}"
                            Padding="12,7" Click="BtnPatrol_Click">
                        <TextBlock x:Name="txtPatrol" Text="开始巡检" />
                    </Button>
                    <TextBlock x:Name="lblNextRun" VerticalAlignment="Center" FontSize="{StaticResource FontSizeSmall}"
                               Foreground="{StaticResource MutedTextBrush}" Margin="8,0,0,0" />
                </StackPanel>
            </DockPanel>
        </Border>

        <!-- ==================== 结果表格 ==================== -->
        <Border Grid.Row="2" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="10">
            <Grid>
                <DataGrid x:Name="dgvResults" AutoGenerateColumns="False" IsReadOnly="True"
                          SelectionMode="Single" SelectionUnit="FullRow"
                          HeadersVisibility="Column" GridLinesVisibility="Horizontal"
                          HorizontalGridLinesBrush="{StaticResource GridLineBrush}"
                          BorderThickness="0" Background="{StaticResource CardBrush}"
                          CanUserSortColumns="True" EnableRowVirtualization="True"
                          MouseDoubleClick="DgvResults_MouseDoubleClick">
                    <DataGrid.ContextMenu>
                        <ContextMenu>
                            <MenuItem Header="查看详情" Click="BtnShowDetail_Click" />
                            <MenuItem Header="查看软件清单" Click="BtnShowSoftware_Click" />
                            <MenuItem Header="硬件变更明细" Click="BtnShowHardwareDiff_Click"
                                      ToolTip="台账历史值 vs 本次采集值 逐字段对比（内存/硬盘序列号/显卡/CPU/OS）" />
                        </ContextMenu>
                    </DataGrid.ContextMenu>
                    <!-- 整行着色：按「失败分类」+ 硬件变更 + 磁盘爆满 -->
                    <DataGrid.RowStyle>
                        <Style TargetType="DataGridRow" BasedOn="{StaticResource {x:Type DataGridRow}}">
                            <Style.Triggers>
                                <DataTrigger Binding="{Binding FailureCategory}" Value="RPC不可达">
                                    <Setter Property="Background" Value="{StaticResource FailureRpcBgBrush}" />
                                    <Setter Property="Foreground" Value="{StaticResource FailureRpcFgBrush}" />
                                </DataTrigger>
                                <DataTrigger Binding="{Binding FailureCategory}" Value="离线/网络">
                                    <Setter Property="Background" Value="{StaticResource FailureOfflineBgBrush}" />
                                    <Setter Property="Foreground" Value="{StaticResource FailureOfflineFgBrush}" />
                                </DataTrigger>
                                <DataTrigger Binding="{Binding FailureCategory}" Value="权限不足">
                                    <Setter Property="Background" Value="{StaticResource FailureAccessBgBrush}" />
                                    <Setter Property="Foreground" Value="{StaticResource FailureAccessFgBrush}" />
                                </DataTrigger>
                                <DataTrigger Binding="{Binding FailureCategory}" Value="超时">
                                    <Setter Property="Background" Value="{StaticResource FailureTimeoutBgBrush}" />
                                    <Setter Property="Foreground" Value="{StaticResource FailureTimeoutFgBrush}" />
                                </DataTrigger>
                                <DataTrigger Binding="{Binding FailureCategory}" Value="其他">
                                    <Setter Property="Background" Value="{StaticResource FailureOtherBgBrush}" />
                                    <Setter Property="Foreground" Value="{StaticResource FailureOtherFgBrush}" />
                                </DataTrigger>
                                <!-- 磁盘爆满预警（琥珀淡底） -->
                                <DataTrigger Binding="{Binding DiskFull}" Value="True">
                                    <Setter Property="Background" Value="{StaticResource BrushSemanticWarningDim}" />
                                </DataTrigger>
                                <!-- 硬件发生变更（红底标红，资产防盗/盘点） -->
                                <DataTrigger Binding="{Binding HasHardwareChange}" Value="True">
                                    <Setter Property="Background" Value="{StaticResource BrushSemanticDangerDim}" />
                                    <Setter Property="Foreground" Value="{StaticResource BrushSemanticDangerFg}" />
                                </DataTrigger>
                            </Style.Triggers>
                        </Style>
                    </DataGrid.RowStyle>
                    <DataGrid.Columns>
                        <DataGridCheckBoxColumn Header="选择" Binding="{Binding IsSelected}" Width="45" IsReadOnly="False" />
                        <DataGridTextColumn Header="主机" Binding="{Binding Host}" Width="110" />
                        <DataGridTextColumn Header="资产编号" Binding="{Binding SwNo}" Width="120" />
                        <DataGridTextColumn Header="设备类型" Binding="{Binding DeviceType}" Width="90" />
                        <DataGridTextColumn Header="品牌" Binding="{Binding Brand}" Width="80" />
                        <DataGridTextColumn Header="型号" Binding="{Binding Model}" Width="100" />
                        <DataGridTextColumn Header="序列号" Binding="{Binding HostSN}" Width="110" />
                        <DataGridTextColumn Header="主机名" Binding="{Binding HostName}" Width="100" />
                        <DataGridTextColumn Header="IP 地址" Binding="{Binding IPAddress}" Width="120" />
                        <DataGridTextColumn Header="MAC 地址" Binding="{Binding MacAddress}" Width="120" />
                        <DataGridTextColumn Header="CPU" Binding="{Binding Processor}" Width="180" />
                        <DataGridTextColumn Header="内存" Binding="{Binding RAM}" Width="70" />
                        <DataGridTextColumn Header="硬盘" Binding="{Binding HardDisk}" Width="160" />
                        <DataGridTextColumn Header="硬盘类型" Binding="{Binding DiskInterfaceType}" Width="80" />
                        <DataGridTextColumn Header="操作系统" Binding="{Binding OS}" Width="160" />
                        <DataGridTextColumn Header="上次开机" Binding="{Binding LastBootTime}" Width="120" />
                        <DataGridTextColumn Header="防毒软件" Binding="{Binding Antivirus}" Width="110" />
                        <DataGridTextColumn Header="安全基线" Binding="{Binding SecurityBaseline}" Width="200" />
                        <DataGridTextColumn Header="电池" Binding="{Binding BatteryHealth}" Width="110" />
                        <DataGridTextColumn Header="显示器" Binding="{Binding Monitor}" Width="130" />
                        <DataGridTextColumn Header="负责人" Binding="{Binding OwnerName}" Width="90" />
                        <DataGridTextColumn Header="当前登录人" Binding="{Binding AdLoginDisplay}" Width="150" />
                        <DataGridTextColumn Header="AD 部门" Binding="{Binding AdDepartment}" Width="110" />
                        <DataGridTextColumn Header="OU 路径" Binding="{Binding AdOuPath}" Width="200" />
                        <DataGridTextColumn Header="域状态" Binding="{Binding AdDomainStatus}" Width="90" />
                        <DataGridTextColumn Header="软件数" Binding="{Binding SoftwareCount}" Width="60" />
                        <DataGridTemplateColumn Header="硬件变更" Width="180">
                            <DataGridTemplateColumn.CellTemplate>
                                <DataTemplate>
                                    <TextBlock Text="{Binding HardwareChange}" TextTrimming="CharacterEllipsis"
                                               ToolTip="{Binding HardwareChange}" VerticalAlignment="Center">
                                        <TextBlock.Style>
                                            <Style TargetType="TextBlock">
                                                <Setter Property="Foreground" Value="{StaticResource TextBrush}" />
                                                <Style.Triggers>
                                                    <DataTrigger Binding="{Binding HasHardwareChange}" Value="True">
                                                        <Setter Property="Foreground" Value="{StaticResource BrushSemanticDangerFg}" />
                                                        <Setter Property="FontWeight" Value="SemiBold" />
                                                    </DataTrigger>
                                                </Style.Triggers>
                                            </Style>
                                        </TextBlock.Style>
                                    </TextBlock>
                                </DataTemplate>
                            </DataGridTemplateColumn.CellTemplate>
                        </DataGridTemplateColumn>
                        <DataGridTemplateColumn Header="状态" Width="150">
                            <DataGridTemplateColumn.CellTemplate>
                                <DataTemplate>
                                    <TextBlock Text="{Binding StatusText}" VerticalAlignment="Center"
                                               TextTrimming="CharacterEllipsis" ToolTip="{Binding ErrorToolTip}" />
                                </DataTemplate>
                            </DataGridTemplateColumn.CellTemplate>
                        </DataGridTemplateColumn>
                        <DataGridTextColumn Header="失败分类" Binding="{Binding FailureCategory}" Width="80" />
                        <DataGridTextColumn Header="台账比对" Binding="{Binding CompareResult}" Width="220">
                            <DataGridTextColumn.ElementStyle>
                                <Style TargetType="TextBlock">
                                    <Setter Property="TextTrimming" Value="CharacterEllipsis" />
                                    <Setter Property="ToolTip" Value="{Binding CompareResult}" />
                                </Style>
                            </DataGridTextColumn.ElementStyle>
                        </DataGridTextColumn>
                    </DataGrid.Columns>
                </DataGrid>
                <TextBlock Style="{StaticResource EmptyHint}" Text="尚未采集，点击「开始采集」查看结果"
                           Visibility="{Binding Items.Count, ElementName=dgvResults, Converter={StaticResource CountToVis}}" />
            </Grid>
        </Border>

        <!-- ==================== 状态栏：统计徽章 + 进度条 ==================== -->
        <StackPanel Grid.Row="3" Margin="4,8,4,0">
            <StackPanel Orientation="Horizontal">
                <TextBlock x:Name="lblStatus" Text="就绪" VerticalAlignment="Center"
                           Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" />
                <Border Style="{StaticResource StatBadge}" Margin="12,0,6,0">
                    <TextBlock x:Name="lblBadgeTotal" Style="{StaticResource StatBadgeText}" Text="总计 0" />
                </Border>
                <Border Style="{StaticResource StatBadge}" Background="{StaticResource BrushStatusInUseBg}">
                    <TextBlock x:Name="lblBadgeOk" Style="{StaticResource StatBadgeText}"
                               Foreground="{StaticResource BrushStatusInUseFg}" Text="成功 0" />
                </Border>
                <Border Style="{StaticResource StatBadge}" Background="{StaticResource FailureRpcBgBrush}">
                    <TextBlock x:Name="lblBadgeRpc" Style="{StaticResource StatBadgeText}"
                               Foreground="{StaticResource FailureRpcFgBrush}" Text="RPC不可达 0" />
                </Border>
                <Border Style="{StaticResource StatBadge}" Background="{StaticResource FailureAccessBgBrush}">
                    <TextBlock x:Name="lblBadgeDenied" Style="{StaticResource StatBadgeText}"
                               Foreground="{StaticResource FailureAccessFgBrush}" Text="权限不足 0" />
                </Border>
                <Border Style="{StaticResource StatBadge}" Background="{StaticResource FailureTimeoutBgBrush}">
                    <TextBlock x:Name="lblBadgeTimeout" Style="{StaticResource StatBadgeText}"
                               Foreground="{StaticResource FailureTimeoutFgBrush}" Text="超时 0" />
                </Border>
                <Border Style="{StaticResource StatBadge}">
                    <TextBlock x:Name="lblBadgeOther" Style="{StaticResource StatBadgeText}" Text="其他 0" />
                </Border>
                <Border x:Name="bdOfflineBadge" Style="{StaticResource StatBadge}" Visibility="Collapsed">
                    <TextBlock x:Name="lblBadgeOffline" Style="{StaticResource StatBadgeText}"
                               Foreground="{StaticResource FailureOfflineFgBrush}" Text="离线 0" />
                </Border>
                <ProgressBar x:Name="pgProgress" Width="200" Height="8" Minimum="0"
                             VerticalAlignment="Center" Margin="12,0,0,0" Visibility="Collapsed"
                             ToolTip="采集进度：已完成 / 总数" />
                <TextBlock x:Name="lblProgressText" FontSize="{StaticResource FontSizeTiny}"
                           Foreground="{StaticResource MutedTextBrush}" Margin="6,0,0,0"
                           VerticalAlignment="Center" Visibility="Collapsed" />
            </StackPanel>
        </StackPanel>

        <!-- ==================== 日志（可折叠） ==================== -->
        <Border Grid.Row="4" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="10" Padding="0" Margin="0,10,0,0">
            <Grid>
                <Grid.RowDefinitions>
                    <RowDefinition Height="Auto" />   <!-- 标题条 -->
                    <RowDefinition Height="Auto" />   <!-- 日志内容 -->
                </Grid.RowDefinitions>
                <!-- 标题条 -->
                <Grid Grid.Row="0" Background="{StaticResource BrushSurfaceHover}" Margin="0">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="*" />
                        <ColumnDefinition Width="Auto" />
                    </Grid.ColumnDefinitions>
                    <TextBlock Text="采集日志" VerticalAlignment="Center" Margin="12,6"
                               FontSize="{StaticResource FontSizeSmall}" FontWeight="SemiBold"
                               Foreground="{StaticResource TextBrush}" />
                    <StackPanel Grid.Column="1" Orientation="Horizontal" Margin="0,0,8,0">
                        <Button x:Name="btnToggleLog" Style="{StaticResource SecondaryButton}"
                                Padding="10,4" Margin="0,0,6,0" Click="BtnToggleLog_Click"
                                Content="展开日志 ▲" FontSize="{StaticResource FontSizeTiny}" />
                        <Button x:Name="btnClearLog" Style="{StaticResource SecondaryButton}"
                                Padding="10,4" Click="BtnClearLog_Click"
                                Content="清空日志" FontSize="{StaticResource FontSizeTiny}" />
                    </StackPanel>
                </Grid>
                <!-- 日志内容：默认单行，展开 120px -->
                <TextBox x:Name="txtLog" Grid.Row="1" Height="28" IsReadOnly="True" FontFamily="Consolas"
                         FontSize="{StaticResource FontSizeTiny}" TextWrapping="Wrap" VerticalScrollBarVisibility="Auto"
                         BorderThickness="0" Background="{StaticResource CardBrush}" Foreground="{StaticResource TextBrush}"
                         Margin="8,4" />
            </Grid>
        </Border>
    </Grid>
</Window>
```

## File: ITAssetManager.Wpf/AssetDiscoveryWindow.xaml.cs
```csharp
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClosedXML.Excel;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 资产自动收集（迁移自 FormAssetDiscovery）：
    /// WMI 远程采集（并发 4、可取消）→ 与台账比对 → 勾选导入台账 / 导出 CSV/Excel / 查看软件清单。
    /// </summary>
    public partial class AssetDiscoveryWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly SoftwareRepository _softwareRepository = new();
        private readonly ObservableCollection<MachineDiscoveryResult> _results = new();
        private CancellationTokenSource? _cts;
        private CancellationTokenSource? _scanCts; // 局域网扫描取消令牌

        // P2-B2 并发与模式（设置持久化，LoadSettings 时从 UI 同步）
        private int _maxConcurrency = 4;
        private string _collectMode = AssetDiscoveryService.CollectModeStandard;

        // P3 定时巡检：DispatcherTimer 驱动，防重入 + 关窗取消
        private readonly System.Windows.Threading.DispatcherTimer _patrolTimer = new();
        private CancellationTokenSource? _patrolCts;
        private bool _patrolRunning;
        private bool _patrolStarted;

        // 凭据模板：占位项 + 用户保存的模板（选择即自动填充 域/账号/密码）
        private readonly CredentialTemplate _placeholderTemplate = new() { Name = "（选择凭据模板…）" };
        private readonly List<CredentialTemplate> _credTemplates = new();
        private bool _applyingTemplate;

        public AssetDiscoveryWindow()
        {
            InitializeComponent();
            dgvResults.ItemsSource = _results;
            _patrolTimer.Tick += PatrolTimer_Tick;
            RestoreWindowGeometry();
        }

        /// <summary>还原上次保存的窗口大小与位置（无记录或已不在屏幕内时保持默认居中）</summary>
        private void RestoreWindowGeometry()
        {
            DiscoverySettings s = DiscoverySettingsStore.Load();
            if (s.WindowWidth is double w && w >= 800 && s.WindowHeight is double h && h >= 500)
            {
                Width = w;
                Height = h;
            }
            if (s.WindowLeft is double l && s.WindowTop is double t && IsOnScreen(l, t, Width, Height))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = l;
                Top = t;
            }
        }

        /// <summary>窗口至少要有 40px 与某个显示器可视区相交，避免拔掉外接屏后窗口“消失”</summary>
        private static bool IsOnScreen(double left, double top, double width, double height)
        {
            double vLeft = SystemParameters.VirtualScreenLeft;
            double vTop = SystemParameters.VirtualScreenTop;
            double vRight = vLeft + SystemParameters.VirtualScreenWidth;
            double vBottom = vTop + SystemParameters.VirtualScreenHeight;
            double r = left + width, b = top + height;
            return left < vRight - 40 && r > vLeft + 40 && top < vBottom - 40 && b > vTop + 40;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // 恢复上次保存的结果表格列布局（列宽/列序/冻结列）
            GridLayoutStore.Apply(GridLayoutStore.DiscoveryResultsGrid, dgvResults);

            DiscoverySettings settings = DiscoverySettingsStore.Load();
            LoadSettings(settings);
            // 预填实际使用的网段（本机网卡 CIDR）。仅当未保存过自定义值时填充，
            // 扫描时本机网段与自定义网段会自动合并去重，因此此值始终与实际扫描范围一致。
            if (string.IsNullOrWhiteSpace(txtExtraSubnets.Text))
            {
                var localCidrs = LanScanner.GetLocalNetworks()
                    .Select(n => ToCidr(n.Ip, n.Prefix));
                if (localCidrs.Any())
                {
                    txtExtraSubnets.Text = string.Join(",", localCidrs);
                }
            }
            LoadCredentialTemplates(settings);
            UpdateStatBadges();
            EnsureLocalHostInList();
            if (!await _assetRepository.EnsureSoftwareTableAsync())
            {
                MessageBox.Show("软件清单表不可用。", "警告", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // 定时巡检：停表 + 取消在途巡检（防后台线程经 CTS 残留引用本窗口）
            _patrolTimer.Stop();
            _patrolStarted = false;
            _patrolCts?.Cancel();
            _patrolCts?.Dispose();
            _patrolCts = null;

            _cts?.Cancel();
            _scanCts?.Cancel();
            // 保存结果表格列布局（列宽/列序/冻结列）
            GridLayoutStore.Save(GridLayoutStore.DiscoveryResultsGrid, dgvResults);
            SaveSettings();
            // 取消后释放令牌源，避免在途异步任务续体经 CTS 残留引用本窗口
            _cts?.Dispose();
            _scanCts?.Dispose();
            _cts = null;
            _scanCts = null;
        }

        // ==================== 凭据与设置 ====================

        /// <summary>构建采集凭据：账号框按 Windows 11 登录格式解析（域\账号 / 账号@域 / 纯账号）</summary>
        private DiscoveryCredentials BuildCredentials()
        {
            (string domain, string username) = AssetDiscoveryService.SplitAccount(txtAccount.Text);
            return new DiscoveryCredentials
            {
                UseCurrentUser = rbCurrentUser.IsChecked == true,
                Domain = domain,
                Username = username,
                Password = txtPassword.Password
            };
        }

        private void LoadSettings(DiscoverySettings settings)
        {
            txtSite.Text = settings.Site;
            rbCurrentUser.IsChecked = settings.UseCurrentUser;
            rbSpecified.IsChecked = !settings.UseCurrentUser;
            txtAccount.Text = AssetDiscoveryService.CombineAccount(settings.Domain, settings.Username);
            txtPassword.Clear();
            if (!string.IsNullOrWhiteSpace(settings.ExtraSubnets))
            {
                txtExtraSubnets.Text = settings.ExtraSubnets;
            }

            // P2-B2：采集模式与并发（非法值回退默认；ComboBoxItem 按 Content 匹配）
            _collectMode = AssetDiscoveryService.CollectModes.Contains(settings.CollectMode)
                ? settings.CollectMode
                : AssetDiscoveryService.CollectModeStandard;
            SelectComboByContent(cmbMode, _collectMode);

            _maxConcurrency = Math.Clamp(settings.Concurrency, 1, 32);
            SelectComboByContent(cmbConcurrency, _maxConcurrency.ToString());

            // ARP 补充缓存残留过滤开关
            chkArpOnlineOnly.IsChecked = settings.ArpOnlineOnly;

            // P3-1 自定义采集项勾选状态（仅自定义模式生效）
            chkItemSoftware.IsChecked = settings.CustomSoftware;
            chkItemAntivirus.IsChecked = settings.CustomAntivirus;
            chkItemMonitor.IsChecked = settings.CustomMonitor;
            chkItemBattery.IsChecked = settings.CustomBattery;

            // P3 定时巡检周期（分钟；非法值回退 60）
            SelectComboByContent(cmbPatrolInterval, MinutesToLabel(Math.Max(settings.PatrolIntervalMinutes, 30)));
            UpdateCredentialState();
            UpdateItemCheckboxVisibility();
        }

        /// <summary>加载凭据模板下拉（占位项 + 已保存模板）；选择后自动填充 域/账号/密码</summary>
        private void LoadCredentialTemplates(DiscoverySettings settings)
        {
            _credTemplates.Clear();
            _credTemplates.Add(_placeholderTemplate);
            _credTemplates.AddRange(settings.CredentialTemplates ?? new List<CredentialTemplate>());
            _applyingTemplate = true;
            try
            {
                cmbCredTemplate.ItemsSource = null;
                cmbCredTemplate.ItemsSource = _credTemplates;
                cmbCredTemplate.DisplayMemberPath = "Name";
                cmbCredTemplate.SelectedIndex = 0;
            }
            finally { _applyingTemplate = false; }
        }

        private void CmbCredTemplate_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (_applyingTemplate || cmbCredTemplate.SelectedItem is not CredentialTemplate t || ReferenceEquals(t, _placeholderTemplate))
            {
                return;
            }

            _applyingTemplate = true;
            try
            {
                rbSpecified.IsChecked = true;
                txtAccount.Text = AssetDiscoveryService.CombineAccount(t.Domain, t.Username);
                txtPassword.Password = t.Password;
                UpdateCredentialState();
                AppendLog($"已应用凭据模板：{t.Name}");
            }
            finally { _applyingTemplate = false; }
        }

        /// <summary>把当前 域/账号/密码 保存为凭据模板（持久化到设置 JSON）</summary>
        private void BtnSaveTemplate_Click(object sender, RoutedEventArgs e)
        {
            if (rbCurrentUser.IsChecked == true)
            {
                MessageBox.Show("当前为「当前用户」凭据，无需保存模板；如需保存请先切换到「指定账号」。",
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (string.IsNullOrWhiteSpace(txtAccount.Text))
            {
                MessageBox.Show("请先填写 账号（如 BELF\\feng.huang）与密码后再保存为模板。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            string? name = InputDialog.Show(this, "模板名称（如：域管凭据 / LAPS 本地管理员 / 访客网段）");
            if (name == null) return;

            (string tplDomain, string tplUser) = AssetDiscoveryService.SplitAccount(txtAccount.Text);
            CredentialTemplate t = new CredentialTemplate
            {
                Name = name,
                Domain = tplDomain,
                Username = tplUser,
                Password = txtPassword.Password
            };
            _credTemplates.RemoveAll(x => !ReferenceEquals(x, _placeholderTemplate) &&
                                          string.Equals(x.Name, name, StringComparison.Ordinal));
            _credTemplates.Add(t);
            _applyingTemplate = true;
            try { cmbCredTemplate.SelectedItem = t; }
            finally { _applyingTemplate = false; }
            SaveSettings();
            AppendLog($"凭据模板已保存：{name}（下次启动仍可用）");
        }

        private static string MinutesToLabel(int minutes) => minutes switch
        {
            60 => "1 小时",
            180 => "3 小时",
            360 => "6 小时",
            720 => "12 小时",
            1440 => "每天",
            _ => "30 分钟"
        };

        private static int LabelToMinutes(string label) => label switch
        {
            "1 小时" => 60,
            "3 小时" => 180,
            "6 小时" => 360,
            "12 小时" => 720,
            "每天" => 1440,
            _ => 30
        };

        private static void SelectComboByContent(ComboBox combo, string content)
        {
            foreach (object item in combo.Items)
            {
                if (item is ComboBoxItem cbi && string.Equals(cbi.Content?.ToString(), content, StringComparison.Ordinal))
                {
                    combo.SelectedItem = cbi;
                    return;
                }
            }
        }

        private static string ComboText(ComboBox combo)
            => (combo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? string.Empty;

        private void SaveSettings()
        {
            (string savedDomain, string savedUser) = AssetDiscoveryService.SplitAccount(txtAccount.Text);
            // 窗口大小/位置：最大化时保存还原前的几何，避免下次打开变成最大化尺寸
            (double winLeft, double winTop, double winWidth, double winHeight) = WindowState == WindowState.Maximized
                ? (RestoreBounds.Left, RestoreBounds.Top, RestoreBounds.Width, RestoreBounds.Height)
                : (Left, Top, ActualWidth, ActualHeight);
            DiscoverySettingsStore.Save(new DiscoverySettings
            {
                WindowLeft = winLeft,
                WindowTop = winTop,
                WindowWidth = winWidth,
                WindowHeight = winHeight,

                Site = txtSite.Text.Trim(),
                UseCurrentUser = rbCurrentUser.IsChecked == true,
                Domain = savedDomain,
                Username = savedUser,
                ExtraSubnets = txtExtraSubnets.Text.Trim(),
                CollectMode = ComboText(cmbMode) is { Length: > 0 } mode ? mode : AssetDiscoveryService.CollectModeStandard,
                Concurrency = int.TryParse(ComboText(cmbConcurrency), out int c) ? Math.Clamp(c, 1, 32) : 4,
                CustomSoftware = chkItemSoftware.IsChecked == true,
                CustomAntivirus = chkItemAntivirus.IsChecked == true,
                CustomMonitor = chkItemMonitor.IsChecked == true,
                CustomBattery = chkItemBattery.IsChecked == true,
                PatrolIntervalMinutes = LabelToMinutes(ComboText(cmbPatrolInterval)),
                ArpOnlineOnly = chkArpOnlineOnly.IsChecked != false,
                CredentialTemplates = _credTemplates.Where(t => !ReferenceEquals(t, _placeholderTemplate)).ToList()
            });
        }

        // ==================== 工具栏下拉菜单 ====================

        private void BtnNetDiag_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            popNetDiag.IsOpen = !popNetDiag.IsOpen;
        }

        private void BtnIo_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            popIo.IsOpen = !popIo.IsOpen;
        }

        private void BtnMore_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            popMore.IsOpen = !popMore.IsOpen;
        }

        /// <summary>关闭全部下拉菜单（点菜单项执行操作前调用，避免弹层残留）</summary>
        private void ClosePopups()
        {
            popNetDiag.IsOpen = false;
            popIo.IsOpen = false;
            popMore.IsOpen = false;
        }

        private void CmbMode_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            _collectMode = ComboText(cmbMode) is { Length: > 0 } mode ? mode : AssetDiscoveryService.CollectModeStandard;
            // XAML 加载期间（InitializeComponent）SelectedIndex 会提前触发一次 SelectionChanged，
            // 此时 chkItemSoftware 等命名元素尚未赋值，直接更新可见性会 NullReferenceException；
            // 加载后的正确可见性由 LoadSettings 末尾的 UpdateItemCheckboxVisibility() 兜底。
            if (IsLoaded) UpdateItemCheckboxVisibility();
        }

        /// <summary>自定义模式下显示可选慢项勾选；预设模式隐藏（由 CollectOptions.FromMode 决定）</summary>
        private void UpdateItemCheckboxVisibility()
        {
            bool custom = _collectMode == AssetDiscoveryService.CollectModeCustom;
            lblCustomItems.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            chkItemSoftware.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            chkItemAntivirus.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            chkItemMonitor.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            chkItemBattery.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>
        /// 构建本次采集的采集项选项：预设模式由 FromMode 生成；自定义模式用勾选框覆盖。
        /// 核心硬件始终采集（见 CollectOptions 注释）。
        /// </summary>
        private CollectOptions BuildCollectOptions()
        {
            CollectOptions o = CollectOptions.FromMode(_collectMode);
            if (_collectMode == AssetDiscoveryService.CollectModeCustom)
            {
                o.Software = chkItemSoftware.IsChecked == true;
                o.Antivirus = chkItemAntivirus.IsChecked == true;
                o.Monitor = chkItemMonitor.IsChecked == true;
                o.Battery = chkItemBattery.IsChecked == true;
            }
            return o;
        }

        private void CmbConcurrency_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (int.TryParse(ComboText(cmbConcurrency), out int c))
            {
                _maxConcurrency = Math.Clamp(c, 1, 32);
            }
        }

        private void RbCurrentUser_CheckedChanged(object sender, RoutedEventArgs e)
        {
            UpdateCredentialState();
        }

        private void UpdateCredentialState()
        {
            bool specified = rbSpecified.IsChecked == true;
            txtAccount.IsEnabled = specified;
            txtPassword.IsEnabled = specified;
        }

        // ==================== 主机列表工具 ====================

        private List<string> Hosts()
            => txtHosts.Text.Split('\n')
                .Select(LanScanner.CleanHostLine)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

        /// <summary>主机框内 Ctrl+Enter 快速开始采集（普通 Enter 仍用于换行；采集中/扫描中不响应）</summary>
        private void TxtHosts_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                e.Handled = true;
                if (_cts == null && _scanCts == null)
                {
                    BtnCollect_Click(sender, e);
                }
            }
        }

        /// <summary>主机列表变化时实时刷新目标计数（右下角）。</summary>
        private void TxtHosts_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (lblHostCount != null)
                lblHostCount.Text = $"目标：{Hosts().Count} 台";
        }

        private void BtnSaveHosts_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            SaveFileDialog dialog = new SaveFileDialog { Filter = "文本文件 (*.txt)|*.txt", FileName = "hosts.txt" };
            if (dialog.ShowDialog() != true) return;
            File.WriteAllLines(dialog.FileName, Hosts(), Encoding.UTF8);
        }

        private void BtnLoadHosts_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            OpenFileDialog dialog = new OpenFileDialog { Filter = "文本文件 (*.txt)|*.txt" };
            if (dialog.ShowDialog() != true) return;
            txtHosts.Text = string.Join("\n",
                File.ReadAllLines(dialog.FileName, Encoding.UTF8)
                    .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()));
        }

        /// <summary>
        /// 从 DHCP 租约导入在线目标：弹出对话框读取 DHCP 服务器活跃租约 IP，勾选后回填到主机列表文本框。
        /// </summary>
        private void BtnDhcpImport_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            DhcpLeaseWindow dlg = new DhcpLeaseWindow { Owner = this };
            if (dlg.ShowDialog() == true && dlg.SelectedIps.Count > 0)
            {
                // 与现有主机列表合并（去重，保留顺序）
                List<string> existing = txtHosts.Text
                    .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                HashSet<string> seen = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
                List<string> merged = new List<string>(existing);
                foreach (string ip in dlg.SelectedIps)
                {
                    if (seen.Add(ip)) merged.Add(ip);
                }
                txtHosts.Text = string.Join("\n", merged);
                AppendLog($"[主机] 已从 DHCP 租约导入 {dlg.SelectedIps.Count} 个在线目标（合并后共 {merged.Count} 个）。");
            }
        }

        // ==================== 本机 / 局域网扫描 ====================

        /// <summary>
        /// 窗口打开时把本机默认加入主机列表（本机采集走本地 WMI/注册表，无需远程凭据）。
        /// 已存在本机（主机名 / 本机 IP / localhost）时不重复添加。
        /// </summary>
        /// <summary>把 (本机IP, 前缀) 转成 CIDR 网络地址，如 192.168.5.10/24 → 192.168.5.0/24</summary>
        private static string ToCidr(System.Net.IPAddress ip, int prefix)
        {
            byte[] b = ip.GetAddressBytes();
            uint v = (uint)((b[0] << 24) | (b[1] << 16) | (b[2] << 8) | b[3]);
            uint mask = prefix <= 0 ? 0u : 0xFFFFFFFFu << (32 - prefix);
            uint net = v & mask;
            return $"{net >> 24}.{(net >> 16) & 0xFF}.{(net >> 8) & 0xFF}.{net & 0xFF}/{prefix}";
        }

        private void EnsureLocalHostInList()
        {
            if (Hosts().Any(h => AssetDiscoveryService.IsLocalHost(h))) return;

            string local = Environment.MachineName;
            string line = local + " (本机)";
            txtHosts.Text = string.IsNullOrWhiteSpace(txtHosts.Text)
                ? line
                : txtHosts.Text.TrimEnd() + "\n" + line;
            AppendLog($"已默认加入本机：{local}（采集将使用本地 WMI，不经过网络）");
        }

        private async void BtnScanLan_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            List<(System.Net.IPAddress Ip, int Prefix)> networks = LanScanner.GetLocalNetworks();
            List<string> subnetErrors = new();
            if (!string.IsNullOrWhiteSpace(txtExtraSubnets.Text))
            {
                networks.AddRange(LanScanner.ParseSubnets(txtExtraSubnets.Text.Trim(), out subnetErrors));
            }
            // 按网络地址（CIDR）归一化去重：同一子网的不同写法（本机 IP 与网络地址）只扫一遍
            networks = networks
                .GroupBy(n => ToCidr(n.Ip, n.Prefix))
                .Select(g => g.First())
                .ToList();
            if (subnetErrors.Count > 0)
            {
                AppendLog("自定义网段解析错误：" + string.Join("；", subnetErrors));
            }
            if (networks.Count == 0)
            {
                MessageBox.Show("未检测到有效的 IPv4 网段（本机网卡与自定义网段均为空），请确认已联网或检查自定义网段格式。",
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnScanLan.IsEnabled = false;
            btnTest.IsEnabled = false;
            btnPreCheck.IsEnabled = false;
            btnCollect.IsEnabled = false;
            btnCancel.IsEnabled = true;
            txtLog.Clear();
            _scanCts?.Dispose();
            _scanCts = new CancellationTokenSource();

            List<LanScanEntry> found = new();
            int existingCount = 0, arpOnlyCount = 0, mergedCount = 0;
            try
            {
                AppendLog("开始局域网扫描：" + string.Join(", ", networks.Select(n => n.Ip + "/" + n.Prefix)) + "（扫描结果默认包含本机）");
                // 默认包含本机：本机是资产台账的常驻成员，扫描结果与主机列表均不再排除/手动添加
                found = await LanScanner.ScanSubnetsAsync(networks, AppendLog, _scanCts.Token,
                    excludeSelf: false, arpOnlineOnly: chkArpOnlineOnly.IsChecked != false);

                // 按网段（VLAN）分组：日志逐段展示，主机列表按网段+IP 排序填充，便于巡检定位
                List<(string Subnet, List<LanScanEntry> Hosts)> groups = LanScanner.GroupBySubnet(found, networks);
                foreach (var group in groups)
                {
                    AppendLog("── " + group.Subnet + " ──");
                    foreach (LanScanEntry entry in group.Hosts)
                    {
                        AppendLog("  OK " + entry.DisplayLine);
                    }
                }

                // 合并进主机列表：保留原有行（原顺序），新增行按网段+IP 排序追加，去重；
                // 带 DNS 名显示为 “IP (名称)” 便于辨认，采集时自动剥离注释。
                // 默认排除仅 ARP 缓存判定的主机（可能为已关机残留，误采会拖慢采集并污染台账）
                existingCount = Hosts().Count;
                arpOnlyCount = found.Count(x => x.IsArpOnly);
                List<string> merged = LanScanner.MergeHostLines(Hosts(), groups, includeArpOnly: false);
                mergedCount = merged.Count;
                txtHosts.Text = string.Join("\n", merged);
                if (arpOnlyCount > 0)
                {
                    AppendLog($"已跳过 {arpOnlyCount} 台 ARP 缓存补充主机（未回应 Ping，可能为离线残留，未加入采集队列）。");
                }

                string arpNote = arpOnlyCount > 0 ? $"（其中 {arpOnlyCount} 台 ARP 缓存补充未加入）" : string.Empty;
                lblStatus.Text = $"扫描完成：{groups.Count} 个网段，发现 {found.Count} 台在线主机{arpNote}，主机列表已更新（共 {mergedCount} 行）";
            }
            catch (OperationCanceledException)
            {
                AppendLog("扫描已取消。");
            }
            catch (Exception ex)
            {
                MessageBox.Show("扫描失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnScanLan.IsEnabled = true;
                btnTest.IsEnabled = true;
                btnPreCheck.IsEnabled = true;
                btnCollect.IsEnabled = true;
                btnCancel.IsEnabled = false;
                _scanCts?.Dispose();
                _scanCts = null;
            }

            int newlyAdded = mergedCount - existingCount;
            if (newlyAdded > 0 &&
                MessageBox.Show($"扫描到 {newlyAdded} 台在线主机，已填入主机列表。\n是否立即对全部主机执行「资产采集」？\n（WMI 逐台采集并填入下方结果表格，失败的会提示原因）",
                    "扫描完成", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                BtnCollect_Click(sender, e);
            }
        }

        // ==================== 测试 / 预检 ====================

        private async void BtnTest_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            string? host = Hosts().FirstOrDefault();
            if (string.IsNullOrWhiteSpace(host))
            {
                MessageBox.Show("请先输入主机或 IP 地址！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnTest.IsEnabled = false;
            try
            {
                MachineDiscoveryResult result = await AssetDiscoveryService.TestConnectionWithTimeoutAsync(host, BuildCredentials());
                MessageBox.Show(result.Success ? "连接成功！" : "连接失败：" + result.ErrorMessage,
                    "连接测试", MessageBoxButton.OK, result.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "连接测试", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnTest.IsEnabled = true;
            }
        }

        private async void BtnPreCheck_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            List<string> hosts = Hosts();
            if (hosts.Count == 0)
            {
                MessageBox.Show("请先输入至少一个主机或 IP 地址！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnPreCheck.IsEnabled = false;
            btnCollect.IsEnabled = false;
            btnTest.IsEnabled = false;
            txtLog.Clear();

            try
            {
                // P2-B3 四探针分离预检：Ping / TCP 135 / WMI 连接 / WMI 查询权限 各自独立判定
                List<HostProbeResult> results = new();
                using (SemaphoreSlim semaphore = new SemaphoreSlim(_maxConcurrency))
                {
                    List<Task> tasks = hosts.Select(host => Task.Run(async () =>
                    {
                        await semaphore.WaitAsync();
                        try
                        {
                            HostProbeResult probe = await AssetDiscoveryService.ProbeHostAsync(host, BuildCredentials());
                            lock (results) results.Add(probe);
                        }
                        finally { semaphore.Release(); }
                    })).ToList();
                    await Task.WhenAll(tasks);
                }

                foreach (HostProbeResult p in results.OrderBy(x => x.Host, StringComparer.OrdinalIgnoreCase))
                {
                    AppendLog(AssetDiscoveryService.BuildProbeLine(p));
                }
                int healthy = results.Count(x => x.IsHealthy);
                lblStatus.Text = $"预检完成：{healthy} 台正常，{results.Count - healthy} 台异常（Ping / TCP 135 / WMI / 权限 四探针）";
            }
            catch (Exception ex)
            {
                lblStatus.Text = "预检异常：" + ex.Message;
            }
            finally
            {
                btnPreCheck.IsEnabled = true;
                btnCollect.IsEnabled = true;
                btnTest.IsEnabled = true;
            }
        }



        // ==================== 采集 ====================

        private async void BtnCollect_Click(object sender, RoutedEventArgs e)
        {
            List<string> hosts = Hosts();
            if (hosts.Count == 0)
            {
                MessageBox.Show("请先输入至少一个主机或 IP 地址！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SetCollectingState(true);
            _results.Clear();
            txtLog.Clear();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            DiscoveryCredentials credentials = BuildCredentials();

            // P1-4 采集任务摘要：开始前落一条「进行中」，完成后回填结果（创建失败仅记录日志，不影响采集）
            int taskId = 0;
            try
            {
                taskId = await _assetRepository.CreateDiscoveryTaskAsync(
                    $"资产采集 {DateTime.Now:yyyy-MM-dd HH:mm}（{hosts.Count} 台）", hosts.Count,
                    string.Join(", ", hosts), CurrentUser.RealName ?? "Admin");
            }
            catch (Exception ex)
            {
                AppendLog("采集任务记录创建失败（不影响采集）: " + ex.Message);
            }

            try
            {
                List<MachineDiscoveryResult> collected = await CollectRangeAsync(hosts, credentials, token, BuildCollectOptions());
                foreach (MachineDiscoveryResult r in collected) _results.Add(r);

                await CompareAllAsync();
                UpdateStatBadges();
                AutoFitResultColumns();
                int ok = _results.Count(x => x.Success);
                var failures = AssetDiscoveryService.CountFailures(_results);

                // P1-4 回填任务摘要（已完成/已取消 + 成功/失败计数 + 分类明细）；失败不影响采集主流程
                if (taskId > 0)
                {
                    try
                    {
                        string summary = $"成功 {ok} 台，失败 {_results.Count - ok} 台（RPC不可达 {failures.Rpc} · 离线 {failures.Offline} · 权限不足 {failures.AccessDenied} · 超时 {failures.Timeout} · 其他 {failures.Other}）";
                        string failedHosts = string.Join(", ", _results.Where(x => !x.Success)
                            .Select(x => x.Host).Distinct(StringComparer.OrdinalIgnoreCase));
                        await _assetRepository.CompleteDiscoveryTaskAsync(taskId, ok, _results.Count - ok,
                            token.IsCancellationRequested ? "已取消" : "已完成", summary, failedHosts);
                    }
                    catch (Exception ex)
                    {
                        AppendLog("采集任务记录回填失败（不影响采集）: " + ex.Message);
                    }
                }

                string? reportPath = null;
                try { reportPath = AutoSaveReport(); } catch (Exception ex) { AppendLog("报告自动保存失败: " + ex.Message); }
                string stats = $"RPC不可达 {failures.Rpc} · 离线 {failures.Offline} · 权限不足 {failures.AccessDenied} · 超时 {failures.Timeout} · 其他 {failures.Other}";
                lblStatus.Text = $"采集完成：{ok} 台成功，{_results.Count - ok} 台失败（{stats}）" +
                    (reportPath != null ? $"｜报告已保存：{reportPath}" : string.Empty);
                btnWmiScript.IsEnabled = failures.Rpc > 0;
                SaveSessionLog("collect");
            }
            catch (Exception ex)
            {
                // 未预期异常：记录并继续，保证 finally 恢复 UI 状态（按钮不会永久禁用）
                AppendLog("采集流程异常: " + ex.Message);
                lblStatus.Text = "采集异常：" + ex.Message;
            }
            finally
            {
                // 兜底恢复：SetCollectingState 会把结果相关按钮统一禁用，
                // 这里按结果重新启用（导出 CSV/Excel 此前在任何路径都未启用过，属遗留缺陷一并修复）
                SetCollectingState(false);
                btnImport.IsEnabled = _results.Any(x => x.IsSelected && x.Success);
                btnExportCsv.IsEnabled = _results.Any(x => x.Success);
                btnExportExcel.IsEnabled = _results.Any(x => x.Success);
                _cts?.Dispose();
                _cts = null;
            }
        }

        /// <summary>
        /// 并发采集指定主机列表（共用并发上限/采集模式/取消令牌/日志，供「开始采集」与「重采失败」复用）。
        /// 返回按完成顺序的结果集合；内部已处理取消与单项隔离，不抛异常（采集失败体现在结果里）。
        /// </summary>
        private async Task<List<MachineDiscoveryResult>> CollectRangeAsync(
            List<string> hosts, DiscoveryCredentials credentials, CancellationToken token, CollectOptions options)
        {
            List<MachineDiscoveryResult> collected = new();

            // P3 #2 实时进度条：采集/重采/巡检共用（首次进入时显示并设定总量）
            Dispatcher.BeginInvoke(new Action(() =>
            {
                pgProgress.Visibility = Visibility.Visible;
                pgProgress.Maximum = Math.Max(hosts.Count, 1);
                pgProgress.Value = 0;
                lblProgressText.Text = "0 / " + hosts.Count;
                lblProgressText.Visibility = Visibility.Visible;
            }));

            using (SemaphoreSlim semaphore = new SemaphoreSlim(_maxConcurrency))
            {
                int completed = 0;
                List<Task> tasks = hosts.Select(host => Task.Run(async () =>
                {
                    bool entered = false;
                    try
                    {
                        await semaphore.WaitAsync(token);
                        entered = true;
                        MachineDiscoveryResult result = await AssetDiscoveryService.CollectWithRetryAsync(
                            host, credentials, AppendLog, cancellationToken: token, options: options);
                        // AD 域反查：仅对采集成功且有登录账号的主机发起，离线/失败主机跳过，
                        // 避免为每台不通的主机额外发起 LDAP 查询拖慢批量采集
                        if (result.Success && !string.IsNullOrWhiteSpace(result.OwnerName))
                            await AdDirectoryService.EnrichAsync(result);
                        Dispatcher.Invoke(() => collected.Add(result));
                        int number = Interlocked.Increment(ref completed);
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            pgProgress.Value = number;
                            lblProgressText.Text = number + " / " + hosts.Count;
                            UpdateStatBadges();
                        }));
                        AppendLog((result.Success ? "OK " : "FAIL ") + host + " [" + number + "/" + hosts.Count + "]");
                    }
                    catch (OperationCanceledException) { AppendLog("已取消: " + host); }
                    catch (Exception ex) { AppendLog("失败: " + host + " - " + ex.Message); }
                    finally { if (entered) semaphore.Release(); }
                }, token)).ToList();

                try { await Task.WhenAll(tasks); }
                catch (OperationCanceledException) { AppendLog("采集已取消。"); }
            }

            // 全部结束（含取消）后收起进度条
            Dispatcher.BeginInvoke(new Action(() =>
            {
                pgProgress.Visibility = Visibility.Collapsed;
                lblProgressText.Visibility = Visibility.Collapsed;
                UpdateStatBadges();
            }));
            return collected;
        }

        /// <summary>P2-A1 失败批量重采：只对失败设备重新采集，成功后替换对应结果行</summary>
        private async void BtnRetryFailed_Click(object sender, RoutedEventArgs e)
        {
            List<MachineDiscoveryResult> failed = _results.Where(x => !x.Success).ToList();
            if (failed.Count == 0)
            {
                MessageBox.Show("没有失败设备需要重采。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SetCollectingState(true);
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            DiscoveryCredentials credentials = BuildCredentials();
            try
            {
                List<string> hosts = failed.Select(x => x.Host)
                    .Where(h => !string.IsNullOrWhiteSpace(h))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                AppendLog($"开始重采失败设备：{hosts.Count} 台（并发 {_maxConcurrency}，模式 {_collectMode}）");
                List<MachineDiscoveryResult> collected = await CollectRangeAsync(hosts, credentials, token, BuildCollectOptions());

                // 用新结果替换旧失败行（按主机不区分大小写）；仍失败的行保留最新失败原因
                foreach (MachineDiscoveryResult r in collected)
                {
                    MachineDiscoveryResult? old = _results.FirstOrDefault(x =>
                        string.Equals(x.Host, r.Host, StringComparison.OrdinalIgnoreCase));
                    if (old != null)
                    {
                        _results[_results.IndexOf(old)] = r;
                    }
                    else
                    {
                        _results.Add(r);
                    }
                }

                await CompareAllAsync();
                UpdateStatBadges();
                AutoFitResultColumns();
                int ok = _results.Count(x => x.Success);
                var failures = AssetDiscoveryService.CountFailures(_results);
                string stats = $"RPC不可达 {failures.Rpc} · 离线 {failures.Offline} · 权限不足 {failures.AccessDenied} · 超时 {failures.Timeout} · 其他 {failures.Other}";
                lblStatus.Text = $"重采完成：共 {_results.Count} 台，成功 {ok} 台（{stats}）";
                btnWmiScript.IsEnabled = failures.Rpc > 0;
                SaveSessionLog("retry");
            }
            catch (Exception ex)
            {
                AppendLog("重采流程异常: " + ex.Message);
                lblStatus.Text = "重采异常：" + ex.Message;
            }
            finally
            {
                SetCollectingState(false);
                btnImport.IsEnabled = _results.Any(x => x.IsSelected && x.Success);
                btnExportCsv.IsEnabled = _results.Any(x => x.Success);
                btnExportExcel.IsEnabled = _results.Any(x => x.Success);
                btnRetryFailed.IsEnabled = _results.Any(x => !x.Success);
                _cts?.Dispose();
                _cts = null;
            }
        }

        /// <summary>结果表格列宽自适应：按当前数据最宽内容自动调整（60~380 限幅），用户仍可拖拽列头手动微调</summary>
        private void AutoFitResultColumns()
        {
            if (_results.Count == 0) return;

            // 临时关闭行虚拟化让全部行参与测量，测完恢复；采集结果通常几十~几百行，代价可接受
            bool wasVirtual = dgvResults.EnableRowVirtualization;
            dgvResults.EnableRowVirtualization = false;
            try
            {
                dgvResults.UpdateLayout();
                foreach (DataGridColumn col in dgvResults.Columns)
                {
                    if (col is DataGridCheckBoxColumn)
                    {
                        col.Width = new DataGridLength(45);
                        continue;
                    }
                    col.Width = DataGridLength.Auto;
                    dgvResults.UpdateLayout();
                    double desired = Math.Ceiling(col.ActualWidth) + 12;
                    col.Width = new DataGridLength(Math.Clamp(desired, 60, 380));
                }
            }
            finally
            {
                dgvResults.EnableRowVirtualization = wasVirtual;
                dgvResults.Items.Refresh();
            }
        }

        /// <summary>刷新状态栏统计徽章：总计 / 成功 / RPC不可达 / 离线 / 权限不足 / 超时 / 其他（失败分类计数与报告口径一致）</summary>
        private void UpdateStatBadges()
        {
            int total = _results.Count;
            int ok = _results.Count(x => x.Success);
            var f = AssetDiscoveryService.CountFailures(_results);
            lblBadgeTotal.Text = "总计 " + total;
            lblBadgeOk.Text = "成功 " + ok;
            lblBadgeRpc.Text = "RPC不可达 " + f.Rpc;
            lblBadgeDenied.Text = "权限不足 " + f.AccessDenied;
            lblBadgeTimeout.Text = "超时 " + f.Timeout;
            lblBadgeOther.Text = "其他 " + f.Other;
            lblBadgeOffline.Text = "离线 " + f.Offline;
            bdOfflineBadge.Visibility = f.Offline > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>打开采集结果统计图表（硬盘类型/显示器品牌/设备类型/操作系统/电池健康）</summary>
        private void BtnStats_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            if (_results.Count == 0)
            {
                MessageBox.Show("暂无采集结果，请先执行采集。", "统计", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            new DiscoveryStatsWindow(_results) { Owner = this }.ShowDialog();
        }

        /// <summary>采集完成后自动把完整报告写入日志目录（%LOCALAPPDATA%\ITAssetManager\reports），返回文件路径</summary>
        private string? AutoSaveReport()
        {
            if (_results.Count == 0) return null;
            string dir = DiscoverySettingsStore.ReportsDirectory;
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"asset-report-{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            File.WriteAllText(path, AssetDiscoveryService.BuildReportCsv(_results), new UTF8Encoding(false));
            AppendLog("采集报告已自动保存: " + path);
            return path;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            _cts?.Cancel();
            _scanCts?.Cancel();
            btnCancel.IsEnabled = false;
            AppendLog("已请求取消采集…");
        }

        private void SetCollectingState(bool collecting)
        {
            btnCollect.IsEnabled = !collecting;
            btnCancel.IsEnabled = collecting;
            btnImport.IsEnabled = false;
            btnExportCsv.IsEnabled = false;
            btnExportExcel.IsEnabled = false;
            btnTest.IsEnabled = !collecting;
            btnPreCheck.IsEnabled = !collecting;
            btnScanLan.IsEnabled = !collecting;
            btnRetryFailed.IsEnabled = !collecting && _results.Any(x => !x.Success);
            btnDetail.IsEnabled = !collecting;
            btnHardwareDiff.IsEnabled = !collecting;
        }

        // ==================== 定时巡检 ====================

        private void BtnPatrol_Click(object sender, RoutedEventArgs e)
        {
            if (_patrolStarted)
            {
                StopPatrol();
                return;
            }

            List<string> hosts = Hosts();
            if (hosts.Count == 0)
            {
                MessageBox.Show("主机列表为空，无法启动定时巡检。请先填写目标主机或扫描局域网。",
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int intervalMinutes = LabelToMinutes(ComboText(cmbPatrolInterval));
            _patrolTimer.Interval = TimeSpan.FromMinutes(intervalMinutes);
            _patrolStarted = true;
            btnPatrol.IsEnabled = true;
            txtPatrol.Text = "停止巡检";
            cmbPatrolInterval.IsEnabled = false;
            lblNextRun.Text = "下次巡检：" + DateTime.Now.Add(_patrolTimer.Interval).ToString("HH:mm");
            AppendLog($"[巡检] 定时巡检已启动：每 {intervalMinutes} 分钟巡检 {hosts.Count} 台主机（并发 {_maxConcurrency}，模式 {_collectMode}）。");
            _patrolTimer.Start();

            // 启动后立即执行首次巡检（及时反馈，而非空等一个周期）
            _ = RunPatrolAsync(hosts);
        }

        private void StopPatrol()
        {
            _patrolTimer.Stop();
            _patrolStarted = false;
            _patrolCts?.Cancel();
            txtPatrol.Text = "开始巡检";
            cmbPatrolInterval.IsEnabled = true;
            lblNextRun.Text = string.Empty;
            AppendLog("[巡检] 定时巡检已停止。");
        }

        private void PatrolTimer_Tick(object? sender, EventArgs e)
        {
            // 防重入：上一次巡检未结束则跳过本次；手动采集/扫描进行中也跳过，避免并发 WMI 压力
            if (_patrolRunning || _cts != null || _scanCts != null) return;
            _ = RunPatrolAsync(Hosts());
        }

        /// <summary>
        /// 执行一轮定时巡检：采集主机列表 → 与台账自动比对 → 匹配成功写比对结果与变更履历、
        /// 回填硬件信息；未匹配的新设备只记录不自动入库（避免幽灵资产）；整轮写入 Discovery_Tasks。
        /// 全程 try/catch 兜底，异常不影响后续轮次。
        /// </summary>
        private async Task RunPatrolAsync(List<string> hosts)
        {
            if (hosts.Count == 0 || _patrolRunning) return;
            _patrolRunning = true;
            _patrolCts?.Dispose();
            _patrolCts = new CancellationTokenSource();
            CancellationToken token = _patrolCts.Token;
            int taskId = 0;
            try
            {
                string operatorName = CurrentUser.RealName ?? "Admin";
                taskId = await _assetRepository.CreateDiscoveryTaskAsync(
                    $"定时巡检 {DateTime.Now:yyyy-MM-dd HH:mm}（{hosts.Count} 台）", hosts.Count,
                    string.Join(", ", hosts), operatorName);
                AppendLog($"[巡检] 开始巡检 {hosts.Count} 台（并发 {_maxConcurrency}，模式 {_collectMode}）…");
                List<MachineDiscoveryResult> collected = await CollectRangeAsync(hosts, BuildCredentials(), token, BuildCollectOptions());

                int matched = 0, unmatched = 0, failed = 0;
                foreach (MachineDiscoveryResult r in collected)
                {
                    if (!r.Success) { failed++; continue; }

                    r.CompareResult = await CompareWithLedgerAsync(r);
                    if (r.CompareResult == "新资产" || r.CompareResult.StartsWith("比对失败", StringComparison.Ordinal))
                    {
                        unmatched++;
                        AppendLog($"[巡检] 未匹配台账（新设备候选，不自动入库）: {r.Host}（{r.SwNo}）");
                        continue;
                    }

                    Asset? existing = await _assetRepository.GetAssetByHostKeyAsync(r.HostName, r.HostSN, r.MacAddress)
                        ?? await _assetRepository.GetAssetBySwNoAsync(r.SwNo);
                    if (existing == null) { unmatched++; continue; }

                    matched++;
                    await _assetRepository.ApplyCompareResultAsync(existing.SwNo, r.CompareResult, operatorName);
                    // 新信息替换旧信息：用本次巡检结果更新已有资产（保留人工管理字段），变更明细写入履历
                    await _assetRepository.UpdateAssetFromDiscoveryAsync(existing.SwNo, r, operatorName);
                }

                if (taskId > 0)
                {
                    int ok = collected.Count(x => x.Success);
                    var failures = AssetDiscoveryService.CountFailures(collected);
                    string summary = $"匹配 {matched} 台 · 未匹配 {unmatched} 台 · 失败 {failed} 台（RPC不可达 {failures.Rpc} · 离线 {failures.Offline} · 权限不足 {failures.AccessDenied} · 超时 {failures.Timeout} · 其他 {failures.Other}）";
                    string failedHosts = string.Join(", ", collected.Where(x => !x.Success)
                        .Select(x => x.Host).Distinct(StringComparer.OrdinalIgnoreCase));
                    await _assetRepository.CompleteDiscoveryTaskAsync(taskId, ok, failed,
                        token.IsCancellationRequested ? "已取消" : "已完成", summary, failedHosts);
                }
                AppendLog($"[巡检] 完成：匹配 {matched} 台 · 未匹配 {unmatched} 台 · 失败 {failed} 台。");
                SaveSessionLog("patrol");
            }
            catch (Exception ex)
            {
                AppendLog("[巡检] 异常: " + ex.Message);
            }
            finally
            {
                _patrolRunning = false;
                _patrolCts?.Dispose();
                _patrolCts = null;
                UpdateNextRun();
            }
        }

        private void UpdateNextRun()
        {
            if (!_patrolStarted) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_patrolTimer.IsEnabled)
                {
                    lblNextRun.Text = "下次巡检：" + DateTime.Now.Add(_patrolTimer.Interval).ToString("HH:mm");
                }
            }));
        }

        // ==================== 采集历史 ====================

        /// <summary>打开采集历史窗口；若用户选择重采某次任务的失败主机，载入列表并立即启动采集</summary>
        private void BtnHistory_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            DiscoveryHistoryWindow win = new DiscoveryHistoryWindow { Owner = this };
            win.ShowDialog();
            if (win.RetryHosts != null && win.RetryHosts.Count > 0)
            {
                AppendLog($"[历史] 已载入 {win.RetryHosts.Count} 台失败主机到列表，开始重采…");
                txtHosts.Text = string.Join("\n", win.RetryHosts);
                BtnCollect_Click(sender, e);
            }
        }

        // ==================== 单台详情 ====================

        private void BtnDetail_Click(object sender, RoutedEventArgs e) => ShowDetail();

        private void DgvResults_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // 双击勾选列（多选用）不应弹出详情：沿可视树向上确认是否命中 CheckBox
            if (e.OriginalSource is DependencyObject src && FindVisualParent<CheckBox>(src) != null) return;
            ShowDetail();
        }

        /// <summary>沿可视树向上查找指定类型的祖先元素（null 表示未找到）</summary>
        private static T? FindVisualParent<T>(DependencyObject? node) where T : DependencyObject
        {
            while (node != null)
            {
                if (node is T t) return t;
                node = VisualTreeHelper.GetParent(node);
            }
            return null;
        }

        private void BtnShowDetail_Click(object sender, RoutedEventArgs e) => ShowDetail();

        /// <summary>打开当前选中行的单台采集详情（全字段 + 失败原因 + 台账比对 + 软件清单）</summary>
        private void ShowDetail()
        {
            if (dgvResults.SelectedItem is not MachineDiscoveryResult result)
            {
                MessageBox.Show("请先选择一条采集结果记录。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            new MachineDetailWindow(result) { Owner = this }.ShowDialog();
        }

        private void BtnHardwareDiff_Click(object sender, RoutedEventArgs e) => ShowHardwareDiff();
        private void BtnShowHardwareDiff_Click(object sender, RoutedEventArgs e) => ShowHardwareDiff();

        /// <summary>
        /// 打开「硬件变更明细」：台账历史值 vs 本次采集值 逐字段对比（内存/硬盘序列号/显卡/CPU/OS），
        /// 类似 Git diff 旧值→新值视图。仅采集成功的记录有意义（失败行无硬件数据）。
        /// </summary>
        private void ShowHardwareDiff()
        {
            if (dgvResults.SelectedItem is not MachineDiscoveryResult result)
            {
                MessageBox.Show("请先选择一条采集结果记录。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (!result.Success)
            {
                MessageBox.Show("采集失败的记录无硬件数据可比对。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            new HardwareDiffWindow(result) { Owner = this }.ShowDialog();
        }

        /// <summary>与台账比对：新机 / 配置变化 / 一致</summary>
        private async Task CompareAllAsync()
        {
            foreach (MachineDiscoveryResult result in _results.Where(x => x.Success))
            {
                result.CompareResult = await CompareWithLedgerAsync(result);
            }
            dgvResults.Items.Refresh();
        }

        private async Task<string> CompareWithLedgerAsync(MachineDiscoveryResult result)
        {
            try
            {
                // 优先按机器身份（序列号→主机名）匹配存量资产：同一台机器可能已在台账中但资产编号不同，
                // 若只按 SW_No（默认=主机名）查会误报“新资产”；未命中再回退按资产编号查。
                // 与导入去重（GetAssetByHostKeyAsync）口径一致，比对结果直接对应用户最终操作的那条存量记录。
                Asset? old = await _assetRepository.GetAssetByHostKeyAsync(result.HostName, result.HostSN, result.MacAddress)
                    ?? await _assetRepository.GetAssetBySwNoAsync(result.SwNo);
                if (old == null)
                {
                    result.HardwareChange = string.Empty;
                    return "新资产";
                }
                List<string> changes = new();
                AddChange(changes, "序列号", old.HostSN, result.HostSN);
                AddChange(changes, "品牌", old.Brand, result.Brand);
                AddChange(changes, "型号", old.Model, result.Model);
                AddChange(changes, "CPU", old.Processor, result.Processor);
                AddChange(changes, "内存", old.RAM, result.RAM);
                AddChange(changes, "硬盘", old.HardDisk, result.HardDisk);
                AddChange(changes, "操作系统", old.OS, result.OS);
                AddChange(changes, "负责人", old.OwnerName, result.OwnerName);

                // —— 硬件变更比对（资产防盗/盘点）：内存减少 / 硬盘序列号变更 / 显卡被拔除 ——
                List<string> hardwareChanges = AssetDiscoveryService.BuildHardwareDiff(
                    old.RAM, result.RAM,
                    old.DiskSerials, result.DiskSerials,
                    old.VideoController, result.VideoController);
                result.HardwareChange = hardwareChanges.Count > 0
                    ? "🚨 " + string.Join("；", hardwareChanges)
                    : string.Empty;
                if (hardwareChanges.Count > 0)
                {
                    changes.Add("硬件变更(" + string.Join("; ", hardwareChanges) + ")");
                }

                // 纯逻辑摘要（可单测）：序列号变更→疑似换机，其余→配置变化，无差异→与台账一致
                return AssetDiscoveryService.BuildCompareSummary(changes);
            }
            catch (Exception ex)
            {
                result.HardwareChange = string.Empty;
                return "比对失败: " + ex.Message;
            }
        }

        private static void AddChange(List<string> changes, string name, string? oldValue, string? newValue)
        {
            if (!string.Equals((oldValue ?? "").Trim(), (newValue ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
            {
                changes.Add(name + " [" + oldValue + " -> " + newValue + "]");
            }
        }

        // ==================== 选择 / 软件清单 ====================

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (MachineDiscoveryResult r in _results) r.IsSelected = true;
            dgvResults.Items.Refresh();
        }

        private void BtnClearAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (MachineDiscoveryResult r in _results) r.IsSelected = false;
            dgvResults.Items.Refresh();
        }

        private async void BtnShowSoftware_Click(object sender, RoutedEventArgs e)
        {
            if (dgvResults.SelectedItem is not MachineDiscoveryResult result) return;

            // 优先展示本次采集到的软件；已入库资产回退查库
            List<SoftwareInfo> software = result.Software.Count > 0
                ? result.Software
                : await _softwareRepository.GetSoftwareBySwNoAsync(result.SwNo);
            if (software.Count == 0)
            {
                MessageBox.Show("该资产暂无已入库的软件记录。", "软件清单", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            new SoftwareListWindow(result.SwNo, software) { Owner = this }.ShowDialog();
        }

        // ==================== 导入台账 ====================

        private async void BtnImport_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            List<MachineDiscoveryResult> selected = _results.Where(x => x.IsSelected && x.Success).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请至少勾选一条采集成功的记录！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 同批结果按机器身份（序列号→主机名→IP）归一化去重：同一台机器多 IP 只入库一次
            List<MachineDiscoveryResult> distinct = selected
                .GroupBy(x => x.MachineKey, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();
            if (distinct.Count < selected.Count)
            {
                AppendLog($"检测到 {selected.Count - distinct.Count} 条重复机器记录（同一台机器多个 IP），已自动去重，实际入库 {distinct.Count} 台。");
            }

            btnImport.IsEnabled = false;
            int added = 0, updated = 0, failed = 0;
            try
            {
                foreach (MachineDiscoveryResult result in distinct)
                {
                    // 逐台隔离：单台失败（如 IP 超长截断、网络中断）只记日志并继续下一台，不卡死整批
                    try
                    {
                        if (await _assetRepository.IsSwNoExistsAsync(result.SwNo))
                        {
                            // 台账已有同编号资产：用本次采集结果更新（新信息替换旧信息，保留人工管理字段）
                            string? changeSummary = await _assetRepository.UpdateAssetFromDiscoveryAsync(result.SwNo, result, CurrentUser.RealName ?? "Admin");
                            // 比对结果落库 + 配置变化/疑似换机时写变更履历（P0-1，防重复日志）
                            await _assetRepository.ApplyCompareResultAsync(result.SwNo, result.CompareResult, CurrentUser.RealName ?? "Admin");
                            if (changeSummary != null) { updated++; }
                            else { AppendLog($"跳过 {result.Host}（{result.SwNo}）：台账记录不存在或已删除"); }
                            continue;
                        }

                        // 台账中已存在同一台机器（序列号/主机名相同、资产编号不同）→ 不重复建资产，用本次采集结果更新已有资产
                        Asset? existing = await _assetRepository.GetAssetByHostKeyAsync(result.HostName, result.HostSN, result.MacAddress);
                        if (existing != null)
                        {
                            string? changeSummary = await _assetRepository.UpdateAssetFromDiscoveryAsync(existing.SwNo, result, CurrentUser.RealName ?? "Admin");
                            // 比对结果落库到台账已有资产 + 配置变化/疑似换机时写变更履历（P0-1）
                            await _assetRepository.ApplyCompareResultAsync(existing.SwNo, result.CompareResult, CurrentUser.RealName ?? "Admin");
                            if (changeSummary != null) { updated++; }
                            else { AppendLog($"跳过 {result.Host}：台账资产 {existing.SwNo} 不存在或已删除"); }
                            continue;
                        }

                        // 资产主表 + 软件清单在同一事务内入库，任一步失败整体回滚
                        bool ok = await _assetRepository.AddAssetWithSoftwareAsync(new Asset
                        {
                            SwNo = result.SwNo,
                            // AD 反查出的厂区/部门/负责人优先级高于手动填写：自动补全，免去重复录入
                            Site = !string.IsNullOrEmpty(result.AdSite) ? result.AdSite : txtSite.Text.Trim(),
                            Department = result.AdDepartment,
                            DeviceType = result.DeviceType,
                            Brand = result.Brand,
                            Model = result.Model,
                            OwnerName = !string.IsNullOrEmpty(result.AdDisplayName) ? result.AdDisplayName : result.OwnerName,
                            HostSN = result.HostSN,
                            HostName = result.HostName,
                            Processor = result.Processor,
                            RAM = result.RAM,
                            HardDisk = result.HardDisk,
                            OS = result.OS,
                            Antivirus = result.Antivirus,
                            IPAddress = result.IPAddress,
                            MacAddress = result.MacAddress,
                            DiskType = result.DiskInterfaceType,
                            Monitor = result.Monitor,
                            Battery = result.BatteryHealth,
                            LastBoot = result.LastBootTime,
                            DiskSerials = result.DiskSerials,
                            VideoController = result.VideoController,
                            BuyDate = string.Empty,
                            // 新采集设备默认「闲置」：未分配负责人/部门，规避“在用必填人/部门”不变量；与网络扫描入库默认口径一致
                            Status = AssetStatus.InStock
                        }, result.Software, CurrentUser.RealName ?? "Admin");

                        if (!ok) { failed++; continue; }
                        added++;
                        // 新资产：比对结果为“新资产”，ApplyCompareResultAsync 不会写变更履历（入库日志由 AddAssetWithSoftwareAsync 写）
                        await _assetRepository.ApplyCompareResultAsync(result.SwNo, result.CompareResult, CurrentUser.RealName ?? "Admin");
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        AppendLog($"入库失败 {result.Host}（{result.SwNo}）：{ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "导入失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnImport.IsEnabled = _results.Any(x => x.IsSelected && x.Success);
                lblStatus.Text = $"导入结果：新增 {added} · 更新 {updated} · 失败 {failed}";
                UpdateStatBadges();
            }
        }

        // ==================== 导出 ====================

        private List<MachineDiscoveryResult> ExportRows()
        {
            List<MachineDiscoveryResult> rows = _results.Where(x => x.Success).ToList();
            if (rows.Count == 0)
            {
                MessageBox.Show("没有可导出的成功结果。", "导出", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            return rows;
        }

        private static readonly string[] ExportHeaders =
        {
            "主机", "资产编号", "设备类型", "品牌", "型号", "序列号", "主机名",
            "CPU", "内存", "硬盘", "操作系统", "防毒软件", "负责人", "软件数"
        };

        private static readonly (string Header, Func<MachineDiscoveryResult, string> Get)[] ExportColumns =
        {
            ("主机", r => r.Host), ("资产编号", r => r.SwNo), ("设备类型", r => r.DeviceType),
            ("品牌", r => r.Brand), ("型号", r => r.Model), ("序列号", r => r.HostSN),
            ("主机名", r => r.HostName), ("IP 地址", r => r.IPAddress), ("MAC 地址", r => r.MacAddress),
            ("CPU", r => r.Processor), ("内存", r => r.RAM), ("硬盘", r => r.HardDisk),
            ("硬盘类型", r => r.DiskInterfaceType), ("操作系统", r => r.OS), ("上次开机", r => r.LastBootTime),
            ("防毒软件", r => r.Antivirus), ("安全基线", r => r.SecurityBaseline), ("电池", r => r.BatteryHealth), ("显示器", r => r.Monitor),
            ("硬件变更", r => r.HardwareChange), ("负责人", r => r.OwnerName), ("软件数", r => r.SoftwareCount.ToString())
        };

        private void BtnExportCsv_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            List<MachineDiscoveryResult> rows = ExportRows();
            if (rows.Count == 0) return;

            SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"asset-discovery-{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                // 流式逐行写出（避免大量主机在内存里拼巨字符串）
                using (StreamWriter sw = new StreamWriter(dialog.FileName, false, new UTF8Encoding(false)))
                {
                    sw.WriteLine(string.Join(",", ExportColumns.Select(c => CsvEscape(c.Header))));
                    foreach (MachineDiscoveryResult row in rows)
                    {
                        sw.WriteLine(string.Join(",", ExportColumns.Select(c => CsvEscape(c.Get(row)))));
                    }
                }
                MessageBox.Show("CSV 导出成功。", "导出", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExportExcel_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            List<MachineDiscoveryResult> rows = ExportRows();
            if (rows.Count == 0) return;

            SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "Excel 文件 (*.xlsx)|*.xlsx",
                FileName = $"asset-discovery-{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                using XLWorkbook workbook = new XLWorkbook();
                IXLWorksheet sheet = workbook.Worksheets.Add("Discovery");
                for (int c = 0; c < ExportColumns.Length; c++)
                {
                    sheet.Cell(1, c + 1).Value = ExportColumns[c].Header;
                    sheet.Cell(1, c + 1).Style.Font.Bold = true;
                }
                for (int r = 0; r < rows.Count; r++)
                {
                    for (int c = 0; c < ExportColumns.Length; c++)
                    {
                        sheet.Cell(r + 2, c + 1).Value = ExportColumns[c].Get(rows[r]);
                    }
                }
                sheet.SheetView.FreezeRows(1);
                sheet.Columns().AdjustToContents();
                workbook.SaveAs(dialog.FileName);
                MessageBox.Show("Excel 导出成功。", "导出", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>导出完整报告：包含全部主机（成功+失败），列有主机/主机名/在线状态/比对结果/失败原因。</summary>
        private void BtnExportReport_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            if (_results.Count == 0)
            {
                MessageBox.Show("暂无采集结果，请先执行采集。", "导出报告", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"asset-report-{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                // 流式逐行写出（避免大量主机在内存里拼巨字符串）
                using (StreamWriter sw = new StreamWriter(dialog.FileName, false, new UTF8Encoding(false)))
                {
                    sw.WriteLine(string.Join(",", AssetDiscoveryService.ReportHeaders.Select(CsvEscape)));
                    foreach (MachineDiscoveryResult row in _results.OrderBy(x => x.Host))
                    {
                        sw.WriteLine(string.Join(",", AssetDiscoveryService.BuildReportRow(row).Select(CsvEscape)));
                    }
                }
                MessageBox.Show("报告已导出（含失败主机与原因）。", "导出报告", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>生成「目标机 WMI 放行」批处理脚本：筛选 RPC 不可达主机，可下发到目标机执行</summary>
        private async void BtnWmiScript_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            string script = AssetDiscoveryService.BuildWmiEnableScript(_results);
            if (script.Length == 0)
            {
                MessageBox.Show("当前结果中没有 RPC 不可达（需放行 WMI）的主机。", "生成 WMI 放行脚本",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "批处理脚本 (*.bat)|*.bat",
                FileName = $"wmi-enable-{DateTime.Now:yyyyMMdd_HHmmss}.bat"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                File.WriteAllText(dialog.FileName, script, AssetDiscoveryService.WmiScriptEncoding);
                AppendLog("WMI 放行脚本已生成: " + dialog.FileName);

                // P3-2 WMI 脚本执行审计：记录谁/何时/对哪些主机生成了脚本及保存路径（失败仅记日志，不影响主流程）
                try
                {
                    List<string> hosts = AssetDiscoveryService.GetRpcFailedHosts(_results);
                    await _assetRepository.CreateWmiScriptLogAsync("导出", hosts.Count, string.Join(", ", hosts),
                        dialog.FileName, CurrentUser.RealName ?? "Admin");
                    AppendLog($"已记录脚本审计：{hosts.Count} 台主机（可在「脚本审计」窗口查看/标记已执行）");
                }
                catch (Exception logEx)
                {
                    AppendLog("脚本审计记录写入失败（不影响生成）: " + logEx.Message);
                }

                MessageBox.Show("WMI 放行脚本已生成。\n方式一：把脚本复制到目标机右键以管理员身份运行；\n方式二：本机安装 PsExec 后取消脚本内注释批量下发。\n\n生成记录已写入审计，在目标机执行后请到「脚本审计」窗口标记已执行。",
                    "生成 WMI 放行脚本", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "生成失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>P3-2 打开 WMI 脚本审计记录窗口（生成/导出/执行回填）</summary>
        private void BtnWmiScriptAudit_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            new WmiScriptAuditWindow() { Owner = this }.ShowDialog();
        }

        // ==================== AD 域同步 ====================

        /// <summary>从 AD 域同步：按厂区 OU 树形勾选计算机，确定后合并进主机列表</summary>
        private void BtnAdSync_Click(object sender, RoutedEventArgs e)
        {
            ClosePopups();
            AdOuSyncWindow win = new AdOuSyncWindow { Owner = this };
            if (win.ShowDialog() == true && win.SelectedHosts != null && win.SelectedHosts.Count > 0)
            {
                HashSet<string> lines = new HashSet<string>(Hosts(), StringComparer.OrdinalIgnoreCase);
                foreach (string host in win.SelectedHosts)
                {
                    if (!string.IsNullOrWhiteSpace(host)) lines.Add(host.Trim());
                }
                txtHosts.Text = string.Join("\n", lines);
                AppendLog($"已从 AD 域同步 {win.SelectedHosts.Count} 台计算机到主机列表（按 OU 勾选）。");
                lblStatus.Text = $"AD 同步完成：主机列表共 {lines.Count} 台。";
            }
        }

        /// <summary>RFC4180 转义 + Excel 公式注入防护（统一走 CsvUtils，可单元测试）</summary>
        private static string CsvEscape(string value) => CsvUtils.Escape(value);

        // ==================== 日志 ====================

        /// <summary>
        /// 采集会话日志落盘（P3 #26）：每次采集/重采/巡检结束，把窗口日志全量写入 Logs\目录一份独立文件，
        /// 供事后追溯逐台成败/重试/比对明细（error.log 只记异常，本文件记过程）。落盘失败不影响主流程。
        /// </summary>
        private void SaveSessionLog(string kind)
        {
            try
            {
                string header = $"会话时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}｜采集模式：{_collectMode}｜并发：{_maxConcurrency}\n";
                string? path = AppLogger.WriteSessionLog(kind, header + txtLog.Text);
                if (path != null)
                {
                    AppendLog($"[日志] 采集会话日志已保存：{path}");
                }
            }
            catch { /* 日志落盘失败不影响主流程 */ }
        }

        private void AppendLog(string line)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => AppendLog(line)));
                return;
            }
            if (txtLog.Text.Length > 20000) txtLog.Clear();
            txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss ") + line + Environment.NewLine);
            txtLog.ScrollToEnd();
        }

        /// <summary>日志栏抽屉式展开/收起：默认单行（28px），展开 120px。</summary>
        private void BtnToggleLog_Click(object sender, RoutedEventArgs e)
        {
            bool expanded = txtLog.Height > 40;
            if (expanded)
            {
                txtLog.Height = 28;
                btnToggleLog.Content = "展开日志 ▲";
            }
            else
            {
                txtLog.Height = 120;
                btnToggleLog.Content = "收起日志 ▼";
            }
            txtLog.ScrollToEnd();
        }

        /// <summary>清空当前窗口采集日志（不影响已落盘的会话日志文件）。</summary>
        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            txtLog.Clear();
        }
    }
}
```

## File: ITAssetManager.Wpf/DhcpLeaseWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.DhcpLeaseWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="从 DHCP 租约导入在线目标" Height="460" Width="420"
        WindowStartupLocation="CenterOwner" ResizeMode="NoResize">
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>

        <StackPanel Orientation="Horizontal" Margin="0,0,0,8">
            <TextBlock Text="DHCP 服务器：" VerticalAlignment="Center" Margin="0,0,6,0" />
            <TextBox x:Name="txtServer" Width="150" VerticalAlignment="Center" />
            <TextBlock Text="作用域(可选)：" VerticalAlignment="Center" Margin="12,0,6,0" />
            <TextBox x:Name="txtScope" Width="110" VerticalAlignment="Center" />
            <Button x:Name="btnFetch" Content="获取租约" Click="BtnFetch_Click"
                    Padding="10,4" Margin="12,0,0,0" IsEnabled="True" />
        </StackPanel>

        <TextBlock x:Name="lblStatus" Grid.Row="1" Margin="0,0,0,6" Text="填写 DHCP 服务器后点击「获取租约」。"
                   TextWrapping="Wrap" Foreground="#888" />

        <Border Grid.Row="2" BorderBrush="#DDD" BorderThickness="1" CornerRadius="6">
            <Grid>
                <ListBox x:Name="lstIps" Margin="4" BorderThickness="0" />
                <TextBlock x:Name="lblEmpty" Text="（暂无租约数据）" HorizontalAlignment="Center"
                           VerticalAlignment="Center" Foreground="#AAA" IsHitTestVisible="False" />
            </Grid>
        </Border>

        <StackPanel Grid.Row="3" Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,10,0,0">
            <Button x:Name="btnSelectAll" Content="全选/取消" Click="BtnSelectAll_Click"
                    Padding="10,5" Margin="0,0,8,0" />
            <Button x:Name="btnOk" Content="填入主机列表" Click="BtnOk_Click"
                    Padding="12,5" Margin="0,0,8,0" IsDefault="True" />
            <Button x:Name="btnCancel" Content="取消" Click="BtnCancel_Click"
                    Padding="12,5" IsCancel="True" />
        </StackPanel>
    </Grid>
</Window>
```

## File: ITAssetManager.Wpf/DhcpLeaseWindow.xaml.cs
```csharp
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace ITAssetManager.Wpf
{
    public partial class DhcpLeaseWindow : Window
    {
        public List<string> SelectedIps { get; private set; } = new List<string>();

        private readonly ObservableCollection<DhcpLeaseItem> _items = new ObservableCollection<DhcpLeaseItem>();

        public DhcpLeaseWindow()
        {
            InitializeComponent();
            lstIps.ItemsSource = _items;
        }

        private async void BtnFetch_Click(object sender, RoutedEventArgs e)
        {
            btnFetch.IsEnabled = false;
            lblStatus.Text = "正在读取 DHCP 活跃租约，请稍候…";
            lblStatus.Foreground = System.Windows.Media.Brushes.Gray;
            lstIps.Items.Refresh();

            (List<string> ips, string? error) = await DhcpService.GetActiveLeaseIpsAsync(txtServer.Text, txtScope.Text);

            btnFetch.IsEnabled = true;

            if (error != null)
            {
                lblStatus.Text = error;
                lblStatus.Foreground = System.Windows.Media.Brushes.Red;
                _items.Clear();
                lblEmpty.Visibility = Visibility.Visible;
                return;
            }

            _items.Clear();
            foreach (string ip in ips)
                _items.Add(new DhcpLeaseItem { Ip = ip, IsChecked = true });

            lblEmpty.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            lblStatus.Text = $"共读取 {_items.Count} 个活跃租约 IP（默认全选，可取消勾选）。";
            lblStatus.Foreground = System.Windows.Media.Brushes.Green;
        }

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            bool allChecked = _items.All(i => i.IsChecked);
            foreach (DhcpLeaseItem item in _items)
                item.IsChecked = !allChecked;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            SelectedIps = _items.Where(i => i.IsChecked).Select(i => i.Ip).ToList();
            if (SelectedIps.Count == 0)
            {
                MessageBox.Show("请至少勾选一个租约 IP。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    public class DhcpLeaseItem : INotifyPropertyChanged
    {
        private bool _isChecked;
        public string Ip { get; set; } = string.Empty;
        public bool IsChecked
        {
            get => _isChecked;
            set { _isChecked = value; OnPropertyChanged(nameof(IsChecked)); }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string name)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
```

## File: ITAssetManager.Wpf/DhcpService.cs
```csharp
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// DHCP 租约读取服务：通过 PowerShell 的 DHCP Server 模块（Get-DhcpServerv4Lease / Get-DhcpServerv4Scope）
    /// 读取指定 DHCP 服务器/作用域下的活跃租约 IP，供“从 DHCP 租约导入在线目标”一键并发采集。
    /// 全程 async/await + 重定向标准输出，不阻塞 UI 线程；PowerShell 不可用或权限不足时返回错误文本。
    /// </summary>
    public static class DhcpService
    {
        /// <summary>
        /// 读取活跃租约 IP。
        /// </summary>
        /// <param name="server">DHCP 服务器 IP 或主机名</param>
        /// <param name="scope">作用域 ID（如 192.168.1.0）；为空则遍历该服务器全部作用域</param>
        /// <returns>活跃租约 IP 列表；失败时 Ips 为空且 Error 携带原因</returns>
        public static async Task<(List<string> Ips, string? Error)> GetActiveLeaseIpsAsync(string server, string? scope = null)
        {
            List<string> ips = new List<string>();
            if (string.IsNullOrWhiteSpace(server))
                return (ips, "请填写 DHCP 服务器地址。");

            string script = BuildScript(server.Trim(), string.IsNullOrWhiteSpace(scope) ? null : scope.Trim());

            string? tempFile = null;
            try
            {
                tempFile = Path.Combine(Path.GetTempPath(), "itam_dhcp_" + Guid.NewGuid().ToString("N") + ".ps1");
                await File.WriteAllTextAsync(tempFile, script);

                string output = await RunPowerShellFileAsync(tempFile);
                foreach (string line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string ip = line.Trim().Trim('"');
                    if (ip.Length == 0) continue;
                    // 仅保留形如 IPv4 的行，过滤 PowerShell 噪声
                    if (System.Text.RegularExpressions.Regex.IsMatch(ip, @"^\d{1,3}(\.\d{1,3}){3}$"))
                        ips.Add(ip);
                }
                ips = new List<string>(new HashSet<string>(ips, StringComparer.OrdinalIgnoreCase));
                return (ips, null);
            }
            catch (Exception ex)
            {
                return (ips, "DHCP 读取失败：" + ex.Message);
            }
            finally
            {
                if (tempFile != null)
                {
                    try { File.Delete(tempFile); } catch { }
                }
            }
        }

        private static string BuildScript(string server, string? scope)
        {
            const string filter = "Where-Object { $_.AddressState -eq 'Active' }";
            if (scope == null)
            {
                // 遍历全部作用域
                return "$srv='" + EscapePs(server) + "'\n" +
                       "Get-DhcpServerv4Scope -ComputerName $srv | ForEach-Object {\n" +
                       "  Get-DhcpServerv4Lease -ComputerName $srv -ScopeId $_.ScopeId | " + filter + "\n" +
                       "} | Select-Object -ExpandProperty IPAddress";
            }

            return "Get-DhcpServerv4Lease -ComputerName '" + EscapePs(server) + "' -ScopeId '" + EscapePs(scope) + "' | " +
                   filter + " | Select-Object -ExpandProperty IPAddress";
        }

        private static string EscapePs(string value)
            => (value ?? string.Empty).Replace("'", "''");

        private static async Task<string> RunPowerShellFileAsync(string filePath)
        {
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + filePath + "\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using Process process = new Process { StartInfo = psi, EnableRaisingEvents = true };
            if (!process.Start())
                throw new InvalidOperationException("无法启动 powershell.exe，请确认系统已安装 PowerShell。");

            // 异步读取标准输出与错误，避免死锁
            Task<string> stdOut = process.StandardOutput.ReadToEndAsync();
            Task<string> stdErr = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();

            string err = await stdErr;
            if (process.ExitCode != 0 && !string.IsNullOrWhiteSpace(err))
                throw new InvalidOperationException(err.Trim());
            return await stdOut;
        }
    }
}
```

## File: ITAssetManager.Wpf/DiscoveryHistoryWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.DiscoveryHistoryWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="采集历史" Width="1060" Height="620" MinWidth="800" MinHeight="480"
        WindowStartupLocation="CenterOwner"
        Background="{StaticResource WindowBgBrush}">
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>

        <TextBlock FontSize="{StaticResource FontSizeMedium}" FontWeight="Bold"
                   Foreground="{StaticResource TextBrush}" Margin="0,0,0,12"
                   Text="采集历史（手动采集与定时巡检任务摘要，可回放失败主机重新采集）" />

        <Border Grid.Row="1" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="14">
            <Grid>
                <DataGrid x:Name="dgvTasks" AutoGenerateColumns="False" IsReadOnly="True"
                          SelectionMode="Single" SelectionUnit="FullRow"
                          HeadersVisibility="Column" GridLinesVisibility="Horizontal"
                          HorizontalGridLinesBrush="{StaticResource GridLineBrush}"
                          BorderThickness="0" Background="{StaticResource CardBrush}"
                          CanUserSortColumns="True" EnableRowVirtualization="True"
                          SelectionChanged="DgvTasks_SelectionChanged">
                    <DataGrid.Columns>
                        <DataGridTextColumn Header="任务名称" Binding="{Binding TaskName}" Width="220" />
                        <DataGridTextColumn Header="开始时间" Binding="{Binding StartedAt}" Width="130" />
                        <DataGridTextColumn Header="结束时间" Binding="{Binding FinishedAt}" Width="130" />
                        <DataGridTextColumn Header="状态" Binding="{Binding Status}" Width="70" />
                        <DataGridTextColumn Header="主机数" Binding="{Binding TotalHosts}" Width="60" />
                        <DataGridTextColumn Header="成功" Binding="{Binding SuccessCount}" Width="55" />
                        <DataGridTextColumn Header="失败" Binding="{Binding FailedCount}" Width="55" />
                        <DataGridTextColumn Header="操作人" Binding="{Binding Operator}" Width="90" />
                        <DataGridTextColumn Header="摘要" Binding="{Binding Summary}" Width="*" MaxWidth="420" />
                    </DataGrid.Columns>
                </DataGrid>
                <TextBlock Style="{StaticResource EmptyHint}" Text="暂无采集历史（开始采集或定时巡检后自动记录）"
                           Visibility="{Binding Items.Count, ElementName=dgvTasks, Converter={StaticResource CountToVis}}" />
            </Grid>
        </Border>

        <Border Grid.Row="2" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="14" Padding="12,10" Margin="0,10,0,0">
            <Grid>
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="*" />
                    <ColumnDefinition Width="*" />
                </Grid.ColumnDefinitions>
                <StackPanel Grid.Column="0" Margin="0,0,10,0">
                    <TextBlock Text="总主机列表" FontSize="{StaticResource FontSizeSmall}" FontWeight="Bold"
                               Foreground="{StaticResource TextBrush}" />
                    <TextBlock x:Name="lblHostsTotal" FontSize="{StaticResource FontSizeTiny}"
                               Foreground="{StaticResource MutedTextBrush}" TextWrapping="Wrap" Margin="0,4,0,0"
                               Text="选择任务后显示" />
                </StackPanel>
                <StackPanel Grid.Column="1">
                    <TextBlock Text="失败主机" FontSize="{StaticResource FontSizeSmall}" FontWeight="Bold"
                               Foreground="{StaticResource TextBrush}" />
                    <TextBlock x:Name="lblHostsFailed" FontSize="{StaticResource FontSizeTiny}"
                               Foreground="{StaticResource FailureRpcFgBrush}" TextWrapping="Wrap" Margin="0,4,0,0"
                               Text="选择任务后显示" />
                </StackPanel>
            </Grid>
        </Border>

        <StackPanel Grid.Row="3" Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,12,0,0">
            <Button x:Name="btnRetry" Content="重采选中任务失败主机" Style="{StaticResource PrimaryButton}"
                    Padding="12,6" Margin="0,0,10,0" Click="BtnRetry_Click" />
            <Button Content="关闭" Width="90" Height="34" Style="{StaticResource SecondaryButton}"
                    Click="BtnClose_Click" />
        </StackPanel>
    </Grid>
</Window>
```

## File: ITAssetManager.Wpf/DiscoveryHistoryWindow.xaml.cs
```csharp
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Windows;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 采集历史窗口（P3）：展示 Discovery_Tasks 任务列表（手动采集 + 定时巡检），
    /// 选中任务显示 总主机/失败主机 明细；「重采选中任务失败主机」把失败列表回传给主窗口
    /// （通过 RetryHosts 属性），由资产收集窗口载入主机列表并启动采集。
    /// </summary>
    public partial class DiscoveryHistoryWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly ObservableCollection<DiscoveryTaskRow> _rows = new();

        /// <summary>用户选择重采的失败主机列表；未选择时为 null</summary>
        public List<string>? RetryHosts { get; private set; }

        public DiscoveryHistoryWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            dgvTasks.ItemsSource = _rows;
            Loaded += async (_, _) => await ReloadAsync();
        }

        private async System.Threading.Tasks.Task ReloadAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetDiscoveryTasksAsync();
                _rows.Clear();
                if (dt != null)
                {
                    foreach (DataRow r in dt.Rows)
                    {
                        _rows.Add(new DiscoveryTaskRow
                        {
                            TaskId = Convert.ToInt32(r["Task_ID"]),
                            TaskName = r["Task_Name"]?.ToString() ?? "",
                            StartedAt = Convert.ToDateTime(r["Started_At"]).ToString("yyyy-MM-dd HH:mm"),
                            FinishedAt = r["Finished_At"] == DBNull.Value
                                ? ""
                                : Convert.ToDateTime(r["Finished_At"]).ToString("yyyy-MM-dd HH:mm"),
                            Status = r["Status"]?.ToString() ?? "",
                            TotalHosts = Convert.ToInt32(r["Total_Hosts"]),
                            SuccessCount = Convert.ToInt32(r["Success_Count"]),
                            FailedCount = Convert.ToInt32(r["Failed_Count"]),
                            Operator = r["Operator"]?.ToString() ?? "",
                            Summary = r["Summary"]?.ToString() ?? "",
                            HostsTotal = r["Hosts_Total"]?.ToString() ?? "",
                            HostsFailed = r["Hosts_Failed"]?.ToString() ?? ""
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载采集历史失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DgvTasks_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (dgvTasks.SelectedItem is not DiscoveryTaskRow row) return;
            lblHostsTotal.Text = string.IsNullOrWhiteSpace(row.HostsTotal) ? "—" : row.HostsTotal;
            lblHostsFailed.Text = string.IsNullOrWhiteSpace(row.HostsFailed) ? "—" : row.HostsFailed;
        }

        private async void BtnRetry_Click(object sender, RoutedEventArgs e)
        {
            if (dgvTasks.SelectedItem is not DiscoveryTaskRow row)
            {
                MessageBox.Show("请先选择一条采集任务。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (string.IsNullOrWhiteSpace(row.HostsFailed))
            {
                MessageBox.Show("该任务没有失败主机（或未记录失败列表）。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            List<string> hosts = row.HostsFailed
                .Split(new[] { ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(h => h.Trim())
                .Where(h => h.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (hosts.Count == 0)
            {
                MessageBox.Show("未解析到可重采的主机。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            RetryHosts = hosts;
            Close();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }

    /// <summary>采集任务展示行（DataRow → 可绑定对象，含 Task_ID 供操作）</summary>
    public class DiscoveryTaskRow
    {
        public int TaskId { get; set; }
        public string TaskName { get; set; } = "";
        public string StartedAt { get; set; } = "";
        public string FinishedAt { get; set; } = "";
        public string Status { get; set; } = "";
        public int TotalHosts { get; set; }
        public int SuccessCount { get; set; }
        public int FailedCount { get; set; }
        public string Operator { get; set; } = "";
        public string Summary { get; set; } = "";
        public string HostsTotal { get; set; } = "";
        public string HostsFailed { get; set; } = "";
    }
}
```

## File: ITAssetManager.Wpf/DiscoveryStatsWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.DiscoveryStatsWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:ScottPlot="clr-namespace:ScottPlot.WPF;assembly=ScottPlot.WPF"
        Title="采集结果统计" Width="980" Height="620"
        WindowStartupLocation="CenterOwner" Background="{StaticResource WindowBgBrush}"
        Loaded="Window_Loaded">
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
        </Grid.RowDefinitions>

        <!-- 分析选项 -->
        <StackPanel Grid.Row="0" Orientation="Horizontal" Margin="0,0,0,12">
            <TextBlock Text="统计维度" VerticalAlignment="Center" Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" />
            <ComboBox x:Name="cmbDimension" Width="150" Margin="6,0,20,0" VerticalAlignment="Center" />
            <TextBlock Text="图表类型" VerticalAlignment="Center" Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" />
            <ComboBox x:Name="cmbChartType" Width="100" Margin="6,0,20,0" VerticalAlignment="Center" />
            <TextBlock x:Name="lblHint" VerticalAlignment="Center" Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" />
        </StackPanel>

        <!-- 图表 -->
        <Border Grid.Row="1" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="14" Padding="8">
            <ScottPlot:WpfPlot x:Name="chartStats" />
        </Border>
    </Grid>
</Window>
```

## File: ITAssetManager.Wpf/DiscoveryStatsWindow.xaml.cs
```csharp
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 采集结果统计：基于本次采集的内存结果，按 硬盘类型/显示器品牌/设备类型/操作系统/电池健康
    /// 维度画饼图或柱状图（ScottPlot 5）。统计口径与导出报告一致（只统计采集成功的主机）。
    /// </summary>
    public partial class DiscoveryStatsWindow : Window
    {
        private readonly IReadOnlyList<MachineDiscoveryResult> _results;

        public DiscoveryStatsWindow(IReadOnlyList<MachineDiscoveryResult> results)
        {
            InitializeComponent();
            _results = results ?? new List<MachineDiscoveryResult>();

            cmbDimension.ItemsSource = new[] { "硬盘类型", "显示器品牌", "设备类型", "操作系统", "电池健康", "失败原因" }.ToList();
            cmbChartType.ItemsSource = new[] { "饼图", "柱状图" };

            // 先挂载事件再设选中项：避免 SelectedIndex 赋值时过早触发渲染，
            // 否则异步渲染在窗口首帧前添加 plottable，触发 ScottPlot 轴空引用崩溃
            cmbDimension.SelectionChanged += CmbDimension_SelectionChanged;
            cmbChartType.SelectionChanged += CmbChartType_SelectionChanged;
            cmbDimension.SelectedIndex = 0;
            cmbChartType.SelectedIndex = 0;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            RenderChart();
        }

        private void RenderChart()
        {
            List<DiscoveryStats.Entry> entries = SelectedEntries();
            string chartType = cmbChartType.SelectedItem?.ToString() ?? "饼图";

            string dimension = cmbDimension.SelectedItem?.ToString() ?? "硬盘类型";
            lblHint.Text = dimension == "失败原因"
                ? $"共统计 {_results.Count(x => !x.Success)} 台采集失败主机"
                : $"共统计 {_results.Count(x => x.Success)} 台采集成功主机";

            ScottPlot.Plot plot = chartStats.Plot;
            plot.Clear();
            ChartTheme.Apply(plot); // 暗色主题（背景/坐标轴/刻度文字）

            if (entries.Count == 0)
            {
                // 采集成功但该维度无数据（如全台式机队伍看电池健康）时同样适用
                ChartTheme.ShowEmptyTitle(plot, "该维度暂无数据");
                chartStats.Refresh();
                return;
            }

            List<string> labels = entries.Select(e => e.Label).ToList();
            List<double> values = entries.Select(e => (double)e.Count).ToList();

            if (chartType == "饼图")
            {
                ChartRenderer.RenderPie(plot, labels, values);
            }
            else
            {
                ChartRenderer.RenderBar(plot, labels, values);
            }

            chartStats.Refresh();
        }

        private List<DiscoveryStats.Entry> SelectedEntries()
        {
            string dimension = cmbDimension.SelectedItem?.ToString() ?? "硬盘类型";
            return dimension switch
            {
                "显示器品牌" => DiscoveryStats.ByMonitorBrand(_results),
                "设备类型" => DiscoveryStats.ByDeviceType(_results),
                "操作系统" => DiscoveryStats.ByOsFamily(_results),
                "电池健康" => DiscoveryStats.ByBatteryHealth(_results),
                "失败原因" => DiscoveryStats.ByFailureCategory(_results),
                _ => DiscoveryStats.ByDiskType(_results)
            };
        }

        private void CmbDimension_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            RenderChart();
        }

        private void CmbChartType_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            RenderChart();
        }
    }
}
```

## File: ITAssetManager.Wpf/NetworkDeviceDetailWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.NetworkDeviceDetailWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="网络设备详情" Width="980" Height="820"
        WindowStartupLocation="CenterOwner"
        Background="{StaticResource WindowBgBrush}"
        Loaded="Window_Loaded">
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
        </Grid.RowDefinitions>

        <ScrollViewer Grid.Row="0" VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled">
        <StackPanel>
            <!-- 基本信息 -->
            <Border Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                    BorderThickness="1" CornerRadius="14" Padding="14,12" Margin="0,0,0,10">
                <StackPanel>
                    <TextBlock Text="基本信息" FontWeight="Bold" Foreground="{StaticResource TextBrush}"
                               FontSize="{StaticResource FontSizeBody}" Margin="0,0,0,10" />
                    <Grid>
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="*" />
                            <ColumnDefinition Width="16" />
                            <ColumnDefinition Width="*" />
                            <ColumnDefinition Width="16" />
                            <ColumnDefinition Width="*" />
                        </Grid.ColumnDefinitions>
                        <StackPanel Grid.Column="0">
                            <TextBlock Text="设备名称" Style="{StaticResource FieldLabel}" />
                            <TextBlock x:Name="lblName" Text="-" Foreground="{StaticResource TextBrush}" />
                            <TextBlock Text="设备类型" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                            <TextBlock x:Name="lblType" Text="-" Foreground="{StaticResource TextBrush}" />
                            <TextBlock Text="品牌" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                            <TextBlock x:Name="lblBrand" Text="-" Foreground="{StaticResource TextBrush}" />
                            <TextBlock Text="型号" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                            <TextBlock x:Name="lblModel" Text="-" Foreground="{StaticResource TextBrush}" />
                        </StackPanel>
                        <StackPanel Grid.Column="2">
                            <TextBlock Text="序列号" Style="{StaticResource FieldLabel}" />
                            <TextBlock x:Name="lblSn" Text="-" Foreground="{StaticResource TextBrush}" />
                            <TextBlock Text="资产编号" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                            <TextBlock x:Name="lblSwNo" Text="-" Foreground="{StaticResource TextBrush}" />
                            <TextBlock Text="厂区" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                            <TextBlock x:Name="lblSite" Text="-" Foreground="{StaticResource TextBrush}" />
                            <TextBlock Text="楼层" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                            <TextBlock x:Name="lblFloor" Text="-" Foreground="{StaticResource TextBrush}" />
                        </StackPanel>
                        <StackPanel Grid.Column="4">
                            <TextBlock Text="机房/机柜" Style="{StaticResource FieldLabel}" />
                            <TextBlock x:Name="lblCabinet" Text="-" Foreground="{StaticResource TextBrush}" />
                            <TextBlock Text="负责人" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                            <TextBlock x:Name="lblOwner" Text="-" Foreground="{StaticResource TextBrush}" />
                            <TextBlock Text="使用部门" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                            <TextBlock x:Name="lblDept" Text="-" Foreground="{StaticResource TextBrush}" />
                            <TextBlock Text="资产状态" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                            <TextBlock x:Name="lblAssetStatus" Text="-" Foreground="{StaticResource TextBrush}" />
                        </StackPanel>
                    </Grid>
                </StackPanel>
            </Border>

            <!-- 网络信息 + 运行状态 -->
            <Grid>
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="*" />
                    <ColumnDefinition Width="10" />
                    <ColumnDefinition Width="*" />
                </Grid.ColumnDefinitions>
                <Border Grid.Column="0" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                        BorderThickness="1" CornerRadius="14" Padding="14,12" Margin="0,0,0,10">
                    <StackPanel>
                        <TextBlock Text="网络信息" FontWeight="Bold" Foreground="{StaticResource TextBrush}"
                                   FontSize="{StaticResource FontSizeBody}" Margin="0,0,0,10" />
                        <Grid>
                            <Grid.ColumnDefinitions>
                                <ColumnDefinition Width="*" />
                                <ColumnDefinition Width="*" />
                            </Grid.ColumnDefinitions>
                            <StackPanel Grid.Column="0">
                                <TextBlock Text="管理 IP" Style="{StaticResource FieldLabel}" />
                                <TextBlock x:Name="lblIp" Text="-" Foreground="{StaticResource TextBrush}" />
                                <TextBlock Text="VLAN" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                                <TextBlock x:Name="lblVlan" Text="-" Foreground="{StaticResource TextBrush}" />
                                <TextBlock Text="DNS" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                                <TextBlock x:Name="lblDns" Text="-" Foreground="{StaticResource TextBrush}" />
                            </StackPanel>
                            <StackPanel Grid.Column="1">
                                <TextBlock Text="MAC 地址" Style="{StaticResource FieldLabel}" />
                                <TextBlock x:Name="lblMac" Text="-" Foreground="{StaticResource TextBrush}" />
                                <TextBlock Text="网关" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                                <TextBlock x:Name="lblGateway" Text="-" Foreground="{StaticResource TextBrush}" />
                            </StackPanel>
                        </Grid>
                    </StackPanel>
                </Border>
                <Border Grid.Column="2" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                        BorderThickness="1" CornerRadius="14" Padding="14,12" Margin="0,0,0,10">
                    <StackPanel>
                        <TextBlock Text="运行状态" FontWeight="Bold" Foreground="{StaticResource TextBrush}"
                                   FontSize="{StaticResource FontSizeBody}" Margin="0,0,0,10" />
                        <StackPanel Orientation="Horizontal" Margin="0,0,0,6">
                            <TextBlock Text="网络状态" Style="{StaticResource FieldLabel}" VerticalAlignment="Center" />
                            <Ellipse x:Name="dotNetStatus" Width="9" Height="9" Fill="{StaticResource BrushSemanticRetired}" Margin="6,0,0,0" VerticalAlignment="Center" />
                            <TextBlock x:Name="lblNetStatus" Text="-" Foreground="{StaticResource TextBrush}" Margin="6,0,0,0" VerticalAlignment="Center" />
                        </StackPanel>
                        <TextBlock Text="最后检测时间" Style="{StaticResource FieldLabel}" />
                        <TextBlock x:Name="lblLastCheck" Text="-" Foreground="{StaticResource TextBrush}" />
                        <TextBlock Text="Ping 延迟" Style="{StaticResource FieldLabel}" Margin="0,10,0,4" />
                        <TextBlock x:Name="lblPing" Text="-" Foreground="{StaticResource TextBrush}" />

                        <!-- 操作按钮 -->
                        <StackPanel Orientation="Horizontal" Margin="0,14,0,0">
                            <Button x:Name="btnCheckNow" Content="立即检测" Padding="12,6" Margin="0,0,10,0"
                                    Style="{StaticResource PrimaryButton}" Click="BtnCheckNow_Click" />
                            <Button Content="编辑资产" Padding="12,6" Margin="0,0,10,0"
                                    Style="{StaticResource SecondaryButton}" Click="BtnEdit_Click" />
                            <Button Content="报修" Padding="12,6"
                                    Style="{StaticResource SecondaryButton}" Click="BtnWorkOrder_Click" />
                        </StackPanel>

                        <!-- 检测结果 -->
                        <TextBlock x:Name="lblDiagResult" Text="" Foreground="{StaticResource MutedTextBrush}"
                                   FontSize="{StaticResource FontSizeSmall}" Margin="0,10,0,0"
                                   TextWrapping="Wrap" />
                    </StackPanel>
                </Border>
            </Grid>

            <!-- 变更履历 -->
            <Border Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                    BorderThickness="1" CornerRadius="14" Padding="14,12" Margin="0,0,0,10">
                <StackPanel>
                    <TextBlock Text="变更履历" FontWeight="Bold" Foreground="{StaticResource TextBrush}"
                               FontSize="{StaticResource FontSizeBody}" Margin="0,0,0,8" />
                    <DataGrid x:Name="dgvLogs" AutoGenerateColumns="False" IsReadOnly="True" Height="140"
                              HeadersVisibility="Column" GridLinesVisibility="Horizontal"
                              HorizontalGridLinesBrush="{StaticResource GridLineBrush}"
                              BorderThickness="0" Background="Transparent" EnableRowVirtualization="True">
                        <DataGrid.Columns>
                            <DataGridTextColumn Header="操作时间" Binding="{Binding 操作时间}" Width="150" />
                            <DataGridTextColumn Header="操作类型" Binding="{Binding 操作类型}" Width="100" />
                            <DataGridTextColumn Header="操作人" Binding="{Binding 操作人}" Width="80" />
                            <DataGridTextColumn Header="详细变更内容" Binding="{Binding 详细变更内容}" Width="*" MaxWidth="420" />
                        </DataGrid.Columns>
                    </DataGrid>
                </StackPanel>
            </Border>

            <!-- 维修记录 -->
            <Border Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                    BorderThickness="1" CornerRadius="14" Padding="14,12" Margin="0,0,0,10">
                <StackPanel>
                    <TextBlock Text="维修记录" FontWeight="Bold" Foreground="{StaticResource TextBrush}"
                               FontSize="{StaticResource FontSizeBody}" Margin="0,0,0,8" />
                    <DataGrid x:Name="dgvWorkOrders" AutoGenerateColumns="False" IsReadOnly="True" Height="140"
                              HeadersVisibility="Column" GridLinesVisibility="Horizontal"
                              HorizontalGridLinesBrush="{StaticResource GridLineBrush}"
                              BorderThickness="0" Background="Transparent" EnableRowVirtualization="True">
                        <DataGrid.Columns>
                            <DataGridTextColumn Header="报修时间" Binding="{Binding 报修时间}" Width="140" />
                            <DataGridTextColumn Header="报修人" Binding="{Binding 报修人}" Width="80" />
                            <DataGridTextColumn Header="问题分类" Binding="{Binding 问题分类}" Width="90" />
                            <DataGridTextColumn Header="故障现象" Binding="{Binding 故障现象}" Width="*" MaxWidth="420" />
                            <DataGridTextColumn Header="解决状态" Binding="{Binding 解决状态}" Width="70" />
                            <DataGridTextColumn Header="处理人" Binding="{Binding 处理人}" Width="80" />
                        </DataGrid.Columns>
                    </DataGrid>
                </StackPanel>
            </Border>

            <!-- 检测记录 -->
            <Border Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                    BorderThickness="1" CornerRadius="14" Padding="14,12" Margin="0,0,0,10">
                <StackPanel>
                    <TextBlock Text="检测记录" FontWeight="Bold" Foreground="{StaticResource TextBrush}"
                               FontSize="{StaticResource FontSizeBody}" Margin="0,0,0,8" />
                    <DataGrid x:Name="dgvChecks" AutoGenerateColumns="False" IsReadOnly="True" Height="140"
                              HeadersVisibility="Column" GridLinesVisibility="Horizontal"
                              HorizontalGridLinesBrush="{StaticResource GridLineBrush}"
                              BorderThickness="0" Background="Transparent" EnableRowVirtualization="True">
                        <DataGrid.Columns>
                            <DataGridTextColumn Header="检测时间" Binding="{Binding 检测时间}" Width="150" />
                            <DataGridTextColumn Header="网络状态" Binding="{Binding 网络状态}" Width="80" />
                            <DataGridTextColumn Header="Ping延迟" Binding="{Binding Ping延迟}" Width="80" />
                            <DataGridTextColumn Header="DNS" Binding="{Binding DNS}" Width="60" />
                            <DataGridTextColumn Header="端口" Binding="{Binding 端口}" Width="*" MaxWidth="420" />
                            <DataGridTextColumn Header="操作人" Binding="{Binding 操作人}" Width="80" />
                        </DataGrid.Columns>
                    </DataGrid>
                </StackPanel>
            </Border>

            <!-- 底部 -->
            <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,0,0,10">
                <Button Content="关闭" Width="90" Height="34" Style="{StaticResource SecondaryButton}"
                        Click="BtnClose_Click" />
            </StackPanel>
        </StackPanel>
        </ScrollViewer>
    </Grid>
</Window>
```

## File: ITAssetManager.Wpf/NetworkDeviceDetailWindow.xaml.cs
```csharp
using System;
using System.Data;
using System.Threading.Tasks;
using System.Windows;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 网络设备详情页（Phase 1，只读展示）：
    /// 基本信息 / 网络信息 / 运行状态 + 变更履历 + 维修记录。
    /// 网络设备与资产是同一行数据（Assets_Master），履历与维修直接复用现有查询，无重复数据。
    /// [立即检测]（Ping/DNS/TCP）将在 Phase 2 开放。
    /// </summary>
    public partial class NetworkDeviceDetailWindow : Window
    {
        private readonly string _swNo;
        private readonly AssetRepository _assetRepository = new();
        private readonly WorkOrderRepository _workOrderRepository = new();

        public NetworkDeviceDetailWindow(string swNo)
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            _swNo = swNo;
            Title = $"网络设备详情 - [{swNo}]";
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }

        private async Task LoadAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetNetworkDeviceDetailAsync(_swNo);
                if (dt == null || dt.Rows.Count == 0)
                {
                    MessageBox.Show("未找到该网络设备记录（可能已删除）！", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    Close();
                    return;
                }

                DataRow row = dt.Rows[0];

                // 基本信息
                lblName.Text = Value(row, "名称");
                lblType.Text = Value(row, "设备类型");
                lblBrand.Text = Value(row, "品牌");
                lblModel.Text = Value(row, "型号");
                lblSn.Text = Value(row, "序列号");
                lblSwNo.Text = Value(row, "资产编号");
                lblSite.Text = Value(row, "厂区");
                lblFloor.Text = Value(row, "楼层");
                lblCabinet.Text = Value(row, "机房");
                lblOwner.Text = Value(row, "负责人");
                lblDept.Text = Value(row, "部门");
                lblAssetStatus.Text = Value(row, "资产状态");

                // 网络信息
                lblIp.Text = Value(row, "管理IP");
                lblMac.Text = Value(row, "MAC地址");
                lblVlan.Text = Value(row, "VLAN");
                lblGateway.Text = Value(row, "网关");
                lblDns.Text = Value(row, "DNS");

                // 运行状态
                string netStatus = Value(row, "网络状态");
                lblNetStatus.Text = NetStatusVisuals.Display(netStatus);
                dotNetStatus.Fill = NetStatusVisuals.ResolveBrush(netStatus);
                lblLastCheck.Text = row["最后检测"] == DBNull.Value
                    ? "—"
                    : Convert.ToDateTime(row["最后检测"]).ToString("yyyy-MM-dd HH:mm");
                lblPing.Text = row["Ping延迟"] == DBNull.Value
                    ? "—"
                    : Convert.ToInt32(row["Ping延迟"]) + " ms";

                // 变更履历 + 维修记录 + 检测记录（复用现有查询）
                DataTable logs = await _assetRepository.GetAssetLogsPageAsync(_swNo, 0, 50);
                dgvLogs.ItemsSource = logs?.DefaultView;

                DataTable workOrders = await _workOrderRepository.GetWorkOrdersAsync(_swNo);
                dgvWorkOrders.ItemsSource = workOrders?.DefaultView;

                DataTable checks = await _assetRepository.GetNetworkCheckHistoryAsync(_swNo);
                dgvChecks.ItemsSource = checks?.DefaultView;
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载详情失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string Value(DataRow row, string column)
            => row[column]?.ToString() ?? "";

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("编辑资产为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            AssetEditWindow editWin = new AssetEditWindow(_swNo);
            editWin.ShowDialogCentered();
            // 编辑可能改了状态/网络字段，关闭详情页让列表刷新
            Close();
        }

        private async void BtnWorkOrder_Click(object sender, RoutedEventArgs e)
        {
            WorkOrderWindow workWin = new WorkOrderWindow(_swNo);
            workWin.ShowDialogCentered();
            await LoadAsync();
        }

        /// <summary>立即检测：Ping + DNS + TCP 22/80/443 → 结果面板展示 → 落库回填（历史写 Network_Check_Logs）</summary>
        private async void BtnCheckNow_Click(object sender, RoutedEventArgs e)
        {
            string ip = NetworkDiagnosticsService.FirstIp(lblIp.Text);
            if (string.IsNullOrEmpty(ip))
            {
                MessageBox.Show("该设备未填写有效的管理 IP，无法检测。\n请先通过「编辑资产」填写 IP 地址。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnCheckNow.IsEnabled = false;
            btnCheckNow.Content = "检测中...";
            lblDiagResult.Text = $"正在检测 {ip}（Ping + DNS + TCP 22/80/443）…";

            try
            {
                NetworkDiagResult result = await NetworkDiagnosticsService.CheckAsync(ip, NetworkDiagnosticsService.DefaultPorts);

                await _assetRepository.SaveNetworkCheckAsync(
                    _swNo, result.Status, result.PingMs, result.DnsOk, result.PortsText,
                    CurrentUser.RealName ?? "Admin");

                lblDiagResult.Text = result.SummaryText + Environment.NewLine + $"检测结论：{result.Status}";
                await LoadAsync(); // 刷新网络状态 / 最后检测 / Ping 延迟 / 检测记录
            }
            catch (Exception ex)
            {
                MessageBox.Show("检测失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnCheckNow.IsEnabled = true;
                btnCheckNow.Content = "立即检测";
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
```

## File: ITAssetManager.Wpf/NetworkDevicesWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.NetworkDevicesWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="网络运维中心 - 网络设备" Width="1280" Height="720"
        WindowStartupLocation="CenterOwner"
        Background="{StaticResource WindowBgBrush}"
        Loaded="Window_Loaded"
        Closing="Window_Closing">
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
        </Grid.RowDefinitions>

        <!-- KPI 行：设备总数 / 在线 / 离线 / 异常 / 在线率（来自 GetNetworkDeviceKpiAsync 真实聚合） -->
        <UniformGrid Grid.Row="0" Columns="5" Margin="0,0,0,12">
            <Border Style="{StaticResource KpiCardStatic}">
                <StackPanel>
                    <TextBlock Text="设备总数" FontSize="{StaticResource FontSizeSmall}" Foreground="{StaticResource MutedTextBrush}" />
                    <TextBlock x:Name="lblTotal" Text="-" FontSize="{StaticResource FontSizeDisplay}" FontWeight="Bold" Foreground="{StaticResource TextBrush}" Margin="0,4,0,0" />
                </StackPanel>
            </Border>
            <Border Style="{StaticResource KpiCardStatic}">
                <StackPanel>
                    <TextBlock Text="在线" FontSize="{StaticResource FontSizeSmall}" Foreground="{StaticResource MutedTextBrush}" />
                    <TextBlock x:Name="lblOnline" Text="-" FontSize="{StaticResource FontSizeDisplay}" FontWeight="Bold" Foreground="{StaticResource AccentBrush}" Margin="0,4,0,0" />
                </StackPanel>
            </Border>
            <Border Style="{StaticResource KpiCardStatic}">
                <StackPanel>
                    <TextBlock Text="离线" FontSize="{StaticResource FontSizeSmall}" Foreground="{StaticResource MutedTextBrush}" />
                    <TextBlock x:Name="lblOffline" Text="-" FontSize="{StaticResource FontSizeDisplay}" FontWeight="Bold" Foreground="{StaticResource BrushSemanticDanger}" Margin="0,4,0,0" />
                </StackPanel>
            </Border>
            <Border Style="{StaticResource KpiCardStatic}">
                <StackPanel>
                    <TextBlock Text="异常" FontSize="{StaticResource FontSizeSmall}" Foreground="{StaticResource MutedTextBrush}" />
                    <TextBlock x:Name="lblAbnormal" Text="-" FontSize="{StaticResource FontSizeDisplay}" FontWeight="Bold" Foreground="{StaticResource BrushSemanticWarning}" Margin="0,4,0,0" />
                </StackPanel>
            </Border>
            <Border Style="{StaticResource KpiCardStatic}">
                <StackPanel>
                    <TextBlock Text="在线率（在线/总数）" FontSize="{StaticResource FontSizeSmall}" Foreground="{StaticResource MutedTextBrush}" />
                    <TextBlock x:Name="lblOnlineRate" Text="-" FontSize="{StaticResource FontSizeDisplay}" FontWeight="Bold" Foreground="{StaticResource BrushSemanticIdle}" Margin="0,4,0,0" />
                </StackPanel>
            </Border>
        </UniformGrid>

        <!-- 筛选 + 操作工具行 -->
        <Border Grid.Row="1" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="14" Padding="12,10" Margin="0,0,0,10">
            <StackPanel>
                <!-- 第一行：筛选 -->
                <WrapPanel>
                    <TextBlock Text="厂区" VerticalAlignment="Center" Foreground="{StaticResource MutedTextBrush}"
                               FontSize="{StaticResource FontSizeSmall}" />
                    <ComboBox x:Name="cmbSite" Width="80" Margin="4,0,12,0" Height="30" VerticalAlignment="Center"
                              FontSize="{StaticResource FontSizeBody}" Padding="4,2" SelectionChanged="CmbFilter_SelectionChanged" />
                    <TextBlock Text="楼层" VerticalAlignment="Center" Foreground="{StaticResource MutedTextBrush}"
                               FontSize="{StaticResource FontSizeSmall}" />
                    <ComboBox x:Name="cmbFloor" Width="80" Margin="4,0,12,0" Height="30" VerticalAlignment="Center"
                              FontSize="{StaticResource FontSizeBody}" Padding="4,2" SelectionChanged="CmbFilter_SelectionChanged" />
                    <TextBlock Text="设备类型" VerticalAlignment="Center" Foreground="{StaticResource MutedTextBrush}"
                               FontSize="{StaticResource FontSizeSmall}" />
                    <ComboBox x:Name="cmbDeviceType" Width="100" Margin="4,0,12,0" Height="30" VerticalAlignment="Center"
                              FontSize="{StaticResource FontSizeBody}" Padding="4,2" SelectionChanged="CmbFilter_SelectionChanged" />
                    <TextBlock Text="资产状态" VerticalAlignment="Center" Foreground="{StaticResource MutedTextBrush}"
                               FontSize="{StaticResource FontSizeSmall}" />
                    <ComboBox x:Name="cmbAssetStatus" Width="90" Margin="4,0,12,0" Height="30" VerticalAlignment="Center"
                              FontSize="{StaticResource FontSizeBody}" Padding="4,2" SelectionChanged="CmbFilter_SelectionChanged" />
                    <TextBlock Text="网络状态" VerticalAlignment="Center" Foreground="{StaticResource MutedTextBrush}"
                               FontSize="{StaticResource FontSizeSmall}" />
                    <ComboBox x:Name="cmbNetStatus" Width="90" Margin="4,0,12,0" Height="30" VerticalAlignment="Center"
                              FontSize="{StaticResource FontSizeBody}" Padding="4,2" SelectionChanged="CmbFilter_SelectionChanged" />
                    <TextBlock Text="品牌" VerticalAlignment="Center" Foreground="{StaticResource MutedTextBrush}"
                               FontSize="{StaticResource FontSizeSmall}" />
                    <ComboBox x:Name="cmbBrand" Width="90" Margin="4,0,12,0" Height="30" VerticalAlignment="Center"
                              FontSize="{StaticResource FontSizeBody}" Padding="4,2" SelectionChanged="CmbFilter_SelectionChanged" />
                    <TextBlock Text="负责人" VerticalAlignment="Center" Foreground="{StaticResource MutedTextBrush}"
                               FontSize="{StaticResource FontSizeSmall}" />
                    <ComboBox x:Name="cmbOwner" Width="90" Margin="4,0,0,0" Height="30" VerticalAlignment="Center"
                              FontSize="{StaticResource FontSizeBody}" Padding="4,2" SelectionChanged="CmbFilter_SelectionChanged" />
                </WrapPanel>

                <!-- 第二行：搜索 + 操作按钮 -->
                <StackPanel Orientation="Horizontal" Margin="0,10,0,0">
                    <Path Data="{StaticResource IconSearch}" Style="{StaticResource IconPath}" VerticalAlignment="Center" />
                    <TextBox x:Name="txtSearch" Width="280" Height="30" Margin="6,0,14,0" VerticalAlignment="Center"
                             FontSize="{StaticResource FontSizeBody}" Padding="6,2"
                             ToolTip="搜索设备名称 / IP / MAC / 资产编号 / 序列号"
                             TextChanged="TxtSearch_TextChanged" />
                    <Button x:Name="btnCheckAll" Style="{StaticResource PrimaryButton}" Padding="10,6" Margin="0,0,10,0"
                            Click="BtnCheckAll_Click">
                        <TextBlock x:Name="txtCheckAll" Text="全部检测" />
                    </Button>
                    <Button Style="{StaticResource PrimaryButton}" Padding="10,6" Margin="0,0,10,0"
                            Click="BtnRefresh_Click" Content="刷新" />
                    <Button Style="{StaticResource SecondaryButton}" Padding="10,6" Margin="0,0,10,0"
                            Click="BtnAdd_Click" Content="新增设备" />
                    <Button Style="{StaticResource SecondaryButton}" Padding="10,6" Margin="0,0,10,0"
                            Click="BtnExport_Click" Content="导出 CSV" />
                    <Button Style="{StaticResource SecondaryButton}" Padding="10,6"
                            ToolTip="整范围扫描（Ping + ARP + DNS），发现结果勾选后一键入库"
                            Click="BtnScanNetwork_Click" Content="扫描网络" />
                </StackPanel>
            </StackPanel>
        </Border>

        <!-- 汇总 -->
        <TextBlock Grid.Row="2" x:Name="lblSummary" Text="" Margin="4,0,4,10"
                   Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" />

        <!-- 表格 -->
        <Border Grid.Row="3" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="14">
            <Grid>
                <DataGrid x:Name="dgv" AutoGenerateColumns="False" IsReadOnly="True"
                          SelectionMode="Single" SelectionUnit="FullRow"
                          HeadersVisibility="Column" GridLinesVisibility="Horizontal"
                          HorizontalGridLinesBrush="{StaticResource GridLineBrush}"
                          BorderThickness="0" Background="{StaticResource CardBrush}"
                          CanUserSortColumns="True" EnableRowVirtualization="True"
                          MouseDoubleClick="Dgv_MouseDoubleClick">
                <DataGrid.Columns>
                    <DataGridTemplateColumn Header="网络状态" Width="100">
                        <DataGridTemplateColumn.CellTemplate>
                            <DataTemplate>
                                <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
                                    <Ellipse Width="8" Height="8" Fill="{Binding NetStatusBrush}" Margin="0,0,6,0" />
                                    <TextBlock Text="{Binding NetStatus}" VerticalAlignment="Center" />
                                </StackPanel>
                            </DataTemplate>
                        </DataGridTemplateColumn.CellTemplate>
                    </DataGridTemplateColumn>
                    <DataGridTextColumn Header="名称" Binding="{Binding AssetName}" Width="110" />
                    <DataGridTextColumn Header="设备类型" Binding="{Binding DeviceType}" Width="80" />
                    <DataGridTextColumn Header="IP地址" Binding="{Binding IpAddress}" Width="120" />
                    <DataGridTextColumn Header="厂区" Binding="{Binding Site}" Width="60" />
                    <DataGridTextColumn Header="楼层" Binding="{Binding Floor}" Width="60" />
                    <DataGridTextColumn Header="品牌" Binding="{Binding Brand}" Width="80" />
                    <DataGridTextColumn Header="负责人" Binding="{Binding OwnerName}" Width="80" />
                    <DataGridTextColumn Header="部门" Binding="{Binding Department}" Width="90" />
                    <DataGridTextColumn Header="资产编号" Binding="{Binding SwNo}" Width="110" />
                    <DataGridTextColumn Header="最后检测" Binding="{Binding LastCheckDisplay}" Width="140" />
                    <DataGridTemplateColumn Header="操作" Width="70">
                        <DataGridTemplateColumn.CellTemplate>
                            <DataTemplate>
                                <Button Content="详情" Padding="8,2" FontSize="{StaticResource FontSizeSmall}"
                                        Style="{StaticResource SecondaryButton}" Click="BtnDetail_Click" />
                            </DataTemplate>
                        </DataGridTemplateColumn.CellTemplate>
                    </DataGridTemplateColumn>
                </DataGrid.Columns>
            </DataGrid>
            <TextBlock Style="{StaticResource EmptyHint}" Text="暂无网络设备"
                       Visibility="{Binding Items.Count, ElementName=dgv, Converter={StaticResource CountToVis}}" />
            </Grid>
        </Border>
    </Grid>
</Window>
```

## File: ITAssetManager.Wpf/NetworkDevicesWindow.xaml.cs
```csharp
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 网络运维中心 - 网络设备资产清单（Phase 1）：
    /// KPI 概览（总数/在线/离线/异常/在线率）→ 多维度筛选 + 防抖搜索 → 表格 → 详情页。
    /// 数据全部来自 Assets_Master（网络设备 = 路由器/交换机/打印机 的资产行），
    /// 网络状态（Net_Status）与资产状态（STATUS）分离存储。
    /// </summary>
    public partial class NetworkDevicesWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly DispatcherTimer _searchTimer;
        private List<NetworkDeviceItem> _allRows = new();
        private int _tableVersion;   // 查询版本号：快速切换筛选/搜索时丢弃过期结果，防止旧数据覆盖新数据
        private CancellationTokenSource? _checkCts;   // 全部检测的取消令牌（运行中按钮变为“取消检测”）
        private const int CheckConcurrency = 16;      // 全部检测并发 Ping 上限

        public NetworkDevicesWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);

            // 搜索防抖：停止输入 400ms 后才查询数据库，避免逐字符请求
            _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _searchTimer.Tick += async (_, _) =>
            {
                _searchTimer.Stop();
                await ReloadTableAsync();
            };
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }

        private async Task LoadAsync()
        {
            try
            {
                await LoadFilterOptionsAsync();
                await LoadKpiAsync();
                await ReloadTableAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>筛选下拉选项：厂区/楼层/品牌/负责人/设备类型 来自台账去重值，状态来自规范常量</summary>
        private async Task LoadFilterOptionsAsync()
        {
            cmbSite.ItemsSource = await LoadDistinctAsync("Site", "全部厂区");
            cmbFloor.ItemsSource = await LoadDistinctAsync("Floor", "全部楼层");
            cmbBrand.ItemsSource = await LoadDistinctAsync("Brand", "全部品牌");
            cmbOwner.ItemsSource = await LoadDistinctAsync("Owner_Chinese_Name", "全部负责人");

            // 设备类型只保留网络类型（路由器/交换机/打印机）
            List<string> types = new List<string> { "全部类型" };
            DataTable dtTypes = await _assetRepository.GetDistinctOptionsAsync("Device_Type");
            if (dtTypes != null)
            {
                foreach (DataRow r in dtTypes.Rows)
                {
                    string v = r["OptionValue"]?.ToString() ?? "";
                    if (AssetDeviceTypes.NetworkTypes.Contains(v) && !types.Contains(v)) types.Add(v);
                }
            }
            cmbDeviceType.ItemsSource = types.ToArray();

            cmbAssetStatus.ItemsSource = new[] { "全部状态" }.Concat(new[]
            {
                AssetStatus.InUse, AssetStatus.InStock, AssetStatus.Spare,
                AssetStatus.InRepair, AssetStatus.Borrowed, AssetStatus.Retired
            }).ToArray();
            cmbNetStatus.ItemsSource = new[] { "全部网络状态" }.Concat(NetStatus.All).ToArray();

            cmbSite.SelectedIndex = 0;
            cmbFloor.SelectedIndex = 0;
            cmbDeviceType.SelectedIndex = 0;
            cmbAssetStatus.SelectedIndex = 0;
            cmbNetStatus.SelectedIndex = 0;
            cmbBrand.SelectedIndex = 0;
            cmbOwner.SelectedIndex = 0;
        }

        private async Task<string[]> LoadDistinctAsync(string column, string allLabel)
        {
            List<string> items = new List<string> { allLabel };
            DataTable dt = await _assetRepository.GetDistinctOptionsAsync(column);
            if (dt != null)
            {
                foreach (DataRow r in dt.Rows)
                {
                    string v = r["OptionValue"]?.ToString() ?? "";
                    if (!string.IsNullOrEmpty(v) && !items.Contains(v)) items.Add(v);
                }
            }
            return items.ToArray();
        }

        /// <summary>KPI 来自真实聚合（GetNetworkDeviceKpiAsync），未知数 = 总数 − 已分类</summary>
        private async Task LoadKpiAsync()
        {
            DataTable dt = await _assetRepository.GetNetworkDeviceKpiAsync();
            if (dt == null || dt.Rows.Count == 0) return;

            DataRow row = dt.Rows[0];
            int total = Convert.ToInt32(row["Total"]);
            int online = Convert.ToInt32(row["Online"]);
            int offline = Convert.ToInt32(row["Offline"]);
            int abnormal = Convert.ToInt32(row["Abnormal"]);
            int maintenance = Convert.ToInt32(row["Maintenance"]);

            lblTotal.Text = total.ToString();
            lblOnline.Text = online.ToString();
            lblOffline.Text = offline.ToString();
            lblAbnormal.Text = abnormal.ToString();
            lblOnlineRate.Text = NetworkKpiCalculator.FormatOnlineRate(online, total);
        }

        private async Task ReloadTableAsync()
        {
            int version = ++_tableVersion;

            // “全部X”选项映射为空串（= 不限制），筛选在仓储层参数化完成
            string site = FilterValue(cmbSite.SelectedItem as string);
            string floor = FilterValue(cmbFloor.SelectedItem as string);
            string deviceType = FilterValue(cmbDeviceType.SelectedItem as string);
            string assetStatus = FilterValue(cmbAssetStatus.SelectedItem as string);
            string netStatus = FilterValue(cmbNetStatus.SelectedItem as string);
            string brand = FilterValue(cmbBrand.SelectedItem as string);
            string owner = FilterValue(cmbOwner.SelectedItem as string);
            string searchKey = txtSearch.Text.Trim();

            DataTable dt = await _assetRepository.GetNetworkDevicesAsync(
                site, floor, deviceType, assetStatus, netStatus, brand, owner, searchKey);

            _allRows = new List<NetworkDeviceItem>();
            if (dt != null)
            {
                foreach (DataRow row in dt.Rows)
                {
                    _allRows.Add(new NetworkDeviceItem
                    {
                        Site = row["厂区"]?.ToString() ?? "",
                        Floor = row["楼层"]?.ToString() ?? "",
                        AssetName = row["名称"]?.ToString() ?? "",
                        DeviceType = row["设备类型"]?.ToString() ?? "",
                        Model = row["型号"]?.ToString() ?? "",
                        IpAddress = row["IP地址"]?.ToString() ?? "",
                        MacAddress = row["MAC地址"]?.ToString() ?? "",
                        OwnerName = row["负责人"]?.ToString() ?? "",
                        Department = row["部门"]?.ToString() ?? "",
                        Brand = row["品牌"]?.ToString() ?? "",
                        SwNo = row["资产编号"]?.ToString() ?? "",
                        HostSn = row["序列号"]?.ToString() ?? "",
                        AssetStatus = row["资产状态"]?.ToString() ?? "",
                        NetStatus = row["网络状态"]?.ToString() ?? "",
                        PingLatency = row["Ping延迟"] == DBNull.Value ? (int?)null : Convert.ToInt32(row["Ping延迟"]),
                        LastCheckTime = row["最后检测"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["最后检测"])
                    });
                }
            }

            if (version != _tableVersion) return; // 过期结果丢弃

            dgv.ItemsSource = _allRows;

            int printer = _allRows.Count(x => x.DeviceType == "打印机");
            int router = _allRows.Count(x => x.DeviceType == "路由器");
            int sw = _allRows.Count(x => x.DeviceType == "交换机");
            lblSummary.Text = $"共 {_allRows.Count} 台网络设备 · 打印机 {printer} · 路由器 {router} · 交换机 {sw}";
        }

        private static string FilterValue(string? selected)
        {
            if (string.IsNullOrEmpty(selected) || selected.StartsWith("全部")) return "";
            return selected;
        }

        private async void CmbFilter_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            await ReloadTableAsync();
        }

        private async void TxtSearch_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            _searchTimer.Stop();
            _searchTimer.Start();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadAsync();
        }

        /// <summary>全部检测：后台并发 Ping（限 16），逐台回填 Net_Status/Ping_Latency/Last_Check_Time，KPI 实时刷新；运行中再点变为取消</summary>
        private async void BtnCheckAll_Click(object sender, RoutedEventArgs e)
        {
            if (_checkCts != null)
            {
                _checkCts.Cancel();
                return; // 按钮恢复由 RunCheckAllAsync 的 finally 处理
            }

            List<NetworkDeviceItem> targets = _allRows
                .Where(x => !string.IsNullOrEmpty(NetworkDiagnosticsService.FirstIp(x.IpAddress)))
                .ToList();
            if (targets.Count == 0)
            {
                MessageBox.Show("当前列表没有可检测的设备（需先填写管理 IP）。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _checkCts = new CancellationTokenSource();
            txtCheckAll.Text = "取消检测";
            lblSummary.Text = $"正在检测 {targets.Count} 台设备（并发 {CheckConcurrency}）…";

            try
            {
                await RunCheckAllAsync(targets, _checkCts.Token);
            }
            catch (OperationCanceledException)
            {
                lblSummary.Text = "检测已取消。";
            }
            finally
            {
                _checkCts?.Dispose();
                _checkCts = null;
                txtCheckAll.Text = "全部检测";
                try { await LoadKpiAsync(); } // 最终 KPI 与数据库对齐
                catch { /* 关窗/数据库抖动时不弹全局异常窗 */ }
            }
        }

        /// <summary>关窗时取消进行中的全部检测并停止搜索防抖 Timer，避免后台任务继续消耗资源</summary>
        private void Window_Closing(object sender, CancelEventArgs e)
        {
            _checkCts?.Cancel();
            _searchTimer.Stop();
        }

        private async Task RunCheckAllAsync(List<NetworkDeviceItem> targets, CancellationToken ct)
        {
            string operatorName = CurrentUser.RealName ?? "Admin";
            int done = 0;

            using (SemaphoreSlim gate = new SemaphoreSlim(CheckConcurrency))
            {
                List<Task> tasks = targets.Select(row => Task.Run(async () =>
                {
                    await gate.WaitAsync(ct);
                    try
                    {
                        string ip = NetworkDiagnosticsService.FirstIp(row.IpAddress);
                        (bool alive, int? ms) = await LanScanner.PingOnceAsync(IPAddress.Parse(ip), ct);
                        string status = alive ? NetStatus.Online : NetStatus.Offline;

                        try
                        {
                            await _assetRepository.SaveNetworkCheckAsync(row.SwNo, status, ms, null, null, operatorName);
                        }
                        catch (Exception ex)
                        {
                            // 单台落库失败不影响其余设备；错误进调试输出
                            System.Diagnostics.Debug.WriteLine($"检测落库失败 {row.SwNo}: {ex.Message}");
                        }

                        await Dispatcher.InvokeAsync(() =>
                        {
                            row.NetStatus = status;
                            row.PingLatency = ms;
                            row.LastCheckTime = DateTime.Now;
                            RefreshKpiFromRows();
                            lblSummary.Text = $"正在检测… {++done}/{targets.Count}（取消可点右上角按钮）";
                        });
                    }
                    catch (OperationCanceledException) { throw; }
                    catch { /* 单台探测失败忽略 */ }
                    finally { gate.Release(); }
                }, ct)).ToList();

                await Task.WhenAll(tasks);
            }

            lblSummary.Text = $"检测完成：{targets.Count} 台已更新网络状态。";
        }

        /// <summary>全部检测期间用内存数据实时刷新 KPI 卡（与 DB 聚合口径一致：未知 = 总数 − 已分类）</summary>
        private void RefreshKpiFromRows()
        {
            int total = _allRows.Count;
            int online = _allRows.Count(x => x.NetStatusDisplay == NetStatus.Online);
            int offline = _allRows.Count(x => x.NetStatusDisplay == NetStatus.Offline);
            int abnormal = _allRows.Count(x => x.NetStatusDisplay == NetStatus.Abnormal);
            int maintenance = _allRows.Count(x => x.NetStatusDisplay == NetStatus.Maintenance);

            lblTotal.Text = total.ToString();
            lblOnline.Text = online.ToString();
            lblOffline.Text = offline.ToString();
            lblAbnormal.Text = abnormal.ToString();
            lblOnlineRate.Text = NetworkKpiCalculator.FormatOnlineRate(online, total);
        }

        /// <summary>打开网络扫描窗口（Phase 3：整范围发现 + 一键入库），关闭后刷新列表</summary>
        private async void BtnScanNetwork_Click(object sender, RoutedEventArgs e)
        {
            NetworkScanWindow scanWin = new NetworkScanWindow();
            scanWin.ShowDialogCentered();
            await LoadAsync();
        }

        /// <summary>新增设备：复用通用资产编辑窗体（网络设备就是资产，新增后自动出现在本清单）</summary>
        private async void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("新增设备为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            AssetEditWindow addWin = new AssetEditWindow();
            addWin.ShowDialogCentered();
            await LoadAsync();
        }

        /// <summary>双击行 → 打开设备详情页</summary>
        private async void Dgv_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (dgv.SelectedItem is NetworkDeviceItem item && !string.IsNullOrEmpty(item.SwNo))
            {
                await OpenDetailAsync(item.SwNo);
            }
        }

        /// <summary>详情按钮 → 打开设备详情页</summary>
        private async void BtnDetail_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is NetworkDeviceItem item && !string.IsNullOrEmpty(item.SwNo))
            {
                await OpenDetailAsync(item.SwNo);
            }
        }

        private async Task OpenDetailAsync(string swNo)
        {
            NetworkDeviceDetailWindow detailWin = new NetworkDeviceDetailWindow(swNo);
            detailWin.ShowDialogCentered();
            await LoadAsync();
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_allRows.Count == 0)
            {
                MessageBox.Show("暂无数据可导出", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"网络设备清单_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };
            if (sfd.ShowDialog() != true) return;

            try
            {
                string[] headers = { "网络状态", "名称", "设备类型", "IP地址", "MAC地址", "厂区", "楼层", "品牌", "型号", "负责人", "部门", "资产编号", "序列号", "资产状态", "最后检测" };
                // 流式逐行写出（避免大列表在内存里拼巨字符串，导出大量数据时更稳）
                using (StreamWriter sw = new StreamWriter(sfd.FileName, false, new UTF8Encoding(false)))
                {
                    sw.WriteLine(string.Join(",", headers.Select(CsvUtils.Escape)));

                    foreach (NetworkDeviceItem row in _allRows)
                    {
                        string[] vals =
                        {
                            row.NetStatus, row.AssetName, row.DeviceType, row.IpAddress, row.MacAddress,
                            row.Site, row.Floor, row.Brand, row.Model, row.OwnerName,
                            row.Department, row.SwNo, row.HostSn, row.AssetStatus,
                            row.LastCheckTime?.ToString("yyyy-MM-dd HH:mm") ?? ""
                        };
                        sw.WriteLine(string.Join(",", vals.Select(CsvUtils.Escape)));
                    }
                }
                MessageBox.Show($"已导出 {_allRows.Count} 条。", "成功",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    /// <summary>
    /// 网络设备行模型（列表展示 + 详情入口）。
    /// 网络状态/Ping延迟/最后检测 在“全部检测”期间会被实时更新，故实现 INPC 让表格即时刷新；
    /// 其余字段在加载后只读，保持普通属性。
    /// </summary>
    public class NetworkDeviceItem : INotifyPropertyChanged
    {
        public string Site { get; set; } = "";
        public string Floor { get; set; } = "";
        public string AssetName { get; set; } = "";
        public string DeviceType { get; set; } = "";
        public string Model { get; set; } = "";
        public string IpAddress { get; set; } = "";
        public string MacAddress { get; set; } = "";
        public string OwnerName { get; set; } = "";
        public string Department { get; set; } = "";
        public string Brand { get; set; } = "";
        public string SwNo { get; set; } = "";
        public string HostSn { get; set; } = "";
        public string AssetStatus { get; set; } = "";

        private string _netStatus = "";
        public string NetStatus
        {
            get => _netStatus;
            set
            {
                if (_netStatus == value) return;
                _netStatus = value;
                OnPropertyChanged(nameof(NetStatus));
                OnPropertyChanged(nameof(NetStatusDisplay));
                OnPropertyChanged(nameof(NetStatusBrush));
            }
        }

        private int? _pingLatency;
        public int? PingLatency
        {
            get => _pingLatency;
            set { if (_pingLatency == value) return; _pingLatency = value; OnPropertyChanged(nameof(PingLatency)); }
        }

        private DateTime? _lastCheckTime;
        public DateTime? LastCheckTime
        {
            get => _lastCheckTime;
            set
            {
                if (_lastCheckTime == value) return;
                _lastCheckTime = value;
                OnPropertyChanged(nameof(LastCheckTime));
                OnPropertyChanged(nameof(LastCheckDisplay));
            }
        }

        /// <summary>最后检测显示（无记录显示 “—”）</summary>
        public string LastCheckDisplay => LastCheckTime?.ToString("yyyy-MM-dd HH:mm") ?? "—";

        /// <summary>未知（含从未检测 NULL）统一显示“未知”</summary>
        public string NetStatusDisplay => NetStatusVisuals.Display(NetStatus);

        /// <summary>网络状态色点（主题语义色，列表/详情共用一套映射）</summary>
        public Brush NetStatusBrush => NetStatusVisuals.ResolveBrush(NetStatus);

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string propertyName)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
```

## File: ITAssetManager.Wpf/NetworkScanWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.NetworkScanWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="网络扫描" Width="860" Height="680"
        WindowStartupLocation="CenterOwner"
        Background="{StaticResource WindowBgBrush}"
        Loaded="Window_Loaded"
        Closing="Window_Closing">
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>

        <!-- 扫描参数 -->
        <Border Grid.Row="0" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="8" Padding="12,10" Margin="0,0,0,10">
            <StackPanel>
                <WrapPanel>
                    <TextBlock Text="IP 范围" VerticalAlignment="Center" Foreground="{StaticResource MutedTextBrush}"
                               FontSize="{StaticResource FontSizeSmall}" />
                    <TextBlock Text="开始：" VerticalAlignment="Center" Margin="12,0,4,0"
                               Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" />
                    <TextBox x:Name="txtStart" Width="120" Height="30" VerticalAlignment="Center"
                             FontSize="{StaticResource FontSizeBody}" Padding="6,2" Text="10.10.1.1" />
                    <TextBlock Text="结束：" VerticalAlignment="Center" Margin="12,0,4,0"
                               Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" />
                    <TextBox x:Name="txtEnd" Width="120" Height="30" VerticalAlignment="Center"
                             FontSize="{StaticResource FontSizeBody}" Padding="6,2" Text="10.10.1.254" />
                    <CheckBox x:Name="chkPing" Content="Ping（必选）" IsChecked="True" IsEnabled="False"
                              VerticalAlignment="Center" Margin="20,0,0,0" Foreground="{StaticResource TextBrush}" />
                    <CheckBox x:Name="chkTcp" Content="TCP 端口 22/80/443" IsChecked="True"
                              VerticalAlignment="Center" Margin="16,0,0,0" Foreground="{StaticResource TextBrush}" />
                    <CheckBox x:Name="chkSnmp" Content="SNMP" IsChecked="False" IsEnabled="False"
                              ToolTip="SNMP 采集将在 Phase 4 开放（架构已预留）"
                              VerticalAlignment="Center" Margin="16,0,0,0" Foreground="{StaticResource MutedTextBrush}" />
                    <CheckBox x:Name="chkArpOnlineOnly" Content="ARP 跳过缓存残留" IsChecked="True"
                              VerticalAlignment="Center" Margin="16,0,0,0" Foreground="{StaticResource TextBrush}"
                              ToolTip="勾选后 ARP 补充仅采纳活跃邻居（Reachable/Delay/Probe/Permanent），跳过 Stale/Unreachable/Incomplete 缓存残留，减少幽灵主机；取消勾选可纳入静默但在线的设备（Stale 条目）。" />
                </WrapPanel>
                <StackPanel Orientation="Horizontal" Margin="0,10,0,0">
                    <Button x:Name="btnStart" Style="{StaticResource PrimaryButton}" Padding="14,6"
                            Click="BtnStartScan_Click">
                        <TextBlock x:Name="txtBtnStart" Text="开始扫描" />
                    </Button>
                    <TextBlock Text="地址数超过 1024 只探测前 1024 个（防误扫大网段）" VerticalAlignment="Center"
                               Margin="14,0,0,0" Foreground="{StaticResource MutedTextBrush}"
                               FontSize="{StaticResource FontSizeSmall}" />
                </StackPanel>
            </StackPanel>
        </Border>

        <!-- 扫描日志 -->
        <Border Grid.Row="1" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="8" Padding="12,10" Margin="0,0,0,10">
            <StackPanel>
                <TextBlock Text="扫描日志" FontWeight="Bold" Foreground="{StaticResource TextBrush}"
                           FontSize="{StaticResource FontSizeBody}" Margin="0,0,0,6" />
                <TextBox x:Name="txtLog" IsReadOnly="True" Height="110" VerticalScrollBarVisibility="Auto"
                         FontSize="{StaticResource FontSizeSmall}" TextWrapping="Wrap"
                         Background="#0F1115" Foreground="{StaticResource TextBrush}"
                         BorderBrush="{StaticResource BorderBrush}" BorderThickness="1"
                         Padding="8,6" />
            </StackPanel>
        </Border>

        <!-- 扫描结果 -->
        <Border Grid.Row="2" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="8" Padding="12,10">
            <Grid>
                <Grid.RowDefinitions>
                    <RowDefinition Height="Auto" />
                    <RowDefinition Height="*" />
                </Grid.RowDefinitions>
                <TextBlock Grid.Row="0" FontWeight="Bold" Foreground="{StaticResource TextBrush}"
                           FontSize="{StaticResource FontSizeBody}" Margin="0,0,0,8">
                    <Run Text="扫描结果" /><Run x:Name="lblResultCount" Text="" Foreground="{StaticResource MutedTextBrush}" />
                </TextBlock>
                <DataGrid x:Name="dgvResults" Grid.Row="1" AutoGenerateColumns="False"
                          HeadersVisibility="Column" GridLinesVisibility="Horizontal"
                          HorizontalGridLinesBrush="{StaticResource GridLineBrush}"
                          BorderThickness="0" Background="Transparent" EnableRowVirtualization="True"
                          SelectionMode="Extended">
                    <DataGrid.Columns>
                        <DataGridCheckBoxColumn Header="入库" Binding="{Binding IsSelected}" Width="50" />
                        <DataGridTextColumn Header="状态" Binding="{Binding Status}" Width="70" />
                        <DataGridTextColumn Header="IP 地址" Binding="{Binding Ip}" Width="125" />
                        <DataGridTextColumn Header="MAC 地址" Binding="{Binding MacDisplay}" Width="140" />
                        <DataGridTextColumn Header="响应时间" Binding="{Binding LatencyDisplay}" Width="85" />
                        <DataGridTextColumn Header="主机名" Binding="{Binding HostDisplay}" Width="*" MaxWidth="420" />
                        <DataGridTextColumn Header="开放端口" Binding="{Binding PortsDisplay}" Width="130" />
                    </DataGrid.Columns>
                </DataGrid>
                <TextBlock Style="{StaticResource EmptyHint}" Text="尚未扫描"
                           Visibility="{Binding Items.Count, ElementName=dgvResults, Converter={StaticResource CountToVis}}" />
            </Grid>
        </Border>

        <!-- 底部操作 -->
        <StackPanel Grid.Row="3" Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,10,0,0">
            <Button x:Name="btnAddToLedger" Content="添加到网络设备资产" Padding="14,7" Margin="0,0,10,0"
                    Style="{StaticResource PrimaryButton}" Click="BtnAddToLedger_Click" />
            <Button Content="关闭" Width="90" Height="34" Style="{StaticResource SecondaryButton}"
                    Click="BtnClose_Click" />
        </StackPanel>
    </Grid>
</Window>
```

## File: ITAssetManager.Wpf/NetworkScanWindow.xaml.cs
```csharp
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 网络扫描（Phase 3）：任意起止 IP 范围扫描，复用 LanScanner.ScanRangeAsync（Ping + ARP + 反向 DNS，
    /// 与资产收集的网段扫描同一并行管线），可选 TCP 端口探测（22/80/443），结果勾选后一键入库为网络设备。
    /// SNMP 复选框为 Phase 4 预留，本阶段禁用。
    /// </summary>
    public partial class NetworkScanWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly ObservableCollection<ScanResultItem> _results = new();
        private CancellationTokenSource? _scanCts;

        public NetworkScanWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            dgvResults.ItemsSource = _results;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            txtStart.Focus();
        }

        /// <summary>开始扫描；运行中再点变为取消</summary>
        private async void BtnStartScan_Click(object sender, RoutedEventArgs e)
        {
            if (_scanCts != null)
            {
                _scanCts.Cancel();
                return; // 按钮恢复由 finally 处理
            }

            if (!IPAddress.TryParse(txtStart.Text.Trim(), out IPAddress start) ||
                !IPAddress.TryParse(txtEnd.Text.Trim(), out IPAddress end))
            {
                MessageBox.Show("请输入合法的 IPv4 开始/结束地址！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _scanCts = new CancellationTokenSource();
            txtStart.IsEnabled = false;
            txtEnd.IsEnabled = false;
            chkTcp.IsEnabled = false;
            txtBtnStart.Text = "取消扫描";
            txtLog.Clear();
            _results.Clear();
            lblResultCount.Text = "";

            try
            {
                // 1) 范围扫描（复用 LanScanner：Ping + ARP + 反向 DNS）
                List<LanScanEntry> found = await LanScanner.ScanRangeAsync(start, end, AppendLog, _scanCts.Token,
                    arpOnlineOnly: chkArpOnlineOnly.IsChecked != false);

                // 2) 可选 TCP 端口探测（逐主机并行，端口走统一 NetworkDiagnosticsService）
                if (chkTcp.IsChecked == true && found.Count > 0)
                {
                    AppendLog($"正在探测 TCP 端口（{string.Join("/", NetworkDiagnosticsService.DefaultPorts)}，按主机并行 16）…");
                    CancellationToken probeToken = _scanCts.Token;
                    using (SemaphoreSlim gate = new SemaphoreSlim(16))
                    {
                        List<Task> tasks = found.Select(entry => Task.Run(() =>
                        {
                            if (probeToken.IsCancellationRequested) return; // 已取消的主机不再探测
                            gate.Wait();
                            try
                            {
                                List<PortProbeResult> ports = NetworkDiagnosticsService.ProbePorts(entry.Ip, NetworkDiagnosticsService.DefaultPorts);
                                string open = string.Join(",", ports.Where(p => p.Open).Select(p => p.Port.ToString()));
                                Dispatcher.Invoke(() => _results.Add(new ScanResultItem
                                {
                                    Ip = entry.Ip,
                                    RoundTripMs = entry.RoundTripMs,
                                    DnsName = entry.DnsName ?? "",
                                    MacAddress = entry.MacAddress ?? "",
                                    PortsText = open
                                }));
                            }
                            catch { /* 单台探测失败忽略 */ }
                            finally { gate.Release(); }
                        })).ToList();
                        await Task.WhenAll(tasks);
                    }
                    AppendLog("TCP 探测完成。");
                }
                else
                {
                    foreach (LanScanEntry entry in found)
                    {
                        _results.Add(new ScanResultItem
                        {
                            Ip = entry.Ip,
                            RoundTripMs = entry.RoundTripMs,
                            DnsName = entry.DnsName ?? "",
                            MacAddress = entry.MacAddress ?? ""
                        });
                    }
                }

                // 按 IP 数值排序展示
                var ordered = _results.OrderBy(r => IpToUint(r.Ip)).ToList();
                _results.Clear();
                foreach (var r in ordered) _results.Add(r);

                lblResultCount.Text = $"：共 {found.Count} 台在线设备";
                if (found.Count == 0)
                {
                    AppendLog("未发现在线设备（可能范围有误或网段隔离）。");
                }
            }
            catch (OperationCanceledException)
            {
                AppendLog("扫描已取消。");
            }
            finally
            {
                _scanCts?.Dispose();
                _scanCts = null;
                txtStart.IsEnabled = true;
                txtEnd.IsEnabled = true;
                chkTcp.IsEnabled = true;
                txtBtnStart.Text = "开始扫描";
            }
        }

        /// <summary>勾选设备一键入库为网络设备（管理员；按 IP 查重，已存在自动跳过）</summary>
        private async void BtnAddToLedger_Click(object sender, RoutedEventArgs e)
        {
            var selected = _results.Where(r => r.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请先勾选要入库的设备！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("添加设备为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            btnAddToLedger.IsEnabled = false;
            try
            {
                int added = 0, skipped = 0;
                StringBuilder skippedNote = new StringBuilder();
                foreach (ScanResultItem item in selected)
                {
                    var (ok, swNo, reason) = await _assetRepository.AddDiscoveredNetworkDeviceAsync(
                        item.Ip, item.DnsName ?? "", item.MacAddress ?? "", CurrentUser.RealName ?? "Admin");
                    if (ok)
                    {
                        added++;
                        item.Status = $"已入库 {swNo}";
                    }
                    else
                    {
                        skipped++;
                        item.Status = "跳过";
                        skippedNote.AppendLine($"  {item.Ip} → {reason}（{swNo}）");
                    }
                }

                string msg = $"入库完成：成功 {added} 台，跳过 {skipped} 台。";
                if (skipped > 0) msg += Environment.NewLine + "跳过明细：" + Environment.NewLine + skippedNote;
                MessageBox.Show(msg, "入库结果", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("入库失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnAddToLedger.IsEnabled = true;
            }
        }

        private void AppendLog(string line)
        {
            try
            {
                Dispatcher.Invoke(() =>
                {
                    txtLog.AppendText(line + Environment.NewLine);
                    txtLog.ScrollToEnd();
                });
            }
            catch
            {
                // 窗口已关闭时忽略（扫描仍在后台收尾）
            }
        }

        private static uint IpToUint(string ip)
        {
            if (IPAddress.TryParse(ip, out IPAddress? addr) && addr.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
            {
                byte[] b = addr.GetAddressBytes();
                return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
            }
            return 0;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            _scanCts?.Cancel();
            Close();
        }

        /// <summary>关窗时取消进行中的扫描（含 Esc/X 关闭），避免后台任务白跑消耗网络与线程</summary>
        private void Window_Closing(object sender, CancelEventArgs e)
        {
            _scanCts?.Cancel();
        }
    }

    /// <summary>扫描结果行模型（勾选入库；Status 入库后变为“已入库/跳过”）</summary>
    public class ScanResultItem : INotifyPropertyChanged
    {
        public string Ip { get; set; } = "";
        public int? RoundTripMs { get; set; }
        public string DnsName { get; set; } = "";
        public string MacAddress { get; set; } = "";
        public string PortsText { get; set; } = "";
        public bool IsSelected { get; set; } = true;

        private string _status = "在线";
        public string Status
        {
            get => _status;
            set { if (_status == value) return; _status = value; OnPropertyChanged(nameof(Status)); }
        }

        public string LatencyDisplay => RoundTripMs.HasValue ? RoundTripMs.Value + " ms" : "—";
        public string MacDisplay => string.IsNullOrEmpty(MacAddress) ? "—" : MacAddress;
        public string HostDisplay => string.IsNullOrEmpty(DnsName) ? "—" : DnsName;
        public string PortsDisplay => string.IsNullOrEmpty(PortsText) ? "—" : PortsText;

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string propertyName)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
```

## File: ITAssetManager.Wpf/WmiScriptAuditWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.WmiScriptAuditWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="WMI 放行脚本审计" Width="980" Height="560" MinWidth="760" MinHeight="420"
        WindowStartupLocation="CenterOwner"
        Background="{StaticResource WindowBgBrush}">
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>

        <TextBlock FontSize="{StaticResource FontSizeMedium}" FontWeight="Bold"
                   Foreground="{StaticResource TextBrush}" Margin="0,0,0,12"
                   Text="WMI 放行脚本审计记录（谁 / 何时 / 对哪些主机生成，是否已在目标机执行）" />

        <Border Grid.Row="1" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="14">
            <Grid>
                <DataGrid x:Name="dgvLogs" AutoGenerateColumns="False" IsReadOnly="True"
                          SelectionMode="Single" SelectionUnit="FullRow"
                          HeadersVisibility="Column" GridLinesVisibility="Horizontal"
                          HorizontalGridLinesBrush="{StaticResource GridLineBrush}"
                          BorderThickness="0" Background="{StaticResource CardBrush}"
                          CanUserSortColumns="True" EnableRowVirtualization="True">
                    <DataGrid.Columns>
                        <DataGridTextColumn Header="生成时间" Binding="{Binding GeneratedAt}" Width="130" />
                        <DataGridTextColumn Header="操作人" Binding="{Binding Operator}" Width="90" />
                        <DataGridTextColumn Header="主机数" Binding="{Binding HostCount}" Width="60" />
                        <DataGridTextColumn Header="目标主机" Binding="{Binding Hosts}" Width="*" MaxWidth="420" />
                        <DataGridTextColumn Header="脚本路径" Binding="{Binding ScriptPath}" Width="280" />
                        <DataGridTextColumn Header="已执行时间" Binding="{Binding ExecutedAt}" Width="130" />
                        <DataGridTextColumn Header="执行人" Binding="{Binding ExecutedBy}" Width="90" />
                    </DataGrid.Columns>
                </DataGrid>
                <TextBlock Style="{StaticResource EmptyHint}" Text="暂无审计记录（生成 WMI 放行脚本后自动记录）"
                           Visibility="{Binding Items.Count, ElementName=dgvLogs, Converter={StaticResource CountToVis}}" />
            </Grid>
        </Border>

        <StackPanel Grid.Row="2" Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,12,0,0">
            <Button x:Name="btnMarkExecuted" Content="标记选中记录已执行" Style="{StaticResource SecondaryButton}"
                    Padding="12,6" Margin="0,0,10,0" Click="BtnMarkExecuted_Click" />
            <Button Content="关闭" Width="90" Height="34" Style="{StaticResource SecondaryButton}"
                    Click="BtnClose_Click" />
        </StackPanel>
    </Grid>
</Window>
```

## File: ITAssetManager.Wpf/WmiScriptAuditWindow.xaml.cs
```csharp
using System;
using System.Collections.ObjectModel;
using System.Data;
using System.Windows;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// WMI 放行脚本审计记录窗口（P3-2）：展示生成/导出记录（谁/何时/哪些主机/脚本路径），
    /// 支持把选中记录标记为「已在目标机执行」——脚本在目标机手动运行，程序无法自动感知，
    /// 由运维人员在执行后回填，形成 生成→下发→执行 的可追溯闭环。
    /// </summary>
    public partial class WmiScriptAuditWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly ObservableCollection<WmiScriptLogRow> _rows = new();

        public WmiScriptAuditWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            dgvLogs.ItemsSource = _rows;
            Loaded += async (_, _) => await ReloadAsync();
        }

        private async System.Threading.Tasks.Task ReloadAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetWmiScriptLogsAsync();
                _rows.Clear();
                if (dt != null)
                {
                    foreach (DataRow r in dt.Rows)
                    {
                        _rows.Add(new WmiScriptLogRow
                        {
                            LogId = Convert.ToInt32(r["Log_ID"]),
                            GeneratedAt = Convert.ToDateTime(r["Generated_At"]).ToString("yyyy-MM-dd HH:mm:ss"),
                            Operator = r["Operator"]?.ToString() ?? "",
                            HostCount = Convert.ToInt32(r["Host_Count"]),
                            Hosts = r["Hosts"]?.ToString() ?? "",
                            ScriptPath = r["Script_Path"]?.ToString() ?? "",
                            ExecutedAt = r["Executed_At"] == DBNull.Value
                                ? ""
                                : Convert.ToDateTime(r["Executed_At"]).ToString("yyyy-MM-dd HH:mm:ss"),
                            ExecutedBy = r["Executed_By"]?.ToString() ?? ""
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载审计记录失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnMarkExecuted_Click(object sender, RoutedEventArgs e)
        {
            if (dgvLogs.SelectedItem is not WmiScriptLogRow row)
            {
                MessageBox.Show("请先选择一条审计记录。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (row.ExecutedAt.Length > 0)
            {
                MessageBox.Show("该记录已标记为已执行。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            bool ok = await _assetRepository.MarkWmiScriptExecutedAsync(row.LogId, CurrentUser.RealName ?? "Admin");
            if (ok)
            {
                await ReloadAsync();
            }
            else
            {
                MessageBox.Show("标记失败（记录可能已被其他操作更新）。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }

    /// <summary>审计记录展示行（DataRow → 可绑定对象，含 Log_ID 供标记操作）</summary>
    public class WmiScriptLogRow
    {
        public int LogId { get; set; }
        public string GeneratedAt { get; set; } = "";
        public string Operator { get; set; } = "";
        public int HostCount { get; set; }
        public string Hosts { get; set; } = "";
        public string ScriptPath { get; set; } = "";
        public string ExecutedAt { get; set; } = "";
        public string ExecutedBy { get; set; } = "";
    }
}
```
