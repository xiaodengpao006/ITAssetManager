using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 7×24 长期运行空闲托管内存温和整理服务：
    /// 仅在检测到用户真实空闲且托管堆明显偏高时，执行一次非阻塞 GCCollectionMode.Optimized 整理。
    /// 严禁调用 EmptyWorkingSet / SetProcessWorkingSetSize(-1,-1) 强行驱逐活跃页面（会导致严重缺页中断卡顿）。
    /// </summary>
    public static class MemoryReclamationService
    {
        private static CancellationTokenSource? _cts;
        // 单调毫秒时钟（Environment.TickCount64），不受系统校时/夏令时跳变影响
        private static long _lastUserActivityMs = Environment.TickCount64;
        private static readonly Lock _syncLock = new();

        /// <summary>
        /// 记录最近一次用户活动时间戳（由 UI 层节流上报）
        /// </summary>
        public static void RecordUserActivity()
        {
            Interlocked.Exchange(ref _lastUserActivityMs, Environment.TickCount64);
        }

        /// <summary>
        /// 启动后台空闲托管堆温和监控探针
        /// </summary>
        public static void StartMonitoring(int checkIntervalMinutes = 10, int idleThresholdMinutes = 15, long maxManagedBytes = 400L * 1024 * 1024)
        {
            lock (_syncLock)
            {
                if (_cts != null) return;
                _cts = new CancellationTokenSource();
                var token = _cts.Token;
                RecordUserActivity();

                _ = Task.Run(async () =>
                {
                    while (!token.IsCancellationRequested)
                    {
                        try
                        {
                            await Task.Delay(TimeSpan.FromMinutes(checkIntervalMinutes), token).ConfigureAwait(false);
                            if (token.IsCancellationRequested) break;

                            long idleMs = Environment.TickCount64 - Interlocked.Read(ref _lastUserActivityMs);
                            bool isIdle = idleMs >= idleThresholdMinutes * 60_000L;
                            long managedBytes = GC.GetTotalMemory(forceFullCollection: false);

                            // 仅在“用户确实空闲 且 托管堆超过阈值”时触发温和回收，绝不在用户交互中打断 UI
                            if (isIdle && managedBytes > maxManagedBytes)
                            {
                                TrimMemory();
                            }
                        }
                        catch (OperationCanceledException) { break; }
                        catch (Exception ex)
                        {
                            AppLogger.Error("MemoryReclamationService.MonitoringLoop", ex);
                        }
                    }
                }, token);
            }
        }

        /// <summary>
        /// 停止后台探针（应在 App.OnExit 中调用）
        /// </summary>
        public static void StopMonitoring()
        {
            lock (_syncLock)
            {
                _cts?.Cancel();
                _cts?.Dispose();
                _cts = null;
            }
        }

        /// <summary>
        /// 执行一次温和的非阻塞高代垃圾回收（不使用 EmptyWorkingSet 避免缺页风暴）
        /// </summary>
        public static void TrimMemory()
        {
            try
            {
                long beforeBytes = GC.GetTotalMemory(forceFullCollection: false);
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false, compacting: false);
                long afterBytes = GC.GetTotalMemory(forceFullCollection: false);
                long freedMb = (beforeBytes - afterBytes) / (1024 * 1024);
                if (freedMb > 5)
                {
                    using var proc = Process.GetCurrentProcess();
                    AppLogger.Info($"[空闲内存整理] 回收托管堆 {freedMb} MB，当前常驻工作集: {proc.WorkingSet64 / (1024 * 1024)} MB");
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("MemoryReclamationService.TrimMemory", ex);
            }
        }
    }
}
