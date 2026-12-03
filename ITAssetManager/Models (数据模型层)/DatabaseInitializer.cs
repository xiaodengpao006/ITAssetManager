using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// 启动时数据库自动初始化（建库 + 建表 + 索引 + 种子数据，幂等可重复执行）。
    /// 新机器只需装好 SQL Server 并配置好连接串，运行程序即可自动完成建库，
    /// 无需手工执行 SQL 脚本。脚本内嵌于程序集（database/ITAssetDb_init.sql）。
    ///
    /// 脚本每次启动都会执行（而非仅在建库时）：脚本内所有语句均带存在性防护
    /// （IF OBJECT_ID / IF NOT EXISTS），对已有库重复执行只“补缺”不“改存”——
    /// 新版新增的表/种子自动补建，已有数据原封不动。因此“本地开发加表、
    /// 公司电脑部署新版”无需备份/还原即可结构对齐、数据不丢。
    /// </summary>
    public static class DatabaseInitializer
    {
        private const string DefaultDatabaseName = "ITAssetDb";
        private const int InitConnectTimeoutSeconds = 5;

        /// <summary>
        /// 确保数据库就绪：库不存在则建库建表；库已存在则幂等重跑脚本自动补齐
        /// 新版新增的表/种子（不改动已有数据）。返回是否就绪。
        /// 失败时上层决定是否继续（登录时会再次尝试连接并给出明确报错）。
        /// </summary>
        public static bool EnsureDatabase(string? databaseName = null)
        {
            string dbName = string.IsNullOrWhiteSpace(databaseName) ? DefaultDatabaseName : databaseName;

            // 库名仅允许字母/数字/下划线，防止命令行参数注入标识符
            if (!Regex.IsMatch(dbName, "^[A-Za-z0-9_]+$"))
            {
                Console.WriteLine("数据库初始化失败：非法的库名。");
                return false;
            }

            try
            {
                string connStr = SqlHelper.ConnectionString;
                if (string.IsNullOrWhiteSpace(connStr))
                {
                    Console.WriteLine("数据库初始化失败：连接串为空。");
                    return false;
                }

                // 极速冷启动优化（Fast Probe）：若核心表 Users / Assets_Master 已就绪，同时确保 Users.Password 列宽已升级至 >= 128 字符，跳过 40+ 批次脚本重放
                try
                {
                    using (var probeConn = new SqlConnection(connStr))
                    {
                        probeConn.Open();
                        using var cmd = new SqlCommand("SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME IN ('Users', 'Assets_Master', 'Asset_Dict')", probeConn);
                        int tblCount = Convert.ToInt32(cmd.ExecuteScalar());
                        if (tblCount >= 2)
                        {
                            // 防止老库 Users.Password 仍为 NVARCHAR(50) 导致 PBKDF2 哈希升级静默截断失败
                            using var widenCmd = new SqlCommand(@"
IF OBJECT_ID(N'dbo.Users') IS NOT NULL AND COL_LENGTH(N'dbo.Users', N'Password') < 256
    ALTER TABLE dbo.Users ALTER COLUMN Password NVARCHAR(128) NOT NULL;", probeConn);
                            widenCmd.ExecuteNonQuery();
                            return true; // 核心数据表与关键密码列已就绪，秒级直接通过
                        }
                    }
                }
                catch (Exception probeEx)
                {
                    AppLogger.Warn("DatabaseInitializer.FastProbe", probeEx);
                    // 首次运行或库不存在时，静默回退到全量脚本执行
                }

                string sql = ReadEmbeddedScript();
                if (string.IsNullOrEmpty(sql))
                {
                    Console.WriteLine("数据库初始化失败：未找到内嵌初始化脚本 ITAssetDb_init.sql。");
                    return false;
                }

                // 支持用其它库名初始化（--init-db &lt;库名&gt;，部署/测试用）
                if (!string.Equals(dbName, DefaultDatabaseName, StringComparison.OrdinalIgnoreCase))
                {
                    sql = sql.Replace(DefaultDatabaseName, dbName);
                }

                // 密码哈希列宽迁移与资产大字段扩容（幂等）：
                // COL_LENGTH 对 nvarchar 返回字节数（50→100、500→1000），以小于阈值判断是否需扩容，已有更宽的库不受影响。
                sql += @"
IF OBJECT_ID(N'dbo.Users') IS NOT NULL AND COL_LENGTH(N'dbo.Users', N'Password') < 256
    ALTER TABLE dbo.Users ALTER COLUMN Password NVARCHAR(128) NOT NULL;

IF OBJECT_ID(N'dbo.Assets_Master') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Assets_Master', N'Antivirus') < 1000
        ALTER TABLE dbo.Assets_Master ALTER COLUMN Antivirus NVARCHAR(500) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Hard_disk') < 1000
        ALTER TABLE dbo.Assets_Master ALTER COLUMN Hard_disk NVARCHAR(500) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'RAM') < 400
        ALTER TABLE dbo.Assets_Master ALTER COLUMN RAM NVARCHAR(200) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Processor') < 1000
        ALTER TABLE dbo.Assets_Master ALTER COLUMN Processor NVARCHAR(500) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'OS') < 600
        ALTER TABLE dbo.Assets_Master ALTER COLUMN OS NVARCHAR(300) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Monitor') < 1000
        ALTER TABLE dbo.Assets_Master ALTER COLUMN Monitor NVARCHAR(500) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Video_Controller') < 1000
        ALTER TABLE dbo.Assets_Master ALTER COLUMN Video_Controller NVARCHAR(500) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Disk_Serials') < 1000
        ALTER TABLE dbo.Assets_Master ALTER COLUMN Disk_Serials NVARCHAR(500) NULL;
END;

-- 存量 Consumables 结构对齐
IF OBJECT_ID(N'dbo.Consumables') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Consumables', N'Current_Stock') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables', N'Quantity') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables.Quantity', 'Current_Stock', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables ADD Current_Stock INT NOT NULL CONSTRAINT DF_Consumables_Current_Stock DEFAULT(0);
    END;

    IF COL_LENGTH(N'dbo.Consumables', N'Safe_Stock') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables', N'Safe_Quantity') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables.Safe_Quantity', 'Safe_Stock', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables ADD Safe_Stock INT NOT NULL CONSTRAINT DF_Consumables_Safe_Stock DEFAULT(5);
    END;

    IF COL_LENGTH(N'dbo.Consumables', N'Supplier') IS NULL
        ALTER TABLE dbo.Consumables ADD Supplier NVARCHAR(100) NULL;

    IF COL_LENGTH(N'dbo.Consumables', N'Unit') IS NULL
        ALTER TABLE dbo.Consumables ADD Unit NVARCHAR(20) NOT NULL CONSTRAINT DF_Consumables_Unit DEFAULT(N'个');
END;

-- 存量 Consumables_Logs 结构对齐
IF OBJECT_ID(N'dbo.Consumables_Logs') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Action_Type') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables_Logs', N'Operation_Type') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables_Logs.Operation_Type', 'Action_Type', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables_Logs ADD Action_Type NVARCHAR(20) NOT NULL CONSTRAINT DF_Consumables_Logs_ActionType DEFAULT(N'领用出库');
    END;

    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Balance_After') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables_Logs', N'Balance') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables_Logs.Balance', 'Balance_After', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables_Logs ADD Balance_After INT NOT NULL CONSTRAINT DF_Consumables_Logs_BalanceAfter DEFAULT(0);
    END;

    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Recipient_Name') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables_Logs', N'Recipient') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables_Logs.Recipient', 'Recipient_Name', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables_Logs ADD Recipient_Name NVARCHAR(50) NULL;
    END;

    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Log_Time') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables_Logs', N'Operated_At') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables_Logs.Operated_At', 'Log_Time', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables_Logs ADD Log_Time DATETIME2 NOT NULL CONSTRAINT DF_Consumables_Logs_Log_Time DEFAULT(GETDATE());
    END;

    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Related_SW_No') IS NULL
        ALTER TABLE dbo.Consumables_Logs ADD Related_SW_No NVARCHAR(50) NULL;
END;
";

                // 连 master 执行脚本：脚本内含 CREATE DATABASE 与 USE [库名]，按 GO 分批次依次执行。
                // 脚本全幂等：已有库重跑时各语句被存在性防护跳过，仅补建新增对象，不触碰已有数据。
                string masterConnStr = ToMasterConnectionString(connStr);
                using (SqlConnection conn = new SqlConnection(masterConnStr))
                {
                    conn.Open();
                    foreach (string batch in SplitBatches(sql))
                    {
                        if (string.IsNullOrWhiteSpace(batch)) continue;
                        using (SqlCommand cmd = new SqlCommand(batch, conn))
                        {
                            cmd.CommandTimeout = 120;
                            cmd.ExecuteNonQuery();
                        }
                    }
                }

                Console.WriteLine("数据库初始化/结构升级完成：" + dbName);
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("数据库初始化失败：" + ex.Message);
                AppLogger.Error("数据库初始化", ex); // 持久化落盘，便于事后定位连接/权限问题
                return false;
            }
        }

        /// <summary>
        /// 去掉连接串中的 Database/Initial Catalog 与超时设置，确保连到 master 并携带短连接超时
        /// （SQL Server 未启动时快速失败，避免启动长时间卡顿）。
        /// </summary>
        private static string ToMasterConnectionString(string connStr)
        {
            string master = Regex.Replace(connStr,
                @"\s*(Database|Initial Catalog)\s*=\s*[^;]*",
                string.Empty, RegexOptions.IgnoreCase);

            master = Regex.Replace(master,
                @"\s*(Connect(ion)?\s*Timeout|Connection Timeout)\s*=\s*[^;]*",
                string.Empty, RegexOptions.IgnoreCase);

            return master.TrimEnd(';') + ";Connect Timeout=" + InitConnectTimeoutSeconds + ";";
        }

        /// <summary>
        /// 按 GO 批处理分隔符切分脚本（与 SSMS / sqlcmd 语义一致：独占一行的 GO 为分隔符，忽略大小写）。
        /// </summary>
        internal static IEnumerable<string> SplitBatches(string sql)
        {
            List<string> batches = new List<string>();
            StringBuilder sb = new StringBuilder();
            foreach (string rawLine in sql.Replace("\r\n", "\n").Split('\n'))
            {
                string line = rawLine.Trim();
                if (string.Equals(line, "GO", StringComparison.OrdinalIgnoreCase))
                {
                    if (sb.Length > 0)
                    {
                        batches.Add(sb.ToString());
                        sb.Clear();
                    }
                }
                else
                {
                    sb.AppendLine(rawLine);
                }
            }
            if (sb.Length > 0)
            {
                batches.Add(sb.ToString());
            }
            return batches;
        }

        /// <summary>
        /// 从程序集嵌入资源读取 ITAssetDb_init.sql。
        /// </summary>
        private static string ReadEmbeddedScript()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            string? name = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("ITAssetDb_init.sql", StringComparison.OrdinalIgnoreCase));
            if (name == null) return string.Empty;

            using (Stream stream = asm.GetManifestResourceStream(name)!)
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }
    }
}
