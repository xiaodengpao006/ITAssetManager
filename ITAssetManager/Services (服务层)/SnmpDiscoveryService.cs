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

        private static int _requestIdSeed = 1000;

        private static int NextRequestId() => Interlocked.Increment(ref _requestIdSeed) & 0x7FFFFFFF;

        private static async Task<string?> GetOidValueAsync(UdpClient client, string community, string oid, int timeoutMs, CancellationToken ct)
        {
            try
            {
                int reqId = NextRequestId();
                byte[] request = BuildSnmpGetRequest(community, oid, reqId);
                await client.SendAsync(request, request.Length).ConfigureAwait(false);

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeoutMs);

                // 最多读取 3 个包，丢弃过期延迟的旧 RequestID 响应，杜绝跨 OID 串包
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    var res = await client.ReceiveAsync(cts.Token).ConfigureAwait(false);
                    if (TryExtractVarBind(res.Buffer, reqId, out byte valueTag, out int offset, out int length))
                    {
                        return DecodeSnmpValue(res.Buffer, valueTag, offset, length);
                    }
                    if (!TryParseResponseHeader(res.Buffer, out int respReqId, out _) || respReqId == reqId)
                    {
                        return null; // 匹配了本次请求但返回 ErrorStatus / noSuchObject / NULL
                    }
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
                int reqId = NextRequestId();
                byte[] request = BuildSnmpGetRequest(community, oid, reqId);
                await client.SendAsync(request, request.Length).ConfigureAwait(false);

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(timeoutMs);

                for (int attempt = 0; attempt < 3; attempt++)
                {
                    var res = await client.ReceiveAsync(cts.Token).ConfigureAwait(false);
                    if (TryExtractVarBind(res.Buffer, reqId, out _, out int offset, out int length) && length > 0)
                    {
                        byte[] outBytes = new byte[length];
                        Array.Copy(res.Buffer, offset, outBytes, 0, length);
                        return outBytes;
                    }
                    if (!TryParseResponseHeader(res.Buffer, out int respReqId, out _) || respReqId == reqId)
                    {
                        return null;
                    }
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
            if (!TryExtractVarBind(buffer, expectedReqId: null, out _, out int offset, out int length) || length <= 0)
            {
                return null;
            }
            byte[] outBytes = new byte[length];
            Array.Copy(buffer, offset, outBytes, 0, length);
            return outBytes;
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
        /// 从 SNMP Response 报文中提取 VarBind 的值（支持 OCTET STRING、INTEGER、TimeTicks、Counter 等）。
        /// 严格校验 BER 外层结构、ErrorStatus==0 以及 noSuchObject/noSuchInstance/NULL 异常标记。
        /// </summary>
        public static string? ParseSnmpValue(byte[] buffer)
        {
            if (buffer == null || buffer.Length < 10) return null;
            if (!TryExtractVarBind(buffer, expectedReqId: null, out byte valueTag, out int offset, out int length))
            {
                return null;
            }
            return DecodeSnmpValue(buffer, valueTag, offset, length);
        }

        private static bool TryReadBerLength(byte[] buffer, ref int idx, out int length)
        {
            length = 0;
            if (idx >= buffer.Length) return false;
            byte first = buffer[idx++];
            if ((first & 0x80) == 0)
            {
                length = first;
                return true;
            }
            int numOctets = first & 0x7F;
            if (numOctets == 0 || numOctets > 4 || idx + numOctets > buffer.Length) return false;
            for (int k = 0; k < numOctets; k++)
            {
                length = (length << 8) | buffer[idx++];
            }
            return length >= 0;
        }

        private static bool TryReadBerInt(byte[] buffer, ref int idx, out int value)
        {
            value = 0;
            if (idx >= buffer.Length || buffer[idx] != 0x02) return false;
            idx++;
            if (!TryReadBerLength(buffer, ref idx, out int len) || len <= 0 || len > 8 || idx + len > buffer.Length)
                return false;
            long acc = (buffer[idx] & 0x80) != 0 ? -1L : 0L;
            for (int i = 0; i < len; i++)
            {
                acc = (acc << 8) | buffer[idx++];
            }
            value = unchecked((int)acc);
            return true;
        }

        private static bool TryParseResponseHeader(byte[] buffer, out int requestId, out int pduVarBindListOffset)
        {
            requestId = 0;
            pduVarBindListOffset = -1;
            if (buffer == null || buffer.Length < 10) return false;

            try
            {
                int idx = 0;
                // 1. 外层 SNMP Message SEQUENCE (0x30)
                if (buffer[idx] != 0x30) return false;
                idx++;
                if (!TryReadBerLength(buffer, ref idx, out _)) return false;

                // 2. Version INTEGER (0x02)
                if (!TryReadBerInt(buffer, ref idx, out _)) return false;

                // 3. Community OCTET STRING (0x04) —— 结构化跳过，杜绝社区名内字节误匹配 0xA2
                if (idx >= buffer.Length || buffer[idx] != 0x04) return false;
                idx++;
                if (!TryReadBerLength(buffer, ref idx, out int commLen) || idx + commLen > buffer.Length) return false;
                idx += commLen;

                // 4. GetResponse-PDU (0xA2)
                if (idx >= buffer.Length || buffer[idx] != 0xA2) return false;
                idx++;
                if (!TryReadBerLength(buffer, ref idx, out _)) return false;

                // 5. RequestID / ErrorStatus / ErrorIndex
                if (!TryReadBerInt(buffer, ref idx, out requestId)) return false;
                if (!TryReadBerInt(buffer, ref idx, out int errorStatus)) return false;
                if (!TryReadBerInt(buffer, ref idx, out _)) return false;

                if (errorStatus != 0) return false;
                pduVarBindListOffset = idx;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryExtractVarBind(byte[] buffer, int? expectedReqId, out byte valueTag, out int valueOffset, out int valueLen)
        {
            valueTag = 0;
            valueOffset = 0;
            valueLen = 0;

            if (!TryParseResponseHeader(buffer, out int reqId, out int idx)) return false;
            if (expectedReqId.HasValue && reqId != expectedReqId.Value) return false;

            try
            {
                // VarBindList SEQUENCE (0x30)
                if (idx >= buffer.Length || buffer[idx] != 0x30) return false;
                idx++;
                if (!TryReadBerLength(buffer, ref idx, out _)) return false;

                // VarBind SEQUENCE (0x30)
                if (idx >= buffer.Length || buffer[idx] != 0x30) return false;
                idx++;
                if (!TryReadBerLength(buffer, ref idx, out _)) return false;

                // OID (0x06)
                if (idx >= buffer.Length || buffer[idx] != 0x06) return false;
                idx++;
                if (!TryReadBerLength(buffer, ref idx, out int oidLen) || idx + oidLen > buffer.Length) return false;
                idx += oidLen;

                if (idx >= buffer.Length) return false;
                valueTag = buffer[idx++];
                if (!TryReadBerLength(buffer, ref idx, out valueLen)) return false;

                // 拒绝 SNMP v2c 异常标签 (noSuchObject=0x80, noSuchInstance=0x81, endOfMibView=0x82) 及 NULL (0x05)
                if (valueTag == 0x05 || valueTag == 0x80 || valueTag == 0x81 || valueTag == 0x82)
                {
                    return false;
                }

                if (idx + valueLen > buffer.Length) valueLen = buffer.Length - idx;
                if (valueLen < 0) return false;

                valueOffset = idx;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string? DecodeSnmpValue(byte[] buffer, byte valueTag, int idx, int valueLen)
        {
            if (valueLen <= 0) return string.Empty;

            // OCTET STRING (0x04)
            if (valueTag == 0x04)
            {
                return Encoding.UTF8.GetString(buffer, idx, valueLen);
            }
            // INTEGER (0x02), Counter32 (0x41), Gauge32 (0x42), TimeTicks (0x43), Counter64 (0x46)
            if (valueTag == 0x02 || valueTag == 0x41 || valueTag == 0x42 || valueTag == 0x43 || valueTag == 0x46)
            {
                long val = (valueTag == 0x02 && (buffer[idx] & 0x80) != 0) ? -1L : 0L;
                for (int i = 0; i < valueLen; i++)
                {
                    val = (val << 8) | buffer[idx + i];
                }
                return val.ToString();
            }

            return Encoding.ASCII.GetString(buffer, idx, valueLen);
        }

        private static string CleanString(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            return input.Replace("\r", " ").Replace("\n", " ").Trim();
        }
    }
}
