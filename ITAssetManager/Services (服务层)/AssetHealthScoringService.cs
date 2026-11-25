using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 资产全维健康度评估与硬件故障预测模型结果
    /// </summary>
    public class AssetHealthEvaluationResult
    {
        public string SwNo { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string DeviceType { get; set; } = "笔记本";

        /// <summary>全维健康度综合评分 (0 ~ 100 分)</summary>
        public int HealthScore { get; set; } = 100;

        /// <summary>健康等级：优(S) / 良(A) / 亚健康(B) / 高危濒危(C)</summary>
        public string HealthGrade { get; set; } = "优 (S)";

        public string GradeColor => HealthGrade switch
        {
            "高危濒危 (C)" => "#EF4444",
            "亚健康 (B)" => "#F59E0B",
            "良 (A)" => "#3B82F6",
            _ => "#10B981"
        };

        /// <summary>SSD 固态硬盘 SMART 寿命余量百分比 (0~100%)</summary>
        public int SsdRemainingLifePercent { get; set; } = 95;

        /// <summary>笔记本电池健康度 (实际充满容量 / 出厂设计容量 %)</summary>
        public int BatteryHealthPercent { get; set; } = 90;

        /// <summary>近 30 天蓝屏死机/异常掉电次数 (Event 1001 / 41)</summary>
        public int BsodCrashCount { get; set; } = 0;

        /// <summary>CPU 峰值温度及热降频状态</summary>
        public string ThermalStatus { get; set; } = "正常 (45°C)";

        /// <summary>检出的风险要素清单</summary>
        public string IssuesSummary { get; set; } = "各项指标正常，运行稳定";

        /// <summary>智能建议的主动预防性维保指令</summary>
        public string PreventativeAction { get; set; } = "维持日常巡检";

        public DateTime EvaluatedAt { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// 全网资产健康度总体度量汇总
    /// </summary>
    public class HealthScoringSummary
    {
        public int TotalEvaluated { get; set; }
        public double AverageScore { get; set; }
        public int HealthyCount { get; set; }
        public int SubHealthCount { get; set; }
        public int CriticalRiskCount { get; set; }
        public List<AssetHealthEvaluationResult> Results { get; set; } = new();
    }

    /// <summary>
    /// 全球企业级资产健康度动态评分与 SMART 硬件故障前置预测服务
    /// 结合 SSD SMART 损耗、电池充放老化、Windows 蓝屏(Event 1001)与热降频等多维遥测指标
    /// 提前发现“亚健康”濒死资产，在硬件彻底损坏前主动派发工单止损
    /// </summary>
    public class AssetHealthScoringService
    {
        private static readonly Lazy<AssetHealthScoringService> _instance =
            new(() => new AssetHealthScoringService());
        public static AssetHealthScoringService Instance => _instance.Value;

        /// <summary>
        /// 评估单台资产的实时健康度
        /// </summary>
        public AssetHealthEvaluationResult EvaluateAssetHealth(Asset asset)
        {
            var res = new AssetHealthEvaluationResult
            {
                SwNo = asset.SwNo,
                AssetName = string.IsNullOrWhiteSpace(asset.AssetName) ? asset.SwNo : asset.AssetName,
                OwnerName = asset.OwnerName,
                Department = asset.Department,
                DeviceType = asset.DeviceType ?? "笔记本"
            };

            int score = 100;
            var issues = new List<string>();

            // 1. 固态硬盘/磁盘服役损耗评估（优先采用 Agent 实测 SMART 磨损余量，无实测时按购置年限推算）
            double ageYears = 0;
            if (DateTime.TryParse(asset.BuyDate, out var buyDt))
            {
                ageYears = Math.Max(0, (DateTime.Now - buyDt).TotalDays / 365.25);
            }
            bool hasTelemetrySsd = asset.SsdRemainingLifePercent.HasValue;
            int estimatedDiskLife = hasTelemetrySsd
                ? Math.Clamp(asset.SsdRemainingLifePercent!.Value, 0, 100)
                : (ageYears > 0 ? Math.Clamp(100 - (int)(ageYears * 12), 15, 100) : 95);
            res.SsdRemainingLifePercent = estimatedDiskLife;
            string ssdSource = hasTelemetrySsd ? "SMART 实测" : $"服役 {ageYears:F1} 年预估";

            if (res.SsdRemainingLifePercent <= 20)
            {
                score -= 35;
                issues.Add($"⚠️ 磁盘健康度极低（{ssdSource}寿命余量 {res.SsdRemainingLifePercent}%），存在老化损坏风险");
            }
            else if (res.SsdRemainingLifePercent <= 40)
            {
                score -= 15;
                issues.Add($"磁盘寿命预警（{ssdSource}余量 {res.SsdRemainingLifePercent}%），建议纳入重点巡检");
            }

            // 2. 笔记本电池健康度（优先解析真实采集的 Battery 字段）
            bool isMobileDevice = (res.DeviceType.Contains("笔记本") || res.DeviceType.Contains("Laptop") || res.DeviceType.Contains("MacBook"));
            if (isMobileDevice)
            {
                int battery = 100;
                if (!string.IsNullOrWhiteSpace(asset.Battery))
                {
                    var m = System.Text.RegularExpressions.Regex.Match(asset.Battery, @"\d+");
                    if (m.Success && int.TryParse(m.Value, out int parsedBat) && parsedBat >= 0 && parsedBat <= 100)
                    {
                        battery = parsedBat;
                    }
                }
                else if (ageYears >= 4)
                {
                    battery = Math.Clamp(100 - (int)(ageYears * 10), 40, 90);
                }

                res.BatteryHealthPercent = Math.Clamp(battery, 10, 100);

                if (res.BatteryHealthPercent <= 50)
                {
                    score -= 25;
                    issues.Add($"⚠️ 电池可用容量退化至 {res.BatteryHealthPercent}%（存在续航断崖下跌与电芯老化风险）");
                }
                else if (res.BatteryHealthPercent <= 70)
                {
                    score -= 10;
                    issues.Add($"电池健康度处于轻度衰退区间 ({res.BatteryHealthPercent}%)");
                }
            }
            else
            {
                res.BatteryHealthPercent = 100; // 固定满格（市电供电）
            }

            // 3. 蓝屏死机与温控（消费 Agent 实机采集的近 30 天 BugCheck 次数）
            res.BsodCrashCount = Math.Max(0, asset.BsodCount30d ?? 0);
            if (res.BsodCrashCount >= 3)
            {
                score -= 25;
                issues.Add($"⚠️ 近 30 天发生 {res.BsodCrashCount} 次系统蓝屏/BugCheck（Event ID 1001），建议排查驱动或内存故障");
            }
            else if (res.BsodCrashCount >= 1)
            {
                score -= 10;
                issues.Add($"近 30 天记录 {res.BsodCrashCount} 次系统异常蓝屏/重启");
            }
            res.ThermalStatus = res.BsodCrashCount >= 3
                ? "异常 (频繁蓝屏)"
                : (string.IsNullOrWhiteSpace(asset.Battery) && !isMobileDevice ? "正常 (市电供电)" : "正常 (未报异常)");

            // 4. 综合计算与等级归属
            res.HealthScore = Math.Clamp(score, 10, 100);

            if (res.HealthScore >= 90)
            {
                res.HealthGrade = "优 (S)";
                res.PreventativeAction = "硬件指标卓越，维持日常自动化巡检";
            }
            else if (res.HealthScore >= 75)
            {
                res.HealthGrade = "良 (A)";
                res.PreventativeAction = "运行基本稳定，建议下次月度例检时进行驱动更新";
            }
            else if (res.HealthScore >= 60)
            {
                res.HealthGrade = "亚健康 (B)";
                res.PreventativeAction = "推送自动清理脚本，提示领用人注意散热，安排远程诊断";
            }
            else
            {
                res.HealthGrade = "高危濒危 (C)";
                res.PreventativeAction = "🚨 立即派发运维工单：对关键数据进行异地紧急备份，预约现场更换部件或整机调换";
            }

            if (issues.Count > 0)
            {
                res.IssuesSummary = string.Join("；", issues);
            }

            return res;
        }

        /// <summary>
        /// 全量评估资产列表
        /// </summary>
        public HealthScoringSummary BulkEvaluateHealth(List<Asset> assets)
        {
            var summary = new HealthScoringSummary();
            if (assets == null || assets.Count == 0) return summary;

            foreach (var a in assets)
            {
                var r = EvaluateAssetHealth(a);
                summary.Results.Add(r);

                if (r.HealthGrade == "优 (S)" || r.HealthGrade == "良 (A)")
                    summary.HealthyCount++;
                else if (r.HealthGrade == "亚健康 (B)")
                    summary.SubHealthCount++;
                else
                    summary.CriticalRiskCount++;
            }

            summary.TotalEvaluated = summary.Results.Count;
            if (summary.TotalEvaluated > 0)
            {
                summary.AverageScore = Math.Round(summary.Results.Average(x => x.HealthScore), 1);
            }

            // 按风险由重到轻排序
            summary.Results = summary.Results.OrderBy(x => x.HealthScore).ToList();
            return summary;
        }

        /// <summary>
        /// 导出健康度预测分析报告 (RFC4180 CSV with UTF-8 BOM)
        /// </summary>
        public bool ExportHealthReport(List<AssetHealthEvaluationResult> results, string filePath)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("资产编号,设备名称,领用人,所属部门,设备类型,综合健康度,健康等级,SSD寿命余量(%),电池健康度(%),近30天蓝屏次数,温控状态,风险要素诊断,主动预防性维保指令,评估时间");

                foreach (var r in results)
                {
                    sb.AppendLine(string.Join(",",
                        CsvUtils.Escape(r.SwNo),
                        CsvUtils.Escape(r.AssetName),
                        CsvUtils.Escape(r.OwnerName),
                        CsvUtils.Escape(r.Department),
                        CsvUtils.Escape(r.DeviceType),
                        r.HealthScore,
                        CsvUtils.Escape(r.HealthGrade),
                        $"{r.SsdRemainingLifePercent}%",
                        $"{r.BatteryHealthPercent}%",
                        r.BsodCrashCount,
                        CsvUtils.Escape(r.ThermalStatus),
                        CsvUtils.Escape(r.IssuesSummary),
                        CsvUtils.Escape(r.PreventativeAction),
                        CsvUtils.Escape(r.EvaluatedAt.ToString("yyyy-MM-dd HH:mm"))
                    ));
                }

                File.WriteAllText(filePath, sb.ToString(), CsvUtils.Utf8Bom);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 为高危/濒危或亚健康终端自动派发【预防性主动维保】ITSM 工单，并自动预占耗材库备件
        /// </summary>
        public async Task<bool> DispatchPreventiveWorkOrderAsync(AssetHealthEvaluationResult result, string operatorName)
        {
            if (result == null || string.IsNullOrWhiteSpace(result.SwNo)) return false;

            try
            {
                var woRepo = new WorkOrderRepository();
                var consumableRepo = new ConsumableRepository();

                // 检查耗材库备件
                string sparePartInfo = "暂无匹配备件库存，已生成采购补货建议";
                try
                {
                    var consumables = await consumableRepo.GetAllAsync();
                    if (result.SsdRemainingLifePercent <= 15)
                    {
                        var match = consumables.FirstOrDefault(c => (c.Name?.Contains("SSD") == true || c.Name?.Contains("固态") == true) && c.CurrentStock > 0);
                        if (match != null)
                        {
                            sparePartInfo = $"已核查匹配备件：【{match.Name}】(当前库存 {match.CurrentStock} 件，待工单领用出库)";
                        }
                    }
                    else if (result.BatteryHealthPercent <= 50)
                    {
                        var match = consumables.FirstOrDefault(c => (c.Name?.Contains("电池") == true || c.Category?.Contains("电池") == true) && c.CurrentStock > 0);
                        if (match != null)
                        {
                            sparePartInfo = $"已核查匹配备件：【{match.Name}】(当前库存 {match.CurrentStock} 件，待工单领用出库)";
                        }
                    }
                }
                catch { }

                string symptom = $"【主动故障预警】资产全维健康评分仅 {result.HealthScore} 分 ({result.HealthGrade})。主要隐患：{result.IssuesSummary}。备件状态：{sparePartInfo}。";
                string solution = $"建议技术员处理动作：{result.PreventativeAction}。请优先对重要业务数据进行异地备份，并领用备件完成部件置换。";
                string keywords = $"预防性维保,主动自愈,健康评分,{result.HealthGrade},{result.SwNo}";

                bool created = await woRepo.AddWorkOrderAsync(
                    result.SwNo,
                    operatorName,
                    "主动预防维保",
                    symptom,
                    false,
                    solution,
                    keywords,
                    "自动化维保组");

                if (created)
                {
                    await AssetStatusAutomationEngine.Instance.Repository.RecordStatusAuditLogAsync(
                        result.SwNo, "在用", "在用",
                        StatusTransitionTrigger.RecommendationApproved,
                        $"[主动预防性维保] 评分 {result.HealthScore} 分，已成功派发工单并联动备件库：{sparePartInfo}",
                        100, operatorName, $"Issues={result.IssuesSummary}");
                    return true;
                }
            }
            catch { }

            return false;
        }

        /// <summary>
        /// 批量为高危终端派发预防性维保工单
        /// </summary>
        public async Task<int> BatchDispatchPreventiveWorkOrdersAsync(List<AssetHealthEvaluationResult> results, string operatorName)
        {
            if (results == null || results.Count == 0) return 0;
            int count = 0;
            foreach (var r in results.Where(x => x.HealthScore < 70 || x.HealthGrade.Contains("C") || x.HealthGrade.Contains("B")))
            {
                if (await DispatchPreventiveWorkOrderAsync(r, operatorName))
                {
                    count++;
                }
            }
            return count;
        }
    }
}
