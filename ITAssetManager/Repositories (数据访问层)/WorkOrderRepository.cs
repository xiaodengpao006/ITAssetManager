using Microsoft.Data.SqlClient;
using System;
using System.Threading.Tasks;

namespace ITAssetManager
{
    public class WorkOrderRepository
    {
        public async Task<bool> AddWorkOrderAsync(
            string swNo, string requester, string category,
            string symptom, bool isResolved, string solution,
            string keywords, string handler)
        {
            string sql = @"
                INSERT INTO IT_Troubleshooting_Logs 
                (SW_No, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords, Handler)
                VALUES 
                (@swNo, @requester, @category, @symptom, @isResolved, @solution, @keywords, @handler)";

            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@swNo", string.IsNullOrEmpty(swNo) ? (object)DBNull.Value : swNo),
                new SqlParameter("@requester", requester),
                new SqlParameter("@category", category),
                new SqlParameter("@symptom", symptom),
                new SqlParameter("@isResolved", isResolved ? 1 : 0),
                new SqlParameter("@solution", solution),
                new SqlParameter("@keywords", keywords),
                new SqlParameter("@handler", handler)
            };

            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(sql, parameters));
            if (rows > 0)
            {
                if (!string.IsNullOrEmpty(swNo))
                {
                    string logText = $"报修人:[{requester}]，现象:[{symptom}]，解决状态:[{(isResolved ? "已解决" : "待跟进")}]";
                    await Task.Run(() => SqlHelper.WriteLog(swNo, "设备维修", logText, handler));
                }
                return true;
            }
            return false;
        }
    }
}