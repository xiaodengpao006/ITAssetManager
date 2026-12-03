using System;
using System.Collections.Generic;

namespace ITAssetManager
{
    /// <summary>
    /// U 盘/移动存储历史插拔数字取证实体（提取自 USBSTOR 注册表、事件日志与挂载卷标）
    /// </summary>
    public class UsbHistoryRecord
    {
        public int LogId { get; set; }
        public string SwNo { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;

        /// <summary>移动介质商业名称/型号（如 SanDisk Ultra 3.0 / Kingston DataTraveler）</summary>
        public string DeviceName { get; set; } = string.Empty;

        /// <summary>硬件唯一物理序列号（S/N，法医级证据指纹）</summary>
        public string DeviceSerial { get; set; } = string.Empty;

        /// <summary>硬件厂商与产品标识（VID / PID）</summary>
        public string VendorId { get; set; } = string.Empty;

        /// <summary>历史分配盘符（如 E: 或 G:）</summary>
        public string DriveLetter { get; set; } = string.Empty;

        /// <summary>卷标名称（如 WORK_BACKUP）</summary>
        public string VolumeLabel { get; set; } = string.Empty;

        /// <summary>首次接入时间</summary>
        public DateTime? FirstConnected { get; set; }

        /// <summary>最近插拔时间</summary>
        public DateTime? LastConnected { get; set; }

        /// <summary>最后插拔时登录的员工账户（如 DOMAIN\zhangsan）</summary>
        public string LastUser { get; set; } = string.Empty;

        /// <summary>是否属于企业白名单受信设备</summary>
        public bool IsAuthorized { get; set; }

        /// <summary>展示状态标签</summary>
        public string StatusBadge => IsAuthorized ? "✅ 企业受信" : "🚨 私人外来";

        /// <summary>展示颜色</summary>
        public string StatusColor => IsAuthorized ? "#10B981" : "#EF4444";
        public string StatusBg => IsAuthorized ? "#1810B981" : "#18EF4444";

        /// <summary>首次接入友好格式</summary>
        public string FirstConnectedDisplay => FirstConnected.HasValue ? FirstConnected.Value.ToString("yyyy-MM-dd HH:mm") : "—";

        /// <summary>最近插拔友好格式</summary>
        public string LastConnectedDisplay => LastConnected.HasValue ? LastConnected.Value.ToString("yyyy-MM-dd HH:mm") : "—";
    }

    /// <summary>
    /// 企业受信受控移动存储白名单实体（在 IT 资产库合规登记的受控 U 盘）
    /// </summary>
    public class AuthorizedUsbDevice
    {
        public int Id { get; set; }

        /// <summary>U 盘硬件唯一序列号（识别准入核心）</summary>
        public string DeviceSerial { get; set; } = string.Empty;

        /// <summary>型号规格（如 闪迪酷豆 64GB 硬件加密版）</summary>
        public string DeviceName { get; set; } = string.Empty;

        /// <summary>标称容量（如 64GB / 128GB）</summary>
        public string Capacity { get; set; } = string.Empty;

        /// <summary>保管领用人</summary>
        public string AssignedTo { get; set; } = string.Empty;

        /// <summary>所属部门</summary>
        public string Department { get; set; } = string.Empty;

        /// <summary>安全权限级别（受控读写 / 硬件加密专用 / 仅内网专用）</summary>
        public string SecurityLevel { get; set; } = "受控读写";

        /// <summary>登记录入时间</summary>
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>录入经办人</summary>
        public string Operator { get; set; } = string.Empty;

        /// <summary>备注说明</summary>
        public string Remark { get; set; } = string.Empty;
    }

    /// <summary>
    /// 移动存储安全管控策略模式
    /// </summary>
    public enum UsbPolicyMode
    {
        /// <summary>正常放行模式（允许读写）</summary>
        Normal = 0,

        /// <summary>强制只读防泄密（WriteProtect=1：允许读取，禁止拷出，防商业机密外流）</summary>
        ReadOnly = 1,

        /// <summary>彻底禁用移动存储（USBSTOR Start=4：禁止一切移动存储，鼠标键盘打印机不受影响）</summary>
        Blocked = 2
    }

    /// <summary>
    /// 员工离职退库外接存储风险评估结果
    /// </summary>
    public class UsbRiskAssessment
    {
        public bool HasRecentUncontrolledUsb { get; set; }
        public int RecentDays { get; set; } = 30;
        public int UncontrolledUsbCount { get; set; }
        public List<UsbHistoryRecord> RiskyDevices { get; set; } = new List<UsbHistoryRecord>();
        public string RiskSummary => HasRecentUncontrolledUsb
            ? $"🚨 离职安全警告：近 {RecentDays} 天内曾接入 {UncontrolledUsbCount} 次未经授权的私人外来移动存储，存在敏感数据拷贝风险！"
            : $"✅ 移动存储审计合规：近 {RecentDays} 天内未检测到非受信移动存储接入。";
    }

    /// <summary>
    /// 全网移动存储合规与审计明细条目（联查资产台账与白名单）
    /// </summary>
    public class UsbAuditRecord : UsbHistoryRecord
    {
        public string OwnerName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Site { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;
        public string AssetStatus { get; set; } = string.Empty;

        /// <summary>设备存储介质形态分类</summary>
        public string StorageTypeCategory
        {
            get
            {
                string name = (DeviceName ?? "").ToLowerInvariant();
                string vol = (VolumeLabel ?? "").ToLowerInvariant();
                if (name.Contains("hard drive") || name.Contains("hdd") || name.Contains("ssd") ||
                    name.Contains("seagate") || name.Contains("western digital") || name.Contains("wd ") ||
                    name.Contains("elements") || name.Contains("backup plus") || name.Contains("extreme") ||
                    name.Contains("expansion") || name.Contains("toshiba") || name.Contains("passport") ||
                    name.Contains("ultra touch") || name.Contains("portable"))
                {
                    return "💽 移动硬盘";
                }
                if (name.Contains("key") || name.Contains("token") || name.Contains("dongle") ||
                    name.Contains("ftsafe") || name.Contains("epass") || name.Contains("smart card"))
                {
                    return "🔑 加密狗/Token";
                }
                return "💾 移动U盘";
            }
        }

        /// <summary>是否为大容量移动硬盘（高危防泄密资产）</summary>
        public bool IsLargeExternalDrive => StorageTypeCategory == "💽 移动硬盘";

        /// <summary>挂载状态（按最近接入时间在24小时内判定是否可能在线）</summary>
        public bool IsRecentlyConnected => LastConnected.HasValue && (DateTime.Now - LastConnected.Value).TotalHours <= 24;

        public string MountStateBadge => IsRecentlyConnected ? "🟢 近期活跃/在线" : "⚪ 离线历史痕迹";
        public string MountStateColor => IsRecentlyConnected ? "#10B981" : "#64748B";

        /// <summary>是否具备逻辑驱动器盘符（代表操作系统成功挂载了物理文件系统）</summary>
        public bool HasDriveLetter => !string.IsNullOrWhiteSpace(DriveLetter) && DriveLetter != "-" && DriveLetter != "N/A";

        /// <summary>是否为键盘鼠标、外接Hub、纯充电线等外设白噪声</summary>
        public bool IsPeripheralNoise
        {
            get
            {
                if (HasDriveLetter || IsLargeExternalDrive) return false;
                string d = (DeviceName ?? "").ToLowerInvariant();
                return d.Contains("hub") || d.Contains("receiver") || d.Contains("hid") ||
                       d.Contains("composite") || d.Contains("mouse") || d.Contains("keyboard") ||
                       d.Contains("audio") || d.Contains("camera") || d.Contains("bluetooth");
            }
        }

        /// <summary>存储介质读写/挂载倾向</summary>
        public string ActivityTendency => HasDriveLetter ? "📂 挂载驱动器 (具备直接文件读写风险)" : "🔌 仅总线枚举/插拔 (无逻辑盘符)";

        public string ActivityTendencyColor => HasDriveLetter ? "#EF4444" : "#64748B";
    }

    /// <summary>
    /// 全网移动存储安全态势 KPI 统计指标
    /// </summary>
    public class UsbAuditStats
    {
        public int TotalRecords { get; set; }
        public int TotalDevices { get; set; }
        public int TotalHosts { get; set; }
        public int UnauthorizedCount { get; set; }
        public int LargeDriveCount { get; set; }
        public int RecentActiveCount { get; set; }
        public int AuthorizedWhitelistCount { get; set; }
    }
}
