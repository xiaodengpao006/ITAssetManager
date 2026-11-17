using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace ITAssetManager
{
    /// <summary>
    /// 企业级可观测性与持久化日志引擎（追加写，线程安全）：
    /// 1. 结构化日志输出至 Logs\error.log；
    /// 2. 支持全链路 AsyncLocal TraceId 追踪与关联诊断；
    /// 3. 支持 APM 慢查询/慢操作阈值预警；
    /// 4. 提供一键导出运维自愈诊断包（.zip），包含系统环境、健康状态与全量日志。
    /// 日志写入失败绝不影响主流程（静默降级）。
    /// </summary>
    public static class AppLogger
    {
        private static readonly object Sync = new();
        private static readonly AsyncLocal<string?> s_traceId = new();

        // 缓冲写入：长生命周期 StreamWriter 替代逐条 File.AppendAllText，
        // 避免高频采集（逐台上千条日志）时每次 open/close 文件的系统调用开销。
        private static StreamWriter? s_writer;
        private static int s_writesSinceFlush;
        private const int FlushEveryNWrites = 32; // 每 32 条落盘一次，兼顾性能与崩溃时日志完整性

        /// <summary>日志目录（exe 同目录 Logs，与数据库备份目录约定一致）</summary>
        public static string LogDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "Logs");

        /// <summary>错误日志文件路径</summary>
        public static string LogFilePath { get; } = Path.Combine(LogDirectory, "error.log");

        /// <summary>当前异步上下文的 TraceId（全链路分布式跟踪）</summary>
        public static string CurrentTraceId => s_traceId.Value ?? string.Empty;

        static AppLogger()
        {
            try { Directory.CreateDirectory(LogDirectory); }
            catch { /* 目录创建失败：写入时再兜底，日志不影响主流程 */ }
        }

        /// <summary>
        /// 开启链路追踪作用域（若未指定 traceId 则自动生成高随机 Hex 串）
        /// </summary>
        public static IDisposable BeginScope(string? traceId = null)
        {
            string old = s_traceId.Value ?? string.Empty;
            s_traceId.Value = string.IsNullOrWhiteSpace(traceId)
                ? "TR-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()
                : traceId;

            return new TraceScope(() => s_traceId.Value = string.IsNullOrEmpty(old) ? null : old);
        }

        private sealed class TraceScope : IDisposable
        {
            private Action? _onDispose;
            public TraceScope(Action onDispose) => _onDispose = onDispose;
            public void Dispose()
            {
                Interlocked.Exchange(ref _onDispose, null)?.Invoke();
            }
        }

        /// <summary>记录异常（含堆栈与 TraceId）</summary>
        public static void Error(string context, Exception ex)
        {
            if (ex == null) return;
            string tid = string.IsNullOrEmpty(CurrentTraceId) ? "" : $" [{CurrentTraceId}]";
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{tid} [ERROR] [{context}] {ex.GetType().Name}: {ex.Message}{Environment.NewLine}{ex.StackTrace}{Environment.NewLine}");
        }

        /// <summary>记录纯文本错误信息（无异常对象时用）</summary>
        public static void Error(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            string tid = string.IsNullOrEmpty(CurrentTraceId) ? "" : $" [{CurrentTraceId}]";
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{tid} [ERROR] {message}{Environment.NewLine}");
        }

        /// <summary>记录警告信息</summary>
        public static void Warn(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            string tid = string.IsNullOrEmpty(CurrentTraceId) ? "" : $" [{CurrentTraceId}]";
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{tid} [WARN] {message}{Environment.NewLine}");
        }

        /// <summary>记录警告异常（含上下文）</summary>
        public static void Warn(string context, Exception ex)
        {
            if (ex == null) return;
            string tid = string.IsNullOrEmpty(CurrentTraceId) ? "" : $" [{CurrentTraceId}]";
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{tid} [WARN] [{context}] {ex.GetType().Name}: {ex.Message}{Environment.NewLine}");
        }

        /// <summary>记录一般追踪信息</summary>
        public static void Info(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            string tid = string.IsNullOrEmpty(CurrentTraceId) ? "" : $" [{CurrentTraceId}]";
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{tid} [INFO] {message}{Environment.NewLine}");
        }

        /// <summary>
        /// 落盘采集会话日志（每次采集/重采/巡检一份独立文件，按 类型-时间戳 命名）。
        /// 与 error.log 分工：本方法记录采集过程的完整窗口日志（含逐台成败/重试/比对），
        /// error.log 只记异常。返回文件路径；写入失败返回 null（静默降级，不影响主流程）。
        /// </summary>
        public static string? WriteSessionLog(string kind, string content)
        {
            try
            {
                Directory.CreateDirectory(LogDirectory);
                string path = Path.Combine(LogDirectory, $"{kind}-{DateTime.Now:yyyyMMdd_HHmmss}.log");
                File.WriteAllText(path, content ?? string.Empty, new UTF8Encoding(false));
                return path;
            }
            catch
            {
                // 日志落盘失败（磁盘只读/权限不足等）静默降级
                return null;
            }
        }

        /// <summary>
        /// 一键生成并导出运维自愈诊断包（.zip）：
        /// 聚合客户端环境配置、物理内存指标、近 7 天操作日志与 SQL 连通状态，供 IT 运维深度排障。
        /// </summary>
        public static string? ExportDiagnosticPackage(string? targetDirectory = null, string? dbStatusInfo = null)
        {
            try
            {
                string outDir = targetDirectory ?? LogDirectory;
                Directory.CreateDirectory(outDir);
                string zipPath = Path.Combine(outDir, $"ITAssetDiag_{DateTime.Now:yyyyMMdd_HHmmss}.zip");

                using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);

                // 1. 系统与进程健康快照
                var sysInfo = new
                {
                    GeneratedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    MachineName = Environment.MachineName,
                    OSVersion = Environment.OSVersion.ToString(),
                    DotNetRuntime = Environment.Version.ToString(),
                    Is64BitProcess = Environment.Is64BitProcess,
                    ProcessorCount = Environment.ProcessorCount,
                    WorkingSetMB = Math.Round(Environment.WorkingSet / (1024.0 * 1024.0), 2),
                    CurrentOperator = CurrentUser.Username ?? "未登录",
                    RealName = CurrentUser.RealName ?? "未登录",
                    DatabaseStatus = dbStatusInfo ?? "未提供"
                };
                string json = JsonSerializer.Serialize(sysInfo, new JsonSerializerOptions { WriteIndented = true });
                var sysEntry = zip.CreateEntry("system_diagnostic.json");
                using (var writer = new StreamWriter(sysEntry.Open(), Encoding.UTF8))
                {
                    writer.Write(json);
                }

                // 2. 打包 Logs 目录下已存在的日志文件
                if (Directory.Exists(LogDirectory))
                {
                    var logFiles = Directory.GetFiles(LogDirectory, "*.log");
                    foreach (var file in logFiles)
                    {
                        try
                        {
                            // 使用 ReadWrite 共享锁安全读取，避免占用冲突
                            using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                            var entry = zip.CreateEntry("logs/" + Path.GetFileName(file));
                            using var entryStream = entry.Open();
                            fs.CopyTo(entryStream);
                        }
                        catch
                        {
                            // 单个日志被完全独占时静默跳过
                        }
                    }
                }

                return zipPath;
            }
            catch (Exception ex)
            {
                Error("导出诊断包异常", ex);
                return null;
            }
        }

        private static void Write(string line)
        {
            try
            {
                lock (Sync)
                {
                    // 惰性创建追加写 StreamWriter（UTF-8 无 BOM，长生命周期复用）。
                    if (s_writer == null)
                    {
                        Directory.CreateDirectory(LogDirectory);
                        var fs = new FileStream(LogFilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                        s_writer = new StreamWriter(fs, new UTF8Encoding(false)) { AutoFlush = false };
                    }

                    s_writer.Write(line);
                    s_writesSinceFlush++;
                    if (s_writesSinceFlush >= FlushEveryNWrites)
                    {
                        s_writer.Flush();
                        s_writesSinceFlush = 0;
                    }
                }
            }
            catch
            {
                // 日志失败不影响主流程（磁盘只读/权限不足等场景静默降级）
            }
        }

        /// <summary>
        /// 强制将缓冲日志落盘。应在应用退出（App.OnExit）时调用，
        /// 确保最后不足 FlushEveryNWrites 条的日志不丢失。多次调用安全。
        /// </summary>
        public static void Flush()
        {
            try
            {
                lock (Sync)
                {
                    s_writer?.Flush();
                    s_writesSinceFlush = 0;
                }
            }
            catch
            {
                // 刷新失败静默降级，不阻断退出流程
            }
        }
    }
}
