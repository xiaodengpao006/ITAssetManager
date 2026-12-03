using System;
using System.ComponentModel;

namespace ITAssetManager
{
    /// <summary>
    /// IT 耗材与周边配件实体类 (POCO)
    /// </summary>
    public class Consumable
    {
        [DisplayName("耗材ID")]
        public int ConsumableId { get; set; }

        [DisplayName("分类")]
        public string Category { get; set; } = "打印耗材"; // 打印耗材 / 线缆转接 / 键鼠外设 / 办公备件 / 存储介质

        [DisplayName("耗材名称")]
        public string Name { get; set; } = string.Empty;

        [DisplayName("规格型号")]
        public string Model { get; set; } = string.Empty;

        [DisplayName("单位")]
        public string Unit { get; set; } = "个"; // 支 / 盒 / 个 / 条 / 包

        [DisplayName("当前库存")]
        public int CurrentStock { get; set; }

        [DisplayName("安全库存")]
        public int SafeStock { get; set; } = 5;

        [DisplayName("存放位置")]
        public string Location { get; set; } = string.Empty;

        [DisplayName("参考单价")]
        public decimal? UnitPrice { get; set; }

        [DisplayName("供货商")]
        public string Supplier { get; set; } = string.Empty;

        [DisplayName("备注")]
        public string Remark { get; set; } = string.Empty;

        [DisplayName("创建时间")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [DisplayName("最后更新")]
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        // UI 兼容别名
        [Browsable(false)]
        public int Quantity { get => CurrentStock; set => CurrentStock = value; }

        [Browsable(false)]
        public int SafeQuantity { get => SafeStock; set => SafeStock = value; }

        [Browsable(false)]
        public decimal TotalValue => (UnitPrice ?? 0m) * CurrentStock;

        [Browsable(false)]
        public string StockStatus => CurrentStock <= 0 ? "已缺货" : (IsLowStock ? "库存不足" : "正常");

        // UI 辅助属性
        [Browsable(false)]
        public bool IsLowStock => CurrentStock <= SafeStock;

        [Browsable(false)]
        public string StockStatusText => CurrentStock <= 0 ? "已缺货" : (CurrentStock <= SafeStock ? "低库存预警" : "充足");

        [Browsable(false)]
        public string StockStatusBg => CurrentStock <= 0 ? "#20EF4444" : (CurrentStock <= SafeStock ? "#20F59E0B" : "#2010B981");

        [Browsable(false)]
        public string StockStatusFg => CurrentStock <= 0 ? "#EF4444" : (CurrentStock <= SafeStock ? "#F59E0B" : "#10B981");

        [Browsable(false)]
        public string UnitPriceDisplay => UnitPrice.HasValue && UnitPrice.Value > 0 ? $"¥{UnitPrice.Value:N2}" : "-";
    }
}
