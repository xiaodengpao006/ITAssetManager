using System;
using System.ComponentModel;

namespace ITAssetManager
{
    /// <summary>
    /// IT 耗材出入库流水日志实体类 (POCO)
    /// </summary>
    public class ConsumableLog
    {
        [DisplayName("流水ID")]
        public int LogId { get; set; }

        [DisplayName("耗材ID")]
        public int ConsumableId { get; set; }

        [DisplayName("耗材名称")]
        public string ConsumableName { get; set; } = string.Empty;

        [DisplayName("规格型号")]
        public string ConsumableModel { get; set; } = string.Empty;

        [DisplayName("操作类型")]
        public string ActionType { get; set; } = "领用出库"; // 入库 / 领用出库 / 损耗报废 / 盘点调整

        [DisplayName("变动数量")]
        public int Quantity { get; set; }

        [DisplayName("变动后结余")]
        public int BalanceAfter { get; set; }

        [DisplayName("领用人/经办人")]
        public string RecipientName { get; set; } = string.Empty;

        [DisplayName("领用部门")]
        public string Department { get; set; } = string.Empty;

        [DisplayName("关联资产编号")]
        public string RelatedSwNo { get; set; } = string.Empty;

        [DisplayName("操作人")]
        public string Operator { get; set; } = string.Empty;

        [DisplayName("流水时间")]
        public DateTime LogTime { get; set; } = DateTime.Now;

        [DisplayName("备注")]
        public string Remark { get; set; } = string.Empty;

        // UI 兼容别名
        [Browsable(false)]
        public DateTime OperatedAt => LogTime;

        [Browsable(false)]
        public string OperationType => ActionType;

        [Browsable(false)]
        public int Balance => BalanceAfter;

        [Browsable(false)]
        public string Recipient => RecipientName;

        [Browsable(false)]
        public string ActionBadgeBg => ActionType switch
        {
            "入库" => "#2010B981",
            "领用出库" => "#202563EB",
            "损耗报废" => "#20EF4444",
            "盘点调整" => "#208B5CF6",
            _ => "#2064748B"
        };

        [Browsable(false)]
        public string ActionBadgeFg => ActionType switch
        {
            "入库" => "#10B981",
            "领用出库" => "#2563EB",
            "损耗报废" => "#EF4444",
            "盘点调整" => "#8B5CF6",
            _ => "#64748B"
        };
    }
}
