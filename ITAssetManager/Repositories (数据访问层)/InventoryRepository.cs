using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ITAssetManager
{
    public enum InventoryScanOutcome
    {
        Marked,
        AlreadyInventoried,
        ProfitAdded,
        NotInTask,
        TaskArchived,
        TaskNotFound,
        OutOfScope
    }

    public sealed record InventoryScanResult(
        InventoryScanOutcome Outcome,
        string SwNo,
        DateTime? PreviousScanTime = null,
        string? PreviousOperator = null,
        string? PreviousStatus = null,
        string? Message = null);

    public class InventoryRepository
    {
        private static volatile bool _schemaEnsured;
        private static readonly SemaphoreSlim _schemaLock = new(1, 1);

        public async Task<bool> EnsureSchemaAsync()
        {
            if (_schemaEnsured) return true;
            await _schemaLock.WaitAsync();
            try
            {
                if (_schemaEnsured) return true;
                string sql = @"
IF OBJECT_ID(N'dbo.Inventory_Tasks') IS NULL
BEGIN
    CREATE TABLE dbo.Inventory_Tasks (
        Task_ID      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Inventory_Tasks PRIMARY KEY,
        Task_Name    NVARCHAR(100) NOT NULL,
        STATUS       NVARCHAR(20)  NOT NULL CONSTRAINT DF_InvTasks_Status DEFAULT(N'进行中'),
        Created_By   NVARCHAR(50)  NULL,
        Created_Date DATETIME2     NOT NULL CONSTRAINT DF_InvTasks_CreatedDate DEFAULT(GETDATE()),
        Site         NVARCHAR(50)  NULL,
        Finished_At  DATETIME2     NULL,
        Finished_By  NVARCHAR(50)  NULL
    );
END;

IF COL_LENGTH(N'dbo.Inventory_Tasks', N'Created_Date') IS NULL
    ALTER TABLE dbo.Inventory_Tasks ADD Created_Date DATETIME2 NULL CONSTRAINT DF_InvTasks_CreatedDate_Mig DEFAULT(GETDATE());
IF COL_LENGTH(N'dbo.Inventory_Tasks', N'Site') IS NULL
    ALTER TABLE dbo.Inventory_Tasks ADD Site NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.Inventory_Tasks', N'Finished_At') IS NULL
    ALTER TABLE dbo.Inventory_Tasks ADD Finished_At DATETIME2 NULL;
IF COL_LENGTH(N'dbo.Inventory_Tasks', N'Finished_By') IS NULL
    ALTER TABLE dbo.Inventory_Tasks ADD Finished_By NVARCHAR(50) NULL;

UPDATE dbo.Inventory_Tasks SET STATUS = N'进行中' WHERE STATUS IS NULL OR LTRIM(RTRIM(STATUS)) = N'';

IF OBJECT_ID(N'dbo.Inventory_Details') IS NULL
BEGIN
    CREATE TABLE dbo.Inventory_Details (
        Detail_ID           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Inventory_Details PRIMARY KEY,
        Task_ID             INT           NOT NULL,
        SW_No               NVARCHAR(100) NOT NULL,
        Scan_Status         NVARCHAR(20)  NOT NULL CONSTRAINT DF_InvDetails_ScanStatus DEFAULT(N'待盘点'),
        Scan_Time           DATETIME2     NULL,
        Operator            NVARCHAR(50)  NULL,
        Snapshot_Owner      NVARCHAR(100) NULL,
        Snapshot_Dept       NVARCHAR(100) NULL,
        Snapshot_Site       NVARCHAR(50)  NULL,
        Snapshot_Model      NVARCHAR(150) NULL,
        Snapshot_DeviceType NVARCHAR(50)  NULL,
        Snapshot_SN         NVARCHAR(100) NULL,
        Diff_Remark         NVARCHAR(200) NULL
    );
END;

IF COL_LENGTH(N'dbo.Inventory_Details', N'Scan_Status') IS NULL
    ALTER TABLE dbo.Inventory_Details ADD Scan_Status NVARCHAR(20) NOT NULL CONSTRAINT DF_InvDetails_ScanStatus_Mig DEFAULT(N'待盘点');
IF COL_LENGTH(N'dbo.Inventory_Details', N'Scan_Time') IS NULL
    ALTER TABLE dbo.Inventory_Details ADD Scan_Time DATETIME2 NULL;
IF COL_LENGTH(N'dbo.Inventory_Details', N'Operator') IS NULL
    ALTER TABLE dbo.Inventory_Details ADD Operator NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.Inventory_Details', N'Snapshot_Owner') IS NULL
    ALTER TABLE dbo.Inventory_Details ADD Snapshot_Owner NVARCHAR(100) NULL;
IF COL_LENGTH(N'dbo.Inventory_Details', N'Snapshot_Dept') IS NULL
    ALTER TABLE dbo.Inventory_Details ADD Snapshot_Dept NVARCHAR(100) NULL;
IF COL_LENGTH(N'dbo.Inventory_Details', N'Snapshot_Site') IS NULL
    ALTER TABLE dbo.Inventory_Details ADD Snapshot_Site NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.Inventory_Details', N'Snapshot_Model') IS NULL
    ALTER TABLE dbo.Inventory_Details ADD Snapshot_Model NVARCHAR(150) NULL;
IF COL_LENGTH(N'dbo.Inventory_Details', N'Snapshot_DeviceType') IS NULL
    ALTER TABLE dbo.Inventory_Details ADD Snapshot_DeviceType NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.Inventory_Details', N'Snapshot_SN') IS NULL
    ALTER TABLE dbo.Inventory_Details ADD Snapshot_SN NVARCHAR(100) NULL;
IF COL_LENGTH(N'dbo.Inventory_Details', N'Diff_Remark') IS NULL
    ALTER TABLE dbo.Inventory_Details ADD Diff_Remark NVARCHAR(200) NULL;

-- 清理历史重复的 (Task_ID, SW_No) 行（优先保留已盘点/盘盈与最新记录），再建立唯一约束防止并发扫码双写
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Inventory_Details') AND name = N'UX_InvDetails_Task_SWNo')
BEGIN
    ;WITH Ranked AS (
        SELECT Detail_ID,
               ROW_NUMBER() OVER (
                   PARTITION BY Task_ID, SW_No
                   ORDER BY CASE WHEN Scan_Status IN (N'已盘点', N'盘盈') THEN 0 WHEN Scan_Status = N'疑丢失' THEN 1 ELSE 2 END,
                            Scan_Time DESC, Detail_ID DESC
               ) AS rn
        FROM dbo.Inventory_Details
    )
    DELETE FROM Ranked WHERE rn > 1;

    CREATE UNIQUE INDEX UX_InvDetails_Task_SWNo ON dbo.Inventory_Details(Task_ID, SW_No);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Inventory_Details') AND name = N'IX_InvDetails_SWNo')
BEGIN
    CREATE INDEX IX_InvDetails_SWNo ON dbo.Inventory_Details(SW_No);
END;";
                await SqlHelper.ExecuteNonQueryAsync(sql);
                _schemaEnsured = true;
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryRepository.EnsureSchemaAsync", ex);
                return false;
            }
            finally
            {
                _schemaLock.Release();
            }
        }

        private static string NormalizeOperator(string? operatorName)
        {
            if (!string.IsNullOrWhiteSpace(operatorName)) return operatorName.Trim();
            if (!string.IsNullOrWhiteSpace(CurrentUser.RealName)) return CurrentUser.RealName.Trim();
            if (!string.IsNullOrWhiteSpace(CurrentUser.Username)) return CurrentUser.Username.Trim();
            return "IT运维";
        }

        private static string? NormalizeSiteFilter(string? site)
        {
            if (string.IsNullOrWhiteSpace(site)) return null;
            string s = site.Trim();
            if (s == "全部" || s == "全厂区" || string.Equals(s, "ALL", StringComparison.OrdinalIgnoreCase))
                return null;
            return s;
        }

        /// <summary>校验当前用户是否有权访问/操作指定盘点任务，并返回任务状态</summary>
        private static async Task<(bool Found, bool InScope, bool IsArchived, string? TaskSite, string TaskName)>
            GetTaskGuardAsync(SqlConnection conn, SqlTransaction? tx, int taskId, bool withUpdateLock)
        {
            string hint = withUpdateLock ? "WITH (UPDLOCK, HOLDLOCK)" : string.Empty;
            string sql = $"SELECT Task_Name, ISNULL(STATUS, N'进行中') AS STATUS, Site FROM dbo.Inventory_Tasks {hint} WHERE Task_ID = @taskId";
            using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add(new SqlParameter("@taskId", taskId));
            using var reader = await cmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                return (false, false, false, null, string.Empty);

            string taskName = reader.IsDBNull(0) ? string.Empty : reader.GetString(0);
            string status = reader.IsDBNull(1) ? "进行中" : reader.GetString(1);
            string? taskSite = reader.IsDBNull(2) ? null : reader.GetString(2);

            string? scoped = CurrentUser.ScopedSite;
            bool inScope = string.IsNullOrEmpty(scoped) ||
                           string.Equals(taskSite, scoped, StringComparison.OrdinalIgnoreCase);

            return (true, inScope, status == "已完成", taskSite, taskName);
        }

        /// <summary>获取盘点任务列表（含应盘/已盘/盘盈/异常/待盘聚合进度，严格隔离厂区范围）</summary>
        public async Task<DataTable> GetTasksAsync()
        {
            await EnsureSchemaAsync();
            string? scopedSite = CurrentUser.ScopedSite;
            string whereSite = string.IsNullOrEmpty(scopedSite)
                ? string.Empty
                : "WHERE t.Site = @scopedSite";

            string sql = $@"
SELECT
    t.Task_ID,
    t.Task_Name,
    ISNULL(t.STATUS, N'进行中') AS STATUS,
    ISNULL(t.Created_By, N'') AS Created_By,
    COALESCE(t.Created_Date, GETDATE()) AS Created_At,
    ISNULL(NULLIF(t.Site, N''), N'全部') AS Site,
    t.Finished_At,
    ISNULL(t.Finished_By, N'') AS Finished_By,
    ISNULL(agg.Planned_Assets, 0) AS Total_Assets,
    ISNULL(agg.Checked_Assets, 0) AS Checked_Assets,
    ISNULL(agg.Surplus_Assets, 0) AS Surplus_Assets,
    ISNULL(agg.Missing_Assets, 0) AS Missing_Assets,
    ISNULL(agg.Pending_Assets, 0) AS Pending_Assets
FROM dbo.Inventory_Tasks t
LEFT JOIN (
    SELECT
        Task_ID,
        SUM(CASE WHEN ISNULL(Scan_Status, N'待盘点') <> N'盘盈' THEN 1 ELSE 0 END) AS Planned_Assets,
        SUM(CASE WHEN Scan_Status = N'已盘点' THEN 1 ELSE 0 END) AS Checked_Assets,
        SUM(CASE WHEN Scan_Status = N'盘盈' THEN 1 ELSE 0 END) AS Surplus_Assets,
        SUM(CASE WHEN Scan_Status IN (N'疑丢失', N'异常') THEN 1 ELSE 0 END) AS Missing_Assets,
        SUM(CASE WHEN ISNULL(Scan_Status, N'待盘点') NOT IN (N'已盘点', N'盘盈', N'疑丢失', N'异常') THEN 1 ELSE 0 END) AS Pending_Assets
    FROM dbo.Inventory_Details
    GROUP BY Task_ID
) agg ON agg.Task_ID = t.Task_ID
{whereSite}
ORDER BY t.Task_ID DESC";

            if (string.IsNullOrEmpty(scopedSite))
                return await SqlHelper.ExecuteTableAsync(sql);

            return await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@scopedSite", scopedSite));
        }

        /// <summary>发起新盘点任务（按厂区权限隔离 + 冻结盘点快照字段 + 同事务审计日志）</summary>
        public async Task<int> CreateTaskAsync(string taskName, string operatorName, string? targetSite = null)
        {
            CurrentUser.EnsureCanEdit("发起盘点任务");
            if (string.IsNullOrWhiteSpace(taskName))
                throw new ArgumentException("盘点任务名称不能为空。", nameof(taskName));

            await EnsureSchemaAsync();

            string op = NormalizeOperator(operatorName);
            string? effectiveSite = CurrentUser.ScopedSite ?? NormalizeSiteFilter(targetSite);

            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                const string insertTaskSql = @"
INSERT INTO dbo.Inventory_Tasks (Task_Name, STATUS, Created_By, Created_Date, Site)
VALUES (@name, N'进行中', @user, GETDATE(), @site);
SELECT CAST(SCOPE_IDENTITY() AS INT);";

                int newTaskId;
                using (var cmd = new SqlCommand(insertTaskSql, conn, tx))
                {
                    cmd.Parameters.Add(new SqlParameter("@name", taskName.Trim()));
                    cmd.Parameters.Add(new SqlParameter("@user", op));
                    cmd.Parameters.Add(new SqlParameter("@site", (object?)effectiveSite ?? DBNull.Value));
                    newTaskId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                string siteCondition = string.IsNullOrEmpty(effectiveSite)
                    ? string.Empty
                    : "AND Site = @site";

                string insertDetailsSql = $@"
INSERT INTO dbo.Inventory_Details
    (Task_ID, SW_No, Scan_Status, Snapshot_Owner, Snapshot_Dept, Snapshot_Site, Snapshot_Model, Snapshot_DeviceType, Snapshot_SN)
SELECT
    @taskId,
    SW_No,
    N'待盘点',
    Owner_Chinese_Name,
    Department,
    Site,
    Model,
    Device_Type,
    Host_SN
FROM dbo.Assets_Master
WHERE ISNULL(STATUS, N'') NOT IN (N'报废', N'Retired')
  AND (IsDeleted IS NULL OR IsDeleted = 0)
  {siteCondition}";

                int detailCount;
                using (var cmd = new SqlCommand(insertDetailsSql, conn, tx))
                {
                    cmd.Parameters.Add(new SqlParameter("@taskId", newTaskId));
                    if (!string.IsNullOrEmpty(effectiveSite))
                        cmd.Parameters.Add(new SqlParameter("@site", effectiveSite));
                    detailCount = await cmd.ExecuteNonQueryAsync();
                }

                var (logSql, logParams) = SqlHelper.BuildLogCommand(
                    $"INV-TASK-{newTaskId}",
                    "发起盘点",
                    $"发起盘点任务【{taskName.Trim()}】，范围:[{effectiveSite ?? "全部厂区"}]，快照载入 {detailCount} 台资产",
                    op);
                using (var logCmd = new SqlCommand(logSql, conn, tx))
                {
                    if (logParams is { Length: > 0 }) logCmd.Parameters.AddRange(logParams);
                    await logCmd.ExecuteNonQueryAsync();
                }

                return newTaskId;
            });
        }

        /// <summary>获取盘点任务明细（含序列号/厂区/位置/差异备注；已归档任务优先展示冻结快照保证审计不可篡改）</summary>
        public async Task<DataTable> GetInventoryDetailsAsync(int taskId)
        {
            await EnsureSchemaAsync();
            string? scopedSite = CurrentUser.ScopedSite;
            string scopeFilter = string.IsNullOrEmpty(scopedSite)
                ? string.Empty
                : "AND t.Site = @scopedSite";

            string sql = $@"
SELECT
    d.Detail_ID AS N'明细ID',
    d.SW_No AS N'资产编号',
    CASE
        WHEN ISNULL(t.STATUS, N'进行中') = N'已完成'
            THEN COALESCE(NULLIF(d.Snapshot_Owner, N''), NULLIF(a.Owner_Chinese_Name, N''), N'未知/未登记')
        ELSE COALESCE(NULLIF(a.Owner_Chinese_Name, N''), NULLIF(d.Snapshot_Owner, N''), N'未知/未登记')
    END AS N'姓名',
    CASE
        WHEN ISNULL(t.STATUS, N'进行中') = N'已完成'
            THEN COALESCE(NULLIF(d.Snapshot_Dept, N''), NULLIF(a.Department, N''), N'未知部门')
        ELSE COALESCE(NULLIF(a.Department, N''), NULLIF(d.Snapshot_Dept, N''), N'未知部门')
    END AS N'使用部门',
    CASE
        WHEN ISNULL(t.STATUS, N'进行中') = N'已完成'
            THEN COALESCE(NULLIF(d.Snapshot_DeviceType, N''), NULLIF(a.Device_Type, N''), N'未知类型')
        ELSE COALESCE(NULLIF(a.Device_Type, N''), NULLIF(d.Snapshot_DeviceType, N''), N'未知类型')
    END AS N'设备类型',
    CASE
        WHEN ISNULL(t.STATUS, N'进行中') = N'已完成'
            THEN COALESCE(NULLIF(d.Snapshot_Model, N''), NULLIF(a.Model, N''), N'未知型号')
        ELSE COALESCE(NULLIF(a.Model, N''), NULLIF(d.Snapshot_Model, N''), N'未知型号')
    END AS N'型号',
    CASE
        WHEN ISNULL(t.STATUS, N'进行中') = N'已完成'
            THEN COALESCE(NULLIF(d.Snapshot_SN, N''), NULLIF(a.Host_SN, N''), N'')
        ELSE COALESCE(NULLIF(a.Host_SN, N''), NULLIF(d.Snapshot_SN, N''), N'')
    END AS N'序列号',
    CASE
        WHEN ISNULL(t.STATUS, N'进行中') = N'已完成'
            THEN COALESCE(NULLIF(d.Snapshot_Site, N''), NULLIF(a.Site, N''), N'')
        ELSE COALESCE(NULLIF(a.Site, N''), NULLIF(d.Snapshot_Site, N''), N'')
    END AS N'厂区',
    ISNULL(a.Brand, N'') AS N'品牌',
    ISNULL(a.Floor, N'') AS N'位置',
    ISNULL(d.Scan_Status, N'待盘点') AS N'盘点状态',
    d.Scan_Time AS N'盘点时间',
    ISNULL(d.Operator, N'') AS N'盘点人',
    ISNULL(d.Diff_Remark, N'') AS N'差异备注',
    CASE WHEN a.SW_No IS NULL THEN 0 ELSE 1 END AS N'在账标记'
FROM dbo.Inventory_Details d
INNER JOIN dbo.Inventory_Tasks t ON d.Task_ID = t.Task_ID
LEFT JOIN dbo.Assets_Master a ON d.SW_No = a.SW_No AND (a.IsDeleted IS NULL OR a.IsDeleted = 0)
WHERE d.Task_ID = @taskId
  {scopeFilter}
ORDER BY
    CASE
        WHEN d.Scan_Status = N'已盘点' THEN 0
        WHEN d.Scan_Status = N'盘盈' THEN 1
        WHEN d.Scan_Status IN (N'疑丢失', N'异常') THEN 2
        ELSE 3
    END,
    d.Scan_Time DESC,
    d.SW_No ASC";

            if (string.IsNullOrEmpty(scopedSite))
                return await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@taskId", taskId));

            return await SqlHelper.ExecuteTableAsync(
                sql,
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@scopedSite", scopedSite));
        }

        /// <summary>按原厂序列号反查台账资产编号（用于未在预加载列表内的扫码穿透）</summary>
        public async Task<string?> ResolveSwNoBySerialAsync(string serialOrSwNo)
        {
            if (string.IsNullOrWhiteSpace(serialOrSwNo)) return null;
            await EnsureSchemaAsync();

            string token = serialOrSwNo.Trim();
            string? scopedSite = CurrentUser.ScopedSite;
            string siteClause = string.IsNullOrEmpty(scopedSite) ? string.Empty : "AND Site = @scopedSite";

            string sql = $@"
SELECT TOP 1 SW_No
FROM dbo.Assets_Master
WHERE (IsDeleted IS NULL OR IsDeleted = 0)
  {siteClause}
  AND (SW_No = @token OR Host_SN = @token)
ORDER BY CASE WHEN SW_No = @token THEN 0 ELSE 1 END";

            var parameters = string.IsNullOrEmpty(scopedSite)
                ? new[] { new SqlParameter("@token", token) }
                : new[] { new SqlParameter("@token", token), new SqlParameter("@scopedSite", scopedSite) };

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, parameters);
            return dt.Rows.Count > 0 ? dt.Rows[0]["SW_No"]?.ToString() : null;
        }

        public async Task<bool> IsAssetInTaskAsync(int taskId, string swNo)
        {
            await EnsureSchemaAsync();
            const string checkSql = "SELECT COUNT(1) FROM dbo.Inventory_Details WHERE Task_ID = @taskId AND SW_No = @swNo";
            DataTable dt = await SqlHelper.ExecuteTableAsync(
                checkSql,
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo.Trim()));
            return dt?.Rows.Count > 0 && Convert.ToInt32(dt.Rows[0][0]) > 0;
        }

        /// <summary>
        /// 原子事务扫码核验（防归档篡改、防并发重复行、保留首次盘点时间并提示重复扫码）
        /// </summary>
        public async Task<InventoryScanResult> ScanAssetAsync(
            int taskId,
            string swNo,
            string operatorName,
            bool allowAutoProfit = false,
            bool forceOverwrite = false)
        {
            CurrentUser.EnsureCanEdit("扫码盘点资产");
            if (taskId <= 0 || string.IsNullOrWhiteSpace(swNo))
                return new InventoryScanResult(InventoryScanOutcome.TaskNotFound, swNo ?? string.Empty, Message: "参数不完整");

            await EnsureSchemaAsync();
            string cleanSwNo = swNo.Trim();
            string op = NormalizeOperator(operatorName);

            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                var guard = await GetTaskGuardAsync(conn, tx, taskId, withUpdateLock: true);
                if (!guard.Found)
                    return new InventoryScanResult(InventoryScanOutcome.TaskNotFound, cleanSwNo, Message: "盘点任务不存在");
                if (!guard.InScope)
                    return new InventoryScanResult(InventoryScanOutcome.OutOfScope, cleanSwNo, Message: "无权操作跨厂区盘点任务");
                if (guard.IsArchived)
                    return new InventoryScanResult(InventoryScanOutcome.TaskArchived, cleanSwNo, Message: "当前盘点任务已归档锁定，无法继续扫码");

                const string checkSql = @"
SELECT Scan_Status, Scan_Time, Operator
FROM dbo.Inventory_Details WITH (UPDLOCK, HOLDLOCK)
WHERE Task_ID = @taskId AND SW_No = @swNo";

                bool exists = false;
                string existingStatus = "待盘点";
                DateTime? existingTime = null;
                string? existingOp = null;

                using (var cmd = new SqlCommand(checkSql, conn, tx))
                {
                    cmd.Parameters.Add(new SqlParameter("@taskId", taskId));
                    cmd.Parameters.Add(new SqlParameter("@swNo", cleanSwNo));
                    using var r = await cmd.ExecuteReaderAsync();
                    if (await r.ReadAsync())
                    {
                        exists = true;
                        existingStatus = r.IsDBNull(0) ? "待盘点" : r.GetString(0);
                        existingTime = r.IsDBNull(1) ? null : r.GetDateTime(1);
                        existingOp = r.IsDBNull(2) ? null : r.GetString(2);
                    }
                }

                if (exists)
                {
                    if (!forceOverwrite && (existingStatus == "已盘点" || existingStatus == "盘盈"))
                    {
                        return new InventoryScanResult(
                            InventoryScanOutcome.AlreadyInventoried,
                            cleanSwNo,
                            existingTime,
                            existingOp,
                            existingStatus,
                            $"资产 {cleanSwNo} 已于 {existingTime?.ToString("HH:mm:ss") ?? "先前"} 由 {existingOp ?? "盘点员"} 核验");
                    }

                    const string updSql = @"
UPDATE dbo.Inventory_Details
SET Scan_Status = N'已盘点', Scan_Time = GETDATE(), Operator = @operator
WHERE Task_ID = @taskId AND SW_No = @swNo";
                    using var updCmd = new SqlCommand(updSql, conn, tx);
                    updCmd.Parameters.Add(new SqlParameter("@operator", op));
                    updCmd.Parameters.Add(new SqlParameter("@taskId", taskId));
                    updCmd.Parameters.Add(new SqlParameter("@swNo", cleanSwNo));
                    await updCmd.ExecuteNonQueryAsync();

                    return new InventoryScanResult(InventoryScanOutcome.Marked, cleanSwNo, DateTime.Now, op, "已盘点", "核验成功");
                }

                if (!allowAutoProfit)
                    return new InventoryScanResult(InventoryScanOutcome.NotInTask, cleanSwNo, Message: "该资产不在本次盘点预设清单中");

                await InsertProfitDetailInternalAsync(conn, tx, taskId, cleanSwNo, op);
                return new InventoryScanResult(InventoryScanOutcome.ProfitAdded, cleanSwNo, DateTime.Now, op, "盘盈", "已自动登记为盘盈资产");
            });
        }

        private static async Task InsertProfitDetailInternalAsync(SqlConnection conn, SqlTransaction tx, int taskId, string cleanSwNo, string op)
        {
            const string insertSql = @"
INSERT INTO dbo.Inventory_Details
    (Task_ID, SW_No, Scan_Status, Scan_Time, Operator, Snapshot_Owner, Snapshot_Dept, Snapshot_Site, Snapshot_Model, Snapshot_DeviceType, Snapshot_SN)
SELECT
    @taskId,
    @swNo,
    N'盘盈',
    GETDATE(),
    @operator,
    a.Owner_Chinese_Name,
    a.Department,
    a.Site,
    a.Model,
    a.Device_Type,
    a.Host_SN
FROM (SELECT 1 AS dummy) d
LEFT JOIN dbo.Assets_Master a ON a.SW_No = @swNo AND (a.IsDeleted IS NULL OR a.IsDeleted = 0)";

            using (var cmd = new SqlCommand(insertSql, conn, tx))
            {
                cmd.Parameters.Add(new SqlParameter("@taskId", taskId));
                cmd.Parameters.Add(new SqlParameter("@swNo", cleanSwNo));
                cmd.Parameters.Add(new SqlParameter("@operator", op));
                await cmd.ExecuteNonQueryAsync();
            }

            var (logSql, logParams) = SqlHelper.BuildLogCommand(
                cleanSwNo,
                "盘盈登记",
                $"盘点任务 #{taskId} 现场扫入清单外资产并登记为【盘盈】",
                op);
            using (var logCmd = new SqlCommand(logSql, conn, tx))
            {
                if (logParams is { Length: > 0 }) logCmd.Parameters.AddRange(logParams);
                await logCmd.ExecuteNonQueryAsync();
            }
        }

        /// <summary>登记盘盈资产（原子幂等，绝不写入重复行且严格标记为 N'盘盈'）</summary>
        public async Task<bool> AddProfitAssetAsync(int taskId, string swNo, string operatorName)
        {
            CurrentUser.EnsureCanEdit("登记盘盈资产");
            if (taskId <= 0 || string.IsNullOrWhiteSpace(swNo)) return false;

            await EnsureSchemaAsync();
            string cleanSwNo = swNo.Trim();
            string op = NormalizeOperator(operatorName);

            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                var guard = await GetTaskGuardAsync(conn, tx, taskId, withUpdateLock: true);
                if (!guard.Found || !guard.InScope || guard.IsArchived) return false;

                const string checkSql = "SELECT COUNT(1) FROM dbo.Inventory_Details WITH (UPDLOCK, HOLDLOCK) WHERE Task_ID = @taskId AND SW_No = @swNo";
                using (var chk = new SqlCommand(checkSql, conn, tx))
                {
                    chk.Parameters.Add(new SqlParameter("@taskId", taskId));
                    chk.Parameters.Add(new SqlParameter("@swNo", cleanSwNo));
                    if (Convert.ToInt32(await chk.ExecuteScalarAsync()) > 0)
                    {
                        // 已在清单中则更新为已盘点（不重复插入）
                        const string upd = "UPDATE dbo.Inventory_Details SET Scan_Status = N'已盘点', Scan_Time = GETDATE(), Operator = @operator WHERE Task_ID = @taskId AND SW_No = @swNo";
                        using var ucmd = new SqlCommand(upd, conn, tx);
                        ucmd.Parameters.Add(new SqlParameter("@operator", op));
                        ucmd.Parameters.Add(new SqlParameter("@taskId", taskId));
                        ucmd.Parameters.Add(new SqlParameter("@swNo", cleanSwNo));
                        return await ucmd.ExecuteNonQueryAsync() > 0;
                    }
                }

                await InsertProfitDetailInternalAsync(conn, tx, taskId, cleanSwNo, op);
                return true;
            });
        }

        public async Task<bool> MarkInventoriedAsync(int taskId, string swNo, string operatorName)
        {
            int affected = await MarkInventoriedBatchAsync(taskId, new[] { swNo }, operatorName);
            return affected > 0;
        }

        public async Task<int> MarkInventoriedBatchAsync(int taskId, IEnumerable<string> swNos, string operatorName)
        {
            CurrentUser.EnsureCanEdit("标记已盘点");
            return await UpdateStatusBatchInternalAsync(taskId, swNos, "已盘点", NormalizeOperator(operatorName), setTimestamp: true);
        }

        public async Task<bool> ResetToPendingAsync(int taskId, string swNo)
        {
            int affected = await ResetToPendingBatchAsync(taskId, new[] { swNo });
            return affected > 0;
        }

        public async Task<int> ResetToPendingBatchAsync(int taskId, IEnumerable<string> swNos)
        {
            CurrentUser.EnsureCanEdit("重置待盘点");
            return await UpdateStatusBatchInternalAsync(taskId, swNos, "待盘点", null, setTimestamp: false);
        }

        public async Task<bool> MarkMissingAsync(int taskId, string swNo, string operatorName)
        {
            int affected = await MarkMissingBatchAsync(taskId, new[] { swNo }, operatorName);
            return affected > 0;
        }

        public async Task<int> MarkMissingBatchAsync(int taskId, IEnumerable<string> swNos, string operatorName)
        {
            CurrentUser.EnsureCanEdit("标记盘亏异常");
            string op = NormalizeOperator(operatorName);
            int affected = await UpdateStatusBatchInternalAsync(taskId, swNos, "疑丢失", op, setTimestamp: true);
            if (affected > 0)
            {
                var first = swNos.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? $"INV-TASK-{taskId}";
                await SqlHelper.WriteLogAsync(first, "盘亏标记", $"盘点任务 #{taskId} 标记 {affected} 台设备为【疑丢失】", op);
            }
            return affected;
        }

        private async Task<int> UpdateStatusBatchInternalAsync(
            int taskId, IEnumerable<string> swNos, string targetStatus, string? op, bool setTimestamp)
        {
            var list = swNos?
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();
            if (taskId <= 0 || list.Count == 0) return 0;

            await EnsureSchemaAsync();

            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                var guard = await GetTaskGuardAsync(conn, tx, taskId, withUpdateLock: true);
                if (!guard.Found || !guard.InScope || guard.IsArchived) return 0;

                string sql = setTimestamp
                    ? "UPDATE dbo.Inventory_Details SET Scan_Status = @status, Scan_Time = GETDATE(), Operator = @operator WHERE Task_ID = @taskId AND SW_No = @swNo"
                    : "UPDATE dbo.Inventory_Details SET Scan_Status = @status, Scan_Time = NULL, Operator = NULL WHERE Task_ID = @taskId AND SW_No = @swNo";

                int total = 0;
                foreach (var sw in list)
                {
                    using var cmd = new SqlCommand(sql, conn, tx);
                    cmd.Parameters.Add(new SqlParameter("@status", targetStatus));
                    if (setTimestamp) cmd.Parameters.Add(new SqlParameter("@operator", op ?? "IT运维"));
                    cmd.Parameters.Add(new SqlParameter("@taskId", taskId));
                    cmd.Parameters.Add(new SqlParameter("@swNo", sw));
                    total += await cmd.ExecuteNonQueryAsync();
                }
                return total;
            });
        }

        /// <summary>更新单条盘点明细的差异备注</summary>
        public async Task<bool> UpdateDiffRemarkAsync(int taskId, string swNo, string? remark)
        {
            CurrentUser.EnsureCanEdit("更新盘点备注");
            if (taskId <= 0 || string.IsNullOrWhiteSpace(swNo)) return false;

            await EnsureSchemaAsync();
            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                var guard = await GetTaskGuardAsync(conn, tx, taskId, withUpdateLock: true);
                if (!guard.Found || !guard.InScope || guard.IsArchived) return false;

                const string sql = "UPDATE dbo.Inventory_Details SET Diff_Remark = @remark WHERE Task_ID = @taskId AND SW_No = @swNo";
                using var cmd = new SqlCommand(sql, conn, tx);
                cmd.Parameters.Add(new SqlParameter("@remark", string.IsNullOrWhiteSpace(remark) ? (object)DBNull.Value : remark.Trim()));
                cmd.Parameters.Add(new SqlParameter("@taskId", taskId));
                cmd.Parameters.Add(new SqlParameter("@swNo", swNo.Trim()));
                return await cmd.ExecuteNonQueryAsync() > 0;
            });
        }

        public async Task<bool> RemoveDetailAsync(int taskId, string swNo)
        {
            int removed = await RemoveDetailBatchAsync(taskId, new[] { swNo });
            return removed > 0;
        }

        public async Task<int> RemoveDetailBatchAsync(int taskId, IEnumerable<string> swNos)
        {
            CurrentUser.EnsureCanEdit("剔除盘点明细");
            var list = swNos?
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();
            if (taskId <= 0 || list.Count == 0) return 0;

            await EnsureSchemaAsync();
            string op = NormalizeOperator(null);

            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                var guard = await GetTaskGuardAsync(conn, tx, taskId, withUpdateLock: true);
                if (!guard.Found || !guard.InScope || guard.IsArchived) return 0;

                int total = 0;
                const string sql = "DELETE FROM dbo.Inventory_Details WHERE Task_ID = @taskId AND SW_No = @swNo";
                foreach (var sw in list)
                {
                    using var cmd = new SqlCommand(sql, conn, tx);
                    cmd.Parameters.Add(new SqlParameter("@taskId", taskId));
                    cmd.Parameters.Add(new SqlParameter("@swNo", sw));
                    total += await cmd.ExecuteNonQueryAsync();
                }

                if (total > 0)
                {
                    var (logSql, logParams) = SqlHelper.BuildLogCommand(
                        $"INV-TASK-{taskId}",
                        "剔除明细",
                        $"从盘点任务 #{taskId} 剔除 {total} 条资产明细（首批：{string.Join(",", list.Take(5))}）",
                        op);
                    using var logCmd = new SqlCommand(logSql, conn, tx);
                    if (logParams is { Length: > 0 }) logCmd.Parameters.AddRange(logParams);
                    await logCmd.ExecuteNonQueryAsync();
                }

                return total;
            });
        }

        public async Task<bool> DeleteTaskBatchAsync(int taskId)
        {
            CurrentUser.EnsureAdmin("删除盘点批次");
            if (taskId <= 0) return false;

            await EnsureSchemaAsync();
            string op = NormalizeOperator(null);

            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                var guard = await GetTaskGuardAsync(conn, tx, taskId, withUpdateLock: true);
                if (!guard.Found || !guard.InScope) return false;

                using (var delDetails = new SqlCommand("DELETE FROM dbo.Inventory_Details WHERE Task_ID = @taskId", conn, tx))
                {
                    delDetails.Parameters.Add(new SqlParameter("@taskId", taskId));
                    await delDetails.ExecuteNonQueryAsync();
                }

                int rows;
                using (var delTask = new SqlCommand("DELETE FROM dbo.Inventory_Tasks WHERE Task_ID = @taskId", conn, tx))
                {
                    delTask.Parameters.Add(new SqlParameter("@taskId", taskId));
                    rows = await delTask.ExecuteNonQueryAsync();
                }

                if (rows > 0)
                {
                    var (logSql, logParams) = SqlHelper.BuildLogCommand(
                        $"INV-TASK-{taskId}",
                        "删除盘点批次",
                        $"彻底删除盘点任务 #{taskId}【{guard.TaskName}】及其全部明细",
                        op);
                    using var logCmd = new SqlCommand(logSql, conn, tx);
                    if (logParams is { Length: > 0 }) logCmd.Parameters.AddRange(logParams);
                    await logCmd.ExecuteNonQueryAsync();
                }

                return rows > 0;
            });
        }

        /// <summary>
        /// 盘点修正责任人与部门：
        /// - 事务执行 + 校验厂区范围 + 跳过软删除资产；
        /// - 仅更新非空且发生真实变更的字段，绝不因另一字段留空而清空原值；
        /// - 无实际变化时不写虚假审计日志；有变化时刷新 UpdatedAt 并原子写 Asset_Logs。
        /// </summary>
        public async Task<bool> CorrectOwnerAndDeptAsync(string swNo, string? newOwner, string? newDept, string operatorName)
        {
            CurrentUser.EnsureCanEdit("盘点修正资产归属");
            if (string.IsNullOrWhiteSpace(swNo)) return false;

            string cleanSwNo = swNo.Trim();
            string? trimmedOwner = string.IsNullOrWhiteSpace(newOwner) ? null : newOwner.Trim();
            string? trimmedDept = string.IsNullOrWhiteSpace(newDept) ? null : newDept.Trim();
            if (trimmedOwner == null && trimmedDept == null) return false;

            await EnsureSchemaAsync();
            string op = NormalizeOperator(operatorName);
            string? scopedSite = CurrentUser.ScopedSite;

            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                string selectSql = string.IsNullOrEmpty(scopedSite)
                    ? "SELECT Owner_Chinese_Name, Department FROM dbo.Assets_Master WITH (UPDLOCK, HOLDLOCK) WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)"
                    : "SELECT Owner_Chinese_Name, Department FROM dbo.Assets_Master WITH (UPDLOCK, HOLDLOCK) WHERE SW_No = @swNo AND Site = @scopedSite AND (IsDeleted IS NULL OR IsDeleted = 0)";

                string curOwner = string.Empty;
                string curDept = string.Empty;
                using (var selCmd = new SqlCommand(selectSql, conn, tx))
                {
                    selCmd.Parameters.Add(new SqlParameter("@swNo", cleanSwNo));
                    if (!string.IsNullOrEmpty(scopedSite))
                        selCmd.Parameters.Add(new SqlParameter("@scopedSite", scopedSite));
                    using var r = await selCmd.ExecuteReaderAsync();
                    if (!await r.ReadAsync()) return false;
                    curOwner = r.IsDBNull(0) ? string.Empty : r.GetString(0).Trim();
                    curDept = r.IsDBNull(1) ? string.Empty : r.GetString(1).Trim();
                }

                string finalOwner = trimmedOwner ?? curOwner;
                string finalDept = trimmedDept ?? curDept;

                bool ownerChanged = !string.Equals(finalOwner, curOwner, StringComparison.Ordinal);
                bool deptChanged = !string.Equals(finalDept, curDept, StringComparison.Ordinal);
                if (!ownerChanged && !deptChanged) return false;

                string updateSql = string.IsNullOrEmpty(scopedSite)
                    ? "UPDATE dbo.Assets_Master SET Owner_Chinese_Name = @owner, Department = @dept, UpdatedAt = GETDATE() WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)"
                    : "UPDATE dbo.Assets_Master SET Owner_Chinese_Name = @owner, Department = @dept, UpdatedAt = GETDATE() WHERE SW_No = @swNo AND Site = @scopedSite AND (IsDeleted IS NULL OR IsDeleted = 0)";

                int rows;
                using (var updCmd = new SqlCommand(updateSql, conn, tx))
                {
                    updCmd.Parameters.Add(new SqlParameter("@owner", finalOwner));
                    updCmd.Parameters.Add(new SqlParameter("@dept", finalDept));
                    updCmd.Parameters.Add(new SqlParameter("@swNo", cleanSwNo));
                    if (!string.IsNullOrEmpty(scopedSite))
                        updCmd.Parameters.Add(new SqlParameter("@scopedSite", scopedSite));
                    rows = await updCmd.ExecuteNonQueryAsync();
                }

                if (rows > 0)
                {
                    var diffs = new List<string>();
                    if (ownerChanged) diffs.Add($"责任人:[{curOwner}]→[{finalOwner}]");
                    if (deptChanged) diffs.Add($"部门:[{curDept}]→[{finalDept}]");
                    var (logSql, logParams) = SqlHelper.BuildLogCommand(
                        cleanSwNo,
                        "盘点修正",
                        "盘点修正" + string.Join("，", diffs),
                        op);
                    using var logCmd = new SqlCommand(logSql, conn, tx);
                    if (logParams is { Length: > 0 }) logCmd.Parameters.AddRange(logParams);
                    await logCmd.ExecuteNonQueryAsync();
                    return true;
                }

                return false;
            });
        }

        public async Task<bool> FinishTaskAsync(int taskId, string? operatorName = null)
        {
            CurrentUser.EnsureCanEdit("归档盘点任务");
            if (taskId <= 0) return false;

            await EnsureSchemaAsync();
            string op = NormalizeOperator(operatorName);

            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                var guard = await GetTaskGuardAsync(conn, tx, taskId, withUpdateLock: true);
                if (!guard.Found || !guard.InScope || guard.IsArchived) return false;

                // 归档前同步补齐缺失的快照列，确保历史归档单永久定格
                const string backfillSnapshotSql = @"
UPDATE d
SET
    d.Snapshot_Owner = COALESCE(NULLIF(d.Snapshot_Owner, N''), a.Owner_Chinese_Name),
    d.Snapshot_Dept = COALESCE(NULLIF(d.Snapshot_Dept, N''), a.Department),
    d.Snapshot_Site = COALESCE(NULLIF(d.Snapshot_Site, N''), a.Site),
    d.Snapshot_Model = COALESCE(NULLIF(d.Snapshot_Model, N''), a.Model),
    d.Snapshot_DeviceType = COALESCE(NULLIF(d.Snapshot_DeviceType, N''), a.Device_Type),
    d.Snapshot_SN = COALESCE(NULLIF(d.Snapshot_SN, N''), a.Host_SN)
FROM dbo.Inventory_Details d
LEFT JOIN dbo.Assets_Master a ON d.SW_No = a.SW_No
WHERE d.Task_ID = @taskId";
                using (var snapCmd = new SqlCommand(backfillSnapshotSql, conn, tx))
                {
                    snapCmd.Parameters.Add(new SqlParameter("@taskId", taskId));
                    await snapCmd.ExecuteNonQueryAsync();
                }

                const string sql = "UPDATE dbo.Inventory_Tasks SET STATUS = N'已完成', Finished_At = GETDATE(), Finished_By = @op WHERE Task_ID = @taskId";
                int rows;
                using (var cmd = new SqlCommand(sql, conn, tx))
                {
                    cmd.Parameters.Add(new SqlParameter("@op", op));
                    cmd.Parameters.Add(new SqlParameter("@taskId", taskId));
                    rows = await cmd.ExecuteNonQueryAsync();
                }

                if (rows > 0)
                {
                    var (logSql, logParams) = SqlHelper.BuildLogCommand(
                        $"INV-TASK-{taskId}",
                        "归档盘点",
                        $"归档锁定盘点任务 #{taskId}【{guard.TaskName}】",
                        op);
                    using var logCmd = new SqlCommand(logSql, conn, tx);
                    if (logParams is { Length: > 0 }) logCmd.Parameters.AddRange(logParams);
                    await logCmd.ExecuteNonQueryAsync();
                }

                return rows > 0;
            });
        }
    }
}
