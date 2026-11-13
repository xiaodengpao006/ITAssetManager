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
                return result;
            }

            int bestScore = 0;
            Asset? bestMatch = null;

            foreach (var asset in existingAssets)
            {
                int score = CalculateMatchScore(disc, asset);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestMatch = asset;
                }
            }

            result.MatchScore = bestScore;
            result.MatchedAsset = bestMatch;
            disc.ReconciliationScore = bestScore;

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
            }

            return result;
        }

        /// <summary>
        /// 多维加权打分：HostSN (90分) > MAC (85分) > SwNo (80分) > HostName (70分) > IP (30分)
        /// </summary>
        public static int CalculateMatchScore(MachineDiscoveryResult disc, Asset asset)
        {
            int score = 0;

            // 1. BIOS 序列号精确比对 (90分，排除无效通用字符)
            if (!string.IsNullOrWhiteSpace(disc.HostSN) &&
                !string.IsNullOrWhiteSpace(asset.HostSN) &&
                IsValidSerialNumber(disc.HostSN) &&
                IsValidSerialNumber(asset.HostSN))
            {
                if (string.Equals(disc.HostSN.Trim(), asset.HostSN.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    score = Math.Max(score, 90);
                }
            }

            // 2. MAC 地址比对 (85分)
            if (!string.IsNullOrWhiteSpace(disc.MacAddress) && !string.IsNullOrWhiteSpace(asset.MacAddress))
            {
                if (IsMacOverlap(disc.MacAddress, asset.MacAddress))
                {
                    score = Math.Max(score, 85);
                }
            }

            // 3. 资产编号 SwNo 比对 (80分)
            if (!string.IsNullOrWhiteSpace(disc.SwNo) &&
                !string.IsNullOrWhiteSpace(asset.SwNo) &&
                string.Equals(disc.SwNo.Trim(), asset.SwNo.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                score = Math.Max(score, 80);
            }

            // 4. 计算机名/资产名称比对 (70分，支持 FQDN 域名前缀与手工登记 AssetName / HostName 双向匹配)
            if (!string.IsNullOrWhiteSpace(disc.HostName))
            {
                string dh = disc.HostName.Trim();
                string dhShort = dh.Contains('.') ? dh.Split('.')[0].Trim() : dh;

                bool nameMatched = (!string.IsNullOrWhiteSpace(asset.AssetName) &&
                                    (string.Equals(dh, asset.AssetName.Trim(), StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(dhShort, asset.AssetName.Trim(), StringComparison.OrdinalIgnoreCase)))
                                || (!string.IsNullOrWhiteSpace(asset.HostName) &&
                                    (string.Equals(dh, asset.HostName.Trim(), StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(dhShort, asset.HostName.Trim(), StringComparison.OrdinalIgnoreCase)));

                if (nameMatched)
                {
                    score = Math.Max(score, 70);
                }
            }

            // 5. 辅助 IP 比对 (30分，不能单独作为唯一依据)
            if (score > 0 && !string.IsNullOrWhiteSpace(disc.IPAddress) && !string.IsNullOrWhiteSpace(asset.IPAddress))
            {
                if (IsIpMatch(disc.IPAddress, asset.IPAddress))
                {
                    score = Math.Min(100, score + 10);
                }
            }

            return score;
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

        private static bool IsMacOverlap(string macs1, string macs2)
        {
            var set1 = macs1.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(CleanMac).Where(m => m.Length == 12).ToHashSet();
            var set2 = macs2.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(CleanMac).Where(m => m.Length == 12).ToHashSet();
            return set1.Overlaps(set2);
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
            return Regex.Replace(cpu, @"\(R\)|\(TM\)|Core|Processor|CPU|@.+", "", RegexOptions.IgnoreCase).Trim();
        }
    }
}
