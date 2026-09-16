using System;

namespace ITAssetManager
{
    /// <summary>
    /// 商业许可证类型（按设备 / 按用户 / 批量许可 / 订阅制）
    /// </summary>
    public static class LicenseTypes
    {
        public const string PerDevice = "单机绑定 (Per Device)";
        public const string PerUser = "用户绑定 (Per User)";
        public const string Volume = "企业批量 (Volume/KMS)";
        public const string Subscription = "按年订阅 (SaaS/Subscription)";
        public const string Site = "全厂站点许可 (Site License)";

        public static readonly string[] All = { PerDevice, PerUser, Volume, Subscription, Site };
    }

    /// <summary>
    /// 商业许可证主档（对应 Software_Licenses 表）
    /// </summary>
    public class SoftwareLicense
    {
        public int LicenseId { get; set; }
        public string SoftwareName { get; set; } = string.Empty;
        public string Publisher { get; set; } = string.Empty;
        public string LicenseType { get; set; } = LicenseTypes.PerDevice;
        public int TotalSeats { get; set; }
        public int AssignedSeats { get; set; }
        public int AvailableSeats => Math.Max(0, TotalSeats - AssignedSeats);
        public decimal PurchaseCost { get; set; }
        public DateTime? PurchaseDate { get; set; }
        public DateTime? ExpireDate { get; set; }
        public string Supplier { get; set; } = string.Empty;
        public string ContractNo { get; set; } = string.Empty;
        public string LicenseKey { get; set; } = string.Empty;
        public string Remark { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>许可证到期状态（正常 / 30天临期 / 已过期 / 永久）</summary>
        public string ExpiryStatus
        {
            get
            {
                if (!ExpireDate.HasValue) return "永久授权";
                var days = (ExpireDate.Value.Date - DateTime.Today).TotalDays;
                if (days < 0) return "已过期";
                if (days <= 30) return $"临期 ({Math.Max(0, (int)days)}天)";
                return "正常有效";
            }
        }

        /// <summary>席位使用率百分比</summary>
        public double UsageRate => TotalSeats > 0 ? (double)AssignedSeats / TotalSeats * 100.0 : 0.0;
        public string UsageRateText => $"{UsageRate:F1}%";
    }

    /// <summary>
    /// 商业许可证席位分配明细（对应 Software_License_Seats 表）
    /// </summary>
    public class SoftwareLicenseSeat
    {
        public int SeatId { get; set; }
        public int LicenseId { get; set; }
        public string SoftwareName { get; set; } = string.Empty;
        public string SwNo { get; set; } = string.Empty;          // 绑定的资产编号
        public string AssetName { get; set; } = string.Empty;     // 资产名称
        public string HostName { get; set; } = string.Empty;      // 主机名
        public string Department { get; set; } = string.Empty;    // 所属部门
        public string OwnerName { get; set; } = string.Empty;     // 使用人
        public string UserEmpNo { get; set; } = string.Empty;     // 员工工号
        public DateTime AssignedAt { get; set; } = DateTime.Now;
        public string AssignedBy { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;

        /// <summary>是否在终端上实际检测到了安装</summary>
        public bool IsDetectedInstalled { get; set; }
    }

    /// <summary>
    /// 软件归一化与分类清洗规则（对应 Software_Catalog_Rules 表）
    /// </summary>
    public class SoftwareCatalogRule
    {
        public int RuleId { get; set; }
        public string MatchPattern { get; set; } = string.Empty;   // 正则表达式或通配符，如 (?i)Google Chrome.*
        public string CanonicalName { get; set; } = string.Empty;  // 规范产品名称，如 Google Chrome
        public string Category { get; set; } = string.Empty;       // 软件类别，如 Web 浏览器
        public string DefaultPublisher { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// 全网软件变更审计流水条目（对应 Assets_Software_History 表）
    /// </summary>
    public class SoftwareChangeHistory
    {
        public long HistoryId { get; set; }
        public string SwNo { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string SoftwareName { get; set; } = string.Empty;
        public string SoftwareVersion { get; set; } = string.Empty;
        public string ActionType { get; set; } = "INSTALL"; // "INSTALL" 或 "UNINSTALL"
        public string ActionTypeText => ActionType == "INSTALL" ? "安装上线" : "卸载下线";
        public string Publisher { get; set; } = string.Empty;
        public DateTime DetectedAt { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// 终端系统已安装补丁条目视图模型（带资产关联）
    /// </summary>
    public class HotfixAssetItem
    {
        public string SwNo { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string HotfixCode { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string InstalledOn { get; set; } = string.Empty;
        public string InstalledBy { get; set; } = string.Empty;
        public DateTime CollectedAt { get; set; }
    }

    /// <summary>
    /// 终端防病毒与安全健康度视图模型（带资产关联）
    /// </summary>
    public class SecurityAssetItem
    {
        public string SwNo { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string IPAddress { get; set; } = string.Empty;
        public string AntivirusProduct { get; set; } = string.Empty;
        public bool IsRealTimeProtectionEnabled { get; set; }
        public bool IsDefinitionsUpToDate { get; set; }
        public bool IsFirewallEnabled { get; set; }
        public DateTime? LastScanTime { get; set; }
        public DateTime UpdatedAt { get; set; }

        public string RealTimeProtectionText => IsRealTimeProtectionEnabled ? "开启" : "已关闭 ⚠";
        public string DefinitionsText => IsDefinitionsUpToDate ? "最新" : "过期 ⚠";
        public string FirewallText => IsFirewallEnabled ? "开启" : "关闭 ⚠";

        /// <summary>综合健康度等级：健康 / 警报 / 危险</summary>
        public string HealthLevel
        {
            get
            {
                if (!IsRealTimeProtectionEnabled || !IsFirewallEnabled) return "高风险";
                if (!IsDefinitionsUpToDate) return "待更新";
                return "安全合规";
            }
        }
    }
}
