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
            string sql = "SELECT User_ID, Username, Real_Name, Role FROM Users ORDER BY User_ID DESC";
            DataTable dt = await Task.Run(() => SqlHelper.ExecuteTable(sql));

            List<User> list = new List<User>();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new User
                {
                    UserId = Convert.ToInt32(row["User_ID"]),
                    Username = row["Username"]?.ToString() ?? string.Empty,
                    Password = string.Empty, // 不在列表暴露密码哈希
                    RealName = row["Real_Name"]?.ToString() ?? string.Empty,
                    Role = row["Role"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }

        public async Task<bool> AddUserAsync(User user)
        {
            string hashedPassword = PasswordHelper.HashPassword(user.Password);
            string insertSql = "INSERT INTO Users (Username, Password, Real_Name, Role) VALUES (@user, @pwd, @realName, @role)";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@user", user.Username),
                new SqlParameter("@pwd", hashedPassword),
                new SqlParameter("@realName", user.RealName),
                new SqlParameter("@role", user.Role)
            };

            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(insertSql, parameters));
            return rows > 0;
        }

        /// <summary>
        /// 根据账号与密码查询用户（登录校验用，密码以加盐哈希校验，杜绝明文比对）
        /// </summary>
        public async Task<DataRow?> GetUserByCredentialsAsync(string username, string password)
        {
            string sql = "SELECT * FROM Users WHERE Username = @user";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@user", username)
            };

            DataTable dt = await Task.Run(() => SqlHelper.ExecuteTable(sql, parameters));
            if (dt == null || dt.Rows.Count == 0) return null;

            DataRow row = dt.Rows[0];
            string storedPassword = row["Password"]?.ToString() ?? "";
            if (!PasswordHelper.Verify(password, storedPassword)) return null;

            return row;
        }

        public async Task<bool> ResetPasswordAsync(string username)
        {
            string newHash = PasswordHelper.HashPassword("123456");
            string updateSql = "UPDATE Users SET Password = @pwd WHERE Username = @user";
            int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(
                updateSql,
                new SqlParameter[] { new SqlParameter("@pwd", newHash), new SqlParameter("@user", username) }));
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
            string checkSql = "SELECT Password FROM Users WHERE Username = @user";
            SqlParameter[] checkParams = new SqlParameter[]
            {
                new SqlParameter("@user", username)
            };

            DataTable dt = await Task.Run(() => SqlHelper.ExecuteTable(checkSql, checkParams));
            if (dt == null || dt.Rows.Count == 0) return false;
            string storedPassword = dt.Rows[0]["Password"]?.ToString() ?? "";
            return PasswordHelper.Verify(oldPassword, storedPassword);
        }

        public async Task<bool> ChangePasswordAsync(string username, string newPassword)
        {
            string newHash = PasswordHelper.HashPassword(newPassword);
            string updateSql = "UPDATE Users SET Password = @newPwd WHERE Username = @user";
            SqlParameter[] updateParams = new SqlParameter[]
            {
                new SqlParameter("@newPwd", newHash),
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