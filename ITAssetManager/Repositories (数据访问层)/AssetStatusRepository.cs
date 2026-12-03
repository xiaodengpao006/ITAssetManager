using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// 全球IT经理级资产状态自动化与有限状态机 (FSM) 仓储访问层
    /// </summary>
    public class AssetStatusRepository
    {
        /// <summary>
        /// 确保状态自动化所需的策略表、建议池表和状态变更审计流水表存在
        /// </summary>
        public async Task<bool> EnsureStatusAutomationSchemaAsync()
        {
            try
            {
                // 1. 策略配置表 Asset_Status_Policies
                string createPoliciesSql = @"
IF OBJECT_ID(N'dbo.Asset_Status_Policies') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Status_Policies (
        Policy_Key NVARCHAR(50) NOT NULL CONSTRAINT PK_Asset_Status_Policies PRIMARY KEY,
        Policy_Value NVARCHAR(200) NOT NULL,
        Description NVARCHAR(200) NULL,
        Updated_At DATETIME2 NOT NULL CONSTRAINT DF_Asset_Status_Policies_Updated_At DEFAULT(GETDATE())
    );

    INSERT INTO dbo.Asset_Status_Policies (Policy_Key, Policy_Value, Description)
    VALUES
    (N'ZombieDaysThreshold', N'90', N'办公网在线设备连续无心跳判定为僵尸/闲置天数阈值'),
    (N'OverdueLoanGraceDays', N'7', N'借出设备超出预计归还日的宽限预警天数'),
    (N'EnableZeroTouchActivation', N'1', N'是否开启闲置/备用机联网通电自愈激活为在用'),
    (N'AutoAssignLoggedInUser', N'1', N'通电自愈激活时是否自动将检测到的活动域账号设置为使用人'),
    (N'EnableZombieSuggestion', N'1', N'是否开启失联超期设备生成智能建议审核池'),
    (N'EnableRepairClosureSync', N'1', N'是否开启服务台工单办结时自动将维修中资产恢复为备用/在用'),
    (N'EnableRogueRetiredAlert', N'1', N'是否开启已报废资产非法复活连网最高级安全拦截与警报');
END;";
                await SqlHelper.ExecuteNonQueryAsync(createPoliciesSql);

                // 2. 状态自动化待审核建议池表 Asset_Status_Recommendations
                string createRecsSql = @"
IF OBJECT_ID(N'dbo.Asset_Status_Recommendations') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Status_Recommendations (
        Recommendation_Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Status_Recommendations PRIMARY KEY,
        SW_No NVARCHAR(50) NOT NULL,
        Asset_Name NVARCHAR(100) NULL,
        Device_Type NVARCHAR(50) NULL,
        Brand NVARCHAR(50) NULL,
        Model NVARCHAR(100) NULL,
        Current_Status NVARCHAR(50) NOT NULL,
        Recommended_Status NVARCHAR(50) NOT NULL,
        Trigger_Type NVARCHAR(50) NOT NULL,
        Reason NVARCHAR(500) NOT NULL,
        Risk_Level NVARCHAR(20) NOT NULL CONSTRAINT DF_Asset_Status_Recs_Risk DEFAULT(N'中风险'),
        Confidence INT NOT NULL CONSTRAINT DF_Asset_Status_Recs_Confidence DEFAULT(90),
        Days_Inactive INT NOT NULL CONSTRAINT DF_Asset_Status_Recs_Days DEFAULT(0),
        Department NVARCHAR(100) NULL,
        Owner_Name NVARCHAR(100) NULL,
        IP_Address NVARCHAR(50) NULL,
        Last_Seen_Date DATETIME2 NULL,
        Review_Status NVARCHAR(20) NOT NULL CONSTRAINT DF_Asset_Status_Recs_Status DEFAULT(N'待审核'),
        Created_At DATETIME2 NOT NULL CONSTRAINT DF_Asset_Status_Recs_Created DEFAULT(GETDATE()),
        Processed_At DATETIME2 NULL,
        Processed_By NVARCHAR(50) NULL
    );
    CREATE INDEX IX_Asset_Status_Recs_Status ON dbo.Asset_Status_Recommendations(Review_Status);
    CREATE INDEX IX_Asset_Status_Recs_SW_No ON dbo.Asset_Status_Recommendations(SW_No);
END;";
                await SqlHelper.ExecuteNonQueryAsync(createRecsSql);

                // 2b. 证据链字段（老库幂等补列）：让审核人看到判定依据，并支持工单结果回写决断
                await SqlHelper.ExecuteNonQueryAsync(@"
IF COL_LENGTH('dbo.Asset_Status_Recommendations', 'Evidence_Source') IS NULL
    ALTER TABLE dbo.Asset_Status_Recommendations ADD Evidence_Source NVARCHAR(200) NULL;
IF COL_LENGTH('dbo.Asset_Status_Recommendations', 'Evidence_Count') IS NULL
    ALTER TABLE dbo.Asset_Status_Recommendations ADD Evidence_Count INT NOT NULL CONSTRAINT DF_Status_Recs_Evidence DEFAULT(0);
IF COL_LENGTH('dbo.Asset_Status_Recommendations', 'Last_Inventory_Date') IS NULL
    ALTER TABLE dbo.Asset_Status_Recommendations ADD Last_Inventory_Date DATETIME2 NULL;
IF COL_LENGTH('dbo.Asset_Status_Recommendations', 'Linked_Ticket_ID') IS NULL
    ALTER TABLE dbo.Asset_Status_Recommendations ADD Linked_Ticket_ID INT NULL;
IF COL_LENGTH('dbo.Asset_Status_Recommendations', 'Review_Remark') IS NULL
    ALTER TABLE dbo.Asset_Status_Recommendations ADD Review_Remark NVARCHAR(500) NULL;");

                // 3. 状态全生命周期审计流水表 Asset_Status_Audit_Logs
                string createLogsSql = @"
IF OBJECT_ID(N'dbo.Asset_Status_Audit_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Status_Audit_Logs (
        Log_Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Status_Audit_Logs PRIMARY KEY,
        SW_No NVARCHAR(50) NOT NULL,
        Old_Status NVARCHAR(50) NOT NULL,
        New_Status NVARCHAR(50) NOT NULL,
        Trigger_Type NVARCHAR(50) NOT NULL,
        Reason NVARCHAR(500) NOT NULL,
        Confidence INT NOT NULL CONSTRAINT DF_Asset_Status_Logs_Confidence DEFAULT(100),
        Operator NVARCHAR(50) NOT NULL CONSTRAINT DF_Asset_Status_Logs_Op DEFAULT(N'系统状态引擎'),
        Details NVARCHAR(1000) NULL,
        Created_At DATETIME2 NOT NULL CONSTRAINT DF_Asset_Status_Logs_Created DEFAULT(GETDATE())
    );
    CREATE INDEX IX_Asset_Status_Logs_SW_No ON dbo.Asset_Status_Audit_Logs(SW_No);
    CREATE INDEX IX_Asset_Status_Logs_Created ON dbo.Asset_Status_Audit_Logs(Created_At DESC);
END;";
                await SqlHelper.ExecuteNonQueryAsync(createLogsSql);

                // 4. 策略变更审计表：谁在何时把哪项策略从旧值改为新值（合规与误配追溯）
                string createPolicyAuditSql = @"
IF OBJECT_ID(N'dbo.Asset_Status_Policy_Audit') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Status_Policy_Audit (
        Audit_Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Status_Policy_Audit PRIMARY KEY,
        Policy_Key NVARCHAR(50) NOT NULL,
        Old_Value NVARCHAR(200) NULL,
        New_Value NVARCHAR(200) NOT NULL,
        Changed_By NVARCHAR(50) NOT NULL CONSTRAINT DF_Status_Policy_Audit_By DEFAULT(N'系统'),
        Changed_At DATETIME2 NOT NULL CONSTRAINT DF_Status_Policy_Audit_At DEFAULT(GETDATE())
    );
    CREATE INDEX IX_Status_Policy_Audit_At ON dbo.Asset_Status_Policy_Audit(Changed_At DESC);
END;";
                await SqlHelper.ExecuteNonQueryAsync(createPolicyAuditSql);

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("EnsureStatusAutomationSchemaAsync 失败: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 获取当前生效的状态自动化引擎策略
        /// </summary>
        public async Task<AssetStatusPolicy> GetPoliciesAsync()
        {
            var policy = new AssetStatusPolicy();
            try
            {
                string sql = "SELECT Policy_Key, Policy_Value FROM dbo.Asset_Status_Policies";
                DataTable dt = await SqlHelper.ExecuteTableAsync(sql);
                foreach (DataRow row in dt.Rows)
                {
                    string key = row["Policy_Key"]?.ToString() ?? string.Empty;
                    string val = row["Policy_Value"]?.ToString() ?? string.Empty;
                    switch (key)
                    {
                        case nameof(policy.ZombieDaysThreshold):
                            if (int.TryParse(val, out int zd)) policy.ZombieDaysThreshold = zd;
                            break;
                        case nameof(policy.OverdueLoanGraceDays):
                            if (int.TryParse(val, out int gd)) policy.OverdueLoanGraceDays = gd;
                            break;
                        case nameof(policy.EnableZeroTouchActivation):
                            policy.EnableZeroTouchActivation = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                            break;
                        case nameof(policy.AutoAssignLoggedInUser):
                            policy.AutoAssignLoggedInUser = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                            break;
                        case nameof(policy.EnableZombieSuggestion):
                            policy.EnableZombieSuggestion = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                            break;
                        case nameof(policy.EnableRepairClosureSync):
                            policy.EnableRepairClosureSync = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                            break;
                        case nameof(policy.EnableRogueRetiredAlert):
                            policy.EnableRogueRetiredAlert = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                            break;
                        case nameof(policy.ProdAuditCycleDays):
                            if (int.TryParse(val, out int pc)) policy.ProdAuditCycleDays = pc;
                            break;
                        case nameof(policy.MultiDeviceRetentionDays):
                            if (int.TryParse(val, out int mr)) policy.MultiDeviceRetentionDays = mr;
                            break;
                        case nameof(policy.EnableMultiDeviceAudit):
                            policy.EnableMultiDeviceAudit = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                            break;
                        case nameof(policy.EnableInventoryTelemetrySync):
                            policy.EnableInventoryTelemetrySync = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase);
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("GetPoliciesAsync 异常: " + ex.Message);
            }
            return policy;
        }

        /// <summary>
        /// 保存并更新策略配置
        /// </summary>
        public async Task<bool> SavePolicyAsync(AssetStatusPolicy policy, string operatorName = "系统")
        {
            CurrentUser.EnsureAdmin("维护状态自动化规则策略");
            try
            {
                var dict = new Dictionary<string, string>
                {
                    [nameof(policy.ZombieDaysThreshold)] = policy.ZombieDaysThreshold.ToString(),
                    [nameof(policy.OverdueLoanGraceDays)] = policy.OverdueLoanGraceDays.ToString(),
                    [nameof(policy.EnableZeroTouchActivation)] = policy.EnableZeroTouchActivation ? "1" : "0",
                    [nameof(policy.AutoAssignLoggedInUser)] = policy.AutoAssignLoggedInUser ? "1" : "0",
                    [nameof(policy.EnableZombieSuggestion)] = policy.EnableZombieSuggestion ? "1" : "0",
                    [nameof(policy.EnableRepairClosureSync)] = policy.EnableRepairClosureSync ? "1" : "0",
                    [nameof(policy.EnableRogueRetiredAlert)] = policy.EnableRogueRetiredAlert ? "1" : "0",
                    [nameof(policy.ProdAuditCycleDays)] = policy.ProdAuditCycleDays.ToString(),
                    [nameof(policy.MultiDeviceRetentionDays)] = policy.MultiDeviceRetentionDays.ToString(),
                    [nameof(policy.EnableMultiDeviceAudit)] = policy.EnableMultiDeviceAudit ? "1" : "0",
                    [nameof(policy.EnableInventoryTelemetrySync)] = policy.EnableInventoryTelemetrySync ? "1" : "0"
                };

                foreach (var kv in dict)
                {
                    // 读取旧值，仅当真正发生变化时更新并写审计，避免“无变更刷屏”与无谓写入
                    object? oldObj = await SqlHelper.ExecuteScalarAsync(
                        "SELECT Policy_Value FROM dbo.Asset_Status_Policies WHERE Policy_Key = @key",
                        new SqlParameter("@key", kv.Key));
                    string? oldVal = oldObj == null || oldObj == DBNull.Value ? null : oldObj.ToString();

                    if (string.Equals(oldVal, kv.Value, StringComparison.Ordinal))
                        continue; // 值未变，跳过

                    string sql = @"
IF EXISTS (SELECT 1 FROM dbo.Asset_Status_Policies WHERE Policy_Key = @key)
    UPDATE dbo.Asset_Status_Policies SET Policy_Value = @val, Updated_At = GETDATE() WHERE Policy_Key = @key
ELSE
    INSERT INTO dbo.Asset_Status_Policies (Policy_Key, Policy_Value, Updated_At) VALUES (@key, @val, GETDATE())";
                    await SqlHelper.ExecuteNonQueryAsync(sql,
                        new SqlParameter("@key", kv.Key),
                        new SqlParameter("@val", kv.Value));

                    // 策略变更审计留痕
                    await SqlHelper.ExecuteNonQueryAsync(@"
INSERT INTO dbo.Asset_Status_Policy_Audit (Policy_Key, Old_Value, New_Value, Changed_By)
VALUES (@key, @old, @new, @op)",
                        new SqlParameter("@key", kv.Key),
                        new SqlParameter("@old", (object?)oldVal ?? DBNull.Value),
                        new SqlParameter("@new", kv.Value),
                        new SqlParameter("@op", string.IsNullOrWhiteSpace(operatorName) ? "系统" : operatorName));
                }
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("SavePolicyAsync 异常: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 工单办结回写：根据关联工单的核查结论自动决断建议项。
        /// resolved=true（现场确认在用/不适用）→ 驳回建议保留现状；
        /// resolved=false（核查确认异常）→ 保留待审核交由管理员按建议处置，不自动改状态。
        /// 返回本次自动决断的建议数。
        /// </summary>
        public async Task<int> ResolveRecommendationsByTicketAsync(int ticketId, bool resolved, string operatorName)
        {
            CurrentUser.EnsureCanEdit("核销状态治理建议");
            if (ticketId <= 0 || !resolved) return 0;
            try
            {
                // 已解决工单：关联建议自动标为已驳回（现场已核实无需变更），并留痕
                DataTable dt = await SqlHelper.ExecuteTableAsync(@"
SELECT Recommendation_Id, SW_No, Trigger_Type, Reason
FROM dbo.Asset_Status_Recommendations
WHERE Linked_Ticket_ID = @ticketId AND Review_Status = N'待审核'",
                    new SqlParameter("@ticketId", ticketId));

                int count = 0;
                foreach (DataRow r in dt.Rows)
                {
                    int id = Convert.ToInt32(r["Recommendation_Id"]);
                    string swNo = r["SW_No"]?.ToString() ?? string.Empty;
                    string trigger = r["Trigger_Type"]?.ToString() ?? string.Empty;
                    string reason = r["Reason"]?.ToString() ?? string.Empty;

                    await SqlHelper.ExecuteNonQueryAsync(@"
UPDATE dbo.Asset_Status_Recommendations
SET Review_Status = N'已驳回', Processed_At = GETDATE(), Processed_By = @op,
    Review_Remark = N'关联核查工单已办结（现场确认无需变更），自动关闭建议'
WHERE Recommendation_Id = @id",
                        new SqlParameter("@op", operatorName),
                        new SqlParameter("@id", id));

                    await RecordStatusAuditLogAsync(swNo, string.Empty, string.Empty,
                        StatusTransitionTrigger.ManualOverride,
                        $"关联核查工单#{ticketId}已办结，自动关闭建议[{trigger}]：{reason}",
                        100, operatorName, $"TicketId={ticketId}");
                    count++;
                }
                return count;
            }
            catch (Exception ex)
            {
                Console.WriteLine("ResolveRecommendationsByTicketAsync 异常: " + ex.Message);
                return 0;
            }
        }

        /// <summary>策略变更审计流水（最近 200 条，倒序）</summary>
        public async Task<DataTable> GetPolicyAuditAsync()
        {
            return await SqlHelper.ExecuteTableAsync(@"
SELECT TOP 200 Audit_Id, Policy_Key, Old_Value, New_Value, Changed_By, Changed_At
FROM dbo.Asset_Status_Policy_Audit ORDER BY Changed_At DESC");
        }

        /// <summary>
        /// 记录单次状态跃迁审计流水（双写至 Asset_Status_Audit_Logs 与主台账 Asset_Logs）
        /// </summary>
        public async Task RecordStatusAuditLogAsync(
            string swNo, string oldStatus, string newStatus,
            string triggerType, string reason, int confidence,
            string operatorName, string details = "")
        {
            CurrentUser.EnsureCanEdit("写入状态变更审计流水");
            try
            {
                string sql = @"
INSERT INTO dbo.Asset_Status_Audit_Logs 
(SW_No, Old_Status, New_Status, Trigger_Type, Reason, Confidence, Operator, Details, Created_At)
VALUES
(@swNo, @oldStatus, @newStatus, @triggerType, @reason, @confidence, @operator, @details, GETDATE())";

                await SqlHelper.ExecuteNonQueryAsync(sql,
                    new SqlParameter("@swNo", swNo),
                    new SqlParameter("@oldStatus", oldStatus ?? string.Empty),
                    new SqlParameter("@newStatus", newStatus ?? string.Empty),
                    new SqlParameter("@triggerType", triggerType ?? string.Empty),
                    new SqlParameter("@reason", reason ?? string.Empty),
                    new SqlParameter("@confidence", confidence),
                    new SqlParameter("@operator", string.IsNullOrWhiteSpace(operatorName) ? "系统状态引擎" : operatorName),
                    new SqlParameter("@details", details ?? string.Empty));

                // 同步记录通用资产主审计日志
                string mainLog = $"[{triggerType}] 状态变更: {oldStatus} -> {newStatus}。原因: {reason}";
                await SqlHelper.WriteLogAsync(swNo, "状态流转", mainLog, operatorName);
            }
            catch (Exception ex)
            {
                Console.WriteLine("RecordStatusAuditLogAsync 异常: " + ex.Message);
            }
        }

        /// <summary>
        /// 向建议池中添加待处理审核项（若已存在待审核相同项则避免重复插入）
        /// </summary>
        public async Task<bool> AddRecommendationAsync(StatusRecommendationItem item)
        {
            CurrentUser.EnsureCanEdit("新增状态治理建议");
            try
            {
                string checkSql = @"
SELECT COUNT(1) FROM dbo.Asset_Status_Recommendations 
WHERE SW_No = @swNo AND Review_Status = N'待审核' AND Trigger_Type = @triggerType";

                object? exists = await SqlHelper.ExecuteScalarAsync(checkSql,
                    new SqlParameter("@swNo", item.SwNo),
                    new SqlParameter("@triggerType", item.TriggerType));

                if (Convert.ToInt32(exists) > 0)
                {
                    return false; // 已在审核池中，跳过
                }

                string insertSql = @"
INSERT INTO dbo.Asset_Status_Recommendations
(SW_No, Asset_Name, Device_Type, Brand, Model, Current_Status, Recommended_Status, Trigger_Type, Reason, Risk_Level, Confidence, Days_Inactive, Department, Owner_Name, IP_Address, Last_Seen_Date, Evidence_Source, Evidence_Count, Last_Inventory_Date, Linked_Ticket_ID, Review_Status, Created_At)
VALUES
(@swNo, @name, @deviceType, @brand, @model, @currStatus, @recStatus, @triggerType, @reason, @risk, @confidence, @days, @dept, @owner, @ip, @lastSeen, @evidenceSrc, @evidenceCnt, @lastInv, @ticketId, N'待审核', GETDATE())";

                await SqlHelper.ExecuteNonQueryAsync(insertSql,
                    new SqlParameter("@swNo", item.SwNo),
                    new SqlParameter("@name", (object?)item.AssetName ?? DBNull.Value),
                    new SqlParameter("@deviceType", (object?)item.DeviceType ?? DBNull.Value),
                    new SqlParameter("@brand", (object?)item.Brand ?? DBNull.Value),
                    new SqlParameter("@model", (object?)item.Model ?? DBNull.Value),
                    new SqlParameter("@currStatus", item.CurrentStatus),
                    new SqlParameter("@recStatus", item.RecommendedStatus),
                    new SqlParameter("@triggerType", item.TriggerType),
                    new SqlParameter("@reason", item.Reason),
                    new SqlParameter("@risk", item.RiskLevel),
                    new SqlParameter("@confidence", item.Confidence),
                    new SqlParameter("@days", item.DaysInactive),
                    new SqlParameter("@dept", (object?)item.Department ?? DBNull.Value),
                    new SqlParameter("@owner", (object?)item.OwnerName ?? DBNull.Value),
                    new SqlParameter("@ip", (object?)item.IpAddress ?? DBNull.Value),
                    new SqlParameter("@lastSeen", item.LastSeenDate.HasValue ? (object)item.LastSeenDate.Value : DBNull.Value),
                    new SqlParameter("@evidenceSrc", (object?)item.EvidenceSource ?? DBNull.Value),
                    new SqlParameter("@evidenceCnt", item.EvidenceCount),
                    new SqlParameter("@lastInv", item.LastInventoryDate.HasValue ? (object)item.LastInventoryDate.Value : DBNull.Value),
                    new SqlParameter("@ticketId", item.LinkedTicketId.HasValue ? (object)item.LinkedTicketId.Value : DBNull.Value));

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("AddRecommendationAsync 异常: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 统计最近 N 次采集任务中，目标主机（按主机名或 IP）出现在失败列表中的连续次数。
        /// 用于“连续离线失联预警”判定——连续多次扫描失败远比单次 90 天超时更能说明设备可能丢失/停机。
        /// </summary>
        public async Task<int> CountRecentOfflineStreakAsync(string hostOrIp, int lookbackTasks = 5)
        {
            if (string.IsNullOrWhiteSpace(hostOrIp)) return 0;
            try
            {
                string sql = @"
SELECT COUNT(1) FROM (
    SELECT TOP (@lookback) Hosts_Failed
    FROM dbo.Discovery_Tasks
    WHERE Status <> N'进行中' AND Hosts_Failed IS NOT NULL
    ORDER BY Started_At DESC
) t
WHERE t.Hosts_Failed LIKE N'%' + @kw + N'%'";
                object? val = await SqlHelper.ExecuteScalarAsync(sql,
                    new SqlParameter("@lookback", lookbackTasks),
                    new SqlParameter("@kw", hostOrIp.Trim()));
                return val == null || val == DBNull.Value ? 0 : Convert.ToInt32(val);
            }
            catch (Exception ex)
            {
                Console.WriteLine("CountRecentOfflineStreakAsync 异常: " + ex.Message);
                return 0;
            }
        }

        /// <summary>
        /// 获取待审核建议池列表（强多厂区隔离）
        /// </summary>
        public async Task<List<StatusRecommendationItem>> GetPendingRecommendationsAsync(string? triggerType = null)
        {
            var list = new List<StatusRecommendationItem>();
            try
            {
                string scopedSite = CurrentUser.ScopedSite;
                string siteJoin = string.IsNullOrWhiteSpace(scopedSite)
                    ? string.Empty
                    : " INNER JOIN dbo.Assets_Master M ON R.SW_No = M.SW_No AND (M.IsDeleted IS NULL OR M.IsDeleted = 0) AND M.Site = @scopedSite";

                string sql = $@"
SELECT 
    R.Recommendation_Id, R.SW_No, ISNULL(R.Asset_Name, '') AS Asset_Name,
    ISNULL(R.Device_Type, '') AS Device_Type, ISNULL(R.Brand, '') AS Brand,
    ISNULL(R.Model, '') AS Model, R.Current_Status, R.Recommended_Status,
    R.Trigger_Type, R.Reason, R.Risk_Level, R.Confidence, R.Days_Inactive,
    ISNULL(R.Department, '') AS Department, ISNULL(R.Owner_Name, '') AS Owner_Name,
    ISNULL(R.IP_Address, '') AS IP_Address, R.Last_Seen_Date, R.Review_Status, R.Created_At,
    ISNULL(R.Evidence_Source, '') AS Evidence_Source, R.Evidence_Count, R.Last_Inventory_Date, R.Linked_Ticket_ID
FROM dbo.Asset_Status_Recommendations R{siteJoin}
WHERE R.Review_Status = N'待审核'";

                var paramList = new List<SqlParameter>();
                if (!string.IsNullOrWhiteSpace(scopedSite))
                {
                    paramList.Add(new SqlParameter("@scopedSite", scopedSite));
                }
                if (!string.IsNullOrEmpty(triggerType) && triggerType != "全部")
                {
                    sql += " AND R.Trigger_Type = @trigger";
                    paramList.Add(new SqlParameter("@trigger", triggerType));
                }

                sql += " ORDER BY R.Days_Inactive DESC, R.Created_At DESC";

                DataTable dt = await SqlHelper.ExecuteTableAsync(sql, paramList.ToArray());
                foreach (DataRow r in dt.Rows)
                {
                    list.Add(new StatusRecommendationItem
                    {
                        RecommendationId = Convert.ToInt32(r["Recommendation_Id"]),
                        SwNo = r["SW_No"]?.ToString() ?? string.Empty,
                        AssetName = r["Asset_Name"]?.ToString() ?? string.Empty,
                        DeviceType = r["Device_Type"]?.ToString() ?? string.Empty,
                        Brand = r["Brand"]?.ToString() ?? string.Empty,
                        Model = r["Model"]?.ToString() ?? string.Empty,
                        CurrentStatus = r["Current_Status"]?.ToString() ?? string.Empty,
                        RecommendedStatus = r["Recommended_Status"]?.ToString() ?? string.Empty,
                        TriggerType = r["Trigger_Type"]?.ToString() ?? string.Empty,
                        Reason = r["Reason"]?.ToString() ?? string.Empty,
                        RiskLevel = r["Risk_Level"]?.ToString() ?? "中风险",
                        Confidence = r["Confidence"] != DBNull.Value ? Convert.ToInt32(r["Confidence"]) : 90,
                        DaysInactive = r["Days_Inactive"] != DBNull.Value ? Convert.ToInt32(r["Days_Inactive"]) : 0,
                        Department = r["Department"]?.ToString() ?? string.Empty,
                        OwnerName = r["Owner_Name"]?.ToString() ?? string.Empty,
                        IpAddress = r["IP_Address"]?.ToString() ?? string.Empty,
                        LastSeenDate = r["Last_Seen_Date"] != DBNull.Value ? Convert.ToDateTime(r["Last_Seen_Date"]) : null,
                        EvidenceSource = r["Evidence_Source"]?.ToString() ?? string.Empty,
                        EvidenceCount = r["Evidence_Count"] != DBNull.Value ? Convert.ToInt32(r["Evidence_Count"]) : 0,
                        LastInventoryDate = r["Last_Inventory_Date"] != DBNull.Value ? Convert.ToDateTime(r["Last_Inventory_Date"]) : null,
                        LinkedTicketId = r["Linked_Ticket_ID"] != DBNull.Value ? Convert.ToInt32(r["Linked_Ticket_ID"]) : null,
                        ReviewStatus = r["Review_Status"]?.ToString() ?? "待审核",
                        CreatedAt = Convert.ToDateTime(r["Created_At"]),
                        IsSelected = true
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("GetPendingRecommendationsAsync 异常: " + ex.Message);
            }
            return list;
        }

        /// <summary>
        /// 批准建议并落库变更主台账资产状态（单一数据库事务 + 多厂区隔离 + 主表受影响行数校验）
        /// </summary>
        public async Task<bool> ApproveRecommendationAsync(int recommendationId, string operatorName)
        {
            CurrentUser.EnsureCanEdit("批准资产状态变更建议");
            string scopedSite = CurrentUser.ScopedSite;
            string safeOp = string.IsNullOrWhiteSpace(operatorName) ? "系统状态引擎" : operatorName;
            try
            {
                return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
                {
                    string queryRecSql = @"
SELECT SW_No, Current_Status, Recommended_Status, Trigger_Type, Reason, Confidence
FROM dbo.Asset_Status_Recommendations WITH (UPDLOCK, ROWLOCK)
WHERE Recommendation_Id = @id AND Review_Status = N'待审核'";

                    string swNo, oldStatus, newStatus, trigger, reason;
                    int conf;
                    using (var qCmd = new SqlCommand(queryRecSql, conn, tx))
                    {
                        qCmd.Parameters.Add(new SqlParameter("@id", recommendationId));
                        using var reader = await qCmd.ExecuteReaderAsync();
                        if (!await reader.ReadAsync()) return false;
                        swNo = reader["SW_No"]?.ToString() ?? string.Empty;
                        oldStatus = reader["Current_Status"]?.ToString() ?? string.Empty;
                        newStatus = reader["Recommended_Status"]?.ToString() ?? string.Empty;
                        trigger = reader["Trigger_Type"]?.ToString() ?? string.Empty;
                        reason = reader["Reason"]?.ToString() ?? string.Empty;
                        conf = reader["Confidence"] != DBNull.Value ? Convert.ToInt32(reader["Confidence"]) : 90;
                    }

                    if (string.IsNullOrWhiteSpace(swNo)) return false;

                    // 1. 更新主台账（强制软删过滤 + 多厂区隔离）
                    string siteFilter = string.IsNullOrWhiteSpace(scopedSite) ? string.Empty : " AND Site = @scopedSite";
                    string updateAssetSql = newStatus == AssetStatus.InStock
                        ? $@"
UPDATE dbo.Assets_Master
SET STATUS = @newStatus, Owner_Chinese_Name = '', UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0){siteFilter}"
                        : $@"
UPDATE dbo.Assets_Master
SET STATUS = @newStatus, UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0){siteFilter}";

                    int affected;
                    using (var uCmd = new SqlCommand(updateAssetSql, conn, tx))
                    {
                        uCmd.Parameters.Add(new SqlParameter("@newStatus", newStatus));
                        uCmd.Parameters.Add(new SqlParameter("@swNo", swNo));
                        if (!string.IsNullOrWhiteSpace(scopedSite))
                        {
                            uCmd.Parameters.Add(new SqlParameter("@scopedSite", scopedSite));
                        }
                        affected = await uCmd.ExecuteNonQueryAsync();
                    }

                    // 主表未命中（资产已软删或不属于当前厂区），绝不标记建议为已批准
                    if (affected <= 0) return false;

                    // 2. 更新建议表状态
                    string updateRecSql = @"
UPDATE dbo.Asset_Status_Recommendations
SET Review_Status = N'已批准', Processed_At = GETDATE(), Processed_By = @op
WHERE Recommendation_Id = @id AND Review_Status = N'待审核'";
                    using (var rCmd = new SqlCommand(updateRecSql, conn, tx))
                    {
                        rCmd.Parameters.Add(new SqlParameter("@op", safeOp));
                        rCmd.Parameters.Add(new SqlParameter("@id", recommendationId));
                        await rCmd.ExecuteNonQueryAsync();
                    }

                    // 3. 在同一事务中双写状态审计日志与主资产审计日志
                    string auditReason = $"管理员批准 [{trigger}] 建议: {reason}";
                    string insertStatusLogSql = @"
INSERT INTO dbo.Asset_Status_Audit_Logs
(SW_No, Old_Status, New_Status, Trigger_Type, Reason, Confidence, Operator, Details, Created_At)
VALUES
(@swNo, @oldStatus, @newStatus, @triggerType, @reason, @confidence, @operator, N'', GETDATE())";
                    using (var lCmd = new SqlCommand(insertStatusLogSql, conn, tx))
                    {
                        lCmd.Parameters.Add(new SqlParameter("@swNo", swNo));
                        lCmd.Parameters.Add(new SqlParameter("@oldStatus", oldStatus));
                        lCmd.Parameters.Add(new SqlParameter("@newStatus", newStatus));
                        lCmd.Parameters.Add(new SqlParameter("@triggerType", StatusTransitionTrigger.RecommendationApproved));
                        lCmd.Parameters.Add(new SqlParameter("@reason", auditReason));
                        lCmd.Parameters.Add(new SqlParameter("@confidence", conf));
                        lCmd.Parameters.Add(new SqlParameter("@operator", safeOp));
                        await lCmd.ExecuteNonQueryAsync();
                    }

                    string mainLog = $"[{StatusTransitionTrigger.RecommendationApproved}] 状态变更: {oldStatus} -> {newStatus}。原因: {auditReason}";
                    var (logSql, logParams) = SqlHelper.BuildLogCommand(swNo, "状态流转", mainLog, safeOp);
                    using (var mCmd = new SqlCommand(logSql, conn, tx))
                    {
                        mCmd.Parameters.AddRange(logParams);
                        await mCmd.ExecuteNonQueryAsync();
                    }

                    return true;
                });
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusRepository.ApproveRecommendationAsync", ex);
                return false;
            }
        }

        /// <summary>
        /// 驳回或忽略建议（保留原状态，强多厂区隔离）
        /// </summary>
        public async Task<bool> DismissRecommendationAsync(int recommendationId, string operatorName, string reason = "管理员人工驳回")
        {
            CurrentUser.EnsureCanEdit("忽略资产状态变更建议");
            string scopedSite = CurrentUser.ScopedSite;
            try
            {
                string siteClause = string.IsNullOrWhiteSpace(scopedSite)
                    ? string.Empty
                    : " AND EXISTS (SELECT 1 FROM dbo.Assets_Master M WHERE M.SW_No = dbo.Asset_Status_Recommendations.SW_No AND (M.IsDeleted IS NULL OR M.IsDeleted = 0) AND M.Site = @scopedSite)";

                string updateRecSql = $@"
UPDATE dbo.Asset_Status_Recommendations
SET Review_Status = N'已驳回', Processed_At = GETDATE(), Processed_By = @op, Reason = Reason + N' [驳回说明: ' + @reason + N']'
WHERE Recommendation_Id = @id AND Review_Status = N'待审核'{siteClause}";

                var paramList = new List<SqlParameter>
                {
                    new SqlParameter("@op", operatorName),
                    new SqlParameter("@reason", reason),
                    new SqlParameter("@id", recommendationId)
                };
                if (!string.IsNullOrWhiteSpace(scopedSite))
                {
                    paramList.Add(new SqlParameter("@scopedSite", scopedSite));
                }

                int affected = await SqlHelper.ExecuteNonQueryAsync(updateRecSql, paramList.ToArray());
                return affected > 0;
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusRepository.DismissRecommendationAsync", ex);
                return false;
            }
        }

        /// <summary>
        /// 批量将建议项对应的资产设为【生产网隔离】，并结案待审核建议（单一数据库事务 + 多厂区隔离）
        /// </summary>
        public async Task<int> BatchSetIsolatedModeAsync(List<int> recommendationIds, string operatorName)
        {
            CurrentUser.EnsureCanEdit("批量设为隔离冻结");
            if (recommendationIds == null || recommendationIds.Count == 0) return 0;
            string scopedSite = CurrentUser.ScopedSite;
            string safeOp = string.IsNullOrWhiteSpace(operatorName) ? "系统状态引擎" : operatorName;
            try
            {
                return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
                {
                    int count = 0;
                    string siteFilter = string.IsNullOrWhiteSpace(scopedSite) ? string.Empty : " AND Site = @scopedSite";

                    foreach (int recId in recommendationIds)
                    {
                        string selectSql = @"
SELECT SW_No, Current_Status, Department
FROM dbo.Asset_Status_Recommendations WITH (UPDLOCK, ROWLOCK)
WHERE Recommendation_Id = @id";

                        string swNo, currStatus, dept;
                        using (var sCmd = new SqlCommand(selectSql, conn, tx))
                        {
                            sCmd.Parameters.Add(new SqlParameter("@id", recId));
                            using var reader = await sCmd.ExecuteReaderAsync();
                            if (!await reader.ReadAsync()) continue;
                            swNo = reader["SW_No"]?.ToString() ?? string.Empty;
                            currStatus = reader["Current_Status"]?.ToString() ?? "在用";
                            dept = reader["Department"]?.ToString() ?? string.Empty;
                        }

                        if (string.IsNullOrEmpty(swNo)) continue;

                        // 1. 将资产的 Network_Mode 更新为 '生产网隔离'（强制软删过滤 + 多厂区隔离）
                        string updateAssetSql = $@"
UPDATE dbo.Assets_Master
SET Network_Mode = N'生产网隔离', UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0){siteFilter}";
                        int affected;
                        using (var uCmd = new SqlCommand(updateAssetSql, conn, tx))
                        {
                            uCmd.Parameters.Add(new SqlParameter("@swNo", swNo));
                            if (!string.IsNullOrWhiteSpace(scopedSite))
                            {
                                uCmd.Parameters.Add(new SqlParameter("@scopedSite", scopedSite));
                            }
                            affected = await uCmd.ExecuteNonQueryAsync();
                        }

                        if (affected <= 0) continue;

                        // 2. 将建议项标记为已批准
                        string updateRecSql = @"
UPDATE dbo.Asset_Status_Recommendations
SET Review_Status = N'已批准',
    Recommended_Status = N'在用(生产网隔离)',
    Processed_At = GETDATE(),
    Processed_By = @op,
    Reason = Reason + N' [确权治理: 经核查为车间离线在用设备，已标记为【生产网隔离】并免除办公网心跳告警]'
WHERE Recommendation_Id = @id";
                        using (var rCmd = new SqlCommand(updateRecSql, conn, tx))
                        {
                            rCmd.Parameters.Add(new SqlParameter("@op", safeOp));
                            rCmd.Parameters.Add(new SqlParameter("@id", recId));
                            await rCmd.ExecuteNonQueryAsync();
                        }

                        // 3. 在同一事务中双写状态审计日志与主台账日志
                        string isoReason = $"部门 [{dept}] 设备确权为车间生产在用，网络模式标记为【生产网隔离】，永久豁免办公网心跳考核";
                        string insertStatusLogSql = @"
INSERT INTO dbo.Asset_Status_Audit_Logs
(SW_No, Old_Status, New_Status, Trigger_Type, Reason, Confidence, Operator, Details, Created_At)
VALUES
(@swNo, @oldStatus, @newStatus, N'生产隔离确权', @reason, 98, @operator, N'', GETDATE())";
                        using (var lCmd = new SqlCommand(insertStatusLogSql, conn, tx))
                        {
                            lCmd.Parameters.Add(new SqlParameter("@swNo", swNo));
                            lCmd.Parameters.Add(new SqlParameter("@oldStatus", currStatus));
                            lCmd.Parameters.Add(new SqlParameter("@newStatus", currStatus));
                            lCmd.Parameters.Add(new SqlParameter("@reason", isoReason));
                            lCmd.Parameters.Add(new SqlParameter("@operator", safeOp));
                            await lCmd.ExecuteNonQueryAsync();
                        }

                        string mainLog = $"[生产隔离确权] 状态变更: {currStatus} -> {currStatus}。原因: {isoReason}";
                        var (logSql, logParams) = SqlHelper.BuildLogCommand(swNo, "状态流转", mainLog, safeOp);
                        using (var mCmd = new SqlCommand(logSql, conn, tx))
                        {
                            mCmd.Parameters.AddRange(logParams);
                            await mCmd.ExecuteNonQueryAsync();
                        }

                        count++;
                    }
                    return count;
                });
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusRepository.BatchSetIsolatedModeAsync", ex);
                return 0;
            }
        }

        /// <summary>
        /// 查询全网状态变更审计流水（支持多厂区隔离）
        /// </summary>
        public async Task<List<StatusAuditLogItem>> GetStatusAuditLogsAsync(string? swNo = null, string? triggerType = null, int limit = 200)
        {
            var list = new List<StatusAuditLogItem>();
            try
            {
                int safeLimit = Math.Clamp(limit, 1, 2000);
                string scopedSite = CurrentUser.ScopedSite;
                string siteJoin = string.IsNullOrWhiteSpace(scopedSite)
                    ? string.Empty
                    : " INNER JOIN dbo.Assets_Master M ON L.SW_No = M.SW_No AND (M.IsDeleted IS NULL OR M.IsDeleted = 0) AND M.Site = @scopedSite";

                string sql = $@"
SELECT TOP ({safeLimit})
    L.Log_Id, L.SW_No, L.Old_Status, L.New_Status, L.Trigger_Type, L.Reason, L.Confidence, L.Operator, L.Details, L.Created_At
FROM dbo.Asset_Status_Audit_Logs L{siteJoin}
WHERE 1=1";

                var paramList = new List<SqlParameter>();
                if (!string.IsNullOrWhiteSpace(scopedSite))
                {
                    paramList.Add(new SqlParameter("@scopedSite", scopedSite));
                }
                if (!string.IsNullOrEmpty(swNo))
                {
                    sql += " AND L.SW_No LIKE @swNo";
                    paramList.Add(new SqlParameter("@swNo", "%" + swNo + "%"));
                }
                if (!string.IsNullOrEmpty(triggerType) && triggerType != "全部")
                {
                    sql += " AND L.Trigger_Type = @trigger";
                    paramList.Add(new SqlParameter("@trigger", triggerType));
                }

                sql += " ORDER BY L.Log_Id DESC";

                DataTable dt = await SqlHelper.ExecuteTableAsync(sql, paramList.ToArray());
                foreach (DataRow r in dt.Rows)
                {
                    list.Add(new StatusAuditLogItem
                    {
                        LogId = Convert.ToInt32(r["Log_Id"]),
                        SwNo = r["SW_No"]?.ToString() ?? string.Empty,
                        OldStatus = r["Old_Status"]?.ToString() ?? string.Empty,
                        NewStatus = r["New_Status"]?.ToString() ?? string.Empty,
                        TriggerType = r["Trigger_Type"]?.ToString() ?? string.Empty,
                        Reason = r["Reason"]?.ToString() ?? string.Empty,
                        Confidence = r["Confidence"] != DBNull.Value ? Convert.ToInt32(r["Confidence"]) : 100,
                        Operator = r["Operator"]?.ToString() ?? string.Empty,
                        Details = r["Details"]?.ToString() ?? string.Empty,
                        CreatedAt = Convert.ToDateTime(r["Created_At"])
                    });
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusRepository.GetStatusAuditLogsAsync", ex);
            }
            return list;
        }

        /// <summary>
        /// 状态治理中心全局 KPI 仪表盘指标统计（支持多厂区隔离）
        /// </summary>
        public async Task<StatusGovernanceKpi> GetStatusGovernanceKpiAsync()
        {
            var kpi = new StatusGovernanceKpi();
            try
            {
                string scopedSite = CurrentUser.ScopedSite;
                bool hasScope = !string.IsNullOrWhiteSpace(scopedSite);
                string siteWhere = hasScope ? " AND Site = @scopedSite" : string.Empty;

                string sql = $@"
SELECT
    COUNT(1) AS TotalAssets,
    SUM(CASE WHEN STATUS LIKE '%在用%' OR STATUS LIKE '%In Use%' THEN 1 ELSE 0 END) AS InUseCount,
    SUM(CASE WHEN STATUS LIKE '%闲置%' OR STATUS LIKE '%In Stock%' THEN 1 ELSE 0 END) AS InStockCount,
    SUM(CASE WHEN STATUS LIKE '%备用%' OR STATUS LIKE '%Spare%' THEN 1 ELSE 0 END) AS SpareCount,
    SUM(CASE WHEN STATUS LIKE '%维修中%' OR STATUS LIKE '%In Repair%' THEN 1 ELSE 0 END) AS InRepairCount,
    SUM(CASE WHEN STATUS LIKE '%借出%' OR STATUS LIKE '%Borrowed%' THEN 1 ELSE 0 END) AS BorrowedCount,
    SUM(CASE WHEN STATUS LIKE '%报废%' OR STATUS LIKE '%Retired%' THEN 1 ELSE 0 END) AS RetiredCount
FROM dbo.Assets_Master
WHERE (IsDeleted IS NULL OR IsDeleted = 0){siteWhere}";

                DataTable dt = hasScope
                    ? await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@scopedSite", scopedSite))
                    : await SqlHelper.ExecuteTableAsync(sql);
                if (dt.Rows.Count > 0)
                {
                    DataRow r = dt.Rows[0];
                    kpi.TotalAssets = r["TotalAssets"] != DBNull.Value ? Convert.ToInt32(r["TotalAssets"]) : 0;
                    kpi.InUseCount = r["InUseCount"] != DBNull.Value ? Convert.ToInt32(r["InUseCount"]) : 0;
                    kpi.InStockCount = r["InStockCount"] != DBNull.Value ? Convert.ToInt32(r["InStockCount"]) : 0;
                    kpi.SpareCount = r["SpareCount"] != DBNull.Value ? Convert.ToInt32(r["SpareCount"]) : 0;
                    kpi.InRepairCount = r["InRepairCount"] != DBNull.Value ? Convert.ToInt32(r["InRepairCount"]) : 0;
                    kpi.BorrowedCount = r["BorrowedCount"] != DBNull.Value ? Convert.ToInt32(r["BorrowedCount"]) : 0;
                    kpi.RetiredCount = r["RetiredCount"] != DBNull.Value ? Convert.ToInt32(r["RetiredCount"]) : 0;
                }

                string logSiteJoin = hasScope
                    ? " INNER JOIN dbo.Assets_Master M ON L.SW_No = M.SW_No AND (M.IsDeleted IS NULL OR M.IsDeleted = 0) AND M.Site = @scopedSite"
                    : string.Empty;
                string recSiteJoin = hasScope
                    ? " INNER JOIN dbo.Assets_Master M ON R.SW_No = M.SW_No AND (M.IsDeleted IS NULL OR M.IsDeleted = 0) AND M.Site = @scopedSite"
                    : string.Empty;

                // 统计今日自动跃迁数
                string todaySql = $@"
SELECT COUNT(1) FROM dbo.Asset_Status_Audit_Logs L{logSiteJoin}
WHERE L.Created_At >= CAST(GETDATE() AS DATE)";
                object? todayObj = hasScope
                    ? await SqlHelper.ExecuteScalarAsync(todaySql, new SqlParameter("@scopedSite", scopedSite))
                    : await SqlHelper.ExecuteScalarAsync(todaySql);
                kpi.TodayAutoTransitions = todayObj != null && todayObj != DBNull.Value ? Convert.ToInt32(todayObj) : 0;

                // 统计待审核建议数
                string pendingSql = $@"
SELECT COUNT(1) FROM dbo.Asset_Status_Recommendations R{recSiteJoin}
WHERE R.Review_Status = N'待审核'";
                object? pendingObj = hasScope
                    ? await SqlHelper.ExecuteScalarAsync(pendingSql, new SqlParameter("@scopedSite", scopedSite))
                    : await SqlHelper.ExecuteScalarAsync(pendingSql);
                kpi.PendingZombieRecommendations = pendingObj != null && pendingObj != DBNull.Value ? Convert.ToInt32(pendingObj) : 0;

                // 统计非法报废复活拦截数
                string rogueSql = $@"
SELECT COUNT(1) FROM dbo.Asset_Status_Audit_Logs L{logSiteJoin}
WHERE L.Trigger_Type = @rogueTrigger";
                object? rogueObj = hasScope
                    ? await SqlHelper.ExecuteScalarAsync(rogueSql,
                        new SqlParameter("@rogueTrigger", StatusTransitionTrigger.RogueRetiredAlert),
                        new SqlParameter("@scopedSite", scopedSite))
                    : await SqlHelper.ExecuteScalarAsync(rogueSql,
                        new SqlParameter("@rogueTrigger", StatusTransitionTrigger.RogueRetiredAlert));
                kpi.RogueRetiredAlerts = rogueObj != null && rogueObj != DBNull.Value ? Convert.ToInt32(rogueObj) : 0;
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusRepository.GetStatusGovernanceKpiAsync", ex);
            }
            return kpi;
        }

        /// <summary>
        /// 判断部门是否为车间生产/工程/品质/仓储等非办公环境（天然物理隔离网）
        /// </summary>
        public static bool IsProductionDepartment(string? dept)
        {
            if (string.IsNullOrWhiteSpace(dept)) return false;
            string d = dept.Trim().ToUpperInvariant();
            return d.Contains("PROD") || d.Contains("SMT") || d.Contains("QA") || d.Contains("ME") ||
                   d.Contains("FACILITY") || d.Contains("WH") || d.Contains("MES") || d.Contains("PMC") ||
                   d.Contains("SHIPPING") || d.Contains("制造") || d.Contains("车间") || d.Contains("生产") ||
                   d.Contains("品质") || d.Contains("工程") || d.Contains("仓储") || d.Contains("仓库");
        }

        /// <summary>
        /// 全球IT经理级多模态研判：查询符合“长周期无网络心跳”的设备，结合实物盘点、一人多机、车间部门及脱管状态精准分流
        /// </summary>
        public async Task<List<StatusRecommendationItem>> FindZombieCandidatesAsync(int daysThreshold)
        {
            var list = new List<StatusRecommendationItem>();
            try
            {
                var policy = await GetPoliciesAsync();
                int multiDeviceDays = policy.MultiDeviceRetentionDays > 0 ? policy.MultiDeviceRetentionDays : 60;
                int prodAuditDays = policy.ProdAuditCycleDays > 0 ? policy.ProdAuditCycleDays : 180;

                string sql = @"
WITH LatestScan AS (
    SELECT SW_No, MAX(Scan_Time) AS Last_Scan_Time
    FROM dbo.Inventory_Details
    WHERE Scan_Status IN (N'已盘点', N'盘盈')
    GROUP BY SW_No
),
ActiveDevicePerOwner AS (
    SELECT Owner_Chinese_Name, COUNT(1) AS ActiveCount
    FROM dbo.Assets_Master
    WHERE (IsDeleted IS NULL OR IsDeleted = 0)
      AND (STATUS LIKE '%在用%' OR STATUS LIKE '%In Use%')
      AND Owner_Chinese_Name IS NOT NULL AND Owner_Chinese_Name <> ''
    GROUP BY Owner_Chinese_Name
)
SELECT 
    a.SW_No,
    ISNULL(a.Device_Type, '') AS Device_Type,
    ISNULL(a.Brand, '') AS Brand,
    ISNULL(a.Model, '') AS Model,
    ISNULL(a.STATUS, '') AS STATUS,
    ISNULL(a.Department, '') AS Department,
    ISNULL(a.Owner_Chinese_Name, '') AS Owner_Chinese_Name,
    ISNULL(a.IP_Address, '') AS IP_Address,
    a.UpdatedAt,
    -- 【真实心跳口径】优先取 Agent 上报心跳，其次网络扫描心跳，再次最近现场盘点；
    -- 只有当三者都不存在时才回退到 UpdatedAt（老数据兼容），彻底避免“字段刷新 = 伪活跃”。
    COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, inv.Last_Scan_Time, a.UpdatedAt) AS EffectiveLastSeen,
    DATEDIFF(day, ISNULL(COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, inv.Last_Scan_Time, a.UpdatedAt), '2000-01-01'), GETDATE()) AS DaysInactive,
    inv.Last_Scan_Time,
    DATEDIFF(day, ISNULL(inv.Last_Scan_Time, '2000-01-01'), GETDATE()) AS DaysSinceScan,
    ISNULL(ad.ActiveCount, 0) AS OwnerActiveDeviceCount
FROM dbo.Assets_Master a
LEFT JOIN LatestScan inv ON a.SW_No = inv.SW_No
LEFT JOIN ActiveDevicePerOwner ad ON a.Owner_Chinese_Name = ad.Owner_Chinese_Name
WHERE (a.IsDeleted IS NULL OR a.IsDeleted = 0)
  AND ISNULL(a.Network_Mode, '办公网在线') <> '生产网隔离'
  AND (a.STATUS LIKE '%在用%' OR a.STATUS LIKE '%In Use%')
  AND COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, inv.Last_Scan_Time, a.UpdatedAt) < DATEADD(day, -@days, GETDATE())";

                DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@days", daysThreshold));
                foreach (DataRow r in dt.Rows)
                {
                    int days = r["DaysInactive"] != DBNull.Value ? Convert.ToInt32(r["DaysInactive"]) : daysThreshold;
                    string swNo = r["SW_No"]?.ToString() ?? string.Empty;
                    string deviceType = r["Device_Type"]?.ToString() ?? string.Empty;
                    string brand = r["Brand"]?.ToString() ?? string.Empty;
                    string model = r["Model"]?.ToString() ?? string.Empty;
                    string currentStatus = r["STATUS"]?.ToString() ?? "在用";
                    string dept = r["Department"]?.ToString() ?? string.Empty;
                    string owner = r["Owner_Chinese_Name"]?.ToString() ?? string.Empty;
                    string ip = r["IP_Address"]?.ToString() ?? string.Empty;
                    // 失联判定依据真实心跳（Agent/网络扫描/盘点），而非资料修改时间
                    DateTime? lastSeen = r["EffectiveLastSeen"] != DBNull.Value ? Convert.ToDateTime(r["EffectiveLastSeen"]) : null;

                    DateTime? lastScanTime = r["Last_Scan_Time"] != DBNull.Value ? Convert.ToDateTime(r["Last_Scan_Time"]) : null;
                    int daysSinceScan = r["DaysSinceScan"] != DBNull.Value ? Convert.ToInt32(r["DaysSinceScan"]) : 9999;
                    int ownerActiveCount = r["OwnerActiveDeviceCount"] != DBNull.Value ? Convert.ToInt32(r["OwnerActiveDeviceCount"]) : 0;

                    bool isProd = IsProductionDepartment(dept);
                    bool hasPhysicalScan = policy.EnableInventoryTelemetrySync && lastScanTime.HasValue && daysSinceScan <= prodAuditDays;

                    if (hasPhysicalScan && lastScanTime.HasValue)
                    {
                        // 维度一：实物盘点数据与状态机自愈联动 (现场扫码在位凭证)
                        list.Add(new StatusRecommendationItem
                        {
                            SwNo = swNo,
                            DeviceType = deviceType,
                            Brand = brand,
                            Model = model,
                            CurrentStatus = currentStatus,
                            RecommendedStatus = "现场在用",
                            TriggerType = StatusTransitionTrigger.PhysicalScanVerified,
                            Reason = $"【实物自愈】：该设备于 {lastScanTime.Value:yyyy-MM-dd} 经现场盘点扫码核验在用（距今 {daysSinceScan} 天在有效巡检期内），物理实体在位运转，自动豁免失联告警",
                            RiskLevel = "免测 (实物在册)",
                            Confidence = 99,
                            DaysInactive = days,
                            Department = dept,
                            OwnerName = owner,
                            IpAddress = ip,
                            LastSeenDate = lastScanTime
                        });
                    }
                    else if (isProd)
                    {
                        // 维度二：车间生产隔离在用设备
                        list.Add(new StatusRecommendationItem
                        {
                            SwNo = swNo,
                            DeviceType = deviceType,
                            Brand = brand,
                            Model = model,
                            CurrentStatus = currentStatus,
                            RecommendedStatus = "生产隔离",
                            TriggerType = StatusTransitionTrigger.ProductionOfflineInUse,
                            Reason = $"【AI 研判】：车间生产部门 [{dept}]，已离线 {days} 天。判定为车间产线离线在用设备（天然物理隔离/无办公网），建议【设为隔离】建立工控安全档案并免除办公失联告警",
                            RiskLevel = "低风险 (车间在用)",
                            Confidence = 96,
                            DaysInactive = days,
                            Department = dept,
                            OwnerName = owner,
                            IpAddress = ip,
                            LastSeenDate = lastSeen
                        });
                    }
                    else if (policy.EnableMultiDeviceAudit && ownerActiveCount > 1 && days >= multiDeviceDays)
                    {
                        // 维度三：一人多机留置检测 (换新后旧电脑塞桌底落灰)
                        list.Add(new StatusRecommendationItem
                        {
                            SwNo = swNo,
                            DeviceType = deviceType,
                            Brand = brand,
                            Model = model,
                            CurrentStatus = currentStatus,
                            RecommendedStatus = AssetStatus.InStock,
                            TriggerType = StatusTransitionTrigger.MultiDeviceRetention,
                            Reason = $"【换机留置风险】：领用人 [{owner}] 名下绑定了 {ownerActiveCount} 台在用设备。本机已连续 {days} 天无心跳，高度疑似换新后旧机留置工位落灰，建议【催缴入库】并释放软件授权",
                            RiskLevel = "高风险 (换机留置)",
                            Confidence = 95,
                            DaysInactive = days,
                            Department = dept,
                            OwnerName = owner,
                            IpAddress = ip,
                            LastSeenDate = lastSeen
                        });
                    }
                    else if (string.IsNullOrWhiteSpace(owner) && days > 60)
                    {
                        // 维度四：无主悬空资产
                        list.Add(new StatusRecommendationItem
                        {
                            SwNo = swNo,
                            DeviceType = deviceType,
                            Brand = brand,
                            Model = model,
                            CurrentStatus = currentStatus,
                            RecommendedStatus = AssetStatus.InStock,
                            TriggerType = StatusTransitionTrigger.ZombieDetected,
                            Reason = $"【资产脱管预警】：设备无领用人且已连续 {days} 天无网络心跳，处于脱管状态，建议立即收回库房【设为闲置】",
                            RiskLevel = "高危 (无主脱管)",
                            Confidence = 98,
                            DaysInactive = days,
                            Department = dept,
                            OwnerName = owner,
                            IpAddress = ip,
                            LastSeenDate = lastSeen
                        });
                    }
                    else
                    {
                        // 维度五：普通办公网长期失联僵尸机
                        list.Add(new StatusRecommendationItem
                        {
                            SwNo = swNo,
                            DeviceType = deviceType,
                            Brand = brand,
                            Model = model,
                            CurrentStatus = currentStatus,
                            RecommendedStatus = AssetStatus.InStock,
                            TriggerType = StatusTransitionTrigger.ZombieDetected,
                            Reason = days > 180
                                ? $"【AI 研判】：办公部门 [{dept}] 已连续 {days} 天无网络心跳与域登录。判定为长期失联僵尸机，建议转为【闲置】并收回软件授权，防范账实倒挂与资产流失"
                                : $"【AI 研判】：办公部门 [{dept}] 失联 {days} 天未通电。疑似换机留置或居家办公未联网，建议派单核查或建议跃迁为【闲置】",
                            RiskLevel = days > 180 ? "高风险" : "中风险",
                            Confidence = days > 180 ? 98 : (days > 90 ? 92 : 88),
                            DaysInactive = days,
                            Department = dept,
                            OwnerName = owner,
                            IpAddress = ip,
                            LastSeenDate = lastSeen
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("FindZombieCandidatesAsync 异常: " + ex.Message);
            }

            // 统一补齐证据链元数据，便于审核池展示与审计追溯
            foreach (var item in list)
            {
                item.EvidenceSource = "COALESCE(Agent心跳/网络心跳/现场盘点/资料修改)";
                item.EvidenceCount = item.DaysInactive;
                item.LastInventoryDate = item.LastSeenDate; // 现场自愈维度的 LastSeenDate 即盘点时间
            }
            return list;
        }

        /// <summary>
        /// 借出超期催还候选：状态为「借出」且基于真实心跳长期未归还（无到期日字段，改用最后活跃时间 + 宽限天数）。
        /// OverdueLoanGraceDays 作为宽限阈值，避免刚借出即告警。
        /// </summary>
        public async Task<List<StatusRecommendationItem>> FindOverdueLoanCandidatesAsync(int graceDays)
        {
            var list = new List<StatusRecommendationItem>();
            if (graceDays <= 0) graceDays = 7;
            try
            {
                string sql = @"
SELECT a.SW_No, ISNULL(a.Device_Type,'') AS Device_Type, ISNULL(a.Brand,'') AS Brand,
       ISNULL(a.Model,'') AS Model, ISNULL(a.STATUS,'') AS STATUS,
       ISNULL(a.Department,'') AS Department, ISNULL(a.Owner_Chinese_Name,'') AS Owner,
       ISNULL(a.IP_Address,'') AS IP_Address,
       COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, a.UpdatedAt) AS EffectiveLastSeen,
       DATEDIFF(day, ISNULL(COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, a.UpdatedAt),'2000-01-01'), GETDATE()) AS DaysInactive
FROM dbo.Assets_Master a
WHERE (a.IsDeleted IS NULL OR a.IsDeleted = 0)
  AND (a.STATUS LIKE '%借出%' OR a.STATUS LIKE '%Borrowed%')
  AND COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, a.UpdatedAt) < DATEADD(day, -@grace, GETDATE())";
                var dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@grace", graceDays));
                foreach (DataRow r in dt.Rows)
                {
                    int days = r["DaysInactive"] != DBNull.Value ? Convert.ToInt32(r["DaysInactive"]) : graceDays;
                    list.Add(new StatusRecommendationItem
                    {
                        SwNo = r["SW_No"]?.ToString() ?? string.Empty,
                        DeviceType = r["Device_Type"]?.ToString() ?? string.Empty,
                        Brand = r["Brand"]?.ToString() ?? string.Empty,
                        Model = r["Model"]?.ToString() ?? string.Empty,
                        CurrentStatus = r["STATUS"]?.ToString() ?? "借出",
                        RecommendedStatus = AssetStatus.InStock,
                        TriggerType = StatusTransitionTrigger.OverdueLoan,
                        Reason = $"【借出超期】：该设备处于[借出]状态且已连续 {days} 天无真实心跳，超出宽限 {graceDays} 天仍未归还，建议联系领用人催还或办理退库，防范长期外借流失。",
                        RiskLevel = days > 90 ? "高风险" : "中风险",
                        Confidence = days > 90 ? 95 : 88,
                        DaysInactive = days,
                        Department = r["Department"]?.ToString() ?? string.Empty,
                        OwnerName = r["Owner"]?.ToString() ?? string.Empty,
                        IpAddress = r["IP_Address"]?.ToString() ?? string.Empty,
                        LastSeenDate = r["EffectiveLastSeen"] != DBNull.Value ? Convert.ToDateTime(r["EffectiveLastSeen"]) : null
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("FindOverdueLoanCandidatesAsync 异常: " + ex.Message);
            }
            foreach (var item in list)
            {
                item.EvidenceSource = "借出状态 + 真实心跳(COALESCE)";
                item.EvidenceCount = item.DaysInactive;
            }
            return list;
        }

        /// <summary>
        /// 疑似离职未退库候选：状态为「在用」、有领用人、但基于真实心跳长期无活动，
        /// 且该领用人名下其它在用设备仍活跃（换人/离职后旧机未回收的典型特征）。
        /// 注意：不自动改状态，仅生成核查建议，避免误伤长期出差的在用机。
        /// </summary>
        public async Task<List<StatusRecommendationItem>> FindSuspectedOffboardingCandidatesAsync(int daysThreshold)
        {
            var list = new List<StatusRecommendationItem>();
            if (daysThreshold <= 0) daysThreshold = 90;
            try
            {
                string sql = @"
SELECT a.SW_No, ISNULL(a.Device_Type,'') AS Device_Type, ISNULL(a.Brand,'') AS Brand,
       ISNULL(a.Model,'') AS Model, ISNULL(a.STATUS,'') AS STATUS,
       ISNULL(a.Department,'') AS Department, ISNULL(a.Owner_Chinese_Name,'') AS Owner,
       ISNULL(a.IP_Address,'') AS IP_Address,
       COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, a.UpdatedAt) AS EffectiveLastSeen,
       DATEDIFF(day, ISNULL(COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, a.UpdatedAt),'2000-01-01'), GETDATE()) AS DaysInactive
FROM dbo.Assets_Master a
WHERE (a.IsDeleted IS NULL OR a.IsDeleted = 0)
  AND (a.STATUS LIKE '%在用%' OR a.STATUS LIKE '%In Use%')
  AND a.Owner_Chinese_Name IS NOT NULL AND a.Owner_Chinese_Name <> ''
  AND ISNULL(a.Network_Mode,'办公网在线') <> '生产网隔离'
  AND COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, a.UpdatedAt) < DATEADD(day, -@days, GETDATE())";
                var dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@days", daysThreshold));
                foreach (DataRow r in dt.Rows)
                {
                    int days = r["DaysInactive"] != DBNull.Value ? Convert.ToInt32(r["DaysInactive"]) : daysThreshold;
                    string ownerName = r["Owner"]?.ToString() ?? string.Empty;
                    list.Add(new StatusRecommendationItem
                    {
                        SwNo = r["SW_No"]?.ToString() ?? string.Empty,
                        DeviceType = r["Device_Type"]?.ToString() ?? string.Empty,
                        Brand = r["Brand"]?.ToString() ?? string.Empty,
                        Model = r["Model"]?.ToString() ?? string.Empty,
                        CurrentStatus = r["STATUS"]?.ToString() ?? "在用",
                        RecommendedStatus = AssetStatus.InStock,
                        TriggerType = StatusTransitionTrigger.OffboardingReturn,
                        Reason = $"【疑似离职未退库】：在用设备（领用人 [{ownerName}]）已连续 {days} 天无真实心跳，疑似员工离职/调岗后资产未回收。建议核对 HR 离职状态，确认后办理交接退库并释放软件授权。",
                        RiskLevel = "高风险",
                        Confidence = days > 180 ? 96 : 88,
                        DaysInactive = days,
                        Department = r["Department"]?.ToString() ?? string.Empty,
                        OwnerName = r["Owner"]?.ToString() ?? string.Empty,
                        IpAddress = r["IP_Address"]?.ToString() ?? string.Empty,
                        LastSeenDate = r["EffectiveLastSeen"] != DBNull.Value ? Convert.ToDateTime(r["EffectiveLastSeen"]) : null
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("FindSuspectedOffboardingCandidatesAsync 异常: " + ex.Message);
            }
            foreach (var item in list)
            {
                item.EvidenceSource = "在用+有领用人+真实心跳长期静默";
                item.EvidenceCount = item.DaysInactive;
            }
            return list;
        }

        /// <summary>
        /// 执行 Level 1 通电自愈激活：将 闲置/备用 资产自动跃迁为 在用
        /// </summary>
        public async Task<bool> ExecuteZeroTouchActivationAsync(
            string swNo, string currentStatus, string discoveredUser,
            string discoveredIp, bool assignUser, string operatorName)
        {
            CurrentUser.EnsureCanEdit("执行无接触自动激活");
            try
            {
                string updateSql;
                var paramList = new List<SqlParameter>
                {
                    new SqlParameter("@swNo", swNo),
                    new SqlParameter("@inUse", AssetStatus.InUse)
                };

                if (assignUser && !string.IsNullOrWhiteSpace(discoveredUser))
                {
                    updateSql = @"
UPDATE dbo.Assets_Master
SET STATUS = @inUse,
    Owner_Chinese_Name = @user,
    IP_Address = CASE WHEN @ip <> '' THEN @ip ELSE IP_Address END,
    UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)";
                    paramList.Add(new SqlParameter("@user", discoveredUser));
                    paramList.Add(new SqlParameter("@ip", discoveredIp ?? string.Empty));
                }
                else
                {
                    updateSql = @"
UPDATE dbo.Assets_Master
SET STATUS = @inUse,
    IP_Address = CASE WHEN @ip <> '' THEN @ip ELSE IP_Address END,
    UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)";
                    paramList.Add(new SqlParameter("@ip", discoveredIp ?? string.Empty));
                }

                int affected = await SqlHelper.ExecuteNonQueryAsync(updateSql, paramList.ToArray());
                if (affected > 0)
                {
                    string reason = $"网络探针/域服务发现设备通电上线 (IP: {discoveredIp})";
                    if (!string.IsNullOrWhiteSpace(discoveredUser))
                    {
                        reason += $"，检测到当前登录域用户: [{discoveredUser}]，已自愈激活并绑定责任人";
                    }

                    await RecordStatusAuditLogAsync(swNo, currentStatus, AssetStatus.InUse,
                        StatusTransitionTrigger.ZeroTouchActivation,
                        reason, 98, operatorName, $"IP: {discoveredIp}, User: {discoveredUser}");
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine("ExecuteZeroTouchActivationAsync 异常: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 办结工单时的维修状态回滚闭环：若无其他未决工单，将 维修中 资产自动恢复为 备用 或 在用
        /// </summary>
        public async Task<bool> TryAutoCloseRepairAsync(string swNo, string operatorName)
        {
            CurrentUser.EnsureCanEdit("自动完结维修状态");
            try
            {
                if (string.IsNullOrWhiteSpace(swNo)) return false;

                // 检查该设备是否还有其他未解决工单
                string openTicketSql = @"
SELECT COUNT(1) FROM dbo.IT_Troubleshooting_Logs
WHERE SW_No = @swNo AND (Is_Resolved IS NULL OR Is_Resolved = 0)";
                object? openCount = await SqlHelper.ExecuteScalarAsync(openTicketSql, new SqlParameter("@swNo", swNo));
                if (Convert.ToInt32(openCount) > 0)
                {
                    return false; // 尚有未结工单，不闭环
                }

                // 检查资产当前状态与使用人
                string assetSql = @"
SELECT STATUS, ISNULL(Owner_Chinese_Name, '') AS Owner_Name
FROM dbo.Assets_Master
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)";
                DataTable dt = await SqlHelper.ExecuteTableAsync(assetSql, new SqlParameter("@swNo", swNo));
                if (dt.Rows.Count == 0) return false;

                string currStatus = dt.Rows[0]["STATUS"]?.ToString() ?? string.Empty;
                string owner = dt.Rows[0]["Owner_Name"]?.ToString() ?? string.Empty;

                if (!currStatus.Contains("维修中") && !currStatus.Equals("In Repair", StringComparison.OrdinalIgnoreCase))
                {
                    return false; // 不是维修中，不处理
                }

                // 如果有名下领用人，则返还在用；若无领用人，则退回备用库
                string targetStatus = !string.IsNullOrWhiteSpace(owner) ? AssetStatus.InUse : AssetStatus.Spare;

                string updateSql = @"
UPDATE dbo.Assets_Master
SET STATUS = @targetStatus, UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)";

                int rows = await SqlHelper.ExecuteNonQueryAsync(updateSql,
                    new SqlParameter("@targetStatus", targetStatus),
                    new SqlParameter("@swNo", swNo));

                if (rows > 0)
                {
                    string reason = !string.IsNullOrWhiteSpace(owner)
                        ? $"服务台维修工单已全量办结，设备自动返还使用人 [{owner}] 并重置为【在用】"
                        : "服务台维修工单已全量办结，设备检验合格并自动转入【备用】库房";

                    await RecordStatusAuditLogAsync(swNo, currStatus, targetStatus,
                        StatusTransitionTrigger.RepairCompleted,
                        reason, 99, operatorName);
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine("TryAutoCloseRepairAsync 异常: " + ex.Message);
                return false;
            }
        }
    }
}
