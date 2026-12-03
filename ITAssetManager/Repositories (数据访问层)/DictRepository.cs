using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 字典表仓储：设备类型 / 状态等下拉规范值，可在界面维护（Asset_Dict），无需改代码即可新增类型。
    /// </summary>
    public class DictRepository
    {
        public const string TypeDeviceType = "DeviceType";
        public const string TypeStatus = "Status";
        public const string TypeSite = "Site";
        public const string TypeDepartment = "Department";
        public const string TypeBrand = "Brand";

        /// <summary>
        /// 建表 + 种子数据（仅当对应类型为空时写入内置规范值，用户自定义值不会被覆盖）
        /// </summary>
        public async Task<bool> EnsureSchemaAsync()
        {
            try
            {
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Asset_Dict') IS NULL
                    BEGIN
                        CREATE TABLE Asset_Dict (
                            Dict_ID INT IDENTITY(1,1) PRIMARY KEY,
                            Dict_Type NVARCHAR(50) NOT NULL,
                            Dict_Value NVARCHAR(100) NOT NULL,
                            Sort_Order INT NOT NULL DEFAULT(0),
                            Is_Active BIT NOT NULL DEFAULT(1),
                            CONSTRAINT UQ_Asset_Dict UNIQUE (Dict_Type, Dict_Value)
                        );
                    END");

                // 设备类型种子
                await SeedIfEmptyAsync(TypeDeviceType, AssetDeviceTypes.All);
                // 状态种子
                await SeedIfEmptyAsync(TypeStatus, new[]
                {
                    AssetStatus.InUse, AssetStatus.InStock, AssetStatus.Spare,
                    AssetStatus.InRepair, AssetStatus.Borrowed, AssetStatus.Retired
                });
                // 厂区种子（部门/品牌为开放值：不预置种子，运行时与库中历史值合并）
                await SeedIfEmptyAsync(TypeSite, new[] { "BGX", "TRP", "BPS" });

                // 状态字典历史值统一：英文 → 规范中文（幂等；配合主表迁移，下拉/筛选随之变中文）
                foreach (var (oldValue, newValue) in AssetStatus.LegacyMappings)
                {
                    await SqlHelper.ExecuteNonQueryAsync(
                        "UPDATE Asset_Dict SET Dict_Value = @newValue WHERE Dict_Type = @type AND Dict_Value = @oldValue",
                        new SqlParameter("@type", TypeStatus),
                        new SqlParameter("@newValue", newValue),
                        new SqlParameter("@oldValue", oldValue));
                }

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("字典表迁移失败：" + ex.Message);
                return false;
            }
        }

        private static async Task SeedIfEmptyAsync(string dictType, string[] values)
        {
            DataTable count = await SqlHelper.ExecuteTableAsync(
                "SELECT COUNT(*) AS Cnt FROM Asset_Dict WHERE Dict_Type = @type",
                new SqlParameter("@type", dictType));

            if (count.Rows.Count == 0 || Convert.ToInt32(count.Rows[0]["Cnt"]) > 0) return;

            for (int i = 0; i < values.Length; i++)
            {
                await SqlHelper.ExecuteNonQueryAsync(
                    "INSERT INTO Asset_Dict (Dict_Type, Dict_Value, Sort_Order) VALUES (@type, @value, @sort)",
                    new SqlParameter("@type", dictType),
                    new SqlParameter("@value", values[i]),
                    new SqlParameter("@sort", i + 1));
            }
        }

        /// <summary>
        /// 获取某类型全部启用值（按排序）
        /// </summary>
        public async Task<string[]> GetItemsAsync(string dictType)
        {
            DataTable dt = await SqlHelper.ExecuteTableAsync(
                "SELECT Dict_Value FROM Asset_Dict WHERE Dict_Type = @type AND Is_Active = 1 ORDER BY Sort_Order, Dict_ID",
                new SqlParameter("@type", dictType));

            List<string> list = new List<string>();
            if (dt != null)
            {
                foreach (DataRow row in dt.Rows)
                {
                    list.Add(row["Dict_Value"].ToString() ?? "");
                }
            }
            return list.ToArray();
        }

        /// <summary>
        /// 全部字典项（字典维护窗体用）
        /// </summary>
        public async Task<DataTable> GetAllItemsAsync()
        {
            return await SqlHelper.ExecuteTableAsync(
                "SELECT Dict_ID, Dict_Type, Dict_Value, Sort_Order, Is_Active FROM Asset_Dict ORDER BY Dict_Type, Sort_Order, Dict_ID");
        }

        /// <summary>
        /// 一键同步：把 Assets_Master 中不在字典里的历史值批量补录（返回新增条数）
        /// </summary>
        public async Task<int> SyncFromAssetsAsync(string dictType)
        {
            CurrentUser.EnsureAdmin("同步字典数据");
            string column = DictColumn(dictType); // 列名来自内部映射，非用户输入
            string sql = $@"
                INSERT INTO Asset_Dict (Dict_Type, Dict_Value, Sort_Order)
                SELECT DISTINCT @type, {column}, 0 FROM Assets_Master
                WHERE {column} IS NOT NULL
                  AND LTRIM(RTRIM(CONVERT(NVARCHAR(200), {column}))) <> ''
                  AND NOT EXISTS (
                      SELECT 1 FROM Asset_Dict d
                      WHERE d.Dict_Type = @type AND d.Dict_Value = {column}
                  )";
            return await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@type", dictType));
        }

        /// <summary>
        /// 启用/停用字典值（停用后不出现在下拉中，但保留在库）
        /// </summary>
        public async Task<bool> SetActiveAsync(int dictId, bool active)
        {
            CurrentUser.EnsureAdmin("启用/停用字典项");
            int rows = await SqlHelper.ExecuteNonQueryAsync(
                "UPDATE Asset_Dict SET Is_Active = @active WHERE Dict_ID = @id",
                new SqlParameter("@active", active),
                new SqlParameter("@id", dictId));
            return rows > 0;
        }

        /// <summary>
        /// 新增字典项；重复值返回 false
        /// </summary>
        public async Task<bool> AddItemAsync(string dictType, string value)
        {
            CurrentUser.EnsureAdmin("添加字典项");
            try
            {
                int rows = await SqlHelper.ExecuteNonQueryAsync(
                    "INSERT INTO Asset_Dict (Dict_Type, Dict_Value, Sort_Order) VALUES (@type, @value, 0)",
                    new SqlParameter("@type", dictType),
                    new SqlParameter("@value", value));
                return rows > 0;
            }
            catch (SqlException)
            {
                return false; // 唯一约束冲突 = 已存在
            }
        }

        public async Task<bool> DeleteItemAsync(int dictId)
        {
            CurrentUser.EnsureAdmin("删除字典项");
            int rows = await SqlHelper.ExecuteNonQueryAsync(
                "DELETE FROM Asset_Dict WHERE Dict_ID = @id",
                new SqlParameter("@id", dictId));
            return rows > 0;
        }

        /// <summary>
        /// 统计某字典值在 Assets_Master 中的使用数量（重命名确认提示用）
        /// </summary>
        public async Task<int> GetUsageCountAsync(string dictType, string value)
        {
            string column = DictColumn(dictType); // 列名来自内部映射，非用户输入
            DataTable dt = await SqlHelper.ExecuteTableAsync(
                $"SELECT COUNT(*) AS Cnt FROM Assets_Master WHERE {column} = @v",
                new SqlParameter("@v", value));
            return dt?.Rows.Count > 0 ? Convert.ToInt32(dt.Rows[0]["Cnt"]) : 0;
        }

        /// <summary>
        /// 重命名字典值并同步更新 Assets_Master 中对应旧值（同一事务，任一失败整体回滚）
        /// </summary>
        public async Task<bool> RenameItemAsync(int dictId, string newValue, string oldValue, string dictType)
        {
            CurrentUser.EnsureAdmin("重命名字典项");
            string column = DictColumn(dictType); // 列名来自内部映射，非用户输入
            try
            {
                await SqlHelper.ExecuteInTransactionAsync(
                    ("UPDATE Asset_Dict SET Dict_Value = @new WHERE Dict_ID = @id",
                     new[] { new SqlParameter("@new", newValue), new SqlParameter("@id", dictId) }),
                    ($"UPDATE Assets_Master SET {column} = @new WHERE {column} = @old",
                     new[] { new SqlParameter("@new", newValue), new SqlParameter("@old", oldValue) }));
                return true;
            }
            catch (SqlException)
            {
                return false; // 唯一约束冲突 = 新值已存在于字典
            }
        }

        /// <summary>
        /// 字典类型 → Assets_Master 列名映射
        /// </summary>
        private static string DictColumn(string dictType) => dictType switch
        {
            TypeDeviceType => "Device_Type",
            TypeStatus => "STATUS",
            TypeSite => "Site",
            TypeDepartment => "Department",
            TypeBrand => "Brand",
            _ => "Device_Type"
        };
    }
}
