using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ITAssetManager
{
    /// <summary>
    /// 资产收集窗体设置（厂区与凭据选择记忆；出于安全，密码不持久化）
    /// </summary>
    public class DiscoverySettings
    {
        public string Site { get; set; } = string.Empty;
        public bool UseCurrentUser { get; set; } = true;
        public string Domain { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;

        /// <summary>扫描模式策略：Standard / Aggressive / Stealth / PassiveOnly</summary>
        public string ScanProfile { get; set; } = "Standard";

        /// <summary>三层核心交换机/网关 IP（用于穿透 VLAN 抓取权威物理 MAC 表）</summary>
        public string CoreSwitchIp { get; set; } = string.Empty;

        /// <summary>三层核心交换机 SNMP 团体名（运行时明文，磁盘持久化自动 DPAPI 加密）</summary>
        [JsonIgnore]
        public string CoreSwitchCommunity { get; set; } = "public";

        [JsonPropertyName("CoreSwitchCommunity")]
        public string EncryptedCoreSwitchCommunity
        {
            get => DiscoverySettingsStore.EncryptSecret(CoreSwitchCommunity);
            set => CoreSwitchCommunity = string.IsNullOrEmpty(value) ? "public" : DiscoverySettingsStore.DecryptSecret(value);
        }

        /// <summary>是否在网段探测时自动启用三层网关 ARP 穿透补充</summary>
        public bool HarvestCoreSwitchArp { get; set; } = true;

        /// <summary>
        /// 自定义扫描网段（CIDR，逗号分隔；用于跨 VLAN 扫描，如 “10.190.48.0/24,10.190.49.0/24”）
        /// </summary>
        public string ExtraSubnets { get; set; } = string.Empty;

        /// <summary>采集模式：快速/标准/完整/自定义（见 AssetDiscoveryService.CollectMode*）</summary>
        public string CollectMode { get; set; } = AssetDiscoveryService.CollectModeStandard;

        /// <summary>并发采集数（1~32，默认 4）</summary>
        public int Concurrency { get; set; } = 4;

        // —— P3-1 自定义采集项（仅“自定义”模式生效）——
        public bool CustomSoftware { get; set; }
        public bool CustomAntivirus { get; set; }
        public bool CustomMonitor { get; set; }
        public bool CustomBattery { get; set; }

        /// <summary>
        /// 定时巡检周期（分钟，默认 60）。注意：真正的无人值守调度由服务端 ITAssetManager.Server 的
        /// ScheduledDiscoveryHostedService 承担，其计划通过 appsettings.json 的 DiscoverySchedule:Cron 配置。
        /// 本值仅为客户端手动触发巡检时的参考间隔，不再作为“已启用定时巡检”的依据，避免管理员误判。
        /// </summary>
        public int PatrolIntervalMinutes { get; set; } = 60;

        /// <summary>ARP 补充是否跳过缓存残留状态（Stale/Unreachable/Incomplete），默认开启减少幽灵主机</summary>
        public bool ArpOnlineOnly { get; set; } = true;

        /// <summary>凭据模板（域管凭据 / LAPS 本地管理员 / 访客网段 等场景预设，选择即自动填充采集账号）</summary>
        public List<CredentialTemplate> CredentialTemplates { get; set; } = new List<CredentialTemplate>();

        // —— 窗口几何（资产收集窗口位置与大小，下次打开自动还原）——
        public double? WindowLeft { get; set; }
        public double? WindowTop { get; set; }
        public double? WindowWidth { get; set; }
        public double? WindowHeight { get; set; }
    }

    /// <summary>
    /// 凭据配置模板：把常用的 域管/本地管理员/访客 账号组合保存下来，
    /// 采集时从下拉选择即自动填充域/账号/密码，避免每次手动输入。
    /// 密码在持久化时采用 Windows DPAPI 加密存储，向下兼容旧版明文格式。
    /// </summary>
    public class CredentialTemplate
    {
        public string Name { get; set; } = string.Empty;
        public string Domain { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;

        /// <summary>
        /// 运行时的明文密码（采集交互时直接使用）
        /// </summary>
        [JsonIgnore]
        public string Password { get; set; } = string.Empty;

        /// <summary>
        /// 磁盘持久化属性：保存时自动采用 Windows DPAPI 加密；加载时自适应解密（兼容旧版明文）
        /// </summary>
        [JsonPropertyName("Password")]
        public string EncryptedPassword
        {
            get => DiscoverySettingsStore.EncryptSecret(Password);
            set => Password = DiscoverySettingsStore.DecryptSecret(value);
        }
    }

    /// <summary>
    /// 设置读写：持久化到 %LOCALAPPDATA%\ITAssetManager\discoverysettings.json
    /// </summary>
    public static class DiscoverySettingsStore
    {
        private static readonly string SettingsDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ITAssetManager");

        private static readonly string SettingsPath = Path.Combine(SettingsDir, "discoverysettings.json");

        /// <summary>采集报告自动落盘目录（%LOCALAPPDATA%\ITAssetManager\reports）</summary>
        public static readonly string ReportsDirectory = Path.Combine(SettingsDir, "reports");

        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("ITAssetManager_Discovery_Entropy_2026");

        /// <summary>
        /// 使用 Windows DPAPI (CurrentUser 范围) 加密敏感字符串（Fail-Closed：加密失败绝不回退明文）
        /// </summary>
        public static string EncryptSecret(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return string.Empty;
            if (!OperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException("DPAPI 凭据加密仅支持 Windows 平台。");
            }

            byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
            byte[] cipherBytes = ProtectedData.Protect(plainBytes, Entropy, DataProtectionScope.CurrentUser);
            return "DPAPI:" + Convert.ToBase64String(cipherBytes);
        }

        /// <summary>
        /// 解密 Windows DPAPI 密文字符串，兼容旧版本保存的明文字符串
        /// </summary>
        public static string DecryptSecret(string cipherText)
        {
            if (string.IsNullOrWhiteSpace(cipherText)) return string.Empty;
            if (cipherText.StartsWith("DPAPI:", StringComparison.Ordinal))
            {
                if (!OperatingSystem.IsWindows()) return string.Empty;
                try
                {
                    string b64 = cipherText.Substring("DPAPI:".Length);
                    byte[] cipherBytes = Convert.FromBase64String(b64);
                    byte[] plainBytes = ProtectedData.Unprotect(cipherBytes, Entropy, DataProtectionScope.CurrentUser);
                    return Encoding.UTF8.GetString(plainBytes);
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("DiscoverySettingsStore.DecryptSecret DPAPI 解密失败", ex);
                    return string.Empty;
                }
            }

            // 兼容历史版本明文存储
            return cipherText;
        }

        public static DiscoverySettings Load()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return new DiscoverySettings();

                string json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<DiscoverySettings>(json) ?? new DiscoverySettings();
            }
            catch
            {
                return new DiscoverySettings();
            }
        }

        public static void Save(DiscoverySettings settings)
        {
            try
            {
                if (!Directory.Exists(SettingsDir))
                {
                    Directory.CreateDirectory(SettingsDir);
                }

                string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsPath, json);
            }
            catch
            {
                // 保存失败不影响主流程
            }
        }
    }
}
