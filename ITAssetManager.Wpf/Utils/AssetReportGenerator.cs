using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// IT 资产综合运行与合规分析月报生成器 (HTML / 打印与 PDF 导出)
    /// </summary>
    public static class AssetReportGenerator
    {
        public static async Task<string> GenerateReportHtmlAsync(List<Asset> assets)
        {
            var now = DateTime.Now;

            // 1. 基础总量统计
            int total = assets.Count;
            int inUse = assets.Count(a => a.Status != null && a.Status.Contains("在用"));
            int idle = assets.Count(a => a.Status != null && (a.Status.Contains("闲置") || a.Status.Contains("备用") || string.Equals(a.Status, "In Stock", StringComparison.OrdinalIgnoreCase)));
            int retired = assets.Count(a => a.Status != null && a.Status.Contains("报废"));

            decimal totalBuyPrice = assets.Sum(a => a.BuyPrice ?? 0m);
            decimal totalNetValue = assets.Sum(a => a.NetBookValue);
            decimal totalDepreciation = totalBuyPrice - totalNetValue;

            decimal idleBuyPrice = assets.Where(a => a.Status != null && (a.Status.Contains("闲置") || a.Status.Contains("备用"))).Sum(a => a.BuyPrice ?? 0m);
            decimal idleNetValue = assets.Where(a => a.Status != null && (a.Status.Contains("闲置") || a.Status.Contains("备用"))).Sum(a => a.NetBookValue);

            // 2. 操作系统与 Win11 兼容性
            var pcAssets = assets.Where(a => !AssetDeviceTypes.NetworkTypes.Contains(a.DeviceType)).ToList();
            int pcTotal = pcAssets.Count;
            int win11Count = pcAssets.Count(a => a.IsWin11);
            int win10Upgrade = pcAssets.Count(a => a.IsWin10 && a.IsHardwareWin11Compatible);
            int win10Incompatible = pcAssets.Count(a => a.IsWin10 && !a.IsHardwareWin11Compatible);
            int legacyOs = pcAssets.Count(a => a.IsLegacyOs);
            double win11Rate = pcTotal > 0 ? (double)win11Count / pcTotal * 100 : 0;
            decimal estUpgradeBudget = (win10Incompatible + legacyOs) * 4500m;

            // 3. 役龄梯队
            int ageNew = assets.Count(a => a.AgeCategory == "New");
            int ageMedium = assets.Count(a => a.AgeCategory == "Medium");
            int ageOld = assets.Count(a => a.AgeCategory == "Old");
            int ageUnknown = assets.Count(a => a.AgeCategory == "Unknown");

            // 4. 部门资产排行前 5 名
            var deptGroups = assets
                .Where(a => !string.IsNullOrEmpty(a.Department))
                .GroupBy(a => a.Department)
                .Select(g => new
                {
                    Dept = g.Key,
                    Count = g.Count(),
                    TotalValue = g.Sum(x => x.BuyPrice ?? 0m),
                    NetValue = g.Sum(x => x.NetBookValue)
                })
                .OrderByDescending(x => x.TotalValue)
                .Take(5)
                .ToList();

            // 超期服役需关注清单 (Top 15)
            var overdueList = assets.Where(a => a.IsOverdueService).OrderByDescending(a => a.AgeYears ?? 0).Take(15).ToList();

            StringBuilder sb = new();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"zh-CN\">");
            sb.AppendLine("<head>");
            sb.AppendLine("  <meta charset=\"UTF-8\">");
            sb.AppendLine("  <title>IT 资产综合运行与合规分析简报</title>");
            sb.AppendLine("  <style>");
            sb.AppendLine("    body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', 'Microsoft YaHei', sans-serif; margin: 30px; color: #1e293b; background: #f8fafc; }");
            sb.AppendLine("    .container { max-width: 1000px; margin: 0 auto; background: #fff; padding: 36px 40px; border-radius: 12px; box-shadow: 0 4px 20px rgba(0,0,0,0.06); }");
            sb.AppendLine("    .header { border-bottom: 2px solid #e2e8f0; padding-bottom: 20px; margin-bottom: 28px; }");
            sb.AppendLine("    .header h1 { margin: 0 0 8px 0; font-size: 24px; color: #0f172a; }");
            sb.AppendLine("    .header .meta { font-size: 13px; color: #64748b; }");
            sb.AppendLine("    .kpi-grid { display: grid; grid-template-columns: repeat(4, 1fr); gap: 16px; margin-bottom: 30px; }");
            sb.AppendLine("    .kpi-card { background: #f1f5f9; padding: 16px; border-radius: 8px; border-left: 4px solid #2563eb; }");
            sb.AppendLine("    .kpi-card.green { border-left-color: #10b981; }");
            sb.AppendLine("    .kpi-card.amber { border-left-color: #f59e0b; }");
            sb.AppendLine("    .kpi-card.red { border-left-color: #ef4444; }");
            sb.AppendLine("    .kpi-card .label { font-size: 12px; color: #64748b; margin-bottom: 4px; }");
            sb.AppendLine("    .kpi-card .value { font-size: 22px; font-weight: bold; color: #0f172a; }");
            sb.AppendLine("    .kpi-card .sub { font-size: 11px; color: #94a3b8; margin-top: 4px; }");
            sb.AppendLine("    h2 { font-size: 16px; color: #1e293b; margin: 28px 0 14px 0; padding-left: 10px; border-left: 4px solid #3b82f6; }");
            sb.AppendLine("    table { width: 100%; border-collapse: collapse; margin-bottom: 20px; font-size: 13px; }");
            sb.AppendLine("    th, td { padding: 10px 12px; text-align: left; border-bottom: 1px solid #e2e8f0; }");
            sb.AppendLine("    th { background: #f8fafc; font-weight: 600; color: #475569; }");
            sb.AppendLine("    .badge { display: inline-block; padding: 2px 8px; border-radius: 4px; font-size: 11px; font-weight: 600; }");
            sb.AppendLine("    .badge-green { background: #dcfce7; color: #15803d; }");
            sb.AppendLine("    .badge-yellow { background: #fef3c7; color: #b45309; }");
            sb.AppendLine("    .badge-red { background: #fee2e2; color: #b91c1c; }");
            sb.AppendLine("    .advice-box { background: #eff6ff; border: 1px solid #bfdbfe; border-radius: 8px; padding: 16px; margin-top: 24px; font-size: 13px; line-height: 1.6; }");
            sb.AppendLine("    .print-btn { display: inline-block; background: #2563eb; color: #fff; padding: 8px 16px; border-radius: 6px; text-decoration: none; font-size: 13px; float: right; margin-top: -8px; cursor: pointer; border: none; }");
            sb.AppendLine("    @media print {");
            sb.AppendLine("      body { background: #fff; margin: 0; }");
            sb.AppendLine("      .container { box-shadow: none; padding: 0; width: 100%; }");
            sb.AppendLine("      .print-btn { display: none; }");
            sb.AppendLine("    }");
            sb.AppendLine("  </style>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");
            sb.AppendLine("  <div class=\"container\">");
            sb.AppendLine("    <div class=\"header\">");
            sb.AppendLine("      <button class=\"print-btn\" onclick=\"window.print()\">🖨️ 打印 / 导出 PDF</button>");
            sb.AppendLine("      <h1>IT 资产综合运行与合规分析月报</h1>");
            sb.AppendLine($"      <div class=\"meta\">生成时间：{now:yyyy年MM月dd日 HH:mm} &nbsp;|&nbsp; 统计范围：在网/在库全量设备（共 {total} 件） &nbsp;|&nbsp; 编制人：{System.Net.WebUtility.HtmlEncode(CurrentUser.RealName ?? "IT管理员")}</div>");
            sb.AppendLine("    </div>");

            // KPI Grid
            sb.AppendLine("    <div class=\"kpi-grid\">");
            sb.AppendLine($"      <div class=\"kpi-card\"><div class=\"label\">资产总原值</div><div class=\"value\">¥{totalBuyPrice:N0}</div><div class=\"sub\">在用:{inUse} / 闲置:{idle} / 报废:{retired}</div></div>");
            sb.AppendLine($"      <div class=\"kpi-card green\"><div class=\"label\">当前账面净值</div><div class=\"value\">¥{totalNetValue:N0}</div><div class=\"sub\">已累计折旧 ¥{totalDepreciation:N0}</div></div>");
            sb.AppendLine($"      <div class=\"kpi-card amber\"><div class=\"label\">闲置资产占压资金</div><div class=\"value\">¥{idleBuyPrice:N0}</div><div class=\"sub\">闲置备用共 {idle} 件 (净值 ¥{idleNetValue:N0})</div></div>");
            sb.AppendLine($"      <div class=\"kpi-card red\"><div class=\"label\">Win11 合规率</div><div class=\"value\">{win11Rate:F1}%</div><div class=\"sub\">Win11:{win11Count} / 待升级:{win10Upgrade+win10Incompatible} / 停更:{legacyOs}</div></div>");
            sb.AppendLine("    </div>");

            // Section 1
            sb.AppendLine("    <h2>一、操作系统生命周期与升级评估</h2>");
            sb.AppendLine("    <p style=\"font-size:13px; color:#475569;\">微软已正式终止对 Windows 10 的官方技术支持。若终端继续运行停更系统，将无法接收安全补丁，存在重大安全隐患。下表为全网终端迁移评估结果：</p>");
            sb.AppendLine("    <table>");
            sb.AppendLine("      <thead><tr><th>评估分类</th><th>设备台数</th><th>占比</th><th>处理建议</th></tr></thead>");
            sb.AppendLine("      <tbody>");
            sb.AppendLine($"        <tr><td><span class=\"badge badge-green\">Windows 11 已合规</span></td><td>{win11Count} 台</td><td>{(pcTotal > 0 ? (double)win11Count / pcTotal * 100 : 0):F1}%</td><td>系统在正常支持周期内，运行稳态</td></tr>");
            sb.AppendLine($"        <tr><td><span class=\"badge badge-yellow\">Win10 (满足要求，可就地升级)</span></td><td>{win10Upgrade} 台</td><td>{(pcTotal > 0 ? (double)win10Upgrade / pcTotal * 100 : 0):F1}%</td><td>硬件达标，建议通过域控/内网批量推送升级包，零硬件成本</td></tr>");
            sb.AppendLine($"        <tr><td><span class=\"badge badge-red\">Win10 (硬件不满足，需置换)</span></td><td>{win10Incompatible} 台</td><td>{(pcTotal > 0 ? (double)win10Incompatible / pcTotal * 100 : 0):F1}%</td><td>处理器或内存低于要求，建议列入下一年度换新预算置换</td></tr>");
            sb.AppendLine($"        <tr><td><span class=\"badge badge-red\">旧版系统 (Win7/XP 已停更超期)</span></td><td>{legacyOs} 台</td><td>{(pcTotal > 0 ? (double)legacyOs / pcTotal * 100 : 0):F1}%</td><td>停更超期高危系统，建议优先淘汰置换</td></tr>");
            sb.AppendLine("      </tbody>");
            sb.AppendLine("    </table>");
            sb.AppendLine($"    <p style=\"font-size:12px; color:#64748b;\">★ 测算需预算换新总量：<strong>{win10Incompatible + legacyOs} 台</strong>，按常规商务办公机 ¥4,500/台 测算，建议安排置换预算约为：<strong style=\"color:#dc2626;\">¥{estUpgradeBudget:N0} 元</strong>。</p>");

            // Section 2
            sb.AppendLine("    <h2>二、设备役龄梯队分布</h2>");
            sb.AppendLine("    <table>");
            sb.AppendLine("      <thead><tr><th>服役梯队</th><th>定义标准</th><th>设备数量</th><th>状态评估</th></tr></thead>");
            sb.AppendLine("      <tbody>");
            sb.AppendLine($"        <tr><td>黄金服役期</td><td>&lt; 3 年新机</td><td>{ageNew} 台</td><td>稳态运行期，在保修期内</td></tr>");
            sb.AppendLine($"        <tr><td>关注期</td><td>3 ~ 5 年成熟机</td><td>{ageMedium} 台</td><td>逐渐接近折旧年限，需关注硬件故障率</td></tr>");
            sb.AppendLine($"        <tr><td>超期服役</td><td>&ge; 5 年老旧机</td><td>{ageOld} 台</td><td>已完全折旧，性能瓶颈与卡顿明显，建议列入淘汰备选</td></tr>");
            sb.AppendLine($"        <tr><td>未登记购买日期</td><td>未建档购买时间</td><td>{ageUnknown} 台</td><td>需完善采购入库信息</td></tr>");
            sb.AppendLine("      </tbody>");
            sb.AppendLine("    </table>");

            // Section 3
            sb.AppendLine("    <h2>三、部门资产与资金占用排行榜 (Top 5)</h2>");
            sb.AppendLine("    <table>");
            sb.AppendLine("      <thead><tr><th>部门名称</th><th>资产数量</th><th>采购原值</th><th>当前净值</th></tr></thead>");
            sb.AppendLine("      <tbody>");
            foreach (var d in deptGroups)
            {
                sb.AppendLine($"        <tr><td><strong>{System.Net.WebUtility.HtmlEncode(d.Dept)}</strong></td><td>{d.Count} 件</td><td>¥{d.TotalValue:N0}</td><td>¥{d.NetValue:N0}</td></tr>");
            }
            sb.AppendLine("      </tbody>");
            sb.AppendLine("    </table>");

            // Section 4: 建议
            sb.AppendLine("    <div class=\"advice-box\">");
            sb.AppendLine("      <strong style=\"color:#1e40af;\">💡 经营与运维优化建议：</strong><br>");
            sb.AppendLine($"      1. <strong>盘活闲置设备</strong>：当前库房闲置备用设备共有 <strong>{idle} 件</strong>（累计原值 <strong>¥{idleBuyPrice:N0}</strong>），建议在新员工入职或部门提出配置申请时，优先执行【闲置调拨】，杜绝盲目重复采购。<br>");
            sb.AppendLine($"      2. <strong>系统安全合规推进</strong>：Win 11 合规率当前为 <strong>{win11Rate:F1}%</strong>，其中有 <strong>{win10Upgrade} 台</strong> 硬件完全达标，建议优先在非核心生产时段推送升级；对剩余 <strong>{win10Incompatible + legacyOs} 台</strong> 无法升级的老旧设备，制定分季度淘汰换新预算计划。<br>");
            sb.AppendLine("      3. <strong>超期老龄设备淘汰</strong>：超过 5 年服役的设备已全部折旧完毕，建议结合员工日常工单故障率，逐步置换并下线。");
            sb.AppendLine("    </div>");

            sb.AppendLine("  </div>");
            sb.AppendLine("</body>");
            sb.AppendLine("</html>");

            string tempDir = Path.Combine(Path.GetTempPath(), "ITAssetManager_Reports");
            Directory.CreateDirectory(tempDir);
            string filePath = Path.Combine(tempDir, $"IT资产综合分析月报_{now:yyyyMMdd_HHmmss}.html");
            await File.WriteAllTextAsync(filePath, sb.ToString(), Encoding.UTF8);

            return filePath;
        }
    }
}
