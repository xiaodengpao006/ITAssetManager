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
            WHERE 1=1";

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
                Owner_Chinese_Name LIKE @search
                OR SW_No LIKE @search
                OR Host_Name LIKE @search
                OR Host_SN LIKE @search";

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
            FROM Assets_Master";

            return SqlHelper.ExecuteTable(sql);
        }
    }
}