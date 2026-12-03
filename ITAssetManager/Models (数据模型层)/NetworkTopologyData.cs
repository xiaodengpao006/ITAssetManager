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
            var t when t.Contains("打印") => "PRN",
            var t when t.Contains("路由") => "RTR",
            var t when t.Contains("防火墙") => "FW",
            var t when t.Contains("服务器") => "SRV",
            var t when t.Contains("存储") || t.Contains("NAS") => "NAS",
            _ => "SW"
        };

        public string IconKey => DeviceType switch
        {
            var t when t.Contains("打印") => "IconPrinter",
            var t when t.Contains("路由") => "IconNetwork",
            var t when t.Contains("防火墙") => "IconShieldCheck",
            var t when t.Contains("服务器") => "IconServer",
            var t when t.Contains("存储") || t.Contains("NAS") => "IconArchive",
            _ => "IconPlug"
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

        /// <summary>
        /// 动态链路带宽利用率与拥塞状态 (0 ~ 100%)
        /// </summary>
        public int BandwidthUsagePercent { get; set; } = 28;
        public string BandwidthStatus { get; set; } = "正常";

        public string DynamicLinkColor => !IsActive ? "#EF4444" : BandwidthStatus switch
        {
            "拥塞" => "#F59E0B",
            "风暴" or "异常" => "#EF4444",
            _ => "#10B981"
        };

        public string LinkColor => DynamicLinkColor;

        public double X1 { get; set; }
        public double Y1 { get; set; }
        public double X2 { get; set; }
        public double Y2 { get; set; }

        public string Label => $"{SourcePort} ── {TargetPort} ({BandwidthUsagePercent}%)";
    }

    /// <summary>
    /// 交换机物理端口级终端定位与工位排障模型
    /// </summary>
    public class SwitchPortLocationItem
    {
        public string SwNo { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string MacAddress { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;
        public string User { get; set; } = string.Empty;
        public string Dept { get; set; } = string.Empty;

        // 交换机与物理端口层级
        public string SwitchSwNo { get; set; } = string.Empty;
        public string SwitchName { get; set; } = string.Empty;
        public string SwitchIp { get; set; } = string.Empty;
        public string PortName { get; set; } = string.Empty; // 如 GigabitEthernet1/0/23
        public int? ResolvedIfIndex { get; set; }
        public bool IsSnmpVerified { get; set; }
        public string SourceBadge => IsSnmpVerified ? "SNMP 实测" : "网段推算";
        public int VlanId { get; set; } = 1;
        public string PortStatus { get; set; } = "Up (1000M/全双工)";

        // 弱电布线与工位物理定位
        public string WallJackId { get; set; } = string.Empty; // 如 "B3-F02-WJ-108"
        public string SwitchLocation { get; set; } = string.Empty; // 机房/机柜 如 "A栋 3F弱电间 #02机柜"
        public string AssignedLocation { get; set; } = string.Empty; // 台账登记位置 如 "A栋 3F 开放办公区"

        /// <summary>
        /// 物理工位漫游/跨区域漂移预警（如财务受控机被搬到了研发区网口）
        /// </summary>
        public bool IsLocationDrift { get; set; }
        public string DriftDetail { get; set; } = string.Empty;
        public string DriftColor => IsLocationDrift ? "#EF4444" : "#10B981";

        public DateTime LocateTime { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// 网络端口应急隔离动作执行结果
    /// </summary>
    public class PortQuarantineResult
    {
        public string SwitchIp { get; set; } = string.Empty;
        public string SwitchName { get; set; } = string.Empty;
        public string PortName { get; set; } = string.Empty;
        public string MacAddress { get; set; } = string.Empty;
        public bool IsSuccess { get; set; }
        public string ActionType { get; set; } = "端口关闭 (Shutdown)";
        public string Message { get; set; } = string.Empty;
        public DateTime ExecutedAt { get; set; } = DateTime.Now;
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
