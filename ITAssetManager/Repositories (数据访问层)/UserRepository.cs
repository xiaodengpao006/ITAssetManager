using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace ITAssetManager
{
    public class UserRepository
    {
        public async Task<List<User>> GetUsersAsync()
        {
            string sql = "SELECT User_ID, Username, Password, Real_Name, Role FROM Users ORDER BY User_ID DESC";
            DataTable dt = await Task.Run(() => SqlHelper.ExecuteTable(sql));

            List<User> list = new List<User>();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new User
                {
                    UserId = Convert.ToInt32(row["User_ID"]),
                    Username = row["Username"]?.ToString() ?? string.Empty,
                    Password = row["Password"]?.ToString() ?? string.Empty,
                    RealName = row["Real_Name"]?.ToString() ?? string.Empty,
                    Role = row["Role"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }

        public async Task<bool> AddUserAsync(User user)
        {
            string insertSql = "INSERT INTO Users (Username, Password, Real_Name, Role) VALUES (@user, @pwd, @realName, @role)";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@user", user.Username),
                new SqlParameter("@pwd", user.Password),
                new SqlParameter("@realName", user.RealName),
                new SqlParameter("@role", user.Role)
            };

            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(insertSql, parameters));
            return rows > 0;
        }

        public async Task<bool> AddUserAsync(string username, string password, string realName, string role)
        {
            string insertSql = "INSERT INTO Users (Username, Password, Real_Name, Role) VALUES (@user, @pwd, @realName, @role)";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@user", username),
                new SqlParameter("@pwd", password),
                new SqlParameter("@realName", realName),
                new SqlParameter("@role", role)
            };

            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(insertSql, parameters));
            return rows > 0;
        }

        public async Task<bool> ResetPasswordAsync(string username)
        {
            string updateSql = "UPDATE Users SET Password = '123456' WHERE Username = @user";
            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(updateSql, new SqlParameter("@user", username)));
            return rows > 0;
        }

        public async Task<bool> DeleteUserAsync(string username)
        {
            string deleteSql = "DELETE FROM Users WHERE Username = @user";
            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(deleteSql, new SqlParameter("@user", username)));
            return rows > 0;
        }

        public async Task<bool> VerifyPasswordAsync(string username, string oldPassword)
        {
            string checkSql = "SELECT COUNT(*) FROM Users WHERE Username = @user AND Password = @oldPwd";
            SqlParameter[] checkParams = new SqlParameter[]
            {
                new SqlParameter("@user", username),
                new SqlParameter("@oldPwd", oldPassword)
            };

            DataTable dt = await Task.Run(() => SqlHelper.ExecuteTable(checkSql, checkParams));
            return Convert.ToInt32(dt.Rows[0][0]) > 0;
        }

        public async Task<bool> ChangePasswordAsync(string username, string newPassword)
        {
            string updateSql = "UPDATE Users SET Password = @newPwd WHERE Username = @user";
            SqlParameter[] updateParams = new SqlParameter[]
            {
                new SqlParameter("@newPwd", newPassword),
                new SqlParameter("@user", username)
            };

            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(updateSql, updateParams));
            return rows > 0;
        }
        /// <summary>
        /// 检查登录账号是否存在
        /// </summary>
        public async Task<bool> IsUsernameExistsAsync(string username)
        {
            string checkSql = "SELECT COUNT(*) FROM Users WHERE Username = @user";
            DataTable dt = await Task.Run(() => SqlHelper.ExecuteTable(checkSql, new SqlParameter("@user", username)));
            return Convert.ToInt32(dt.Rows[0][0]) > 0;
        }
    }
}