using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

namespace ITAssetManager
{
    public class WorkOrderRepository
    {
        private static volatile bool _schemaEnsured;
        private static readonly SemaphoreSlim _schemaLock = new(1, 1);

        private static string Truncate(string? value, int maxLen)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            string trimmed = value.Trim();
            return trimmed.Length <= maxLen ? trimmed : trimmed.Substring(0, maxLen);
        }

        private static string EscapeLike(string value)
            => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");

        private static string ResolveOperator(string? operatorName)
        {
            if (!string.IsNullOrWhiteSpace(operatorName)) return Truncate(operatorName, 50);
            if (!string.IsNullOrWhiteSpace(CurrentUser.RealName)) return Truncate(CurrentUser.RealName, 50);
            if (!string.IsNullOrWhiteSpace(CurrentUser.Username)) return Truncate(CurrentUser.Username, 50);
            return "IT运维";
        }

        private static async Task EnsureAssetInScopedSiteAsync(SqlConnection conn, SqlTransaction tx, string swNo, string actionName)
        {
            string? scopedSite = CurrentUser.ScopedSite;
            if (string.IsNullOrWhiteSpace(scopedSite) || string.IsNullOrWhiteSpace(swNo)) return;

            const string sql = @"
SELECT TOP 1 Site
FROM dbo.Assets_Master
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)";
            using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@swNo", swNo.Trim());
            object? obj = await cmd.ExecuteScalarAsync();
            if (obj != null && obj != DBNull.Value)
            {
                string site = obj.ToString()?.Trim() ?? string.Empty;
                if (!string.Equals(site, scopedSite, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UnauthorizedAccessException($"当前账号仅限操作厂区 [{scopedSite}] 的资产，禁止跨厂区{actionName}（目标资产属于 [{site}]）。");
                }
            }
        }

        public async Task<bool> EnsureSchemaAsync()
        {
            if (_schemaEnsured) return true;
            await _schemaLock.WaitAsync();
            try
            {
                if (_schemaEnsured) return true;
                string sql = @"
IF OBJECT_ID(N'dbo.IT_Troubleshooting_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.IT_Troubleshooting_Logs (
        Ticket_ID      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_IT_Troubleshooting_Logs PRIMARY KEY,
        SW_No          NVARCHAR(50)  NULL,
        Repair_Date    DATETIME2     NOT NULL CONSTRAINT DF_IT_Trouble_RepairDate DEFAULT(GETDATE()),
        Requester      NVARCHAR(50)  NOT NULL,
        Issue_Category NVARCHAR(50)  NOT NULL,
        Symptom        NVARCHAR(500) NOT NULL,
        Is_Resolved    BIT           NOT NULL CONSTRAINT DF_IT_Trouble_IsResolved DEFAULT(0),
        Solution       NVARCHAR(MAX) NULL,
        Keywords       NVARCHAR(200) NULL,
        Handler        NVARCHAR(50)  NOT NULL,
        Resolved_At    DATETIME2     NULL
    );
    CREATE INDEX IX_Trouble_SWNo ON dbo.IT_Troubleshooting_Logs(SW_No);
    CREATE INDEX IX_Trouble_Keywords ON dbo.IT_Troubleshooting_Logs(Keywords);
END;
IF COL_LENGTH(N'dbo.IT_Troubleshooting_Logs', N'Resolved_At') IS NULL
BEGIN
    ALTER TABLE dbo.IT_Troubleshooting_Logs ADD Resolved_At DATETIME2 NULL;
END;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.IT_Troubleshooting_Logs') AND name = 'IX_Trouble_Lookup')
BEGIN
    CREATE NONCLUSTERED INDEX IX_Trouble_Lookup ON dbo.IT_Troubleshooting_Logs(Is_Resolved, Issue_Category)
    INCLUDE (SW_No, Requester, Handler, Repair_Date);
END;";
                await SqlHelper.ExecuteNonQueryAsync(sql);
                _schemaEnsured = true;
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("WorkOrderRepository.EnsureSchemaAsync", ex);
                return false;
            }
            finally
            {
                _schemaLock.Release();
            }
        }

        public async Task<bool> HasOpenWorkOrderAsync(string swNo, string category)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return false;
            await EnsureSchemaAsync();

            string? scopedSite = CurrentUser.ScopedSite;
            string sql = @"
SELECT COUNT(1)
FROM dbo.IT_Troubleshooting_Logs t
LEFT JOIN dbo.Assets_Master a ON t.SW_No = a.SW_No AND (a.IsDeleted IS NULL OR a.IsDeleted = 0)
WHERE t.SW_No = @swNo
  AND t.Issue_Category = @category
  AND (t.Is_Resolved IS NULL OR t.Is_Resolved = 0)";

            var ps = new List<SqlParameter>
            {
                new("@swNo", swNo.Trim()),
                new("@category", category ?? string.Empty)
            };
            if (!string.IsNullOrWhiteSpace(scopedSite))
            {
                sql += " AND a.Site = @scopedSite";
                ps.Add(new SqlParameter("@scopedSite", scopedSite));
            }

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, ps.ToArray());
            return dt.Rows.Count > 0 && Convert.ToInt32(dt.Rows[0][0]) > 0;
        }

        /// <summary>
        /// 登记维修工单（事务）：工单入库 + 状态联动 + 资产日志写入在同一个事务内完成。
        /// 每次重试均在委托内部重新分配 SqlParameter，消除死锁重试参数复用异常。
        /// </summary>
        public async Task<bool> AddWorkOrderAsync(
            string swNo, string requester, string category,
            string symptom, bool isResolved, string solution,
            string keywords, string handler, bool autoSetInRepair = true)
        {
            CurrentUser.EnsureCanEdit("登记工单");
            await EnsureSchemaAsync();

            string cleanSwNo = Truncate(swNo, 50);
            string cleanRequester = Truncate(requester, 50);
            string cleanCategory = string.IsNullOrWhiteSpace(category) ? "其他" : Truncate(category, 50);
            string cleanSymptom = Truncate(symptom, 500);
            string cleanSolution = solution?.Trim() ?? string.Empty;
            string cleanKeywords = Truncate(keywords, 200);
            string cleanHandler = ResolveOperator(handler);
            string? scopedSite = CurrentUser.ScopedSite;

            const string insertSql = @"
INSERT INTO dbo.IT_Troubleshooting_Logs
    (SW_No, Repair_Date, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords, Handler, Resolved_At)
VALUES
    (@swNo, GETDATE(), @requester, @category, @symptom, @isResolved, @solution, @keywords, @handler, CASE WHEN @isResolved = 1 THEN GETDATE() ELSE NULL END)";

            string updateStatusSql = @"
UPDATE dbo.Assets_Master
SET STATUS = @inRepair, UpdatedAt = GETDATE()
WHERE SW_No = @swNo
  AND (IsDeleted IS NULL OR IsDeleted = 0)
  AND ISNULL(STATUS, N'') IN (@inUse, @inStock, @spare, @borrowed)";
            if (!string.IsNullOrWhiteSpace(scopedSite))
            {
                updateStatusSql += " AND Site = @scopedSite";
            }

            try
            {
                int total = await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
                {
                    if (!string.IsNullOrEmpty(cleanSwNo))
                    {
                        await EnsureAssetInScopedSiteAsync(conn, tx, cleanSwNo, "登记工单");
                    }

                    int count = 0;
                    using (var cmd = new SqlCommand(insertSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@swNo", string.IsNullOrEmpty(cleanSwNo) ? (object)DBNull.Value : cleanSwNo);
                        cmd.Parameters.AddWithValue("@requester", cleanRequester);
                        cmd.Parameters.AddWithValue("@category", cleanCategory);
                        cmd.Parameters.AddWithValue("@symptom", cleanSymptom);
                        cmd.Parameters.AddWithValue("@isResolved", isResolved ? 1 : 0);
                        cmd.Parameters.AddWithValue("@solution", cleanSolution);
                        cmd.Parameters.AddWithValue("@keywords", cleanKeywords);
                        cmd.Parameters.AddWithValue("@handler", cleanHandler);
                        count += await cmd.ExecuteNonQueryAsync();
                    }

                    int statusChanged = 0;
                    if (autoSetInRepair && !isResolved && !string.IsNullOrEmpty(cleanSwNo))
                    {
                        using var cmd = new SqlCommand(updateStatusSql, conn, tx);
                        cmd.Parameters.AddWithValue("@swNo", cleanSwNo);
                        cmd.Parameters.AddWithValue("@inRepair", AssetStatus.InRepair);
                        cmd.Parameters.AddWithValue("@inUse", AssetStatus.InUse);
                        cmd.Parameters.AddWithValue("@inStock", AssetStatus.InStock);
                        cmd.Parameters.AddWithValue("@spare", AssetStatus.Spare);
                        cmd.Parameters.AddWithValue("@borrowed", AssetStatus.Borrowed);
                        if (!string.IsNullOrWhiteSpace(scopedSite))
                        {
                            cmd.Parameters.AddWithValue("@scopedSite", scopedSite);
                        }
                        statusChanged = await cmd.ExecuteNonQueryAsync();
                    }

                    if (!string.IsNullOrEmpty(cleanSwNo))
                    {
                        string logText = $"报修人:[{cleanRequester}]，现象:[{cleanSymptom}]，解决状态:[{(isResolved ? "已解决" : "待跟进")}]"
                            + (statusChanged > 0 ? "，资产状态已自动置为维修中" : "");
                        var (logSql, logParams) = SqlHelper.BuildLogCommand(cleanSwNo, "设备维修", logText, cleanHandler);
                        using var logCmd = new SqlCommand(logSql, conn, tx);
                        if (logParams != null && logParams.Length > 0)
                        {
                            logCmd.Parameters.AddRange(logParams);
                        }
                        count += await logCmd.ExecuteNonQueryAsync();
                    }

                    return count;
                }, IsolationLevel.ReadCommitted);

                if (total > 0 && !string.IsNullOrEmpty(cleanSwNo))
                {
                    CachedAssetService.InvalidateCache(cleanSwNo);
                }
                return total > 0;
            }
            catch (UnauthorizedAccessException)
            {
                throw;
            }
            catch (Exception ex)
            {
                AppLogger.Error("WorkOrderRepository.AddWorkOrderAsync 事务回滚", ex);
                return false;
            }
        }

        public async Task<DataTable> GetWorkOrdersAsync(string swNo, int limit = 50)
        {
            await EnsureSchemaAsync();
            string? scopedSite = CurrentUser.ScopedSite;
            string sql = @"
SELECT TOP (@limit)
    t.Repair_Date AS '报修时间',
    t.Requester AS '报修人',
    t.Issue_Category AS '问题分类',
    t.Symptom AS '故障现象',
    CASE WHEN t.Is_Resolved = 1 THEN N'已解决' ELSE N'待跟进' END AS '解决状态',
    t.Solution AS '解决方案',
    t.Handler AS '处理人'
FROM dbo.IT_Troubleshooting_Logs t
LEFT JOIN dbo.Assets_Master a ON t.SW_No = a.SW_No AND (a.IsDeleted IS NULL OR a.IsDeleted = 0)
WHERE t.SW_No = @swNo";

            var ps = new List<SqlParameter>
            {
                new("@swNo", swNo ?? string.Empty),
                new("@limit", limit)
            };
            if (!string.IsNullOrWhiteSpace(scopedSite))
            {
                sql += " AND a.Site = @scopedSite";
                ps.Add(new SqlParameter("@scopedSite", scopedSite));
            }
            sql += " ORDER BY t.Repair_Date DESC";

            return await SqlHelper.ExecuteTableAsync(sql, ps.ToArray());
        }

        /// <summary>获取全局/厂区作用域工单准确 KPI 汇总（不受列表筛选条件及分页上限截断影响）</summary>
        public async Task<(int Total, int Pending, int Resolved)> GetWorkOrderKpiSummaryAsync(CancellationToken ct = default)
        {
            await EnsureSchemaAsync();
            string? scopedSite = CurrentUser.ScopedSite;
            string sql = @"
SELECT
    COUNT(1) AS Total,
    ISNULL(SUM(CASE WHEN t.Is_Resolved = 1 THEN 1 ELSE 0 END), 0) AS Resolved,
    ISNULL(SUM(CASE WHEN t.Is_Resolved IS NULL OR t.Is_Resolved = 0 THEN 1 ELSE 0 END), 0) AS Pending
FROM dbo.IT_Troubleshooting_Logs t
LEFT JOIN dbo.Assets_Master a ON t.SW_No = a.SW_No AND (a.IsDeleted IS NULL OR a.IsDeleted = 0)
WHERE 1=1";

            var ps = new List<SqlParameter>();
            if (!string.IsNullOrWhiteSpace(scopedSite))
            {
                sql += " AND (a.Site = @scopedSite OR t.SW_No IS NULL OR LTRIM(RTRIM(t.SW_No)) = N'')";
                ps.Add(new SqlParameter("@scopedSite", scopedSite));
            }

            ct.ThrowIfCancellationRequested();
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, ps.ToArray());
            if (dt.Rows.Count == 0) return (0, 0, 0);
            DataRow r = dt.Rows[0];
            int total = r["Total"] == DBNull.Value ? 0 : Convert.ToInt32(r["Total"]);
            int pending = r["Pending"] == DBNull.Value ? 0 : Convert.ToInt32(r["Pending"]);
            int resolved = r["Resolved"] == DBNull.Value ? 0 : Convert.ToInt32(r["Resolved"]);
            return (total, pending, resolved);
        }

        /// <summary>动态获取工单表中实际存在的问题分类（含自动治理/盘点/USB 违规等系统派单分类）</summary>
        public async Task<List<string>> GetDistinctCategoriesAsync(CancellationToken ct = default)
        {
            await EnsureSchemaAsync();
            var result = new List<string>
            {
                "全部", "软件报错", "硬件故障", "网络连接", "系统蓝屏",
                "打印机/外设", "账号权限", "现场资产核查", "资产流失核查", "其他"
            };
            try
            {
                string? scopedSite = CurrentUser.ScopedSite;
                string sql = @"
SELECT DISTINCT LTRIM(RTRIM(t.Issue_Category)) AS Cat
FROM dbo.IT_Troubleshooting_Logs t
LEFT JOIN dbo.Assets_Master a ON t.SW_No = a.SW_No AND (a.IsDeleted IS NULL OR a.IsDeleted = 0)
WHERE t.Issue_Category IS NOT NULL AND LTRIM(RTRIM(t.Issue_Category)) <> N''";
                var ps = new List<SqlParameter>();
                if (!string.IsNullOrWhiteSpace(scopedSite))
                {
                    sql += " AND (a.Site = @scopedSite OR t.SW_No IS NULL OR LTRIM(RTRIM(t.SW_No)) = N'')";
                    ps.Add(new SqlParameter("@scopedSite", scopedSite));
                }

                ct.ThrowIfCancellationRequested();
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, ps.ToArray());
                foreach (DataRow row in dt.Rows)
                {
                    string cat = row["Cat"]?.ToString() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(cat) && !result.Contains(cat))
                    {
                        result.Add(cat);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("WorkOrderRepository.GetDistinctCategoriesAsync", ex);
            }
            return result;
        }

        /// <summary>
        /// 服务台工单全景查询（支持厂区隔离、分类/状态、单号/#单号/资产/报修人/关键词转义检索）
        /// </summary>
        public async Task<DataTable> GetAllWorkOrdersAsync(
            string? category = null,
            bool? isResolved = null,
            string? keyword = null,
            int limit = 300,
            CancellationToken ct = default)
        {
            await EnsureSchemaAsync();
            string? scopedSite = CurrentUser.ScopedSite;
            string sql = @"
SELECT TOP (@limit)
    t.Ticket_ID AS 'TicketId',
    t.Repair_Date AS 'RepairDate',
    t.Issue_Category AS 'Category',
    ISNULL(t.SW_No, '') AS 'SwNo',
    ISNULL(t.Requester, '') AS 'Requester',
    ISNULL(t.Symptom, '') AS 'Symptom',
    CASE WHEN t.Is_Resolved = 1 THEN N'已闭环' ELSE N'待跟进' END AS 'StatusText',
    CAST(ISNULL(t.Is_Resolved, 0) AS BIT) AS 'IsResolved',
    ISNULL(t.Solution, '') AS 'Solution',
    ISNULL(t.Handler, '') AS 'Handler',
    ISNULL(t.Keywords, '') AS 'Keywords'
FROM dbo.IT_Troubleshooting_Logs t
LEFT JOIN dbo.Assets_Master a ON t.SW_No = a.SW_No AND (a.IsDeleted IS NULL OR a.IsDeleted = 0)
WHERE 1=1";

            var paramList = new List<SqlParameter>
            {
                new("@limit", limit)
            };

            if (!string.IsNullOrWhiteSpace(scopedSite))
            {
                sql += " AND (a.Site = @scopedSite OR t.SW_No IS NULL OR LTRIM(RTRIM(t.SW_No)) = N'')";
                paramList.Add(new SqlParameter("@scopedSite", scopedSite));
            }

            if (!string.IsNullOrEmpty(category) && category != "全部")
            {
                sql += " AND t.Issue_Category = @cat";
                paramList.Add(new SqlParameter("@cat", category));
            }

            if (isResolved.HasValue)
            {
                sql += isResolved.Value
                    ? " AND t.Is_Resolved = 1"
                    : " AND (t.Is_Resolved IS NULL OR t.Is_Resolved = 0)";
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                string trimmed = keyword.Trim();
                string idToken = trimmed.StartsWith("#") ? trimmed.Substring(1).Trim() : trimmed;
                string escaped = EscapeLike(trimmed);
                sql += @" AND (
                    CAST(t.Ticket_ID AS NVARCHAR(20)) = @idToken
                    OR t.SW_No LIKE @kw ESCAPE '\'
                    OR t.Requester LIKE @kw ESCAPE '\'
                    OR t.Symptom LIKE @kw ESCAPE '\'
                    OR t.Solution LIKE @kw ESCAPE '\'
                    OR t.Handler LIKE @kw ESCAPE '\'
                    OR t.Keywords LIKE @kw ESCAPE '\'
                )";
                paramList.Add(new SqlParameter("@idToken", idToken));
                paramList.Add(new SqlParameter("@kw", "%" + escaped + "%"));
            }

            sql += " ORDER BY t.Ticket_ID DESC";

            ct.ThrowIfCancellationRequested();
            return await SqlHelper.ExecuteTableAsync(sql, paramList.ToArray());
        }

        /// <summary>
        /// 办结工单或补充排障 SOP 对策（强 RBAC + 多厂区隔离 + 同事务写入资产履历 + 状态机闭环）
        /// </summary>
        public async Task<bool> ResolveWorkOrderAsync(int ticketId, string solution, string handler)
        {
            CurrentUser.EnsureCanEdit("办结工单");
            await EnsureSchemaAsync();

            string cleanSolution = string.IsNullOrWhiteSpace(solution) ? "问题已排查解决并闭环。" : solution.Trim();
            string cleanHandler = ResolveOperator(handler);
            string? scopedSite = CurrentUser.ScopedSite;

            string swNo = string.Empty;
            int rows = await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                const string fetchSql = @"
SELECT ISNULL(t.SW_No, '') AS SW_No, ISNULL(a.Site, '') AS Site, CAST(ISNULL(t.Is_Resolved, 0) AS BIT) AS Is_Resolved
FROM dbo.IT_Troubleshooting_Logs t WITH (UPDLOCK, HOLDLOCK)
LEFT JOIN dbo.Assets_Master a ON t.SW_No = a.SW_No AND (a.IsDeleted IS NULL OR a.IsDeleted = 0)
WHERE t.Ticket_ID = @id";
                bool wasResolved = false;
                using (var fetchCmd = new SqlCommand(fetchSql, conn, tx))
                {
                    fetchCmd.Parameters.AddWithValue("@id", ticketId);
                    using var reader = await fetchCmd.ExecuteReaderAsync();
                    if (!await reader.ReadAsync()) return 0;
                    swNo = reader["SW_No"]?.ToString()?.Trim() ?? string.Empty;
                    string site = reader["Site"]?.ToString()?.Trim() ?? string.Empty;
                    wasResolved = reader["Is_Resolved"] != DBNull.Value && Convert.ToBoolean(reader["Is_Resolved"]);

                    if (!string.IsNullOrWhiteSpace(scopedSite) && !string.IsNullOrWhiteSpace(site) &&
                        !string.Equals(site, scopedSite, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new UnauthorizedAccessException($"当前账号仅限操作厂区 [{scopedSite}] 的工单，禁止跨厂区办结。");
                    }
                }

                const string updateSql = @"
UPDATE dbo.IT_Troubleshooting_Logs
SET Is_Resolved = 1,
    Solution = @solution,
    Handler = @handler,
    Resolved_At = ISNULL(Resolved_At, GETDATE())
WHERE Ticket_ID = @id";

                int updated;
                using (var cmd = new SqlCommand(updateSql, conn, tx))
                {
                    cmd.Parameters.AddWithValue("@solution", cleanSolution);
                    cmd.Parameters.AddWithValue("@handler", cleanHandler);
                    cmd.Parameters.AddWithValue("@id", ticketId);
                    updated = await cmd.ExecuteNonQueryAsync();
                }

                if (updated > 0 && !string.IsNullOrWhiteSpace(swNo))
                {
                    string action = wasResolved ? "更新工单对策" : "工单办结";
                    string summary = Truncate(cleanSolution.Replace("\r", " ").Replace("\n", " "), 220);
                    var (logSql, logParams) = SqlHelper.BuildLogCommand(swNo, action, $"工单#{ticketId}：{summary}", cleanHandler);
                    using var logCmd = new SqlCommand(logSql, conn, tx);
                    if (logParams != null && logParams.Length > 0) logCmd.Parameters.AddRange(logParams);
                    await logCmd.ExecuteNonQueryAsync();
                }

                return updated;
            }, IsolationLevel.ReadCommitted);

            if (rows > 0)
            {
                try
                {
                    await AssetStatusAutomationEngine.Instance.Repository
                        .ResolveRecommendationsByTicketAsync(ticketId, resolved: true, cleanHandler);
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("工单回写状态建议异常", ex);
                }

                if (!string.IsNullOrWhiteSpace(swNo))
                {
                    try
                    {
                        await AssetStatusAutomationEngine.Instance.OnWorkOrderResolvedAsync(swNo, cleanHandler);
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Warn("联动状态机关闭维修中异常", ex);
                    }
                    CachedAssetService.InvalidateCache(swNo);
                }
            }

            return rows > 0;
        }

        /// <summary>
        /// 状态治理联动：为待审核的失联/异常设备批量生成【现场资产核验】ITSM 工单（原子事务 + RBAC + 厂区隔离）
        /// </summary>
        public async Task<int> CreateVerificationWorkOrdersAsync(List<StatusRecommendationItem> items, string operatorName)
        {
            CurrentUser.EnsureCanEdit("批量派发现场核查工单");
            if (items == null || items.Count == 0) return 0;
            await EnsureSchemaAsync();
            string cleanOp = ResolveOperator(operatorName);

            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                int count = 0;
                const string insertSql = @"
INSERT INTO dbo.IT_Troubleshooting_Logs
    (SW_No, Repair_Date, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords, Handler)
VALUES
    (@swNo, GETDATE(), @requester, N'现场资产核查', @symptom, 0, @solution, @keywords, @handler);
SELECT SCOPE_IDENTITY();";
                const string updateRecSql = @"
UPDATE dbo.Asset_Status_Recommendations
SET Review_Remark = N'已派发现场资产核查工单', Linked_Ticket_ID = @ticketId
WHERE Recommendation_Id = @id";

                foreach (var item in items)
                {
                    await EnsureAssetInScopedSiteAsync(conn, tx, item.SwNo, "派发现场核查工单");
                    string symptom = Truncate(
                        $"【现场核实】{item.TriggerType}：资产编号 {item.SwNo} ({item.DeviceType} {item.Brand} {item.Model})，所属部门：{item.Department}，领用人：{item.OwnerName}，已失联 {item.DaysInactive} 天。诊断建议：{item.Reason}",
                        500);
                    string solution = "待现场技术员核实：1) 若在车间/工位在用，请在台账标记为[生产网隔离]；2) 若工位落灰闲置，请收回办理交接退库；3) 若实物不存在，请核实盘亏。";
                    string keywords = Truncate($"失联核查,现场核实,{item.TriggerType},{item.Department}", 200);

                    int ticketId;
                    using (var cmd = new SqlCommand(insertSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@swNo", Truncate(item.SwNo, 50));
                        cmd.Parameters.AddWithValue("@requester", cleanOp);
                        cmd.Parameters.AddWithValue("@symptom", symptom);
                        cmd.Parameters.AddWithValue("@solution", solution);
                        cmd.Parameters.AddWithValue("@keywords", keywords);
                        cmd.Parameters.AddWithValue("@handler", "现场运维组");
                        object? ticketObj = await cmd.ExecuteScalarAsync();
                        ticketId = ticketObj == null || ticketObj == DBNull.Value ? 0 : Convert.ToInt32(ticketObj);
                    }

                    if (ticketId > 0)
                    {
                        count++;
                        using (var recCmd = new SqlCommand(updateRecSql, conn, tx))
                        {
                            recCmd.Parameters.AddWithValue("@id", item.RecommendationId);
                            recCmd.Parameters.AddWithValue("@ticketId", ticketId);
                            await recCmd.ExecuteNonQueryAsync();
                        }

                        var (logSql, logParams) = SqlHelper.BuildLogCommand(item.SwNo, "状态治理", $"已派发现场资产核查工单#{ticketId}至服务台：{symptom}", cleanOp);
                        using var logCmd = new SqlCommand(logSql, conn, tx);
                        if (logParams != null && logParams.Length > 0) logCmd.Parameters.AddRange(logParams);
                        await logCmd.ExecuteNonQueryAsync();
                    }
                }
                return count;
            }, IsolationLevel.ReadCommitted);
        }

        /// <summary>
        /// 状态治理联动：为「硬件私拆/减配漂移」建议生成高优先级【资产流失核查】ITSM 工单（原子事务 + RBAC + 厂区隔离）
        /// </summary>
        public async Task<int> CreateHighRiskDriftWorkOrdersAsync(List<StatusRecommendationItem> items, string operatorName)
        {
            CurrentUser.EnsureCanEdit("批量派发高危资产流失核查工单");
            if (items == null || items.Count == 0) return 0;
            await EnsureSchemaAsync();
            string cleanOp = ResolveOperator(operatorName);

            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                int count = 0;
                const string insertSql = @"
INSERT INTO dbo.IT_Troubleshooting_Logs
    (SW_No, Repair_Date, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords, Handler)
VALUES
    (@swNo, GETDATE(), @requester, N'资产流失核查', @symptom, 0, @solution, @keywords, @handler);
SELECT SCOPE_IDENTITY();";
                const string updateRecSql = @"
UPDATE dbo.Asset_Status_Recommendations
SET Review_Remark = N'已派发高危资产流失核查工单（状态冻结中）', Linked_Ticket_ID = @ticketId
WHERE Recommendation_Id = @id";

                foreach (var item in items)
                {
                    await EnsureAssetInScopedSiteAsync(conn, tx, item.SwNo, "派发高危核查工单");
                    string symptom = Truncate(
                        $"【高危-资产流失核查】{item.TriggerType}：资产编号 {item.SwNo} ({item.DeviceType} {item.Brand} {item.Model})，所属部门：{item.Department}，领用人：{item.OwnerName}。诊断：{item.Reason}",
                        500);
                    string solution = "高风险事件，优先处置：1) 立即现场核对实物与配置（内存/独显/硬盘序列号）；2) 确认是否未经授权私拆/调包；3) 如涉资产流失，保护现场并上报资产管理员与安全部门；4) 核查结果回填后由管理员决定是否解除状态冻结。";
                    string keywords = Truncate($"硬件漂移,资产流失,私拆核查,高危,{item.SwNo}", 200);

                    int ticketId;
                    using (var cmd = new SqlCommand(insertSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@swNo", Truncate(item.SwNo, 50));
                        cmd.Parameters.AddWithValue("@requester", cleanOp);
                        cmd.Parameters.AddWithValue("@symptom", symptom);
                        cmd.Parameters.AddWithValue("@solution", solution);
                        cmd.Parameters.AddWithValue("@keywords", keywords);
                        cmd.Parameters.AddWithValue("@handler", "资产管理员/安全组");
                        object? ticketObj = await cmd.ExecuteScalarAsync();
                        ticketId = ticketObj == null || ticketObj == DBNull.Value ? 0 : Convert.ToInt32(ticketObj);
                    }

                    if (ticketId > 0)
                    {
                        count++;
                        using (var recCmd = new SqlCommand(updateRecSql, conn, tx))
                        {
                            recCmd.Parameters.AddWithValue("@id", item.RecommendationId);
                            recCmd.Parameters.AddWithValue("@ticketId", ticketId);
                            await recCmd.ExecuteNonQueryAsync();
                        }

                        var (logSql, logParams) = SqlHelper.BuildLogCommand(item.SwNo, "状态治理", $"已派发高危资产流失核查工单#{ticketId}：{symptom}", cleanOp);
                        using var logCmd = new SqlCommand(logSql, conn, tx);
                        if (logParams != null && logParams.Length > 0) logCmd.Parameters.AddRange(logParams);
                        await logCmd.ExecuteNonQueryAsync();
                    }
                }
                return count;
            }, IsolationLevel.ReadCommitted);
        }
    }
}
