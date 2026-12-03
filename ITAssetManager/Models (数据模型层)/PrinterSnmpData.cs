using System;
using System.Collections.Generic;

namespace ITAssetManager
{
    /// <summary>
    /// 打印机耗材项（碳粉、墨盒、硒鼓、废粉仓等）
    /// 对应 Printer-MIB RFC 3805 prtMarkerSuppliesTable
    /// </summary>
    public class PrinterSupplyItem
    {
        public string Name { get; set; } = string.Empty;
        public string SupplyType { get; set; } = "碳粉";
        public string ColorCode { get; set; } = "#1E293B"; // #1E293B (K), #0EA5E9 (C), #EC4899 (M), #EAB308 (Y), #64748B (Other)
        public int CurrentLevel { get; set; }
        public int MaxCapacity { get; set; }
        public int Percent { get; set; }
        /// <summary>是否为废粉仓/回收容器 (RFC 3805 prtMarkerSuppliesClass = 4 receptacleThatIsFilled)</summary>
        public bool IsReceptacle { get; set; }

        public bool IsLow => IsReceptacle
            ? (Percent >= 85 && Percent <= 100)
            : (Percent <= 15 && Percent >= 0);

        public bool IsEmpty => IsReceptacle
            ? Percent >= 100
            : (Percent <= 0 && CurrentLevel >= 0);

        public string LevelDisplay => MaxCapacity > 0 && CurrentLevel >= 0
            ? $"{Percent}% ({CurrentLevel}/{MaxCapacity})"
            : (CurrentLevel == -3 ? "正常在用" : (Percent >= 0 ? $"{Percent}%" : "未知"));
    }

    /// <summary>
    /// 打印机纸盒状态项
    /// 对应 Printer-MIB RFC 3805 prtInputTable
    /// </summary>
    public class PrinterTrayItem
    {
        public string Name { get; set; } = "纸盒 1";
        public string StatusText { get; set; } = "充足";
        public int MaxCapacity { get; set; } = 250;
        public int CurrentLevel { get; set; } = -3;
    }

    /// <summary>
    /// 打印机完整 SNMP 采集结果模型（耗材、印量抄表、开机时长、故障告警）
    /// </summary>
    public class PrinterSnmpData
    {
        public bool Success { get; set; }
        public string IpAddress { get; set; } = string.Empty;
        public string SysDescr { get; set; } = string.Empty;
        public string SysName { get; set; } = string.Empty;
        public string SysUpTime { get; set; } = string.Empty;

        public string StatusText { get; set; } = "空闲就绪";
        public string StatusColor { get; set; } = "#10B981"; // 绿 #10B981 / 黄 #F59E0B / 红 #EF4444
        public string ScreenText { get; set; } = string.Empty;

        /// <summary>
        /// 累计总印量张数（自动抄表核心，对应 prtMarkerLifeCount）
        /// </summary>
        public int? TotalPages { get; set; }

        public List<PrinterSupplyItem> Supplies { get; set; } = new();
        public List<PrinterTrayItem> Trays { get; set; } = new();
        public List<string> Alerts { get; set; } = new();
        public string ErrorMessage { get; set; } = string.Empty;
        public DateTime SampleTime { get; set; } = DateTime.Now;
    }
}
