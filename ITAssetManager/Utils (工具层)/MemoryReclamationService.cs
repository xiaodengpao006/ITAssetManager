using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 全球企业级 7×24 小时不关机显存与内存物理回收中枢 (SPA Resource Reclamation Service)
    /// 解决 WPF 监控大屏与运维笔记本长期挂机运行下，Direct3D 位图缓存、WPF 视觉树句柄与弱引用堆持续膨胀的痛点。
    /// </summary>
    public static class MemoryReclamationService
    {
        [DllImport("psapi.dll", SetLastError = true)]
        private static extern int EmptyWorkingSet(IntPtr hwProc);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        private static CancellationTokenSource? _cts;
        // 以 long Ticks 存储并通过 Interlocked 读写，消除 UI 线程写 / 后台任务读之间的
        // 跨线程撕裂风险（DateTime 为 8 字节结构，在 32 位进程读取可能非原子）。
        private static long _lastUserActivityTicks = DateTime.Now.Ticks;
        private static readonly object _syncLock = new();

        /// <summary>
        /// 记录最近一次用户活动时间戳（鼠标移动、按键、页面切换）
        /// </summary>
        public static void RecordUserActivity()
        {
            Interlocked.Exchange(ref _lastUserActivityTicks, DateTime.Now.Ticks);
        }

        /// <summary>
        /// 启动后台空闲显存与工作集压缩探针
        /// </summary>
        public static void StartMonitoring(int checkIntervalMinutes = 5, int idleThresholdMinutes = 10, long maxWorkingSetBytes = 300 * 1024 * 1024)
        {
            lock (_syncLock)
            {
                if (_cts != null) return;
                _cts = new CancellationTokenSource();
                var token = _cts.Token;

                Task.Run(async () =>
                {
                    while (!token.IsCancellationRequested)
                    {
                        try
                        {
                            await Task.Delay(TimeSpan.FromMinutes(checkIntervalMinutes), token);
                            if (token.IsCancellationRequested) break;

                            long lastTicks = Interlocked.Read(ref _lastUserActivityTicks);
                            var idleTime = DateTime.Now - new DateTime(lastTicks);
                            var currentWorkingSet = Process.GetCurrentProcess().WorkingSet64;

                            // 当满足空闲阈值且工作集较高，或工作集超限时，静默触发物理内存深度整理
                            if (idleTime.TotalMinutes >= idleThresholdMinutes || currentWorkingSet > maxWorkingSetBytes)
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
        /// 停止后台探针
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
        /// 执行一次显式内存与工作集物理压缩
        /// </summary>
        public static void TrimMemory()
        {
            try
            {
                long beforeBytes = Process.GetCurrentProcess().WorkingSet64;

                // 1. 托管堆弱引用与高代垃圾回收
                GC.Collect(2, GCCollectionMode.Optimized, false, false);
                GC.WaitForPendingFinalizers();

                // 2. Windows 物理工作集压缩与系统页框返还
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    IntPtr handle = Process.GetCurrentProcess().Handle;
                    EmptyWorkingSet(handle);
                    SetProcessWorkingSetSize(handle, -1, -1);
                }

                long afterBytes = Process.GetCurrentProcess().WorkingSet64;
                long freedMb = (beforeBytes - afterBytes) / 1024 / 1024;
                if (freedMb > 5)
                {
                    AppLogger.Info($"[7×24内存物理回收] 成功释放 {freedMb} MB 内存，当前常驻工作集: {afterBytes / 1024 / 1024} MB");
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("MemoryReclamationService.TrimMemory", ex);
            }
        }
    }
}
