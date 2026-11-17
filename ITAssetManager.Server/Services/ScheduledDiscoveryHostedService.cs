using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
        private DateTime _lastRunTime = DateTime.MinValue;
        private bool _isRunning = false;
        private string _lastSummary = "就绪 (等待首次触发或计划调度)";

        public ScheduledDiscoveryHostedService(
            ILogger<ScheduledDiscoveryHostedService> logger,
            AssetRepository assetRepository)
        {
            _logger = logger;
            _assetRepository = assetRepository;
        }

        public (bool IsRunning, DateTime LastRun, string Summary) GetStatus()
            => (_isRunning, _lastRunTime, _lastSummary);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("企业级资产定时巡检后台守护进程已启动。");

            // 启动后先等待 30 秒，确保数据库与网络基础设施初始化就绪
            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
            catch (OperationCanceledException) { return; }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // 默认每 6 小时自动巡检一次（夜间 02:00~06:00 尤佳）
                    await RunDiscoveryCycleAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "后台定时资产巡检轮询执行异常");
                }

                try
                {
                    await Task.Delay(TimeSpan.FromHours(6), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            _logger.LogInformation("企业级资产定时巡检守护进程已退出。");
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
                    .Take(128) // 单批合理上限防洪
                    .ToList();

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

                // 4. 并发多协议无头探测（并发度 8）
                using var semaphore = new SemaphoreSlim(8);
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
