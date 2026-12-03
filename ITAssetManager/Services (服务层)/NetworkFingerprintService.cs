using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 网络扫描安全性与速率档位
    /// </summary>
    public enum ScanSafetyProfile
    {
        Rapid,    // 极速模式：32并发，400ms超时 (办公网/万兆机房)
        Standard, // 标准模式：16并发，800ms超时 (默认推荐)
        OtSafe    // 工控安全温和模式：2并发，1200ms超时，50ms延迟，产线防冲击
    }

    /// <summary>
    /// 网络设备指纹识别结果
    /// </summary>
    public class NetworkDeviceFingerprint
    {
        public string Ip { get; set; } = string.Empty;
        public string Mac { get; set; } = string.Empty;
        public string DeviceType { get; set; } = "网络设备";
        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string DeviceName { get; set; } = string.Empty;
        public string WebUrl { get; set; } = string.Empty;
        public string PortsText { get; set; } = string.Empty;
        public bool IsTerminalPc { get; set; } // 是否为普通电脑/终端（自动过滤标识）
        public int? PageCounter { get; set; }  // 打印机印量
        public string SnmpDescr { get; set; } = string.Empty;
        public string UplinkNeighbor { get; set; } = string.Empty; // LLDP 邻居与端口
        public string ExtraDetails { get; set; } = string.Empty;
    }

    /// <summary>
    /// 网络设备指纹识别引擎：
    /// 结合 端口特征 + SNMP OID + Web Title/Banner + 反向 DNS 深度指纹，
    /// 毫秒级识别 交换机/路由器/网络打印机/防火墙/无线AP/NAS，并自动剔除普通 PC 电脑。
    /// </summary>
    public static class NetworkFingerprintService
    {
        private static readonly HttpClient _httpClient;

        static NetworkFingerprintService()
        {
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 2,
                SslOptions = new System.Net.Security.SslClientAuthenticationOptions
                {
                    // 仅对内网私网/环回设备管理页允许自签名证书，公网目标严格执行证书链校验
                    RemoteCertificateValidationCallback = (sender, _, _, errors) =>
                    {
                        if (errors == System.Net.Security.SslPolicyErrors.None) return true;
                        string? targetHost = (sender as System.Net.Security.SslStream)?.TargetHostName;
                        return IsPrivateLanHost(targetHost);
                    }
                }
            };
            _httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(1500) };
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) ITAssetManager-Scanner/2.0");
        }

        private static bool IsPrivateLanHost(string? host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            if (!IPAddress.TryParse(host, out var ip)) return false;
            if (IPAddress.IsLoopback(ip)) return true;
            byte[] b = ip.GetAddressBytes();
            if (b.Length == 4)
            {
                return b[0] == 10 ||
                       (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                       (b[0] == 192 && b[1] == 168) ||
                       (b[0] == 169 && b[1] == 254);
            }
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal;
        }

        public static async Task<NetworkDeviceFingerprint> IdentifyAsync(
            string ip,
            string? dnsName,
            string? mac,
            bool enableSnmp = true,
            string snmpCommunityPool = "public",
            ScanSafetyProfile profile = ScanSafetyProfile.Standard,
            CancellationToken ct = default,
            bool enableTcpProbe = true)
        {
            var fp = new NetworkDeviceFingerprint
            {
                Ip = ip,
                Mac = mac ?? string.Empty,
                DeviceName = !string.IsNullOrWhiteSpace(dnsName) ? dnsName.Trim() : ip
            };

            // 1. 根据安全档位确定探测端口与超时 (工控温和模式只测 TCP 80/443/9100；SNMP 走 UDP 161，避免误扫 TCP 161 徒增 1.2s 等待)
            int[] probePorts;
            int tcpTimeoutMs;
            if (profile == ScanSafetyProfile.OtSafe)
            {
                probePorts = new[] { 80, 443, 9100 };
                tcpTimeoutMs = 1200;
                await Task.Delay(40, ct).ConfigureAwait(false); // 工业温和延迟平滑
            }
            else if (profile == ScanSafetyProfile.Rapid)
            {
                probePorts = new[] { 80, 443, 9100, 515, 631, 22, 23, 135, 445, 3389, 5555 };
                tcpTimeoutMs = 400;
            }
            else
            {
                probePorts = new[] { 80, 443, 9100, 515, 631, 22, 23, 135, 445, 3389, 5555 };
                tcpTimeoutMs = 800;
            }

            var openPorts = new HashSet<int>();
            if (enableTcpProbe)
            {
                await Task.WhenAll(probePorts.Select(async port =>
                {
                    if (ct.IsCancellationRequested) return;
                    bool open = await AssetDiscoveryService.ProbeTcpPortAsync(ip, port, tcpTimeoutMs, ct).ConfigureAwait(false);
                    if (open)
                    {
                        lock (openPorts) { openPorts.Add(port); }
                    }
                })).ConfigureAwait(false);
            }

            fp.PortsText = string.Join(",", openPorts.OrderBy(p => p));

            // 2. SNMP 深度采集 (支持多凭据池轮询与真实物理 MAC 穿透)
            SnmpDiscoveryResult? snmp = null;
            if (enableSnmp)
            {
                var communities = (snmpCommunityPool ?? "public")
                    .Split(new[] { ',', ';', '|', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(c => c.Trim())
                    .Where(c => !string.IsNullOrEmpty(c))
                    .ToList();
                if (communities.Count == 0) communities.Add("public");

                snmp = await SnmpDiscoveryService.QueryDeviceWithFallbackAsync(ip, communities, tcpTimeoutMs + 200, ct);
                if (snmp != null && snmp.Success)
                {
                    fp.SnmpDescr = snmp.SysDescr;
                    if (!string.IsNullOrWhiteSpace(snmp.SysName)) fp.DeviceName = snmp.SysName;
                    if (snmp.PageCounter.HasValue) fp.PageCounter = snmp.PageCounter;

                    // 关键创新：跨三层路由时，本地 ARP 缺失，采用从目标设备 MIB 中提取的真实物理 MAC 穿透覆盖
                    if ((string.IsNullOrWhiteSpace(fp.Mac) || fp.Mac == "00:00:00:00:00:00") && !string.IsNullOrWhiteSpace(snmp.PhysMac))
                    {
                        fp.Mac = snmp.PhysMac;
                    }

                    // 拓扑发现：记录 LLDP 邻居链路
                    if (!string.IsNullOrWhiteSpace(snmp.UplinkNeighbor))
                    {
                        fp.UplinkNeighbor = snmp.UplinkNeighbor;
                    }
                }
            }

            // 3. Web Title & Banner 探测 (如果 80 或 443 开放)
            string webTitle = string.Empty;
            string webServer = string.Empty;
            if (openPorts.Contains(80) || openPorts.Contains(443))
            {
                string scheme = openPorts.Contains(80) ? "http" : "https";
                int port = openPorts.Contains(80) ? 80 : 443;
                fp.WebUrl = $"{scheme}://{ip}" + (port == 80 || port == 443 ? "" : $":{port}");

                (webTitle, webServer) = await FetchWebInfoAsync(fp.WebUrl, ct);
            }

            // 4. 多维指纹综合判决与分类
            ClassifyDevice(fp, openPorts, snmp, webTitle, webServer, dnsName);

            // 追加 LLDP 邻居信息到特征详情（严禁将 SNMP 凭据/团体字明文写入资产详情导致凭据泄露）
            if (!string.IsNullOrWhiteSpace(fp.UplinkNeighbor))
            {
                fp.ExtraDetails = $"[上联: {fp.UplinkNeighbor}] " + fp.ExtraDetails;
            }
            if (snmp != null && snmp.Success && !string.IsNullOrWhiteSpace(snmp.UsedCommunity) && snmp.UsedCommunity != "public")
            {
                fp.ExtraDetails += " [SNMP凭据: 自定义]";
            }

            return fp;
        }

        public static void ClassifyDevice(
            NetworkDeviceFingerprint fp,
            HashSet<int> ports,
            SnmpDiscoveryResult? snmp,
            string webTitle,
            string webServer,
            string? dnsName)
        {
            string allText = $"{fp.DeviceName} {fp.SnmpDescr} {webTitle} {webServer} {dnsName ?? ""}".ToLowerInvariant();
            string hostUpper = (dnsName ?? fp.DeviceName).ToUpperInvariant();

            // 0. 移动平板电脑 / PDA / 移动手持终端特征判决 (Android / iOS / 联想平板 / 扫码枪等)
            bool hasAdbPort = ports.Contains(5555); // Android ADB 调试端口
            bool hasTabletName = Regex.IsMatch(hostUpper, @"^(LENOVO-TB|LENOVO-TAB|TAB-|PAD-|PDA-|ANDROID-|IPAD-|MATEPAD-|GALAXY-TAB)") ||
                                 hostUpper.Contains("TABLET") || hostUpper.Contains("MATEPAD") || hostUpper.Contains("IPAD");
            bool hasTabletText = Regex.IsMatch(allText, @"(lenovo\s*tb|lenovo\s*tab|matepad|ipad|galaxy\s*tab|xiaomi\s*pad|redmi\s*pad|android|harmonyos|pda\b|手持终端|扫码枪|平板电脑|移动终端)");

            if (hasAdbPort || hasTabletName || hasTabletText)
            {
                fp.DeviceType = "平板电脑";
                fp.IsTerminalPc = true; // 关键：标记为终端设备，开启“自动过滤电脑与终端”时自动剔除！

                if (allText.Contains("lenovo") || hostUpper.Contains("LENOVO")) fp.Brand = "联想 (Lenovo)";
                else if (allText.Contains("huawei") || hostUpper.Contains("MATEPAD")) fp.Brand = "华为 (Huawei)";
                else if (allText.Contains("apple") || hostUpper.Contains("IPAD") || allText.Contains("ios")) fp.Brand = "Apple (iPad)";
                else if (allText.Contains("samsung") || allText.Contains("galaxy")) fp.Brand = "三星 (Samsung)";
                else if (allText.Contains("xiaomi") || allText.Contains("redmi")) fp.Brand = "小米 (Xiaomi)";
                else fp.Brand = "移动平板/PDA";

                if (string.IsNullOrWhiteSpace(fp.Model))
                {
                    fp.Model = CleanWebTitle(webTitle);
                    if (string.IsNullOrWhiteSpace(fp.Model)) fp.Model = fp.DeviceName;
                }

                fp.ExtraDetails = "移动终端设备(平板电脑/PDA扫码枪)，非网络基础设施；请归入终端资产库或MDM管控，避免无线休眠产生脱机误报。";
                return;
            }

            // 1. PC 终端电脑特征综合判定 (Windows RPC 135、RDP 3389、SMB 445、PC 命名规范等)
            bool hasPcDedicatedPorts = ports.Contains(135) || ports.Contains(3389);
            bool hasPcName = Regex.IsMatch(hostUpper, @"^(DESKTOP-|LAPTOP-|PC-|WIN-|NB-|CLIENT-|WORKSTATION-|OFFICE-)") ||
                             Regex.IsMatch(hostUpper, @"-(PC|NB|LAPTOP|WS|CLIENT)$") ||
                             hostUpper.Contains("WORKSTATION") || hostUpper.Contains("DESKTOP") || hostUpper.Contains("LAPTOP");
            bool hasWindowsText = Regex.IsMatch(allText, @"(windows\s*(10|11|7|8|xp|server)?|microsoft-httpapi|microsoft\s*windows|workstation)");

            // 只要有 135(RPC) 或 3389(RDP)，或者 445(SMB)+PC主机名/Windows标识，或者无独立打印端口+PC主机名，即可确认为终端电脑
            bool isTerminalEndpoint = hasPcDedicatedPorts ||
                                      (ports.Contains(445) && (hasPcName || hasWindowsText)) ||
                                      (hasPcName && !ports.Contains(9100) && !ports.Contains(22) && !ports.Contains(23));

            // 2. 独立硬件网络打印机/复合机特征 (RAW 9100、SNMP 印量抄表、专用打印管理Web后台)
            bool hasRawPrintPort = ports.Contains(9100); // 9100 为纯硬件打印机网络端口（JetDirect/RAW），普通PC共享绝不开放
            bool hasSnmpPageCount = fp.PageCounter.HasValue && fp.PageCounter.Value > 0;
            bool hasDedicatedPrinterWeb = Regex.IsMatch(allText, @"(remote ui|centreware|web image monitor|command center rx|syncthru|embedded web server|jetdirect|laserjet\s*web|pagecount)");
            bool hasPrinterMibSnmp = snmp != null && snmp.Success &&
                                     Regex.IsMatch(fp.SnmpDescr.ToLowerInvariant(), @"(laserjet|canon|ricoh|xerox|kyocera|bizhub|pantum|epson|brother)") &&
                                     !fp.SnmpDescr.ToLowerInvariant().Contains("windows");

            bool isDedicatedHardwarePrinter = (hasRawPrintPort || hasSnmpPageCount || hasDedicatedPrinterWeb || hasPrinterMibSnmp) && !hasPcDedicatedPorts;

            // 3. 通用打印特征 (IPP 631, LPD 515, 或包含打印机型号/品牌关键字)
            bool hasSharedPrintPort = ports.Contains(631) || ports.Contains(515);
            bool hasPrinterKeywords = Regex.IsMatch(allText, @"(printer|laserjet|pagewide|officejet|deskjet|designjet|epson|canon|ir-adv|imagerunner|docuprint|apeosport|xerox|brother|dcp-|mfc-|hl-|ricoh|aficio|kyocera|ecosys|taskalfa|pantum|bizhub|konica minolta|fuji xerox|打印机|复合机)");
            bool hasAnyPrintSignal = isDedicatedHardwarePrinter || hasRawPrintPort || hasSharedPrintPort || hasPrinterKeywords;

            // A. PC 宿主挂靠共享打印机判定 (拥有 PC 终端特征，但同时开启了打印共享或包含打印关键词)
            if (isTerminalEndpoint && hasAnyPrintSignal && !isDedicatedHardwarePrinter)
            {
                fp.DeviceType = "PC共享打印机";
                fp.IsTerminalPc = true; // 关键：标记为终端PC，自动被“仅扫描网络设备与打印机 (自动过滤电脑)”排除！
                ExtractPrinterBrandModel(fp, allText, webTitle, snmp);
                if (string.IsNullOrWhiteSpace(fp.Brand) || fp.Brand == "网络打印机")
                {
                    fp.Brand = "PC挂靠共享";
                }
                else if (!fp.Brand.Contains("PC宿主"))
                {
                    fp.Brand = $"{fp.Brand}(PC宿主)";
                }

                if (string.IsNullOrWhiteSpace(fp.Model))
                {
                    fp.Model = $"USB共享端 ({fp.DeviceName})";
                }
                fp.ExtraDetails = "宿主为个人办公PC(挂靠USB共享打印机)，非独立网络设备；员工关机将导致打印中断，存在内网横向暴露风险，建议加装硬件打印服务器盒子。";
                return;
            }

            // B. 纯 PC 终端电脑判定 (自动过滤)
            if (isTerminalEndpoint && !isDedicatedHardwarePrinter)
            {
                fp.DeviceType = "终端电脑";
                fp.IsTerminalPc = true;
                fp.Brand = "PC终端";
                fp.ExtraDetails = "个人办公电脑/工作站，非网络设备";
                return;
            }

            // C. 独立硬件网络打印机/数码复合机判定
            if (isDedicatedHardwarePrinter || hasAnyPrintSignal)
            {
                fp.DeviceType = "网络打印机";
                fp.IsTerminalPc = false;
                ExtractPrinterBrandModel(fp, allText, webTitle, snmp);
                return;
            }

            // D. 核心路由 / 交换机 / 防火墙 / 无线控制器 (AC) / 无线 AP / NAS 判定
            bool isSwitchOrRouterOrWireless = ports.Contains(23) || ports.Contains(22) ||
                Regex.IsMatch(allText, @"(h3c|huawei|vrp|ruijie|rg-s|cisco|catalyst|tp-link|tenda|mikrotik|routeros|sangfor|fortinet|fortigate|juniper|aruba|ubiquiti|unifi|d-link|zte|锐捷|华为|华三|交换机|路由器|防火墙|网关|无线|控制器|access point|ac\d{3,}|wac|airengine)");

            if (isSwitchOrRouterOrWireless)
            {
                fp.IsTerminalPc = false;

                // 1) 无线控制器 (AC)
                if (Regex.IsMatch(allText, @"(ac\d{3,}|wac\d+|wireless controller|access controller|无线控制器|无线ac|wx\d{3,}|air-ct|mobility controller|aruba-mc|capwap controller)"))
                {
                    fp.DeviceType = "无线控制器(AC)";
                    fp.ExtraDetails = "企业级无线网络核心控制器(AC)，集中负责全网瘦AP漫游调度、射频优化与认证管理。";
                }
                // 2) 无线 AP (瘦AP/胖AP — 增加词边界防误将 LDAP01/SNAP01 等服务器识别为 AP)
                else if (Regex.IsMatch(allText, @"(\bap\d+|\baccess point\b|airengine|\bwa\d+\b|\bwap\b|无线ap|吸顶ap|fit-ap|fat-ap|\bunifi\b|\beap\d*)"))
                {
                    fp.DeviceType = "无线AP";
                    fp.ExtraDetails = "无线接入点(瘦AP)，通常由AC无线控制器集中调优与配置管理；建议与核心AC关联纳管。";
                }
                // 3) 防火墙（添加词边界防 leaf-01 误匹配 af-）
                else if (Regex.IsMatch(allText, @"(\bfirewall\b|fortigate|\busg\d*|\baf-\d*|sangfor|防火墙|防毒墙)"))
                {
                    fp.DeviceType = "防火墙";
                    fp.ExtraDetails = "企业边界网络安全防护与网关设备。";
                }
                // 4) 网络存储 NAS（添加词边界防 panasonic 误匹配 nas）
                else if (Regex.IsMatch(allText, @"(synology|diskstation|qnap|truenas|\bnas\b|powervault|\bme[45]\d{3}|oceanstor|netapp|网络存储|存储阵列)"))
                {
                    fp.DeviceType = "网络存储";
                    fp.ExtraDetails = "企业级网络附加存储设备(NAS)。";
                }
                // 5) 路由器（添加词边界防 server01 / printer01 误匹配 er\d+，防 port-01 误匹配 rt-）
                else if (Regex.IsMatch(allText, @"(\brouter\b|\bar[123]\d+|\ber\d+|\brt-|路由器|网关|\bgateway\b)"))
                {
                    fp.DeviceType = "路由器";
                    fp.ExtraDetails = "企业级网络核心/汇聚路由网关设备。";
                }
                // 6) 交换机
                else
                {
                    fp.DeviceType = "交换机";
                    fp.ExtraDetails = "企业级网络核心/汇聚或二层接入交换机。";
                }

                ExtractNetworkBrandModel(fp, allText, webTitle, snmp);
                return;
            }

            // E. 默认兜底
            fp.DeviceType = ports.Contains(80) || ports.Contains(443) ? "网络设备" : "其他设备";
            fp.IsTerminalPc = false;
        }

        private static void ExtractPrinterBrandModel(NetworkDeviceFingerprint fp, string allText, string webTitle, SnmpDiscoveryResult? snmp)
        {
            if (Regex.IsMatch(allText, @"\bhp\b") || allText.Contains("hewlett-packard") || allText.Contains("laserjet")) fp.Brand = "惠普 (HP)";
            else if (allText.Contains("canon") || allText.Contains("imagerunner")) fp.Brand = "佳能 (Canon)";
            else if (allText.Contains("epson") || allText.Contains("ecotank")) fp.Brand = "爱普生 (Epson)";
            else if (allText.Contains("xerox") || allText.Contains("docuprint") || allText.Contains("apeosport")) fp.Brand = "富士施乐 (Fuji Xerox)";
            else if (allText.Contains("brother")) fp.Brand = "兄弟 (Brother)";
            else if (allText.Contains("ricoh") || allText.Contains("aficio")) fp.Brand = "理光 (Ricoh)";
            else if (allText.Contains("kyocera") || allText.Contains("ecosys") || allText.Contains("taskalfa")) fp.Brand = "京瓷 (Kyocera)";
            else if (allText.Contains("pantum")) fp.Brand = "奔图 (Pantum)";
            else if (allText.Contains("konica") || allText.Contains("bizhub")) fp.Brand = "柯尼卡美能达";
            else fp.Brand = "网络打印机";

            if (!string.IsNullOrWhiteSpace(webTitle) && webTitle.Length < 60)
            {
                fp.Model = CleanWebTitle(webTitle);
            }
            else if (!string.IsNullOrWhiteSpace(snmp?.SysDescr))
            {
                fp.Model = snmp.SysDescr.Split(';').FirstOrDefault()?.Trim() ?? string.Empty;
                if (fp.Model.Length > 50) fp.Model = fp.Model.Substring(0, 50);
            }

            if (fp.PageCounter.HasValue && fp.PageCounter.Value > 0)
            {
                fp.ExtraDetails = $"总印量: {fp.PageCounter.Value} 张";
            }
        }

        private static void ExtractNetworkBrandModel(NetworkDeviceFingerprint fp, string allText, string webTitle, SnmpDiscoveryResult? snmp)
        {
            if (allText.Contains("h3c")) fp.Brand = "华三 (H3C)";
            else if (allText.Contains("huawei") || allText.Contains("vrp") || allText.Contains("airengine")) fp.Brand = "华为 (Huawei)";
            else if (allText.Contains("ruijie") || allText.Contains("rg-")) fp.Brand = "锐捷 (Ruijie)";
            else if (allText.Contains("cisco") || allText.Contains("catalyst") || allText.Contains("air-ct")) fp.Brand = "思科 (Cisco)";
            else if (allText.Contains("aruba")) fp.Brand = "Aruba (HPE)";
            else if (allText.Contains("ubiquiti") || allText.Contains("unifi")) fp.Brand = "Ubiquiti (UniFi)";
            else if (allText.Contains("tp-link")) fp.Brand = "普联 (TP-Link)";
            else if (allText.Contains("mikrotik") || allText.Contains("routeros")) fp.Brand = "MikroTik";
            else if (allText.Contains("sangfor")) fp.Brand = "深信服 (Sangfor)";
            else if (allText.Contains("fortinet") || allText.Contains("fortigate")) fp.Brand = "飞塔 (Fortinet)";
            else if (allText.Contains("juniper")) fp.Brand = "瞻博 (Juniper)";
            else if (allText.Contains("d-link")) fp.Brand = "友讯 (D-Link)";
            else if (allText.Contains("zte")) fp.Brand = "中兴 (ZTE)";
            else fp.Brand = "网络设备";

            if (!string.IsNullOrWhiteSpace(webTitle) && webTitle.Length < 60)
            {
                fp.Model = CleanWebTitle(webTitle);
            }
            else if (!string.IsNullOrWhiteSpace(snmp?.SysDescr))
            {
                fp.Model = snmp.SysDescr.Split(new[] { "\r", "\n", "," }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "";
                if (fp.Model.Length > 50) fp.Model = fp.Model.Substring(0, 50);
            }
        }

        private static async Task<(string Title, string Server)> FetchWebInfoAsync(string url, CancellationToken ct)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(1500);

                using var response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
                string server = response.Headers.Server?.ToString() ?? string.Empty;

                // 循环读前 8KB HTML 解析 Title（兼容分片 TCP 包与国产设备 GBK/GB2312 编码）
                using var stream = await response.Content.ReadAsStreamAsync(cts.Token).ConfigureAwait(false);
                byte[] buf = new byte[8192];
                int totalRead = 0;
                while (totalRead < buf.Length)
                {
                    int n = await stream.ReadAsync(buf, totalRead, buf.Length - totalRead, cts.Token).ConfigureAwait(false);
                    if (n <= 0) break;
                    totalRead += n;
                    if (totalRead >= 16 && Encoding.ASCII.GetString(buf, 0, totalRead).Contains("</title>", StringComparison.OrdinalIgnoreCase))
                    {
                        break;
                    }
                }

                Encoding encoding = Encoding.UTF8;
                string? charSet = response.Content.Headers.ContentType?.CharSet?.Trim('"', ' ');
                if (!string.IsNullOrWhiteSpace(charSet))
                {
                    try
                    {
                        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                        encoding = Encoding.GetEncoding(charSet);
                    }
                    catch { encoding = Encoding.UTF8; }
                }
                else
                {
                    string asciiProbe = Encoding.ASCII.GetString(buf, 0, totalRead);
                    if (asciiProbe.Contains("charset=gb", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                            encoding = Encoding.GetEncoding("gbk");
                        }
                        catch { }
                    }
                }

                string html = encoding.GetString(buf, 0, totalRead);

                var m = Regex.Match(html, @"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                string title = m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value).Trim() : string.Empty;

                return (title, server);
            }
            catch
            {
                return (string.Empty, string.Empty);
            }
        }

        private static string CleanWebTitle(string title)
        {
            return title.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ")
                        .Replace("Log In", "").Replace("Login", "").Replace("Web Management", "")
                        .Replace("登录", "").Replace("管理系统", "").Trim();
        }
    }
}
