using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// CMDB 配置项关联数据访问层 (CI Relationship Repository)
    /// </summary>
    public class CiRelationshipRepository
    {
        private static bool _tableEnsured = false;
        private static readonly System.Threading.SemaphoreSlim _initLock = new(1, 1);

        public CiRelationshipRepository()
        {
            // 构造函数严禁执行任何阻塞式 I/O 或 .GetAwaiter().GetResult()，彻底避免 WPF UI 线程死锁
        }

        public async Task EnsureTableAsync()
        {
            if (_tableEnsured) return;
            await _initLock.WaitAsync();
            try
            {
                if (_tableEnsured) return;
                string sql = """
                IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CI_Relationships')
                BEGIN
                    CREATE TABLE CI_Relationships (
                        Relation_ID INT IDENTITY(1,1) PRIMARY KEY,
                        Source_SwNo NVARCHAR(64) NOT NULL,
                        Target_SwNo NVARCHAR(64) NOT NULL,
                        Relation_Type NVARCHAR(32) NOT NULL DEFAULT 'RunsOn',
                        Description NVARCHAR(256) NULL,
                        Impact_Weight INT NOT NULL DEFAULT 5,
                        Created_At DATETIME NOT NULL DEFAULT GETDATE(),
                        Created_By NVARCHAR(64) NOT NULL DEFAULT 'Admin'
                    );
                    CREATE INDEX IX_CI_Relationships_Source ON CI_Relationships(Source_SwNo);
                    CREATE INDEX IX_CI_Relationships_Target ON CI_Relationships(Target_SwNo);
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

        public async Task<List<CiRelationship>> GetAllRelationshipsAsync()
        {
            await EnsureTableAsync();
            var list = await QueryRelationshipsInternalAsync();

            if (list.Count == 0)
            {
                await SeedEnterpriseRelationshipsAsync();
                list = await QueryRelationshipsInternalAsync();
            }

            return list;
        }

        private async Task<List<CiRelationship>> QueryRelationshipsInternalAsync()
        {
            string sql = """
            SELECT r.*, 
                   s.Host_Name AS SourceHost, s.Device_Type AS SourceType, s.Asset_Name AS SourceName, s.Department AS SourceDept, s.Owner_Chinese_Name AS SourceOwner,
                   t.Host_Name AS TargetHost, t.Device_Type AS TargetType, t.Asset_Name AS TargetName, t.Department AS TargetDept, t.Owner_Chinese_Name AS TargetOwner
            FROM CI_Relationships r
            LEFT JOIN Assets_Master s ON r.Source_SwNo = s.SW_No
            LEFT JOIN Assets_Master t ON r.Target_SwNo = t.SW_No
            ORDER BY r.Relation_ID DESC;
            """;

            return await SqlHelper.ExecuteReaderAsync(sql, reader => new CiRelationship
            {
                RelationId = Convert.ToInt32(reader["Relation_ID"]),
                SourceSwNo = reader["Source_SwNo"]?.ToString() ?? "",
                TargetSwNo = reader["Target_SwNo"]?.ToString() ?? "",
                RelationType = reader["Relation_Type"]?.ToString() ?? "RunsOn",
                Description = reader["Description"]?.ToString() ?? "",
                ImpactWeight = reader["Impact_Weight"] == DBNull.Value ? 5 : Convert.ToInt32(reader["Impact_Weight"]),
                CreatedAt = Convert.ToDateTime(reader["Created_At"]),
                CreatedBy = reader["Created_By"]?.ToString() ?? "Admin",
                SourceName = !string.IsNullOrWhiteSpace(reader["SourceHost"]?.ToString()) ? reader["SourceHost"]!.ToString()! : reader["Source_SwNo"]?.ToString() ?? "",
                TargetName = !string.IsNullOrWhiteSpace(reader["TargetHost"]?.ToString()) ? reader["TargetHost"]!.ToString()! : reader["Target_SwNo"]?.ToString() ?? "",
                SourceType = reader["SourceType"]?.ToString() ?? "设备",
                TargetType = reader["TargetType"]?.ToString() ?? "设备",
                SourceDept = reader["SourceDept"]?.ToString() ?? "",
                TargetDept = reader["TargetDept"]?.ToString() ?? "",
                SourceOwner = reader["SourceOwner"]?.ToString() ?? "",
                TargetOwner = reader["TargetOwner"]?.ToString() ?? ""
            });
        }

        public async Task<bool> AddRelationshipAsync(CiRelationship rel)
        {
            CurrentUser.EnsureCanEdit("新增资产拓扑关系");
            await EnsureTableAsync();
            string sql = """
            INSERT INTO CI_Relationships (Source_SwNo, Target_SwNo, Relation_Type, Description, Impact_Weight, Created_At, Created_By)
            VALUES (@src, @tgt, @type, @desc, @weight, GETDATE(), @by);
            """;
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@src", rel.SourceSwNo),
                new SqlParameter("@tgt", rel.TargetSwNo),
                new SqlParameter("@type", rel.RelationType),
                new SqlParameter("@desc", rel.Description),
                new SqlParameter("@weight", rel.ImpactWeight),
                new SqlParameter("@by", rel.CreatedBy));
            return rows > 0;
        }

        public async Task<bool> DeleteRelationshipAsync(int relationId)
        {
            CurrentUser.EnsureCanEdit("删除资产拓扑关系");
            await EnsureTableAsync();
            string sql = "DELETE FROM CI_Relationships WHERE Relation_ID = @id";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@id", relationId));
            return rows > 0;
        }

        private async Task SeedEnterpriseRelationshipsAsync()
        {
            if (!CurrentUser.CanEditAssets) return;
            try
            {
                // 获取当前已有的前几个资产编号做关联种子
                string sqlGetAssets = "SELECT TOP 5 SW_No, Host_Name FROM Assets_Master ORDER BY SW_No ASC";
                var assets = await SqlHelper.ExecuteReaderAsync(sqlGetAssets, r => (SwNo: r["SW_No"]?.ToString() ?? "", Host: r["Host_Name"]?.ToString() ?? ""));
                if (assets.Count >= 2)
                {
                    await AddRelationshipAsync(new CiRelationship
                    {
                        SourceSwNo = assets[0].SwNo,
                        TargetSwNo = assets[1].SwNo,
                        RelationType = "ConnectedTo",
                        Description = "千兆汇聚上行物理链路接入",
                        ImpactWeight = 8
                    });

                    if (assets.Count >= 3)
                    {
                        await AddRelationshipAsync(new CiRelationship
                        {
                            SourceSwNo = assets[1].SwNo,
                            TargetSwNo = assets[2].SwNo,
                            RelationType = "RunsOn",
                            Description = "VMware ESXi 虚拟化宿主机承载",
                            ImpactWeight = 9
                        });
                    }
                }
            }
            catch
            {
                // 忽略播种错误
            }
        }
    }
}
