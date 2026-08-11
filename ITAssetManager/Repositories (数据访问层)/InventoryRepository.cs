using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Threading.Tasks;

namespace ITAssetManager
{
    public class InventoryRepository
    {
        public async Task<DataTable> GetTasksAsync()
        {
            string sql = "SELECT Task_ID, Task_Name, STATUS FROM Inventory_Tasks ORDER BY Task_ID DESC";
            return await Task.Run(() => SqlHelper.ExecuteTable(sql));
        }

        public async Task<int> CreateTaskAsync(string taskName, string operatorName)
        {
            return await Task.Run(() =>
            {
                string insertTaskSql = "INSERT INTO Inventory_Tasks (Task_Name, Created_By) VALUES (@name, @user); SELECT SCOPE_IDENTITY();";
                SqlParameter[] taskParams = new SqlParameter[]
                {
                    new SqlParameter("@name", taskName),
                    new SqlParameter("@user", operatorName)
                };

                DataTable dtResult = SqlHelper.ExecuteTable(insertTaskSql, taskParams);
                int newTaskId = Convert.ToInt32(dtResult.Rows[0][0]);

                string insertDetailsSql = @"
                    INSERT INTO Inventory_Details (Task_ID, SW_No, Scan_Status)
                    SELECT @taskId, SW_No, '待盘点' 
                    FROM Assets_Master 
                    WHERE STATUS != 'Retired'";

                SqlHelper.ExecuteNonQuery(insertDetailsSql, new SqlParameter("@taskId", newTaskId));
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

            return await Task.Run(() => SqlHelper.ExecuteTable(sql, new SqlParameter("@taskId", taskId)));
        }

        public async Task<bool> IsAssetInTaskAsync(int taskId, string swNo)
        {
            string checkSql = "SELECT COUNT(*) FROM Inventory_Details WHERE Task_ID = @taskId AND SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo)
            };

            DataTable dt = await Task.Run(() => SqlHelper.ExecuteTable(checkSql, parameters));
            return Convert.ToInt32(dt.Rows[0][0]) > 0;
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

            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(sql, parameters));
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

            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(sql, parameters));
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

            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(sql, parameters));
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

            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(sql, parameters));
            return rows > 0;
        }

        public async Task<bool> DeleteTaskBatchAsync(int taskId)
        {
            return await Task.Run(() =>
            {
                string deleteDetailsSql = "DELETE FROM Inventory_Details WHERE Task_ID = @taskId";
                string deleteTaskSql = "DELETE FROM Inventory_Tasks WHERE Task_ID = @taskId";

                SqlParameter param = new SqlParameter("@taskId", taskId);
                SqlHelper.ExecuteNonQuery(deleteDetailsSql, param);
                int rows = SqlHelper.ExecuteNonQuery(deleteTaskSql, new SqlParameter("@taskId", taskId));
                return rows > 0;
            });
        }

        public async Task<bool> CorrectOwnerAndDeptAsync(string swNo, string newOwner, string newDept, string operatorName)
        {
            return await Task.Run(() =>
            {
                string updateSql = "UPDATE Assets_Master SET Owner_Chinese_Name = @owner, Department = @dept WHERE SW_No = @swNo";
                SqlParameter[] parameters = new SqlParameter[]
                {
                    new SqlParameter("@owner", newOwner),
                    new SqlParameter("@dept", newDept),
                    new SqlParameter("@swNo", swNo)
                };

                int rows = SqlHelper.ExecuteNonQuery(updateSql, parameters);
                if (rows > 0)
                {
                    SqlHelper.WriteLog(swNo, "盘点修正", $"盘点修正责任人为:[{newOwner}]，部门:[{newDept}]", operatorName);
                    return true;
                }
                return false;
            });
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

            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(sql, parameters));
            return rows > 0;
        }

        public async Task<bool> FinishTaskAsync(int taskId)
        {
            string sql = "UPDATE Inventory_Tasks SET STATUS = '已完成' WHERE Task_ID = @taskId";
            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(sql, new SqlParameter("@taskId", taskId)));
            return rows > 0;
        }
    }
}