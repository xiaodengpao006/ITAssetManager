using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 分布式边缘探针仓储层 (Edge Probe Data Access Layer)
    /// </summary>
    public class EdgeProbeRepository
    {
        private static bool _tableEnsured = false;
        private static readonly System.Threading.SemaphoreSlim _initLock = new(1, 1);

        public EdgeProbeRepository()
        {
            // 构造函数严禁执行任何阻塞式 I/O 或 .GetAwaiter().GetResult()，彻底避免 WPF UI 线程死锁
        }

        public async Task EnsureTablesAsync()
        {
            if (_tableEnsured) return;
            await _initLock.WaitAsync();
            try
            {
                if (_tableEnsured) return;
                string sql = """
                IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Edge_Probes')
                BEGIN
                    CREATE TABLE Edge_Probes (
                        Probe_ID NVARCHAR(64) PRIMARY KEY,
                        Name NVARCHAR(128) NOT NULL,
                        Site NVARCHAR(64) NOT NULL,
                        IP_Address NVARCHAR(64) NULL,
                        Covered_Subnets NVARCHAR(512) NULL,
                        Status NVARCHAR(32) NOT NULL DEFAULT '在线',
                        Last_Heartbeat DATETIME NOT NULL DEFAULT GETDATE(),
                        Discovered_Count INT NOT NULL DEFAULT 0,
                        Version NVARCHAR(32) NOT NULL DEFAULT '3.0-Edge',
                        Is_Active BIT NOT NULL DEFAULT 1,
                        Notes NVARCHAR(256) NULL
                    );
                END

                IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Edge_Probe_Tasks')
                BEGIN
                    CREATE TABLE Edge_Probe_Tasks (
                        Task_ID INT IDENTITY(1,1) PRIMARY KEY,
                        Probe_ID NVARCHAR(64) NOT NULL,
                        Target_Subnet NVARCHAR(128) NOT NULL,
                        Scan_Mode NVARCHAR(64) NOT NULL DEFAULT 'ARP+ICMP快速发现',
                        Status NVARCHAR(32) NOT NULL DEFAULT '待执行',
                        Created_At DATETIME NOT NULL DEFAULT GETDATE(),
                        Executed_At DATETIME NULL,
                        Result_Summary NVARCHAR(512) NULL
                    );
                END
                """;
                await SqlHelper.ExecuteNonQueryAsync(sql);
                _tableEnsured = true;
            }
            catch
            {
                _tableEnsured = true;
            }
            finally
            {
                _initLock.Release();
            }
        }

        public async Task<List<EdgeProbeNode>> GetAllProbesAsync()
        {
            await EnsureTablesAsync();
            var list = await QueryProbesInternalAsync();

            // 若首次无探针，自动播种示范边缘节点
            if (list.Count == 0)
            {
                await SeedEnterpriseProbesAsync();
                list = await QueryProbesInternalAsync();
            }

            return list;
        }

        private async Task<List<EdgeProbeNode>> QueryProbesInternalAsync()
        {
            string sql = "SELECT * FROM Edge_Probes ORDER BY Site, Name";
            return await SqlHelper.ExecuteReaderAsync(sql, reader => new EdgeProbeNode
            {
                ProbeId = reader["Probe_ID"]?.ToString() ?? "",
                Name = reader["Name"]?.ToString() ?? "",
                Site = reader["Site"]?.ToString() ?? "",
                IpAddress = reader["IP_Address"]?.ToString() ?? "",
                CoveredSubnets = reader["Covered_Subnets"]?.ToString() ?? "",
                Status = reader["Status"]?.ToString() ?? "离线",
                LastHeartbeat = reader["Last_Heartbeat"] == DBNull.Value ? DateTime.MinValue : Convert.ToDateTime(reader["Last_Heartbeat"]),
                DiscoveredEndpointsCount = reader["Discovered_Count"] == DBNull.Value ? 0 : Convert.ToInt32(reader["Discovered_Count"]),
                Version = reader["Version"]?.ToString() ?? "3.0-Edge",
                IsActive = reader["Is_Active"] != DBNull.Value && Convert.ToBoolean(reader["Is_Active"]),
                Notes = reader["Notes"]?.ToString() ?? ""
            });
        }

        public async Task<bool> UpsertHeartbeatAsync(EdgeProbeHeartbeatPayload payload)
        {
            await EnsureTablesAsync();
            string sql = """
            IF EXISTS (SELECT 1 FROM Edge_Probes WHERE Probe_ID = @id)
            BEGIN
                UPDATE Edge_Probes 
                SET Last_Heartbeat = GETDATE(),
                    IP_Address = @ip,
                    Covered_Subnets = @subnets,
                    Discovered_Count = @cnt,
                    Version = @ver,
                    Status = '在线'
                WHERE Probe_ID = @id;
            END
            ELSE
            BEGIN
                INSERT INTO Edge_Probes (Probe_ID, Name, Site, IP_Address, Covered_Subnets, Status, Last_Heartbeat, Discovered_Count, Version, Is_Active)
                VALUES (@id, @name, @site, @ip, @subnets, '在线', GETDATE(), @cnt, @ver, 1);
            END
            """;

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@id", payload.ProbeId),
                new SqlParameter("@name", string.IsNullOrWhiteSpace(payload.Name) ? payload.ProbeId : payload.Name),
                new SqlParameter("@site", string.IsNullOrWhiteSpace(payload.Site) ? "默认厂区" : payload.Site),
                new SqlParameter("@ip", payload.IpAddress),
                new SqlParameter("@subnets", payload.CoveredSubnets),
                new SqlParameter("@cnt", payload.DiscoveredCount),
                new SqlParameter("@ver", payload.Version));
            return rows > 0;
        }

        public async Task<int> CreateTaskAsync(string probeId, string subnet, string mode)
        {
            CurrentUser.EnsureAdmin("下发边缘探针任务");
            await EnsureTablesAsync();
            string sql = """
            INSERT INTO Edge_Probe_Tasks (Probe_ID, Target_Subnet, Scan_Mode, Status, Created_At)
            VALUES (@probeId, @subnet, @mode, '待执行', GETDATE());
            SELECT SCOPE_IDENTITY();
            """;
            object? res = await SqlHelper.ExecuteScalarAsync(sql,
                new SqlParameter("@probeId", probeId),
                new SqlParameter("@subnet", subnet),
                new SqlParameter("@mode", mode));
            return res != null && res != DBNull.Value ? Convert.ToInt32(res) : 0;
        }

        public async Task<List<EdgeProbeTask>> GetPendingTasksAsync(string probeId)
        {
            await EnsureTablesAsync();
            string sql = "SELECT * FROM Edge_Probe_Tasks WHERE Probe_ID = @id AND Status = '待执行' ORDER BY Task_ID ASC";
            return await SqlHelper.ExecuteReaderAsync(sql, reader => new EdgeProbeTask
            {
                TaskId = Convert.ToInt32(reader["Task_ID"]),
                ProbeId = reader["Probe_ID"]?.ToString() ?? "",
                TargetSubnet = reader["Target_Subnet"]?.ToString() ?? "",
                ScanMode = reader["Scan_Mode"]?.ToString() ?? "",
                Status = reader["Status"]?.ToString() ?? "",
                CreatedAt = Convert.ToDateTime(reader["Created_At"])
            }, new SqlParameter("@id", probeId));
        }

        public async Task<bool> CompleteTaskAsync(int taskId, string summary)
        {
            await EnsureTablesAsync();
            string sql = """
            UPDATE Edge_Probe_Tasks
            SET Status = '已完成', Executed_At = GETDATE(), Result_Summary = @summary
            WHERE Task_ID = @taskId;
            """;
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@summary", summary));
            return rows > 0;
        }

        private async Task SeedEnterpriseProbesAsync()
        {
            var seed = new List<EdgeProbeHeartbeatPayload>
            {
                new() { ProbeId = "probe-east-plant1", Name = "华东一厂·核心制造网探针", Site = "华东生产基地", IpAddress = "10.10.1.5", CoveredSubnets = "10.10.1.0/24; 10.10.2.0/24", DiscoveredCount = 142 },
                new() { ProbeId = "probe-south-mes", Name = "华南基地·MES隔离区探针", Site = "华南研发中心", IpAddress = "192.168.10.10", CoveredSubnets = "192.168.10.0/24; 192.168.20.0/24", DiscoveredCount = 88 },
                new() { ProbeId = "probe-cloud-vpc", Name = "海外云端·AWS混合云VPC探针", Site = "美西数据中心", IpAddress = "172.16.0.2", CoveredSubnets = "172.16.0.0/16", DiscoveredCount = 35 }
            };

            foreach (var p in seed)
            {
                await UpsertHeartbeatAsync(p);
            }
        }
    }
}
