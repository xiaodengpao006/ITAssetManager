using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ITAssetManager
{
    /// <summary>
    /// U 盘/移动存储底层插拔痕迹取证服务（从 USBSTOR 注册表、驱动挂载与事件日志提取法医级证据）
    /// </summary>
    public static class UsbForensicsService
    {
        private const uint HKEY_LOCAL_MACHINE = 0x80000002;

        /// <summary>
        /// 本地深度采集：枚举本机所有插入过的 U 盘/移动存储介质硬件记录
        /// </summary>
        public static List<UsbHistoryRecord> CollectLocalUsbHistories(string swNo = "", string hostName = "")
        {
            var list = new List<UsbHistoryRecord>();
            if (!OperatingSystem.IsWindows()) return list;

            try
            {
                if (string.IsNullOrWhiteSpace(hostName)) hostName = Environment.MachineName;

                // 1. 读取历史挂载盘符映射 (MountedDevices)
                var driveMap = GetLocalMountedDrives();

                // 2. 枚举 HKLM\SYSTEM\CurrentControlSet\Enum\USBSTOR
                using var usbstorKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USBSTOR");
                if (usbstorKey != null)
                {
                    foreach (string devSubKeyName in usbstorKey.GetSubKeyNames())
                    {
                        // devSubKeyName 如 "Disk&Ven_SanDisk&Prod_Ultra&Rev_1.00"
                        using var devKey = usbstorKey.OpenSubKey(devSubKeyName);
                        if (devKey == null) continue;

                        string friendlyFromKey = devKey.GetValue("FriendlyName")?.ToString() ?? string.Empty;

                        foreach (string serialSubKeyName in devKey.GetSubKeyNames())
                        {
                            // serialSubKeyName 如 "0401828481489148&0"
                            using var instKey = devKey.OpenSubKey(serialSubKeyName);
                            if (instKey == null) continue;

                            string rawSerial = serialSubKeyName;
                            // 去除 Windows 末尾的端口实例后缀 (如 "&0")
                            string cleanSerial = rawSerial.Split('&')[0].Trim();
                            if (string.IsNullOrWhiteSpace(cleanSerial)) cleanSerial = rawSerial;

                            string friendly = instKey.GetValue("FriendlyName")?.ToString() ?? friendlyFromKey;
                            if (string.IsNullOrWhiteSpace(friendly))
                            {
                                friendly = ParseFriendlyFromKeyName(devSubKeyName);
                            }

                            string vidPid = devSubKeyName;
                            string driveLetter = driveMap.TryGetValue(cleanSerial.ToUpperInvariant(), out string? letter) ? letter : "";

                            var record = new UsbHistoryRecord
                            {
                                SwNo = swNo,
                                HostName = hostName,
                                DeviceName = CleanDeviceName(friendly),
                                DeviceSerial = cleanSerial,
                                VendorId = vidPid,
                                DriveLetter = driveLetter,
                                LastUser = Environment.UserName
                            };

                            list.Add(record);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("UsbForensicsService.CollectLocalUsbHistories 异常", ex);
            }

            return list;
        }

        /// <summary>
        /// 远程 WMI 采集：通过 StdRegProv 远程枚举目标主机的 USBSTOR 历史痕迹
        /// </summary>
        [SupportedOSPlatform("windows")]
        public static List<UsbHistoryRecord> CollectRemoteUsbHistories(string host, ConnectionOptions options, string swNo = "")
        {
            var list = new List<UsbHistoryRecord>();
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return list;

            try
            {
                ManagementScope scope = new ManagementScope($@"\\{host}\root\default", options);
                scope.Connect();

                using ManagementClass reg = new ManagementClass(scope, new ManagementPath("StdRegProv"), null);

                // EnumKey on SYSTEM\CurrentControlSet\Enum\USBSTOR
                using ManagementBaseObject inParams = reg.GetMethodParameters("EnumKey");
                inParams["hDefKey"] = HKEY_LOCAL_MACHINE;
                inParams["sSubKeyName"] = @"SYSTEM\CurrentControlSet\Enum\USBSTOR";

                using ManagementBaseObject? outParams = reg.InvokeMethod("EnumKey", inParams, null);
                if (outParams != null && outParams["sNames"] is string[] devKeys)
                {
                    foreach (string devKey in devKeys)
                    {
                        // Enum subkeys for each device (the serial numbers)
                        using ManagementBaseObject inSub = reg.GetMethodParameters("EnumKey");
                        inSub["hDefKey"] = HKEY_LOCAL_MACHINE;
                        inSub["sSubKeyName"] = $@"SYSTEM\CurrentControlSet\Enum\USBSTOR\{devKey}";

                        using ManagementBaseObject? outSub = reg.InvokeMethod("EnumKey", inSub, null);
                        if (outSub != null && outSub["sNames"] is string[] serialKeys)
                        {
                            foreach (string serial in serialKeys)
                            {
                                string cleanSerial = serial.Split('&')[0].Trim();
                                if (string.IsNullOrWhiteSpace(cleanSerial)) cleanSerial = serial;

                                // Read FriendlyName
                                string friendly = "";
                                try
                                {
                                    using ManagementBaseObject inVal = reg.GetMethodParameters("GetStringValue");
                                    inVal["hDefKey"] = HKEY_LOCAL_MACHINE;
                                    inVal["sSubKeyName"] = $@"SYSTEM\CurrentControlSet\Enum\USBSTOR\{devKey}\{serial}";
                                    inVal["sValueName"] = "FriendlyName";
                                    using ManagementBaseObject? outVal = reg.InvokeMethod("GetStringValue", inVal, null);
                                    friendly = outVal?["sValue"]?.ToString() ?? "";
                                }
                                catch { }

                                if (string.IsNullOrWhiteSpace(friendly))
                                {
                                    friendly = ParseFriendlyFromKeyName(devKey);
                                }

                                list.Add(new UsbHistoryRecord
                                {
                                    SwNo = swNo,
                                    HostName = host,
                                    DeviceName = CleanDeviceName(friendly),
                                    DeviceSerial = cleanSerial,
                                    VendorId = devKey
                                });
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn($"UsbForensicsService.CollectRemoteUsbHistories 远程采集 {host} 跳过: {ex.Message}");
            }

            return list;
        }

        [SupportedOSPlatform("windows")]
        private static Dictionary<string, string> GetLocalMountedDrives()
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using var mountedKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\MountedDevices");
                if (mountedKey != null)
                {
                    foreach (string valName in mountedKey.GetValueNames())
                    {
                        if (valName.StartsWith(@"\DosDevices\"))
                        {
                            string letter = valName.Replace(@"\DosDevices\", "");
                            byte[]? bytes = mountedKey.GetValue(valName) as byte[];
                            if (bytes != null && bytes.Length > 0)
                            {
                                string text = System.Text.Encoding.Unicode.GetString(bytes);
                                // Format: \??\USBSTOR#Disk&Ven_...#<Serial>#{...}
                                if (text.Contains("USBSTOR#"))
                                {
                                    var match = Regex.Match(text, @"USBSTOR#[^#]+#([^#]+)#");
                                    if (match.Success)
                                    {
                                        string serial = match.Groups[1].Value.Split('&')[0].Trim().ToUpperInvariant();
                                        dict[serial] = letter;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return dict;
        }

        private static string ParseFriendlyFromKeyName(string keyName)
        {
            // Disk&Ven_SanDisk&Prod_Ultra&Rev_1.00 -> SanDisk Ultra
            var mVen = Regex.Match(keyName, @"Ven_([a-zA-Z0-9_\-]+)", RegexOptions.IgnoreCase);
            var mProd = Regex.Match(keyName, @"Prod_([a-zA-Z0-9_\-]+)", RegexOptions.IgnoreCase);

            string ven = mVen.Success ? mVen.Groups[1].Value.Replace("_", " ").Trim() : "";
            string prod = mProd.Success ? mProd.Groups[1].Value.Replace("_", " ").Trim() : "";

            if (!string.IsNullOrEmpty(ven) || !string.IsNullOrEmpty(prod))
            {
                return $"{ven} {prod}".Trim();
            }
            return keyName;
        }

        private static string CleanDeviceName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "通用 USB 移动存储设备";
            return raw.Replace("USB Device", "").Replace("Device", "").Trim();
        }
    }
}
