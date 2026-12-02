using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace ITAssetManager.Wpf.Services
{
    /// <summary>
    /// 企业级即时协同告警通道服务（支持 企业微信 / 飞书 / 钉钉 Webhook 告警推送）
    /// 已加固：SSRF/Scheme 校验、禁止自动重定向、SocketsHttpHandler 连接池轮换、DPAPI 保护 Webhook Token、落盘至 %LocalAppData%
    /// </summary>
    public sealed class WebhookNotificationService
    {
        private static readonly HttpClient HttpClient = new(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            AllowAutoRedirect = false
        })
        {
            Timeout = TimeSpan.FromSeconds(5)
        };

        private static readonly string ConfigDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ITAssetManager");
        private static readonly string ConfigPath = Path.Combine(ConfigDir, "webhook_settings.json");
        private static readonly string LegacyConfigPath = Path.Combine(AppContext.BaseDirectory, "webhook_settings.json");
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("ITAssetManager_Webhook_Entropy_2026");

        private static WebhookConfig? s_cachedConfig;

        public sealed class WebhookConfig
        {
            public bool IsEnabled { get; set; } = false;
            public string ChannelType { get; set; } = "WeCom"; // WeCom (企业微信), Feishu (飞书), DingTalk (钉钉), Custom (自定义)
            public string WebhookUrl { get; set; } = string.Empty;
            public bool NotifyOnShadowIt { get; set; } = true;
            public bool NotifyOnHardwareDrift { get; set; } = true;
            public bool NotifyOnDuplicateConflict { get; set; } = true;
        }

        public static bool IsSafeWebhookUrl(string? url, string? channelType = null)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;

            string host = uri.DnsSafeHost;
            if (string.IsNullOrWhiteSpace(host)) return false;
            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)) return false;

            if (IPAddress.TryParse(host, out var ip))
            {
                if (IPAddress.IsLoopback(ip) || ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal) return false;
                byte[] b = ip.GetAddressBytes();
                if (b.Length == 4)
                {
                    // 阻断云元数据/环回/未指定地址 (169.254.0.0/16, 127.0.0.0/8, 0.0.0.0/8)
                    if (b[0] == 127 || b[0] == 0 || (b[0] == 169 && b[1] == 254)) return false;
                }
            }

            string channel = channelType?.Trim().ToLowerInvariant() ?? string.Empty;
            if (channel == "wecom") return host.EndsWith("weixin.qq.com", StringComparison.OrdinalIgnoreCase);
            if (channel == "feishu") return host.EndsWith("feishu.cn", StringComparison.OrdinalIgnoreCase) || host.EndsWith("larksuite.com", StringComparison.OrdinalIgnoreCase);
            if (channel == "dingtalk") return host.EndsWith("dingtalk.com", StringComparison.OrdinalIgnoreCase);

            return true;
        }

        private static string ProtectUrl(string plainUrl)
        {
            if (string.IsNullOrEmpty(plainUrl)) return string.Empty;
            byte[] cipher = ProtectedData.Protect(Encoding.UTF8.GetBytes(plainUrl), Entropy, DataProtectionScope.CurrentUser);
            return "DPAPI:" + Convert.ToBase64String(cipher);
        }

        private static string UnprotectUrl(string storedUrl)
        {
            if (string.IsNullOrWhiteSpace(storedUrl)) return string.Empty;
            if (!storedUrl.StartsWith("DPAPI:", StringComparison.Ordinal)) return storedUrl;
            try
            {
                byte[] plain = ProtectedData.Unprotect(Convert.FromBase64String(storedUrl.Substring("DPAPI:".Length)), Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch
            {
                return string.Empty;
            }
        }

        public static WebhookConfig LoadConfig()
        {
            if (s_cachedConfig != null) return s_cachedConfig;
            try
            {
                string? sourcePath = File.Exists(ConfigPath) ? ConfigPath : (File.Exists(LegacyConfigPath) ? LegacyConfigPath : null);
                if (sourcePath != null)
                {
                    string json = File.ReadAllText(sourcePath, Encoding.UTF8);
                    var cfg = JsonSerializer.Deserialize<WebhookConfig>(json) ?? new WebhookConfig();
                    cfg.WebhookUrl = UnprotectUrl(cfg.WebhookUrl);
                    s_cachedConfig = cfg;
                    return cfg;
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("WebhookNotificationService.LoadConfig 失败", ex);
            }
            return s_cachedConfig = new WebhookConfig();
        }

        public static void SaveConfig(WebhookConfig config)
        {
            try
            {
                Directory.CreateDirectory(ConfigDir);
                var toStore = new WebhookConfig
                {
                    IsEnabled = config.IsEnabled,
                    ChannelType = config.ChannelType,
                    WebhookUrl = string.IsNullOrWhiteSpace(config.WebhookUrl) ? string.Empty : ProtectUrl(config.WebhookUrl.Trim()),
                    NotifyOnShadowIt = config.NotifyOnShadowIt,
                    NotifyOnHardwareDrift = config.NotifyOnHardwareDrift,
                    NotifyOnDuplicateConflict = config.NotifyOnDuplicateConflict
                };
                string json = JsonSerializer.Serialize(toStore, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigPath, json, Encoding.UTF8);
                s_cachedConfig = config;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("WebhookNotificationService.SaveConfig 失败", ex);
            }
        }

        /// <summary>
        /// 异步发送结构化 Markdown 资产风险告警
        /// </summary>
        public static async Task<bool> SendAlertAsync(string title, string content, string severity = "WARNING")
        {
            var config = LoadConfig();
            if (!config.IsEnabled || !IsSafeWebhookUrl(config.WebhookUrl, config.ChannelType)) return false;

            try
            {
                string emoji = severity switch
                {
                    "CRITICAL" => "🚨",
                    "WARNING" => "⚠️",
                    "INFO" => "ℹ️",
                    _ => "🔔"
                };

                object payload;
                string channel = config.ChannelType?.Trim().ToLowerInvariant() ?? "wecom";

                if (channel == "feishu")
                {
                    payload = new
                    {
                        msg_type = "interactive",
                        card = new
                        {
                            header = new
                            {
                                title = new { tag = "plain_text", content = $"{emoji} [ITAM安全预警] {title}" },
                                template = severity == "CRITICAL" ? "red" : "orange"
                            },
                            elements = new object[]
                            {
                                new
                                {
                                    tag = "div",
                                    text = new { tag = "lark_md", content = $"{content}\n\n*上报时间*: {DateTime.Now:yyyy-MM-dd HH:mm:ss}" }
                                }
                            }
                        }
                    };
                }
                else if (channel == "dingtalk")
                {
                    payload = new
                    {
                        msgtype = "markdown",
                        markdown = new
                        {
                            title = $"{emoji} [ITAM] {title}",
                            text = $"### {emoji} {title}\n\n{content}\n\n> 上报时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}"
                        }
                    };
                }
                else
                {
                    payload = new
                    {
                        msgtype = "markdown",
                        markdown = new
                        {
                            content = $"### {emoji} {title}\n{content}\n> **告警级别**: <font color=\"{(severity == "CRITICAL" ? "warning" : "comment")}\">{severity}</font>\n> **检测时间**: {DateTime.Now:yyyy-MM-dd HH:mm:ss}"
                        }
                    };
                }

                string jsonPayload = JsonSerializer.Serialize(payload);
                using var reqContent = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
                using var resp = await HttpClient.PostAsync(config.WebhookUrl, reqContent).ConfigureAwait(false);
                return resp.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("WebhookNotificationService.SendAlertAsync 发送失败", ex);
                return false;
            }
        }
    }
}
