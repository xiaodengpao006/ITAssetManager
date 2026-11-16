using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// IT 耗材与周边配件仓储访问层
    /// </summary>
    public class ConsumableRepository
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
IF OBJECT_ID(N'dbo.Consumables') IS NULL
BEGIN
    CREATE TABLE dbo.Consumables (
        Consumable_ID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Consumables PRIMARY KEY,
        Category      NVARCHAR(50)  NOT NULL,
        Name          NVARCHAR(100) NOT NULL,
        Model         NVARCHAR(100) NULL,
        Unit          NVARCHAR(20)  NOT NULL CONSTRAINT DF_Consumables_Unit DEFAULT(N'个'),
        Current_Stock INT           NOT NULL CONSTRAINT DF_Consumables_Current_Stock DEFAULT(0),
        Safe_Stock    INT           NOT NULL CONSTRAINT DF_Consumables_Safe_Stock DEFAULT(5),
        Location      NVARCHAR(100) NULL,
        Unit_Price    DECIMAL(18,2) NULL,
        Supplier      NVARCHAR(100) NULL,
        Remark        NVARCHAR(200) NULL,
        Created_At    DATETIME2     NOT NULL CONSTRAINT DF_Consumables_Created_At DEFAULT(GETDATE()),
        Updated_At    DATETIME2     NOT NULL CONSTRAINT DF_Consumables_Updated_At DEFAULT(GETDATE())
    );
    CREATE INDEX IX_Consumables_Category ON dbo.Consumables(Category);
    CREATE INDEX IX_Consumables_Name ON dbo.Consumables(Name);
END
ELSE
BEGIN
    IF COL_LENGTH(N'dbo.Consumables', N'Current_Stock') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables', N'Quantity') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables.Quantity', 'Current_Stock', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables ADD Current_Stock INT NOT NULL CONSTRAINT DF_Consumables_Current_Stock DEFAULT(0);
    END;

    IF COL_LENGTH(N'dbo.Consumables', N'Safe_Stock') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables', N'Safe_Quantity') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables.Safe_Quantity', 'Safe_Stock', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables ADD Safe_Stock INT NOT NULL CONSTRAINT DF_Consumables_Safe_Stock DEFAULT(5);
    END;

    IF COL_LENGTH(N'dbo.Consumables', N'Supplier') IS NULL
        ALTER TABLE dbo.Consumables ADD Supplier NVARCHAR(100) NULL;

    IF COL_LENGTH(N'dbo.Consumables', N'Unit') IS NULL
        ALTER TABLE dbo.Consumables ADD Unit NVARCHAR(20) NOT NULL CONSTRAINT DF_Consumables_Unit DEFAULT(N'个');
END;

IF OBJECT_ID(N'dbo.Consumables_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.Consumables_Logs (
        Log_ID          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Consumables_Logs PRIMARY KEY,
        Consumable_ID   INT NOT NULL,
        Action_Type     NVARCHAR(20) NOT NULL,
        Quantity        INT NOT NULL,
        Balance_After   INT NOT NULL,
        Recipient_Name  NVARCHAR(50) NULL,
        Department      NVARCHAR(100) NULL,
        Related_SW_No   NVARCHAR(50) NULL,
        Operator        NVARCHAR(50) NOT NULL,
        Log_Time        DATETIME2 NOT NULL CONSTRAINT DF_Consumables_Logs_Log_Time DEFAULT(GETDATE()),
        Remark          NVARCHAR(200) NULL
    );
    CREATE INDEX IX_Consumables_Logs_CID ON dbo.Consumables_Logs(Consumable_ID);
    CREATE INDEX IX_Consumables_Logs_Time ON dbo.Consumables_Logs(Log_Time);
END
ELSE
BEGIN
    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Action_Type') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables_Logs', N'Operation_Type') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables_Logs.Operation_Type', 'Action_Type', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables_Logs ADD Action_Type NVARCHAR(20) NOT NULL CONSTRAINT DF_Consumables_Logs_ActionType DEFAULT(N'领用出库');
    END;

    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Balance_After') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables_Logs', N'Balance') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables_Logs.Balance', 'Balance_After', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables_Logs ADD Balance_After INT NOT NULL CONSTRAINT DF_Consumables_Logs_BalanceAfter DEFAULT(0);
    END;

    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Recipient_Name') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables_Logs', N'Recipient') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables_Logs.Recipient', 'Recipient_Name', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables_Logs ADD Recipient_Name NVARCHAR(50) NULL;
    END;

    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Log_Time') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables_Logs', N'Operated_At') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables_Logs.Operated_At', 'Log_Time', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables_Logs ADD Log_Time DATETIME2 NOT NULL CONSTRAINT DF_Consumables_Logs_Log_Time DEFAULT(GETDATE());
    END;

    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Related_SW_No') IS NULL
        ALTER TABLE dbo.Consumables_Logs ADD Related_SW_No NVARCHAR(50) NULL;
END;

IF NOT EXISTS (SELECT 1 FROM dbo.Consumables)
BEGIN
    EXEC(N'INSERT INTO dbo.Consumables (Category, Name, Model, Unit, Current_Stock, Safe_Stock, Location, Unit_Price, Supplier, Remark)
    VALUES
        (N''打印耗材'', N''HP 黑色激光硒鼓'', N''HP CE285A / 85A'', N''盒'', 8, 3, N''IT机房 A01货架'', 165.00, N''晨光文仪'', N''适配各厂区财务与前台激光打印机''),
        (N''线缆转接'', N''Type-C 转 HDMI/VGA 拓展坞'', N''绿联 6合1 4K@60Hz'', N''个'', 15, 5, N''IT服务台抽屉 B02'', 129.00, N''京东企业购'', N''适配轻薄本与会议室投屏''),
        (N''键鼠外设'', N''罗技无线键鼠套装'', N''MK270 2.4G无线'', N''套'', 20, 6, N''IT机房 B01货架'', 109.00, N''京东企业购'', N''新入职员工标准配发外设''),
        (N''线缆转接'', N''超六类千兆网线 (3米)'', N''Cat6 双屏蔽纯铜'', N''条'', 45, 10, N''IT服务台 C01货架'', 12.00, N''山泽数码'', N''工位工卡网络跳线''),
        (N''办公备件'', N''联想 65W PD 氮化镓电源'', N''Type-C 笔记本便携适配器'', N''个'', 6, 2, N''IT机房 A03货架'', 99.00, N''联想商用直销'', N''研发与移动办公应急备用'');');
END;
";
                await SqlHelper.ExecuteNonQueryAsync(sql);
                _schemaEnsured = true;
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("ConsumableRepository.EnsureSchemaAsync", ex);
                return false;
            }
            finally
            {
                _schemaLock.Release();
            }
        }

        public Task<List<Consumable>> GetAllAsync() => GetConsumablesAsync();

        public Task<int> AddAsync(Consumable c) => SaveConsumableAsync(c);

        public Task<bool> InboundAsync(int consumableId, int quantity, string opName, string remark) => InboundAsync(consumableId, quantity, null, opName, remark);

        public async Task<bool> OutboundAsync(int consumableId, int quantity, string recipient, string dept, string opName, string remark)
        {
            var res = await OutboundAsync(consumableId, quantity, recipient, dept, null, opName, remark);
            return res.Success;
        }

        public Task<List<ConsumableLog>> GetLogsAsync(int limit) => GetLogsAsync(null, null, limit);

        private static object GetCol(IDataRecord reader, string colName, object fallback)
        {
            for (int i = 0; i < reader.FieldCount; i++)
            {
                if (string.Equals(reader.GetName(i), colName, StringComparison.OrdinalIgnoreCase))
                {
                    var val = reader.GetValue(i);
                    return val == DBNull.Value ? fallback : val;
                }
            }
            return fallback;
        }

        public async Task<List<Consumable>> GetConsumablesAsync(string? category = null, string? searchKey = null)
        {
            await EnsureSchemaAsync();
            string sql = "SELECT * FROM Consumables WITH (NOLOCK) WHERE 1=1";
            List<SqlParameter> prms = new();

            if (!string.IsNullOrWhiteSpace(category) && category != "全部")
            {
                sql += " AND Category = @Category";
                prms.Add(new SqlParameter("@Category", category.Trim()));
            }

            if (!string.IsNullOrWhiteSpace(searchKey))
            {
                sql += " AND (Name LIKE @SearchKey OR Model LIKE @SearchKey OR Location LIKE @SearchKey OR Supplier LIKE @SearchKey)";
                prms.Add(new SqlParameter("@SearchKey", $"%{searchKey.Trim()}%"));
            }

            sql += " ORDER BY Category, Name";

            return await SqlHelper.ExecuteReaderAsync(sql, reader => new Consumable
            {
                ConsumableId = Convert.ToInt32(GetCol(reader, "Consumable_ID", 0)),
                Category = GetCol(reader, "Category", string.Empty).ToString() ?? string.Empty,
                Name = GetCol(reader, "Name", string.Empty).ToString() ?? string.Empty,
                Model = GetCol(reader, "Model", string.Empty).ToString() ?? string.Empty,
                Unit = GetCol(reader, "Unit", "个").ToString() ?? "个",
                CurrentStock = Convert.ToInt32(GetCol(reader, "Current_Stock", GetCol(reader, "Quantity", 0))),
                SafeStock = Convert.ToInt32(GetCol(reader, "Safe_Stock", GetCol(reader, "Safe_Quantity", 5))),
                Location = GetCol(reader, "Location", string.Empty).ToString() ?? string.Empty,
                UnitPrice = GetCol(reader, "Unit_Price", DBNull.Value) == DBNull.Value ? null : Convert.ToDecimal(GetCol(reader, "Unit_Price", 0m)),
                Supplier = GetCol(reader, "Supplier", string.Empty).ToString() ?? string.Empty,
                Remark = GetCol(reader, "Remark", string.Empty).ToString() ?? string.Empty,
                CreatedAt = Convert.ToDateTime(GetCol(reader, "Created_At", DateTime.Now)),
                UpdatedAt = Convert.ToDateTime(GetCol(reader, "Updated_At", DateTime.Now))
            }, prms.ToArray());
        }

        public async Task<int> SaveConsumableAsync(Consumable item)
        {
            await EnsureSchemaAsync();
            if (item.ConsumableId > 0)
            {
                string updateSql = @"
UPDATE Consumables SET 
    Category = @Category, 
    Name = @Name, 
    Model = @Model, 
    Unit = @Unit, 
    Safe_Stock = @SafeStock, 
    Location = @Location, 
    Unit_Price = @UnitPrice, 
    Supplier = @Supplier, 
    Remark = @Remark, 
    Updated_At = GETDATE()
WHERE Consumable_ID = @Id";
                await SqlHelper.ExecuteNonQueryAsync(updateSql,
                    new SqlParameter("@Category", item.Category ?? ""),
                    new SqlParameter("@Name", item.Name ?? ""),
                    new SqlParameter("@Model", item.Model ?? ""),
                    new SqlParameter("@Unit", item.Unit ?? "个"),
                    new SqlParameter("@SafeStock", item.SafeStock),
                    new SqlParameter("@Location", item.Location ?? ""),
                    new SqlParameter("@UnitPrice", (object?)item.UnitPrice ?? DBNull.Value),
                    new SqlParameter("@Supplier", item.Supplier ?? ""),
                    new SqlParameter("@Remark", item.Remark ?? ""),
                    new SqlParameter("@Id", item.ConsumableId));
                return item.ConsumableId;
            }
            else
            {
                string insertSql = @"
INSERT INTO Consumables (Category, Name, Model, Unit, Current_Stock, Safe_Stock, Location, Unit_Price, Supplier, Remark, Created_At, Updated_At)
VALUES (@Category, @Name, @Model, @Unit, @CurrentStock, @SafeStock, @Location, @UnitPrice, @Supplier, @Remark, GETDATE(), GETDATE());
SELECT SCOPE_IDENTITY();";
                object res = await SqlHelper.ExecuteScalarAsync(insertSql,
                    new SqlParameter("@Category", item.Category ?? ""),
                    new SqlParameter("@Name", item.Name ?? ""),
                    new SqlParameter("@Model", item.Model ?? ""),
                    new SqlParameter("@Unit", item.Unit ?? "个"),
                    new SqlParameter("@CurrentStock", item.CurrentStock),
                    new SqlParameter("@SafeStock", item.SafeStock),
                    new SqlParameter("@Location", item.Location ?? ""),
                    new SqlParameter("@UnitPrice", (object?)item.UnitPrice ?? DBNull.Value),
                    new SqlParameter("@Supplier", item.Supplier ?? ""),
                    new SqlParameter("@Remark", item.Remark ?? ""));
                return Convert.ToInt32(res);
            }
        }

        public async Task<bool> InboundAsync(int consumableId, int quantity, decimal? unitPrice, string opName, string remark)
        {
            if (quantity <= 0) return false;
            await EnsureSchemaAsync();

            string sql = @"
BEGIN TRANSACTION;
UPDATE Consumables SET 
    Current_Stock = Current_Stock + @Qty,
    Unit_Price = ISNULL(@UnitPrice, Unit_Price),
    Updated_At = GETDATE()
WHERE Consumable_ID = @CID;

DECLARE @NewBal INT;
SELECT @NewBal = Current_Stock FROM Consumables WHERE Consumable_ID = @CID;

INSERT INTO Consumables_Logs (Consumable_ID, Action_Type, Quantity, Balance_After, Operator, Log_Time, Remark)
VALUES (@CID, N'入库', @Qty, @NewBal, @Op, GETDATE(), @Remark);
COMMIT TRANSACTION;";

            int affected = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@CID", consumableId),
                new SqlParameter("@Qty", quantity),
                new SqlParameter("@UnitPrice", (object?)unitPrice ?? DBNull.Value),
                new SqlParameter("@Op", opName),
                new SqlParameter("@Remark", remark ?? ""));
            return affected > 0;
        }

        public async Task<(bool Success, string Message)> OutboundAsync(int consumableId, int quantity, string recipient, string dept, string relatedSwNo, string opName, string remark)
        {
            if (quantity <= 0) return (false, "出库数量必须大于 0");
            await EnsureSchemaAsync();

            // 检查当前库存
            string checkSql = "SELECT Current_Stock, Name FROM Consumables WHERE Consumable_ID = @CID";
            DataTable dt = await SqlHelper.ExecuteTableAsync(checkSql, new SqlParameter("@CID", consumableId));
            if (dt.Rows.Count == 0) return (false, "耗材不存在");
            int stock = Convert.ToInt32(dt.Rows[0]["Current_Stock"]);
            string name = dt.Rows[0]["Name"].ToString() ?? "";
            if (stock < quantity) return (false, $"库存不足！当前【{name}】库存仅余 {stock}，无法领用 {quantity}");

            string sql = @"
BEGIN TRANSACTION;
UPDATE Consumables SET 
    Current_Stock = Current_Stock - @Qty,
    Updated_At = GETDATE()
WHERE Consumable_ID = @CID;

DECLARE @NewBal INT;
SELECT @NewBal = Current_Stock FROM Consumables WHERE Consumable_ID = @CID;

INSERT INTO Consumables_Logs (Consumable_ID, Action_Type, Quantity, Balance_After, Recipient_Name, Department, Related_SW_No, Operator, Log_Time, Remark)
VALUES (@CID, N'领用出库', @Qty, @NewBal, @Recipient, @Dept, @RelatedSwNo, @Op, GETDATE(), @Remark);
COMMIT TRANSACTION;";

            await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@CID", consumableId),
                new SqlParameter("@Qty", quantity),
                new SqlParameter("@Recipient", recipient ?? ""),
                new SqlParameter("@Dept", dept ?? ""),
                new SqlParameter("@RelatedSwNo", relatedSwNo ?? ""),
                new SqlParameter("@Op", opName),
                new SqlParameter("@Remark", remark ?? ""));

            return (true, "出库领用登记成功");
        }

        public async Task<List<ConsumableLog>> GetLogsAsync(int? consumableId = null, string? searchKey = null, int limit = 200)
        {
            await EnsureSchemaAsync();
            string sql = $@"
SELECT TOP ({Math.Clamp(limit, 1, 1000)}) 
    L.*, C.Name AS Consumable_Name, C.Model AS Consumable_Model
FROM Consumables_Logs L
LEFT JOIN Consumables C ON L.Consumable_ID = C.Consumable_ID
WHERE 1=1";
            List<SqlParameter> prms = new();

            if (consumableId.HasValue && consumableId.Value > 0)
            {
                sql += " AND L.Consumable_ID = @CID";
                prms.Add(new SqlParameter("@CID", consumableId.Value));
            }

            if (!string.IsNullOrWhiteSpace(searchKey))
            {
                sql += " AND (C.Name LIKE @SearchKey OR L.Recipient_Name LIKE @SearchKey OR L.Department LIKE @SearchKey OR L.Related_SW_No LIKE @SearchKey)";
                prms.Add(new SqlParameter("@SearchKey", $"%{searchKey.Trim()}%"));
            }

            sql += " ORDER BY L.Log_ID DESC";

            return await SqlHelper.ExecuteReaderAsync(sql, reader => new ConsumableLog
            {
                LogId = Convert.ToInt32(GetCol(reader, "Log_ID", 0)),
                ConsumableId = Convert.ToInt32(GetCol(reader, "Consumable_ID", 0)),
                ConsumableName = GetCol(reader, "Consumable_Name", string.Empty).ToString() ?? string.Empty,
                ConsumableModel = GetCol(reader, "Consumable_Model", string.Empty).ToString() ?? string.Empty,
                ActionType = GetCol(reader, "Action_Type", GetCol(reader, "Operation_Type", "出库")).ToString() ?? string.Empty,
                Quantity = Convert.ToInt32(GetCol(reader, "Quantity", 0)),
                BalanceAfter = Convert.ToInt32(GetCol(reader, "Balance_After", GetCol(reader, "Balance", 0))),
                RecipientName = GetCol(reader, "Recipient_Name", GetCol(reader, "Recipient", string.Empty)).ToString() ?? string.Empty,
                Department = GetCol(reader, "Department", string.Empty).ToString() ?? string.Empty,
                RelatedSwNo = GetCol(reader, "Related_SW_No", string.Empty).ToString() ?? string.Empty,
                Operator = GetCol(reader, "Operator", string.Empty).ToString() ?? string.Empty,
                LogTime = Convert.ToDateTime(GetCol(reader, "Log_Time", GetCol(reader, "Operated_At", DateTime.Now))),
                Remark = GetCol(reader, "Remark", string.Empty).ToString() ?? string.Empty
            }, prms.ToArray());
        }

        /// <summary>
        /// 查询指定设备历史加装过的所有高价值配件记录（退库验收时供逆向核收与拆卸警示）
        /// </summary>
        public async Task<List<ConsumableLog>> GetUpgradedPartsForSwNoAsync(string swNo)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return new List<ConsumableLog>();
            await EnsureSchemaAsync();
            string sql = @"
SELECT L.*, C.Name AS Consumable_Name, C.Model AS Consumable_Model
FROM Consumables_Logs L
LEFT JOIN Consumables C ON L.Consumable_ID = C.Consumable_ID
WHERE L.Related_SW_No = @SwNo AND (L.Action_Type LIKE N'%出库%' OR L.Action_Type LIKE N'%加装%')
ORDER BY L.Log_ID DESC";
            return await SqlHelper.ExecuteReaderAsync(sql, reader => new ConsumableLog
            {
                LogId = Convert.ToInt32(reader["Log_ID"]),
                ConsumableId = Convert.ToInt32(reader["Consumable_ID"]),
                ConsumableName = reader["Consumable_Name"]?.ToString() ?? string.Empty,
                ConsumableModel = reader["Consumable_Model"]?.ToString() ?? string.Empty,
                ActionType = reader["Action_Type"]?.ToString() ?? string.Empty,
                Quantity = Convert.ToInt32(reader["Quantity"]),
                BalanceAfter = Convert.ToInt32(reader["Balance_After"]),
                RecipientName = reader["Recipient_Name"]?.ToString() ?? string.Empty,
                Department = reader["Department"]?.ToString() ?? string.Empty,
                RelatedSwNo = reader["Related_SW_No"]?.ToString() ?? string.Empty,
                Operator = reader["Operator"]?.ToString() ?? string.Empty,
                LogTime = Convert.ToDateTime(reader["Log_Time"]),
                Remark = reader["Remark"]?.ToString() ?? string.Empty
            }, new SqlParameter("@SwNo", swNo.Trim()));
        }

        public async Task<bool> DeleteConsumableAsync(int id)
        {
            CurrentUser.EnsureAdmin("删除耗材");
            string sql = "DELETE FROM Consumables_Logs WHERE Consumable_ID = @Id; DELETE FROM Consumables WHERE Consumable_ID = @Id;";
            int affected = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@Id", id));
            return affected > 0;
        }

        public async Task<(int TotalItems, int NormalItems, int LowStockItems, int OutOfStockItems)> GetKpiStatsAsync()
        {
            await EnsureSchemaAsync();
            string sql = @"
SELECT 
    COUNT(*) AS Total,
    ISNULL(SUM(CASE WHEN Current_Stock > Safe_Stock THEN 1 ELSE 0 END), 0) AS Normal,
    ISNULL(SUM(CASE WHEN Current_Stock > 0 AND Current_Stock <= Safe_Stock THEN 1 ELSE 0 END), 0) AS LowStock,
    ISNULL(SUM(CASE WHEN Current_Stock <= 0 THEN 1 ELSE 0 END), 0) AS OutOfStock
FROM Consumables";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql);
            if (dt.Rows.Count == 0) return (0, 0, 0, 0);
            DataRow row = dt.Rows[0];
            return (
                Convert.ToInt32(row["Total"]),
                Convert.ToInt32(row["Normal"]),
                Convert.ToInt32(row["LowStock"]),
                Convert.ToInt32(row["OutOfStock"])
            );
        }
    }
}
