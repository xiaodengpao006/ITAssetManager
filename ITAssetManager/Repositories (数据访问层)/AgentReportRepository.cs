using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// Agent 上报记录（Agent_Reports 暂存表）：GPO 登录脚本触发的客户端 Agent 采集后，
    /// 经 HTTP API 回传的原始 JSON。已知资产由接收服务自动刷新台账，
    /// 未知机器留待 WPF Agent 控制台人工审核入库。
    /// </summary>
    public class AgentReport
    {
        public long ReportId { get; set; }
        public string HostName { get; set; } = string.Empty;
        public string HostSN { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;

        /// <summary>原始采集 JSON（与 MachineDiscoveryResult 序列化结构对齐）</summary>
        public string Payload { get; set; } = string.Empty;

        /// <summary>上报来源 IP（服务端取连接地址）</summary>
        public string SourceIp { get; set; } = string.Empty;

        public DateTime ReceivedAt { get; set; }
        public bool Ingested { get; set; }
        public DateTime? IngestedAt { get; set; }
        public string IngestedBy { get; set; } = string.Empty;

        /// <summary>控制台表格勾选标记（入台账用；与 MachineDiscoveryResult.IsSelected 同一约定）</summary>
        public bool IsSelected { get; set; }

        /// <summary>关联台账资产编号（控制台加载时批量解析填充；空 = 台账中无此机器，待入库）</summary>
        public string MatchedSwNo { get; set; } = string.Empty;

        /// <summary>状态列：已入库（谁入的）/ 已知资产（台账已有，自动刷新中）/ 待入库（新机器待审核）</summary>
        public string StatusText => Ingested
            ? "已入库" + (string.IsNullOrEmpty(IngestedBy) ? string.Empty : " · " + IngestedBy)
            : (string.IsNullOrEmpty(MatchedSwNo) ? "待入库" : $"已知资产 · {MatchedSwNo}");

        /// <summary>可勾选入台账：仅未入库且台账中尚无此机器的记录</summary>
        public bool CanIngest => !Ingested && string.IsNullOrEmpty(MatchedSwNo);
    }

    /// <summary>
    /// Agent 上报暂存表数据访问：写入上报、查询最近/待入库记录、匹配台账、标记已入库。
    /// </summary>
    public class AgentReportRepository
    {
        // ==================== 写入 ====================

        /// <summary>写入一条 Agent 上报（接收服务端调用；Received_At 由库默认值填充）</summary>
        public async Task<bool> InsertReportAsync(string hostName, string hostSn, string ipAddress, string payload, string sourceIp)
        {
            string sql = @"
                INSERT INTO Agent_Reports (Host_Name, Host_SN, Ip_Address, Payload, Source_IP)
                VALUES (@hostName, @hostSn, @ipAddress, @payload, @sourceIp)";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@hostName", Truncate(hostName, 100)),
                new SqlParameter("@hostSn", Truncate(hostSn, 100)),
                new SqlParameter("@ipAddress", Truncate(ipAddress, 200)),
                new SqlParameter("@payload", payload ?? string.Empty),
                new SqlParameter("@sourceIp", Truncate(sourceIp, 50)));
            return rows > 0;
        }

        // ==================== 查询 ====================

        /// <summary>最近上报记录（按接收时间倒序）</summary>
        public async Task<List<AgentReport>> GetRecentReportsAsync(int limit = 200)
        {
            string sql = $@"
                SELECT TOP {Math.Clamp(limit, 1, 1000)} *
                FROM Agent_Reports
                ORDER BY Received_At DESC";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql);
            List<AgentReport> list = new List<AgentReport>();
            foreach (DataRow row in dt.Rows) list.Add(Map(row));
            return list;
        }

        /// <summary>待审核记录：未入库且台账中无对应机器（序列号/主机名均未命中）的上报，每台只取最新一条</summary>
        public async Task<List<AgentReport>> GetPendingReportsAsync(int limit = 200)
        {
            string sql = $@"
                SELECT TOP {Math.Clamp(limit, 1, 1000)} r.*
                FROM Agent_Reports r
                CROSS APPLY (
                    SELECT MAX(r2.Report_ID) AS MaxId
                    FROM Agent_Reports r2
                    WHERE r2.Ingested = 0
                      AND ISNULL(r2.Host_SN, '') = ISNULL(r.Host_SN, '')
                      AND ISNULL(r2.Host_Name, '') = ISNULL(r.Host_Name, '')
                ) latest
                WHERE r.Ingested = 0
                  AND r.Report_ID = latest.MaxId
                  AND NOT EXISTS (
                      SELECT 1 FROM Assets_Master a
                      WHERE (a.IsDeleted IS NULL OR a.IsDeleted = 0)
                        AND (
                            (ISNULL(r.Host_SN, '') <> '' AND a.Host_SN = r.Host_SN)
                            OR (ISNULL(r.Host_SN, '') = '' AND ISNULL(r.Host_Name, '') <> '' AND a.Host_Name = r.Host_Name)
                        )
                  )
                ORDER BY r.Received_At DESC";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql);
            List<AgentReport> list = new List<AgentReport>();
            foreach (DataRow row in dt.Rows) list.Add(Map(row));
            return list;
        }

        /// <summary>
        /// 按机器身份匹配台账资产编号：序列号优先，其次主机名（与 MachineDiscoveryResult.MachineKey 优先级一致）；
        /// 未命中返回 null。
        /// </summary>
        public async Task<string?> GetKnownSwNoByHostKeyAsync(string hostSn, string hostName)
        {
            string sql = @"
                SELECT TOP 1 SW_No FROM Assets_Master
                WHERE (IsDeleted IS NULL OR IsDeleted = 0)
                  AND (
                    (@hostSn <> '' AND Host_SN = @hostSn)
                    OR (@hostSn = '' AND @hostName <> '' AND Host_Name = @hostName)
                  )";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@hostSn", hostSn ?? string.Empty),
                new SqlParameter("@hostName", hostName ?? string.Empty));
            return dt.Rows.Count > 0 ? dt.Rows[0]["SW_No"]?.ToString() : null;
        }

        // ==================== 状态更新 ====================

        /// <summary>标记上报记录已入台账（WPF 控制台人工入库后调用）</summary>
        public async Task MarkIngestedAsync(long reportId, string operatorName)
        {
            string sql = @"
                UPDATE Agent_Reports
                SET Ingested = 1, Ingested_At = GETDATE(), Ingested_By = @operatorName
                WHERE Report_ID = @reportId";
            await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@reportId", reportId),
                new SqlParameter("@operatorName", operatorName ?? string.Empty));
        }

        /// <summary>刷新台账资产的 Agent 最近上报时间（心跳）；软删除资产不刷新</summary>
        public async Task TouchAssetAgentSeenAsync(string swNo)
        {
            string sql = @"
                UPDATE Assets_Master
                SET Agent_LastSeen = GETDATE()
                WHERE SW_No = @swNo
                  AND (IsDeleted IS NULL OR IsDeleted = 0)";
            await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@swNo", swNo));
        }

        // ==================== 映射 ====================

        private static AgentReport Map(DataRow row)
        {
            return new AgentReport
            {
                ReportId = Convert.ToInt64(row["Report_ID"]),
                HostName = row["Host_Name"]?.ToString() ?? string.Empty,
                HostSN = row["Host_SN"]?.ToString() ?? string.Empty,
                IpAddress = row["Ip_Address"]?.ToString() ?? string.Empty,
                Payload = row["Payload"]?.ToString() ?? string.Empty,
                SourceIp = row["Source_IP"]?.ToString() ?? string.Empty,
                ReceivedAt = row["Received_At"] is DBNull ? DateTime.MinValue : Convert.ToDateTime(row["Received_At"]),
                Ingested = row["Ingested"] is not DBNull && Convert.ToBoolean(row["Ingested"]),
                IngestedAt = row["Ingested_At"] is DBNull ? null : Convert.ToDateTime(row["Ingested_At"]),
                IngestedBy = row["Ingested_By"]?.ToString() ?? string.Empty
            };
        }

        /// <summary>按列宽截断（防止采集值超长导致 SQL 截断异常）</summary>
        private static string Truncate(string? value, int maxLength)
        {
            string s = value ?? string.Empty;
            return s.Length <= maxLength ? s : s.Substring(0, maxLength);
        }
    }
}
