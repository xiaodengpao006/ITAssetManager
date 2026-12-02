using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// SNMP 采集结果数据包
    /// </summary>
    public class SnmpDiscoveryResult
    {
        public bool Success { get; set; }
        public string SysDescr { get; set; } = string.Empty;
        public string SysName { get; set; } = string.Empty;
        public string SysLocation { get; set; } = string.Empty;
        public string SysContact { get; set; } = string.Empty;
        public string SysUpTime { get; set; } = string.Empty;
        public int? PageCounter { get; set; } // 打印机总印量
        public string PhysMac { get; set; } = string.Empty; // 真实物理网卡 MAC 地址 (穿透三层路由)
        public string UplinkNeighbor { get; set; } = string.Empty; // LLDP 邻居设备与端口
        public string UsedCommunity { get; set; } = string.Empty; // 命中的 SNMP 凭据
        public string ErrorMessage { get; set; } = string.Empty;
    }

    /// <summary>
    /// 轻量级纯 C# SNMP v1/v2c 采集服务（零第三方依赖、高性能异步 UDP）：
    /// 用于交换机、路由器、防火墙、网络打印机等无 Agent 设备的资产指纹与状态采集。
    /// </summary>
    public static class SnmpDiscoveryService
    {
        public const string OidSysDescr = "1.3.6.1.2.1.1.1.0";
        public const string OidSysUpTime = "1.3.6.1.2.1.1.3.0";
        public const string OidSysContact = "1.3.6.1.2.1.1.4.0";
        public const string OidSysName = "1.3.6.1.2.1.1.5.0";
        public const string OidSysLocation = "1.3.6.1.2.1.1.6.0";
        public const string OidPrtPageCounter = "1.3.6.1.2.1.43.10.2.1.4.1.1"; // 打印机生命周期打印总张数

        // MIB-II 网卡物理 MAC OID (解决跨三层路由 ARP 缺失痛点)
        public const string OidIfPhysAddress1 = "1.3.6.1.2.1.2.2.1.6.1";
        public const string OidIfPhysAddress2 = "1.3.6.1.2.1.2.2.1.6.2";

        // IEEE 802.1AB LLDP-MIB 邻居发现 OID
        public const string OidLldpSysName = "1.0.8802.1.1.2.1.4.1.1.9.0.1.1";
        public const string OidLldpPortId = "1.0.8802.1.1.2.1.4.1.1.7.0.1.1";

        /// <summary>
        /// 针对凭据字典池自动轮询探测目标（按优先顺序依次尝试凭据，成功即止）
        /// </summary>
        public static Task<SnmpDiscoveryResult> QueryDeviceWithFallbackAsync(
            string ip,
            string communityPoolString,
            int timeoutMs = 1000,
            CancellationToken ct = default)
        {
            var list = (communityPoolString ?? "public")
                .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return QueryDeviceWithFallbackAsync(ip, list, timeoutMs, ct);
        }

        /// <summary>
        /// 针对凭据字典池自动轮询探测目标（按优先顺序依次尝试凭据，成功即止）
        /// </summary>
        public static async Task<SnmpDiscoveryResult> QueryDeviceWithFallbackAsync(
            string ip,
            IEnumerable<string> communities,
            int timeoutMs = 1000,
            CancellationToken ct = default)
        {
            var lastResult = new SnmpDiscoveryResult { ErrorMessage = "未提供有效 SNMP 凭据" };
            foreach (var rawComm in communities)
            {
                if (ct.IsCancellationRequested) break;
                string comm = rawComm?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(comm)) continue;

                var res = await QueryDeviceAsync(ip, comm, timeoutMs, ct);
                if (res != null && res.Success)
                {
                    res.UsedCommunity = comm;
                    return res;
                }
                if (res != null) lastResult = res;
            }
            return lastResult;
        }

        /// <summary>
        /// 针对单个目标 IP 进行 SNMP 深度资产采集（带超时与异常保护）
        /// </summary>
        public static async Task<SnmpDiscoveryResult> QueryDeviceAsync(string ip, string community = "public", int timeoutMs = 1200, CancellationToken ct = default)
        {
            var result = new SnmpDiscoveryResult();
            if (!IPAddress.TryParse(ip, out IPAddress? targetIp) || targetIp == null ||
                targetIp.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            {
                result.ErrorMessage = "无效的目标 IPv4 地址";
                return result;
            }

            if (string.IsNullOrWhiteSpace(community)) community = "public";

            try
            {
                using var client = new UdpClient();
                client.Client.ReceiveTimeout = timeoutMs;
                client.Client.SendTimeout = timeoutMs;
                client.Connect(targetIp, 161);

                // 1) 查询基本系统信息 (sysDescr / sysName / sysLocation / sysContact / sysUpTime)
                string? descr = await GetOidValueAsync(client, community, OidSysDescr, timeoutMs, ct);
                if (descr != null)
                {
                    result.Success = true;
                    result.UsedCommunity = community;
                    result.SysDescr = CleanString(descr);
                    result.SysName = CleanString(await GetOidValueAsync(client, community, OidSysName, timeoutMs, ct) ?? string.Empty);
                    result.SysLocation = CleanString(await GetOidValueAsync(client, community, OidSysLocation, timeoutMs, ct) ?? string.Empty);
                    result.SysContact = CleanString(await GetOidValueAsync(client, community, OidSysContact, timeoutMs, ct) ?? string.Empty);
                    result.SysUpTime = CleanString(await GetOidValueAsync(client, community, OidSysUpTime, timeoutMs, ct) ?? string.Empty);

                    // 2) 打印机专属 OID：尝试提取已打印总张数
                    string? pageCountStr = await GetOidValueAsync(client, community, OidPrtPageCounter, timeoutMs, ct);
                    if (int.TryParse(pageCountStr, out int pages) && pages >= 0)
                    {
                        result.PageCounter = pages;
                    }

                    // 3) 跨三层物理网卡真实 MAC 穿透提取 (MIB-II ifPhysAddress)
                    byte[]? macBytes = await GetOidRawBytesAsync(client, community, OidIfPhysAddress1, timeoutMs, ct);
                    if (macBytes == null || macBytes.Length != 6)
                    {
                        macBytes = await GetOidRawBytesAsync(client, community, OidIfPhysAddress2, timeoutMs, ct);
                    }
                    if (macBytes != null && macBytes.Length == 6)
                    {
                        result.PhysMac = BitConverter.ToString(macBytes).Replace('-', ':');
                    }

                    // 4) LLDP 上联拓扑发现 (IEEE 802.1AB LLDP-MIB)
                    string? lldpSys = await GetOidValueAsync(client, community, OidLldpSysName, timeoutMs, ct);
                    string? lldpPort = await GetOidValueAsync(client, community, OidLldpPortId, timeoutMs, ct);
                    if (!string.IsNullOrWhiteSpace(lldpSys))
                    {
                        result.UplinkNeighbor = !string.IsNullOrWhiteSpace(lldpPort)
                            ? $"{CleanString(lldpSys)} [{CleanString(lldpPort)}]"
                            : CleanString(lldpSys);
                    }
                }
                else
                {
                    result.ErrorMessage = "目标未响应 SNMP 请求（可能未开启 SNMP 或团体名不匹配）";
                }
            }
            catch (Exception ex)
            {
                result.ErrorMessage = ex.Message;
            }

            return result;
        }

        private static async Task<string?> GetOidValueAsync(UdpClient client, string community, string oid, int timeoutMs, CancellationToken ct)
        {
            try
            {
                byte[] request = BuildSnmpGetRequest(community, oid, 1);
                await client.SendAsync(request, request.Length);

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeoutMs);

                Task<UdpReceiveResult> receiveTask = client.ReceiveAsync(cts.Token).AsTask();
                Task completed = await Task.WhenAny(receiveTask, Task.Delay(timeoutMs, cts.Token)).ConfigureAwait(false);

                if (completed == receiveTask)
                {
                    var res = await receiveTask.ConfigureAwait(false);
                    return ParseSnmpValue(res.Buffer);
                }
            }
            catch
            {
                // 超时或协议异常返回 null
            }
            return null;
        }

        private static async Task<byte[]?> GetOidRawBytesAsync(UdpClient client, string community, string oid, int timeoutMs, CancellationToken ct)
        {
            try
            {
                byte[] request = BuildSnmpGetRequest(community, oid, 2);
                await client.SendAsync(request, request.Length);

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeoutMs);

                Task<UdpReceiveResult> receiveTask = client.ReceiveAsync(cts.Token).AsTask();
                Task completed = await Task.WhenAny(receiveTask, Task.Delay(timeoutMs, cts.Token)).ConfigureAwait(false);

                if (completed == receiveTask)
                {
                    var res = await receiveTask.ConfigureAwait(false);
                    return ExtractRawBytesFromPdu(res.Buffer);
                }
            }
            catch
            {
            }
            return null;
        }

        public static byte[]? ExtractRawBytesFromPdu(byte[] buffer)
        {
            if (buffer == null || buffer.Length < 10) return null;
            try
            {
                int pduIndex = -1;
                for (int i = 0; i < buffer.Length - 1; i++)
                {
                    if (buffer[i] == 0xA2) { pduIndex = i; break; }
                }
                if (pduIndex < 0) return null;

                int idx = pduIndex + 1;
                idx = SkipLength(buffer, idx);
                if (idx < buffer.Length && buffer[idx] == 0x02) { idx += 2 + buffer[idx + 1]; }
                if (idx < buffer.Length && buffer[idx] == 0x02) { idx += 2 + buffer[idx + 1]; }
                if (idx < buffer.Length && buffer[idx] == 0x02) { idx += 2 + buffer[idx + 1]; }

                if (idx >= buffer.Length || buffer[idx] != 0x30) return null;
                idx = SkipLength(buffer, idx + 1);
                if (idx >= buffer.Length || buffer[idx] != 0x30) return null;
                idx = SkipLength(buffer, idx + 1);
                if (idx >= buffer.Length || buffer[idx] != 0x06) return null;
                idx = SkipLength(buffer, idx + 1);
                idx += buffer[idx - 1];

                if (idx >= buffer.Length) return null;
                byte valueTag = buffer[idx++];
                int valueLen = 0;
                if (idx < buffer.Length)
                {
                    if ((buffer[idx] & 0x80) == 0) valueLen = buffer[idx++];
                    else
                    {
                        int numOctets = buffer[idx++] & 0x7F;
                        for (int k = 0; k < numOctets && idx < buffer.Length; k++)
                        {
                            valueLen = (valueLen << 8) | buffer[idx++];
                        }
                    }
                }
                if (idx + valueLen > buffer.Length) valueLen = buffer.Length - idx;
                if (valueLen <= 0) return null;

                byte[] outBytes = new byte[valueLen];
                Array.Copy(buffer, idx, outBytes, 0, valueLen);
                return outBytes;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 构造 SNMP v2c GetRequest 报文（标准 ASN.1 BER 编码）
        /// </summary>
        public static byte[] BuildSnmpGetRequest(string community, string oid, int reqId)
        {
            byte[] commBytes = Encoding.ASCII.GetBytes(community);
            byte[] oidBytes = EncodeOid(oid);

            // VarBind: SEQUENCE { OID, NULL }
            List<byte> varBind = new List<byte>();
            varBind.Add(0x06); // OID tag
            varBind.Add((byte)oidBytes.Length);
            varBind.AddRange(oidBytes);
            varBind.Add(0x05); // NULL tag
            varBind.Add(0x00); // length 0

            // VarBindList: SEQUENCE { VarBind }
            byte[] varBindSeq = WrapSequence(varBind.ToArray());
            byte[] varBindList = WrapSequence(varBindSeq);

            // PDU: GetRequest-PDU [0] (0xA0) { RequestID, ErrorStatus(0), ErrorIndex(0), VarBindList }
            List<byte> pduContent = new List<byte>();
            // Request ID (INTEGER)
            pduContent.Add(0x02);
            pduContent.Add(0x04);
            pduContent.AddRange(BitConverter.GetBytes(IPAddress.HostToNetworkOrder(reqId)));
            // Error Status (INTEGER 0)
            pduContent.Add(0x02); pduContent.Add(0x01); pduContent.Add(0x00);
            // Error Index (INTEGER 0)
            pduContent.Add(0x02); pduContent.Add(0x01); pduContent.Add(0x00);
            pduContent.AddRange(varBindList);

            byte[] pdu = WrapTag(0xA0, pduContent.ToArray());

            // SNMP Message: SEQUENCE { version(v2c=1), community, PDU }
            List<byte> msgContent = new List<byte>();
            // Version: INTEGER 1 (v2c)
            msgContent.Add(0x02); msgContent.Add(0x01); msgContent.Add(0x01);
            // Community: OCTET STRING（走通用 BER 长度编码，兼容 >= 128 字节团体字）
            msgContent.AddRange(WrapTag(0x04, commBytes));
            msgContent.AddRange(pdu);

            return WrapSequence(msgContent.ToArray());
        }

        private static byte[] EncodeOid(string oid)
        {
            string[] parts = oid.Trim().Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) return Array.Empty<byte>();

            List<byte> bytes = new List<byte>();
            // 40 * X + Y for first two nodes
            int first = int.Parse(parts[0]);
            int second = int.Parse(parts[1]);
            bytes.Add((byte)(first * 40 + second));

            for (int i = 2; i < parts.Length; i++)
            {
                long val = long.Parse(parts[i]);
                if (val < 128)
                {
                    bytes.Add((byte)val);
                }
                else
                {
                    List<byte> sub = new List<byte>();
                    while (val > 0)
                    {
                        sub.Insert(0, (byte)((val & 0x7F) | 0x80));
                        val >>= 7;
                    }
                    sub[sub.Count - 1] &= 0x7F; // Last byte highest bit is 0
                    bytes.AddRange(sub);
                }
            }
            return bytes.ToArray();
        }

        private static byte[] WrapSequence(byte[] data) => WrapTag(0x30, data);

        private static byte[] WrapTag(byte tag, byte[] data)
        {
            List<byte> res = new List<byte> { tag };
            if (data.Length < 128)
            {
                res.Add((byte)data.Length);
            }
            else if (data.Length < 256)
            {
                res.Add(0x81);
                res.Add((byte)data.Length);
            }
            else
            {
                res.Add(0x82);
                res.Add((byte)(data.Length >> 8));
                res.Add((byte)(data.Length & 0xFF));
            }
            res.AddRange(data);
            return res.ToArray();
        }

        /// <summary>
        /// 从 SNMP Response 报文中提取 VarBind 的值（支持 OCTET STRING、INTEGER、TimeTicks、Counter 等）
        /// </summary>
        public static string? ParseSnmpValue(byte[] buffer)
        {
            if (buffer == null || buffer.Length < 10) return null;
            try
            {
                // 查找 VarBind 响应数据区
                int pduIndex = -1;
                for (int i = 0; i < buffer.Length - 1; i++)
                {
                    if (buffer[i] == 0xA2) // GetResponse PDU tag
                    {
                        pduIndex = i;
                        break;
                    }
                }
                if (pduIndex < 0) return null;

                // 跳过 PDU 头部定位到 VarBindList
                int idx = pduIndex + 1;
                idx = SkipLength(buffer, idx);
                // 跳过 RequestID
                if (idx < buffer.Length && buffer[idx] == 0x02) { idx += 2 + buffer[idx + 1]; }
                // 跳过 ErrorStatus
                if (idx < buffer.Length && buffer[idx] == 0x02) { idx += 2 + buffer[idx + 1]; }
                // 跳过 ErrorIndex
                if (idx < buffer.Length && buffer[idx] == 0x02) { idx += 2 + buffer[idx + 1]; }

                // VarBindList -> VarBind -> OID -> Value
                if (idx >= buffer.Length || buffer[idx] != 0x30) return null;
                idx = SkipLength(buffer, idx + 1); // inside VarBindList
                if (idx >= buffer.Length || buffer[idx] != 0x30) return null;
                idx = SkipLength(buffer, idx + 1); // inside VarBind
                if (idx >= buffer.Length || buffer[idx] != 0x06) return null;
                idx = SkipLength(buffer, idx + 1); // skip OID tag & len
                idx += buffer[idx - 1]; // skip OID bytes

                if (idx >= buffer.Length) return null;

                byte valueTag = buffer[idx++];
                int valueLen = 0;
                if (idx < buffer.Length)
                {
                    if ((buffer[idx] & 0x80) == 0)
                    {
                        valueLen = buffer[idx++];
                    }
                    else
                    {
                        int numOctets = buffer[idx++] & 0x7F;
                        for (int k = 0; k < numOctets && idx < buffer.Length; k++)
                        {
                            valueLen = (valueLen << 8) | buffer[idx++];
                        }
                    }
                }

                if (idx + valueLen > buffer.Length) valueLen = buffer.Length - idx;
                if (valueLen <= 0) return string.Empty;

                // OCTET STRING (0x04)
                if (valueTag == 0x04)
                {
                    return Encoding.UTF8.GetString(buffer, idx, valueLen);
                }
                // INTEGER (0x02), Counter32 (0x41), Gauge32 (0x42), TimeTicks (0x43), Counter64 (0x46)
                if (valueTag == 0x02 || valueTag == 0x41 || valueTag == 0x42 || valueTag == 0x43 || valueTag == 0x46)
                {
                    long val = 0;
                    for (int i = 0; i < valueLen; i++)
                    {
                        val = (val << 8) | buffer[idx + i];
                    }
                    return val.ToString();
                }

                return Encoding.ASCII.GetString(buffer, idx, valueLen);
            }
            catch
            {
                return null;
            }
        }

        private static int SkipLength(byte[] buffer, int offset)
        {
            if (offset >= buffer.Length) return offset;
            if ((buffer[offset] & 0x80) == 0) return offset + 1;
            int num = buffer[offset] & 0x7F;
            return offset + 1 + num;
        }

        private static string CleanString(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            return input.Replace("\r", " ").Replace("\n", " ").Trim();
        }
    }
}