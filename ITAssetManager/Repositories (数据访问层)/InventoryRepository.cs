using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Threading.Tasks;

namespace ITAssetManager
{
    public class InventoryRepository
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
IF OBJECT_ID(N'dbo.Inventory_Tasks') IS NULL
BEGIN
    CREATE TABLE dbo.Inventory_Tasks (
        Task_ID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Inventory_Tasks PRIMARY KEY,
        Task_Name  NVARCHAR(100) NOT NULL,
        STATUS     NVARCHAR(20)  NOT NULL CONSTRAINT DF_InvTasks_Status DEFAULT(N'进行中'),
        Created_By NVARCHAR(50)  NOT NULL,
        Created_At DATETIME2     NOT NULL CONSTRAINT DF_InvTasks_CreatedAt DEFAULT(GETDATE())
    );
END;

IF OBJECT_ID(N'dbo.Inventory_Details') IS NULL
BEGIN
    CREATE TABLE dbo.Inventory_Details (
        Detail_ID      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Inventory_Details PRIMARY KEY,
        Task_ID        INT           NOT NULL,
        SW_No          NVARCHAR(50)  NOT NULL,
        Asset_Name     NVARCHAR(100) NULL,
        Dept           NVARCHAR(50)  NULL,
        User_Name      NVARCHAR(50)  NULL,
        STATUS         NVARCHAR(20)  NOT NULL CONSTRAINT DF_InvDetails_Status DEFAULT(N'待盘点'),
        Check_Time     DATETIME2     NULL,
        Check_User     NVARCHAR(50)  NULL,
        Check_Location NVARCHAR(100) NULL,
        Diff_Remark    NVARCHAR(200) NULL
    );
    CREATE INDEX IX_InvDetails_TaskID ON dbo.Inventory_Details(Task_ID);
    CREATE INDEX IX_InvDetails_SWNo ON dbo.Inventory_Details(SW_No);
END;";
                await SqlHelper.ExecuteNonQueryAsync(sql);
                _schemaEnsured = true;
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryRepository.EnsureSchemaAsync", ex);
                return false;
            }
            finally
            {
                _schemaLock.Release();
            }
        }

        public async Task<DataTable> GetTasksAsync()
        {
            await EnsureSchemaAsync();
            string sql = "SELECT Task_ID, Task_Name, STATUS FROM Inventory_Tasks WITH (NOLOCK) ORDER BY Task_ID DESC";
            return await SqlHelper.ExecuteTableAsync(sql);
        }

        public async Task<int> CreateTaskAsync(string taskName, string operatorName)
        {
            await EnsureSchemaAsync();
            // 建任务 + 明细快照在同一个事务内完成：第二步失败时整体回滚，不会留下“无明细的空任务”
            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                // 1) 建任务并取回自增主键
                string insertTaskSql = "INSERT INTO Inventory_Tasks (Task_Name, Created_By) VALUES (@name, @user); SELECT SCOPE_IDENTITY();";
                SqlParameter[] taskParams = new SqlParameter[]
                {
                    new SqlParameter("@name", taskName),
                    new SqlParameter("@user", operatorName)
                };

                int newTaskId;
                using (SqlCommand cmd = new SqlCommand(insertTaskSql, conn, tx))
                {
                    cmd.Parameters.AddRange(taskParams);
                    newTaskId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                // 2) 按台账快照生成待盘点明细
                string insertDetailsSql = @"
                    INSERT INTO Inventory_Details (Task_ID, SW_No, Scan_Status)
                    SELECT @taskId, SW_No, '待盘点' 
                    FROM Assets_Master 
                    WHERE STATUS != '报废' AND STATUS != 'Retired'
                      AND (IsDeleted IS NULL OR IsDeleted = 0)";

                using (SqlCommand cmd = new SqlCommand(insertDetailsSql, conn, tx))
                {
                    cmd.Parameters.Add(new SqlParameter("@taskId", newTaskId));
                    await cmd.ExecuteNonQueryAsync();
                }

                return newTaskId;
            });
        }

        public async Task<DataTable> GetInventoryDetailsAsync(int taskId)
        {
            string sql = @"
                SELECT 
                    d.Detail_ID AS '明细ID',
                    d.SW_No AS '资产编号',
                    ISNULL(a.Owner_Chinese_Name, '未知/未登记') AS '姓名',
                    ISNULL(a.Department, '未知部门') AS '使用部门',
                    ISNULL(a.Device_Type, '未知类型') AS '设备类型',
                    ISNULL(a.Model, '未知型号') AS '型号',
                    d.Scan_Status AS '盘点状态',
                    d.Scan_Time AS '盘点时间',
                    d.Operator AS '盘点人'
                FROM Inventory_Details d
                LEFT JOIN Assets_Master a ON d.SW_No = a.SW_No
                WHERE d.Task_ID = @taskId
                ORDER BY CASE WHEN d.Scan_Status = '已盘点' THEN 0 WHEN d.Scan_Status = '疑丢失' THEN 1 ELSE 2 END, d.Scan_Time DESC";

            return await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@taskId", taskId));
        }

        public async Task<bool> IsAssetInTaskAsync(int taskId, string swNo)
        {
            string checkSql = "SELECT COUNT(*) FROM Inventory_Details WHERE Task_ID = @taskId AND SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo)
            };

            DataTable dt = await SqlHelper.ExecuteTableAsync(checkSql, parameters);
            return dt?.Rows.Count > 0 && Convert.ToInt32(dt.Rows[0][0]) > 0;
        }

        public async Task<bool> AddProfitAssetAsync(int taskId, string swNo, string operatorName)
        {
            string sql = "INSERT INTO Inventory_Details (Task_ID, SW_No, Scan_Status, Scan_Time, Operator) VALUES (@taskId, @swNo, '已盘点', GETDATE(), @operator)";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@operator", operatorName)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        public async Task<bool> MarkInventoriedAsync(int taskId, string swNo, string operatorName)
        {
            string sql = @"
                UPDATE Inventory_Details 
                SET Scan_Status = '已盘点', Scan_Time = GETDATE(), Operator = @operator 
                WHERE Task_ID = @taskId AND SW_No = @swNo";

            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@operator", operatorName)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        public async Task<bool> ResetToPendingAsync(int taskId, string swNo)
        {
            string sql = "UPDATE Inventory_Details SET Scan_Status = '待盘点', Scan_Time = NULL, Operator = NULL WHERE Task_ID = @taskId AND SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        public async Task<bool> RemoveDetailAsync(int taskId, string swNo)
        {
            string sql = "DELETE FROM Inventory_Details WHERE Task_ID = @taskId AND SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        public async Task<bool> DeleteTaskBatchAsync(int taskId)
        {
            SqlParameter[] detailsP = { new SqlParameter("@taskId", taskId) };
            SqlParameter[] taskP = { new SqlParameter("@taskId", taskId) };
            int rows = await SqlHelper.ExecuteInTransactionAsync(
                ("DELETE FROM Inventory_Details WHERE Task_ID = @taskId", detailsP),
                ("DELETE FROM Inventory_Tasks WHERE Task_ID = @taskId", taskP));
            return rows > 0;
        }

        public async Task<bool> CorrectOwnerAndDeptAsync(string swNo, string newOwner, string newDept, string operatorName)
        {
            string updateSql = "UPDATE Assets_Master SET Owner_Chinese_Name = @owner, Department = @dept WHERE SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@owner", newOwner),
                new SqlParameter("@dept", newDept),
                new SqlParameter("@swNo", swNo)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(updateSql, parameters);
            if (rows > 0)
            {
                await SqlHelper.WriteLogAsync(swNo, "盘点修正", $"盘点修正责任人为:[{newOwner}]，部门:[{newDept}]", operatorName);
                return true;
            }
            return false;
        }

        public async Task<bool> MarkMissingAsync(int taskId, string swNo, string operatorName)
        {
            string sql = "UPDATE Inventory_Details SET Scan_Status = '疑丢失', Scan_Time = GETDATE(), Operator = @operator WHERE Task_ID = @taskId AND SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@operator", operatorName),
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        public async Task<bool> FinishTaskAsync(int taskId)
        {
            string sql = "UPDATE Inventory_Tasks SET STATUS = '已完成' WHERE Task_ID = @taskId";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@taskId", taskId));
            return rows > 0;
        }
    }
}