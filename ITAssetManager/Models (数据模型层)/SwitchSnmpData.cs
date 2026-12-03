using System;
using System.Collections.Generic;

namespace ITAssetManager
{
    /// <summary>
    /// 交换机/路由器单个物理端口数据项
    /// 对应 IF-MIB (RFC 2863) ifTable / ifXTable 以及 Bridge-MIB
    /// </summary>
    public class SwitchPortItem
    {
        public int PortIndex { get; set; }
        public string PortName { get; set; } = string.Empty;
        public string PortType { get; set; } = "以太网";
        public int IfType { get; set; }
        public bool IsPhysical { get; set; } = true;
        public bool IsUp { get; set; }
        public string AdminStatus { get; set; } = "UP";
        public string OperStatus { get; set; } = "DOWN";
        public long SpeedBps { get; set; }
        public string SpeedDisplay { get; set; } = "—";
        public string MacAddress { get; set; } = string.Empty;
        public string Alias { get; set; } = string.Empty;
        public long InBytes { get; set; }
        public long OutBytes { get; set; }
        public long InErrors { get; set; }
        public long OutErrors { get; set; }
        public string ConnectedMac { get; set; } = string.Empty;
        public string ConnectedAssetSummary { get; set; } = string.Empty;

        /// <summary>
        /// 双排插口布局行号（1=上排奇数口，2=下排偶数口）
        /// </summary>
        public int RowIndex => (PortIndex % 2 == 1) ? 1 : 2;

        /// <summary>
        /// 状态指示灯颜色（千兆绿色 #10B981、百兆黄色 #EAB308、万兆青色 #0EA5E9、空闲深灰 #475569、异常红色 #EF4444）
        /// </summary>
        public string StatusColor
        {
            get
            {
                if (!IsUp) return "#475569"; // Down 灰色
                if (InErrors > 100 || OutErrors > 100) return "#EF4444"; // 错包报警红
                if (SpeedBps >= 10_000_000_000L) return "#0EA5E9"; // 万兆青
                if (SpeedBps >= 1_000_000_000L) return "#10B981"; // 千兆绿
                if (SpeedBps >= 100_000_000L) return "#EAB308"; // 百兆黄
                return "#10B981";
            }
        }

        public string TrafficDisplay
        {
            get
            {
                if (InBytes <= 0 && OutBytes <= 0) return "—";
                return $"RX {FormatBytes(InBytes)} / TX {FormatBytes(OutBytes)}";
            }
        }

        public string ToolTipText
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"【端口 {PortIndex}】{PortName}");
                sb.AppendLine($"物理状态：{(IsUp ? "🟢 Link UP (已连线)" : "⚪ Link DOWN (空闲未插网线)")}");
                sb.AppendLine($"协商速率：{SpeedDisplay}");
                if (!string.IsNullOrWhiteSpace(Alias)) sb.AppendLine($"端口别名：{Alias}");
                if (!string.IsNullOrWhiteSpace(ConnectedMac)) sb.AppendLine($"终端 MAC：{ConnectedMac}");
                if (!string.IsNullOrWhiteSpace(ConnectedAssetSummary)) sb.AppendLine($"接入资产：{ConnectedAssetSummary}");
                if (InBytes > 0 || OutBytes > 0) sb.AppendLine($"累计流量：{TrafficDisplay}");
                if (InErrors > 0 || OutErrors > 0) sb.AppendLine($"错包统计：RX 错包 {InErrors} / TX 错包 {OutErrors}");
                return sb.ToString().TrimEnd();
            }
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
            if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
            return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
        }
    }

    /// <summary>
    /// 交换机/路由器完整 SNMP 采集结果模型
    /// </summary>
    public class SwitchSnmpData
    {
        public bool Success { get; set; }
        public string IpAddress { get; set; } = string.Empty;
        public string SysName { get; set; } = string.Empty;
        public string SysDescr { get; set; } = string.Empty;
        public string SysLocation { get; set; } = string.Empty;
        public string SysContact { get; set; } = string.Empty;
        public string SysUpTime { get; set; } = string.Empty;

        public int TotalPorts { get; set; }
        public int UpPorts { get; set; }
        public int DownPorts { get; set; }

        public double PortUtilization => TotalPorts > 0 ? Math.Round((double)UpPorts / TotalPorts * 100.0, 1) : 0.0;
        public string PortUtilizationDisplay => $"{PortUtilization}% ({UpPorts}/{TotalPorts})";

        public List<SwitchPortItem> Ports { get; set; } = new();
        public string ErrorMessage { get; set; } = string.Empty;
        public DateTime SampleTime { get; set; } = DateTime.Now;
    }
}
