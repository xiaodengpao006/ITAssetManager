using System;
using System.Data;
using System.Configuration;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    public static class SqlHelper
    {
        // 🌟 数据库连接串：自动从配置文件读取并利用 AES 解密
        private static string connStr = CryptoHelper.Decrypt(
            System.Configuration.ConfigurationManager.ConnectionStrings["DbConnStr"]?.ConnectionString ?? string.Empty);

        /// <summary>
        /// 执行 SELECT 查询，直接返回一个 DataTable 表格对象
        /// </summary>
        public static DataTable ExecuteTable(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection conn = new SqlConnection(connStr))
            {
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    if (parameters != null && parameters.Length > 0)
                    {
                        cmd.Parameters.AddRange(parameters);
                    }
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                    {
                        DataTable dt = new DataTable();
                        da.Fill(dt);
                        return dt;
                    }
                }
            }
        }

        /// <summary>
        /// 执行 INSERT、UPDATE、DELETE 操作，返回受影响的行数
        /// </summary>
        public static int ExecuteNonQuery(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection conn = new SqlConnection(connStr))
            {
                conn.Open();
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    if (parameters != null && parameters.Length > 0)
                    {
                        cmd.Parameters.AddRange(parameters);
                    }
                    return cmd.ExecuteNonQuery();
                }
            }
        }
    

        /// <summary>
        /// 在一个事务中依次执行多条写语句，全部成功才提交，任一出错则整体回滚
        /// </summary>
        public static int ExecuteInTransaction(params (string Sql, SqlParameter[] Parameters)[] commands)
        {
            using (SqlConnection conn = new SqlConnection(connStr))
            {
                conn.Open();
                using (SqlTransaction tx = conn.BeginTransaction())
                {
                    try
                    {
                        int result = 0;
                        foreach (var (Sql, Parameters) in commands)
                        {
                            using (SqlCommand cmd = new SqlCommand(Sql, conn, tx))
                            {
                                if (Parameters != null && Parameters.Length > 0)
                                {
                                    cmd.Parameters.AddRange(Parameters);
                                }
                                result = cmd.ExecuteNonQuery();
                            }
                        }
                        tx.Commit();
                        return result;
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

    /// <summary>
/// 写入资产操作日志
/// </summary>
/// <param name="swNo">资产编号</param>
/// <param name="actionType">操作类型，如：修改、新增、报废</param>
/// <param name="details">变更详情</param>
/// <param name="operatorName">操作人账号</param>
public static void WriteLog(string swNo, string actionType, string details, string operatorName = "Admin")
        {
            string sql = @"
        INSERT INTO Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
        VALUES (@swNo, @actionType, @details, @operatorName, GETDATE())";

            SqlParameter[] parameters = new SqlParameter[]
            {
        new SqlParameter("@swNo", swNo),
        new SqlParameter("@actionType", actionType),
        new SqlParameter("@details", details),
        new SqlParameter("@operatorName", operatorName)
            };

            try
            {
                ExecuteNonQuery(sql, parameters);
            }
            catch (Exception ex)
            {
                // 日志记录失败不应阻断主业务流程
                Console.WriteLine("日志写入失败：" + ex.Message);
            }
        }
    }
}

