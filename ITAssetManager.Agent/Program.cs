using System.Text;
using System.Text.Json;
using ITAssetManager;

namespace ITAssetManager.Agent
{
    /// <summary>
    /// IT 资产本地采集 Agent：由域控 GPO 登录脚本（ITAssetCollect.bat）在客户端本机触发。
    ///
    /// 为什么本地采集 100% 成功：Agent 在被采集机器本地运行，读取本机 WMI/注册表属于本地操作，
    /// 不需要跨网络远程 WMI——天然绕过 RPC 135/动态端口防火墙拦截、DCOM 命名空间权限、
    /// UAC 远程令牌过滤（LocalAccountTokenFilterPolicy）三大障碍。
    ///
    /// 运行流程：单实例防护 → 读配置(命令行优先，回退 agent.json) → 补传历史 spool →
    /// 本地采集 → JSON POST 上报接收服务 → 失败落盘 spool 待下次登录自动补传。
    /// </summary>
    internal static class Program
    {
        /// <summary>Agent 数据目录：%LOCALAPPDATA%\ITAssetAgent（日志 + spool）</summary>
        private static readonly string DataDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ITAssetAgent");

        private static readonly string LogPath = Path.Combine(DataDir, "agent.log");
        private static readonly string SpoolDir = Path.Combine(DataDir, "spool");

        /// <summary>单次 HTTP 上报超时（登录脚本场景不宜久等）</summary>
        private static readonly TimeSpan HttpTimeout = TimeSpan.FromSeconds(30);

        /// <summary>上报重试次数（含首次）：全部失败才落 spool</summary>
        private const int PostAttempts = 2;

        private static int Main(string[] args)
        {
            // 单实例防护：登录脚本可能因策略重放/多策略叠加重复触发，同一时刻只允许一个采集
            using Mutex mutex = new Mutex(true, @"Global\ITAssetAgent_Collect", out bool firstInstance);
            if (!firstInstance)
            {
                Log("已有采集实例在运行，本次跳过。");
                return 0;
            }

            try
            {
                AgentConfig config = LoadConfig(args);
                if (string.IsNullOrWhiteSpace(config.ApiBaseUrl))
                {
                    Log("配置缺失：未指定 API 地址（--api 或 agent.json 的 ApiBaseUrl），无法上报。");
                    return 2;
                }

                Log($"==== 采集开始（{Environment.MachineName}） 模式={config.Mode} API={config.ApiBaseUrl} ====");

                // 1) 先补传历史失败的上报（离线机器恢复联网后，下次登录自动追平）
                RetrySpooledReportsAsync(config).GetAwaiter().GetResult();

                // 2) 本地采集：Collect 检测到目标是本机后走本地 WMI scope（无 RPC/凭据要求）
                CollectOptions options = CollectOptions.FromMode(config.Mode);
                MachineDiscoveryResult result = AssetDiscoveryService.Collect(
                    Environment.MachineName,
                    new DiscoveryCredentials { UseCurrentUser = true },
                    default,
                    options);

                if (!result.Success)
                {
                    Log("本地采集失败：" + result.ErrorMessage);
                    return 3;
                }

                Log($"本地采集成功：{result.HostName} / {result.HostSN} / 软件 {result.SoftwareCount} 项");

                // 3) 序列化并上报（字段与 MachineDiscoveryResult 对齐，接收端/控制台直接反序列化复用）
                string json = JsonSerializer.Serialize(result);
                bool posted = PostReportAsync(config, json).GetAwaiter().GetResult();

                if (posted)
                {
                    Log("上报成功。");
                    return 0;
                }

                // 4) 上报失败：落盘 spool，下次登录自动补传（不视为致命错误）
                SaveToSpool(json);
                Log("上报失败，已写入 spool 待下次登录补传。");
                return 0;
            }
            catch (Exception ex)
            {
                Log("采集异常：" + ex);
                return 1;
            }
        }

        // ==================== 配置 ====================

        /// <summary>Agent 配置：API 地址 + 共享令牌 + 采集模式</summary>
        private sealed class AgentConfig
        {
            public string ApiBaseUrl { get; set; } = string.Empty;
            public string Token { get; set; } = string.Empty;
            public string Mode { get; set; } = AssetDiscoveryService.CollectModeStandard;
        }

        /// <summary>
        /// 解析配置：命令行参数优先（GPO 脚本可显式注入），缺省回退 exe 同目录 agent.json。
        /// 用法：ITAssetAgent.exe --api http://服务器:5188 --token xxx [--mode 标准|完整|快速]
        /// </summary>
        private static AgentConfig LoadConfig(string[] args)
        {
            AgentConfig config = new AgentConfig();

            // 回退配置：与 exe 同目录的 agent.json（共享盘部署时与 exe 放一起）
            string configPath = Path.Combine(AppContext.BaseDirectory, "agent.json");
            if (File.Exists(configPath))
            {
                try
                {
                    AgentConfig? fromFile = JsonSerializer.Deserialize<AgentConfig>(File.ReadAllText(configPath));
                    if (fromFile != null) config = fromFile;
                }
                catch (Exception ex)
                {
                    Log("agent.json 解析失败，忽略：" + ex.Message);
                }
            }

            // 命令行覆盖（优先级最高）
            for (int i = 0; i + 1 < args.Length; i++)
            {
                switch (args[i].ToLowerInvariant())
                {
                    case "--api": config.ApiBaseUrl = args[++i].TrimEnd('/'); break;
                    case "--token": config.Token = args[++i]; break;
                    case "--mode": config.Mode = args[++i]; break;
                }
            }

            if (!AssetDiscoveryService.CollectModes.Contains(config.Mode))
            {
                config.Mode = AssetDiscoveryService.CollectModeStandard;
            }

            return config;
        }

        // ==================== 上报 ====================

        /// <summary>POST 采集 JSON 到接收服务（带令牌头；重试 <see cref="PostAttempts"/> 次）</summary>
        private static async Task<bool> PostReportAsync(AgentConfig config, string json)
        {
            using HttpClient http = new HttpClient { Timeout = HttpTimeout };

            for (int attempt = 1; attempt <= PostAttempts; attempt++)
            {
                try
                {
                    using HttpRequestMessage request = new HttpRequestMessage(
                        HttpMethod.Post, config.ApiBaseUrl + "/api/agent/report")
                    {
                        Content = new StringContent(json, Encoding.UTF8, "application/json")
                    };
                    if (!string.IsNullOrEmpty(config.Token))
                    {
                        request.Headers.Add("X-Agent-Token", config.Token);
                    }

                    using HttpResponseMessage response = await http.SendAsync(request);
                    if (response.IsSuccessStatusCode) return true;

                    string body = await response.Content.ReadAsStringAsync();
                    Log($"第 {attempt} 次上报被拒（HTTP {(int)response.StatusCode}）：{Truncate(body, 200)}");

                    // 令牌错误等确定性拒绝：重试无益，直接走 spool
                    if ((int)response.StatusCode == 401 || (int)response.StatusCode == 403) return false;
                }
                catch (Exception ex)
                {
                    Log($"第 {attempt} 次上报失败：{ex.Message}");
                }

                if (attempt < PostAttempts) await Task.Delay(TimeSpan.FromSeconds(2));
            }

            return false;
        }

        /// <summary>补传 spool 中的历史上报：成功即删文件（登录时执行一次，离线积压逐次追平）</summary>
        private static async Task RetrySpooledReportsAsync(AgentConfig config)
        {
            if (!Directory.Exists(SpoolDir)) return;

            string[] files = Directory.GetFiles(SpoolDir, "*.json");
            if (files.Length == 0) return;

            Log($"发现 {files.Length} 条历史待补传上报。");
            foreach (string file in files.OrderBy(f => f))
            {
                try
                {
                    string json = File.ReadAllText(file);
                    if (await PostReportAsync(config, json))
                    {
                        File.Delete(file);
                        Log("补传成功：" + Path.GetFileName(file));
                    }
                    else
                    {
                        // 第一条都失败说明服务端暂不可达，剩余的本次不再尝试
                        Log("补传失败，其余留待下次登录。");
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Log("补传异常（" + Path.GetFileName(file) + "）：" + ex.Message);
                }
            }
        }

        /// <summary>本地 spool 最大保留文件数（防止长期断网时无限累积占用磁盘，超过后 FIFO 淘汰最旧文件）</summary>
        private const int MaxSpoolFiles = 10;

        /// <summary>最大日志文件大小（5MB，超出自动轮转）</summary>
        private const long MaxLogFileBytes = 5 * 1024 * 1024;

        /// <summary>上报失败落盘：%LOCALAPPDATA%\ITAssetAgent\spool\report-时间戳.json（带容量限制）</summary>
        private static void SaveToSpool(string json)
        {
            try
            {
                Directory.CreateDirectory(SpoolDir);
                string path = Path.Combine(SpoolDir, $"report-{DateTime.Now:yyyyMMdd-HHmmss}.json");
                File.WriteAllText(path, json, Encoding.UTF8);

                // 容量保护：检查 spool 目录文件数，超出 MaxSpoolFiles 时删除最旧的文件（FIFO 淘汰）
                string[] files = Directory.GetFiles(SpoolDir, "*.json");
                if (files.Length > MaxSpoolFiles)
                {
                    var sorted = files.Select(f => new FileInfo(f)).OrderBy(f => f.CreationTimeUtc).ToList();
                    while (sorted.Count > MaxSpoolFiles)
                    {
                        try
                        {
                            sorted[0].Delete();
                            sorted.RemoveAt(0);
                        }
                        catch { break; }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("spool 落盘失败：" + ex.Message);
            }
        }

        // ==================== 日志 ====================

        /// <summary>追加日志（%LOCALAPPDATA%\ITAssetAgent\agent.log；带 5MB 轮转保护）</summary>
        private static void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                if (File.Exists(LogPath) && new FileInfo(LogPath).Length > MaxLogFileBytes)
                {
                    string oldLog = Path.Combine(DataDir, "agent.log.old");
                    File.Move(LogPath, oldLog, overwrite: true);
                }
                File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}", Encoding.UTF8);
            }
            catch
            {
                // 日志失败不影响采集主流程
            }
        }

        private static string Truncate(string value, int maxLength)
            => value.Length <= maxLength ? value : value.Substring(0, maxLength);
    }
}
