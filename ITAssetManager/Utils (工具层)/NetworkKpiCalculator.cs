using System;

namespace ITAssetManager
{
    /// <summary>
    /// 网络设备 KPI 纯逻辑计算（在线率格式化 / 未知数推导），供 UI 与单元测试共用，不依赖数据库。
    ///
    /// 【空集语义契约】本类所有入参都是聚合后的非负整数，不会出现 NULL：
    /// 数据源 AssetRepository.GetNetworkDeviceKpiAsync 的 SQL 已用 ISNULL(SUM(...), 0) 兜底——
    /// 库里没有网络设备（WHERE 匹配 0 行）时，SQL Server 的 SUM 返回 NULL 而非 0（COUNT 才恒为 0），
    /// 不 ISNULL 会导致 UI 侧 Convert.ToInt32(row["Online"]) 抛
    /// “Object cannot be cast from DBNull to other types.”（历史线上事故，勿回退）。
    /// 修改该 SQL 或新增 KPI 聚合时，必须保持 ISNULL/COALESCE 兜底，并同步本类与 NetworkKpiTests。
    /// </summary>
    public static class NetworkKpiCalculator
    {
        /// <summary>
        /// 在线率 = 在线 / 总数，格式 “90.5%”（保留 1 位小数）。
        /// 总数 ≤ 0 时返回占位符 “—”（还没有设备时不显示误导性的 0%）。
        /// </summary>
        public static string FormatOnlineRate(int online, int total)
        {
            if (total <= 0) return "—";
            return (online * 100.0 / total).ToString("0.0") + "%";
        }

        /// <summary>
        /// 未知数 = 总数 − 已分类数（在线/离线/异常/维护中）。
        /// “未知”包含从未检测（Net_Status 为 NULL）的设备；结果不会小于 0。
        /// </summary>
        public static int UnknownCount(int total, int online, int offline, int abnormal, int maintenance)
            => Math.Max(0, total - online - offline - abnormal - maintenance);
    }
}
