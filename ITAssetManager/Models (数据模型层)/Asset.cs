using System;
using System.Runtime.CompilerServices;
using System.ComponentModel;

namespace ITAssetManager
{
    /// <summary>
    /// 资产主表实体类 (POCO)
    /// </summary>
    public class Asset
    {
        [DisplayName("资产编号")]
        public string SwNo { get; set; } = string.Empty;

        [DisplayName("厂区")]
        public string Site { get; set; } = string.Empty;

        [DisplayName("使用部门")]
        public string Department { get; set; } = string.Empty;

        [DisplayName("设备类型")]
        public string DeviceType { get; set; } = string.Empty;

        [DisplayName("品牌")]
        public string Brand { get; set; } = string.Empty;

        [DisplayName("型号")]
        public string Model { get; set; } = string.Empty;

        [DisplayName("序列号")]
        public string HostSN { get; set; } = string.Empty;

        [DisplayName("主机名")]
        public string HostName { get; set; } = string.Empty;

        [DisplayName("处理器")]
        public string Processor { get; set; } = string.Empty;

        [DisplayName("内存")]
        public string RAM { get; set; } = string.Empty;

        [DisplayName("内存类型")]
        public string MemoryType { get; set; } = string.Empty;

        [DisplayName("内存明细")]
        public string MemoryDetail { get; set; } = string.Empty;

        [DisplayName("内存插槽")]
        public string MemorySlots { get; set; } = string.Empty;

        [DisplayName("硬盘")]
        public string HardDisk { get; set; } = string.Empty;

        [DisplayName("操作系统")]
        public string OS { get; set; } = string.Empty;

        [DisplayName("防毒软件")]
        public string Antivirus { get; set; } = string.Empty;

        [DisplayName("姓名")]
        public string OwnerName { get; set; } = string.Empty;

        [DisplayName("英文名")]
        public string OwnerEnglishName { get; set; } = string.Empty;

        [DisplayName("用途")]
        public string Usage { get; set; } = string.Empty;

        [DisplayName("保修期")]
        public string Warranty { get; set; } = string.Empty;

        [DisplayName("备注")]
        public string Remark { get; set; } = string.Empty;

        [DisplayName("状态")]
        public string Status { get; set; } = string.Empty;

        [DisplayName("购买日期")]
        public string BuyDate { get; set; } = string.Empty;

        [DisplayName("最后修改时间")]
        public DateTime? UpdatedAt { get; set; }

        [DisplayName("采集比对")]
        public string DiscoveryCompare { get; set; } = string.Empty;

        [DisplayName("名称")]
        public string AssetName { get; set; } = string.Empty;

        [DisplayName("IP地址")]
        public string IPAddress { get; set; } = string.Empty;
        // [未来升级预留] 支持 IPv6 地址独立存储
        // [DisplayName("IPv6地址")]
        // public string IPv6Address { get; set; } = string.Empty;

        [DisplayName("MAC地址")]
        public string MacAddress { get; set; } = string.Empty;

        [DisplayName("硬盘类型")]
        public string DiskType { get; set; } = string.Empty;

        [DisplayName("硬盘型号")]
        public string DiskModel { get; set; } = string.Empty;

        [DisplayName("显示器")]
        public string Monitor { get; set; } = string.Empty;

        [DisplayName("电池健康")]
        public string Battery { get; set; } = string.Empty;

        [DisplayName("上次开机")]
        public string LastBoot { get; set; } = string.Empty;

        [DisplayName("楼层")]
        public string Floor { get; set; } = string.Empty;

        [DisplayName("硬盘序列号")]
        public string DiskSerials { get; set; } = string.Empty;

        [DisplayName("显卡")]
        public string VideoController { get; set; } = string.Empty;

        // —— 终端管理与 Windows 11 升级评估 ——
        [DisplayName("InTune纳管")]
        public string InTune { get; set; } = string.Empty;

        [DisplayName("Automox")]
        public string Automox { get; set; } = string.Empty;

        [DisplayName("Automox备注")]
        public string AutomoxRemark { get; set; } = string.Empty;

        [DisplayName("Win11就绪")]
        public string CanupgradeToWin11 { get; set; } = string.Empty;

        [DisplayName("Win11评估备注")]
        public string UpgradeToWin11Remark { get; set; } = string.Empty;

        /// <summary>
        /// 购买日期格式自动归一化（统一存为 yyyy-MM-dd 标准格式）：
        /// 兼容解析 "2026-8-1", "2026/08/01", "2026.08.01", "20260801" 等常见输入；
        /// 若为空或完全无法解析则返回空字符串。
        /// </summary>
        public static string NormalizeDate(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            string s = input.Trim();

            // 尝试标准 DateTime 解析（支持多种文化/分隔符）
            if (DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime dt) ||
                DateTime.TryParse(s, out dt))
            {
                // 合理年份范围校验（1970 ~ 2099）
                if (dt.Year >= 1970 && dt.Year <= 2099)
                {
                    return dt.ToString("yyyy-MM-dd");
                }
            }

            // 针对 8 位纯数字 yyyyMMdd 格式解析
            if (s.Length == 8 && int.TryParse(s, out _) &&
                DateTime.TryParseExact(s, "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out dt))
            {
                return dt.ToString("yyyy-MM-dd");
            }

            return s;
        }

        [Browsable(false)]
        public int IsDeleted { get; set; }

        [Browsable(false)]
        public DateTime? DeletedAt { get; set; }

        /// <summary>
        /// 设备役龄（年）：根据购买日期计算实际服役年限；若无法解析购买日期则为 null
        /// </summary>
        [Browsable(false)]
        public double? AgeYears
        {
            get
            {
                if (string.IsNullOrWhiteSpace(BuyDate)) return null;
                string s = BuyDate.Trim();
                if (DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime dt) ||
                    DateTime.TryParse(s, out dt) ||
                    (s.Length == 8 && int.TryParse(s, out _) && DateTime.TryParseExact(s, "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out dt)))
                {
                    if (dt.Year >= 1970 && dt.Year <= 2099)
                    {
                        return Math.Max(0, (DateTime.Today - dt.Date).TotalDays / 365.25);
                    }
                }
                return null;
            }
        }

        /// <summary>
        /// 役龄徽章文本（如 "2.3年" 或 "-"）
        /// </summary>
        [Browsable(false)]
        public string AgeBadgeText => AgeYears.HasValue ? $"{AgeYears.Value:F1}年" : "-";

        /// <summary>
        /// 役龄评级分类：New (<3年), Medium (3-5年), Old (>=5年), Unknown
        /// </summary>
        [Browsable(false)]
        public string AgeCategory
        {
            get
            {
                if (!AgeYears.HasValue) return "Unknown";
                if (AgeYears.Value < 3.0) return "New";
                if (AgeYears.Value < 5.0) return "Medium";
                return "Old";
            }
        }

        /// <summary>
        /// 役龄评级语义（用于 ToolTip / 详情展示）
        /// </summary>
        [Browsable(false)]
        public string AgeCategoryText
        {
            get
            {
                return AgeCategory switch
                {
                    "New" => "黄金服役期 (保内稳态)",
                    "Medium" => "关注期 (接近折旧)",
                    "Old" => "超期服役 (建议评估淘汰/置换)",
                    _ => "未登记购买日期"
                };
            }
        }

        [Browsable(false)]
        public string DeviceTag => AssetDeviceTypes.NetworkTypes.Contains(DeviceType)
            ? $"【{DeviceType} {Model} | 名称:{AssetName} | IP:{IPAddress}】"
            : $"【{DeviceType} {Model} | 主机名:{HostName}】";

        public override bool Equals(object? obj)
        {
            if (ReferenceEquals(this, obj)) return true;
            if (obj is not Asset other) return false;
            string a = (SwNo ?? string.Empty).Trim();
            string b = (other.SwNo ?? string.Empty).Trim();
            if (a.Length == 0 || b.Length == 0) return ReferenceEquals(this, obj);
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        public override int GetHashCode()
        {
            string s = (SwNo ?? string.Empty).Trim();
            return s.Length == 0
                ? RuntimeHelpers.GetHashCode(this)
                : StringComparer.OrdinalIgnoreCase.GetHashCode(s);
        }
    }
}
