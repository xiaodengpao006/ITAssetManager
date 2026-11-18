using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ITAssetManager
{
    /// <summary>
    /// 云端/混合办公 (WFH) 终端设备信息实体 (对接 Microsoft Entra ID / Intune / Jamf Pro)
    /// </summary>
    public class CloudDeviceItem
    {
        public string DeviceId { get; set; } = string.Empty;
        public string DeviceName { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string OperatingSystem { get; set; } = string.Empty;
        public string OsVersion { get; set; } = string.Empty;
        public string SerialNumber { get; set; } = string.Empty;
        public string UserPrincipalName { get; set; } = string.Empty;
        public string UserDisplayName { get; set; } = string.Empty;
        public DateTime? LastLogonTime { get; set; }
        public string ComplianceState { get; set; } = "Compliant"; // Compliant / NonCompliant / InGracePeriod
        public string ManagementType { get; set; } = "Microsoft Intune"; // Microsoft Intune / Microsoft Entra ID / Jamf Pro
        public bool IsWfhRemote { get; set; } = true; // 居家/远程混合办公设备

        public string Summary => $"{DeviceName} ({Manufacturer} {Model}) - {OperatingSystem} - {UserPrincipalName}";
    }

    /// <summary>
    /// 企业级云端目录与混合办公 (WFH) 资产拉齐服务 (Cloud Directory Connector)
    /// 解决痛点：现代全球化企业中 40%+ 员工长期居家/差旅（WFH），不连接本地企业网，
    /// 传统 LAN 扫描产生巨大盲区。本连接器打通 Microsoft Intune、Microsoft Entra ID (Azure AD)
    /// 与 Jamf Pro 资产清单，将云原生设备全量拉齐至本地 CMDB 资产库。
    /// </summary>
    public static class CloudDirectoryConnector
    {
        /// <summary>
        /// 解析 Microsoft Intune / Azure AD 导出的设备 CSV 报告
        /// 典型列头：Device name, Managed by, Serial number, OS, OS version, User principal name, Compliance, Manufacturer, Model, Last check-in
        /// </summary>
        public static List<CloudDeviceItem> ParseIntuneCsv(string csvContent)
        {
            var list = new List<CloudDeviceItem>();
            if (string.IsNullOrWhiteSpace(csvContent)) return list;

            using var reader = new StringReader(csvContent);
            string? headerLine = reader.ReadLine();
            if (string.IsNullOrWhiteSpace(headerLine)) return list;

            string[] headers = ParseCsvLine(headerLine);
            var colIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < headers.Length; i++)
            {
                string key = headers[i].Trim().Replace("\"", "");
                colIndex[key] = i;
            }

            int GetCol(params string[] aliases)
            {
                foreach (var a in aliases)
                {
                    if (colIndex.TryGetValue(a, out int idx)) return idx;
                }
                return -1;
            }

            int idxName = GetCol("Device name", "DeviceName", "设备名称", "ComputerName", "HostName");
            int idxSn = GetCol("Serial number", "SerialNumber", "序列号", "HostSN");
            int idxMan = GetCol("Manufacturer", "品牌", "Vendor");
            int idxModel = GetCol("Model", "型号", "ProductModel");
            int idxOs = GetCol("OS", "Operating system", "操作系统");
            int idxOsVer = GetCol("OS version", "OSVersion", "系统版本");
            int idxUpn = GetCol("User principal name", "UserPrincipalName", "用户账号", "User", "Email");
            int idxComp = GetCol("Compliance", "合规状态", "ComplianceState");
            int idxLast = GetCol("Last check-in", "LastCheckIn", "最后活跃时间", "ApproximateLastLogonDateTime");
            int idxManage = GetCol("Managed by", "管理方式", "ManagementAgent");

            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] parts = ParseCsvLine(line);

                string GetVal(int idx) => (idx >= 0 && idx < parts.Length) ? parts[idx].Trim().Replace("\"", "") : string.Empty;

                string name = GetVal(idxName);
                string sn = GetVal(idxSn);
                if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(sn)) continue;

                var item = new CloudDeviceItem
                {
                    DeviceName = name,
                    SerialNumber = sn,
                    Manufacturer = GetVal(idxMan),
                    Model = GetVal(idxModel),
                    OperatingSystem = GetVal(idxOs),
                    OsVersion = GetVal(idxOsVer),
                    UserPrincipalName = GetVal(idxUpn),
                    ComplianceState = string.IsNullOrWhiteSpace(GetVal(idxComp)) ? "Compliant" : GetVal(idxComp),
                    ManagementType = string.IsNullOrWhiteSpace(GetVal(idxManage)) ? "Microsoft Intune" : GetVal(idxManage)
                };

                if (DateTime.TryParse(GetVal(idxLast), out var dt))
                {
                    item.LastLogonTime = dt;
                }

                if (string.IsNullOrWhiteSpace(item.Manufacturer) && !string.IsNullOrWhiteSpace(item.OperatingSystem))
                {
                    if (item.OperatingSystem.Contains("mac", StringComparison.OrdinalIgnoreCase) ||
                        item.OperatingSystem.Contains("iOS", StringComparison.OrdinalIgnoreCase))
                    {
                        item.Manufacturer = "Apple";
                    }
                }

                list.Add(item);
            }

            return list;
        }

        /// <summary>
        /// 解析 Microsoft Graph API JSON 导出 (deviceManagement/managedDevices 响应)
        /// </summary>
        public static List<CloudDeviceItem> ParseGraphApiJson(string jsonContent)
        {
            var list = new List<CloudDeviceItem>();
            if (string.IsNullOrWhiteSpace(jsonContent)) return list;

            try
            {
                using var doc = JsonDocument.Parse(jsonContent);
                JsonElement root = doc.RootElement;
                JsonElement valueArray = root.ValueKind == JsonValueKind.Array
                    ? root
                    : (root.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Array ? v : default);

                if (valueArray.ValueKind != JsonValueKind.Array) return list;

                foreach (JsonElement elem in valueArray.EnumerateArray())
                {
                    string GetProp(string prop) => elem.TryGetProperty(prop, out var p) ? p.GetString() ?? string.Empty : string.Empty;

                    string name = GetProp("deviceName");
                    string sn = GetProp("serialNumber");
                    if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(sn)) continue;

                    var item = new CloudDeviceItem
                    {
                        DeviceId = GetProp("id"),
                        DeviceName = name,
                        SerialNumber = sn,
                        Manufacturer = GetProp("manufacturer"),
                        Model = GetProp("model"),
                        OperatingSystem = GetProp("operatingSystem"),
                        OsVersion = GetProp("osVersion"),
                        UserPrincipalName = GetProp("userPrincipalName"),
                        UserDisplayName = GetProp("userDisplayName"),
                        ComplianceState = GetProp("complianceState"),
                        ManagementType = "Microsoft Intune"
                    };

                    if (elem.TryGetProperty("lastSyncDateTime", out var syncProp) &&
                        syncProp.TryGetDateTime(out var dt))
                    {
                        item.LastLogonTime = dt;
                    }

                    list.Add(item);
                }
            }
            catch
            {
                // JSON 格式解析容错
            }

            return list;
        }

        /// <summary>
        /// 将云端设备统一映射为 MachineDiscoveryResult 对象，以便直接复用企业级多因子对账引擎与一键入库流程
        /// </summary>
        public static List<MachineDiscoveryResult> ConvertToDiscoveryResults(
            IEnumerable<CloudDeviceItem> cloudDevices,
            string defaultSite = "全球/云端")
        {
            var results = new List<MachineDiscoveryResult>();
            if (cloudDevices == null) return results;

            foreach (var dev in cloudDevices)
            {
                string brand = dev.Manufacturer;
                string os = dev.OperatingSystem;
                string deviceType = "笔记本电脑";

                if (os.Contains("mac", StringComparison.OrdinalIgnoreCase) || brand.Contains("Apple", StringComparison.OrdinalIgnoreCase))
                {
                    brand = "Apple";
                    deviceType = "苹果电脑 (Mac)";
                }
                else if (os.Contains("Server", StringComparison.OrdinalIgnoreCase))
                {
                    deviceType = "服务器";
                }
                else if (os.Contains("iOS", StringComparison.OrdinalIgnoreCase) || os.Contains("Android", StringComparison.OrdinalIgnoreCase))
                {
                    deviceType = "移动终端";
                }

                string complianceNote = dev.ComplianceState == "Compliant" ? "合规纳管" : $"⚠️状态异常({dev.ComplianceState})";
                string logonNote = dev.LastLogonTime.HasValue ? $"最近活跃: {dev.LastLogonTime.Value:yyyy-MM-dd}" : "无最近活跃记录";

                var res = new MachineDiscoveryResult
                {
                    Host = dev.DeviceName,
                    HostName = dev.DeviceName,
                    HostSN = dev.SerialNumber,
                    Brand = brand,
                    Model = dev.Model,
                    OS = string.IsNullOrWhiteSpace(dev.OsVersion) ? os : $"{os} ({dev.OsVersion})",
                    OwnerName = string.IsNullOrWhiteSpace(dev.UserDisplayName) ? dev.UserPrincipalName : dev.UserDisplayName,
                    RawLogonAccount = dev.UserPrincipalName,
                    DeviceType = deviceType,
                    Site = defaultSite,
                    Protocol = $"云端 ({dev.ManagementType})",
                    InTune = dev.ManagementType.Contains("Intune", StringComparison.OrdinalIgnoreCase) ? "Yes" : "No",
                    Notes = $"[WFH混合办公] {complianceNote} · {logonNote}",
                    Success = true,
                    IsSelected = true
                };

                results.Add(res);
            }

            return results;
        }

        private static string[] ParseCsvLine(string line)
        {
            var parts = new List<string>();
            bool inQuotes = false;
            var current = new System.Text.StringBuilder();

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '\"')
                {
                    inQuotes = !inQuotes;
                }
                else if (c == ',' && !inQuotes)
                {
                    parts.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
            parts.Add(current.ToString());
            return parts.ToArray();
        }
    }
}
