using System;
using System.Collections.Generic;

namespace ITAssetManager
{
    /// <summary>
    /// 分布式边缘探针节点模型 (Distributed Edge Probe Node)
    /// 用于常驻部署在各异地厂区、云端 VPC、生产 MES 隔离区等内网环境，突破跨网段防火墙拦截
    /// </summary>
    public class EdgeProbeNode
    {
        public string ProbeId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Site { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;
        public string CoveredSubnets { get; set; } = string.Empty;
        public string Status { get; set; } = "离线"; // 在线 / 离线 / 扫描中
        public DateTime LastHeartbeat { get; set; } = DateTime.MinValue;
        public int DiscoveredEndpointsCount { get; set; }
        public string Version { get; set; } = "3.0-Edge";
        public bool IsActive { get; set; } = true;
        public string Notes { get; set; } = string.Empty;

        /// <summary>探针在线判定（2分钟内心跳正常即判定在线）</summary>
        public bool IsOnline => (DateTime.Now - LastHeartbeat).TotalMinutes <= 2;
        public string StatusBadgeBg => IsOnline ? "#1810B981" : "#18EF4444";
        public string StatusBadgeFg => IsOnline ? "#10B981" : "#EF4444";
        public string LastHeartbeatDisplay => LastHeartbeat == DateTime.MinValue ? "从未心跳" : LastHeartbeat.ToString("yyyy-MM-dd HH:mm:ss");
    }

    /// <summary>
    /// 边缘探针心跳与注册上报载荷
    /// </summary>
    public class EdgeProbeHeartbeatPayload
    {
        public string ProbeId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Site { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;
        public string CoveredSubnets { get; set; } = string.Empty;
        public string Version { get; set; } = "3.0-Edge";
        public int DiscoveredCount { get; set; }
    }

    /// <summary>
    /// 边缘探针遥测数据上报载荷（就近扫描到的资产设备指纹）
    /// </summary>
    public class EdgeProbeTelemetryPayload
    {
        public string ProbeId { get; set; } = string.Empty;
        public string TargetSubnet { get; set; } = string.Empty;
        public List<MachineDiscoveryResult> DiscoveredHosts { get; set; } = new();
    }

    /// <summary>
    /// 边缘探针下发巡检任务
    /// </summary>
    public class EdgeProbeTask
    {
        public int TaskId { get; set; }
        public string ProbeId { get; set; } = string.Empty;
        public string TargetSubnet { get; set; } = string.Empty;
        public string ScanMode { get; set; } = "ARP+ICMP快速发现"; // 快速 / 深度
        public string Status { get; set; } = "待执行"; // 待执行 / 执行中 / 已完成 / 失败
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? ExecutedAt { get; set; }
        public string ResultSummary { get; set; } = string.Empty;
    }
}
