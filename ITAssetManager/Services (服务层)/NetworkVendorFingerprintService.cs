using System;
using System.Collections.Generic;

namespace ITAssetManager
{
    /// <summary>
    /// 企业级网络 MAC OUI 厂商指纹与哑终端智能分类引擎
    /// 自动将裸 IP / MAC 识别为知名设备厂商（Dell, HP, Cisco, Zebra 等）与业务类型（打印机, IPC摄像头, 虚拟化等）
    /// </summary>
    public static class NetworkVendorFingerprintService
    {
        private static readonly Dictionary<string, (string Vendor, string Category)> OuiMap = new(StringComparer.OrdinalIgnoreCase)
        {
            // 虚拟化
            ["00:50:56"] = ("VMware", "虚拟机/ESXi"),
            ["00:0C:29"] = ("VMware", "虚拟机/Workstation"),
            ["00:05:69"] = ("VMware", "虚拟机"),
            ["00:15:5D"] = ("Microsoft", "Hyper-V 虚拟化"),

            // 头部 PC / 服务器厂商
            ["D4:61:9D"] = ("Dell", "计算机终端/服务器"),
            ["54:EE:75"] = ("Dell", "计算机终端/服务器"),
            ["B8:85:84"] = ("Dell", "计算机终端/服务器"),
            ["3C:2C:30"] = ("Dell", "计算机终端/服务器"),

            ["80:CE:62"] = ("HP", "计算机终端/打印机"),
            ["3C:52:82"] = ("HP", "计算机终端"),
            ["74:D4:35"] = ("HP", "计算机终端"),
            ["E8:6A:64"] = ("HP", "计算机终端/瘦客户机"),

            ["A4:BB:6D"] = ("Lenovo", "ThinkPad/台式终端"),
            ["E0:4F:43"] = ("Lenovo", "ThinkPad/台式终端"),
            ["48:2A:E3"] = ("Lenovo", "计算机终端"),
            ["8C:85:90"] = ("Lenovo", "计算机终端"),
            ["00:21:CC"] = ("Lenovo", "ThinkPad 移动工作站"),

            // 网络设施核心厂商
            ["00:1E:67"] = ("Cisco", "交换机/路由器"),
            ["00:26:08"] = ("Cisco", "交换机/路由器"),
            ["40:16:9F"] = ("Cisco", "无线AP/控制器"),
            ["00:E0:FC"] = ("Huawei", "交换路由设施"),
            ["14:B9:68"] = ("Huawei", "网络交换设备"),
            ["20:F4:78"] = ("Huawei", "企业网关/路由"),
            ["70:69:79"] = ("H3C", "企业交换机"),
            ["38:91:D5"] = ("H3C", "无线AP/网络设施"),
            ["80:B6:55"] = ("H3C", "交换机"),

            // 工业条码打印机与专用终端
            ["00:07:4D"] = ("Zebra", "热敏条码打印机"),
            ["00:15:70"] = ("Zebra", "标签打印机"),
            ["00:80:77"] = ("Brother", "网络标签打印机"),
            ["00:00:48"] = ("Epson", "票据/针式打印机"),
            ["00:00:85"] = ("Canon", "网络复合机/打印机"),

            // 安防监控与物联网 (IoT)
            ["BC:AD:28"] = ("Hikvision", "网络摄像机(IPC)"),
            ["44:19:B6"] = ("Hikvision", "网络录像机(NVR)"),
            ["3C:EF:8C"] = ("Dahua", "网络摄像机(IPC)"),
            ["D4:6E:0E"] = ("Dahua", "安防监控设备"),
            ["00:11:32"] = ("Synology", "网络存储(NAS)"),
            ["00:08:9B"] = ("QNAP", "网络存储(NAS)")
        };

        /// <summary>
        /// 根据 MAC 地址推断硬件厂商与资产类别
        /// </summary>
        public static (string Vendor, string Category) IdentifyVendor(string? macAddress)
        {
            if (string.IsNullOrWhiteSpace(macAddress)) return ("未知厂商", "通用设备");

            // 规范化 MAC 地址格式为 XX:XX:XX
            string clean = macAddress.Trim().Replace("-", ":").ToUpperInvariant();
            if (clean.Length >= 8)
            {
                string prefix = clean.Substring(0, 8);
                if (OuiMap.TryGetValue(prefix, out var info))
                {
                    return info;
                }
            }

            return ("未知厂商", "通用设备");
        }

        /// <summary>
        /// 综合开放端口与 MAC 启发式推断设备大类
        /// </summary>
        public static string HeuristicClassify(string? mac, IEnumerable<int>? openPorts)
        {
            var (_, cat) = IdentifyVendor(mac);
            if (cat != "通用设备") return cat;

            if (openPorts != null)
            {
                var ports = new HashSet<int>(openPorts);
                if (ports.Contains(9100) || ports.Contains(515) || ports.Contains(631)) return "网络打印机";
                if (ports.Contains(8000) || ports.Contains(554) || ports.Contains(37777)) return "监控摄像头";
                if (ports.Contains(161)) return "网络交换设施";
                if (ports.Contains(5000) || ports.Contains(5001) || ports.Contains(8080)) return "网络存储/服务节点";
            }

            return "计算终端";
        }
    }
}
