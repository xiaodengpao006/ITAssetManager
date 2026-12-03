using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace ITAssetManager
{
    /// <summary>
    /// 移动存储安全管控策略引擎（强制只读防泄密 / 彻底禁用移动存储 / 正常放行）
    /// </summary>
    public static class UsbPolicyService
    {
        private const string UsbStorServiceKey = @"SYSTEM\CurrentControlSet\Services\USBSTOR";
        private const string StoragePoliciesKey = @"SYSTEM\CurrentControlSet\Control\StorageDevicePolicies";

        /// <summary>
        /// 查询当前本机的 USB 移动存储管控策略状态
        /// </summary>
        [SupportedOSPlatform("windows")]
        public static UsbPolicyMode GetPolicyMode()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return UsbPolicyMode.Normal;

            try
            {
                // 1. 检查 USBSTOR 服务是否被禁用 (Start = 4)
                using var storKey = Registry.LocalMachine.OpenSubKey(UsbStorServiceKey);
                if (storKey != null)
                {
                    object? startVal = storKey.GetValue("Start");
                    if (startVal is int startInt && startInt == 4)
                    {
                        return UsbPolicyMode.Blocked;
                    }
                }

                // 2. 检查只读写保护 StorageDevicePolicies (WriteProtect = 1)
                using var policyKey = Registry.LocalMachine.OpenSubKey(StoragePoliciesKey);
                if (policyKey != null)
                {
                    object? wpVal = policyKey.GetValue("WriteProtect");
                    if (wpVal is int wpInt && wpInt == 1)
                    {
                        return UsbPolicyMode.ReadOnly;
                    }
                }

                return UsbPolicyMode.Normal;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("UsbPolicyService.GetPolicyMode 异常: " + ex.Message);
                return UsbPolicyMode.Normal;
            }
        }

        /// <summary>
        /// 下发并生效指定的移动存储管控策略（需要管理员权限）
        /// </summary>
        [SupportedOSPlatform("windows")]
        public static (bool Success, string Message) SetPolicyMode(UsbPolicyMode mode)
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return (false, "非 Windows 平台不支持该策略");

            try
            {
                CurrentUser.EnsureAdmin("下发移动存储管控策略");

                switch (mode)
                {
                    case UsbPolicyMode.Normal:
                        // 1. 启用 USBSTOR 驱动服务 (Start = 3)
                        using (var storKey = Registry.LocalMachine.OpenSubKey(UsbStorServiceKey, true))
                        {
                            storKey?.SetValue("Start", 3, RegistryValueKind.DWord);
                        }
                        // 2. 关闭只读写保护 (WriteProtect = 0)
                        using (var polKey = Registry.LocalMachine.OpenSubKey(StoragePoliciesKey, true))
                        {
                            polKey?.SetValue("WriteProtect", 0, RegistryValueKind.DWord);
                        }
                        return (true, "已恢复【正常放行模式】：允许全量读写移动存储。");

                    case UsbPolicyMode.ReadOnly:
                        // 1. 确保 USBSTOR 驱动服务开启
                        using (var storKey = Registry.LocalMachine.OpenSubKey(UsbStorServiceKey, true))
                        {
                            storKey?.SetValue("Start", 3, RegistryValueKind.DWord);
                        }
                        // 2. 强制开启只读写保护 (WriteProtect = 1)
                        using (var polKey = Registry.LocalMachine.CreateSubKey(StoragePoliciesKey, true))
                        {
                            polKey.SetValue("WriteProtect", 1, RegistryValueKind.DWord);
                        }
                        return (true, "已开启【强制只读防泄密模式】：允许插入查看读取 U 盘，严禁向 U 盘写入或拷出任何公司数据。");

                    case UsbPolicyMode.Blocked:
                        // 彻底禁用 USBSTOR 驱动服务 (Start = 4)
                        using (var storKey = Registry.LocalMachine.OpenSubKey(UsbStorServiceKey, true))
                        {
                            storKey?.SetValue("Start", 4, RegistryValueKind.DWord);
                        }
                        return (true, "已开启【彻底禁用移动存储模式】：系统已阻断所有 USB 移动存储设备（鼠标键盘等外设不受影响）。");

                    default:
                        return (false, "未知策略模式");
                }
            }
            catch (UnauthorizedAccessException)
            {
                return (false, "操作失败：修改系统注册表策略需要 Windows 本地管理员权限！");
            }
            catch (Exception ex)
            {
                AppLogger.Error("UsbPolicyService.SetPolicyMode 异常", ex);
                return (false, "策略下发失败：" + ex.Message);
            }
        }

        public static string GetPolicyDescription(UsbPolicyMode mode) => mode switch
        {
            UsbPolicyMode.Normal => "正常放行 (允许全权限读写)",
            UsbPolicyMode.ReadOnly => "🛡️ 强制只读防泄密 (允许查阅，禁止拷出)",
            UsbPolicyMode.Blocked => "⛔ 彻底禁用存储 (禁止一切移动介质)",
            _ => "未知"
        };
    }
}
