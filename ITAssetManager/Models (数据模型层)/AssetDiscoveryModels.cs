using System;
using System.Collections.Generic;

namespace ITAssetManager
{
    /// <summary>
    /// 远程连接凭据：默认使用当前 Windows 登录凭据；也可指定域账号或启用 Windows LAPS 动态凭据
    /// </summary>
    public class DiscoveryCredentials
    {
        public bool UseCurrentUser { get; set; } = true;
        public string Domain { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;

        /// <summary>是否使用 Windows LAPS 动态查询目标主机的专属本地管理员密码</summary>
        public bool UseLaps { get; set; } = false;
        /// <summary>LAPS 本地管理员账号名（默认 Administrator）</summary>
        public string LapsAccount { get; set; } = "Administrator";
        /// <summary>首选采集协议模式：Auto / WinRM / DCOM / SSH</summary>
        public string ProtocolMode { get; set; } = "Auto";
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

        /// <summary>实际采集通信协议：WinRM (5985/5986), WMI/DCOM (135), SSH (22), SNMP (161)</summary>
        public string Protocol { get; set; } = "WMI";

        /// <summary>采集备注说明（如通过多凭据池切换采集成功等）</summary>
        public string Notes { get; set; } = string.Empty;

        /// <summary>硬件配置漂移详情（如内存降级、硬盘被拔除/替换）</summary>
        public string DriftDetails { get; set; } = string.Empty;

        /// <summary>
        /// 是否属于未经授权的硬件异常降级/私拆盗窃嫌疑（如内存缩水、独显拆除、硬盘调包）
        /// 当此标志为 true 时，强行拦截普通“批量入库”，必须走“硬件变更与减配审计复核”审批流
        /// </summary>
        public bool IsUnauthorizedDowngrade { get; set; }

        /// <summary>硬件配置吻合率/完整性得分 (0~100)</summary>
        public int HardwareIntegrityRate { get; set; } = 100;

        /// <summary>是否配备高价值独立显卡 (NVIDIA / AMD / Intel Arc)</summary>
        public bool HasDedicatedGpu
        {
            get
            {
                string vc = VideoController ?? string.Empty;
                if (string.IsNullOrWhiteSpace(vc)) return false;
                return vc.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
                       vc.Contains("GeForce", StringComparison.OrdinalIgnoreCase) ||
                       vc.Contains("RTX", StringComparison.OrdinalIgnoreCase) ||
                       vc.Contains("GTX", StringComparison.OrdinalIgnoreCase) ||
                       vc.Contains("Quadro", StringComparison.OrdinalIgnoreCase) ||
                       vc.Contains("Tesla", StringComparison.OrdinalIgnoreCase) ||
                       vc.Contains("Radeon", StringComparison.OrdinalIgnoreCase) ||
                       vc.Contains("Arc", StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>对账对齐度得分（0~100）</summary>
        public int ReconciliationScore { get; set; }

        /// <summary>主板全局唯一硬件标识 UUID (Win32_ComputerSystemProduct UUID)</summary>
        public string DeviceUuid { get; set; } = string.Empty;

        /// <summary>MAC 厂商指纹（由 IEEE OUI 数据库推断，如 Apple, Dell, Cisco, Hikvision）</summary>
        public string MacVendor { get; set; } = string.Empty;

        /// <summary>网络与外设智能类别（计算机终端/网络交换/打印外设/安防监控等）</summary>
        public string DeviceCategory { get; set; } = string.Empty;

        /// <summary>是否为私有随机 MAC（iOS/Android/Win11 随机硬件地址）</summary>
        public bool IsRandomizedMac { get; set; }

        /// <summary>多因子对账判定依据（如：UUID 精准匹配 / 序列号+主机名双因子认证）</summary>
        public string MatchEvidence { get; set; } = string.Empty;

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
        public string MemoryType { get; set; } = string.Empty;    // DDR3 / DDR4 / DDR5
        public string MemoryDetail { get; set; } = string.Empty;  // 各插槽条目明细
        public string MemorySlots { get; set; } = string.Empty;   // 已用/总插槽数，如 已用 2/4 槽 (尚有 2 槽可扩容)
        public string HardDisk { get; set; } = string.Empty;
        public string OS { get; set; } = string.Empty;
        public string Antivirus { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;     // 当前登录用户（AD 反查前为域账号/本地账号；反查后为真实姓名）

        // —— 实机健康与行为遥测（Agent 本机采集上报）——
        /// <summary>SSD/磁盘 SMART 剩余健康寿命百分比 (0~100，未采集到时为 null)</summary>
        public int? SsdRemainingLifePercent { get; set; }
        /// <summary>近 30 天系统蓝屏/BugCheck 异常重启次数（Event ID 1001，未采集到时为 null）</summary>
        public int? BsodCount30d { get; set; }
        /// <summary>近 14 天高频交互式登录主使用人（Event ID 4624，已剔除 IT/服务账号）</summary>
        public string PrimaryUser14d { get; set; } = string.Empty;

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
        public List<HotfixInfo> Hotfixes { get; set; } = new List<HotfixInfo>();
        public SecurityHealthInfo SecurityHealth { get; set; } = new SecurityHealthInfo();

        // —— 移动存储插拔取证与数字痕迹 ——
        public List<UsbHistoryRecord> UsbHistories { get; set; } = new List<UsbHistoryRecord>();
        public int UsbHistoryCount => UsbHistories.Count;
        public bool HasUncontrolledUsb => UsbHistories.Any(x => !x.IsAuthorized);

        // —— 网络 / 电池 / 硬盘 / 开机 / 显示器（新增采集）——
        public string IPAddress { get; set; } = string.Empty;      // 本机 IPv4 列表（分号分隔，过滤虚拟网卡与 IPv6）
        // [未来升级预留] 支持 IPv6 地址采集与展示字段
        // public string IPv6Address { get; set; } = string.Empty;
        public string MacAddress { get; set; } = string.Empty;     // 本机 MAC 列表（分号分隔，过滤虚拟网卡）
        public string BatteryHealth { get; set; } = string.Empty;  // 电池健康度（笔记本；台式机为空）
        public string DiskInterfaceType { get; set; } = string.Empty; // 硬盘接口/介质类型（SATA SSD / NVMe / SATA HDD）
        public string DiskModel { get; set; } = string.Empty;         // 硬盘商业型号明细（如 Samsung SSD 980 500GB）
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

        // —— 终端管理与 Windows 11 升级评估 ——
        public string InTune { get; set; } = string.Empty;          // InTune 纳管（Yes/No）
        public string Automox { get; set; } = string.Empty;         // Automox 客户端（Yes/No）
        public string AutomoxRemark { get; set; } = string.Empty;   // Automox 备注/版本
        public string CanupgradeToWin11 { get; set; } = string.Empty; // 能否升级 Win11 (Yes/No/Already Win 11)
        public string UpgradeToWin11Remark { get; set; } = string.Empty; // Win11 评估备注/阻碍瓶颈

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

        public string StatusBg => Success ? "#1810B981" : "#18EF4444";
        public string StatusFg => Success ? "#10B981" : "#EF4444";

        public string FailureCategoryBg => FailureCategory switch
        {
            "成功" => "#1810B981",
            "RPC不可达" => "#18F59E0B",
            "权限不足" => "#18EF4444",
            "超时" => "#1864748B",
            "离线/网络" => "#1894A3B8",
            _ => "#1864748B"
        };

        public string FailureCategoryFg => FailureCategory switch
        {
            "成功" => "#10B981",
            "RPC不可达" => "#D97706",
            "权限不足" => "#EF4444",
            "超时" => "#64748B",
            "离线/网络" => "#64748B",
            _ => "#64748B"
        };

        public string CompareResultBg => CompareResult switch
        {
            "与台账一致" or "归并更新" => "#1810B981",
            "新资产" or "影子资产 (未入账)" or "影子资产" => "#188B5CF6",
            "配置变化" or "硬件配置漂移" or "硬件漂移" => "#18F59E0B",
            "疑似换机" or "IP漂移" => "#18EF4444",
            _ => "#1864748B"
        };

        public string CompareResultFg => CompareResult switch
        {
            "与台账一致" or "归并更新" => "#10B981",
            "新资产" or "影子资产 (未入账)" or "影子资产" => "#8B5CF6",
            "配置变化" or "硬件配置漂移" or "硬件漂移" => "#D97706",
            "疑似换机" or "IP漂移" => "#EF4444",
            _ => "#64748B"
        };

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
        public string InstallDate { get; set; } = string.Empty;
        public string InstallLocation { get; set; } = string.Empty;
        public string CollectedAt { get; set; } = string.Empty;
        public double? EstimatedSizeMB { get; set; }
        public string InstallSource { get; set; } = "HKLM"; // HKLM 或 HKCU
        public string Architecture { get; set; } = "x64";    // x86 / x64 / UWP
        public string UninstallString { get; set; } = string.Empty;
        public string CanonicalName { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
    }

    /// <summary>
    /// 系统已安装补丁条目（写入 Assets_Hotfixes 表）
    /// </summary>
    public class HotfixInfo
    {
        public string HotfixCode { get; set; } = string.Empty; // 如 "KB5034441"
        public string Description { get; set; } = string.Empty;
        public string InstalledOn { get; set; } = string.Empty;
        public string InstalledBy { get; set; } = string.Empty;
    }

    /// <summary>
    /// 终端防病毒与系统安全健康度（写入 Assets_Security 表）
    /// </summary>
    public class SecurityHealthInfo
    {
        public string AntivirusProduct { get; set; } = string.Empty;
        public bool IsRealTimeProtectionEnabled { get; set; } = false;
        public bool IsDefinitionsUpToDate { get; set; } = false;
        public bool IsFirewallEnabled { get; set; } = false;
        public DateTime? LastScanTime { get; set; }
    }

    /// <summary>
    /// 全网已装软件聚合汇总条目
    /// </summary>
    public class GlobalSoftwareSummary
    {
        public string DisplayName { get; set; } = string.Empty;
        public string Publisher { get; set; } = string.Empty;
        public int InstallCount { get; set; }
        public string SampleVersion { get; set; } = string.Empty;
        public string LatestCollectedAt { get; set; } = string.Empty;
        public string CanonicalName { get; set; } = string.Empty;
        public string Category { get; set; } = "未分类";

        /// <summary>
        /// 极简视图综合软件名（优先展示规范产品名，无规范名时展示原始采集名）
        /// </summary>
        public string BestName => !string.IsNullOrWhiteSpace(CanonicalName) ? CanonicalName : DisplayName;
    }

    /// <summary>
    /// 安装了某软件的资产设备穿透条目
    /// </summary>
    public class SoftwareInstalledAsset
    {
        public string SwNo { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Site { get; set; } = string.Empty;
        public string IPAddress { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string DisplayVersion { get; set; } = string.Empty;
        public string InstallDate { get; set; } = string.Empty;
        public string InstallLocation { get; set; } = string.Empty;
        public string CollectedAt { get; set; } = string.Empty;
        public double? EstimatedSizeMB { get; set; }
        public string InstallSource { get; set; } = "HKLM";
        public string Architecture { get; set; } = "x64";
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
