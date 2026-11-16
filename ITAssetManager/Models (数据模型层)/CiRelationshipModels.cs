using System;
using System.Collections.Generic;

namespace ITAssetManager
{
    /// <summary>
    /// CMDB 配置项关联模型 (Configuration Item Relationship)
    /// 用于构建企业级资产拓扑图谱，打破平铺清单的局限性
    /// </summary>
    public class CiRelationship
    {
        public int RelationId { get; set; }
        public string SourceSwNo { get; set; } = string.Empty;
        public string TargetSwNo { get; set; } = string.Empty;
        public string RelationType { get; set; } = "RunsOn"; // RunsOn / ConnectedTo / DependsOn / Powers / BacksUp
        public string Description { get; set; } = string.Empty;
        public int ImpactWeight { get; set; } = 5; // 1~10 故障影响权重
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public string CreatedBy { get; set; } = "Admin";

        // 界面展示辅助属性
        public string SourceName { get; set; } = string.Empty;
        public string TargetName { get; set; } = string.Empty;
        public string SourceType { get; set; } = string.Empty;
        public string TargetType { get; set; } = string.Empty;
        public string SourceDept { get; set; } = string.Empty;
        public string TargetDept { get; set; } = string.Empty;
        public string SourceOwner { get; set; } = string.Empty;
        public string TargetOwner { get; set; } = string.Empty;

        public string RelationTypeDisplay => RelationType switch
        {
            "RunsOn" => "🖥️ 宿主运行 (RunsOn)",
            "ConnectedTo" => "🌐 网络连通 (ConnectedTo)",
            "DependsOn" => "⚙️ 业务依赖 (DependsOn)",
            "Powers" => "⚡ 供电保障 (Powers)",
            "BacksUp" => "💾 数据容灾 (BacksUp)",
            _ => "🔗 关联"
        };

        public string RelationBadgeBg => RelationType switch
        {
            "RunsOn" => "#183B82F6",
            "ConnectedTo" => "#1810B981",
            "DependsOn" => "#18F59E0B",
            "Powers" => "#18EC4899",
            "BacksUp" => "#186366F1",
            _ => "#1864748B"
        };

        public string RelationBadgeFg => RelationType switch
        {
            "RunsOn" => "#3B82F6",
            "ConnectedTo" => "#10B981",
            "DependsOn" => "#F59E0B",
            "Powers" => "#EC4899",
            "BacksUp" => "#6366F1",
            _ => "#64748B"
        };
    }

    /// <summary>
    /// 故障影响面节点明细 (Impacted Node)
    /// </summary>
    public class CiImpactedNode
    {
        public string SwNo { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string DeviceType { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public int Depth { get; set; } // 关联跳数 (1=直接相连，2=间接影响)
        public string RelationPath { get; set; } = string.Empty;
        public string SeverityLevel { get; set; } = "中度"; // 严重 / 中度 / 轻微
        public string SeverityBadgeBg => SeverityLevel switch
        {
            "严重" => "#18EF4444",
            "中度" => "#18F59E0B",
            _ => "#1810B981"
        };
        public string SeverityBadgeFg => SeverityLevel switch
        {
            "严重" => "#EF4444",
            "中度" => "#F59E0B",
            _ => "#10B981"
        };
    }

    /// <summary>
    /// CMDB 故障影响面推演报告 (Impact Analysis Report)
    /// </summary>
    public class CiImpactAnalysisReport
    {
        public string RootSwNo { get; set; } = string.Empty;
        public string RootAssetName { get; set; } = string.Empty;
        public int TotalImpactedCount { get; set; }
        public int DirectImpactedCount { get; set; }
        public int IndirectImpactedCount { get; set; }
        public List<string> ImpactedDepartments { get; set; } = new();
        public string RiskLevel { get; set; } = "低"; // 极高 / 高 / 中 / 低
        public List<CiImpactedNode> ImpactedNodes { get; set; } = new();
        public DateTime GeneratedAt { get; set; } = DateTime.Now;
    }
}
