using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ITAssetManager
{
    /// <summary>
    /// 企业级 CMDB 资产归并对账与漂移审计引擎 (Reconciliation Engine)
    /// 解决痛点：杜绝多次扫描产生大量重复资产；通过多权重对账算法
    /// 精确区分【归并更新】、【硬件漂移/盗窃/篡改】与【影子资产/外来未纳管设备】。
    /// </summary>
    public static class AssetReconciliationEngine
    {
        public enum ReconciliationStatus
        {
            MatchAndConsistent, // 与台账完全一致 (对账通过)
            MatchAndMerged,     // 已纳管设备，网络/IP属性归并更新
            HardwareDrift,      // 硬件配置漂移 (内存被拔/硬盘调包/配件异常)
            ShadowIT            // 未受控资产 (影子资产，全网新设备)
        }

        public class ReconciliationResult
        {
            public ReconciliationStatus Status { get; set; }
            public string StatusDisplay { get; set; } = string.Empty;
            public int MatchScore { get; set; }
            public Asset? MatchedAsset { get; set; }
            public string MatchedSwNo => MatchedAsset?.SwNo ?? string.Empty;
            public List<string> DriftDetails { get; set; } = new List<string>();
            public string DriftSummary => DriftDetails.Count > 0 ? string.Join("; ", DriftDetails) : "配置无漂移";
            public bool IsHardwareDrift => DriftDetails.Count > 0;

            /// <summary>是否属于未经授权的硬件异常降级/私拆盗窃嫌疑（内存缩水、独显拆除、硬盘调包）</summary>
            public bool IsUnauthorizedDowngrade { get; set; }

            /// <summary>硬件配置吻合率/完整性得分 (0~100)</summary>
            public int HardwareIntegrityRate { get; set; } = 100;

            /// <summary>多因子对账判定依据</summary>
            public string MatchEvidence { get; set; } = string.Empty;
        }

        /// <summary>
        /// 对单台采集结果与现有 CMDB 资产库执行权重对账比对
        /// </summary>
        public static ReconciliationResult Reconcile(MachineDiscoveryResult disc, IEnumerable<Asset> existingAssets)
        {
            var result = new ReconciliationResult();
            if (existingAssets == null || !existingAssets.Any())
            {
                result.Status = ReconciliationStatus.ShadowIT;
                result.StatusDisplay = "影子资产 (未入账)";
                result.MatchScore = 0;
                disc.CompareResult = result.StatusDisplay;
                disc.ReconciliationScore = 0;
                disc.IsUnauthorizedDowngrade = false;
                disc.HardwareIntegrityRate = 100;
                disc.DriftDetails = string.Empty;
                disc.HardwareChange = string.Empty;
                return result;
            }

            int bestScore = 0;
            Asset? bestMatch = null;
            string bestEvidence = string.Empty;

            foreach (var asset in existingAssets)
            {
                var (score, evidence) = CalculateMatchScoreWithEvidence(disc, asset);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestMatch = asset;
                    bestEvidence = evidence;
                }
            }

            result.MatchScore = bestScore;
            result.MatchedAsset = bestMatch;
            result.MatchEvidence = bestEvidence;
            disc.ReconciliationScore = bestScore;
            disc.MatchEvidence = bestEvidence;

            // 匹配分 >= 70 判定为同一台物理资产
            if (bestScore >= 70 && bestMatch != null)
            {
                disc.SwNo = bestMatch.SwNo;

                // 2. 深度硬件漂移比对 (检测内存、硬盘、显卡是否被篡改或私自拆卸)
                var (isDowngrade, integrityRate) = CheckHardwareDrift(disc, bestMatch, result.DriftDetails);
                result.IsUnauthorizedDowngrade = isDowngrade;
                result.HardwareIntegrityRate = integrityRate;
                disc.IsUnauthorizedDowngrade = isDowngrade;
                disc.HardwareIntegrityRate = integrityRate;

                if (result.IsHardwareDrift)
                {
                    result.Status = ReconciliationStatus.HardwareDrift;
                    result.StatusDisplay = isDowngrade ? "🚨 硬件私拆/减配预警" : "硬件配置漂移";
                    disc.CompareResult = result.StatusDisplay;
                    disc.DriftDetails = result.DriftSummary;
                    disc.HardwareChange = result.DriftSummary;
                }
                else
                {
                    disc.DriftDetails = string.Empty;
                    disc.HardwareChange = string.Empty;
                    bool ipChanged = !string.IsNullOrWhiteSpace(disc.IPAddress) &&
                                     !string.IsNullOrWhiteSpace(bestMatch.IPAddress) &&
                                     !IsIpMatch(disc.IPAddress, bestMatch.IPAddress);

                    if (ipChanged)
                    {
                        result.Status = ReconciliationStatus.MatchAndMerged;
                        result.StatusDisplay = "归并更新 (IP漫游)";
                        disc.CompareResult = "归并更新";
                    }
                    else
                    {
                        result.Status = ReconciliationStatus.MatchAndConsistent;
                        result.StatusDisplay = "与台账一致";
                        disc.CompareResult = "与台账一致";
                    }
                }
            }
            else
            {
                result.Status = ReconciliationStatus.ShadowIT;
                result.StatusDisplay = "影子资产 (未入账)";
                disc.CompareResult = "影子资产 (未入账)";
                disc.IsUnauthorizedDowngrade = false;
                disc.HardwareIntegrityRate = 100;
                disc.DriftDetails = string.Empty;
                disc.HardwareChange = string.Empty;
            }

            return result;
        }

        /// <summary>
        /// 多维加权打分：UUID (100分) > HostSN (90分) > 物理MAC/硬盘SN (85分) > SwNo (80分) > HostName (70分) > 随机MAC (30分) > IP (微调+5分)
        /// 支持双因子/多因子置信度增强机制，杜绝双网卡切换、DHCP 漂移导致的重复资产膨胀。
        /// </summary>
        public static int CalculateMatchScore(MachineDiscoveryResult disc, Asset asset)
        {
            return CalculateMatchScoreWithEvidence(disc, asset).Score;
        }

        /// <summary>
        /// 多因子加权对账并输出证据链 (Evidence Chain)
        /// </summary>
        public static (int Score, string Evidence) CalculateMatchScoreWithEvidence(MachineDiscoveryResult disc, Asset asset)
        {
            int score = 0;
            var evidenceParts = new List<string>();

            bool snMatched = false;
            bool macMatched = false;
            bool nameMatched = false;
            bool diskMatched = false;

            // 0. 主板全局唯一 UUID 精准匹配 (100分，过滤 OEM 默认占位 UUID 防误并)
            if (IsValidUuid(disc.DeviceUuid) &&
                !string.IsNullOrWhiteSpace(asset.Remark) &&
                asset.Remark.Contains(disc.DeviceUuid.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                evidenceParts.Add("主板UUID精准匹配(100分)");
                return (100, string.Join(" · ", evidenceParts));
            }

            // 1. BIOS 序列号精确比对 (90分，排除无效通用字符)
            if (!string.IsNullOrWhiteSpace(disc.HostSN) &&
                !string.IsNullOrWhiteSpace(asset.HostSN) &&
                IsValidSerialNumber(disc.HostSN) &&
                IsValidSerialNumber(asset.HostSN))
            {
                if (string.Equals(disc.HostSN.Trim(), asset.HostSN.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    snMatched = true;
                    score = Math.Max(score, 90);
                    evidenceParts.Add("BIOS序列号吻合(90分)");
                }
            }

            // 2. MAC 地址比对 (85分；逐条校验重合 MAC，过滤随机私有 MAC 与虚拟网卡 MAC 降级至 30 分防跨机误撞)
            if (!string.IsNullOrWhiteSpace(disc.MacAddress) && !string.IsNullOrWhiteSpace(asset.MacAddress))
            {
                var overlapMacs = GetOverlappingMacs(disc.MacAddress, asset.MacAddress);
                if (overlapMacs.Count > 0)
                {
                    bool hasPhysicalMac = overlapMacs.Any(m => !IsVirtualOrRandomizedMac(m));
                    if (!hasPhysicalMac)
                    {
                        score = Math.Max(score, 30);
                        evidenceParts.Add("检测到随机/虚拟MAC(置信度降级30分)");
                    }
                    else
                    {
                        macMatched = true;
                        score = Math.Max(score, 85);
                        evidenceParts.Add("物理MAC匹配(85分)");
                    }
                }
            }

            // 3. 硬盘硬件序列号比对 (85分)
            if (!string.IsNullOrWhiteSpace(disc.DiskSerials) && !string.IsNullOrWhiteSpace(asset.DiskSerials))
            {
                if (IsDiskOverlap(disc.DiskSerials, asset.DiskSerials))
                {
                    diskMatched = true;
                    score = Math.Max(score, 85);
                    evidenceParts.Add("硬盘物理序列号吻合(85分)");
                }
            }

            // 4. 资产编号 SwNo 比对 (80分)
            if (!string.IsNullOrWhiteSpace(disc.SwNo) &&
                !string.IsNullOrWhiteSpace(asset.SwNo) &&
                string.Equals(disc.SwNo.Trim(), asset.SwNo.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                score = Math.Max(score, 80);
                evidenceParts.Add("资产编号匹配(80分)");
            }

            // 5. 计算机名/资产名称比对 (70分，支持 FQDN 域名前缀与手工登记 AssetName / HostName 双向匹配)
            if (!string.IsNullOrWhiteSpace(disc.HostName))
            {
                string dh = disc.HostName.Trim();
                string dhShort = dh.Contains('.') ? dh.Split('.')[0].Trim() : dh;

                bool nMatch = (!string.IsNullOrWhiteSpace(asset.AssetName) &&
                               (string.Equals(dh, asset.AssetName.Trim(), StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(dhShort, asset.AssetName.Trim(), StringComparison.OrdinalIgnoreCase)))
                           || (!string.IsNullOrWhiteSpace(asset.HostName) &&
                               (string.Equals(dh, asset.HostName.Trim(), StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(dhShort, asset.HostName.Trim(), StringComparison.OrdinalIgnoreCase)));

                if (nMatch)
                {
                    nameMatched = true;
                    score = Math.Max(score, 70);
                    evidenceParts.Add("主机名匹配(70分)");
                }
            }

            // 6. 多因子强关联提升机制 (双因子强认证直接提升至 95~100)
            if (snMatched && (macMatched || nameMatched || diskMatched))
            {
                score = 100;
                evidenceParts.Add("序列号+双因子强认证(满分100)");
            }
            else if (macMatched && (nameMatched || diskMatched))
            {
                score = Math.Max(score, 95);
                evidenceParts.Add("MAC+名/盘双重关联(95分)");
            }

            // 7. 辅助 IP 比对 (微调 +5 分，不能单独作为唯一依据)
            if (score > 0 && !string.IsNullOrWhiteSpace(disc.IPAddress) && !string.IsNullOrWhiteSpace(asset.IPAddress))
            {
                if (IsIpMatch(disc.IPAddress, asset.IPAddress))
                {
                    score = Math.Min(100, score + 5);
                    evidenceParts.Add("IP一致(+5分)");
                }
            }

            string evidence = evidenceParts.Count > 0 ? string.Join(" · ", evidenceParts) : "无有效硬件特征匹配";
            return (score, evidence);
        }

        private static bool IsDiskOverlap(string s1, string s2)
        {
            var set1 = s1.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                         .Where(x => x.Length >= 5 && !x.Equals("None", StringComparison.OrdinalIgnoreCase));
            var set2 = s2.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                         .Where(x => x.Length >= 5 && !x.Equals("None", StringComparison.OrdinalIgnoreCase));
            return set1.Intersect(set2, StringComparer.OrdinalIgnoreCase).Any();
        }

        /// <summary>
        /// 硬件漂移检测：检测内存是否减少、独立显卡是否拆除、硬盘是否更换或容量缩水、CPU 是否变动
        /// </summary>
        private static (bool isDowngrade, int integrityRate) CheckHardwareDrift(MachineDiscoveryResult disc, Asset asset, List<string> driftList)
        {
            bool isDowngrade = false;
            int penalty = 0;

            // 1. 内存比对 (检测是否有内存条损坏或被私自拔出盗窃)
            double discRamGb = ParseMemoryGb(disc.RAM);
            double assetRamGb = ParseMemoryGb(asset.RAM);
            if (discRamGb > 0 && assetRamGb > 0)
            {
                if (discRamGb < assetRamGb * 0.85) // 采集内存显著小于台账 (如原 32G 现 16G)
                {
                    driftList.Add($"🚨 硬件私拆/缩水：原基线内存为 {asset.RAM}，实测仅为 {disc.RAM}（疑似内存条被拔除盗窃）");
                    isDowngrade = true;
                    penalty += 35;
                }
                else if (discRamGb > assetRamGb * 1.15)
                {
                    driftList.Add($"⚡ 内存扩容：原台账为 {asset.RAM}，本次检测到 {disc.RAM}");
                }
            }

            // 2. 高价值独立显卡丢失/拆除检测
            if (asset.HasDedicatedGpu && !disc.HasDedicatedGpu)
            {
                driftList.Add($"🚨 高危硬件私拆：原基线配备独立显卡 [{asset.GpuBadge}]，实测丢失或被拆除（现为: {disc.VideoController}）");
                isDowngrade = true;
                penalty += 40;
            }

            // 3. CPU 架构或核心型号显著变化
            if (!string.IsNullOrWhiteSpace(disc.Processor) && !string.IsNullOrWhiteSpace(asset.Processor))
            {
                string p1 = NormalizeCpuName(disc.Processor);
                string p2 = NormalizeCpuName(asset.Processor);
                if (!string.IsNullOrEmpty(p1) && !string.IsNullOrEmpty(p2) && !p1.Equals(p2, StringComparison.OrdinalIgnoreCase))
                {
                    driftList.Add($"🔄 CPU变动：原 [{asset.Processor}] 现为 [{disc.Processor}]");
                    penalty += 15;
                }
            }

            // 4. 硬盘序列号被替换或调包
            if (!string.IsNullOrWhiteSpace(disc.DiskSerials) && !string.IsNullOrWhiteSpace(asset.DiskSerials))
            {
                var baseSerials = asset.DiskSerials.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                                                   .Select(s => s.Trim()).Where(s => s.Length > 3).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var discSerials = disc.DiskSerials.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                                                   .Select(s => s.Trim()).Where(s => s.Length > 3).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (baseSerials.Count > 0 && discSerials.Count > 0 && !baseSerials.Overlaps(discSerials))
                {
                    driftList.Add($"🚨 硬盘疑似调包：原序列号 [{asset.DiskSerials}] 与当前采集 [{disc.DiskSerials}] 无一吻合");
                    isDowngrade = true;
                    penalty += 25;
                }
            }

            int integrityRate = Math.Max(0, 100 - penalty);
            return (isDowngrade, integrityRate);
        }

        private static bool IsValidSerialNumber(string sn)
        {
            string s = sn.Trim();
            if (s.Length < 3) return false;
            if (s.Equals("None", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("Default string", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("System Serial Number", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("To be filled by O.E.M.", StringComparison.OrdinalIgnoreCase) ||
                s.Equals("123456789", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return true;
        }

        private static bool IsValidUuid(string? uuid)
        {
            if (string.IsNullOrWhiteSpace(uuid)) return false;
            string u = uuid.Trim().ToUpperInvariant();
            if (u.Length < 16) return false;
            if (u == "00000000-0000-0000-0000-000000000000" ||
                u == "FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF" ||
                u == "03000200-0400-0500-0006-000700080009")
            {
                return false;
            }
            return true;
        }

        private static List<string> GetOverlappingMacs(string macs1, string macs2)
        {
            var set1 = macs1.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(CleanMac).Where(m => m.Length == 12).ToHashSet();
            var set2 = macs2.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(CleanMac).Where(m => m.Length == 12).ToHashSet();
            set1.IntersectWith(set2);
            return set1.ToList();
        }

        private static bool IsVirtualOrRandomizedMac(string clean12Hex)
        {
            if (clean12Hex.Length != 12) return true;
            if (clean12Hex == "000000000000" || clean12Hex == "FFFFFFFFFFFF") return true;
            // 本地管理位 (Bit 1 of first octet = 随机/虚拟 MAC，含 Docker 02:42 / Wi-Fi 隐私 MAC)
            if (byte.TryParse(clean12Hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, null, out byte firstByte))
            {
                if ((firstByte & 0x02) != 0) return true;
            }
            // 常见虚拟机 OUI 前缀（Hyper-V / VMware / VirtualBox / QEMU / Xen / Parallels）
            string oui = clean12Hex.Substring(0, 6);
            return oui is "00155D" or "005056" or "000C29" or "000569" or "080027" or "525400" or "00163E" or "001C42";
        }

        private static string CleanMac(string mac)
            => mac.Replace(":", "").Replace("-", "").Trim().ToUpperInvariant();

        private static bool IsIpMatch(string ip1, string ip2)
        {
            var ips1 = ip1.Split(';').Select(x => x.Trim()).Where(x => x.Length > 0);
            var ips2 = ip2.Split(';').Select(x => x.Trim()).Where(x => x.Length > 0);
            return ips1.Intersect(ips2).Any();
        }

        private static double ParseMemoryGb(string? ramStr)
        {
            if (string.IsNullOrWhiteSpace(ramStr)) return 0;
            // 优先匹配带明确单位的总容量（如 "16 GB DDR4 (2x8GB)" 或 "8192 MB"），避免误提取槽位数 "2" 导致误报私拆！
            double? structured = AssetDiscoveryService.ParseRamGb(ramStr);
            if (structured.HasValue && structured.Value > 0) return structured.Value;

            var match = Regex.Match(ramStr, @"(\d+(\.\d+)?)");
            if (match.Success && double.TryParse(match.Groups[1].Value, out double val))
            {
                if (ramStr.Contains("MB", StringComparison.OrdinalIgnoreCase)) return val / 1024.0;
                return val;
            }
            return 0;
        }

        private static string NormalizeCpuName(string cpu)
        {
            // 同时剔除 QueryCpu 附加的 "（N核M线程）" 及商标符号，避免相同 CPU 因格式差异误报 CPU 变动
            string cleaned = Regex.Replace(cpu, @"[（(]\s*\d+\s*核\s*\d+\s*线程\s*[）)]", "", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"\(R\)|\(TM\)|Core|Processor|CPU|@.+", "", RegexOptions.IgnoreCase);
            return Regex.Replace(cleaned, @"\s+", " ").Trim();
        }
    }
}
