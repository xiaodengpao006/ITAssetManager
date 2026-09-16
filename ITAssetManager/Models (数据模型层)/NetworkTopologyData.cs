using System;
using System.Collections.Generic;

namespace ITAssetManager
{
    /// <summary>
    /// 网络设备目标实体（解耦核心业务服务与 WPF UI 实体）
    /// </summary>
    public class NetworkDeviceTarget
    {
        public string SwNo { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string DeviceType { get; set; } = "交换机";
        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;
        public string LocationDisplay { get; set; } = string.Empty;
        public string NetStatus { get; set; } = "在线";
        public string SnmpCommunity { get; set; } = "public";
        public int SnmpPort { get; set; } = 161;
    }

    /// <summary>
    /// 网络拓扑节点（核心交换机、接入交换机、路由器、防火墙、网络打印机、服务器等）
    /// </summary>
    public class TopologyNodeItem
    {
        public string SwNo { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;
        public string DeviceType { get; set; } = "交换机";
        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string NetStatus { get; set; } = "在线";

        /// <summary>
        /// 拓扑层级（1=核心层，2=汇聚层，3=接入层，4=外设与终端层）
        /// </summary>
        public int Layer { get; set; } = 3;

        public string LayerName => Layer switch
        {
            1 => "核心/出口层",
            2 => "汇聚层",
            3 => "接入层",
            _ => "终端外设层"
        };

        public int TotalPorts { get; set; }
        public int UpPorts { get; set; }

        public double X { get; set; }
        public double Y { get; set; }

        public string StatusColor => NetStatus == "在线" ? "#10B981" : (NetStatus == "异常" ? "#F59E0B" : "#EF4444");

        public string IconSymbol => DeviceType switch
        {
            var t when t.Contains("打印") => "🖨️",
            var t when t.Contains("路由") => "🌐",
            var t when t.Contains("防火墙") => "🛡️",
            var t when t.Contains("服务器") => "🖥️",
            var t when t.Contains("存储") || t.Contains("NAS") => "💾",
            _ => "🔌"
        };
    }

    /// <summary>
    /// 网络拓扑互联链路（连接两台设备的物理跳线/上行链路）
    /// </summary>
    public class TopologyLinkItem
    {
        public string SourceSwNo { get; set; } = string.Empty;
        public string SourceName { get; set; } = string.Empty;
        public string SourcePort { get; set; } = string.Empty;

        public string TargetSwNo { get; set; } = string.Empty;
        public string TargetName { get; set; } = string.Empty;
        public string TargetPort { get; set; } = string.Empty;

        public string LinkSpeed { get; set; } = "1 Gbps";
        public bool IsActive { get; set; } = true;
        public string LinkColor => IsActive ? "#10B981" : "#EF4444";

        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }

        public string Label => $"{SourcePort} ── {TargetPort}";
    }

    /// <summary>
    /// Zabbix 触发器全网智能巡检单条告警事件
    /// </summary>
    public class NetworkAuditItem
    {
        public string SwNo { get; set; } = string.Empty;
        public string DeviceName { get; set; } = string.Empty;
        public string DeviceType { get; set; } = "交换机";
        public string IpAddress { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;

        /// <summary>
        /// 高危故障 / 中危预警 / 提示建议
        /// </summary>
        public string Severity { get; set; } = "中危预警";
        public string SeverityColor => Severity switch
        {
            "高危故障" => "#EF4444",
            "中危预警" => "#F59E0B",
            _ => "#0284C7"
        };

        public string Category { get; set; } = "端口异常";
        public string Description { get; set; } = string.Empty;
        public bool CanCreateWorkOrder { get; set; } = true;
        public DateTime CheckTime { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// 全网非电脑设备综合智能体检汇总报告
    /// </summary>
    public class NetworkAuditReport
    {
        public int HealthScore { get; set; } = 100;
        public int TotalDevices { get; set; }
        public int HealthyDevices { get; set; }
        public int WarningDevices { get; set; }
        public int CriticalDevices { get; set; }

        public string HealthLevel => HealthScore switch
        {
            >= 90 => "健康良好",
            >= 75 => "中度预警",
            _ => "严重告急"
        };

        public string HealthColor => HealthScore switch
        {
            >= 90 => "#10B981",
            >= 75 => "#F59E0B",
            _ => "#EF4444"
        };

        public List<NetworkAuditItem> Alerts { get; set; } = new();
        public DateTime AuditTime { get; set; } = DateTime.Now;
    }
}
