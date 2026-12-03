using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace ITAssetManager.Wpf.Services
{
    /// <summary>
    /// 企业级即时协同告警通道服务（支持 企业微信 / 飞书 / 钉钉 Webhook 告警推送）
    /// 已加固：严格域名边界与 ConnectCallback DNS 重绑定 SSRF 防御、禁止自动重定向、连接池轮换、线程安全配置缓存、DPAPI 保护 Webhook Token
    /// </summary>
    public sealed class WebhookNotificationService
    {
        private static readonly HttpClient HttpClient = new(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            AllowAutoRedirect = false,
            ConnectCallback = async (ctx, ct) =>
            {
                IPAddress[] addrs = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct).ConfigureAwait(false);
                if (addrs == null || addrs.Length == 0)
                    throw new HttpRequestException($"无法解析 Webhook 主机：{ctx.DnsEndPoint.Host}");

                foreach (var addr in addrs)
                {
                    if (IsBlockedIpAddress(addr))
                    {
                        throw new HttpRequestException($"SSRF 拦截：禁止向私网/环回/云元数据地址 ({addr}) 发送 Webhook。");
                    }
                }

                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(addrs, ctx.DnsEndPoint.Port, ct).ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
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

        private static readonly object s_configLock = new();
        private static WebhookConfig? s_cachedConfig;

        public sealed class WebhookConfig
        {
            public bool IsEnabled { get; set; } = false;
            public string ChannelType { get; set; } = "WeCom"; // WeCom (企业微信), Feishu (飞书), DingTalk (钉钉), Custom (自定义)
            public string WebhookUrl { get; set; } = string.Empty;
            public bool NotifyOnShadowIt { get; set; } = true;
            public bool NotifyOnHardwareDrift { get; set; } = true;
            public bool NotifyOnDuplicateConflict { get; set; } = true;

            public WebhookConfig Clone() => new()
            {
                IsEnabled = IsEnabled,
                ChannelType = ChannelType,
                WebhookUrl = WebhookUrl,
                NotifyOnShadowIt = NotifyOnShadowIt,
                NotifyOnHardwareDrift = NotifyOnHardwareDrift,
                NotifyOnDuplicateConflict = NotifyOnDuplicateConflict
            };
        }

        public static bool IsBlockedIpAddress(IPAddress ip)
        {
            if (ip.IsIPv4MappedToIPv6)
            {
                ip = ip.MapToIPv4();
            }

            if (IPAddress.IsLoopback(ip) || IPAddress.Any.Equals(ip) || IPAddress.IPv6Any.Equals(ip))
                return true;

            if (ip.AddressFamily == AddressFamily.InterNetwork)
            {
                byte[] b = ip.GetAddressBytes();
                if (b[0] == 0) return true;                                  // 0.0.0.0/8 未指定
                if (b[0] == 10) return true;                                 // 10.0.0.0/8 RFC1918
                if (b[0] == 127) return true;                                // 127.0.0.0/8 环回
                if (b[0] == 169 && b[1] == 254) return true;                 // 169.254.0.0/16 链路本地/云元数据
                if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;    // 172.16.0.0/12 RFC1918
                if (b[0] == 192 && b[1] == 168) return true;                 // 192.168.0.0/16 RFC1918
                if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return true;   // 100.64.0.0/10 CGNAT / 阿里云元数据
                if (b[0] >= 224) return true;                                // 组播/保留
                return false;
            }

            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast || ip.IsIPv6Teredo)
                return true;

            byte[] v6 = ip.GetAddressBytes();
            if (v6.Length == 16 && (v6[0] & 0xFE) == 0xFC) return true;      // fc00::/7 ULA 私网
            return false;
        }

        private static bool IsHostMatch(string host, string allowedDomain)
        {
            return string.Equals(host, allowedDomain, StringComparison.OrdinalIgnoreCase) ||
                   host.EndsWith("." + allowedDomain, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsSafeWebhookUrl(string? url, string? channelType = null)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.IsNullOrEmpty(uri.UserInfo)) return false;

            string host = uri.DnsSafeHost.TrimEnd('.');
            if (string.IsNullOrWhiteSpace(host)) return false;
            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (IPAddress.TryParse(host, out var ip) && IsBlockedIpAddress(ip))
            {
                return false;
            }

            string channel = channelType?.Trim().ToLowerInvariant() ?? string.Empty;
            if (channel == "wecom") return IsHostMatch(host, "qyapi.weixin.qq.com");
            if (channel == "feishu") return IsHostMatch(host, "feishu.cn") || IsHostMatch(host, "larksuite.com");
            if (channel == "dingtalk") return IsHostMatch(host, "oapi.dingtalk.com") || IsHostMatch(host, "dingtalk.com");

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
            lock (s_configLock)
            {
                if (s_cachedConfig != null) return s_cachedConfig.Clone();
            }

            try
            {
                string? sourcePath = File.Exists(ConfigPath) ? ConfigPath : (File.Exists(LegacyConfigPath) ? LegacyConfigPath : null);
                if (sourcePath != null)
                {
                    string json = File.ReadAllText(sourcePath, Encoding.UTF8);
                    var cfg = JsonSerializer.Deserialize<WebhookConfig>(json) ?? new WebhookConfig();
                    cfg.WebhookUrl = UnprotectUrl(cfg.WebhookUrl);
                    lock (s_configLock)
                    {
                        s_cachedConfig = cfg;
                        return cfg.Clone();
                    }
                }
                var defaults = new WebhookConfig();
                lock (s_configLock)
                {
                    s_cachedConfig = defaults;
                    return defaults.Clone();
                }
            }
            catch (Exception ex)
            {
                // 瞬时 IO 故障绝不缓存空白配置（防毒化缓存）
                AppLogger.Warn("WebhookNotificationService.LoadConfig 失败", ex);
                return new WebhookConfig();
            }
        }

        public static void SaveConfig(WebhookConfig config)
        {
            CurrentUser.EnsureAdmin("修改 Webhook 告警配置");
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (config.IsEnabled && !IsSafeWebhookUrl(config.WebhookUrl, config.ChannelType))
            {
                throw new ArgumentException("Webhook 地址未通过安全校验（仅允许公网 HTTPS 及对应官方渠道域名）。");
            }

            Directory.CreateDirectory(ConfigDir);
            var clean = config.Clone();
            clean.WebhookUrl = clean.WebhookUrl?.Trim() ?? string.Empty;

            var toStore = new WebhookConfig
            {
                IsEnabled = clean.IsEnabled,
                ChannelType = clean.ChannelType,
                WebhookUrl = string.IsNullOrWhiteSpace(clean.WebhookUrl) ? string.Empty : ProtectUrl(clean.WebhookUrl),
                NotifyOnShadowIt = clean.NotifyOnShadowIt,
                NotifyOnHardwareDrift = clean.NotifyOnHardwareDrift,
                NotifyOnDuplicateConflict = clean.NotifyOnDuplicateConflict
            };
            string json = JsonSerializer.Serialize(toStore, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ConfigPath, json, Encoding.UTF8);

            lock (s_configLock)
            {
                s_cachedConfig = clean;
            }
        }

        internal static bool IsWebhookApiSuccess(string? responseBody)
        {
            if (string.IsNullOrWhiteSpace(responseBody)) return true;
            try
            {
                using var doc = JsonDocument.Parse(responseBody);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) return true;
                if (root.TryGetProperty("errcode", out var errCode) && errCode.ValueKind == JsonValueKind.Number && errCode.TryGetInt32(out int ec))
                {
                    return ec == 0;
                }
                if (root.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out int c))
                {
                    return c == 0;
                }
                if (root.TryGetProperty("StatusCode", out var sc) && sc.ValueKind == JsonValueKind.Number && sc.TryGetInt32(out int s))
                {
                    return s == 0;
                }
            }
            catch
            {
                // 非 JSON 响应按 HTTP 状态码为准
            }
            return true;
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
                    "CRITICAL" => "[CRITICAL]",
                    "WARNING" => "[WARNING]",
                    "INFO" => "[INFO]",
                    _ => "[ALERT]"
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
                if (!resp.IsSuccessStatusCode) return false;

                string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                bool apiOk = IsWebhookApiSuccess(body);
                if (!apiOk)
                {
                    AppLogger.Warn($"WebhookNotificationService.SendAlertAsync 服务端返回业务错误: {body}");
                }
                return apiOk;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("WebhookNotificationService.SendAlertAsync 发送失败", ex);
                return false;
            }
        }
    }
}
