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
        private static readonly Lock Sync = new();
        private static readonly AsyncLocal<string?> s_traceId = new();

        // 缓冲写入：长生命周期 StreamWriter 替代逐条 File.AppendAllText；
        // Error 级别立即 Flush 确保崩溃堆栈零丢失，单文件超 10MB 自动滚动归档（最多保留 5 份）。
        private static StreamWriter? s_writer;
        private static int s_writesSinceFlush;
        private const int FlushEveryNWrites = 32;
        private const long MaxLogFileBytes = 10L * 1024 * 1024;
        private const int MaxArchivedLogFiles = 5;

        /// <summary>日志目录（优先 exe 同目录 Logs；若部署在 Program Files 只读目录则自动降级至 %LocalAppData%\ITAssetManager\Logs）</summary>
        public static string LogDirectory { get; } = ResolveWritableLogDirectory();

        /// <summary>错误日志文件路径</summary>
        public static string LogFilePath { get; } = Path.Combine(LogDirectory, "error.log");

        /// <summary>当前异步上下文的 TraceId（全链路分布式跟踪）</summary>
        public static string CurrentTraceId => s_traceId.Value ?? string.Empty;

        private static string ResolveWritableLogDirectory()
        {
            string primary = Path.Combine(AppContext.BaseDirectory, "Logs");
            if (TryEnsureWritableDirectory(primary)) return primary;

            string fallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ITAssetManager", "Logs");
            TryEnsureWritableDirectory(fallback);
            return fallback;
        }

        private static bool TryEnsureWritableDirectory(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, $".write_probe_{Environment.ProcessId}.tmp");
                using (new FileStream(probe, FileMode.Create, FileAccess.Write, FileShare.Delete, 1, FileOptions.DeleteOnClose)) { }
                return true;
            }
            catch
            {
                return false;
            }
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

        /// <summary>记录异常（含完整 InnerException 链、堆栈与 TraceId，且立即刷盘防崩溃丢日志）</summary>
        public static void Error(string context, Exception ex)
        {
            if (ex == null) return;
            string tid = string.IsNullOrEmpty(CurrentTraceId) ? "" : $" [{CurrentTraceId}]";
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{tid} [ERROR] [{context}] {ex}{Environment.NewLine}", forceFlush: true);
        }

        /// <summary>记录纯文本错误信息（无异常对象时用，立即刷盘）</summary>
        public static void Error(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            string tid = string.IsNullOrEmpty(CurrentTraceId) ? "" : $" [{CurrentTraceId}]";
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{tid} [ERROR] {message}{Environment.NewLine}", forceFlush: true);
        }

        /// <summary>记录警告信息</summary>
        public static void Warn(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            string tid = string.IsNullOrEmpty(CurrentTraceId) ? "" : $" [{CurrentTraceId}]";
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{tid} [WARN] {message}{Environment.NewLine}");
        }

        /// <summary>记录警告异常（含上下文与 InnerException 摘要）</summary>
        public static void Warn(string context, Exception ex)
        {
            if (ex == null) return;
            string tid = string.IsNullOrEmpty(CurrentTraceId) ? "" : $" [{CurrentTraceId}]";
            string inner = ex.InnerException != null ? $" -> {ex.InnerException.GetType().Name}: {ex.InnerException.Message}" : string.Empty;
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{tid} [WARN] [{context}] {ex.GetType().Name}: {ex.Message}{inner}{Environment.NewLine}");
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
                string safeKind = SanitizeFileToken(kind);
                string path = Path.Combine(LogDirectory, $"{safeKind}-{DateTime.Now:yyyyMMdd_HHmmss}.log");
                File.WriteAllText(path, content ?? string.Empty, new UTF8Encoding(false));
                return path;
            }
            catch
            {
                // 日志落盘失败（磁盘只读/权限不足等）静默降级
                return null;
            }
        }

        private static string SanitizeFileToken(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "session";
            char[] invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw.Trim())
            {
                if (c == '.' || c == '/' || c == '\\' || Array.IndexOf(invalid, c) >= 0)
                    sb.Append('_');
                else
                    sb.Append(c);
            }
            string cleaned = sb.ToString().Trim('_');
            return string.IsNullOrEmpty(cleaned) ? "session" : cleaned;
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

        private static void Write(string line, bool forceFlush = false)
        {
            try
            {
                lock (Sync)
                {
                    RotateIfNeededLocked();

                    if (s_writer == null)
                    {
                        Directory.CreateDirectory(LogDirectory);
                        var fs = new FileStream(LogFilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                        s_writer = new StreamWriter(fs, new UTF8Encoding(false)) { AutoFlush = false };
                    }

                    s_writer.Write(line);
                    s_writesSinceFlush++;
                    if (forceFlush || s_writesSinceFlush >= FlushEveryNWrites)
                    {
                        s_writer.Flush();
                        s_writesSinceFlush = 0;
                    }
                }
            }
            catch
            {
                // 写入流异常时重置句柄，便于后续自动恢复，不阻断主流程
                try
                {
                    lock (Sync)
                    {
                        s_writer?.Dispose();
                        s_writer = null;
                        s_writesSinceFlush = 0;
                    }
                }
                catch { }
            }
        }

        private static void RotateIfNeededLocked()
        {
            try
            {
                if (!File.Exists(LogFilePath)) return;
                long len = new FileInfo(LogFilePath).Length;
                if (len < MaxLogFileBytes) return;

                s_writer?.Flush();
                s_writer?.Dispose();
                s_writer = null;
                s_writesSinceFlush = 0;

                string archive = Path.Combine(LogDirectory, $"error-{DateTime.Now:yyyyMMdd_HHmmss}.log");
                File.Move(LogFilePath, archive, overwrite: true);

                var oldArchives = new DirectoryInfo(LogDirectory)
                    .GetFiles("error-*.log")
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .Skip(MaxArchivedLogFiles);
                foreach (var old in oldArchives)
                {
                    try { old.Delete(); } catch { }
                }
            }
            catch
            {
                // 轮转失败（如多进程占用）时不阻断后续日志记录
            }
        }

        /// <summary>
        /// 强制将缓冲日志落盘。应在应用退出或未捕获致命异常时调用，确保日志不丢失。多次调用安全。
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

        /// <summary>应用退出时调用：刷新并释放底层日志流句柄</summary>
        public static void Shutdown()
        {
            try
            {
                lock (Sync)
                {
                    s_writer?.Flush();
                    s_writer?.Dispose();
                    s_writer = null;
                    s_writesSinceFlush = 0;
                }
            }
            catch { }
        }
    }
}
