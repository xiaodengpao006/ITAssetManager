using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// IT 运维导航与设备密保中心 - 数据访问层 (Repository)
    /// 支持全网 SLA 连通率监控、离线开始时间与时长记录、故障日志持久化
    /// </summary>
    public class OpsNavigationRepository
    {
        private static volatile bool _schemaEnsured;

        public async Task EnsureOpsNavSchemaAsync()
        {
            if (_schemaEnsured) return;

            string checkTableSql = @"
                IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Ops_Navigation_Items')
                BEGIN
                    CREATE TABLE Ops_Navigation_Items (
                        Nav_ID INT IDENTITY(1,1) PRIMARY KEY,
                        Category NVARCHAR(50) NOT NULL DEFAULT N'网络设备',
                        Title NVARCHAR(100) NOT NULL,
                        Url NVARCHAR(500) NULL,
                        Ip_Address NVARCHAR(100) NULL,
                        Username NVARCHAR(100) NULL,
                        Password NVARCHAR(200) NULL,
                        Description NVARCHAR(500) NULL,
                        Icon_Type NVARCHAR(50) NULL DEFAULT N'Web',
                        Is_Pinned INT NOT NULL DEFAULT 0,
                        Sort_Order INT NOT NULL DEFAULT 0,
                        Net_Status NVARCHAR(20) NULL DEFAULT N'未知',
                        Ping_Latency INT NULL,
                        Last_Check_Time DATETIME NULL,
                        Total_Checks INT NOT NULL DEFAULT 0,
                        Success_Checks INT NOT NULL DEFAULT 0,
                        Offline_Start_Time DATETIME NULL,
                        Total_Downtime_Seconds BIGINT NOT NULL DEFAULT 0,
                        Outage_Count INT NOT NULL DEFAULT 0,
                        Last_Error_Reason NVARCHAR(500) NULL,
                        Created_At DATETIME NOT NULL DEFAULT GETDATE(),
                        Created_By NVARCHAR(50) NULL,
                        UpdatedAt DATETIME NULL,
                        IsDeleted INT NOT NULL DEFAULT 0
                    );

                    -- 预置实用运维常用导航模板（不预置硬编码弱口令，由管理员按需录入）
                    INSERT INTO Ops_Navigation_Items (Category, Title, Url, Ip_Address, Username, Password, Description, Is_Pinned, Sort_Order, Created_By)
                    VALUES 
                    (N'网络设备', N'出口主路由器后台', N'http://192.168.1.1', N'192.168.1.1', N'admin', N'', N'企业主宽带接入与DHCP分配网关', 1, 1, N'System'),
                    (N'办公打印机', N'财务科网络打印机 (HP)', N'http://192.168.1.50', N'192.168.1.50', N'admin', N'', N'惠普 LaserJet 办公打印与耗材监控页面', 1, 2, N'System'),
                    (N'安全防护', N'深信服行为管理/防火墙', N'https://10.10.1.1', N'10.10.1.1', N'admin', N'', N'企业上网行为管理与安全策略配置', 1, 3, N'System'),
                    (N'服务器/NAS', N'机房群晖 NAS 备份中心', N'http://192.168.1.100:5000', N'192.168.1.100', N'it_admin', N'', N'全公司文件共享与自动异地备份存储', 0, 4, N'System'),
                    (N'业务系统', N'企业 OA 协同办公系统', N'http://oa.company.local', N'', N'admin', N'', N'员工请假、审批与协同办公后台', 0, 5, N'System');
                END
                ELSE
                BEGIN
                    -- 确保 SLA 与故障统计字段存在（老版本平滑升级）
                    IF COL_LENGTH(N'Ops_Navigation_Items', N'Total_Checks') IS NULL
                        ALTER TABLE Ops_Navigation_Items ADD Total_Checks INT NOT NULL DEFAULT 0;
                    IF COL_LENGTH(N'Ops_Navigation_Items', N'Success_Checks') IS NULL
                        ALTER TABLE Ops_Navigation_Items ADD Success_Checks INT NOT NULL DEFAULT 0;
                    IF COL_LENGTH(N'Ops_Navigation_Items', N'Offline_Start_Time') IS NULL
                        ALTER TABLE Ops_Navigation_Items ADD Offline_Start_Time DATETIME NULL;
                    IF COL_LENGTH(N'Ops_Navigation_Items', N'Total_Downtime_Seconds') IS NULL
                        ALTER TABLE Ops_Navigation_Items ADD Total_Downtime_Seconds BIGINT NOT NULL DEFAULT 0;
                    IF COL_LENGTH(N'Ops_Navigation_Items', N'Outage_Count') IS NULL
                        ALTER TABLE Ops_Navigation_Items ADD Outage_Count INT NOT NULL DEFAULT 0;
                    IF COL_LENGTH(N'Ops_Navigation_Items', N'Last_Error_Reason') IS NULL
                        ALTER TABLE Ops_Navigation_Items ADD Last_Error_Reason NVARCHAR(500) NULL;
                    IF COL_LENGTH(N'Ops_Navigation_Items', N'Probe_Protocol') IS NULL
                        ALTER TABLE Ops_Navigation_Items ADD Probe_Protocol NVARCHAR(20) NULL DEFAULT N'自动';
                    IF COL_LENGTH(N'Ops_Navigation_Items', N'Probe_Port') IS NULL
                        ALTER TABLE Ops_Navigation_Items ADD Probe_Port INT NULL;
                END

                -- 确保历史故障离线日志表存在
                IF OBJECT_ID(N'Ops_Nav_Outage_Logs') IS NULL
                BEGIN
                    CREATE TABLE Ops_Nav_Outage_Logs (
                        Log_ID INT IDENTITY(1,1) PRIMARY KEY,
                        Nav_ID INT NOT NULL,
                        Title NVARCHAR(100) NOT NULL,
                        Target NVARCHAR(500) NOT NULL,
                        Offline_At DATETIME NOT NULL,
                        Recovered_At DATETIME NULL,
                        Duration_Seconds INT NOT NULL DEFAULT 0,
                        Error_Reason NVARCHAR(500) NULL,
                        Created_At DATETIME NOT NULL DEFAULT GETDATE()
                    );
                    CREATE INDEX IX_Ops_Nav_Outage_Logs_Nav_ID ON Ops_Nav_Outage_Logs(Nav_ID);
                END";

            try
            {
                await SqlHelper.ExecuteNonQueryAsync(checkTableSql);
                _schemaEnsured = true;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("OpsNavigationRepository Schema 检查异常", ex);
            }
        }

        public async Task<List<OpsNavigationItem>> GetNavItemsAsync(string category = "", string searchKey = "", bool onlyPinned = false)
        {
            await EnsureOpsNavSchemaAsync();

            string where = "(IsDeleted IS NULL OR IsDeleted = 0)";
            List<SqlParameter> ps = new List<SqlParameter>();

            if (!string.IsNullOrWhiteSpace(category) && category != "全部系统" && category != "全部")
            {
                where += " AND Category = @category";
                ps.Add(new SqlParameter("@category", category.Trim()));
            }

            if (onlyPinned)
            {
                where += " AND Is_Pinned = 1";
            }

            if (!string.IsNullOrWhiteSpace(searchKey))
            {
                where += " AND (Title LIKE @k OR Url LIKE @k OR Ip_Address LIKE @k OR Description LIKE @k OR Username LIKE @k)";
                ps.Add(new SqlParameter("@k", "%" + searchKey.Trim() + "%"));
            }

            string sql = $@"
                SELECT Nav_ID, Category, Title, Url, Ip_Address, Username, Password, Description,
                       Icon_Type, Is_Pinned, Sort_Order, Net_Status, Ping_Latency, Last_Check_Time,
                       Probe_Protocol, Probe_Port,
                       ISNULL(Total_Checks, 0) AS Total_Checks,
                       ISNULL(Success_Checks, 0) AS Success_Checks,
                       Offline_Start_Time,
                       ISNULL(Total_Downtime_Seconds, 0) AS Total_Downtime_Seconds,
                       ISNULL(Outage_Count, 0) AS Outage_Count,
                       Last_Error_Reason,
                       Created_At, Created_By
                FROM Ops_Navigation_Items
                WHERE {where}
                ORDER BY Is_Pinned DESC, Sort_Order ASC, Created_At DESC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, ps.ToArray());
            var items = new List<OpsNavigationItem>();

            if (dt != null)
            {
                foreach (DataRow row in dt.Rows)
                {
                    items.Add(new OpsNavigationItem
                    {
                        NavId = Convert.ToInt32(row["Nav_ID"]),
                        Category = row["Category"]?.ToString() ?? "网络设备",
                        Title = row["Title"]?.ToString() ?? "",
                        Url = row["Url"]?.ToString() ?? "",
                        IpAddress = row["Ip_Address"]?.ToString() ?? "",
                        Username = row["Username"]?.ToString() ?? "",
                        // 非管理员脱敏隐藏设备管理口令，防止普通用户越权获取核心网络/NAS 密码
                        Password = CurrentUser.IsAdmin ? (row["Password"]?.ToString() ?? "") : string.Empty,
                        Description = row["Description"]?.ToString() ?? "",
                        IconType = row["Icon_Type"]?.ToString() ?? "Web",
                        ProbeProtocol = row.Table.Columns.Contains("Probe_Protocol") && row["Probe_Protocol"] != DBNull.Value ? row["Probe_Protocol"].ToString() ?? "自动" : "自动",
                        ProbePort = row.Table.Columns.Contains("Probe_Port") && row["Probe_Port"] != DBNull.Value ? Convert.ToInt32(row["Probe_Port"]) : (int?)null,
                        IsPinned = row["Is_Pinned"] != DBNull.Value && Convert.ToInt32(row["Is_Pinned"]) > 0,
                        SortOrder = row["Sort_Order"] != DBNull.Value ? Convert.ToInt32(row["Sort_Order"]) : 0,
                        NetStatus = row["Net_Status"]?.ToString() ?? "未知",
                        PingLatency = row["Ping_Latency"] == DBNull.Value ? (int?)null : Convert.ToInt32(row["Ping_Latency"]),
                        LastCheckTime = row["Last_Check_Time"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["Last_Check_Time"]),
                        TotalChecks = Convert.ToInt32(row["Total_Checks"]),
                        SuccessChecks = Convert.ToInt32(row["Success_Checks"]),
                        OfflineStartTime = row["Offline_Start_Time"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["Offline_Start_Time"]),
                        TotalDowntimeSeconds = Convert.ToInt64(row["Total_Downtime_Seconds"]),
                        OutageCount = Convert.ToInt32(row["Outage_Count"]),
                        LastErrorReason = row["Last_Error_Reason"]?.ToString() ?? "",
                        CreatedAt = row["Created_At"] == DBNull.Value ? DateTime.Now : Convert.ToDateTime(row["Created_At"]),
                        CreatedBy = row["Created_By"]?.ToString() ?? ""
                    });
                }
            }

            return items;
        }

        public async Task<bool> AddNavItemAsync(OpsNavigationItem item, string operatorName)
        {
            CurrentUser.EnsureCanEdit("新增运维导航项");
            await EnsureOpsNavSchemaAsync();

            string sql = @"
                INSERT INTO Ops_Navigation_Items 
                (Category, Title, Url, Ip_Address, Username, Password, Description, Icon_Type, Is_Pinned, Sort_Order, Probe_Protocol, Probe_Port, Created_By, Created_At)
                VALUES 
                (@category, @title, @url, @ip, @username, @password, @desc, @icon, @pinned, @order, @protocol, @port, @op, GETDATE())";

            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@category", item.Category ?? "网络设备"),
                new SqlParameter("@title", item.Title ?? string.Empty),
                new SqlParameter("@url", item.Url ?? string.Empty),
                new SqlParameter("@ip", item.IpAddress ?? string.Empty),
                new SqlParameter("@username", item.Username ?? string.Empty),
                new SqlParameter("@password", item.Password ?? string.Empty),
                new SqlParameter("@desc", item.Description ?? string.Empty),
                new SqlParameter("@icon", item.IconType ?? "Web"),
                new SqlParameter("@pinned", item.IsPinned ? 1 : 0),
                new SqlParameter("@order", item.SortOrder),
                new SqlParameter("@protocol", string.IsNullOrWhiteSpace(item.ProbeProtocol) ? "自动" : item.ProbeProtocol),
                new SqlParameter("@port", (object?)item.ProbePort ?? DBNull.Value),
                new SqlParameter("@op", operatorName ?? "Admin")
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        public async Task<bool> UpdateNavItemAsync(OpsNavigationItem item, string operatorName)
        {
            CurrentUser.EnsureCanEdit("编辑运维导航项");
            string sql = @"
                UPDATE Ops_Navigation_Items
                SET Category = @category, Title = @title, Url = @url, Ip_Address = @ip,
                    Username = @username, Password = @password, Description = @desc,
                    Icon_Type = @icon, Is_Pinned = @pinned, Sort_Order = @order,
                    Probe_Protocol = @protocol, Probe_Port = @port,
                    UpdatedAt = GETDATE()
                WHERE Nav_ID = @id AND (IsDeleted IS NULL OR IsDeleted = 0)";

            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@id", item.NavId),
                new SqlParameter("@category", item.Category ?? "网络设备"),
                new SqlParameter("@title", item.Title ?? string.Empty),
                new SqlParameter("@url", item.Url ?? string.Empty),
                new SqlParameter("@ip", item.IpAddress ?? string.Empty),
                new SqlParameter("@username", item.Username ?? string.Empty),
                new SqlParameter("@password", item.Password ?? string.Empty),
                new SqlParameter("@desc", item.Description ?? string.Empty),
                new SqlParameter("@icon", item.IconType ?? "Web"),
                new SqlParameter("@pinned", item.IsPinned ? 1 : 0),
                new SqlParameter("@order", item.SortOrder),
                new SqlParameter("@protocol", string.IsNullOrWhiteSpace(item.ProbeProtocol) ? "自动" : item.ProbeProtocol),
                new SqlParameter("@port", (object?)item.ProbePort ?? DBNull.Value)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        public async Task<bool> DeleteNavItemAsync(int navId, string operatorName)
        {
            CurrentUser.EnsureAdmin("删除运维导航项");
            string sql = @"
                UPDATE Ops_Navigation_Items
                SET IsDeleted = 1, UpdatedAt = GETDATE()
                WHERE Nav_ID = @id";

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@id", navId));
            return rows > 0;
        }

        public async Task<bool> TogglePinnedAsync(int navId)
        {
            string sql = @"
                UPDATE Ops_Navigation_Items
                SET Is_Pinned = CASE WHEN Is_Pinned = 1 THEN 0 ELSE 1 END,
                    UpdatedAt = GETDATE()
                WHERE Nav_ID = @id";

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@id", navId));
            return rows > 0;
        }

        /// <summary>
        /// 核心 SLA 检测结果持久化：记录每次探测成功/失败，精准维护离线时间、总故障时长与故障日志
        /// </summary>
        public async Task<bool> RecordCheckResultAsync(int navId, string title, string target, bool isSuccess, int? latencyMs, string? errorReason)
        {
            DateTime now = DateTime.Now;

            if (isSuccess)
            {
                // 探测成功
                string successSql = @"
                    DECLARE @offStart DATETIME;
                    SELECT @offStart = Offline_Start_Time FROM Ops_Navigation_Items WHERE Nav_ID = @id;

                    IF @offStart IS NOT NULL
                    BEGIN
                        -- 从故障中恢复！计算本次持续故障时长并累计
                        DECLARE @dur INT = DATEDIFF(SECOND, @offStart, @now);
                        UPDATE Ops_Navigation_Items
                        SET Total_Checks = Total_Checks + 1,
                            Success_Checks = Success_Checks + 1,
                            Net_Status = N'在线',
                            Ping_Latency = @ping,
                            Last_Check_Time = @now,
                            Total_Downtime_Seconds = Total_Downtime_Seconds + @dur,
                            Offline_Start_Time = NULL,
                            Last_Error_Reason = NULL
                        WHERE Nav_ID = @id;

                        -- 闭合当前开放的故障日志
                        UPDATE Ops_Nav_Outage_Logs
                        SET Recovered_At = @now,
                            Duration_Seconds = @dur
                        WHERE Nav_ID = @id AND Recovered_At IS NULL;
                    END
                    ELSE
                    BEGIN
                        -- 正常在线探测
                        UPDATE Ops_Navigation_Items
                        SET Total_Checks = Total_Checks + 1,
                            Success_Checks = Success_Checks + 1,
                            Net_Status = N'在线',
                            Ping_Latency = @ping,
                            Last_Check_Time = @now,
                            Last_Error_Reason = NULL
                        WHERE Nav_ID = @id;
                    END";

                await SqlHelper.ExecuteNonQueryAsync(successSql,
                    new SqlParameter("@id", navId),
                    new SqlParameter("@ping", (object?)latencyMs ?? DBNull.Value),
                    new SqlParameter("@now", now));
            }
            else
            {
                // 探测失败（掉线）
                string failSql = @"
                    DECLARE @offStart DATETIME;
                    SELECT @offStart = Offline_Start_Time FROM Ops_Navigation_Items WHERE Nav_ID = @id;

                    IF @offStart IS NULL
                    BEGIN
                        -- 刚刚发生掉线！记录初始离线时间戳与故障次数 +1
                        UPDATE Ops_Navigation_Items
                        SET Total_Checks = Total_Checks + 1,
                            Net_Status = N'离线',
                            Ping_Latency = NULL,
                            Last_Check_Time = @now,
                            Offline_Start_Time = @now,
                            Outage_Count = Outage_Count + 1,
                            Last_Error_Reason = @reason
                        WHERE Nav_ID = @id;

                        -- 插入一条新的故障日志（Recovered_At 留空）
                        INSERT INTO Ops_Nav_Outage_Logs (Nav_ID, Title, Target, Offline_At, Error_Reason, Created_At)
                        VALUES (@id, @title, @target, @now, @reason, @now);
                    END
                    ELSE
                    BEGIN
                        -- 持续离线中，累加检测次数并更新最新检测时间
                        UPDATE Ops_Navigation_Items
                        SET Total_Checks = Total_Checks + 1,
                            Net_Status = N'离线',
                            Ping_Latency = NULL,
                            Last_Check_Time = @now,
                            Last_Error_Reason = @reason
                        WHERE Nav_ID = @id;
                    END";

                await SqlHelper.ExecuteNonQueryAsync(failSql,
                    new SqlParameter("@id", navId),
                    new SqlParameter("@title", title ?? ""),
                    new SqlParameter("@target", target ?? ""),
                    new SqlParameter("@now", now),
                    new SqlParameter("@reason", errorReason ?? "检测无响应"));
            }

            return true;
        }

        /// <summary>
        /// 查询指定系统或全局的历史故障离线事件日志
        /// </summary>
        public async Task<List<OpsNavOutageLog>> GetOutageLogsAsync(int? navId = null, int limit = 200)
        {
            await EnsureOpsNavSchemaAsync();

            string where = "1=1";
            List<SqlParameter> ps = new List<SqlParameter>();
            if (navId.HasValue && navId.Value > 0)
            {
                where += " AND Nav_ID = @id";
                ps.Add(new SqlParameter("@id", navId.Value));
            }

            int safeLimit = Math.Clamp(limit, 1, 2000);
            string sql = $@"
                SELECT TOP ({safeLimit}) Log_ID, Nav_ID, Title, Target, Offline_At, Recovered_At, Duration_Seconds, Error_Reason, Created_At
                FROM Ops_Nav_Outage_Logs
                WHERE {where}
                ORDER BY Offline_At DESC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, ps.ToArray());
            var list = new List<OpsNavOutageLog>();
            if (dt != null)
            {
                foreach (DataRow row in dt.Rows)
                {
                    list.Add(new OpsNavOutageLog
                    {
                        LogId = Convert.ToInt32(row["Log_ID"]),
                        NavId = Convert.ToInt32(row["Nav_ID"]),
                        Title = row["Title"]?.ToString() ?? "",
                        Target = row["Target"]?.ToString() ?? "",
                        OfflineAt = Convert.ToDateTime(row["Offline_At"]),
                        RecoveredAt = row["Recovered_At"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["Recovered_At"]),
                        DurationSeconds = row["Duration_Seconds"] != DBNull.Value ? Convert.ToInt32(row["Duration_Seconds"]) : 0,
                        ErrorReason = row["Error_Reason"]?.ToString() ?? "",
                        CreatedAt = Convert.ToDateTime(row["Created_At"])
                    });
                }
            }
            return list;
        }

        /// <summary>
        /// 重置 SLA 统计与离线计时器（重新开始统计指标）
        /// </summary>
        public async Task<bool> ResetSlaStatsAsync(int? navId = null)
        {
            CurrentUser.EnsureCanEdit("重置 SLA 统计");
            if (navId.HasValue && navId.Value > 0)
            {
                const string sql = "UPDATE Ops_Navigation_Items SET Total_Checks = 0, Success_Checks = 0, Offline_Start_Time = NULL, Total_Downtime_Seconds = 0, Outage_Count = 0, Last_Error_Reason = NULL WHERE Nav_ID = @id";
                return await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@id", navId.Value)) > 0;
            }
            const string allSql = "UPDATE Ops_Navigation_Items SET Total_Checks = 0, Success_Checks = 0, Offline_Start_Time = NULL, Total_Downtime_Seconds = 0, Outage_Count = 0, Last_Error_Reason = NULL";
            return await SqlHelper.ExecuteNonQueryAsync(allSql) > 0;
        }

        /// <summary>
        /// 从现有的 Assets_Master 网络设备（打印机/交换机/路由器/防火墙）中自动同步生成导航卡片
        /// </summary>
        public async Task<int> ImportFromNetworkDevicesAsync(string operatorName)
        {
            await EnsureOpsNavSchemaAsync();

            string sql = @"
                INSERT INTO Ops_Navigation_Items (Category, Title, Url, Ip_Address, Description, Created_By, Created_At)
                SELECT 
                    CASE 
                        WHEN a.Device_Type = N'打印机' THEN N'办公打印机'
                        WHEN a.Device_Type = N'防火墙' THEN N'安全防护'
                        WHEN a.Device_Type = N'网络存储' THEN N'服务器/NAS'
                        ELSE N'网络设备'
                    END AS Category,
                    CASE 
                        WHEN ISNULL(a.Asset_Name, '') <> '' THEN a.Asset_Name
                        WHEN ISNULL(a.Brand, '') <> '' THEN a.Brand + ' ' + ISNULL(a.Model, '')
                        ELSE a.Device_Type + ' (' + a.IP_Address + ')'
                    END AS Title,
                    'http://' + a.IP_Address AS Url,
                    a.IP_Address,
                    N'来自网络设备台账 (' + a.SW_No + N' · ' + ISNULL(a.Site, '') + N' ' + ISNULL(a.Floor, '') + N')',
                    @op,
                    GETDATE()
                FROM Assets_Master a
                WHERE a.Device_Type IN (N'路由器', N'交换机', N'打印机', N'防火墙', N'无线AP', N'网络存储')
                  AND (a.IsDeleted IS NULL OR a.IsDeleted = 0)
                  AND a.IP_Address IS NOT NULL AND a.IP_Address <> ''
                  AND NOT EXISTS (
                      SELECT 1 FROM Ops_Navigation_Items n 
                      WHERE (n.IsDeleted IS NULL OR n.IsDeleted = 0)
                        AND (n.Ip_Address = a.IP_Address OR n.Url LIKE '%' + a.IP_Address + '%')
                  )";

            return await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@op", operatorName ?? "Admin"));
        }
    }
}