using System;
using System.Collections.Generic;

namespace ITAssetManager
{
    /// <summary>
    /// 企业级网络 MAC OUI 厂商指纹与哑终端智能分类引擎
    /// 自动将裸 IP / MAC 识别为知名设备厂商（Apple, Dell, HP, Cisco, Huawei, Zebra 等）与业务类型（打印机, IPC摄像头, 虚拟化等）
    /// 支持检测随机/私有 MAC 地址（IEEE Locally Administered Addresses），避免将移动隐私终端误判为物理设备冲突。
    /// </summary>
    public static class NetworkVendorFingerprintService
    {
        public class VendorInfo
        {
            public string Vendor { get; set; } = "未知厂商";
            public string Category { get; set; } = "通用设备";
            public bool IsRandomized { get; set; }
            public bool IsVirtual { get; set; }

            public string DisplayBadge => IsRandomized
                ? "随机/私有MAC"
                : (Vendor == "未知厂商" ? "未知厂商" : Vendor);
        }

        private static readonly Dictionary<string, (string Vendor, string Category, bool IsVirtual)> OuiMap = new(StringComparer.OrdinalIgnoreCase)
        {
            // ===== 虚拟化与云计算基础设施 =====
            ["00:50:56"] = ("VMware", "虚拟机/ESXi", true),
            ["00:0C:29"] = ("VMware", "虚拟机/Workstation", true),
            ["00:05:69"] = ("VMware", "虚拟机", true),
            ["00:15:5D"] = ("Microsoft", "Hyper-V 虚拟化", true),
            ["52:54:00"] = ("QEMU/KVM", "开源虚拟化容器", true),
            ["08:00:27"] = ("VirtualBox", "虚拟机", true),
            ["00:16:3E"] = ("Xen/AWS", "云虚拟实例", true),
            ["02:42:AC"] = ("Docker", "容器内部网卡", true),

            // ===== 苹果终端 (MacBook / iMac / Mac mini / iOS) =====
            ["00:03:93"] = ("Apple", "Mac/苹果设备", false),
            ["00:0A:27"] = ("Apple", "Mac/苹果设备", false),
            ["00:0A:95"] = ("Apple", "Mac/苹果设备", false),
            ["00:0D:93"] = ("Apple", "Mac/苹果设备", false),
            ["00:10:FA"] = ("Apple", "Mac/苹果设备", false),
            ["00:11:24"] = ("Apple", "Mac/苹果设备", false),
            ["00:14:51"] = ("Apple", "Mac/苹果设备", false),
            ["00:16:CB"] = ("Apple", "Mac/苹果设备", false),
            ["00:17:F2"] = ("Apple", "Mac/苹果设备", false),
            ["00:19:E3"] = ("Apple", "Mac/苹果设备", false),
            ["00:1B:63"] = ("Apple", "Mac/苹果设备", false),
            ["00:1C:B3"] = ("Apple", "Mac/苹果设备", false),
            ["00:1D:4F"] = ("Apple", "Mac/苹果设备", false),
            ["00:1E:52"] = ("Apple", "Mac/苹果设备", false),
            ["00:1E:C2"] = ("Apple", "Mac/苹果设备", false),
            ["00:21:E9"] = ("Apple", "Mac/苹果设备", false),
            ["00:22:41"] = ("Apple", "Mac/苹果设备", false),
            ["00:23:12"] = ("Apple", "Mac/苹果设备", false),
            ["00:23:32"] = ("Apple", "Mac/苹果设备", false),
            ["00:23:6C"] = ("Apple", "Mac/苹果设备", false),
            ["00:23:DF"] = ("Apple", "Mac/苹果设备", false),
            ["00:25:00"] = ("Apple", "Mac/苹果设备", false),
            ["00:25:4B"] = ("Apple", "Mac/苹果设备", false),
            ["00:26:08"] = ("Apple", "Mac/苹果设备", false),
            ["00:26:4A"] = ("Apple", "Mac/苹果设备", false),
            ["00:26:B0"] = ("Apple", "Mac/苹果设备", false),
            ["3C:06:30"] = ("Apple", "Mac/苹果设备", false),
            ["3C:15:C2"] = ("Apple", "Mac/苹果设备", false),
            ["7C:D1:C3"] = ("Apple", "Mac/苹果设备", false),
            ["98:01:A7"] = ("Apple", "Mac/苹果设备", false),
            ["A4:83:E7"] = ("Apple", "Mac/苹果设备", false),
            ["AC:DE:48"] = ("Apple", "Mac/苹果设备", false),
            ["B8:E8:56"] = ("Apple", "Mac/苹果设备", false),
            ["C8:2A:14"] = ("Apple", "Mac/苹果设备", false),
            ["D8:9E:3F"] = ("Apple", "Mac/苹果设备", false),
            ["F0:18:98"] = ("Apple", "Mac/苹果设备", false),
            ["F4:F9:51"] = ("Apple", "Mac/苹果设备", false),

            // ===== 头部 PC / 服务器厂商 =====
            // Dell
            ["D4:61:9D"] = ("Dell", "计算机终端/服务器", false),
            ["54:EE:75"] = ("Dell", "计算机终端/服务器", false),
            ["B8:85:84"] = ("Dell", "计算机终端/服务器", false),
            ["3C:2C:30"] = ("Dell", "计算机终端/服务器", false),
            ["00:14:22"] = ("Dell", "计算机终端/服务器", false),
            ["00:21:70"] = ("Dell", "计算机终端/服务器", false),
            ["00:22:19"] = ("Dell", "计算机终端/服务器", false),
            ["00:24:E8"] = ("Dell", "计算机终端/服务器", false),
            ["18:03:73"] = ("Dell", "计算机终端/服务器", false),
            ["24:B6:FD"] = ("Dell", "计算机终端/服务器", false),
            ["74:86:7A"] = ("Dell", "计算机终端/服务器", false),
            ["F8:DB:88"] = ("Dell", "计算机终端/服务器", false),

            // HP / HPE
            ["80:CE:62"] = ("HP", "计算机终端/打印机", false),
            ["3C:52:82"] = ("HP", "计算机终端", false),
            ["74:D4:35"] = ("HP", "计算机终端", false),
            ["E8:6A:64"] = ("HP", "计算机终端/瘦客户机", false),
            ["00:1E:0B"] = ("HP", "计算机终端/服务器", false),
            ["00:23:7D"] = ("HP", "计算机终端/服务器", false),
            ["00:25:B3"] = ("HP", "计算机终端/服务器", false),
            ["2C:41:38"] = ("HP", "计算机终端/服务器", false),
            ["9C:8E:99"] = ("HP", "计算机终端/服务器", false),
            ["B4:B5:2F"] = ("HP", "计算机终端/服务器", false),

            // Lenovo / ThinkPad
            ["A4:BB:6D"] = ("Lenovo", "ThinkPad/台式终端", false),
            ["E0:4F:43"] = ("Lenovo", "ThinkPad/台式终端", false),
            ["48:2A:E3"] = ("Lenovo", "计算机终端", false),
            ["8C:85:90"] = ("Lenovo", "计算机终端", false),
            ["00:21:CC"] = ("Lenovo", "ThinkPad 移动工作站", false),
            ["04:CF:4B"] = ("Lenovo", "计算机终端", false),
            ["08:3E:8E"] = ("Lenovo", "计算机终端", false),
            ["0C:8B:7D"] = ("Lenovo", "计算机终端", false),
            ["14:13:57"] = ("Lenovo", "计算机终端", false),
            ["28:D2:44"] = ("Lenovo", "计算机终端", false),
            ["54:E1:AD"] = ("Lenovo", "计算机终端", false),
            ["F0:76:1C"] = ("Lenovo", "计算机终端", false),

            // Microsoft Surface / 硬件
            ["00:1D:D8"] = ("Microsoft", "Surface/计算硬件", false),
            ["28:18:78"] = ("Microsoft", "Surface 终端", false),
            ["48:5F:99"] = ("Microsoft", "Surface 终端", false),
            ["58:82:A8"] = ("Microsoft", "Surface 终端", false),
            ["70:BC:10"] = ("Microsoft", "Surface 终端", false),
            ["98:5F:D3"] = ("Microsoft", "Surface 终端", false),
            ["DC:98:40"] = ("Microsoft", "Surface 终端", false),

            // 华硕 / 宏碁
            ["00:0C:6E"] = ("ASUS", "台式终端/主板", false),
            ["00:15:F2"] = ("ASUS", "计算机终端", false),
            ["04:92:26"] = ("ASUS", "计算机终端", false),
            ["10:BF:48"] = ("ASUS", "计算机终端", false),
            ["00:01:24"] = ("Acer", "计算机终端", false),
            ["00:16:D3"] = ("Acer", "计算机终端", false),

            // 超微 Supermicro / 浪潮 Inspur
            ["00:25:90"] = ("Supermicro", "机架式服务器", false),
            ["00:30:48"] = ("Supermicro", "机架式服务器", false),
            ["0C:C4:7A"] = ("Supermicro", "服务器主板/IPMI", false),
            ["00:15:2B"] = ("Inspur", "浪潮企业服务器", false),
            ["70:79:90"] = ("Inspur", "浪潮企业服务器", false),
            ["A8:A1:59"] = ("Inspur", "浪潮机架服务器", false),

            // ===== 网络设施核心厂商 =====
            // Cisco
            ["00:00:0C"] = ("Cisco", "交换路由设施", false),
            ["00:01:42"] = ("Cisco", "企业交换机", false),
            ["00:01:64"] = ("Cisco", "企业路由器", false),
            ["00:01:96"] = ("Cisco", "网络设备", false),
            ["00:1E:67"] = ("Cisco", "交换机/路由器", false),
            ["40:16:9F"] = ("Cisco", "无线AP/控制器", false),
            ["00:24:97"] = ("Cisco", "核心交换机", false),
            ["58:97:BD"] = ("Cisco", "网络交换设备", false),
            ["F4:4F:82"] = ("Cisco", "无线网络AP", false),

            // Huawei 华为
            ["00:E0:FC"] = ("Huawei", "交换路由设施", false),
            ["14:B9:68"] = ("Huawei", "网络交换设备", false),
            ["20:F4:78"] = ("Huawei", "企业网关/路由", false),
            ["00:18:82"] = ("Huawei", "企业网络设施", false),
            ["00:25:9E"] = ("Huawei", "交换机/路由器", false),
            ["04:25:C5"] = ("Huawei", "企业网络设施", false),
            ["24:DF:6A"] = ("Huawei", "无线AP/网络", false),
            ["48:46:FB"] = ("Huawei", "核心交换设施", false),
            ["54:89:98"] = ("Huawei", "网络设备", false),

            // H3C 新华三
            ["00:0F:E2"] = ("H3C", "企业交换机", false),
            ["70:69:79"] = ("H3C", "企业交换机", false),
            ["38:91:D5"] = ("H3C", "无线AP/网络设施", false),
            ["80:B6:55"] = ("H3C", "交换机", false),
            ["38:22:D6"] = ("H3C", "汇聚交换机", false),
            ["48:7A:DA"] = ("H3C", "安全网关", false),
            ["70:7B:E8"] = ("H3C", "网络交换设备", false),
            ["80:F6:2E"] = ("H3C", "园区交换机", false),
            ["94:04:9C"] = ("H3C", "无线AP/AC", false),

            // Ruijie 锐捷
            ["00:1A:A9"] = ("Ruijie", "锐捷企业交换机", false),
            ["00:23:89"] = ("Ruijie", "锐捷网络设施", false),
            ["14:14:4B"] = ("Ruijie", "锐捷无线AP", false),
            ["58:69:6C"] = ("Ruijie", "锐捷园区交换机", false),
            ["70:89:CC"] = ("Ruijie", "锐捷交换网关", false),
            ["84:48:86"] = ("Ruijie", "锐捷网络设备", false),

            // Juniper / Arista / Fortinet / Palo Alto
            ["00:05:85"] = ("Juniper", "企业路由器/交换机", false),
            ["00:10:DB"] = ("Juniper", "防火墙/网关", false),
            ["00:1C:73"] = ("Arista", "数据中心高速交换机", false),
            ["28:99:3A"] = ("Arista", "核心交换机", false),
            ["00:09:0F"] = ("Fortinet", "飞塔下一代防火墙", false),
            ["08:5B:0E"] = ("Fortinet", "FortiGate 安全网关", false),
            ["00:1B:17"] = ("Palo Alto", "Palo Alto 企业防火墙", false),
            ["08:30:6B"] = ("Palo Alto", "PA 边界安全网关", false),

            // Ubiquiti / MikroTik / TP-Link
            ["00:15:6D"] = ("Ubiquiti", "UniFi 网络设备", false),
            ["00:27:22"] = ("Ubiquiti", "UniFi AP/网关", false),
            ["24:A4:3C"] = ("Ubiquiti", "UniFi 交换机", false),
            ["68:D7:9A"] = ("Ubiquiti", "UniFi 无线AP", false),
            ["74:83:C2"] = ("Ubiquiti", "UniFi 智能网络", false),
            ["00:0C:42"] = ("MikroTik", "RouterBOARD 路由器", false),
            ["48:8F:5A"] = ("MikroTik", "网络路由设备", false),
            ["B8:69:F4"] = ("MikroTik", "核心路由网关", false),
            ["00:25:86"] = ("TP-Link", "网络交换设备", false),
            ["50:D4:F7"] = ("TP-Link", "企业路由器/AP", false),
            ["AC:84:C6"] = ("TP-Link", "网络终端", false),

            // ===== 工业条码打印机与专用终端 =====
            ["00:07:4D"] = ("Zebra", "热敏条码打印机", false),
            ["00:15:70"] = ("Zebra", "标签打印机", false),
            ["00:23:68"] = ("Zebra", "工业条码机", false),
            ["00:80:77"] = ("Brother", "网络标签打印机", false),
            ["30:05:5C"] = ("Brother", "激光复合机", false),
            ["40:49:0F"] = ("Brother", "多功能打印机", false),
            ["00:00:48"] = ("Epson", "票据/针式打印机", false),
            ["00:26:AB"] = ("Epson", "彩色喷墨机", false),
            ["00:00:85"] = ("Canon", "网络复合机/打印机", false),
            ["00:1E:8F"] = ("Canon", "数码复合机", false),
            ["00:00:74"] = ("Ricoh", "理光数码复合机", false),
            ["00:26:73"] = ("Ricoh", "理光网络打印机", false),
            ["00:00:AA"] = ("Xerox", "施乐数码复合机", false),
            ["08:00:37"] = ("Xerox", "施乐彩色打印机", false),
            ["00:20:6B"] = ("Konica Minolta", "柯尼卡美能达复合机", false),

            // ===== 安防监控、会议系统与物联网 (IoT) =====
            ["00:18:AE"] = ("Hikvision", "海康威视网络摄像机(IPC)", false),
            ["44:19:B6"] = ("Hikvision", "海康威视录像机(NVR)", false),
            ["44:A6:42"] = ("Hikvision", "海康安防终端", false),
            ["54:C4:15"] = ("Hikvision", "海康威视智能设备", false),
            ["70:B3:D5"] = ("Hikvision", "海康网络摄像机", false),
            ["BC:AD:28"] = ("Hikvision", "海康威视 IPC", false),
            ["3C:EF:8C"] = ("Dahua", "大华网络摄像机(IPC)", false),
            ["90:02:A9"] = ("Dahua", "大华监控录像机", false),
            ["D4:6E:0E"] = ("Dahua", "大华安防监控设备", false),
            ["00:40:8C"] = ("Axis", "安讯士网络摄像机", false),
            ["48:EA:63"] = ("Uniview", "宇视安防监控设备", false),
            ["00:04:F2"] = ("Polycom", "宝利通视讯终端/会议电话", false),
            ["64:16:7F"] = ("Polycom", "Poly 企业会议系统", false),
            ["00:15:65"] = ("Yealink", "亿联 IP 电话/视讯话机", false),
            ["80:5E:C0"] = ("Yealink", "亿联会议室终端", false),

            // ===== 存储设备 (NAS) =====
            ["00:11:32"] = ("Synology", "群晖网络存储(NAS)", false),
            ["00:08:9B"] = ("QNAP", "威联通网络存储(NAS)", false),
            ["24:5E:BE"] = ("QNAP", "威联通网络存储(NAS)", false)
        };

        /// <summary>
        /// 判定 MAC 是否为本地管理/私有随机 MAC 地址 (Locally Administered / Randomized MAC)。
        /// 根据 IEEE 802 标准：第一个字节的 bit 1（从最低位起第 2 位）为 1 时，即表示此地址为本地分配或随机生成的虚拟地址。
        /// 典型场景：iOS 私密无线网络地址、Android 随机 MAC、Windows 10/11 随机硬件地址。
        /// </summary>
        public static bool IsRandomizedMac(string? macAddress)
        {
            if (string.IsNullOrWhiteSpace(macAddress)) return false;
            string clean = CleanMac(macAddress);
            if (clean.Length < 2) return false;

            if (byte.TryParse(clean.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, null, out byte b0))
            {
                // bit 1: 0x02 (Locally Administered)
                return (b0 & 0x02) != 0;
            }
            return false;
        }

        /// <summary>
        /// 根据 MAC 地址推断硬件厂商与资产类别，并标识是否为随机/虚拟 MAC
        /// </summary>
        public static VendorInfo ResolveVendor(string? macAddress)
        {
            var info = new VendorInfo();
            if (string.IsNullOrWhiteSpace(macAddress)) return info;

            string clean = CleanMac(macAddress);
            if (clean.Length < 6) return info;

            // 1. 检查是否为随机私有 MAC
            if (IsRandomizedMac(clean))
            {
                info.Vendor = "私有随机MAC";
                info.Category = "移动终端/隐私网络";
                info.IsRandomized = true;
                return info;
            }

            // 2. 查 OUI 表 (前 6 位十六进制，标准 3 字节格式 XX:XX:XX)
            string prefix = $"{clean.Substring(0, 2)}:{clean.Substring(2, 2)}:{clean.Substring(4, 2)}".ToUpperInvariant();
            if (OuiMap.TryGetValue(prefix, out var matched))
            {
                info.Vendor = matched.Vendor;
                info.Category = matched.Category;
                info.IsVirtual = matched.IsVirtual;
                return info;
            }

            return info;
        }

        /// <summary>
        /// 规范化 MAC 字符串，去除冒号、横杠、点与空格
        /// </summary>
        public static string CleanMac(string mac)
        {
            if (string.IsNullOrWhiteSpace(mac)) return string.Empty;
            return mac.Replace(":", "").Replace("-", "").Replace(".", "").Replace(" ", "").Trim().ToUpperInvariant();
        }

        /// <summary>
        /// 兼容旧版 IdentifyVendor 签名
        /// </summary>
        public static (string Vendor, string Category) IdentifyVendor(string? macAddress)
        {
            var res = ResolveVendor(macAddress);
            return (res.Vendor, res.Category);
        }

        /// <summary>
        /// 综合开放端口与 MAC 启发式推断设备大类
        /// </summary>
        public static string HeuristicClassify(string? mac, IEnumerable<int>? openPorts)
        {
            var info = ResolveVendor(mac);
            if (info.Category != "通用设备" && !info.IsRandomized) return info.Category;

            if (openPorts != null)
            {
                var ports = new HashSet<int>(openPorts);
                if (ports.Contains(9100) || ports.Contains(515) || ports.Contains(631)) return "网络打印机";
                if (ports.Contains(8000) || ports.Contains(554) || ports.Contains(37777)) return "监控摄像头";
                if (ports.Contains(161)) return "网络交换设施";
                if (ports.Contains(5000) || ports.Contains(5001) || ports.Contains(8080)) return "网络存储/服务节点";
            }

            return info.IsRandomized ? "移动隐私设备" : "计算终端";
        }
    }
}
