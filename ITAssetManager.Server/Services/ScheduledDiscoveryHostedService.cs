using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ITAssetManager.Server.Services
{
    /// <summary>
    /// 企业级无头后台定时巡检与资产自动发现守护服务 (Scheduled Discovery Daemon)
    /// 解决痛点：传统 IT 资产软件高度依赖管理员坐在电脑前手动打开 UI 点“开始扫描”；
    /// 本服务运行于 Linux/Windows 服务器后端无头 (Headless) 模式下，按定时周期或 Cron
    /// 自动在深夜/业务低峰期执行静默网络嗅探、异构协议采集与 CMDB 对账归并。
    /// </summary>
    public class ScheduledDiscoveryHostedService : BackgroundService
    {
        private readonly ILogger<ScheduledDiscoveryHostedService> _logger;
        private readonly AssetRepository _assetRepository;
        private readonly CronSchedule? _cron;
        private readonly int _batchSize;
        private readonly int _concurrency;
        private readonly List<string> _extraSubnets = new();
        private DateTime _lastRunTime = DateTime.MinValue;
        private bool _isRunning = false;
        private string _lastSummary = "就绪 (等待首次触发或计划调度)";
        private string _scheduleDisplay = "每 6 小时（默认）";

        public ScheduledDiscoveryHostedService(
            ILogger<ScheduledDiscoveryHostedService> logger,
            AssetRepository assetRepository,
            IConfiguration configuration)
        {
            _logger = logger;
            _assetRepository = assetRepository;

            // 从 appsettings.json 读取调度计划；Cron 非法时回退为每 6 小时，保证服务不因配置错误而停摆。
            string cronExpr = configuration["DiscoverySchedule:Cron"] ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(cronExpr))
            {
                try
                {
                    _cron = CronSchedule.Parse(cronExpr);
                    _scheduleDisplay = $"Cron [{cronExpr}]";
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "【无头巡检】Cron 表达式非法，回退为每 6 小时: {Cron}", cronExpr);
                }
            }

            _batchSize = configuration.GetValue("DiscoverySchedule:BatchSize", 128);
            if (_batchSize <= 0) _batchSize = 128;
            _concurrency = configuration.GetValue("DiscoverySchedule:Concurrency", 8);
            if (_concurrency <= 0 || _concurrency > 64) _concurrency = 8;

            string subnets = configuration["DiscoverySchedule:Subnets"] ?? string.Empty;
            _extraSubnets.AddRange(subnets.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim()).Where(s => s.Length > 0));
        }

        public (bool IsRunning, DateTime LastRun, string Summary) GetStatus()
            => (_isRunning, _lastRunTime, _lastSummary);

        /// <summary>当前生效的调度计划描述（供 WPF/API 展示，避免 UI 上配置与实际脱节）</summary>
        public string ScheduleDisplay => _scheduleDisplay;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("企业级资产定时巡检后台守护进程已启动，调度计划：{Schedule}", _scheduleDisplay);

            // 启动后先等待 30 秒，确保数据库与网络基础设施初始化就绪
            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
            catch (OperationCanceledException) { return; }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await RunDiscoveryCycleAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "后台定时资产巡检轮询执行异常");
                }

                try
                {
                    TimeSpan delay;
                    if (_cron != null)
                    {
                        DateTime next = _cron.GetNextOccurrence(DateTime.Now);
                        delay = next - DateTime.Now;
                        _logger.LogInformation("【无头巡检】下一次计划执行时间：{Next:yyyy-MM-dd HH:mm}", next);
                    }
                    else
                    {
                        delay = TimeSpan.FromHours(6); // 缺省回退：每 6 小时
                    }
                    if (delay < TimeSpan.Zero) delay = TimeSpan.FromMinutes(1);
                    await Task.Delay(delay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            _logger.LogInformation("企业级资产定时巡检守护进程已退出。");
        }

        /// <summary>
        /// 将 CIDR（如 10.190.48.0/24）展开为具体 IPv4 列表。使用 32 位无符号整数按位计算，
        /// 跳过网络号与广播号，最多展开 /16（65534 个）以防配置失误造成超大扫描。
        /// </summary>
        private static IEnumerable<string> ExpandCidr(string cidr)
        {
            if (string.IsNullOrWhiteSpace(cidr)) yield break;
            string[] parts = cidr.Trim().Split('/');
            if (parts.Length != 2 || !System.Net.IPAddress.TryParse(parts[0], out var ip) ||
                ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
                !int.TryParse(parts[1], out int prefix) || prefix < 16 || prefix > 32)
                throw new ArgumentException($"非法 CIDR: {cidr}");

            uint baseAddr = 0;
            foreach (var b in ip.GetAddressBytes()) baseAddr = (baseAddr << 8) | b;
            uint mask = prefix == 32 ? uint.MaxValue : (uint.MaxValue << (32 - prefix));
            uint network = baseAddr & mask;
            uint hostCount = (uint.MaxValue >> prefix) + 1; // 2^(32-prefix)
            if (hostCount > 65536) throw new ArgumentException($"CIDR 范围过大（最多 /16）: {cidr}");

            for (uint i = 1; i < hostCount - 1; i++) // 跳过网络号与广播号
            {
                uint addr = network + i;
                yield return $"{(addr >> 24) & 0xFF}.{(addr >> 16) & 0xFF}.{(addr >> 8) & 0xFF}.{addr & 0xFF}";
            }
        }

        /// <summary>
        /// 手动或按计划触发单次完整的无头发现与对账周期
        /// </summary>
        public async Task<string> TriggerManualRunAsync(CancellationToken ct = default)
        {
            if (_isRunning) return "巡检任务正在执行中，请勿重复触发";
            return await RunDiscoveryCycleAsync(ct);
        }

        private async Task<string> RunDiscoveryCycleAsync(CancellationToken ct)
        {
            if (_isRunning) return "任务进行中";
            _isRunning = true;
            _lastRunTime = DateTime.Now;

            try
            {
                _logger.LogInformation("【无头巡检】开始执行后台全网资产静默发现周期...");

                // 1. 获取现有 CMDB 全量存量资产基线
                var existingAssets = await _assetRepository.GetAllAssetsForReportAsync();
                _logger.LogInformation("【无头巡检】载入存量资产基线共 {Count} 台", existingAssets.Count);

                // 2. 收集需要扫描的目标主机清单（存量资产的 IP/主机名）
                var candidateHosts = existingAssets
                    .Where(a => !string.IsNullOrWhiteSpace(a.IPAddress))
                    .Select(a => a.IPAddress.Split(';').First().Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(_batchSize) // 单批上限（appsettings 可配）
                    .ToList();

                // 2b. 若配置了额外网段，展开为待探测 IP（发现存量库之外的影子资产）
                foreach (var cidr in _extraSubnets)
                {
                    try
                    {
                        foreach (var ip in ExpandCidr(cidr))
                        {
                            if (candidateHosts.Count >= _batchSize) break;
                            if (!candidateHosts.Contains(ip, StringComparer.OrdinalIgnoreCase))
                                candidateHosts.Add(ip);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "【无头巡检】网段展开失败: {Cidr}", cidr);
                    }
                }

                if (candidateHosts.Count == 0)
                {
                    _lastSummary = "当前存量库中暂无可探测 IP 地址";
                    return _lastSummary;
                }

                _logger.LogInformation("【无头巡检】将探测 {Count} 个目标端点...", candidateHosts.Count);

                // 3. 构建默认通用/LAPS 凭据
                var credentials = new DiscoveryCredentials
                {
                    UseCurrentUser = true,
                    UseLaps = true, // 默认开启 Windows LAPS 动态免密解析
                    ProtocolMode = "Auto"
                };

                int successCount = 0;
                int driftCount = 0;
                int mergedCount = 0;
                int offlineCount = 0;
                int offlineWarnCount = 0;
                int driftWarnCount = 0;
                var statusEngine = AssetStatusAutomationEngine.Instance;
                var failedHosts = new ConcurrentBag<string>();

                // 落一条采集任务记录，供“连续离线 streak”统计与历史追溯使用
                int taskId = await _assetRepository.CreateDiscoveryTaskAsync(
                    $"无头巡检-{DateTime.Now:yyyy-MM-dd HH:mm}", candidateHosts.Count,
                    string.Join(";", candidateHosts), "无头巡检");

                // 4. 并发多协议无头探测（并发度 appsettings 可配）
                using var semaphore = new SemaphoreSlim(_concurrency);
                var tasks = candidateHosts.Select(async host =>
                {
                    await semaphore.WaitAsync(ct);
                    try
                    {
                        var result = await AssetDiscoveryService.CollectWithRetryAsync(
                            host,
                            credentials,
                            maxRetries: 1,
                            cancellationToken: ct,
                            options: CollectOptions.FromMode(AssetDiscoveryService.CollectModeQuick));

                        if (result.Success)
                        {
                            Interlocked.Increment(ref successCount);

                            // 探测成功 = 真实在线：刷新网络心跳（状态机失联判定权威口径）
                            var matchedByIp = existingAssets.FirstOrDefault(a =>
                                !string.IsNullOrWhiteSpace(a.IPAddress) &&
                                a.IPAddress.Split(';').Any(x => string.Equals(x.Trim(), host, StringComparison.OrdinalIgnoreCase)));
                            if (matchedByIp != null)
                            {
                                await _assetRepository.TouchAssetNetworkSeenAsync(matchedByIp.SwNo);
                            }

                            // 5. 对账引擎审计
                            var rec = AssetReconciliationEngine.Reconcile(result, existingAssets);
                            if (rec.Status == AssetReconciliationEngine.ReconciliationStatus.HardwareDrift)
                            {
                                Interlocked.Increment(ref driftCount);
                                _logger.LogWarning("【无头巡检 告警】发现硬件漂移：主机 {Host} ({SwNo}) -> {Summary}",
                                    host, rec.MatchedSwNo, rec.DriftSummary);

                                // 硬件私拆/减配 → 写入状态建议池（高危），不再只记日志
                                if (!string.IsNullOrWhiteSpace(rec.MatchedSwNo))
                                {
                                    var driftItem = new StatusRecommendationItem
                                    {
                                        SwNo = rec.MatchedSwNo,
                                        AssetName = host,
                                        CurrentStatus = rec.MatchedAsset?.Status ?? string.Empty,
                                        RecommendedStatus = rec.MatchedAsset?.Status ?? string.Empty,
                                        TriggerType = StatusTransitionTrigger.HardwareDrift,
                                        Reason = $"【无头巡检-硬件漂移】：{rec.DriftSummary}" +
                                                 (rec.IsUnauthorizedDowngrade ? "（检测到未经授权的减配/私拆嫌疑，请立即现场核查！）" : ""),
                                        RiskLevel = rec.IsUnauthorizedDowngrade ? "高风险" : "中风险",
                                        Confidence = rec.IsUnauthorizedDowngrade ? 98 : 90,
                                        Department = rec.MatchedAsset?.Department ?? string.Empty,
                                        OwnerName = rec.MatchedAsset?.OwnerName ?? string.Empty,
                                        IpAddress = host
                                    };
                                    if (await statusEngine.Repository.AddRecommendationAsync(driftItem))
                                    {
                                        Interlocked.Increment(ref driftWarnCount);
                                        await statusEngine.Repository.RecordStatusAuditLogAsync(
                                            rec.MatchedSwNo, driftItem.CurrentStatus, driftItem.CurrentStatus,
                                            StatusTransitionTrigger.HardwareDrift, driftItem.Reason, driftItem.Confidence,
                                            "无头巡检", rec.DriftSummary);
                                    }
                                }
                            }
                            else if (rec.Status == AssetReconciliationEngine.ReconciliationStatus.MatchAndMerged)
                            {
                                Interlocked.Increment(ref mergedCount);
                            }

                            // 探测在线 → 状态机通电自愈激活 / 报废非法复活拦截
                            if (matchedByIp != null)
                            {
                                try
                                {
                                    await statusEngine.OnDeviceOnlineDiscoveredAsync(
                                        matchedByIp.SwNo, matchedByIp.Status, host,
                                        matchedByIp.OwnerName, "无头巡检");
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogDebug(ex, "【无头巡检】状态机在线联动失败 {Host}", host);
                                }
                            }
                        }
                        else
                        {
                            // 探测失败：连续离线失联预警（基于最近采集任务失败 streak 判定）
                            Interlocked.Increment(ref offlineCount);
                            failedHosts.Add(host);
                            var failedAsset = existingAssets.FirstOrDefault(a =>
                                !string.IsNullOrWhiteSpace(a.IPAddress) &&
                                a.IPAddress.Split(';').Any(x => string.Equals(x.Trim(), host, StringComparison.OrdinalIgnoreCase)));
                            if (failedAsset != null)
                            {
                                bool warned = await statusEngine.OnDeviceOfflineDetectedAsync(
                                    failedAsset.SwNo, host, failedAsset.Status,
                                    failedAsset.OwnerName, failedAsset.Department,
                                    offlineStreakThreshold: 2, operatorName: "无头巡检");
                                if (warned) Interlocked.Increment(ref offlineWarnCount);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogDebug(ex, "【无头巡检】探测主机 {Host} 失败", host);
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                });

                await Task.WhenAll(tasks);

                // 回填本次巡检任务（含失败主机列表），作为后续“连续离线”判定的历史依据
                if (taskId > 0)
                {
                    await _assetRepository.CompleteDiscoveryTaskAsync(
                        taskId, successCount, offlineCount, "已完成",
                        $"成功 {successCount} / 离线 {offlineCount} / 漂移 {driftCount}",
                        string.Join(";", failedHosts));
                }

                _lastSummary = $"巡检完成：探测 {candidateHosts.Count} 台，成功 {successCount} 台，离线 {offlineCount} 台(新增预警 {offlineWarnCount})，归并 {mergedCount} 台，硬件漂移 {driftCount} 台(新增预警 {driftWarnCount})";
                _logger.LogInformation("【无头巡检】{Summary}", _lastSummary);
                return _lastSummary;
            }
            catch (Exception ex)
            {
                _lastSummary = $"巡检异常中断：{ex.Message}";
                _logger.LogError(ex, "【无头巡检】执行失败");
                return _lastSummary;
            }
            finally
            {
                _isRunning = false;
            }
        }
    }
}
