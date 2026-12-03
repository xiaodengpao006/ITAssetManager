using System;

namespace ITAssetManager
{
    /// <summary>
    /// 软件合规与授权策略类型
    /// </summary>
    public static class SoftwarePolicyTypes
    {
        public const string Blacklist = "Blacklist"; // 违规/高危黑名单
        public const string License = "License";     // 正版商用授权席位
    }

    /// <summary>
    /// 风险等级
    /// </summary>
    public static class RiskLevels
    {
        public const string High = "高危";
        public const string Medium = "中危";
        public const string Low = "提示";
    }

    /// <summary>
    /// 软件管控策略规则实体（对应 Software_Policies 表）
    /// </summary>
    public class SoftwarePolicy
    {
        public int PolicyId { get; set; }
        public string SoftwarePattern { get; set; } = string.Empty;
        public string PolicyType { get; set; } = SoftwarePolicyTypes.Blacklist; // Blacklist 或 License
        public string PolicyTypeDisplay => string.Equals(PolicyType, SoftwarePolicyTypes.License, StringComparison.OrdinalIgnoreCase) ? "商业授权" : "黑名单";
        public int MaxSeats { get; set; } // 购买授权席位数（对 License 生效）
        public string RiskLevel { get; set; } = RiskLevels.High;
        public string Remark { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// 正版商业授权合规看板条目（实装 vs 购买席位）
    /// </summary>
    public class LicenseComplianceItem
    {
        public int PolicyId { get; set; }
        public string SoftwarePattern { get; set; } = string.Empty;
        public int MaxSeats { get; set; }
        public int InstalledSeats { get; set; }
        public int RemainingSeats => MaxSeats - InstalledSeats;
        
        /// <summary>合规状态：超配 / 正常 / 闲置</summary>
        public string Status
        {
            get
            {
                if (InstalledSeats > MaxSeats) return "超配违规";
                if (InstalledSeats == MaxSeats) return "满额达标";
                if (RemainingSeats > (MaxSeats * 0.4)) return "闲置富余";
                return "正常使用";
            }
        }

        public string ComplianceRate
        {
            get
            {
                if (MaxSeats <= 0) return InstalledSeats > 0 ? "超配" : "0.0%";
                double rate = (double)InstalledSeats / MaxSeats * 100.0;
                return $"{rate:F1}%";
            }
        }

        public string Remark { get; set; } = string.Empty;
    }

    /// <summary>
    /// 全网命中高危违规软件的终端设备实体
    /// </summary>
    public class RiskSoftwareAssetItem
    {
        public string SwNo { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Site { get; set; } = string.Empty;
        public string IPAddress { get; set; } = string.Empty;
        public string SoftwareName { get; set; } = string.Empty;
        public string DisplayVersion { get; set; } = string.Empty;
        public string RiskLevel { get; set; } = RiskLevels.High;
        public string RiskReason { get; set; } = string.Empty;
        public string InstallDate { get; set; } = string.Empty;
        public string InstallLocation { get; set; } = string.Empty;
        public string CollectedAt { get; set; } = string.Empty;
    }

    /// <summary>
    /// 软件版本分布下钻统计条目
    /// </summary>
    public class SoftwareVersionDistribution
    {
        public string Version { get; set; } = "未知版本";
        public int Count { get; set; }
        public double Percentage { get; set; }
        public string PercentageText => $"{Percentage:F1}%";
    }
}
