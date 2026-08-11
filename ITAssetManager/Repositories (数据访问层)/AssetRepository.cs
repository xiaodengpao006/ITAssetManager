using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// 资产数据访问层：专门负责与数据库打交道，将 SQL 语句与 UI 界面解耦
    /// </summary>
    public class AssetRepository
    {
        /// <summary>
        /// 1. 获取主界面过滤后的资产台账数据（支持厂区、部门、类型、状态筛选及多字段万能模糊搜索）
        /// </summary>
        public DataTable GetFilteredAssets(string site, string dept, string deviceType, string status, bool? showRetired, string searchKey)
        {
            string sql = @"
            SELECT 
                SW_No AS '资产编号', 
                Owner_Chinese_Name AS '姓名', 
                Department AS '使用部门', 
                Host_Name AS '主机名', 
                STATUS AS '状态', 
                Device_Type AS '设备类型', 
                Site AS '厂区', 
                Brand AS '品牌', 
                Model AS '型号',
                [Host_SN] AS '序列号', 
                Processor AS '处理器', 
                RAM AS '内存', 
                Hard_disk AS '硬盘', 
                OS AS '操作系统', 
                Antivirus AS '防毒软件', 
                Buy_Date AS '购买日期', 
                UpdatedAt AS '最后修改时间'
            FROM Assets_Master 
            WHERE 1=1 AND (IsDeleted IS NULL OR IsDeleted = 0)";

            List<SqlParameter> paramList = new List<SqlParameter>();

            // 厂区筛选
            if (!string.IsNullOrEmpty(site) && site != "全部厂区")
            {
                sql += " AND Site = @site";
                paramList.Add(new SqlParameter("@site", site));
            }

            // 部门筛选
            if (!string.IsNullOrEmpty(dept) && dept != "全部部门")
            {
                sql += " AND Department = @dept";
                paramList.Add(new SqlParameter("@dept", dept));
            }

            // 设备类型筛选
            if (!string.IsNullOrEmpty(deviceType) && deviceType != "全部类型")
            {
                sql += " AND Device_Type = @devType";
                paramList.Add(new SqlParameter("@devType", deviceType));
            }

            // 状态筛选
            if (!string.IsNullOrEmpty(status) && status != "全部状态")
            {
                sql += " AND STATUS = @status";
                paramList.Add(new SqlParameter("@status", status));
            }
            else if (showRetired.HasValue && showRetired.Value == false)
            {
                sql += " AND STATUS != 'Retired' AND STATUS != '报废'";
            }

            // 🌟 核心优化：全局多字段万能模糊搜索（自动处理首尾空格与默认占位词）
            if (!string.IsNullOrWhiteSpace(searchKey) && searchKey != "输入姓名" && searchKey != "搜索")
            {
                string cleanKey = searchKey.Trim();
                sql += @" AND (
                    Owner_Chinese_Name LIKE @search 
                    OR SW_No LIKE @search 
                    OR Host_Name LIKE @search 
                    OR Host_SN LIKE @search 
                    OR Brand LIKE @search 
                    OR Model LIKE @search
                )";
                paramList.Add(new SqlParameter("@search", "%" + cleanKey + "%"));
            }

            return SqlHelper.ExecuteTable(sql, paramList.ToArray());
        }

        /// <summary>
        /// 2. 快捷模糊检索（用于点击按钮单独搜索，支持姓名、编号、主机名、SN码）
        /// </summary>
        public DataTable GetAssetsByName(string searchKeyword)
        {
            if (string.IsNullOrWhiteSpace(searchKeyword))
            {
                return new DataTable();
            }

            string cleanKey = searchKeyword.Trim();

            string sql = @"
            SELECT 
                SW_No AS '资产编号', 
                Site AS '厂区', 
                Device_Type AS '设备类型', 
                Brand AS '品牌', 
                [Host_SN] AS '序列号', 
                Processor AS '处理器', 
                RAM AS '内存', 
                Hard_disk AS '硬盘', 
                OS AS '操作系统', 
                Buy_Date AS '购买日期',
                Owner_Chinese_Name AS '姓名', 
                STATUS AS '状态' 
            FROM Assets_Master 
            WHERE 
                (IsDeleted IS NULL OR IsDeleted = 0)
                AND (
                Owner_Chinese_Name LIKE @search
                OR SW_No LIKE @search
                OR Host_Name LIKE @search
                OR Host_SN LIKE @search)";

            return SqlHelper.ExecuteTable(sql, new SqlParameter("@search", "%" + cleanKey + "%"));
        }

        /// <summary>
        /// 3. 获取顶部的 KPI 统计卡片数据
        /// </summary>
        public DataTable GetKpiStatistics()
        {
            string sql = @"
            SELECT 
                COUNT(*) AS Total,
                ISNULL(SUM(CASE WHEN STATUS IN ('In Use', '在使用') THEN 1 ELSE 0 END), 0) AS InUseCount,
                ISNULL(SUM(CASE WHEN STATUS IN ('In Stock', '闲置', '库存') THEN 1 ELSE 0 END), 0) AS InStockCount,
                ISNULL(SUM(CASE WHEN STATUS IN ('Spare', '备用') THEN 1 ELSE 0 END), 0) AS SpareCount,
                ISNULL(SUM(CASE WHEN STATUS IN ('Retired', '报废') THEN 1 ELSE 0 END), 0) AS RetiredCount
            FROM Assets_Master
            WHERE IsDeleted IS NULL OR IsDeleted = 0";

            return SqlHelper.ExecuteTable(sql);
        }

        /// <summary>
        /// 4. 数据库结构自动迁移：为 Assets_Master 补齐回收站所需的 IsDeleted / DeletedAt 列
        /// </summary>
        public bool EnsureSchema()
        {
            try
            {
                // 一次查询同时检查两个列是否存在，减少往返
                DataTable colCheck = SqlHelper.ExecuteTable(
                    @"SELECT
                        ISNULL(SUM(CASE WHEN name = 'IsDeleted' THEN 1 ELSE 0 END), 0) AS HasIsDeleted,
                        ISNULL(SUM(CASE WHEN name = 'DeletedAt' THEN 1 ELSE 0 END), 0) AS HasDeletedAt
                      FROM sys.columns
                      WHERE object_id = OBJECT_ID('Assets_Master') AND name IN ('IsDeleted', 'DeletedAt')");

                bool hasIsDeleted = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasIsDeleted"]) > 0;
                bool hasDeletedAt = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasDeletedAt"]) > 0;

                if (!hasIsDeleted)
                {
                    SqlHelper.ExecuteNonQuery(
                        "ALTER TABLE Assets_Master ADD IsDeleted INT NOT NULL CONSTRAINT DF_Assets_Master_IsDeleted DEFAULT(0)");
                }

                if (!hasDeletedAt)
                {
                    SqlHelper.ExecuteNonQuery("ALTER TABLE Assets_Master ADD DeletedAt DATETIME NULL");
                }

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("数据库结构迁移失败：" + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 5. 软删除：把设备移入回收站（列表与 KPI 不再显示，可在回收站恢复或彻底删除）
        /// </summary>
        public int SoftDeleteAsset(string swNo)
        {
            string sql = @"UPDATE Assets_Master 
                           SET IsDeleted = 1, DeletedAt = GETDATE(), UpdatedAt = GETDATE()
                           WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)";
            return SqlHelper.ExecuteNonQuery(sql, new SqlParameter("@swNo", swNo));
        }

        /// <summary>
        /// 6. 从回收站恢复设备
        /// </summary>
        public int RestoreAsset(string swNo)
        {
            string sql = @"UPDATE Assets_Master 
                           SET IsDeleted = 0, DeletedAt = NULL, UpdatedAt = GETDATE()
                           WHERE SW_No = @swNo AND IsDeleted = 1";
            return SqlHelper.ExecuteNonQuery(sql, new SqlParameter("@swNo", swNo));
        }

        /// <summary>
        /// 7. 彻底删除：先清理该设备的日志，再从主表物理删除（仅回收站内允许，事务保证原子性）
        /// </summary>
        public int PurgeAsset(string swNo)
        {
            return SqlHelper.ExecuteInTransaction(
                ("DELETE FROM Asset_Logs WHERE SW_No = @swNo", new[] { new SqlParameter("@swNo", swNo) }),
                ("DELETE FROM Assets_Master WHERE SW_No = @swNo AND IsDeleted = 1", new[] { new SqlParameter("@swNo", swNo) }));
        }

        /// <summary>
        /// 8. 回收站列表：查询所有已软删除的设备
        /// </summary>
        public DataTable GetRecycleBinAssets()
        {
            string sql = @"
            SELECT 
                SW_No AS '资产编号', 
                Owner_Chinese_Name AS '姓名', 
                Department AS '使用部门', 
                Host_Name AS '主机名', 
                STATUS AS '状态', 
                Device_Type AS '设备类型', 
                Site AS '厂区', 
                Brand AS '品牌', 
                Model AS '型号',
                DeletedAt AS '删除时间'
            FROM Assets_Master 
            WHERE IsDeleted = 1
            ORDER BY DeletedAt DESC";

            return SqlHelper.ExecuteTable(sql);
        }

        /// <summary>
        /// 9. 图表分析：按指定维度统计资产分布（dimension：状态 / 部门 / 类型 / 厂区）
        /// </summary>
        public DataTable GetDashboardData(string dimension)
        {
            string groupExpr;
            switch (dimension)
            {
                case "部门":
                    groupExpr = "ISNULL(NULLIF(Department, ''), '未分配')";
                    break;
                case "类型":
                    groupExpr = "ISNULL(NULLIF(Device_Type, ''), '未分类')";
                    break;
                case "厂区":
                    groupExpr = "ISNULL(NULLIF(Site, ''), '未分配')";
                    break;
                default:
                    groupExpr = "STATUS";
                    break;
            }

            string sql = $@"
                SELECT {groupExpr} AS Label, COUNT(*) AS Cnt 
                FROM Assets_Master 
                WHERE (IsDeleted IS NULL OR IsDeleted = 0)
                GROUP BY {groupExpr}
                ORDER BY Cnt DESC";

            return SqlHelper.ExecuteTable(sql);
        }
        /// <summary>
        /// 10. 获取指定列的去重选项（用于动态填充筛选下拉框，解决硬编码列表不完整问题）
        /// </summary>
        public DataTable GetDistinctOptions(string column)
        {
            // 白名单映射，column 不可来自用户输入，杜绝 SQL 注入
            string safeColumn = column switch
            {
                "Site" => "Site",
                "Department" => "Department",
                "Device_Type" => "Device_Type",
                "STATUS" => "STATUS",
                _ => throw new ArgumentException("不支持的筛选列：" + column)
            };

            string sql = $@"
                SELECT DISTINCT {safeColumn} AS OptionValue
                FROM Assets_Master
                WHERE (IsDeleted IS NULL OR IsDeleted = 0)
                  AND {safeColumn} IS NOT NULL
                  AND LTRIM(RTRIM(CONVERT(NVARCHAR(200), {safeColumn}))) <> ''
                ORDER BY {safeColumn}";

            return SqlHelper.ExecuteTable(sql);
        }
    }
}