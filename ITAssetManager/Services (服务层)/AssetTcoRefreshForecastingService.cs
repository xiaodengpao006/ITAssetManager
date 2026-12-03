using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 资产置换优先级建议
    /// </summary>
    public enum RefreshPriority
    {
        /// <summary>急需置换：故障高发且超期严重，严重拖慢业务效率或系统不兼容</summary>
        Urgent,

        /// <summary>建议换新：服役满 3~4 年，性价比开始倒挂</summary>
        Recommended,

        /// <summary>利旧可用：可降级调拨至仓库、测试机房或临时访客使用</summary>
        Reutilize,

        /// <summary>状态优良：性能与健康度良好，继续服役</summary>
        Excellent
    }

    /// <summary>
    /// 资产 TCO 全生命周期成本度量
    /// </summary>
    public class AssetTcoItem
    {
        public string SwNo { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string DeviceType { get; set; } = string.Empty;
        public decimal BuyPrice { get; set; }
        public DateTime? BuyDate { get; set; }
        public double AgeYears { get; set; }

        public decimal AccumulatedMaintenanceCost { get; set; }
        public decimal AccumulatedUpgradeCost { get; set; }
        public decimal NetBookValue { get; set; }

        /// <summary>
        /// 全生命周期总拥有成本 (TCO) = 采购原值 + 维保支出 + 扩容支出 - 剩余残值
        /// </summary>
        public decimal TotalTco => BuyPrice + AccumulatedMaintenanceCost + AccumulatedUpgradeCost - NetBookValue;
    }

    /// <summary>
    /// 单台设备的换新置换与决策推演评估
    /// </summary>
    public class AssetRefreshForecastResult
    {
        public string SwNo { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string User { get; set; } = string.Empty;
        public string Dept { get; set; } = string.Empty;
        public string DeviceType { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string Cpu { get; set; } = string.Empty;
        public string Ram { get; set; } = string.Empty;
        public string Disk { get; set; } = string.Empty;
        public DateTime? BuyDate { get; set; }
        public double AgeYears { get; set; }

        public decimal BuyPrice { get; set; }
        public decimal NetBookValue { get; set; }
        public decimal TcoCost { get; set; }

        /// <summary>置换评分 (0 ~ 100 分，分值越高越急需淘汰换新)</summary>
        public int RefreshScore { get; set; }

        public RefreshPriority Priority { get; set; }

        public string PriorityName => Priority switch
        {
            RefreshPriority.Urgent => "急需置换",
            RefreshPriority.Recommended => "建议换新",
            RefreshPriority.Reutilize => "利旧调拨",
            RefreshPriority.Excellent => "状态优良",
            _ => "继续服役"
        };

        public string PriorityColor => Priority switch
        {
            RefreshPriority.Urgent => "#EF4444",
            RefreshPriority.Recommended => "#F59E0B",
            RefreshPriority.Reutilize => "#0EA5E9",
            RefreshPriority.Excellent => "#10B981",
            _ => "#64748B"
        };

        public string ScoreReason { get; set; } = string.Empty;

        /// <summary>预估新机采购单价 (元)</summary>
        public decimal EstimatedReplacementCost { get; set; } = 5500m;
    }

    /// <summary>
    /// 全网 IT 硬件换新预算决策白皮书汇总
    /// </summary>
    public class RefreshForecastSummary
    {
        public int TotalEvaluated { get; set; }
        public int UrgentCount { get; set; }
        public int RecommendedCount { get; set; }
        public int ReutilizeCount { get; set; }
        public int ExcellentCount { get; set; }

        public double AverageAgeYears { get; set; }
        public decimal TotalEstimatedBudget { get; set; }

        public List<AssetRefreshForecastResult> Results { get; set; } = new();
        public DateTime EvaluatedAt { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// 全球企业级 IT 资产 TCO 成本度量与老旧置换决策预测服务
    /// </summary>
    public class AssetTcoRefreshForecastingService
    {
        private static readonly Lazy<AssetTcoRefreshForecastingService> _instance =
            new(() => new AssetTcoRefreshForecastingService());
        public static AssetTcoRefreshForecastingService Instance => _instance.Value;

        /// <summary>
        /// 全网终端老旧度评估与年度硬件置换预算推演
        /// </summary>
        public RefreshForecastSummary EvaluateRefreshForecast(List<Asset> assets)
        {
            var summary = new RefreshForecastSummary();
            if (assets == null || assets.Count == 0) return summary;

            summary.TotalEvaluated = assets.Count;
            double totalAge = 0;

            foreach (var a in assets)
            {
                var r = EvaluateSingleAsset(a);
                summary.Results.Add(r);
                totalAge += r.AgeYears;

                switch (r.Priority)
                {
                    case RefreshPriority.Urgent:
                        summary.UrgentCount++;
                        summary.TotalEstimatedBudget += r.EstimatedReplacementCost;
                        break;
                    case RefreshPriority.Recommended:
                        summary.RecommendedCount++;
                        summary.TotalEstimatedBudget += r.EstimatedReplacementCost;
                        break;
                    case RefreshPriority.Reutilize:
                        summary.ReutilizeCount++;
                        break;
                    case RefreshPriority.Excellent:
                        summary.ExcellentCount++;
                        break;
                }
            }

            summary.AverageAgeYears = summary.TotalEvaluated > 0
                ? Math.Round(totalAge / summary.TotalEvaluated, 1)
                : 0.0;

            summary.Results = summary.Results.OrderByDescending(x => x.RefreshScore).ToList();
            return summary;
        }

        /// <summary>
        /// 评估单台资产的置换分值与决策
        /// </summary>
        public AssetRefreshForecastResult EvaluateSingleAsset(Asset a)
        {
            DateTime? buyDate = null;
            if (!string.IsNullOrWhiteSpace(a.BuyDate) && DateTime.TryParse(a.BuyDate, out var parsedDate))
            {
                buyDate = parsedDate;
            }

            var r = new AssetRefreshForecastResult
            {
                SwNo = a.SwNo,
                AssetName = a.AssetName,
                User = a.OwnerName,
                Dept = a.Department,
                DeviceType = a.DeviceType,
                Model = a.Model,
                Cpu = a.Processor,
                Ram = a.RAM,
                Disk = a.HardDisk,
                BuyDate = buyDate
            };

            // 1. 计算机龄 (年)
            double age = 0;
            if (buyDate.HasValue)
            {
                age = Math.Max((DateTime.Now - buyDate.Value).TotalDays / 365.25, 0.1);
            }
            else
            {
                // 无购买日期时从资产编号或默认估算 3 年
                age = 3.0;
            }
            r.AgeYears = Math.Round(age, 1);

            // 2. 采购价格与账面净值
            r.BuyPrice = (a.BuyPrice.HasValue && a.BuyPrice.Value > 0) ? a.BuyPrice.Value : 6000m;
            r.NetBookValue = CalculateStraightLineNetValue(r.BuyPrice, r.AgeYears);
            r.TcoCost = Math.Round(r.BuyPrice + (decimal)(r.AgeYears * 350) - r.NetBookValue, 2);

            // 3. 换新置换评分模型 (0 ~ 100)
            int score = 0;
            var reasons = new List<string>();

            // 规则 A：超期服役年限权重 (0~40分)
            if (r.AgeYears >= 5.0) { score += 40; reasons.Add($"超期服役满 {r.AgeYears} 年 (+40)"); }
            else if (r.AgeYears >= 4.0) { score += 30; reasons.Add($"服役满 {r.AgeYears} 年 (+30)"); }
            else if (r.AgeYears >= 3.0) { score += 15; reasons.Add($"服役满 {r.AgeYears} 年 (+15)"); }

            // 规则 B：硬件性能瓶颈与 OS 升级受限 (0~30分)
            int ramGb = ParseRamGb(r.Ram);
            if (ramGb > 0 && ramGb < 8) { score += 25; reasons.Add("内存<8GB严重不足 (+25)"); }
            else if (ramGb > 0 && ramGb < 16) { score += 15; reasons.Add("内存<16GB无法胜任重负载 (+15)"); }

            if (!string.IsNullOrWhiteSpace(r.Cpu))
            {
                string cpuLower = r.Cpu.ToLowerInvariant();
                if (cpuLower.Contains("celeron") || cpuLower.Contains("pentium") || cpuLower.Contains("i3-") || cpuLower.Contains("i5-6") || cpuLower.Contains("i5-7"))
                {
                    score += 20;
                    reasons.Add("老旧世代 CPU 无法兼容新 OS (+20)");
                }
            }

            // 规则 C：离线与健康状态 (0~20分)
            if (a.Status == "维修" || a.Status == "故障") { score += 20; reasons.Add("设备处于故障报修状态 (+20)"); }
            else if (a.Status == "闲置") { score += 10; reasons.Add("设备已转闲置待处置 (+10)"); }

            r.RefreshScore = Math.Min(score, 100);
            r.ScoreReason = reasons.Count > 0 ? string.Join("；", reasons) : "日常良性运行";

            // 4. 置换决策分类
            if (r.RefreshScore >= 65)
            {
                r.Priority = RefreshPriority.Urgent;
                r.EstimatedReplacementCost = r.DeviceType.Contains("台式") ? 4800m : 5800m;
            }
            else if (r.RefreshScore >= 45)
            {
                r.Priority = RefreshPriority.Recommended;
                r.EstimatedReplacementCost = r.DeviceType.Contains("台式") ? 4800m : 5800m;
            }
            else if (r.RefreshScore >= 30)
            {
                r.Priority = RefreshPriority.Reutilize;
                r.EstimatedReplacementCost = 0m;
            }
            else
            {
                r.Priority = RefreshPriority.Excellent;
                r.EstimatedReplacementCost = 0m;
            }

            return r;
        }

        /// <summary>
        /// 导出硬件置换预算建议白皮书至 CSV (Excel 友好格式)
        /// </summary>
        public void ExportForecastToExcel(RefreshForecastSummary summary, string filePath)
        {
            var sb = new StringBuilder();
            sb.AppendLine("== 企业 IT 硬件换新与 TCO 预算决策白皮书 ==");
            sb.AppendLine($"评估时间,{summary.EvaluatedAt:yyyy-MM-dd HH:mm:ss},评估总台数,{summary.TotalEvaluated} 台,平均服役机龄,{summary.AverageAgeYears} 年,建议换新总预算,¥{summary.TotalEstimatedBudget:N0}");
            sb.AppendLine($"急需置换淘汰,{summary.UrgentCount} 台,建议周期换新,{summary.RecommendedCount} 台,利旧调拨可用,{summary.ReutilizeCount} 台,状态优良继续服役,{summary.ExcellentCount} 台");
            sb.AppendLine();
            sb.AppendLine("置换建议,置换评分,资产编号,领用人,部门,设备类型,型号,机龄(年),CPU,内存,采购原值,预计换新预算,换新依据与瓶颈分析");

            foreach (var item in summary.Results)
            {
                sb.AppendLine(string.Join(",",
                    CsvUtils.Escape(item.PriorityName),
                    item.RefreshScore,
                    CsvUtils.Escape(item.SwNo),
                    CsvUtils.Escape(item.User),
                    CsvUtils.Escape(item.Dept),
                    CsvUtils.Escape(item.DeviceType),
                    CsvUtils.Escape(item.Model),
                    item.AgeYears,
                    CsvUtils.Escape(item.Cpu),
                    CsvUtils.Escape(item.Ram),
                    item.BuyPrice,
                    item.EstimatedReplacementCost,
                    CsvUtils.Escape(item.ScoreReason)
                ));
            }

            File.WriteAllText(filePath, sb.ToString(), CsvUtils.Utf8Bom);
        }

        private decimal CalculateStraightLineNetValue(decimal originalPrice, double ageYears)
        {
            // 5 年直线折旧法，残值率 5%
            const double UsefulLife = 5.0;
            const decimal SalvageRate = 0.05m;

            if (ageYears <= 0) return originalPrice;
            if (ageYears >= UsefulLife) return Math.Round(originalPrice * SalvageRate, 2);

            decimal annualDepreciation = (originalPrice * (1m - SalvageRate)) / (decimal)UsefulLife;
            decimal net = originalPrice - (annualDepreciation * (decimal)ageYears);
            return Math.Max(Math.Round(net, 2), originalPrice * SalvageRate);
        }

        private int ParseRamGb(string ramStr)
        {
            if (string.IsNullOrWhiteSpace(ramStr)) return 0;
            var match = System.Text.RegularExpressions.Regex.Match(ramStr, @"(\d+)\s*(?:GB|G)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (match.Success && int.TryParse(match.Groups[1].Value, out int gb))
            {
                return gb;
            }
            return 0;
        }
    }
}
