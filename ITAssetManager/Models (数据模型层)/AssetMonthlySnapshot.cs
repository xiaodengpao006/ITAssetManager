using System;
using System.ComponentModel;

namespace ITAssetManager
{
    /// <summary>
    /// 资产月度历史快照与趋势归档实体 (POCO)
    /// </summary>
    public class AssetMonthlySnapshot
    {
        [DisplayName("快照ID")]
        public int SnapshotId { get; set; }

        [DisplayName("快照月份")]
        public string SnapshotMonth { get; set; } = string.Empty; // '2026-11'

        [DisplayName("资产总台数")]
        public int TotalCount { get; set; }

        [DisplayName("在用台数")]
        public int InUseCount { get; set; }

        [DisplayName("闲置备用")]
        public int IdleCount { get; set; }

        [DisplayName("报废归档")]
        public int RetiredCount { get; set; }

        [DisplayName("采购总原值")]
        public decimal TotalBuyPrice { get; set; }

        [DisplayName("当前账面净值")]
        public decimal TotalNetValue { get; set; }

        [DisplayName("Win11 台数")]
        public int Win11Count { get; set; }

        [DisplayName("Win10 台数")]
        public int Win10Count { get; set; }

        [DisplayName("停更旧系统")]
        public int LegacyOsCount { get; set; }

        [DisplayName("封账时间")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [DisplayName("经办人")]
        public string Operator { get; set; } = string.Empty;

        // UI 辅助属性
        [Browsable(false)]
        public double Win11Rate => TotalCount > 0 ? Math.Round((double)Win11Count / TotalCount * 100, 1) : 0;

        [Browsable(false)]
        public string Win11RateDisplay => $"{Win11Rate:F1}%";

        [Browsable(false)]
        public string TotalBuyPriceDisplay => $"¥{TotalBuyPrice:N0}";

        [Browsable(false)]
        public string TotalNetValueDisplay => $"¥{TotalNetValue:N0}";

        [Browsable(false)]
        public decimal TotalDepreciation => TotalBuyPrice - TotalNetValue;

        [Browsable(false)]
        public string TotalDepreciationDisplay => $"¥{TotalDepreciation:N0}";
    }
}
