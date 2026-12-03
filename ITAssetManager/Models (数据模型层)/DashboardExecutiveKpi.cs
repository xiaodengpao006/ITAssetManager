using System;
using System.Collections.Generic;

namespace ITAssetManager
{
    /// <summary>
    /// 大盘核心象限度量与决策指标模型 (Executive Cockpit Metrics)
    /// </summary>
    public class DashboardExecutiveKpi
    {
        // ------------------ 象限 0：基础盘点与在用态势 ------------------
        public int TotalCount { get; set; }
        public int InUseCount { get; set; }
        public int InStockCount { get; set; }
        public int SpareCount { get; set; }
        public int InStockSpareCount => InStockCount + SpareCount;
        public int InRepairCount { get; set; }
        public int BorrowedCount { get; set; }
        public int RetiredCount { get; set; }

        public double InUseRate => TotalCount > 0 ? Math.Round((double)InUseCount / TotalCount * 100, 1) : 0;
        public double IdleRate => TotalCount > 0 ? Math.Round((double)InStockSpareCount / TotalCount * 100, 1) : 0;

        // ------------------ 象限 1：资本与闲置占用 (Financial & Capital) ------------------
        public decimal TotalBuyPrice { get; set; }
        public decimal TotalNetBookValue { get; set; }
        public decimal IdleCapitalTrap { get; set; }
        public double DepreciationProgress => TotalBuyPrice > 0
            ? Math.Clamp(Math.Round((double)((TotalBuyPrice - TotalNetBookValue) / TotalBuyPrice * 100m), 1), 0.0, 100.0)
            : 0.0;

        public string TotalBuyPriceDisplay => $"¥{TotalBuyPrice:N0}";
        public string TotalNetBookValueDisplay => $"¥{TotalNetBookValue:N0}";
        public string IdleCapitalTrapDisplay => $"¥{IdleCapitalTrap:N0}";

        // ------------------ 象限 2：设备役龄与汰换梯队 (Fleet Age & Echelon) ------------------
        public double AvgFleetAgeYears { get; set; }
        public int OverdueFleetCount { get; set; }
        public double OverdueFleetRate => TotalCount > 0 ? Math.Round((double)OverdueFleetCount / TotalCount * 100, 1) : 0;
        public int WarrantyExpiringCount { get; set; }
        public int Win11ReadyCount { get; set; }
        public int Win11NeedUpgradeCount { get; set; }

        // ------------------ 象限 3：ITSM 工单与运维效能 (ITSM & Service Efficiency) ------------------
        public int TotalTickets { get; set; }
        public int PendingTickets { get; set; }
        public int ResolvedTickets { get; set; }
        public double TicketResolutionRate => TotalTickets > 0 ? Math.Round((double)ResolvedTickets / TotalTickets * 100, 1) : 100.0;

        // ------------------ 象限 4：探针存活与合规态势 (Agent & Compliance Posture) ------------------
        public int ActiveProbeCount { get; set; }
        public int DriftSuspiciousCount { get; set; }
        public int ZombieCount { get; set; }
        public int NoOwnerCount { get; set; }

        // ------------------ 顶层：AI 运营健康度与综述 ------------------
        public int HealthScore { get; set; } = 100;
        public string HealthRating { get; set; } = "卓越健康 (EXCELLENT)";
        public string HealthColor { get; set; } = "#10B981";
        public string AiSummary { get; set; } = string.Empty;
        public List<string> TacticalRecommendations { get; set; } = new();
    }
}
