using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ITAssetManager
{
    /// <summary>
    /// 盘点扫码解析候选项（支持按资产编号或原厂序列号精准命中）
    /// </summary>
    public sealed record InventoryLookupCandidate(string SwNo, string? HostSn);

    /// <summary>
    /// 盘点任务核心 KPI 度量（统一应盘 / 已盘 / 盘盈 / 待盘 / 异常口径，确保完成率严格位于 [0, 100%]）
    /// </summary>
    public sealed record InventoryKpiSummary(
        int PlannedTotal,
        int Inventoried,
        int Surplus,
        int Pending,
        int Missing,
        double CompletionRate,
        int CompletionPercent)
    {
        public int TotalRecords => PlannedTotal + Surplus;
    }

    /// <summary>
    /// 盘点扫码输入智能解析、状态归一化与安全文件段处理引擎（纯逻辑无副作用，便于全量单测覆盖）
    /// </summary>
    public static class InventoryScanParser
    {
        private static readonly Regex MobileAssetUrlRegex = new(
            @"(?:/m/asset/|/mobile/inventory\?[^#\s]*\bswNo=)([A-Za-z0-9_\-\.%]+)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex CardLabelRegex = new(
            @"资产编号[：:]\s*([A-Za-z0-9_\-\.]+)",
            RegexOptions.Compiled);

        private static readonly HashSet<char> InvalidFileChars =
            new(Path.GetInvalidFileNameChars().Concat(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }));

        /// <summary>
        /// 归一化盘点状态文本（空值统一归为「待盘点」）
        /// </summary>
        public static string NormalizeScanStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status)) return "待盘点";
            return status.Trim();
        }

        /// <summary>
        /// 判断该状态是否属于已核验（含计划内已盘点与盘盈）
        /// </summary>
        public static bool IsVerifiedStatus(string? status)
        {
            string s = NormalizeScanStatus(status);
            return s == "已盘点" || s == "盘盈";
        }

        /// <summary>
        /// 判断该状态是否属于盘亏/异常
        /// </summary>
        public static bool IsMissingStatus(string? status)
        {
            string s = NormalizeScanStatus(status);
            return s == "疑丢失" || s == "异常";
        }

        /// <summary>
        /// 判断该状态是否属于待盘点
        /// </summary>
        public static bool IsPendingStatus(string? status)
        {
            string s = NormalizeScanStatus(status);
            return !IsVerifiedStatus(s) && !IsMissingStatus(s);
        }

        /// <summary>
        /// 智能穿透解析扫码输入内容：
        /// 1. 移动端二维码 URL（/m/asset/{SwNo} 或 /mobile/inventory?swNo={SwNo}）
        /// 2. 离线中文名片卡文本（资产编号：{SwNo}）
        /// 3. 当前任务清单中的精确资产编号（忽略大小写，返回规范大小写）
        /// 4. 当前任务清单中的原厂序列号（Host_SN）反查（绝不误匹配设备型号 Model）
        /// 5. 兜底返回清理控制字符后的纯编号文本
        /// </summary>
        public static string ResolveSwNo(string? rawScan, IEnumerable<InventoryLookupCandidate>? candidates = null)
        {
            if (string.IsNullOrWhiteSpace(rawScan)) return string.Empty;

            // 去除扫码枪可能注入的不可见控制字符（保留换行供名片正则匹配）
            string sanitized = new string(rawScan.Where(c => !char.IsControl(c) || c == '\r' || c == '\n').ToArray()).Trim();
            if (string.IsNullOrEmpty(sanitized)) return string.Empty;

            // 1. 匹配 URL 路由
            var mUrl = MobileAssetUrlRegex.Match(sanitized);
            if (mUrl.Success)
            {
                string decoded = Uri.UnescapeDataString(mUrl.Groups[1].Value).Trim();
                if (!string.IsNullOrEmpty(decoded))
                    return MatchCanonicalSwNo(decoded, candidates);
            }

            // 2. 匹配离线名片卡「资产编号：XXX」
            var mLabel = CardLabelRegex.Match(sanitized);
            if (mLabel.Success)
            {
                string extracted = mLabel.Groups[1].Value.Trim();
                if (!string.IsNullOrEmpty(extracted))
                    return MatchCanonicalSwNo(extracted, candidates);
            }

            // 多行文本未命中上述规则时仅取首行非空 token
            string singleLine = sanitized.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault()?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(singleLine)) return string.Empty;

            return MatchCanonicalSwNo(singleLine, candidates);
        }

        private static string MatchCanonicalSwNo(string token, IEnumerable<InventoryLookupCandidate>? candidates)
        {
            if (candidates == null) return token;

            var list = candidates as IList<InventoryLookupCandidate> ?? candidates.ToList();

            // 3. 优先按 SW_No 精确匹配（返回账面规范大小写）
            var bySwNo = list.FirstOrDefault(c =>
                !string.IsNullOrWhiteSpace(c.SwNo) &&
                string.Equals(c.SwNo.Trim(), token, StringComparison.OrdinalIgnoreCase));
            if (bySwNo != null) return bySwNo.SwNo.Trim();

            // 4. 其次按原厂序列号 Host_SN 精确匹配（跳过短于 4 位或占位文本的序列号，防误命中）
            if (token.Length >= 4)
            {
                var bySn = list.FirstOrDefault(c =>
                    !string.IsNullOrWhiteSpace(c.HostSn) &&
                    !string.Equals(c.HostSn.Trim(), "未填写", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(c.HostSn.Trim(), "N/A", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(c.HostSn.Trim(), token, StringComparison.OrdinalIgnoreCase));
                if (bySn != null && !string.IsNullOrWhiteSpace(bySn.SwNo))
                    return bySn.SwNo.Trim();
            }

            return token;
        }

        /// <summary>
        /// 统一口径计算盘点 KPI：
        /// - 应盘数（PlannedTotal）仅统计计划内资产（剔除盘盈记录），避免盘盈虚增分母或导致完成率超过 100%；
        /// - 已盘数（Inventoried）为计划内已盘点；盘盈（Surplus）独立计数；
        /// - 异常（Missing）含「疑丢失」「异常」；待盘（Pending）覆盖其余全部待核验条目（与待盘筛选页 100% 对齐）。
        /// </summary>
        public static InventoryKpiSummary ComputeKpi(IEnumerable<string?>? statuses)
        {
            if (statuses == null)
                return new InventoryKpiSummary(0, 0, 0, 0, 0, 0.0, 0);

            int inventoried = 0;
            int surplus = 0;
            int missing = 0;
            int pending = 0;

            foreach (var raw in statuses)
            {
                string s = NormalizeScanStatus(raw);
                if (s == "盘盈") surplus++;
                else if (s == "已盘点") inventoried++;
                else if (IsMissingStatus(s)) missing++;
                else pending++;
            }

            int plannedTotal = inventoried + missing + pending;
            double rate = plannedTotal > 0 ? Math.Clamp((double)inventoried / plannedTotal, 0.0, 1.0) : 0.0;
            int pct = (int)Math.Round(rate * 100.0);

            return new InventoryKpiSummary(plannedTotal, inventoried, surplus, pending, missing, rate, pct);
        }

        /// <summary>
        /// 清理文件名片段中的路径穿越与非法字符
        /// </summary>
        public static string SanitizeFileSegment(string? raw, string fallback = "ALL")
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            string stripped = raw.Replace("..", "_").Trim();
            var chars = stripped.Select(c => InvalidFileChars.Contains(c) || char.IsWhiteSpace(c) ? '_' : c).ToArray();
            string cleaned = new string(chars).Trim('_', '.');
            return string.IsNullOrEmpty(cleaned) ? fallback : cleaned;
        }
    }
}
