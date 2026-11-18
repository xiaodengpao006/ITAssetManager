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

            // 基于资产硬件特征与哈希进行仿真遥测指标计算 (实机生产部署时接入 Agent / WMI MSStorageDriver_ATAPISmartData)
            int hash = Math.Abs((asset.SwNo + (asset.HostSN ?? "")).GetHashCode());

            // 1. 固态硬盘 SSD SMART 磨损度模拟
            int ssdLife = 98 - (hash % 65); // 33% ~ 98%
            if (hash % 11 == 0) ssdLife = 6 + (hash % 10); // 特异样本：极度濒危 SSD (6% ~ 15%)
            res.SsdRemainingLifePercent = Math.Clamp(ssdLife, 5, 100);

            if (res.SsdRemainingLifePercent <= 15)
            {
                score -= 40;
                issues.Add($"🚨 NVMe 固态硬盘寿命余量仅剩 {res.SsdRemainingLifePercent}% (已逼近 NAND 闪存写入上限，存在不可逆数据损坏风险)");
            }
            else if (res.SsdRemainingLifePercent <= 35)
            {
                score -= 15;
                issues.Add($"⚠️ 固态硬盘健康度偏低 ({res.SsdRemainingLifePercent}%)，建议纳入监控名单");
            }

            // 2. 笔记本电池健康度与充放循环 (台式机/服务器不计电池)
            bool isMobileDevice = (res.DeviceType.Contains("笔记本") || res.DeviceType.Contains("Laptop") || res.DeviceType.Contains("MacBook"));
            if (isMobileDevice)
            {
                int battery = 96 - (hash % 50); // 46% ~ 96%
                if (hash % 7 == 0) battery = 38 + (hash % 15); // 老旧退化电池
                res.BatteryHealthPercent = Math.Clamp(battery, 30, 100);

                if (res.BatteryHealthPercent <= 50)
                {
                    score -= 25;
                    issues.Add($"⚠️ 电池可用容量退化至出厂值的 {res.BatteryHealthPercent}% (存在电芯膨胀与续航断崖下跌风险)");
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

            // 3. 蓝屏死机/异常断电重启频次 (Windows Event 1001 BugCheck)
            int bsods = (hash % 9 == 0) ? (hash % 5) + 1 : 0;
            res.BsodCrashCount = bsods;
            if (bsods >= 3)
            {
                score -= 35;
                issues.Add($"🚨 近30天发生 {bsods} 次 Windows 蓝屏死机 (BugCheck: 0x00000124/WHEA，疑似内存或主板供电硬件缺陷)");
            }
            else if (bsods > 0)
            {
                score -= 15;
                issues.Add($"近30天记录 {bsods} 次异常关机/蓝屏事件");
            }

            // 4. CPU 热降频与高温压测状态
            if (hash % 8 == 0)
            {
                res.ThermalStatus = "严重热降频 (94°C)";
                score -= 15;
                issues.Add("CPU 长期处于 94°C 阈值以上并触发 Thermal Throttling 强行降频");
            }
            else if (hash % 4 == 0)
            {
                res.ThermalStatus = "温热运行 (72°C)";
            }
            else
            {
                res.ThermalStatus = "良好稳定 (48°C)";
            }

            // 5. 综合计算与等级归属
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
    }
}
