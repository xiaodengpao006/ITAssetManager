using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Threading.Tasks;

namespace ITAssetManager
{
    public class WorkOrderRepository
    {
        private static volatile bool _schemaEnsured;
        private static readonly System.Threading.SemaphoreSlim _schemaLock = new(1, 1);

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
        Handler        NVARCHAR(50)  NOT NULL
    );
    CREATE INDEX IX_Trouble_SWNo ON dbo.IT_Troubleshooting_Logs(SW_No);
    CREATE INDEX IX_Trouble_Keywords ON dbo.IT_Troubleshooting_Logs(Keywords);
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

        /// <summary>
        /// 登记维修工单（事务）：工单入库 + 资产日志写入在同一个事务内完成。
        /// 工单联动：登记【未解决】工单且资产处于 在用/闲置/备用/借出 时，自动置为「维修中」并写入日志；
        /// 报废/维修中资产不重复改动。任一步失败整体回滚，不会出现"工单已建但状态/日志缺失"。
        /// </summary>
        public async Task<bool> AddWorkOrderAsync(
            string swNo, string requester, string category,
            string symptom, bool isResolved, string solution,
            string keywords, string handler)
        {
            await EnsureSchemaAsync();
            string insertSql = @"
                INSERT INTO IT_Troubleshooting_Logs 
                (SW_No, Repair_Date, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords, Handler)
                VALUES 
                (@swNo, GETDATE(), @requester, @category, @symptom, @isResolved, @solution, @keywords, @handler)";

            SqlParameter[] insertParams = new SqlParameter[]
            {
                new SqlParameter("@swNo", string.IsNullOrEmpty(swNo) ? (object)DBNull.Value : swNo),
                new SqlParameter("@requester", requester),
                new SqlParameter("@category", category),
                new SqlParameter("@symptom", symptom),
                new SqlParameter("@isResolved", isResolved ? 1 : 0),
                new SqlParameter("@solution", solution),
                new SqlParameter("@keywords", keywords),
                new SqlParameter("@handler", handler)
            };

            string updateStatusSql = @"
                UPDATE Assets_Master 
                SET STATUS = @inRepair, UpdatedAt = GETDATE()
                WHERE SW_No = @swNo 
                  AND (IsDeleted IS NULL OR IsDeleted = 0)
                  AND STATUS IN (@inUse, @inStock, @spare, @borrowed)";

            SqlParameter[] updateStatusParams = new SqlParameter[]
            {
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@inRepair", AssetStatus.InRepair),
                new SqlParameter("@inUse", AssetStatus.InUse),
                new SqlParameter("@inStock", AssetStatus.InStock),
                new SqlParameter("@spare", AssetStatus.Spare),
                new SqlParameter("@borrowed", AssetStatus.Borrowed)
            };

            try
            {
                int total = await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
                {
                    int count = 0;

                    using (SqlCommand cmd = new SqlCommand(insertSql, conn, tx))
                    {
                        cmd.Parameters.AddRange(insertParams);
                        count += await cmd.ExecuteNonQueryAsync();
                    }

                    // 工单联动：未解决工单 → 在用/闲置/备用/借出 资产自动置「维修中」（报废/维修中不重复改动）
                    int statusChanged = 0;
                    if (!isResolved && !string.IsNullOrEmpty(swNo))
                    {
                        using (SqlCommand cmd = new SqlCommand(updateStatusSql, conn, tx))
                        {
                            cmd.Parameters.AddRange(updateStatusParams);
                            statusChanged = await cmd.ExecuteNonQueryAsync();
                        }
                    }

                    // 资产日志与工单同事务（状态自动变更时在日志中注明）
                    if (!string.IsNullOrEmpty(swNo))
                    {
                        string logText = $"报修人:[{requester}]，现象:[{symptom}]，解决状态:[{(isResolved ? "已解决" : "待跟进")}]"
                            + (statusChanged > 0 ? "，资产状态已自动置为维修中" : "");
                        var (logSql, logParams) = SqlHelper.BuildLogCommand(swNo, "设备维修", logText, handler);
                        using (SqlCommand logCmd = new SqlCommand(logSql, conn, tx))
                        {
                            if (logParams != null && logParams.Length > 0)
                            {
                                logCmd.Parameters.AddRange(logParams);
                            }
                            count += await logCmd.ExecuteNonQueryAsync();
                        }
                    }

                    return count;
                }, IsolationLevel.ReadCommitted);

                return total > 0;
            }
            catch (Exception ex)
            {
                // 事务整体回滚，工单不落库；日志仅输出到控制台，不向上抛原始 SQL 给用户
                Console.WriteLine("维修工单登记失败（事务已回滚）：" + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 某资产的维修工单历史（按时间倒序，列名带中文别名，供详情页 DataGrid 直接绑定）。
        /// </summary>
        public async Task<DataTable> GetWorkOrdersAsync(string swNo, int limit = 50)
        {
            await EnsureSchemaAsync();
            string sql = @"
                SELECT TOP (@limit)
                    Repair_Date AS '报修时间',
                    Requester AS '报修人',
                    Issue_Category AS '问题分类',
                    Symptom AS '故障现象',
                    CASE WHEN Is_Resolved = 1 THEN N'已解决' ELSE N'待跟进' END AS '解决状态',
                    Solution AS '解决方案',
                    Handler AS '处理人'
                FROM IT_Troubleshooting_Logs
                WHERE SW_No = @swNo
                ORDER BY Repair_Date DESC";

            return await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@limit", limit));
        }

        /// <summary>
        /// 服务台工单全景大厅查询（支持按分类、状态、关键词检索）
        /// </summary>
        public async Task<DataTable> GetAllWorkOrdersAsync(string? category = null, bool? isResolved = null, string? keyword = null, int limit = 300)
        {
            await EnsureSchemaAsync();
            string sql = @"
                SELECT TOP (@limit)
                    Ticket_ID AS 'TicketId',
                    Repair_Date AS 'RepairDate',
                    Issue_Category AS 'Category',
                    ISNULL(SW_No, '') AS 'SwNo',
                    ISNULL(Requester, '') AS 'Requester',
                    ISNULL(Symptom, '') AS 'Symptom',
                    CASE WHEN Is_Resolved = 1 THEN N'已解决' ELSE N'待跟进' END AS 'StatusText',
                    Is_Resolved AS 'IsResolved',
                    ISNULL(Solution, '') AS 'Solution',
                    ISNULL(Handler, '') AS 'Handler'
                FROM IT_Troubleshooting_Logs WITH (NOLOCK)
                WHERE 1=1";

            var paramList = new System.Collections.Generic.List<SqlParameter>
            {
                new SqlParameter("@limit", limit)
            };

            if (!string.IsNullOrEmpty(category) && category != "全部")
            {
                sql += " AND Issue_Category = @cat";
                paramList.Add(new SqlParameter("@cat", category));
            }

            if (isResolved.HasValue)
            {
                sql += " AND Is_Resolved = @res";
                paramList.Add(new SqlParameter("@res", isResolved.Value ? 1 : 0));
            }

            if (!string.IsNullOrEmpty(keyword))
            {
                sql += " AND (SW_No LIKE @kw OR Requester LIKE @kw OR Symptom LIKE @kw OR Solution LIKE @kw OR Handler LIKE @kw)";
                paramList.Add(new SqlParameter("@kw", "%" + keyword + "%"));
            }

            sql += " ORDER BY Ticket_ID DESC";

            return await SqlHelper.ExecuteTableAsync(sql, paramList.ToArray());
        }

        /// <summary>
        /// 办结工单或补充排障 SOP 对策，并联动状态机闭环（自动解除维修中）
        /// </summary>
        public async Task<bool> ResolveWorkOrderAsync(int ticketId, string solution, string handler)
        {
            await EnsureSchemaAsync();
            string querySwSql = "SELECT ISNULL(SW_No, '') FROM IT_Troubleshooting_Logs WHERE Ticket_ID = @id";
            object? swObj = await SqlHelper.ExecuteScalarAsync(querySwSql, new SqlParameter("@id", ticketId));
            string swNo = swObj?.ToString() ?? string.Empty;

            string sql = @"
                UPDATE IT_Troubleshooting_Logs
                SET Is_Resolved = 1,
                    Solution = @solution,
                    Handler = @handler
                WHERE Ticket_ID = @id";

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@solution", string.IsNullOrWhiteSpace(solution) ? "问题已排查解决并闭环。" : solution),
                new SqlParameter("@handler", handler),
                new SqlParameter("@id", ticketId));

            if (rows > 0)
            {
                try
                {
                    // 现场核查工单办结 → 自动决断关联的状态治理建议（证据链闭环）
                    await AssetStatusAutomationEngine.Instance.Repository
                        .ResolveRecommendationsByTicketAsync(ticketId, resolved: true, handler);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("工单回写状态建议异常: " + ex.Message);
                }

                if (!string.IsNullOrWhiteSpace(swNo))
                {
                    try
                    {
                        await AssetStatusAutomationEngine.Instance.OnWorkOrderResolvedAsync(swNo, handler);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("联动状态机关闭维修中异常: " + ex.Message);
                    }
                }
            }

            return rows > 0;
        }

        /// <summary>
        /// 状态治理联动：为待审核的失联/异常设备生成真实的【现场资产核验】ITSM 工单
        /// </summary>
        public async Task<int> CreateVerificationWorkOrdersAsync(List<StatusRecommendationItem> items, string operatorName)
        {
            if (items == null || items.Count == 0) return 0;
            await EnsureSchemaAsync();
            int count = 0;

            foreach (var item in items)
            {
                string symptom = $"【现场核实】{item.TriggerType}：资产编号 {item.SwNo} ({item.DeviceType} {item.Brand} {item.Model})，所属部门：{item.Department}，领用人：{item.OwnerName}，已失联 {item.DaysInactive} 天。诊断建议：{item.Reason}";
                string solution = "待现场技术员核实：1) 若在车间/工位在用，请在台账标记为[生产网隔离]；2) 若工位落灰闲置，请收回办理交接退库；3) 若实物不存在，请核实盘亏。";
                string keywords = $"失联核查,现场核实,{item.TriggerType},{item.Department}";

                string insertSql = @"
                    INSERT INTO IT_Troubleshooting_Logs 
                    (SW_No, Repair_Date, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords, Handler)
                    VALUES 
                    (@swNo, GETDATE(), @requester, N'现场资产核查', @symptom, 0, @solution, @keywords, @handler);
                    SELECT SCOPE_IDENTITY();";

                SqlParameter[] ps = new SqlParameter[]
                {
                    new SqlParameter("@swNo", item.SwNo),
                    new SqlParameter("@requester", operatorName),
                    new SqlParameter("@symptom", symptom),
                    new SqlParameter("@solution", solution),
                    new SqlParameter("@keywords", keywords),
                    new SqlParameter("@handler", "现场运维组")
                };

                object? ticketObj = await SqlHelper.ExecuteScalarAsync(insertSql, ps);
                int ticketId = ticketObj == null || ticketObj == DBNull.Value ? 0 : Convert.ToInt32(ticketObj);
                if (ticketId > 0)
                {
                    count++;
                    // 回写建议表：已派单 + 关联工单 ID（供工单办结时自动决断）
                    string updateRecSql = @"
UPDATE dbo.Asset_Status_Recommendations
SET Review_Remark = N'已派发现场资产核查工单', Linked_Ticket_ID = @ticketId
WHERE Recommendation_Id = @id";
                    await SqlHelper.ExecuteNonQueryAsync(updateRecSql,
                        new SqlParameter("@id", item.RecommendationId),
                        new SqlParameter("@ticketId", ticketId));

                    // 写入资产履历
                    await SqlHelper.WriteLogAsync(item.SwNo, "状态治理", $"已派发现场资产核查工单#{ticketId}至服务台：{symptom}", operatorName);
                }
            }
            return count;
        }

        /// <summary>
        /// 状态治理联动：为「硬件私拆/减配漂移」建议生成高优先级【资产流失核查】ITSM 工单。
        /// 与现场核验工单的区别：分类为资产流失核查、Handler 指派安全/资产管理员，并标注高风险，
        /// 确保硬件被盗/配件私拆类事件得到优先处置且全程留痕。
        /// </summary>
        public async Task<int> CreateHighRiskDriftWorkOrdersAsync(List<StatusRecommendationItem> items, string operatorName)
        {
            if (items == null || items.Count == 0) return 0;
            await EnsureSchemaAsync();
            int count = 0;

            foreach (var item in items)
            {
                string symptom = $"【高危-资产流失核查】{item.TriggerType}：资产编号 {item.SwNo} ({item.DeviceType} {item.Brand} {item.Model})，" +
                                 $"所属部门：{item.Department}，领用人：{item.OwnerName}。诊断：{item.Reason}";
                string solution = "高风险事件，优先处置：1) 立即现场核对实物与配置（内存/独显/硬盘序列号）；2) 确认是否未经授权私拆/调包；" +
                                  "3) 如涉资产流失，保护现场并上报资产管理员与安全部门；4) 核查结果回填后由管理员决定是否解除状态冻结。";
                string keywords = $"硬件漂移,资产流失,私拆核查,高危,{item.SwNo}";

                string insertSql = @"
                    INSERT INTO IT_Troubleshooting_Logs
                    (SW_No, Repair_Date, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords, Handler)
                    VALUES
                    (@swNo, GETDATE(), @requester, N'资产流失核查', @symptom, 0, @solution, @keywords, @handler);
                    SELECT SCOPE_IDENTITY();";

                SqlParameter[] ps = new SqlParameter[]
                {
                    new SqlParameter("@swNo", item.SwNo),
                    new SqlParameter("@requester", operatorName),
                    new SqlParameter("@symptom", symptom),
                    new SqlParameter("@solution", solution),
                    new SqlParameter("@keywords", keywords),
                    new SqlParameter("@handler", "资产管理员/安全组")
                };

                object? ticketObj = await SqlHelper.ExecuteScalarAsync(insertSql, ps);
                int ticketId = ticketObj == null || ticketObj == DBNull.Value ? 0 : Convert.ToInt32(ticketObj);
                if (ticketId > 0)
                {
                    count++;
                    string updateRecSql = @"
UPDATE dbo.Asset_Status_Recommendations
SET Review_Remark = N'已派发高危资产流失核查工单（状态冻结中）', Linked_Ticket_ID = @ticketId
WHERE Recommendation_Id = @id";
                    await SqlHelper.ExecuteNonQueryAsync(updateRecSql,
                        new SqlParameter("@id", item.RecommendationId),
                        new SqlParameter("@ticketId", ticketId));
                    await SqlHelper.WriteLogAsync(item.SwNo, "状态治理",
                        $"已派发高危资产流失核查工单#{ticketId}：{symptom}", operatorName);
                }
            }
            return count;
        }
    }
}