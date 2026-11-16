using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace ITAssetManager.Wpf.Services
{
    /// <summary>
    /// 企业级即时协同告警通道服务（支持 企业微信 / 飞书 / 钉钉 Webhook 告警推送）
    /// </summary>
    public sealed class WebhookNotificationService
    {
        private static readonly HttpClient HttpClient = new() { Timeout = TimeSpan.FromSeconds(5) };
        private static readonly string ConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "webhook_settings.json");

        public sealed class WebhookConfig
        {
            public bool IsEnabled { get; set; } = false;
            public string ChannelType { get; set; } = "WeCom"; // WeCom (企业微信), Feishu (飞书), DingTalk (钉钉), Custom (自定义)
            public string WebhookUrl { get; set; } = string.Empty;
            public bool NotifyOnShadowIt { get; set; } = true;
            public bool NotifyOnHardwareDrift { get; set; } = true;
            public bool NotifyOnDuplicateConflict { get; set; } = true;
        }

        public static WebhookConfig LoadConfig()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                    return JsonSerializer.Deserialize<WebhookConfig>(json) ?? new WebhookConfig();
                }
            }
            catch { }
            return new WebhookConfig();
        }

        public static void SaveConfig(WebhookConfig config)
        {
            try
            {
                string json = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigPath, json, Encoding.UTF8);
            }
            catch { }
        }

        /// <summary>
        /// 异步发送结构化 Markdown 资产风险告警
        /// </summary>
        public static async Task<bool> SendAlertAsync(string title, string content, string severity = "WARNING")
        {
            var config = LoadConfig();
            if (!config.IsEnabled || string.IsNullOrWhiteSpace(config.WebhookUrl)) return false;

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
                    // 飞书自定义机器人格式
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
                    // 钉钉自定义机器人格式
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
                    // 默认：企业微信群机器人格式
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
                var resp = await HttpClient.PostAsync(config.WebhookUrl, reqContent);
                return resp.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }
    }
}
