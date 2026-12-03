using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace ITAssetManager
{
    /// <summary>
    /// 资产状态自动化跃迁触发源常量
    /// </summary>
    public static class StatusTransitionTrigger
    {
        public const string ZeroTouchActivation = "通电自愈激活";
        public const string ZombieDetected = "办公网失联预警";
        public const string ProductionOfflineInUse = "生产网离线在用";
        public const string PhysicalScanVerified = "实物盘点在用";
        public const string MultiDeviceRetention = "一人多机留置";
        public const string OverdueLoan = "借用超期催还";
        public const string RepairStarted = "故障报修送修";
        public const string RepairCompleted = "维修办结闭环";
        public const string OffboardingReturn = "离职交接退库";
        public const string RogueRetiredAlert = "报废非法连网拦截";
        public const string OfflineDetected = "连续离线失联预警";
        public const string HardwareDrift = "硬件私拆漂移预警";
        public const string RecommendationApproved = "管理审核生效";
        public const string ManualOverride = "人工调整";
    }

    /// <summary>
    /// 全球IT经理级状态自动化引擎策略配置实体
    /// </summary>
    public class AssetStatusPolicy
    {
        /// <summary>办公网在线设备连续无心跳判定为僵尸/闲置天数阈值（默认 90 天）</summary>
        public int ZombieDaysThreshold { get; set; } = 90;

        /// <summary>借出设备超出预计归还日的宽限预警天数（默认 7 天）</summary>
        public int OverdueLoanGraceDays { get; set; } = 7;

        /// <summary>是否开启闲置/备用机联网【通电自愈激活为在用】</summary>
        public bool EnableZeroTouchActivation { get; set; } = true;

        /// <summary>通电自愈激活时，是否自动将检测到的活动域账号设置为使用人</summary>
        public bool AutoAssignLoggedInUser { get; set; } = true;

        /// <summary>是否开启失联超期设备生成【智能建议审核池】（中风险缓冲）</summary>
        public bool EnableZombieSuggestion { get; set; } = true;

        /// <summary>是否开启服务台工单办结时自动将【维修中】资产恢复为备用/在用</summary>
        public bool EnableRepairClosureSync { get; set; } = true;

        /// <summary>是否开启已报废资产非法复活连网最高级安全拦截与警报（单向锁定不可逆）</summary>
        public bool EnableRogueRetiredAlert { get; set; } = true;

        /// <summary>生产隔离网现场实物核验周期（默认 180 天，此周期内具有盘点或隔离确权免测心跳）</summary>
        public int ProdAuditCycleDays { get; set; } = 180;

        /// <summary>一人多机换机留置检测阈值（默认 60 天无活动且同人有其它在用机时标记留置）</summary>
        public int MultiDeviceRetentionDays { get; set; } = 60;

        /// <summary>是否开启一人多机留置风险智能识别</summary>
        public bool EnableMultiDeviceAudit { get; set; } = true;

        /// <summary>是否开启实物盘点数据与状态机自愈联动（现场扫码即刷新在用凭据）</summary>
        public bool EnableInventoryTelemetrySync { get; set; } = true;
    }

    /// <summary>
    /// 状态自动化智能建议池明细项 (用于 Level 2 中风险待办审核)
    /// </summary>
    public class StatusRecommendationItem : INotifyPropertyChanged
    {
        private bool _isSelected = true;

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string propName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));

        public int RecommendationId { get; set; }
        public string SwNo { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string DeviceType { get; set; } = string.Empty;
        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string CurrentStatus { get; set; } = string.Empty;
        public string RecommendedStatus { get; set; } = string.Empty;
        public string TriggerType { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string RiskLevel { get; set; } = "中风险";
        public int Confidence { get; set; } = 90;
        public int DaysInactive { get; set; }
        public string Department { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;
        public DateTime? LastSeenDate { get; set; }

        // —— 证据链：让审核人“一眼看懂为什么给出该建议”，同时用于审计追溯 ——
        /// <summary>判定依据的数据口径，如 COALESCE(Agent心跳/网络心跳/盘点)</summary>
        public string EvidenceSource { get; set; } = string.Empty;
        /// <summary>连续离线次数 / 最近扫描次数等量化证据</summary>
        public int EvidenceCount { get; set; }
        /// <summary>最近现场盘点日期（若有）</summary>
        public DateTime? LastInventoryDate { get; set; }
        /// <summary>关联派单工单 ID（派单后回写，用于工单结果自动决断）</summary>
        public int? LinkedTicketId { get; set; }

        public string ReviewStatus { get; set; } = "待审核"; // 待审核 / 已批准 / 已驳回
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? ProcessedAt { get; set; }
        public string ProcessedBy { get; set; } = string.Empty;

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged(nameof(IsSelected));
                }
            }
        }
    }

    /// <summary>
    /// 资产全生命周期状态变更审计流水实体 (用于合规与SOX追踪)
    /// </summary>
    public class StatusAuditLogItem
    {
        public int LogId { get; set; }
        public string SwNo { get; set; } = string.Empty;
        public string OldStatus { get; set; } = string.Empty;
        public string NewStatus { get; set; } = string.Empty;
        public string TriggerType { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public int Confidence { get; set; } = 100;
        public string Operator { get; set; } = "系统状态引擎";
        public string Details { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// 状态治理中心全局 KPI 仪表盘指标
    /// </summary>
    public class StatusGovernanceKpi
    {
        public int TotalAssets { get; set; }
        public int InUseCount { get; set; }
        public int InStockCount { get; set; }
        public int SpareCount { get; set; }
        public int InRepairCount { get; set; }
        public int BorrowedCount { get; set; }
        public int RetiredCount { get; set; }
        public int TodayAutoTransitions { get; set; }
        public int PendingZombieRecommendations { get; set; }
        public int RogueRetiredAlerts { get; set; }
    }

    /// <summary>
    /// 全网状态自动化全量体检仿真/执行汇总结果
    /// </summary>
    public class StatusEvaluationSummary
    {
        public int EvaluatedTotal { get; set; }
        public int AutoActivatedCount { get; set; }
        public int ZombieRecommendationsCount { get; set; }
        public int OverdueLoanRecommendationsCount { get; set; }
        public int SuspectedOffboardingCount { get; set; }
        /// <summary>是否为试运行（DryRun）：只统计影响面，不真正写入建议池</summary>
        public bool IsDryRun { get; set; }
        public int RepairClosedCount { get; set; }
        public int RogueAlertCount { get; set; }
        public TimeSpan ExecutionTime { get; set; }
        public string Message { get; set; } = string.Empty;
        public List<StatusRecommendationItem> GeneratedRecommendations { get; set; } = new();
    }
}
