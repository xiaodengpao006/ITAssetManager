using System;
using System.IO;
using System.Text;

namespace ITAssetManager
{
    /// <summary>
    /// 持久化错误日志（追加写，线程安全）：运行时异常写入 exe 同目录 Logs\error.log。
    /// 背景：多数窗口 catch 只弹 MessageBox（用户可见但不可追溯），部分路径仅 Console.WriteLine
    /// （只有调试可见）——发生问题后无法事后定位。本类统一落盘，供运维/开发排查。
    /// 日志写入失败绝不影响主流程（静默降级）。
    /// </summary>
    public static class AppLogger
    {
        private static readonly object Sync = new();

        /// <summary>日志目录（exe 同目录 Logs，与数据库备份目录约定一致）</summary>
        public static string LogDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "Logs");

        /// <summary>错误日志文件路径</summary>
        public static string LogFilePath { get; } = Path.Combine(LogDirectory, "error.log");

        static AppLogger()
        {
            try { Directory.CreateDirectory(LogDirectory); }
            catch { /* 目录创建失败：写入时再兜底，日志不影响主流程 */ }
        }

        /// <summary>记录异常（含堆栈）</summary>
        public static void Error(string context, Exception ex)
        {
            if (ex == null) return;
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{context}] {ex.GetType().Name}: {ex.Message}{Environment.NewLine}{ex.StackTrace}{Environment.NewLine}");
        }

        /// <summary>记录纯文本错误信息（无异常对象时用）</summary>
        public static void Error(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
        }

        /// <summary>记录警告信息</summary>
        public static void Warn(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [WARN] {message}{Environment.NewLine}");
        }

        /// <summary>记录警告异常（含上下文）</summary>
        public static void Warn(string context, Exception ex)
        {
            if (ex == null) return;
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [WARN] [{context}] {ex.GetType().Name}: {ex.Message}{Environment.NewLine}");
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

        private static void Write(string line)
        {
            try
            {
                lock (Sync)
                {
                    File.AppendAllText(LogFilePath, line, new UTF8Encoding(false));
                }
            }
            catch
            {
                // 日志失败不影响主流程（磁盘只读/权限不足等场景静默降级）
            }
        }
    }
}
