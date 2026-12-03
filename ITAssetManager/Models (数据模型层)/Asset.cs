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

        /// <summary>
        /// 最后一次真实网络心跳时间（由网络扫描/WMI/定时巡检探测到在线时写入）。
        /// 与 UpdatedAt（资料修改时间）彻底分离，作为状态机失联判定的权威依据，避免字段刷新造成“伪活跃”。
        /// </summary>
        [DisplayName("最后网络心跳")]
        public DateTime? LastNetworkSeen { get; set; }

        /// <summary>
        /// Agent 客户端最后一次上报心跳时间（Agent 登录脚本静默采集回传时刷新）。
        /// 与 LastNetworkSeen 共同构成 COALESCE 心跳口径，取最新者作为设备“真实活跃”凭据。
        /// </summary>
        [DisplayName("最后Agent心跳")]
        public DateTime? AgentLastSeen { get; set; }

        /// <summary>网络维护模式：办公网在线 / 生产网隔离 / 移动备用</summary>
        [DisplayName("网络维护模式")]
        public string NetworkMode { get; set; } = "办公网在线";

        /// <summary>最后现场核验/盘点打卡日期</summary>
        [DisplayName("最后核验日期")]
        public DateTime? LastAuditDate { get; set; }

        /// <summary>最后核验/盘点操作人</summary>
        [DisplayName("核验人")]
        public string AuditOperator { get; set; } = string.Empty;

        /// <summary>是否为虚拟机/云计算实例</summary>
        [DisplayName("是否虚拟机")]
        public bool IsVirtual { get; set; }

        /// <summary>虚拟化平台：物理机 / VMware / Hyper-V / KVM / 云主机</summary>
        [DisplayName("虚拟化平台")]
        public string VirtualPlatform { get; set; } = "物理机";

        /// <summary>自动化分类置信度 (0~100)</summary>
        [DisplayName("分类置信度")]
        public int ClassificationConfidence { get; set; } = 100;

        /// <summary>命中命名的分类规则名称</summary>
        [DisplayName("分类命中规则")]
        public string ClassifiedByRule { get; set; } = string.Empty;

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

        /// <summary>IP地址显示值（为空时显示短横线，保证表格微观韵律统一）</summary>
        [Browsable(false)]
        public string IPAddressDisplay => string.IsNullOrWhiteSpace(IPAddress) ? "-" : IPAddress;

        /// <summary>楼层显示值（为空时显示短横线）</summary>
        [Browsable(false)]
        public string FloorDisplay => string.IsNullOrWhiteSpace(Floor) ? "-" : Floor;

        [DisplayName("硬盘序列号")]
        public string DiskSerials { get; set; } = string.Empty;

        [DisplayName("显卡")]
        public string VideoController { get; set; } = string.Empty;

        // —— 出厂黄金基线与硬件安全审计 ——
        [DisplayName("出厂黄金基线")]
        public string BaselineSpecs { get; set; } = string.Empty;

        [DisplayName("配置完整性(%)")]
        public int HardwareIntegrityRate { get; set; } = 100;

        [DisplayName("安全基线")]
        public string SecurityBaseline { get; set; } = string.Empty;

        // —— Agent 实机健康与行为遥测 ——
        [DisplayName("SSD剩余寿命(%)")]
        public int? SsdRemainingLifePercent { get; set; }

        [DisplayName("近30天蓝屏次数")]
        public int? BsodCount30d { get; set; }

        [DisplayName("14天主使用人")]
        public string PrimaryUser14d { get; set; } = string.Empty;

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

        // —— 移动存储插拔取证与数字痕迹 ——
        [Browsable(false)]
        public List<UsbHistoryRecord> UsbHistories { get; set; } = new List<UsbHistoryRecord>();

        // —— 财务、采购与商业资产属性 ——
        [DisplayName("采购原值")]
        public decimal? BuyPrice { get; set; }

        [DisplayName("采购合同/PO号")]
        public string PoNumber { get; set; } = string.Empty;

        [DisplayName("发票号码")]
        public string InvoiceNo { get; set; } = string.Empty;

        [DisplayName("供应商")]
        public string Vendor { get; set; } = string.Empty;

        [DisplayName("折旧年限(年)")]
        public int DepreciationYears { get; set; } = 3;

        [DisplayName("净残值率(%)")]
        public decimal SalvageRate { get; set; } = 5.0m;

        [DisplayName("维保服务级别")]
        public string WarrantyLevel { get; set; } = string.Empty;

        [DisplayName("支持电话/联系人")]
        public string SupportContact { get; set; } = string.Empty;

        /// <summary>当前已计提折旧金额（按直线法/平均年限法月度计提；残值率严格限幅 [0, 100]）</summary>
        [Browsable(false)]
        public decimal AccumulatedDepreciation
        {
            get
            {
                if (!BuyPrice.HasValue || BuyPrice.Value <= 0) return 0m;
                string normalized = NormalizeDate(BuyDate);
                if (string.IsNullOrEmpty(normalized) ||
                    !DateTime.TryParseExact(normalized, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime buyDt))
                    return 0m;

                decimal clampedSalvage = Math.Clamp(SalvageRate, 0m, 100m);
                int totalMonths = Math.Max(DepreciationYears * 12, 1);
                int passedMonths = ((DateTime.Today.Year - buyDt.Year) * 12) + DateTime.Today.Month - buyDt.Month;
                if (DateTime.Today.Day < buyDt.Day) passedMonths--;
                if (passedMonths < 0) passedMonths = 0;

                decimal depreciableAmount = BuyPrice.Value * (1m - (clampedSalvage / 100m));
                if (passedMonths >= totalMonths) return Math.Round(depreciableAmount, 2);
                decimal monthlyDepr = depreciableAmount / totalMonths;
                return Math.Round(monthlyDepr * passedMonths, 2);
            }
        }

        /// <summary>当前资产账面净值（原值 - 累计折旧）</summary>
        [Browsable(false)]
        public decimal NetBookValue
        {
            get
            {
                if (!BuyPrice.HasValue || BuyPrice.Value <= 0) return 0m;
                decimal clampedSalvage = Math.Clamp(SalvageRate, 0m, 100m);
                return Math.Max(Math.Round(BuyPrice.Value - AccumulatedDepreciation, 2), Math.Round(BuyPrice.Value * (clampedSalvage / 100m), 2));
            }
        }

        /// <summary>折旧进度百分比 (0~100)</summary>
        [Browsable(false)]
        public double DepreciationProgress
        {
            get
            {
                if (!BuyPrice.HasValue || BuyPrice.Value <= 0) return 0;
                decimal clampedSalvage = Math.Clamp(SalvageRate, 0m, 100m);
                decimal depreciable = BuyPrice.Value * (1m - (clampedSalvage / 100m));
                if (depreciable <= 0) return 100;
                return Math.Min(100.0, Math.Round((double)(AccumulatedDepreciation / depreciable) * 100, 1));
            }
            set { } // 防止 WPF TwoWay 默认绑定报错
        }

        /// <summary>采购币种标识（如 CNY, USD, EUR, GBP, JPY 等，默认 CNY）</summary>
        [DisplayName("采购币种")]
        public string Currency { get; set; } = "CNY";

        /// <summary>根据币种返回符号</summary>
        [Browsable(false)]
        public string CurrencySymbol => (Currency ?? "").ToUpperInvariant() switch
        {
            "USD" or "$" => "$",
            "EUR" or "€" => "€",
            "GBP" or "£" => "£",
            "JPY" or "円" => "JP¥",
            _ => "¥"
        };

        /// <summary>格式化展示采购原值字符串</summary>
        [Browsable(false)]
        public string BuyPriceDisplay => BuyPrice.HasValue && BuyPrice.Value > 0 ? $"{CurrencySymbol}{BuyPrice.Value:N2}" : "-";

        /// <summary>格式化展示累计折旧字符串</summary>
        [Browsable(false)]
        public string AccumulatedDepreciationDisplay => BuyPrice.HasValue && BuyPrice.Value > 0 ? $"{CurrencySymbol}{AccumulatedDepreciation:N2}" : "-";

        /// <summary>格式化展示当前账面净值字符串</summary>
        [Browsable(false)]
        public string NetBookValueDisplay => BuyPrice.HasValue && BuyPrice.Value > 0 ? $"{CurrencySymbol}{NetBookValue:N2}" : "-";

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

        #region 操作系统周期与 Windows 11 升级兼容性评估

        [Browsable(false)]
        public bool IsWin11 => (OS ?? "").Contains("Windows 11", StringComparison.OrdinalIgnoreCase) || (OS ?? "").Contains("Win 11", StringComparison.OrdinalIgnoreCase);

        [Browsable(false)]
        public bool IsWin10 => !IsWin11 && ((OS ?? "").Contains("Windows 10", StringComparison.OrdinalIgnoreCase) || (OS ?? "").Contains("Win 10", StringComparison.OrdinalIgnoreCase));

        [Browsable(false)]
        public bool IsLegacyOs => (OS ?? "").Contains("Windows 7", StringComparison.OrdinalIgnoreCase) ||
                                  (OS ?? "").Contains("Win 7", StringComparison.OrdinalIgnoreCase) ||
                                  (OS ?? "").Contains("Windows 8", StringComparison.OrdinalIgnoreCase) ||
                                  (OS ?? "").Contains("Windows XP", StringComparison.OrdinalIgnoreCase) ||
                                  (OS ?? "").Contains("Win XP", StringComparison.OrdinalIgnoreCase) ||
                                  (OS ?? "").Contains("2003", StringComparison.OrdinalIgnoreCase) ||
                                  (OS ?? "").Contains("2008", StringComparison.OrdinalIgnoreCase);

        [Browsable(false)]
        public bool IsServerOrNetwork => (OS ?? "").Contains("Server", StringComparison.OrdinalIgnoreCase) ||
                                         (OS ?? "").Contains("Linux", StringComparison.OrdinalIgnoreCase) ||
                                         AssetDeviceTypes.NetworkTypes.Contains(DeviceType);

        private static readonly System.Text.RegularExpressions.Regex RegexWin11RamGb = new(@"(\d+)\s*GB", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex RegexWin11Intel = new(@"i[3579]-(\d{4,5})", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex RegexWin11Amd = new(@"Ryzen\s*(?:[3579]|Threadripper)?\s*(?:PRO)?\s*(\d{4})", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

        private bool? _isHardwareWin11Compatible;
        private string? _win11CompatibilityStatus;

        /// <summary>
        /// 评估硬件配置（CPU 代数、内存）是否达到 Windows 11 官方最低硬件要求（带编译缓存加速）
        /// </summary>
        [Browsable(false)]
        public bool IsHardwareWin11Compatible => _isHardwareWin11Compatible ??= ComputeIsHardwareWin11Compatible();

        private bool ComputeIsHardwareWin11Compatible()
        {
            if (IsWin11) return true;
            if (IsServerOrNetwork) return true;

            // 内存判断：Win11 官方硬性底线 4GB，企业推荐 8GB
            int memGb = 0;
            if (!string.IsNullOrEmpty(RAM))
            {
                var m = RegexWin11RamGb.Match(RAM);
                if (m.Success && int.TryParse(m.Groups[1].Value, out int gb))
                {
                    memGb = gb;
                }
            }
            if (memGb > 0 && memGb < 4) return false;

            // CPU 代数判断：Intel 8代以上 (>=8000) 或 AMD Ryzen 2000+
            string cpu = Processor ?? "";
            if (string.IsNullOrWhiteSpace(cpu)) return false;

            if (cpu.Contains("Core Ultra", StringComparison.OrdinalIgnoreCase) ||
                cpu.Contains("Xeon E-2", StringComparison.OrdinalIgnoreCase) ||
                cpu.Contains("Scalable", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Intel Core: i3/i5/i7/i9-XXXX
            var intelMatch = RegexWin11Intel.Match(cpu);
            if (intelMatch.Success && int.TryParse(intelMatch.Groups[1].Value, out int intelModel))
            {
                return intelModel >= 8000;
            }

            // AMD Ryzen: Ryzen 3/5/7/9 XXXX
            var amdMatch = RegexWin11Amd.Match(cpu);
            if (amdMatch.Success && int.TryParse(amdMatch.Groups[1].Value, out int ryzenModel))
            {
                return ryzenModel >= 2000;
            }

            // 如果未匹配到已知型号且服役年限大于等于 5 年，则大概率不兼容
            if (AgeYears.HasValue && AgeYears.Value >= 5.0) return false;

            return false;
        }

        /// <summary>Windows 11 升级与兼容性状态结论（带记忆化缓存）</summary>
        [Browsable(false)]
        public string Win11CompatibilityStatus => _win11CompatibilityStatus ??= ComputeWin11CompatibilityStatus();

        private string ComputeWin11CompatibilityStatus()
        {
            if (IsServerOrNetwork) return "服务器/专用设备";
            if (IsWin11) return "Windows 11 已合规";
            if (IsWin10)
            {
                return IsHardwareWin11Compatible
                    ? "Win10 (满足要求，可就地升级)"
                    : "Win10 (硬件不满足，建议置换)";
            }
            if (IsLegacyOs) return "旧版系统 (已停更超期)";
            return "未登记/其它系统";
        }

        [Browsable(false)]
        public string Win11StatusBadgeBg => Win11CompatibilityStatus switch
        {
            "Windows 11 已合规" => "#2010B981",
            "Win10 (满足要求，可就地升级)" => "#20F59E0B",
            "Win10 (硬件不满足，建议置换)" => "#20EF4444",
            "旧版系统 (已停更超期)" => "#20881337",
            _ => "#2064748B"
        };

        [Browsable(false)]
        public string Win11StatusBadgeFg => Win11CompatibilityStatus switch
        {
            "Windows 11 已合规" => "#10B981",
            "Win10 (满足要求，可就地升级)" => "#F59E0B",
            "Win10 (硬件不满足，建议置换)" => "#EF4444",
            "旧版系统 (已停更超期)" => "#E11D48",
            _ => "#64748B"
        };

        [Browsable(false)]
        public string Win11UpgradeAdvice => Win11CompatibilityStatus switch
        {
            "Windows 11 已合规" => "系统在正常技术支持周期内，合规安全。",
            "Win10 (满足要求，可就地升级)" => "处理器与内存满足 Win 11 要求，建议推送就地升级安装包，节约采购成本。",
            "Win10 (硬件不满足，建议置换)" => "处理器或硬件架构低于 Win 11 底线，建议纳入年度换新预算进行整机置换。",
            "旧版系统 (已停更超期)" => "微软已彻底停止安全补丁更新，存在重大漏洞横向渗透风险，建议优先淘汰。",
            _ => "专用或网络系统，按业务部门特定规范维护。"
        };

        /// <summary>高价值闲置设备 (原值 >= 3000 元且状态为闲置/备用)</summary>
        [Browsable(false)]
        public bool IsHighValueIdle => (Status?.Contains("闲置") == true || Status?.Contains("备用") == true) && (BuyPrice ?? 0m) >= 3000m;

        /// <summary>超期服役设备 (服役 >= 5 年)</summary>
        [Browsable(false)]
        public bool IsOverdueService => AgeYears.HasValue && AgeYears.Value >= 5.0;

        /// <summary>已提足折旧 (当前净值已降至或低于残值)</summary>
        [Browsable(false)]
        public bool IsFullyDepreciated => BuyPrice.HasValue && BuyPrice.Value > 0 && NetBookValue <= (BuyPrice.Value * (SalvageRate / 100m) + 0.05m);

        // ====================================================================
        // 企业级硬件配置微标胶囊徽章与黄金基线审计指标 (Micro Badges & Audit)
        // ====================================================================

        private static readonly System.Text.RegularExpressions.Regex RegexCpuCores = new(@"(\d+)\s*(?:核|cores|Core)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex RegexIntelCore = new(@"(i[3579]-\d{4,5}[A-Z]*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex RegexAmdRyzen = new(@"(Ryzen\s*(?:[3579]|Threadripper)?\s*(?:PRO)?\s*\d{4}[A-Z]*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex RegexAppleM = new(@"(Apple\s*M\d+(?:\s*(?:Pro|Max|Ultra))?)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex RegexIntelUltra = new(@"(Ultra\s*[579]\s*\d{3}[A-Z]*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex RegexXeon = new(@"(Xeon(?:\s*[A-Z0-9\-])*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

        private static readonly System.Text.RegularExpressions.Regex RegexRamGb = new(@"(\d+)\s*(?:GB|G)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex RegexRamType = new(@"(DDR\d|LPDDR\d)", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex RegexRamSlot = new(@"已用\s*(\d+)/(\d+)", System.Text.RegularExpressions.RegexOptions.Compiled);

        private static readonly System.Text.RegularExpressions.Regex RegexDiskParen = new(@"\([^)]*\)", System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex RegexWhitespace = new(@"\s+", System.Text.RegularExpressions.RegexOptions.Compiled);

        private string? _cpuBadge;
        private string? _ramBadge;
        private string? _diskBadge;
        private bool? _hasDedicatedGpu;

        /// <summary>CPU 精炼代数与核心微标徽章（如 i5-13500 [14核] 或 M3 Pro [12核]）</summary>
        [Browsable(false)]
        public string CpuBadge => _cpuBadge ??= ComputeCpuBadge();

        private string ComputeCpuBadge()
        {
            string raw = Processor ?? string.Empty;
            if (string.IsNullOrWhiteSpace(raw)) return "未知处理器";

            // 提取核数
            string cores = string.Empty;
            var mCore = RegexCpuCores.Match(raw);
            if (mCore.Success) cores = $" [{mCore.Groups[1].Value}核]";

            // 识别 Intel Core
            var mIntel = RegexIntelCore.Match(raw);
            if (mIntel.Success) return $"{mIntel.Groups[1].Value.ToUpperInvariant()}{cores}";

            // 识别 AMD Ryzen
            var mAmd = RegexAmdRyzen.Match(raw);
            if (mAmd.Success) return $"{mAmd.Groups[1].Value}{cores}";

            // 识别 Apple Silicon
            var mApple = RegexAppleM.Match(raw);
            if (mApple.Success) return $"{mApple.Groups[1].Value}{cores}";

            // 识别 Intel Core Ultra / Xeon
            if (raw.Contains("Core Ultra", StringComparison.OrdinalIgnoreCase))
            {
                var mUltra = RegexIntelUltra.Match(raw);
                if (mUltra.Success) return $"{mUltra.Groups[1].Value}{cores}";
            }
            if (raw.Contains("Xeon", StringComparison.OrdinalIgnoreCase))
            {
                var mXeon = RegexXeon.Match(raw);
                if (mXeon.Success) return $"{mXeon.Groups[1].Value.Trim()}{cores}";
            }

            // 兜底清洗 (移除无意义商标前缀)
            string cleaned = raw.Replace("11th Gen ", "").Replace("12th Gen ", "").Replace("13th Gen ", "").Replace("14th Gen ", "")
                                .Replace("Intel(R) Core(TM) ", "").Replace("Intel(R) ", "").Replace("AMD ", "").Trim();
            if (cleaned.Length > 20) cleaned = cleaned.Substring(0, 18) + "…";
            return string.IsNullOrEmpty(cleaned) ? "通用CPU" : cleaned + cores;
        }

        /// <summary>内存精炼容量与规格徽章（如 32G DDR5 [2/4槽]）</summary>
        [Browsable(false)]
        public string RamBadge => _ramBadge ??= ComputeRamBadge();

        private string ComputeRamBadge()
        {
            string raw = RAM ?? string.Empty;
            if (string.IsNullOrWhiteSpace(raw)) return "未知内存";

            // 提取 GB 数值
            var mGb = RegexRamGb.Match(raw);
            string gbStr = mGb.Success ? $"{mGb.Groups[1].Value}G" : raw.Trim();

            // 内存类型与插槽
            string type = !string.IsNullOrWhiteSpace(MemoryType) ? $" {MemoryType.Trim()}" : "";
            if (string.IsNullOrEmpty(type))
            {
                var mType = RegexRamType.Match(raw);
                if (mType.Success) type = $" {mType.Groups[1].Value.ToUpperInvariant()}";
            }
            string slots = "";
            if (!string.IsNullOrWhiteSpace(MemorySlots))
            {
                var mSlot = RegexRamSlot.Match(MemorySlots);
                if (mSlot.Success) slots = $" [{mSlot.Groups[1].Value}/{mSlot.Groups[2].Value}槽]";
            }

            return $"{gbStr}{type}{slots}".Trim();
        }

        /// <summary>存储精炼容量与形态徽章（如 512GB NVMe / 500GB HDD）</summary>
        [Browsable(false)]
        public string DiskBadge => _diskBadge ??= ComputeDiskBadge();

        private string ComputeDiskBadge()
        {
            string raw = HardDisk ?? string.Empty;
            if (string.IsNullOrWhiteSpace(raw)) return "未知存储";

            // 移除括号内冗长的详细型号与剩余容量信息，如 (BC711 NVMe SK hynix 512GB) (C: 剩余 38 GB / 205 GB (18%))
            string cleaned = RegexDiskParen.Replace(raw, "").Trim();

            // 规范化多驱动器连接符与多余空白
            cleaned = RegexWhitespace.Replace(cleaned, " ").Trim();

            // 进一步精炼：如果是 "500GB SCSI HDD"，简化为 "500GB HDD"
            cleaned = cleaned.Replace("SCSI HDD", "HDD").Replace("IDE HDD", "HDD").Replace("SATA HDD", "HDD");

            // 如果包含 NVMe，统一确保 NVMe 标识清晰且不重复追加
            bool hasNvme = cleaned.Contains("NVMe", StringComparison.OrdinalIgnoreCase) ||
                           (!string.IsNullOrWhiteSpace(DiskType) && DiskType.Contains("NVMe", StringComparison.OrdinalIgnoreCase));

            if (hasNvme && !cleaned.Contains("NVMe", StringComparison.OrdinalIgnoreCase))
            {
                cleaned = $"{cleaned} NVMe";
            }

            if (cleaned.Length > 28)
            {
                cleaned = cleaned.Substring(0, 26) + "…";
            }

            return string.IsNullOrWhiteSpace(cleaned) ? "存储" : cleaned;
        }

        /// <summary>是否配备高价值独立显卡 (NVIDIA / AMD / Intel Arc)</summary>
        [Browsable(false)]
        public bool HasDedicatedGpu => _hasDedicatedGpu ??= ComputeHasDedicatedGpu();

        private bool ComputeHasDedicatedGpu()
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

        /// <summary>独立显卡徽章标签（如 RTX 4080 (16G)）</summary>
        [Browsable(false)]
        public string GpuBadge
        {
            get
            {
                if (!HasDedicatedGpu) return string.IsNullOrWhiteSpace(VideoController) ? "-" : "核芯显卡";

                string raw = VideoController;
                // 匹配 RTX/GTX/Radeon
                var mRtx = System.Text.RegularExpressions.Regex.Match(raw, @"(RTX\s*\d{4}[A-Za-z\s]*(?:Ti|Super)?)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (mRtx.Success) return mRtx.Groups[1].Value.Trim();

                var mGtx = System.Text.RegularExpressions.Regex.Match(raw, @"(GTX\s*\d{4}[A-Za-z\s]*(?:Ti)?)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (mGtx.Success) return mGtx.Groups[1].Value.Trim();

                var mRadeon = System.Text.RegularExpressions.Regex.Match(raw, @"(Radeon\s*(?:RX\s*)?\d{4}[A-Za-z]*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (mRadeon.Success) return mRadeon.Groups[1].Value.Trim();

                var mPro = System.Text.RegularExpressions.Regex.Match(raw, @"(Quadro\s*[A-Za-z0-9]+|A\d{4}|T\d{3,4})", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (mPro.Success) return mPro.Groups[1].Value.Trim();

                return raw.Replace("NVIDIA ", "").Replace("AMD ", "").Trim();
            }
        }

        /// <summary>安全基线状态摘要徽章</summary>
        [Browsable(false)]
        public string SecurityBaselineDisplay
            => !string.IsNullOrWhiteSpace(SecurityBaseline) ? SecurityBaseline : (IsWin11 ? "TPM 2.0 · 安全启动" : "常规合规");

        /// <summary>是否发生硬件完整性异常（吻合率不足100%）</summary>
        [Browsable(false)]
        public bool HasHardwareIntegrityIssue => HardwareIntegrityRate < 100;

        /// <summary>硬件完整性展示文字</summary>
        [Browsable(false)]
        public string HardwareIntegrityDisplay => $"完整率 {HardwareIntegrityRate}%";

        /// <summary>配置完整性吻合度状态颜色</summary>
        [Browsable(false)]
        public string HardwareIntegrityColor => HardwareIntegrityRate switch
        {
            >= 90 => "#10B981", // 正常绿
            >= 70 => "#F59E0B", // 警告橙 (轻度变更)
            _ => "#EF4444"      // 严重红 (盗拆/私调)
        };

        /// <summary>配置完整性吻合度徽章背景</summary>
        [Browsable(false)]
        public string HardwareIntegrityBg => HardwareIntegrityRate switch
        {
            >= 90 => "#1510B981",
            >= 70 => "#15F59E0B",
            _ => "#15EF4444"
        };

        /// <summary>主台账微标胶囊组合摘要</summary>
        [Browsable(false)]
        public string HardwareSummaryBadges
        {
            get
            {
                string gpu = HasDedicatedGpu ? $" · 🎮 {GpuBadge}" : "";
                return $"🖥️ {CpuBadge}  ⚡ {RamBadge}  💾 {DiskBadge}{gpu}";
            }
        }

        #endregion

        #region 网络隔离与生命体征治理 (生产网隔离 / 办公网在线 / 现场核验打卡)

        /// <summary>是否为生产网/物理隔离设备（免于网络扫描超时告警）</summary>
        [Browsable(false)]
        public bool IsAirGapped => string.Equals(NetworkMode, "生产网隔离", StringComparison.OrdinalIgnoreCase);

        /// <summary>最后真实心跳或核验距今天数（优先采信 Agent/网络扫描心跳，避免手工改字段造成伪活跃）</summary>
        [Browsable(false)]
        public int? DaysSinceLastSeen
        {
            get
            {
                DateTime? dt;
                if (IsAirGapped)
                {
                    dt = LastAuditDate ?? UpdatedAt;
                }
                else
                {
                    dt = (AgentLastSeen, LastNetworkSeen) switch
                    {
                        (DateTime a, DateTime n) => a >= n ? a : n,
                        (DateTime a, null) => a,
                        (null, DateTime n) => n,
                        _ => LastAuditDate ?? UpdatedAt
                    };
                }
                if (!dt.HasValue) return null;
                var days = (int)(DateTime.Today - dt.Value.Date).TotalDays;
                return days < 0 ? 0 : days;
            }
        }

        /// <summary>生命体征状态文字描述</summary>
        [Browsable(false)]
        public string VitalityStatus
        {
            get
            {
                if (IsAirGapped)
                {
                    if (LastAuditDate.HasValue && (DateTime.Today - LastAuditDate.Value.Date).TotalDays > 180)
                        return "待周期巡检";
                    return "受控离线";
                }

                if (Status.Contains("在用", StringComparison.OrdinalIgnoreCase) || Status.Contains("In Use", StringComparison.OrdinalIgnoreCase))
                {
                    var days = DaysSinceLastSeen;
                    if (!days.HasValue) return "待探针采集";
                    if (days.Value > 90) return "办公网失联 (>3个月)";
                    if (days.Value > 30) return "阶段静默";
                    return "活跃在线";
                }

                return !string.IsNullOrWhiteSpace(Status) ? Status : "闲置/在库";
            }
        }

        /// <summary>虚拟化微标文本（纯文字零 Emoji）</summary>
        [Browsable(false)]
        public string VirtualBadge => IsVirtual
            ? (string.IsNullOrWhiteSpace(VirtualPlatform) || VirtualPlatform == "物理机" ? "虚拟机" : VirtualPlatform)
            : "物理机";

        [Browsable(false)]
        public string VirtualBadgeBg => IsVirtual ? "#312E81" : "#1E293B";

        [Browsable(false)]
        public string VirtualBadgeFg => IsVirtual ? "#A5B4FC" : "#94A3B8";

        /// <summary>生命体征微标胶囊（纯语义短语，零 Emoji）</summary>
        [Browsable(false)]
        public string VitalityBadge
        {
            get
            {
                if (IsAirGapped)
                {
                    if (LastAuditDate.HasValue && (DateTime.Today - LastAuditDate.Value.Date).TotalDays > 180)
                        return "待巡检";
                    return "生产隔离";
                }

                if (Status.Contains("在用", StringComparison.OrdinalIgnoreCase) || Status.Contains("In Use", StringComparison.OrdinalIgnoreCase))
                {
                    var days = DaysSinceLastSeen;
                    if (!days.HasValue) return "待采集";
                    if (days.Value > 90) return "失联 90天+";
                    if (days.Value > 30) return "静默 30天+";
                    return "活跃在线";
                }

                if (Status.Contains("报废", StringComparison.OrdinalIgnoreCase)) return "已报废";
                if (Status.Contains("借", StringComparison.OrdinalIgnoreCase)) return "借出在途";
                return string.IsNullOrWhiteSpace(Status) ? "闲置在库" : Status;
            }
        }

        /// <summary>生命体征徽章背景色（Hex）</summary>
        [Browsable(false)]
        public string VitalityBadgeBg => VitalityStatus switch
        {
            "活跃在线" => "#1210B981",           // 柔和翡翠绿底
            "阶段静默" => "#12F59E0B",           // 柔和琥珀黄底
            "办公网失联 (>3个月)" => "#15EF4444",    // 警告红底 (柔和15%不刺眼)
            "待探针采集" => "#1064748B",         // 中性未采集灰底
            "受控离线" => "#120284C7",           // 沉稳工业蓝底
            "待周期巡检" => "#18D97706",         // 巡检橙底
            _ => "#1064748B"                     // 中性板岩底
        };

        /// <summary>生命体征徽章文字与边框色（Hex）</summary>
        [Browsable(false)]
        public string VitalityBadgeFg => VitalityStatus switch
        {
            "活跃在线" => "#10B981",
            "阶段静默" => "#F59E0B",
            "办公网失联 (>3个月)" => "#EF4444",
            "待探针采集" => "#64748B",
            "受控离线" => "#0284C7",
            "待周期巡检" => "#D97706",
            _ => "#64748B"
        };

        /// <summary>生命体征悬浮提示详细说明</summary>
        [Browsable(false)]
        public string VitalityBadgeTooltip
        {
            get
            {
                if (IsAirGapped)
                    return $"生产网物理隔离受控设备 (区域: {FloorDisplay})，免网络超时告警";

                if (Status.Contains("在用", StringComparison.OrdinalIgnoreCase) || Status.Contains("In Use", StringComparison.OrdinalIgnoreCase))
                {
                    var days = DaysSinceLastSeen;
                    var lastSeenStr = (UpdatedAt ?? LastAuditDate)?.ToString("yyyy-MM-dd") ?? "未记录";
                    if (!days.HasValue) return "【未探针采集】该设备尚未获取到网络探针或主动扫描心跳记录";
                    if (days.Value > 90) return $"【严重失联】办公网已失联达 {days.Value} 天 (上次在线: {lastSeenStr})，建议进行现场盘点核实";
                    if (days.Value > 30) return $"【阶段静默】办公网已连续 {days.Value} 天未通信 (上次在线: {lastSeenStr})";
                    return $"【活跃在线】网络心跳正常 (最近在线: {lastSeenStr})";
                }

                return $"当前设备状态: {Status}";
            }
        }

        #endregion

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
