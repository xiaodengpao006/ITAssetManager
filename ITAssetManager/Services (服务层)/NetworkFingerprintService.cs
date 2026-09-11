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
        public string ExtraDetails { get; set; } = string.Empty;
    }

    /// <summary>
    /// 智能网络设备指纹识别引擎：
    /// 结合 端口特征 + SNMP OID + Web Title/Banner + 反向 DNS 深度指纹，
    /// 毫秒级识别 交换机/路由器/网络打印机/防火墙/无线AP/NAS，并自动剔除普通 PC 电脑。
    /// </summary>
    public static class NetworkFingerprintService
    {
        private static readonly HttpClient _httpClient;

        static NetworkFingerprintService()
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, _, _, _) => true, // 忽略自签名证书
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 2
            };
            _httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(1500) };
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) ITAssetManager-Scanner/2.0");
        }

        public static async Task<NetworkDeviceFingerprint> IdentifyAsync(
            string ip,
            string? dnsName,
            string? mac,
            bool enableSnmp = true,
            string snmpCommunity = "public",
            CancellationToken ct = default)
        {
            var fp = new NetworkDeviceFingerprint
            {
                Ip = ip,
                Mac = mac ?? string.Empty,
                DeviceName = !string.IsNullOrWhiteSpace(dnsName) ? dnsName.Trim() : ip
            };

            // 1. 并发端口探测 (打印机 9100/515/631; 管理 22/23/80/443/161; 电脑 135/445/3389)
            int[] probePorts = { 80, 443, 9100, 515, 631, 22, 23, 135, 445, 3389 };
            var openPorts = new HashSet<int>();

            await Task.WhenAll(probePorts.Select(async port =>
            {
                if (ct.IsCancellationRequested) return;
                bool open = await AssetDiscoveryService.ProbeTcpPortAsync(ip, port, 800, ct).ConfigureAwait(false);
                if (open)
                {
                    lock (openPorts) { openPorts.Add(port); }
                }
            }));

            fp.PortsText = string.Join(",", openPorts.OrderBy(p => p));

            // 2. SNMP 深度采集 (如果启用)
            SnmpDiscoveryResult? snmp = null;
            if (enableSnmp)
            {
                snmp = await SnmpDiscoveryService.QueryDeviceAsync(ip, snmpCommunity, 1000, ct);
                if (snmp != null && snmp.Success)
                {
                    fp.SnmpDescr = snmp.SysDescr;
                    if (!string.IsNullOrWhiteSpace(snmp.SysName)) fp.DeviceName = snmp.SysName;
                    if (snmp.PageCounter.HasValue) fp.PageCounter = snmp.PageCounter;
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

            return fp;
        }

        private static void ClassifyDevice(
            NetworkDeviceFingerprint fp,
            HashSet<int> ports,
            SnmpDiscoveryResult? snmp,
            string webTitle,
            string webServer,
            string? dnsName)
        {
            string allText = $"{fp.DeviceName} {fp.SnmpDescr} {webTitle} {webServer} {dnsName ?? ""}".ToLowerInvariant();

            // A. 打印机判定（RAW 9100 / LPD 515 / IPP 631 开放，或标题/SNMP 含打印机品牌）
            bool hasPrintPort = ports.Contains(9100) || ports.Contains(515) || ports.Contains(631);
            bool isPrinter = hasPrintPort ||
                Regex.IsMatch(allText, @"(printer|laserjet|pagewide|officejet|deskjet|designjet|epson|canon|ir-adv|imagerunner|docuprint|apeosport|xerox|brother|dcp-|mfc-|hl-|ricoh|aficio|kyocera|ecosys|taskalfa|pantum|bizhub|konica minolta|fuji xerox|打印机|复合机)");

            if (isPrinter)
            {
                fp.DeviceType = "打印机";
                fp.IsTerminalPc = false;
                ExtractPrinterBrandModel(fp, allText, webTitle, snmp);
                return;
            }

            // B. 交换机 / 路由器 / 防火墙 / 无线 AP / NAS 判定
            bool isSwitchOrRouter = ports.Contains(23) || ports.Contains(22) ||
                Regex.IsMatch(allText, @"(h3c|huawei|vrp|ruijie|rg-s|cisco|catalyst|tp-link|tenda|mikrotik|routeros|sangfor|fortinet|fortigate|juniper|aruba|ubiquiti|unifi|d-link|zte|锐捷|华为|华三|交换机|路由器|防火墙|网关)");

            if (isSwitchOrRouter)
            {
                fp.IsTerminalPc = false;

                if (Regex.IsMatch(allText, @"(firewall|fortigate|usg|af-|sangfor|防火墙|防毒墙)"))
                {
                    fp.DeviceType = "防火墙";
                }
                else if (Regex.IsMatch(allText, @"(ap|access point|airengine|wa\d+|wap|无线ap|吸顶ap)"))
                {
                    fp.DeviceType = "无线AP";
                }
                else if (Regex.IsMatch(allText, @"(synology|diskstation|qnap|truenas|nas|网络存储)"))
                {
                    fp.DeviceType = "网络存储";
                }
                else if (Regex.IsMatch(allText, @"(router|ar1|ar2|ar3|er\d+|rt-|路由器|网关|gateway)"))
                {
                    fp.DeviceType = "路由器";
                }
                else
                {
                    fp.DeviceType = "交换机";
                }

                ExtractNetworkBrandModel(fp, allText, webTitle, snmp);
                return;
            }

            // C. 终端电脑 / PC / 移动设备过滤判定
            bool hasPcPorts = ports.Contains(135) || ports.Contains(445) || ports.Contains(3389);
            string hostCheck = (dnsName ?? fp.DeviceName).ToUpperInvariant();
            bool hasPcName = hostCheck.StartsWith("DESKTOP-") || hostCheck.StartsWith("LAPTOP-") ||
                             hostCheck.StartsWith("PC-") || hostCheck.StartsWith("WIN-") ||
                             hostCheck.EndsWith("-PC") || hostCheck.Contains("WORKSTATION");

            if (hasPcPorts || hasPcName)
            {
                fp.DeviceType = "终端电脑(过滤)";
                fp.IsTerminalPc = true;
                fp.Brand = "PC终端";
                return;
            }

            // D. 默认兜底
            fp.DeviceType = ports.Contains(80) || ports.Contains(443) ? "网络设备" : "其他设备";
            fp.IsTerminalPc = false;
        }

        private static void ExtractPrinterBrandModel(NetworkDeviceFingerprint fp, string allText, string webTitle, SnmpDiscoveryResult? snmp)
        {
            if (allText.Contains("hp") || allText.Contains("hewlett-packard") || allText.Contains("laserjet")) fp.Brand = "惠普 (HP)";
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
            else if (allText.Contains("huawei") || allText.Contains("vrp")) fp.Brand = "华为 (Huawei)";
            else if (allText.Contains("ruijie") || allText.Contains("rg-")) fp.Brand = "锐捷 (Ruijie)";
            else if (allText.Contains("cisco") || allText.Contains("catalyst")) fp.Brand = "思科 (Cisco)";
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

                var response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                string server = response.Headers.Server?.ToString() ?? string.Empty;

                // 读前 8KB HTML 解析 Title
                using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
                byte[] buf = new byte[8192];
                int read = await stream.ReadAsync(buf, 0, buf.Length, cts.Token);
                string html = Encoding.UTF8.GetString(buf, 0, read);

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