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
        /// <summary>
        /// 获取过滤后的强类型资产对象列表
        /// </summary>
        public async Task<List<Asset>> GetFilteredAssetListAsync(string site, string dept, string deviceType, string status, bool? showRetired, string searchKey)
        {
            DataTable dt = await Task.Run(() => GetFilteredAssets(site, dept, deviceType, status, showRetired, searchKey));

            List<Asset> list = new List<Asset>();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new Asset
                {
                    SwNo = row["资产编号"]?.ToString() ?? string.Empty,
                    OwnerName = row["姓名"]?.ToString() ?? string.Empty,
                    Department = row["使用部门"]?.ToString() ?? string.Empty,
                    HostName = row["主机名"]?.ToString() ?? string.Empty,
                    Status = row["状态"]?.ToString() ?? string.Empty,
                    DeviceType = row["设备类型"]?.ToString() ?? string.Empty,
                    Site = row["厂区"]?.ToString() ?? string.Empty,
                    Brand = row["品牌"]?.ToString() ?? string.Empty,
                    Model = row["型号"]?.ToString() ?? string.Empty,
                    HostSN = row["序列号"]?.ToString() ?? string.Empty,
                    Processor = row["处理器"]?.ToString() ?? string.Empty,
                    RAM = row["内存"]?.ToString() ?? string.Empty,
                    HardDisk = row["硬盘"]?.ToString() ?? string.Empty,
                    OS = row["操作系统"]?.ToString() ?? string.Empty,
                    Antivirus = row["防毒软件"]?.ToString() ?? string.Empty,
                    BuyDate = row["购买日期"]?.ToString() ?? string.Empty,
                    UpdatedAt = row["最后修改时间"] == DBNull.Value ? null : Convert.ToDateTime(row["最后修改时间"])
                });
            }
            return list;
        }

        /// <summary>
        /// 1.5 报废设备：把状态更新为 Retired，并记录操作日志
        /// </summary>
        public async Task<bool> RetireAssetAsync(string swNo, string operatorName)
        {
            string sql = "UPDATE Assets_Master SET STATUS = 'Retired' WHERE SW_No = @swNo";
            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(sql, new SqlParameter("@swNo", swNo)));

            if (rows > 0)
            {
                await Task.Run(() => SqlHelper.WriteLog(swNo, "设备报废", "管理员办理设备报废操作", operatorName));
                return true;
            }
            return false;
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
        /// <summary>
        /// 办理设备转移事务：记录转移日志并更新资产主表
        /// </summary>
        public async Task<bool> TransferAssetAsync(
            string swNo, string hostName,
            string fromOwner, string fromEmpNo, string fromDept, DateTime fromDate,
            string toOwner, string toEmpNo, string toTitle, string toDept, DateTime toDate,
            string remark, string operatorName)
        {
            string batchSql = @"
        BEGIN TRANSACTION;
        BEGIN TRY
            INSERT INTO Assets_Transfer_Logs 
            (SW_No, Host_Name, From_Owner, From_EmpNo, From_Dept, From_Date, To_Owner, To_EmpNo, To_Title, To_Dept, To_Date, Remark)
            VALUES 
            (@swNo, @hostName, @fromOwner, @fromEmpNo, @fromDept, @fromDate, @toOwner, @toEmpNo, @toTitle, @toDept, @toDate, @remark);

            UPDATE Assets_Master 
            SET Owner_Chinese_Name = @toOwner, 
                Department = @toDept, 
                UpdatedAt = GETDATE() 
            WHERE SW_No = @swNo;

            COMMIT TRANSACTION;
        END TRY
        BEGIN CATCH
            ROLLBACK TRANSACTION;
            THROW;
        END CATCH;";

            SqlParameter[] parameters = new SqlParameter[]
            {
        new SqlParameter("@swNo", swNo),
        new SqlParameter("@hostName", hostName),
        new SqlParameter("@fromOwner", fromOwner),
        new SqlParameter("@fromEmpNo", fromEmpNo),
        new SqlParameter("@fromDept", fromDept),
        new SqlParameter("@fromDate", fromDate),
        new SqlParameter("@toOwner", toOwner),
        new SqlParameter("@toEmpNo", toEmpNo),
        new SqlParameter("@toTitle", toTitle),
        new SqlParameter("@toDept", toDept),
        new SqlParameter("@toDate", toDate),
        new SqlParameter("@remark", remark)
            };

            // 事务前先确认设备存在且未被软删除，避免"日志已落库却因 UPDATE 影响 0 行而返回失败"的数据不一致
            DataTable existCheck = await Task.Run(() => SqlHelper.ExecuteTable(
                "SELECT COUNT(*) AS Cnt FROM Assets_Master WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)",
                new SqlParameter("@swNo", swNo)));
            if (existCheck.Rows.Count == 0 || Convert.ToInt32(existCheck.Rows[0]["Cnt"]) == 0)
            {
                return false;
            }

            // 事务成功提交即视为转移成功；若执行抛异常，事务会回滚并抛出异常。
            await Task.Run(() => SqlHelper.ExecuteNonQuery(batchSql, parameters));
            string logDetails = $"【设备转移】转出人:[{fromOwner}]({fromDept}) -> 接收人:[{toOwner}]({toDept})";
            await Task.Run(() => SqlHelper.WriteLog(swNo, "设备转移", logDetails, operatorName));
            return true;
        }
        /// <summary>
        /// 根据资产编号获取单条设备完整实体对象（强类型）
        /// </summary>
        public async Task<Asset?> GetAssetBySwNoAsync(string swNo)
        {
            string sql = "SELECT * FROM Assets_Master WHERE SW_No = @swNo";
            DataTable dt = await Task.Run(() => SqlHelper.ExecuteTable(sql, new SqlParameter("@swNo", swNo)));

            if (dt == null || dt.Rows.Count == 0) return null;

            DataRow row = dt.Rows[0];
            return new Asset
            {
                SwNo = row["SW_No"]?.ToString() ?? string.Empty,
                Site = row["Site"]?.ToString() ?? string.Empty,
                Department = row["Department"]?.ToString() ?? string.Empty,
                DeviceType = row["Device_Type"]?.ToString() ?? string.Empty,
                Brand = row["Brand"]?.ToString() ?? string.Empty,
                Model = row["Model"]?.ToString() ?? string.Empty,
                HostSN = row["Host_SN"]?.ToString() ?? string.Empty,
                HostName = row["Host_Name"]?.ToString() ?? string.Empty,
                Processor = row["Processor"]?.ToString() ?? string.Empty,
                RAM = row["RAM"]?.ToString() ?? string.Empty,
                HardDisk = row["Hard_disk"]?.ToString() ?? string.Empty,
                OS = row["OS"]?.ToString() ?? string.Empty,
                Antivirus = row["Antivirus"]?.ToString() ?? string.Empty,
                OwnerName = row["Owner_Chinese_Name"]?.ToString() ?? string.Empty,
                Status = row["STATUS"]?.ToString() ?? string.Empty,
                BuyDate = row["Buy_Date"]?.ToString() ?? string.Empty,
                UpdatedAt = row["UpdatedAt"] == DBNull.Value ? null : Convert.ToDateTime(row["UpdatedAt"])
            };
        }

        /// <summary>
        /// 接收强类型 Asset 实体进行更新
        /// </summary>
        public async Task<bool> UpdateAssetAsync(Asset asset, string logDetails, string operatorName)
        {
            string sql = @"
                UPDATE Assets_Master 
                SET Site = @site, 
                    Department = @department,
                    Device_Type = @deviceType, 
                    Brand = @brand,
                    Model = @model,
                    Owner_Chinese_Name = @ownerCN, 
                    [Host_SN] = @hostSN, 
                    Host_Name = @hostName,
                    Processor = @cpu, 
                    RAM = @ram, 
                    Hard_disk = @disk, 
                    OS = @os, 
                    Antivirus = @antivirus,
                    STATUS = @status,
                    UpdatedAt = GETDATE()
                WHERE SW_No = @swNo";

            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@swNo", asset.SwNo),
                new SqlParameter("@site", asset.Site),
                new SqlParameter("@department", asset.Department),
                new SqlParameter("@deviceType", asset.DeviceType),
                new SqlParameter("@brand", asset.Brand),
                new SqlParameter("@model", asset.Model),
                new SqlParameter("@ownerCN", asset.OwnerName),
                new SqlParameter("@hostSN", asset.HostSN),
                new SqlParameter("@hostName", asset.HostName),
                new SqlParameter("@cpu", asset.Processor),
                new SqlParameter("@ram", asset.RAM),
                new SqlParameter("@disk", asset.HardDisk),
                new SqlParameter("@os", asset.OS),
                new SqlParameter("@antivirus", asset.Antivirus),
                new SqlParameter("@status", asset.Status)
            };

            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(sql, parameters));
            if (rows > 0)
            {
                await Task.Run(() => SqlHelper.WriteLog(asset.SwNo, "修改设备", logDetails, operatorName));
                return true;
            }
            return false;
        }

        /// <summary>
        /// 获取资产标签卡片数据（二维码/打印用）
        /// </summary>
        public async Task<DataRow?> GetAssetLabelAsync(string swNo)
        {
            string sql = "SELECT SW_No, Model, Brand, [Host_SN], Host_Name, Owner_Chinese_Name, Department, Site, STATUS FROM Assets_Master WHERE SW_No = @swNo";
            DataTable dt = await Task.Run(() => SqlHelper.ExecuteTable(sql, new SqlParameter("@swNo", swNo)));

            if (dt == null || dt.Rows.Count == 0) return null;
            return dt.Rows[0];
        }
        /// <summary>
        /// 新增单台设备并记录日志
        /// </summary>
        public async Task<bool> AddAssetAsync(
            string swNo, string site, string dept, string deviceType, string brand, string model,
            string ownerCN, string hostSN, string hostName, string cpu, string ram,
            string disk, string os, string antivirus, string buyDate, string status, string operatorName)
        {
            string sql = @"
                INSERT INTO Assets_Master 
                (SW_No, Site, Department, Device_Type, Brand, Model, Owner_Chinese_Name, Host_SN, Host_Name, Processor, RAM, Hard_disk, OS, Antivirus, Buy_Date, STATUS, UpdatedAt)
                VALUES 
                (@swNo, @site, @dept, @deviceType, @brand, @model, @ownerCN, @hostSN, @hostName, @cpu, @ram, @disk, @os, @antivirus, @buyDate, @status, GETDATE())";

            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@site", site),
                new SqlParameter("@dept", string.IsNullOrWhiteSpace(dept) ? (object)DBNull.Value : dept),
                new SqlParameter("@deviceType", deviceType),
                new SqlParameter("@brand", string.IsNullOrWhiteSpace(brand) ? (object)DBNull.Value : brand),
                new SqlParameter("@model", string.IsNullOrWhiteSpace(model) ? (object)DBNull.Value : model),
                new SqlParameter("@ownerCN", ownerCN),
                new SqlParameter("@hostSN", hostSN),
                new SqlParameter("@hostName", hostName),
                new SqlParameter("@cpu", cpu),
                new SqlParameter("@ram", ram),
                new SqlParameter("@disk", disk),
                new SqlParameter("@os", os),
                new SqlParameter("@antivirus", string.IsNullOrWhiteSpace(antivirus) ? (object)DBNull.Value : antivirus),
                new SqlParameter("@buyDate", buyDate),
                new SqlParameter("@status", string.IsNullOrEmpty(status) ? "In Stock" : status)
            };

            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(sql, parameters));
            if (rows > 0)
            {
                string deviceTag = $"【{deviceType} | 主机名:{hostName}】";
                await Task.Run(() => SqlHelper.WriteLog(swNo, "新增设备", $"新设备入库 {deviceTag}，姓名:[{ownerCN}]，部门:[{dept}]", operatorName));
                return true;
            }
            return false;
        }
        /// <summary>
        /// 获取指定资产的历史变更履历
        /// </summary>
        public DataTable GetAssetLogs(string swNo)
        {
            string sql = @"
                SELECT 
                    Log_Time AS '操作时间', 
                    Action_Type AS '操作类型', 
                    Operator AS '操作人', 
                    Change_Details AS '详细变更内容'
                FROM Asset_Logs 
                WHERE SW_No = @swNo 
                ORDER BY Log_Time DESC";

            return SqlHelper.ExecuteTable(sql, new SqlParameter("@swNo", swNo));
        }

        /// <summary>
        /// 批量导入资产（循环插入）。返回 (成功数, 跳过重复数)
        /// </summary>
        public async Task<(int Success, int Skipped)> BatchImportAssetsAsync(IEnumerable<Asset> assets, string operatorName)
        {
            return await Task.Run(() =>
            {
                int successCount = 0;
                int skipCount = 0;

                foreach (Asset asset in assets)
                {
                    if (string.IsNullOrEmpty(asset.SwNo)) continue;

                    // 检查资产编号是否已存在（重复校验）
                    string checkSql = "SELECT COUNT(*) FROM Assets_Master WHERE SW_No = @swNo";
                    DataTable dtCheck = SqlHelper.ExecuteTable(checkSql, new SqlParameter("@swNo", asset.SwNo));

                    if (Convert.ToInt32(dtCheck.Rows[0][0]) > 0)
                    {
                        skipCount++; // 已存在则跳过，防止主键冲突
                        continue;
                    }

                    // 插入新记录
                    string insertSql = @"
                        INSERT INTO Assets_Master 
                        (SW_No, Site, Department, Device_Type, Brand, Model, [Host_SN], Host_Name, Processor, RAM, Hard_disk, OS, Antivirus, Owner_Chinese_Name, STATUS, UpdatedAt)
                        VALUES 
                        (@swNo, @site, @dept, @deviceType, @brand, @model, @hostSN, @hostName, @cpu, @ram, @disk, @os, @antivirus, @owner, @status, GETDATE())";

                    SqlParameter[] parameters = new SqlParameter[]
                    {
                        new SqlParameter("@swNo", asset.SwNo),
                        new SqlParameter("@site", asset.Site),
                        new SqlParameter("@dept", asset.Department),
                        new SqlParameter("@deviceType", asset.DeviceType),
                        new SqlParameter("@brand", asset.Brand),
                        new SqlParameter("@model", asset.Model),
                        new SqlParameter("@hostSN", asset.HostSN),
                        new SqlParameter("@hostName", asset.HostName),
                        new SqlParameter("@cpu", asset.Processor),
                        new SqlParameter("@ram", asset.RAM),
                        new SqlParameter("@disk", asset.HardDisk),
                        new SqlParameter("@os", asset.OS),
                        new SqlParameter("@antivirus", asset.Antivirus),
                        new SqlParameter("@owner", asset.OwnerName),
                        new SqlParameter("@status", string.IsNullOrEmpty(asset.Status) ? "In Stock" : asset.Status)
                    };

                    try
                    {
                        int rows = SqlHelper.ExecuteNonQuery(insertSql, parameters);
                        if (rows > 0)
                        {
                            successCount++;
                            // 写入审计日志
                            SqlHelper.WriteLog(asset.SwNo, "批量导入", $"Excel 批量入库新资产，姓名:[{asset.OwnerName}]", operatorName);
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"资产 {asset.SwNo} 导入失败：" + ex.Message);
                    }
                }

                return (successCount, skipCount);
            });
        }

        /// <summary>
        /// 获取主界面过滤后的资产台账数据 DataTable（用于导出 CSV 及强类型转换）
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

            if (!string.IsNullOrEmpty(site) && site != "全部厂区")
            {
                sql += " AND Site = @site";
                paramList.Add(new SqlParameter("@site", site));
            }

            if (!string.IsNullOrEmpty(dept) && dept != "全部部门")
            {
                sql += " AND Department = @dept";
                paramList.Add(new SqlParameter("@dept", dept));
            }

            if (!string.IsNullOrEmpty(deviceType) && deviceType != "全部类型")
            {
                sql += " AND Device_Type = @devType";
                paramList.Add(new SqlParameter("@devType", deviceType));
            }

            if (!string.IsNullOrEmpty(status) && status != "全部状态")
            {
                sql += " AND STATUS = @status";
                paramList.Add(new SqlParameter("@status", status));
            }
            else if (status == "全部状态" || string.IsNullOrEmpty(status))
            {
                // 未显式选择具体状态时，按"包含已报废"复选框决定是否排除报废设备。
                // 若用户显式选择了某个状态（如"报废"），则尊重其显式选择，不额外排除。
                if (showRetired.HasValue && showRetired.Value == false)
                {
                    sql += " AND STATUS != 'Retired' AND STATUS != '报废'";
                }
            }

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
    }
}