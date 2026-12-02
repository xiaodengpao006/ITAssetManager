using System;
using System.Collections.Generic;
using System.Linq;

namespace ITAssetManager
{
    /// <summary>
    /// 采集结果统计（纯逻辑，可单元测试）：从本次采集的内存结果中按
    /// 硬盘类型 / 显示器品牌 / 设备类型 / 操作系统家族 / 电池健康 分组计数，
    /// 供 WinForms / WPF 的统计图表共用，保证两版口径一致。
    /// </summary>
    public static class DiscoveryStats
    {
        /// <summary>统计分组条目：名称 + 数量（按数量降序、名称升序排序）</summary>
        public class Entry
        {
            public string Label { get; set; } = string.Empty;
            public int Count { get; set; }
        }

        public static List<Entry> ByDiskType(IEnumerable<MachineDiscoveryResult>? results)
        {
            // 一台机器可能多块盘（"SATA SSD; NVMe"），按类型拆分统计
            return CountBy(results, r => SplitValues(r.DiskInterfaceType));
        }

        public static List<Entry> ByMonitorBrand(IEnumerable<MachineDiscoveryResult>? results)
        {
            // 显示器品牌 = 型号第一个词（"DELL U2419H" → "DELL"）；无型号项忽略
            return CountBy(results, r =>
                SplitValues(r.Monitor)
                    .Select(m => m.Split(new[] { ' ', '　' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault())
                    .Where(b => !string.IsNullOrWhiteSpace(b))
                    .Select(b => b!));
        }

        public static List<Entry> ByDeviceType(IEnumerable<MachineDiscoveryResult>? results)
        {
            return CountBy(results, r => SplitValues(r.DeviceType));
        }

        public static List<Entry> ByOsFamily(IEnumerable<MachineDiscoveryResult>? results)
        {
            return CountBy(results, r => new[] { OsFamily(r.OS) });
        }

        public static List<Entry> ByBatteryHealth(IEnumerable<MachineDiscoveryResult>? results)
        {
            return CountBy(results, r => new[] { BatteryBucket(r.BatteryHealth) });
        }

        /// <summary>
        /// 失败原因分布：按 RPC不可达/离线/权限不足/超时/其他 五类统计失败主机数量。
        /// 只统计失败结果；成功主机不参与。零数量类别不输出。
        /// </summary>
        public static List<Entry> ByFailureCategory(IEnumerable<MachineDiscoveryResult>? results)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            if (results != null)
            {
                foreach (MachineDiscoveryResult r in results)
                {
                    if (r.Success) continue;
                    string category = AssetDiscoveryService.ClassifyFailure(r.ErrorMessage);
                    counts[category] = counts.TryGetValue(category, out int c) ? c + 1 : 1;
                }
            }

            return counts
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new Entry { Label = kv.Key, Count = kv.Value })
                .ToList();
        }

        /// <summary>操作系统家族归类：Windows 11 / Windows 10 / Windows Server / 其他</summary>
        public static string OsFamily(string? os)
        {
            string s = os ?? string.Empty;
            if (s.Contains("Windows 11", StringComparison.OrdinalIgnoreCase)) return "Windows 11";
            if (s.Contains("Windows 10", StringComparison.OrdinalIgnoreCase)) return "Windows 10";
            if (s.Contains("Windows 7", StringComparison.OrdinalIgnoreCase)) return "Windows 7";
            if (s.Contains("Server", StringComparison.OrdinalIgnoreCase)) return "Windows Server";
            if (s.Contains("Windows", StringComparison.OrdinalIgnoreCase)) return "其他 Windows";
            return string.IsNullOrWhiteSpace(s) ? "未知" : "其他系统";
        }

        /// <summary>电池健康分段：≥90 良好 / 80-89 一般 / &lt;80 建议更换 / 无电池或信息不全</summary>
        public static string BatteryBucket(string? battery)
        {
            if (string.IsNullOrWhiteSpace(battery)) return "无电池/未知";

            int idx = battery.IndexOf("健康度", StringComparison.Ordinal);
            if (idx >= 0)
            {
                string rest = battery.Substring(idx + 3).TrimStart();
                string numStr = new string(rest.TakeWhile(char.IsDigit).ToArray());
                if (int.TryParse(numStr, out int health))
                {
                    if (health >= 90) return "健康度≥90%（良好）";
                    if (health >= 80) return "健康度80-89%（一般）";
                    return "健康度<80%（建议更换）";
                }
            }
            return "有电池（信息不全）";
        }

        // ───────────────────────── 内部辅助 ─────────────────────────

        /// <summary>分号分隔的值拆分为条目（"A; B" → ["A","B"]），空值忽略</summary>
        private static IEnumerable<string> SplitValues(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) yield break;
            foreach (string part in value.Split(new[] { ';', '；' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = part.Trim();
                if (t.Length > 0) yield return t;
            }
        }

        private static List<Entry> CountBy(
            IEnumerable<MachineDiscoveryResult>? results,
            Func<MachineDiscoveryResult, IEnumerable<string>> extractor)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (results != null)
            {
                foreach (MachineDiscoveryResult r in results)
                {
                    if (!r.Success) continue; // 只统计采集成功的主机
                    foreach (string value in extractor(r))
                    {
                        string label = value.Trim();
                        if (label.Length == 0) continue;
                        counts[label] = counts.TryGetValue(label, out int c) ? c + 1 : 1;
                    }
                }
            }

            return counts
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new Entry { Label = kv.Key, Count = kv.Value })
                .ToList();
        }
    }
}
