using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// 全球企业级资产全生命周期业务级联调度中枢 (Cascade Lifecycle FSM Manager)
    /// 核心目标：
    /// 1. 终结商业软件授权僵死泄漏（设备报废/退库/闲置时自动回收 Software_License_Seats 席位）；
    /// 2. 闭环历史挂账服务台维修工单（终态资产自动结案，杜绝孤儿工单）；
    /// 3. 拦截高价值配件流失（加装内存/SSD 设备报废前提示逆向拆卸与库房回收）；
    /// 4. 彻底物理删除时全表级联擦除，杜绝数据库孤儿关联。
    /// </summary>
    public class AssetLifecycleCascadeManager
    {
        private static readonly Lazy<AssetLifecycleCascadeManager> _instance =
            new Lazy<AssetLifecycleCascadeManager>(() => new AssetLifecycleCascadeManager());

        public static AssetLifecycleCascadeManager Instance => _instance.Value;

        /// <summary>
        /// 当资产状态跃迁时执行业务级联（支持外部事务入参以保证绝对原子性）
        /// </summary>
        public async Task<CascadeExecutionResult> CascadeStatusTransitionAsync(
            string swNo, string oldStatus, string newStatus, string operatorName, SqlTransaction? tx = null)
        {
            var result = new CascadeExecutionResult { SwNo = swNo, OldStatus = oldStatus, NewStatus = newStatus };
            if (string.IsNullOrWhiteSpace(swNo)) return result;

            oldStatus = (oldStatus ?? "").Trim();
            newStatus = (newStatus ?? "").Trim();

            bool isRetiring = newStatus.Contains("报废") || newStatus.Equals("Retired", StringComparison.OrdinalIgnoreCase);
            bool isReturning = newStatus.Contains("退库") || newStatus.Contains("备用") || newStatus.Contains("闲置") ||
                               newStatus.Equals("In Stock", StringComparison.OrdinalIgnoreCase) ||
                               newStatus.Equals("Spare", StringComparison.OrdinalIgnoreCase);

            if (!isRetiring && !isReturning)
            {
                // 非终态或回库跃迁，无需触发级联回收
                return result;
            }

            try
            {
                // 1. 级联释放商业正版软件许可证席位 (Software_License_Seats)
                result.ReleasedLicenseCount = await ReleaseSoftwareLicenseSeatsAsync(swNo, newStatus, operatorName, tx);

                // 2. 级联关闭关联的未决维修排障工单 (IT_Troubleshooting_Logs)
                result.ClosedWorkOrderCount = await CascadeCloseWorkOrdersAsync(swNo, newStatus, operatorName, tx);

                // 3. 探测历史加装高价值配件 (Consumables_Logs) 并形成逆向拆卸警示履历（透传事务避免跨连接死锁）
                var upgradedParts = await GetUpgradedPartsAsync(swNo, tx).ConfigureAwait(false);
                result.UpgradedParts = upgradedParts;

                if (upgradedParts.Count > 0)
                {
                    string partsSummary = string.Join("、", upgradedParts.Select(p => $"{p.ActionType}:{p.ConsumableName}({p.Quantity}个)"));
                    string logText = isRetiring
                        ? $"【资产报废级联警示】：该设备历史登记加装了 {upgradedParts.Count} 批次高价值配件（{partsSummary}），请务必现场拆卸并办理备件回库！"
                        : $"【退库验收级联警示】：该设备历史登记加装了 {upgradedParts.Count} 批次高价值配件（{partsSummary}），退库验收需核对配件是否完好齐全。";

                    if (tx != null)
                    {
                        var (logSql, logParams) = SqlHelper.BuildLogCommand(swNo, "配件级联预警", logText, operatorName);
                        using var cmd = new SqlCommand(logSql, tx.Connection, tx);
                        cmd.Parameters.AddRange(logParams);
                        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                    }
                    else
                    {
                        await SqlHelper.WriteLogAsync(swNo, "配件级联预警", logText, operatorName).ConfigureAwait(false);
                    }
                }

                result.Success = true;
            }
            catch (Exception ex)
            {
                AppLogger.Error($"AssetLifecycleCascadeManager.CascadeStatusTransitionAsync (SW_No: {swNo}) 失败", ex);
                result.Success = false;
                result.ErrorMessage = ex.Message;
            }

            return result;
        }

        /// <summary>
        /// 回收分配给该资产的所有正版软件授权席位
        /// </summary>
        public async Task<int> ReleaseSoftwareLicenseSeatsAsync(string swNo, string newStatus, string operatorName, SqlTransaction? tx = null)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return 0;

            string querySql = @"
IF OBJECT_ID('dbo.Software_License_Seats') IS NOT NULL
BEGIN
    SELECT S.Seat_Id, S.License_Id, Software_Name = ISNULL(L.Software_Name, N'商业软件')
    FROM dbo.Software_License_Seats S
    LEFT JOIN dbo.Software_Licenses L ON S.License_Id = L.License_Id
    WHERE S.SW_No = @swNo;
END";

            List<string> softNames = new();
            if (tx != null)
            {
                using var cmd = new SqlCommand(querySql, tx.Connection, tx);
                cmd.Parameters.AddWithValue("@swNo", swNo);
                using var reader = await cmd.ExecuteReaderAsync().ConfigureAwait(false);
                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    softNames.Add(reader["Software_Name"]?.ToString() ?? "商业软件");
                }
            }
            else
            {
                softNames = await SqlHelper.ExecuteReaderAsync(querySql,
                    r => r["Software_Name"]?.ToString() ?? "商业软件",
                    new SqlParameter("@swNo", swNo)).ConfigureAwait(false);
            }

            if (softNames.Count == 0) return 0;

            string deleteSql = @"
DELETE FROM dbo.Software_License_Seats WHERE SW_No = @swNo;
INSERT INTO dbo.Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
VALUES (@swNo, N'席位自动释放', @details, @op, GETDATE());";

            string details = $"[全生命周期级联] 设备状态变更为【{newStatus}】，系统自动回收释放占用商业授权席位（共 {softNames.Count} 个：{string.Join("、", softNames.Distinct())}）。";

            if (tx != null)
            {
                using var cmd = new SqlCommand(deleteSql, tx.Connection, tx);
                cmd.Parameters.AddWithValue("@swNo", swNo);
                cmd.Parameters.AddWithValue("@details", details);
                cmd.Parameters.AddWithValue("@op", operatorName);
                await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
            else
            {
                await SqlHelper.ExecuteNonQueryAsync(deleteSql,
                    new SqlParameter("@swNo", swNo),
                    new SqlParameter("@details", details),
                    new SqlParameter("@op", operatorName)).ConfigureAwait(false);
            }

            return softNames.Count;
        }

        /// <summary>
        /// 级联关闭关联的未决维修工单
        /// </summary>
        public async Task<int> CascadeCloseWorkOrdersAsync(string swNo, string newStatus, string operatorName, SqlTransaction? tx = null)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return 0;

            string updateSql = @"
IF OBJECT_ID('dbo.IT_Troubleshooting_Logs') IS NOT NULL
BEGIN
    UPDATE dbo.IT_Troubleshooting_Logs
    SET Is_Resolved = 1,
        Solution = ISNULL(Solution + CHAR(10), '') + N'[系统级联办结] 资产状态变更为【' + @newStatus + N'】，在办工单已由全生命周期引擎自动闭环。',
        Handler = CASE WHEN Handler IS NULL OR Handler = '' THEN @op ELSE Handler END
    WHERE SW_No = @swNo AND (Is_Resolved IS NULL OR Is_Resolved = 0);
END";

            if (tx != null)
            {
                using var cmd = new SqlCommand(updateSql, tx.Connection, tx);
                cmd.Parameters.AddWithValue("@swNo", swNo);
                cmd.Parameters.AddWithValue("@newStatus", newStatus);
                cmd.Parameters.AddWithValue("@op", operatorName);
                return await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
            else
            {
                return await SqlHelper.ExecuteNonQueryAsync(updateSql,
                    new SqlParameter("@swNo", swNo),
                    new SqlParameter("@newStatus", newStatus),
                    new SqlParameter("@op", operatorName)).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// 获取设备历史加装过的配件记录（支持复用外层事务连接避免死锁）
        /// </summary>
        public async Task<List<ConsumableLog>> GetUpgradedPartsAsync(string swNo, SqlTransaction? tx = null)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return new List<ConsumableLog>();
            var consRepo = new ConsumableRepository();
            return await consRepo.GetUpgradedPartsForSwNoAsync(swNo, tx).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 级联执行结果数据载体
    /// </summary>
    public class CascadeExecutionResult
    {
        public string SwNo { get; set; } = string.Empty;
        public string OldStatus { get; set; } = string.Empty;
        public string NewStatus { get; set; } = string.Empty;
        public bool Success { get; set; }
        public int ReleasedLicenseCount { get; set; }
        public int ClosedWorkOrderCount { get; set; }
        public List<ConsumableLog> UpgradedParts { get; set; } = new();
        public string? ErrorMessage { get; set; }

        public string SummaryText
        {
            get
            {
                var sb = new StringBuilder();
                if (ReleasedLicenseCount > 0)
                    sb.Append($"自动释放 {ReleasedLicenseCount} 个商业软件席位；");
                if (ClosedWorkOrderCount > 0)
                    sb.Append($"自动闭环 {ClosedWorkOrderCount} 个维修工单；");
                if (UpgradedParts.Count > 0)
                    sb.Append($"检测到 {UpgradedParts.Count} 件加装配件需核收/拆卸；");
                return sb.Length > 0 ? sb.ToString().TrimEnd('；') : "无额外级联项目";
            }
        }
    }
}
