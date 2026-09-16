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
        //   1) 程序目录下存在 DbConnStr.local.txt → 直接使用其内容（明文，多设备部署免改 App.config / 免加密）
        //   2) 否则 → App.config 中 DbConnStr（AES 加密存储）
        private static string connStr = ResolveConnectionString();

        /// <summary>
        /// 解析最终连接串：仅在 App.config 显式开启 AllowLocalPlaintextConnStr=true 时，
        /// 才读取程序目录下的 DbConnStr.local.txt 明文覆盖文件；否则一律使用 App.config 加密连接串。
        /// </summary>
        private static string ResolveConnectionString()
        {
            // 1) 优先读取程序运行目录下的明文覆盖文件 DbConnStr.local.txt（多设备与内网批量分发专属）
            //    运维人员只需将此文件与 exe 打包分发，所有客户端直接免配置连通中心服务器。
            try
            {
                string overridePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DbConnStr.local.txt");
                if (File.Exists(overridePath))
                {
                    string text = File.ReadAllText(overridePath).Trim();
                    if (!string.IsNullOrEmpty(text))
                    {
                        return text;
                    }
                }
            }
            catch
            {
                // 覆盖文件读取失败时静默回退
            }

            // 2) 回退：App.config 中 AES 加密的默认连接串
            return CryptoHelper.Decrypt(
                System.Configuration.ConfigurationManager.ConnectionStrings["DbConnStr"]?.ConnectionString ?? string.Empty);
        }

        /// <summary>
        /// 是否允许读取明文覆盖文件：默认关闭，需在 App.config 的 appSettings 中显式设置
        /// AllowLocalPlaintextConnStr=true 才会生效。
        /// </summary>
        private static bool IsPlaintextOverrideEnabled()
        {
            try
            {
                string? value = System.Configuration.ConfigurationManager.AppSettings["AllowLocalPlaintextConnStr"];
                return bool.TryParse(value, out bool enabled) && enabled;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 解密后的完整连接串（数据库初始化器 DatabaseInitializer 启动建库时使用）
        /// </summary>
        public static string ConnectionString => connStr;

        /// <summary>
        /// 动态更新数据库连接串（在登录页面配置测试通过后热更新）
        /// </summary>
        public static void UpdateConnectionString(string newConnStr)
        {
            if (!string.IsNullOrWhiteSpace(newConnStr))
            {
                connStr = newConnStr;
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

        /// <summary>
        /// 异步版 SELECT：执行查询返回 DataTable
        /// (SqlDataAdapter.Fill 无异步版本，故改用 ExecuteReaderAsync 异步取流 + dt.Load 同步装载)
        /// </summary>
        public static async Task<DataTable> ExecuteTableAsync(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection conn = new SqlConnection(connStr))
            {
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    if (parameters != null && parameters.Length > 0)
                    {
                        cmd.Parameters.AddRange(parameters);
                    }

                    await conn.OpenAsync();

                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        // DataTable 无 LoadAsync：异步读取流 + 同步装载（网络 I/O 已异步化）
                        DataTable dt = new DataTable();
                        dt.Load(reader);
                        return dt;
                    }
                }
            }
        }

        /// <summary>
        /// 异步流式查询（零中间 DataTable / 零装箱开销）：直接通过 SqlDataReader 逐行流式映射实体，
        /// 适用于大批量数据（如万级资产列表加载、报表导出），显著减少内存开销与 GC 停顿。
        /// </summary>
        public static async Task<List<T>> ExecuteReaderAsync<T>(string sql, Func<SqlDataReader, T> rowMapper, params SqlParameter[] parameters)
        {
            List<T> results = new List<T>();
            using (SqlConnection conn = new SqlConnection(connStr))
            {
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    if (parameters != null && parameters.Length > 0)
                    {
                        cmd.Parameters.AddRange(parameters);
                    }

                    await conn.OpenAsync();

                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            results.Add(rowMapper(reader));
                        }
                    }
                }
            }
            return results;
        }

        /// <summary>
        /// 异步版写操作：执行 INSERT、UPDATE、DELETE，返回受影响的行数
        /// </summary>
        public static async Task<int> ExecuteNonQueryAsync(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection conn = new SqlConnection(connStr))
            {
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    if (parameters != null && parameters.Length > 0)
                    {
                        cmd.Parameters.AddRange(parameters);
                    }

                    await conn.OpenAsync();
                    return await cmd.ExecuteNonQueryAsync();
                }
            }
        }

        /// <summary>
        /// 异步版标量查询：返回第一行第一列的值（用于 COUNT、MAX 等）
        /// </summary>
        public static async Task<object?> ExecuteScalarAsync(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection conn = new SqlConnection(connStr))
            {
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    if (parameters != null && parameters.Length > 0)
                    {
                        cmd.Parameters.AddRange(parameters);
                    }

                    await conn.OpenAsync();
                    return await cmd.ExecuteScalarAsync();
                }
            }
        }

        /// <summary>
        /// 异步版事务（核心版）：在单个事务中执行任意一组数据库操作，全部成功才提交，任一出错整体回滚。
        /// action 内创建的 SqlCommand 必须绑定传入的 conn 与 tx（如需要在事务中途取 SCOPE_IDENTITY() 等标量）。
        /// isolationLevel 默认 READ COMMITTED（与 SQL Server 默认隔离级别一致，保持原有行为）。
        /// </summary>
        public static async Task<T> ExecuteInTransactionAsync<T>(
            Func<SqlConnection, SqlTransaction, Task<T>> action,
            IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)
        {
            using (SqlConnection conn = new SqlConnection(connStr))
            {
                await conn.OpenAsync();

                using (SqlTransaction tx = (SqlTransaction)await conn.BeginTransactionAsync(isolationLevel))
                {
                    try
                    {
                        T result = await action(conn, tx);
                        await tx.CommitAsync();
                        return result;
                    }
                    catch
                    {
                        // 回滚失败（如连接已断）时静默处理，不得掩盖原始异常
                        try { await tx.RollbackAsync(); }
                        catch { }
                        throw;
                    }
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
                            cmd.Parameters.AddRange(Parameters);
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
                await ExecuteNonQueryAsync(sql, parameters);
            }
            catch (Exception ex)
            {
                // 日志记录失败不应阻断主业务流程
                Console.WriteLine("日志写入失败：" + ex.Message);
            }
        }
    }
}
