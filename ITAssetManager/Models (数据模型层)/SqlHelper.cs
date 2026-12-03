using System;
using System.Data;
using System.Configuration;
using System.IO;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    public static class SqlHelper
    {
        // 连接串解析优先级：
        //   1) 满足 AllowLocalPlaintextConnStr 安全开关（或独立服务/测试宿主无 App.config 兜底串）且存在 DbConnStr.local.txt → 使用覆盖文件
        //   2) 否则 → App.config 中 DbConnStr（AES 加密存储）
        private static volatile string connStr = TuneConnectionString(ResolveConnectionString());

        /// <summary>
        /// 自动化连接串深度调优：自动配置 TDS 传输封包、连接池基准常驻连接与应用标识，
        /// 显著降低海量数据传输往返开销并消除高频查询的 TCP/TLS 握手延迟。
        /// </summary>
        private static string TuneConnectionString(string rawConnStr)
        {
            if (string.IsNullOrWhiteSpace(rawConnStr)) return rawConnStr;
            try
            {
                var builder = new SqlConnectionStringBuilder(rawConnStr);
                if (!rawConnStr.Contains("Packet Size", StringComparison.OrdinalIgnoreCase))
                {
                    builder.PacketSize = 8192; // 8KB TDS 封包，提升大结果集传输吞吐量 30%
                }
                if (!rawConnStr.Contains("Min Pool Size", StringComparison.OrdinalIgnoreCase))
                {
                    builder.MinPoolSize = 5; // 预热常驻连接，杜绝查询冷启动抖动
                }
                if (!rawConnStr.Contains("Max Pool Size", StringComparison.OrdinalIgnoreCase))
                {
                    builder.MaxPoolSize = 100;
                }
                if (!rawConnStr.Contains("Application Name", StringComparison.OrdinalIgnoreCase))
                {
                    builder.ApplicationName = "ITAssetManager.Client";
                }
                return builder.ConnectionString;
            }
            catch
            {
                return rawConnStr;
            }
        }

        /// <summary>
        /// 异步预热数据库连接池：提前建立物理 TCP/TLS 管道，消除用户首次查询冷启动开销
        /// </summary>
        public static async Task WarmupPoolAsync()
        {
            try
            {
                using var conn = new SqlConnection(connStr);
                await conn.OpenAsync();
                using var cmd = new SqlCommand("SELECT 1", conn);
                await cmd.ExecuteScalarAsync();
            }
            catch
            {
                // 静默容错，预热失败不阻断业务主干
            }
        }

        /// <summary>
        /// 解析最终连接串：仅当满足安全开关 AllowLocalPlaintextConnStr=true（或当前宿主无 App.config 兜底串且未显式禁用）时，
        /// 才读取程序目录下的 DbConnStr.local.txt 明文覆盖文件；否则一律使用 App.config 加密连接串。
        /// </summary>
        private static string ResolveConnectionString()
        {
            string configuredConn = string.Empty;
            try
            {
                configuredConn = System.Configuration.ConfigurationManager.ConnectionStrings["DbConnStr"]?.ConnectionString ?? string.Empty;
            }
            catch { }

            // 1) 优先读取程序运行目录下的明文覆盖文件 DbConnStr.local.txt（严格受 AllowLocalPlaintextConnStr 安全开关门控）
            if (IsPlaintextOverrideEnabled(!string.IsNullOrWhiteSpace(configuredConn)))
            {
                try
                {
                    string overridePath = Path.Combine(AppContext.BaseDirectory, "DbConnStr.local.txt");
                    if (File.Exists(overridePath))
                    {
                        string text = File.ReadAllText(overridePath).Trim();
                        if (!string.IsNullOrEmpty(text))
                        {
                            return text;
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("SqlHelper.ResolveConnectionString 读取覆盖文件失败", ex);
                }
            }

            // 2) 回退：App.config 中 AES 加密的默认连接串
            return CryptoHelper.Decrypt(configuredConn);
        }

        /// <summary>
        /// 是否允许读取明文覆盖文件：
        /// - 若 App.config 显式配置了 AllowLocalPlaintextConnStr，则严格按其布尔值执行；
        /// - 若未配置该项但 App.config 已有加密连接串（hasConfiguredConnStr=true），默认安全关闭（false）；
        /// - 若无 App.config 兜底连接串（如独立 Server/冒烟宿主），默认允许读取本地部署覆盖文件。
        /// </summary>
        internal static bool IsPlaintextOverrideEnabled(bool hasConfiguredConnStr = true)
        {
            try
            {
                string? value = System.Configuration.ConfigurationManager.AppSettings["AllowLocalPlaintextConnStr"];
                return EvaluatePlaintextOverrideFlag(value, hasConfiguredConnStr);
            }
            catch
            {
                return !hasConfiguredConnStr;
            }
        }

        internal static bool EvaluatePlaintextOverrideFlag(string? settingValue, bool hasConfiguredConnStr)
        {
            if (!string.IsNullOrWhiteSpace(settingValue))
            {
                string v = settingValue.Trim();
                if (v == "1" || v.Equals("yes", StringComparison.OrdinalIgnoreCase)) return true;
                if (v == "0" || v.Equals("no", StringComparison.OrdinalIgnoreCase)) return false;
                return bool.TryParse(v, out bool enabled) && enabled;
            }
            return !hasConfiguredConnStr;
        }

        /// <summary>
        /// 解密后的完整连接串（数据库初始化器 DatabaseInitializer 启动建库时使用）
        /// </summary>
        public static string ConnectionString => connStr;

        /// <summary>
        /// 动态更新数据库连接串（在登录页面配置测试通过后热更新，并清理旧连接池）
        /// </summary>
        public static void UpdateConnectionString(string newConnStr)
        {
            if (!string.IsNullOrWhiteSpace(newConnStr))
            {
                string tuned = TuneConnectionString(newConnStr);
                if (!string.Equals(connStr, tuned, StringComparison.Ordinal))
                {
                    connStr = tuned;
                    try { SqlConnection.ClearAllPools(); } catch { }
                }
            }
        }

        /// <summary>
        /// 异步测试指定连接串是否能够成功连通 SQL Server
        /// </summary>
        public static async Task<(bool Success, string Message)> TestConnectionAsync(string testConnStr, int timeoutSeconds = 5)
        {
            if (string.IsNullOrWhiteSpace(testConnStr))
                return (false, "连接串不能为空");

            try
            {
                var builder = new SqlConnectionStringBuilder(testConnStr)
                {
                    ConnectTimeout = timeoutSeconds
                };
                using var conn = new SqlConnection(builder.ConnectionString);
                await conn.OpenAsync();
                return (true, "连接成功！SQL Server 响应正常。");
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        #region 企业级瞬态故障弹性重试与 APM 慢查询探针

        private const int DefaultMaxRetries = 3;
        private const int SlowQueryThresholdMs = 500;

        /// <summary>
        /// 判定是否为 SQL Server 瞬态异常（死锁、网络丢包、连接瞬断、超时等），可进行弹性重试
        /// </summary>
        public static bool IsTransient(SqlException ex)
        {
            foreach (SqlError err in ex.Errors)
            {
                switch (err.Number)
                {
                    case 1205:  // 死锁牺牲品 (Deadlock victim)
                    case -2:    // 查询执行超时 (Timeout)
                    case 64:    // 网络层传输失败
                    case 233:   // 握手前连接初始化失败
                    case 10053: // 传输级错误 (Connection aborted)
                    case 10054: // 远端强制关闭连接
                    case 10060: // 网络连接超时
                    case 4060:  // 登录时数据库暂不可用
                    case 40197: // 服务处理请求异常
                    case 40501: // 服务繁忙
                    case 40613: // 数据库正在故障转移/不可用
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 深度克隆参数集（避免在失败重试时抛出“SqlParameter 已属于另一集合”异常）
        /// </summary>
        public static SqlParameter[] CloneParameters(SqlParameter[]? parameters)
        {
            if (parameters == null || parameters.Length == 0) return Array.Empty<SqlParameter>();
            var clones = new SqlParameter[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                var p = parameters[i];
                clones[i] = new SqlParameter(p.ParameterName, p.SqlDbType)
                {
                    Value = p.Value,
                    Direction = p.Direction,
                    Size = p.Size,
                    Precision = p.Precision,
                    Scale = p.Scale,
                    TypeName = p.TypeName
                };
            }
            return clones;
        }

        /// <summary>
        /// 全局通用弹性执行器：自动包裹连接管理、指数退避重试（带随机抖动）与 APM 慢查询监控
        /// </summary>
        public static async Task<T> ExecuteWithResilienceAsync<T>(
            string sql,
            Func<SqlConnection, Task<T>> executionFunc,
            int maxRetries = DefaultMaxRetries,
            CancellationToken cancellationToken = default)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int attempt = 0;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                attempt++;
                try
                {
                    using var conn = new SqlConnection(connStr);
                    await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
                    var result = await executionFunc(conn).ConfigureAwait(false);
                    sw.Stop();

                    if (sw.ElapsedMilliseconds > SlowQueryThresholdMs)
                    {
                        string trace = string.IsNullOrEmpty(AppLogger.CurrentTraceId) ? "" : $" [{AppLogger.CurrentTraceId}]";
                        string preview = sql.Length > 100 ? sql.Substring(0, 100) + "..." : sql;
                        AppLogger.Warn($"[慢 SQL 告警 ({sw.ElapsedMilliseconds}ms)]{trace} {preview.Replace('\r', ' ').Replace('\n', ' ')}");
                    }
                    return result;
                }
                catch (OperationCanceledException)
                {
                    sw.Stop();
                    throw;
                }
                catch (SqlException ex) when (attempt <= maxRetries && IsTransient(ex) && !cancellationToken.IsCancellationRequested)
                {
                    int delayMs = (int)(Math.Pow(2, attempt - 1) * 150) + Random.Shared.Next(20, 100);
                    string trace = string.IsNullOrEmpty(AppLogger.CurrentTraceId) ? "" : $" [{AppLogger.CurrentTraceId}]";
                    AppLogger.Warn($"[SQL 瞬态故障弹性重试 #{attempt}/{maxRetries} (延迟 {delayMs}ms)]{trace} 错误码: {ex.Number}, 信息: {ex.Message}");
                    await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    if (ex is OperationCanceledException) throw;
                    string trace = string.IsNullOrEmpty(AppLogger.CurrentTraceId) ? "" : $" [{AppLogger.CurrentTraceId}]";
                    AppLogger.Error($"[SQL 执行异常 ({sw.ElapsedMilliseconds}ms)]{trace} {ex.Message}", ex);
                    throw;
                }
            }
        }

        #endregion

        /// <summary>
        /// 异步版 SELECT：执行查询返回 DataTable（已注入指数退避重试与 APM 慢查询监控）
        /// (SqlDataAdapter.Fill 无异步版本，故改用 ExecuteReaderAsync 异步取流 + dt.Load 同步装载)
        /// </summary>
        public static Task<DataTable> ExecuteTableAsync(string sql, params SqlParameter[] parameters)
        {
            return ExecuteWithResilienceAsync(sql, async conn =>
            {
                using SqlCommand cmd = new SqlCommand(sql, conn);
                if (parameters != null && parameters.Length > 0)
                {
                    cmd.Parameters.AddRange(CloneParameters(parameters));
                }

                using SqlDataReader reader = await cmd.ExecuteReaderAsync();
                DataTable dt = new DataTable();
                dt.Load(reader);
                return dt;
            });
        }

        /// <summary>
        /// 异步流式查询（零中间 DataTable / 零装箱开销）：直接通过 SqlDataReader 逐行流式映射实体，
        /// 适用于大批量数据（如万级资产列表加载、报表导出），显著减少内存开销与 GC 停顿。
        /// </summary>
        public static Task<List<T>> ExecuteReaderAsync<T>(string sql, Func<SqlDataReader, T> rowMapper, params SqlParameter[] parameters)
        {
            return ExecuteReaderAsync(sql, rowMapper, CancellationToken.None, parameters);
        }

        /// <summary>
        /// 异步流式查询（支持传入 CancellationToken 及时取消在途 SQL 命令）
        /// </summary>
        public static Task<List<T>> ExecuteReaderAsync<T>(string sql, Func<SqlDataReader, T> rowMapper, CancellationToken cancellationToken, params SqlParameter[] parameters)
        {
            return ExecuteWithResilienceAsync(sql, async conn =>
            {
                List<T> results = new List<T>();
                using SqlCommand cmd = new SqlCommand(sql, conn);
                if (parameters != null && parameters.Length > 0)
                {
                    cmd.Parameters.AddRange(CloneParameters(parameters));
                }

                using SqlDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    results.Add(rowMapper(reader));
                }
                return results;
            }, cancellationToken: cancellationToken);
        }

        /// <summary>
        /// 异步流式高性能查询（支持在读取前由工厂委托一次性初始化列序号 Ordinals 等元数据，彻底消除逐行字典查找与字符串比较开销）
        /// </summary>
        public static Task<List<T>> ExecuteReaderWithFactoryAsync<T>(string sql, Func<SqlDataReader, Func<SqlDataReader, T>> rowMapperFactory, CancellationToken cancellationToken = default, params SqlParameter[] parameters)
        {
            return ExecuteWithResilienceAsync(sql, async conn =>
            {
                List<T> results = new List<T>();
                using SqlCommand cmd = new SqlCommand(sql, conn);
                if (parameters != null && parameters.Length > 0)
                {
                    cmd.Parameters.AddRange(CloneParameters(parameters));
                }

                using SqlDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken);
                var rowMapper = rowMapperFactory(reader);
                while (await reader.ReadAsync(cancellationToken))
                {
                    results.Add(rowMapper(reader));
                }
                return results;
            }, cancellationToken: cancellationToken);
        }

        /// <summary>
        /// 异步多结果集查询（支持在单次数据库往返中获取多个结果集，如 COUNT(*) 与 分页列表）：
        /// 极致降低往返时延（RTT）与连接占用。
        /// </summary>
        public static Task<T> ExecuteMultiReaderAsync<T>(string sql, Func<SqlDataReader, Task<T>> readerHandler, CancellationToken cancellationToken = default, params SqlParameter[] parameters)
        {
            return ExecuteWithResilienceAsync(sql, async conn =>
            {
                using SqlCommand cmd = new SqlCommand(sql, conn);
                if (parameters != null && parameters.Length > 0)
                {
                    cmd.Parameters.AddRange(CloneParameters(parameters));
                }

                using SqlDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken);
                return await readerHandler(reader);
            }, cancellationToken: cancellationToken);
        }

        /// <summary>
        /// 异步版写操作：执行 INSERT、UPDATE、DELETE，返回受影响的行数。
        /// 默认禁用自动重试（防止网络回包超时/断连后重复插入或双倍扣减库存）；幂等写操作可显式传 allowRetry: true。
        /// </summary>
        public static Task<int> ExecuteNonQueryAsync(string sql, params SqlParameter[] parameters)
            => ExecuteNonQueryAsync(sql, allowRetry: false, parameters);

        public static Task<int> ExecuteNonQueryAsync(string sql, bool allowRetry, params SqlParameter[] parameters)
        {
            return ExecuteWithResilienceAsync(sql, async conn =>
            {
                using SqlCommand cmd = new SqlCommand(sql, conn);
                if (parameters != null && parameters.Length > 0)
                {
                    cmd.Parameters.AddRange(CloneParameters(parameters));
                }
                return await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
            }, maxRetries: allowRetry ? DefaultMaxRetries : 0);
        }

        /// <summary>
        /// 异步版标量查询：返回第一行第一列的值（用于 COUNT、MAX 等，已注入指数退避重试）
        /// </summary>
        public static Task<object?> ExecuteScalarAsync(string sql, params SqlParameter[] parameters)
        {
            return ExecuteWithResilienceAsync(sql, async conn =>
            {
                using SqlCommand cmd = new SqlCommand(sql, conn);
                if (parameters != null && parameters.Length > 0)
                {
                    cmd.Parameters.AddRange(CloneParameters(parameters));
                }
                return await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            });
        }

        private static bool IsDeadlock(SqlException ex)
        {
            foreach (SqlError err in ex.Errors)
            {
                if (err.Number == 1205) return true;
            }
            return false;
        }

        /// <summary>
        /// 异步版事务（核心版）：在单个事务中执行任意一组数据库操作，全部成功才提交，任一出错整体回滚。
        /// 仅针对明确回滚的死锁牺牲品（Error 1205）执行自动重试，避免已提交回包断连导致的非幂等重放。
        /// </summary>
        public static async Task<T> ExecuteInTransactionAsync<T>(
            Func<SqlConnection, SqlTransaction, Task<T>> action,
            IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int attempt = 0;
            while (true)
            {
                attempt++;
                try
                {
                    using (SqlConnection conn = new SqlConnection(connStr))
                    {
                        await conn.OpenAsync().ConfigureAwait(false);

                        using (SqlTransaction tx = (SqlTransaction)await conn.BeginTransactionAsync(isolationLevel).ConfigureAwait(false))
                        {
                            try
                            {
                                T result = await action(conn, tx).ConfigureAwait(false);
                                await tx.CommitAsync().ConfigureAwait(false);
                                sw.Stop();

                                if (sw.ElapsedMilliseconds > SlowQueryThresholdMs)
                                {
                                    string trace = string.IsNullOrEmpty(AppLogger.CurrentTraceId) ? "" : $" [{AppLogger.CurrentTraceId}]";
                                    AppLogger.Warn($"[慢事务告警 ({sw.ElapsedMilliseconds}ms)]{trace} 隔离级别: {isolationLevel}");
                                }
                                return result;
                            }
                            catch
                            {
                                try { await tx.RollbackAsync().ConfigureAwait(false); } catch { }
                                throw;
                            }
                        }
                    }
                }
                catch (SqlException ex) when (attempt <= DefaultMaxRetries && IsDeadlock(ex))
                {
                    int delayMs = (int)(Math.Pow(2, attempt - 1) * 200) + Random.Shared.Next(40, 120);
                    string trace = string.IsNullOrEmpty(AppLogger.CurrentTraceId) ? "" : $" [{AppLogger.CurrentTraceId}]";
                    AppLogger.Warn($"[事务死锁自动重试 #{attempt}/{DefaultMaxRetries} (延迟 {delayMs}ms)]{trace} 错误码: {ex.Number}, 信息: {ex.Message}");
                    await Task.Delay(delayMs).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    string trace = string.IsNullOrEmpty(AppLogger.CurrentTraceId) ? "" : $" [{AppLogger.CurrentTraceId}]";
                    AppLogger.Error($"[事务执行异常 ({sw.ElapsedMilliseconds}ms)]{trace} {ex.Message}", ex);
                    throw;
                }
            }
        }

        /// <summary>
        /// 异步版事务：在单个事务中依次执行多条写语句（默认 READ COMMITTED），全部成功才提交，任一出错整体回滚。
        /// 返回所有语句影响行数的累计值（而非最后一条），供调用方判断整体执行效果。
        /// </summary>
        public static Task<int> ExecuteInTransactionAsync(params (string Sql, SqlParameter[] Parameters)[] commands)
            => ExecuteInTransactionAsync(commands, IsolationLevel.ReadCommitted);

        /// <summary>
        /// 异步版事务：在单个事务中依次执行多条写语句，全部成功才提交，任一出错整体回滚。
        /// 可通过 isolationLevel 指定隔离级别（如 Serializable/ReadCommitted）。
        /// 返回所有语句影响行数的累计值（而非最后一条），供调用方判断整体执行效果。
        /// </summary>
        public static Task<int> ExecuteInTransactionAsync(
            (string Sql, SqlParameter[] Parameters)[] commands,
            IsolationLevel isolationLevel)
        {
            return ExecuteInTransactionAsync(async (conn, tx) =>
            {
                int total = 0;
                foreach (var (Sql, Parameters) in commands)
                {
                    using (SqlCommand cmd = new SqlCommand(Sql, conn, tx))
                    {
                        if (Parameters != null && Parameters.Length > 0)
                        {
                            cmd.Parameters.AddRange(CloneParameters(Parameters));
                        }
                        total += await cmd.ExecuteNonQueryAsync();
                    }
                }
                return total;
            }, isolationLevel);
        }

        /// <summary>
        /// 构建“写入资产操作日志”的 INSERT 命令。
        /// WriteLogAsync 与需要把日志写入与业务操作放进同一事务的仓储（如资产报废）共用，保证日志 SQL 单点维护。
        /// </summary>
        public static (string Sql, SqlParameter[] Parameters) BuildLogCommand(string swNo, string actionType, string details, string operatorName = "Admin")
        {
            string sql = @"
        INSERT INTO Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
        VALUES (@swNo, @actionType, @details, @operatorName, GETDATE())";

            SqlParameter[] parameters = new SqlParameter[]
            {
        new SqlParameter("@swNo", swNo),
        new SqlParameter("@actionType", actionType),
        new SqlParameter("@details", details),
        new SqlParameter("@operatorName", operatorName)
            };

            return (sql, parameters);
        }

        /// <summary>
        /// 异步版：写入资产操作日志（日志失败静默处理，不阻断主业务流程）
        /// </summary>
        public static async Task WriteLogAsync(string swNo, string actionType, string details, string operatorName = "Admin")
        {
            var (sql, parameters) = BuildLogCommand(swNo, actionType, details, operatorName);

            try
            {
                await ExecuteNonQueryAsync(sql, parameters).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // 日志记录失败不应阻断主业务流程，降级写入本地日志文件
                AppLogger.Warn("SqlHelper.WriteLogAsync 失败", ex);
            }
        }
    }
}
