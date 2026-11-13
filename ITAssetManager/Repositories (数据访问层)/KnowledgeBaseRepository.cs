using Microsoft.Data.SqlClient;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;

namespace ITAssetManager
{
    public class KnowledgeBaseRepository
    {
        public async Task<DataTable> GetKnowledgeAsync(string keyword)
        {
            await new WorkOrderRepository().EnsureSchemaAsync();
            string sql = @"
                SELECT 
                    Ticket_ID AS '工单号', 
                    Repair_Date AS '维修日期', 
                    Issue_Category AS '分类', 
                    SW_No AS '关联资产', 
                    Requester AS '报修人', 
                    Symptom AS '故障现象', 
                    Solution AS '解决方案', 
                    Keywords AS '关键字标签',
                    CASE WHEN Is_Resolved = 1 THEN '已解决' ELSE '待跟进' END AS '状态',
                    Handler AS '处理人'
                FROM IT_Troubleshooting_Logs
                WHERE 1=1";

            List<SqlParameter> paramList = new List<SqlParameter>();

            if (!string.IsNullOrEmpty(keyword))
            {
                sql += " AND (Symptom LIKE @key OR Solution LIKE @key OR Keywords LIKE @key OR Issue_Category LIKE @key)";
                paramList.Add(new SqlParameter("@key", "%" + keyword + "%"));
            }

            sql += " ORDER BY Ticket_ID DESC";

            return await SqlHelper.ExecuteTableAsync(sql, paramList.ToArray());
        }

        public async Task<bool> DeleteKnowledgeAsync(string ticketId)
        {
            string deleteSql = "DELETE FROM IT_Troubleshooting_Logs WHERE Ticket_ID = @id";
            int rows = await SqlHelper.ExecuteNonQueryAsync(deleteSql, new SqlParameter("@id", ticketId));
            return rows > 0;
        }
    }
}