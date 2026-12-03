using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Lextm.SharpSnmpLib;
using Lextm.SharpSnmpLib.Messaging;

namespace ITAssetManager
{
    /// <summary>
    /// 工业级打印机 SNMP 智能采集服务：
    /// 参考 Zabbix 监控标准，遵循 Printer-MIB (RFC 3805) 与 Host Resources MIB (RFC 2790)。
    /// 采集黑/青/品红/黄四色碳粉余量、废粉盒、硒鼓寿命、纸盒纸量、整机累计总印量张数（自动抄表）、硬件卡纸/缺纸告警。
    /// </summary>
    public static class PrinterSnmpService
    {
        public const string OidSysDescr = "1.3.6.1.2.1.1.1.0";
        public const string OidSysName = "1.3.6.1.2.1.1.5.0";
        public const string OidSysUpTime = "1.3.6.1.2.1.1.3.0";

        // 打印机核心 OID
        public const string OidPrtMarkerLifeCount = "1.3.6.1.2.1.43.10.2.1.4.1.1"; // 整机历史累计打印总张数 (抄表核心)
        public const string OidHrPrinterStatus = "1.3.6.1.2.1.25.3.5.1.1.1";       // 状态: 1=other, 2=unknown, 3=idle(就绪), 4=printing(打印中), 5=warmup(预热)
        public const string OidHrPrinterErrorState = "1.3.6.1.2.1.25.3.5.1.2.1";   // 硬件错误位图 (卡纸/缺纸/低粉/门开)
        public const string OidPrtConsoleDisplay = "1.3.6.1.2.1.43.16.5.1.2.1.1";  // 液晶屏当前提示文字 (如 "Ready", "Sleep mode")

        // 表格根 OID
        public const string OidPrtSuppliesRoot = "1.3.6.1.2.1.43.11.1.1";          // 耗材表格
        public const string OidPrtInputRoot = "1.3.6.1.2.1.43.8.2.1";              // 纸盒表格

        /// <summary>
        /// 异步探测与采集指定打印机的 SNMP 数据
        /// </summary>
        public static async Task<PrinterSnmpData> QueryPrinterAsync(
            string ip,
            string community = "public",
            int port = 161,
            int timeoutMs = 2500,
            CancellationToken ct = default)
        {
            var data = new PrinterSnmpData
            {
                IpAddress = ip,
                SampleTime = DateTime.Now
            };

            if (!IPAddress.TryParse(ip, out var targetIp) || targetIp == null)
            {
                data.ErrorMessage = "无效的目标 IP 地址";
                return data;
            }

            if (string.IsNullOrWhiteSpace(community)) community = "public";

            var endpoint = new IPEndPoint(targetIp, port);
            var comm = new OctetString(community);

            try
            {
                // 1) 批量获取标量 OID
                var getOids = new List<Variable>
                {
                    new(new ObjectIdentifier(OidSysDescr)),
                    new(new ObjectIdentifier(OidSysName)),
                    new(new ObjectIdentifier(OidSysUpTime)),
                    new(new ObjectIdentifier(OidPrtMarkerLifeCount)),
                    new(new ObjectIdentifier(OidHrPrinterStatus)),
                    new(new ObjectIdentifier(OidHrPrinterErrorState)),
                    new(new ObjectIdentifier(OidPrtConsoleDisplay))
                };

                IList<Variable>? response = null;
                VersionCode activeVersion = VersionCode.V2;
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    cts.CancelAfter(timeoutMs);

                    response = await Messenger.GetAsync(
                        VersionCode.V2,
                        endpoint,
                        comm,
                        getOids
                    ).WaitAsync(cts.Token);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    ct.ThrowIfCancellationRequested();
                    // 若 v2c 失败，降级尝试 SNMP v1
                    try
                    {
                        using var ctsV1 = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        ctsV1.CancelAfter(timeoutMs);
                        response = await Messenger.GetAsync(
                            VersionCode.V1,
                            endpoint,
                            comm,
                            getOids
                        ).WaitAsync(ctsV1.Token);
                        activeVersion = VersionCode.V1;
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        data.ErrorMessage = "目标未响应 SNMP 请求：" + ex.Message;
                        return data;
                    }
                }

                if (response == null || response.Count == 0)
                {
                    data.ErrorMessage = "未收到 SNMP 响应数据";
                    return data;
                }

                data.Success = true;

                // 2) 解析标量字段（过滤 NoSuchObject / NoSuchInstance / EndOfMibView / Null）
                foreach (var v in response)
                {
                    string oidStr = v.Id.ToString();
                    if (!IsValidSnmpValue(v.Data)) continue;

                    if (oidStr == OidSysDescr)
                    {
                        data.SysDescr = CleanString(v.Data.ToString());
                    }
                    else if (oidStr == OidSysName)
                    {
                        data.SysName = CleanString(v.Data.ToString());
                    }
                    else if (oidStr == OidSysUpTime)
                    {
                        if (v.Data is TimeTicks tt)
                        {
                            data.SysUpTime = FormatTimeTicks(tt.ToTimeSpan());
                        }
                        else
                        {
                            data.SysUpTime = v.Data.ToString();
                        }
                    }
                    else if (oidStr == OidPrtMarkerLifeCount)
                    {
                        if (uint.TryParse(v.Data.ToString(), out uint pages))
                        {
                            data.TotalPages = (int)Math.Min(pages, (uint)int.MaxValue);
                        }
                    }
                    else if (oidStr == OidHrPrinterStatus)
                    {
                        if (int.TryParse(v.Data.ToString(), out int statusCode))
                        {
                            data.StatusText = statusCode switch
                            {
                                3 => "空闲就绪",
                                4 => "正在打印",
                                5 => "机器预热中",
                                1 => "其它状态",
                                _ => "未知状态"
                            };
                            data.StatusColor = statusCode == 3 ? "#10B981" : (statusCode == 4 ? "#0EA5E9" : "#F59E0B");
                        }
                    }
                    else if (oidStr == OidHrPrinterErrorState)
                    {
                        ParseErrorStates(v.Data, data);
                    }
                    else if (oidStr == OidPrtConsoleDisplay)
                    {
                        data.ScreenText = CleanString(v.Data.ToString());
                    }
                }

                // 3) 遍历耗材表格 (prtMarkerSuppliesTable，保持与标量一致的 SNMP 版本)
                try
                {
                    var suppliesWalk = new List<Variable>();
                    using var ctsWalk = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    ctsWalk.CancelAfter(timeoutMs);

                    await Messenger.WalkAsync(
                        activeVersion,
                        endpoint,
                        comm,
                        new ObjectIdentifier(OidPrtSuppliesRoot),
                        suppliesWalk,
                        WalkMode.WithinSubtree
                    ).WaitAsync(ctsWalk.Token);

                    ParseSuppliesTable(suppliesWalk, data);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    // 耗材 Walk 超时或不支持时静默忽略
                }

                // 4) 遍历纸盒表格 (prtInputTable)
                try
                {
                    var inputWalk = new List<Variable>();
                    using var ctsInput = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    ctsInput.CancelAfter(timeoutMs);

                    await Messenger.WalkAsync(
                        activeVersion,
                        endpoint,
                        comm,
                        new ObjectIdentifier(OidPrtInputRoot),
                        inputWalk,
                        WalkMode.WithinSubtree
                    ).WaitAsync(ctsInput.Token);

                    ParseInputTable(inputWalk, data);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    // 纸盒表格忽略
                }

                // 若有严重告警，调整状态颜色
                if (data.Alerts.Count > 0)
                {
                    data.StatusText = string.Join("、", data.Alerts);
                    data.StatusColor = data.Alerts.Any(a => a.Contains("卡纸") || a.Contains("缺纸")) ? "#EF4444" : "#F59E0B";
                }
            }
            catch (Exception ex)
            {
                data.ErrorMessage = ex.Message;
            }

            return data;
        }

        private static bool IsValidSnmpValue(ISnmpData? data) =>
            data != null &&
            data.TypeCode != SnmpType.NoSuchObject &&
            data.TypeCode != SnmpType.NoSuchInstance &&
            data.TypeCode != SnmpType.EndOfMibView &&
            data.TypeCode != SnmpType.Null;

        public static void ParseErrorStates(ISnmpData data, PrinterSnmpData result)
        {
            if (data is OctetString octets && octets.GetRaw().Length > 0)
            {
                byte[] raw = octets.GetRaw();
                byte b0 = raw[0];
                if ((b0 & 0x80) != 0) result.Alerts.Add("低纸量预警");
                if ((b0 & 0x40) != 0) result.Alerts.Add("纸盒缺纸");
                if ((b0 & 0x20) != 0) result.Alerts.Add("低碳粉预警");
                if ((b0 & 0x10) != 0) result.Alerts.Add("碳粉耗尽");
                if ((b0 & 0x08) != 0) result.Alerts.Add("机身盖门打开");
                if ((b0 & 0x04) != 0) result.Alerts.Add("机身卡纸 (Paper Jam)");
                if ((b0 & 0x02) != 0) result.Alerts.Add("打印机脱机");
                if ((b0 & 0x01) != 0) result.Alerts.Add("请求人工维护");

                // RFC 2790 第 2 字节扩展故障位图
                if (raw.Length > 1)
                {
                    byte b1 = raw[1];
                    if ((b1 & 0x80) != 0) result.Alerts.Add("进纸盘缺失");
                    if ((b1 & 0x40) != 0) result.Alerts.Add("出纸盘缺失");
                    if ((b1 & 0x20) != 0) result.Alerts.Add("耗材组件缺失");
                    if ((b1 & 0x10) != 0) result.Alerts.Add("出纸盘接近已满");
                    if ((b1 & 0x08) != 0) result.Alerts.Add("出纸盘已满");
                    if ((b1 & 0x04) != 0) result.Alerts.Add("进纸盘已空");
                    if ((b1 & 0x02) != 0) result.Alerts.Add("预防性维护已超期");
                }
            }
        }

        public static void ParseSuppliesTable(List<Variable> vars, PrinterSnmpData data)
        {
            // RFC 3805 OID 结构：1.3.6.1.2.1.43.11.1.1.<column>.<hrDeviceIndex>.<supplyIndex> (13 arcs)
            // 4: Class (3=consumed, 4=receptacle), 5: Type, 6: Description, 8: MaxCapacity, 9: CurrentLevel
            var classes = new Dictionary<(int dev, int idx), int>();
            var descriptions = new Dictionary<(int dev, int idx), string>();
            var maxCapacities = new Dictionary<(int dev, int idx), int>();
            var currentLevels = new Dictionary<(int dev, int idx), int>();
            var types = new Dictionary<(int dev, int idx), int>();

            foreach (var v in vars)
            {
                if (!IsValidSnmpValue(v.Data)) continue;
                var parts = v.Id.ToNumerical();
                if (parts.Length < 12) continue;
                int col = (int)parts[10];
                var rowKey = parts.Length >= 13
                    ? ((int)parts[11], (int)parts[12])
                    : (1, (int)parts[11]);

                string valStr = v.Data.ToString();
                if (col == 4 && int.TryParse(valStr, out int cls)) classes[rowKey] = cls;
                else if (col == 5 && int.TryParse(valStr, out int t)) types[rowKey] = t;
                else if (col == 6) descriptions[rowKey] = CleanString(valStr);
                else if (col == 8 && int.TryParse(valStr, out int m)) maxCapacities[rowKey] = m;
                else if (col == 9 && int.TryParse(valStr, out int l)) currentLevels[rowKey] = l;
            }

            var allRows = descriptions.Keys
                .Union(maxCapacities.Keys)
                .Union(currentLevels.Keys)
                .OrderBy(x => x.dev)
                .ThenBy(x => x.idx);

            foreach (var r in allRows)
            {
                string desc = descriptions.GetValueOrDefault(r, $"耗材单元 #{r.idx}");
                int max = maxCapacities.GetValueOrDefault(r, -2);
                int cur = currentLevels.GetValueOrDefault(r, -2);
                int typeCode = types.GetValueOrDefault(r, 3);
                int supplyClass = classes.GetValueOrDefault(r, 3);
                bool isReceptacle = supplyClass == 4 || typeCode == 4 || desc.Contains("废粉") || desc.Contains("waste", StringComparison.OrdinalIgnoreCase);

                int percent = -1;
                if (max > 0 && cur >= 0)
                {
                    percent = Math.Clamp((int)Math.Round(cur * 100.0 / max), 0, 100);
                }
                else if (cur == -3)
                {
                    percent = isReceptacle ? 0 : 100; // 废粉盒 -3 表示有空间，耗材 -3 表示充足
                }
                else if (cur == 0)
                {
                    percent = 0;
                }

                string colorCode = ResolveSupplyColor(desc);
                string supplyType = typeCode switch
                {
                    3 => "碳粉/墨水",
                    4 => "废粉盒",
                    15 => "定影组件",
                    21 => "感光鼓/硒鼓",
                    _ => isReceptacle ? "废粉盒" : "耗材"
                };

                data.Supplies.Add(new PrinterSupplyItem
                {
                    Name = desc,
                    SupplyType = supplyType,
                    ColorCode = colorCode,
                    MaxCapacity = max,
                    CurrentLevel = cur,
                    Percent = percent,
                    IsReceptacle = isReceptacle
                });
            }
        }

        public static void ParseInputTable(List<Variable> vars, PrinterSnmpData data)
        {
            // RFC 3805 OID 结构：1.3.6.1.2.1.43.8.2.1.<column>.<hrDeviceIndex>.<inputIndex> (13 arcs)
            // 18: Name, 8: MaxCapacity, 9: CurrentLevel
            var names = new Dictionary<(int dev, int idx), string>();
            var maxCaps = new Dictionary<(int dev, int idx), int>();
            var levels = new Dictionary<(int dev, int idx), int>();

            foreach (var v in vars)
            {
                if (!IsValidSnmpValue(v.Data)) continue;
                var parts = v.Id.ToNumerical();
                if (parts.Length < 12) continue;
                int col = (int)parts[10];
                var rowKey = parts.Length >= 13
                    ? ((int)parts[11], (int)parts[12])
                    : (1, (int)parts[11]);

                string valStr = v.Data.ToString();
                if (col == 18) names[rowKey] = CleanString(valStr);
                else if (col == 8 && int.TryParse(valStr, out int m)) maxCaps[rowKey] = m;
                else if (col == 9 && int.TryParse(valStr, out int l)) levels[rowKey] = l;
            }

            var rows = names.Keys.Union(levels.Keys).OrderBy(x => x.dev).ThenBy(x => x.idx);
            foreach (var r in rows)
            {
                string name = names.GetValueOrDefault(r, $"纸盒 #{r.idx}");
                int cur = levels.GetValueOrDefault(r, -2);
                string status = cur switch
                {
                    0 => "缺纸",
                    -3 => "纸量充足",
                    > 0 => "有纸",
                    _ => "正常"
                };

                data.Trays.Add(new PrinterTrayItem
                {
                    Name = name,
                    CurrentLevel = cur,
                    MaxCapacity = maxCaps.GetValueOrDefault(r, 250),
                    StatusText = status
                });
            }
        }

        private static string ResolveSupplyColor(string name)
        {
            string lower = name.ToLowerInvariant();
            if (lower.Contains("black") || lower.Contains("黑色") || lower.Contains(" k ") || lower.EndsWith(" k"))
                return "#1E293B"; // 黑
            if (lower.Contains("cyan") || lower.Contains("青色") || lower.Contains("蓝") || lower.Contains(" c ") || lower.EndsWith(" c"))
                return "#0EA5E9"; // 青/蓝
            if (lower.Contains("magenta") || lower.Contains("品红") || lower.Contains("红") || lower.Contains(" m ") || lower.EndsWith(" m"))
                return "#EC4899"; // 洋红/品红
            if (lower.Contains("yellow") || lower.Contains("黄色") || lower.Contains(" y ") || lower.EndsWith(" y"))
                return "#EAB308"; // 黄
            if (lower.Contains("waste") || lower.Contains("废粉"))
                return "#64748B"; // 灰
            if (lower.Contains("drum") || lower.Contains("硒鼓") || lower.Contains("感光"))
                return "#8B5CF6"; // 紫
            return "#3B82F6"; // 默认中性蓝
        }

        private static string FormatTimeTicks(TimeSpan ts)
        {
            if (ts.TotalDays >= 1)
            {
                return $"{(int)ts.TotalDays} 天 {ts.Hours} 小时 {ts.Minutes} 分";
            }
            if (ts.TotalHours >= 1)
            {
                return $"{ts.Hours} 小时 {ts.Minutes} 分";
            }
            return $"{ts.Minutes} 分 {ts.Seconds} 秒";
        }

        private static string CleanString(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            return raw.Replace("\r", " ").Replace("\n", " ").Replace("\0", "").Trim();
        }
    }
}
