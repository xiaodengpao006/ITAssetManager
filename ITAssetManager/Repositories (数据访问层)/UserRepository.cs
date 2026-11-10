
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace ITAssetManager
{
    public class UserRepository
    {
        public async Task<List<User>> GetUsersAsync()
        {
            // 不取 Password 列，避免明文/哈希泄露到 UI 层
            string sql = "SELECT User_ID, Username, Real_Name, Role, Assigned_Site FROM Users ORDER BY User_ID DESC";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql);

            List<User> list = new List<User>();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new User
                {
                    UserId = Convert.ToInt32(row["User_ID"]),
                    Username = row["Username"]?.ToString() ?? string.Empty,
                    Password = string.Empty,
                    RealName = row["Real_Name"]?.ToString() ?? string.Empty,
                    Role = row["Role"]?.ToString() ?? string.Empty,
                    AssignedSite = row.Table.Columns.Contains("Assigned_Site") ? (row["Assigned_Site"]?.ToString() ?? string.Empty) : string.Empty
                });
            }
            return list;
        }

        public async Task<bool> AddUserAsync(User user)
        {
            CurrentUser.EnsureAdmin("添加用户");
            return await AddUserAsync(user.Username, user.Password, user.RealName, user.Role, user.AssignedSite);
        }

        public async Task<bool> AddUserAsync(string username, string password, string realName, string role, string assignedSite = "")
        {
            CurrentUser.EnsureAdmin("添加用户");
            string insertSql = "INSERT INTO Users (Username, Password, Real_Name, Role, Assigned_Site) VALUES (@user, @pwd, @realName, @role, @assignedSite)";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@user", username),
                new SqlParameter("@pwd", CryptoHelper.HashPassword(password)),
                new SqlParameter("@realName", realName),
                new SqlParameter("@role", role),
                new SqlParameter("@assignedSite", string.IsNullOrWhiteSpace(assignedSite) ? (object)DBNull.Value : assignedSite.Trim())
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(insertSql, parameters);
            return rows > 0;
        }

        /// <summary>
        /// 重置密码为随机临时密码（已哈希存储），返回临时明文供界面告知用户；失败返回 null。
        /// </summary>
        public async Task<string?> ResetPasswordAsync(string username)
        {
            CurrentUser.EnsureAdmin("重置用户密码");
            string tempPwd = GenerateTemporaryPassword();
            string updateSql = "UPDATE Users SET Password = @hash WHERE Username = @user";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@hash", CryptoHelper.HashPassword(tempPwd)),
                new SqlParameter("@user", username)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(updateSql, parameters);
            return rows > 0 ? tempPwd : null;
        }

        public async Task<bool> DeleteUserAsync(string username)
        {
            CurrentUser.EnsureAdmin("删除用户");
            string deleteSql = "DELETE FROM Users WHERE Username = @user";
            int rows = await SqlHelper.ExecuteNonQueryAsync(deleteSql, new SqlParameter("@user", username));
            return rows > 0;
        }

        /// <summary>校验密码（支持新版哈希与旧版明文，兼容迁移期）</summary>
        public async Task<bool> VerifyPasswordAsync(string username, string oldPassword)
        {
            string checkSql = "SELECT Password FROM Users WHERE Username = @user";
            DataTable dt = await SqlHelper.ExecuteTableAsync(checkSql, new SqlParameter("@user", username));
            if (dt == null || dt.Rows.Count == 0) return false;

            string stored = dt.Rows[0]["Password"]?.ToString() ?? string.Empty;
            return CryptoHelper.VerifyPassword(oldPassword, stored);
        }

        public async Task<bool> ChangePasswordAsync(string username, string newPassword)
        {
            string updateSql = "UPDATE Users SET Password = @newPwd WHERE Username = @user";
            SqlParameter[] updateParams = new SqlParameter[]
            {
                new SqlParameter("@newPwd", CryptoHelper.HashPassword(newPassword)),
                new SqlParameter("@user", username)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(updateSql, updateParams);
            return rows > 0;
        }

        /// <summary>
        /// 登录认证：按账号取回存储值做哈希/明文校验；旧版明文校验通过后自动升级为哈希（静默失败不影响登录）。
        /// </summary>
        public async Task<User?> AuthenticateAsync(string username, string password)
        {
            string sql = "SELECT User_ID, Username, Password, Real_Name, Role, Assigned_Site FROM Users WHERE Username = @user";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@user", username));
            if (dt == null || dt.Rows.Count == 0) return null;

            DataRow row = dt.Rows[0];
            string stored = row["Password"]?.ToString() ?? string.Empty;

            if (!CryptoHelper.VerifyPassword(password, stored)) return null;

            // 迁移：旧明文 → 升级为哈希
            if (!CryptoHelper.IsHashed(stored))
            {
                try
                {
                    await SqlHelper.ExecuteNonQueryAsync(
                        "UPDATE Users SET Password = @hash WHERE Username = @user",
                        new SqlParameter("@hash", CryptoHelper.HashPassword(password)),
                        new SqlParameter("@user", username));
                }
                catch
                {
                    // 升级失败不影响本次登录
                }
            }

            return new User
            {
                UserId = Convert.ToInt32(row["User_ID"]),
                Username = row["Username"]?.ToString() ?? username,
                Password = string.Empty,
                RealName = row["Real_Name"]?.ToString() ?? username,
                Role = row["Role"]?.ToString() ?? "User",
                AssignedSite = row.Table.Columns.Contains("Assigned_Site") ? (row["Assigned_Site"]?.ToString() ?? string.Empty) : string.Empty
            };
        }

        /// <summary>
        /// 检查登录账号是否存在
        /// </summary>
        public async Task<bool> IsUsernameExistsAsync(string username)
        {
            string checkSql = "SELECT COUNT(*) FROM Users WHERE Username = @user";
            DataTable dt = await SqlHelper.ExecuteTableAsync(checkSql, new SqlParameter("@user", username));
            return dt?.Rows.Count > 0 && Convert.ToInt32(dt.Rows[0][0]) > 0;
        }

        /// <summary>
        /// 更新用户真实姓名与角色
        /// </summary>
        public async Task<bool> UpdateUserAsync(string username, string realName, string role, string assignedSite = "")
        {
            string sql = "UPDATE Users SET Real_Name = @realName, Role = @role, Assigned_Site = @assignedSite WHERE Username = @user";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@realName", realName),
                new SqlParameter("@role", role),
                new SqlParameter("@assignedSite", string.IsNullOrWhiteSpace(assignedSite) ? (object)DBNull.Value : assignedSite.Trim()),
                new SqlParameter("@user", username)
            };
            return await SqlHelper.ExecuteNonQueryAsync(sql, parameters) > 0;
        }

        /// <summary>
        /// 从资产台账 (Assets_Master) 中查找尚未开通登录账号的使用人名单与推荐账号
        /// </summary>
        public async Task<List<(string realName, string suggestedUsername)>> GetAssetOwnersWithoutAccountAsync()
        {
            string sql = @"
                SELECT DISTINCT 
                    LTRIM(RTRIM(Owner_Chinese_Name)) AS ChineseName,
                    LTRIM(RTRIM(Owner_English_Name)) AS EnglishName
                FROM Assets_Master 
                WHERE (NULLIF(LTRIM(RTRIM(Owner_Chinese_Name)), '') IS NOT NULL OR NULLIF(LTRIM(RTRIM(Owner_English_Name)), '') IS NOT NULL)
                  AND (IsDeleted IS NULL OR IsDeleted = 0)
                ORDER BY ChineseName, EnglishName";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql);
            var existingUsers = await GetUsersAsync();
            var existingUsernames = new HashSet<string>(existingUsers.Select(u => u.Username.Trim().ToLowerInvariant()));
            var existingRealNames = new HashSet<string>(existingUsers.Select(u => u.RealName.Trim().ToLowerInvariant()));

            var result = new List<(string realName, string suggestedUsername)>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (dt != null)
            {
                foreach (DataRow row in dt.Rows)
                {
                    string cName = row["ChineseName"]?.ToString()?.Trim() ?? "";
                    string eName = row["EnglishName"]?.ToString()?.Trim() ?? "";

                    string realName = !string.IsNullOrEmpty(cName) ? cName : eName;
                    if (string.IsNullOrEmpty(realName)) continue;
                    if (seenNames.Contains(realName)) continue;

                    // 检查是否已有同名账号或同真实姓名账号
                    if (existingRealNames.Contains(realName.ToLowerInvariant())) continue;
                    if (!string.IsNullOrEmpty(eName) && existingUsernames.Contains(eName.ToLowerInvariant())) continue;

                    // 建议账号
                    string suggested = !string.IsNullOrEmpty(eName) ? SanitizeUsername(eName) : "user_" + Math.Abs(realName.GetHashCode() % 10000).ToString("D4");
                    if (existingUsernames.Contains(suggested.ToLowerInvariant()))
                    {
                        suggested = suggested + "_" + (result.Count + 1);
                    }

                    seenNames.Add(realName);
                    result.Add((realName, suggested));
                }
            }

            return result;
        }

        private static string SanitizeUsername(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "user_" + DateTime.Now.ToString("HHmmss");
            var sb = new System.Text.StringBuilder();
            foreach (char c in raw.Trim())
            {
                if (char.IsLetterOrDigit(c) || c == '_' || c == '.')
                {
                    sb.Append(char.ToLowerInvariant(c));
                }
                else if (c == ' ' || c == '-')
                {
                    sb.Append('_');
                }
            }
            string res = sb.ToString().Trim('_');
            return string.IsNullOrEmpty(res) ? "user_" + DateTime.Now.ToString("HHmmss") : res;
        }

        /// <summary>
        /// 批量为多名用户快速开通账号（默认密码 123456）
        /// </summary>
        public async Task<int> BatchCreateUsersAsync(List<(string username, string realName, string role)> users)
        {
            CurrentUser.EnsureAdmin("批量开通用户");
            if (users == null || users.Count == 0) return 0;
            int count = 0;
            string defaultHash = CryptoHelper.HashPassword("123456");

            var existingUsers = await GetUsersAsync();
            var existingUsernames = new HashSet<string>(existingUsers.Select(u => u.Username.Trim().ToLowerInvariant()));

            foreach (var u in users)
            {
                string safeUser = u.username.Trim();
                if (string.IsNullOrEmpty(safeUser)) continue;

                if (existingUsernames.Contains(safeUser.ToLowerInvariant()))
                {
                    safeUser = safeUser + "_" + (count + 1);
                }

                string insertSql = "INSERT INTO Users (Username, Password, Real_Name, Role) VALUES (@user, @pwd, @realName, @role)";
                SqlParameter[] parameters = new SqlParameter[]
                {
                    new SqlParameter("@user", safeUser),
                    new SqlParameter("@pwd", defaultHash),
                    new SqlParameter("@realName", u.realName),
                    new SqlParameter("@role", u.role)
                };

                try
                {
                    if (await SqlHelper.ExecuteNonQueryAsync(insertSql, parameters) > 0)
                    {
                        existingUsernames.Add(safeUser.ToLowerInvariant());
                        count++;
                    }
                }
                catch
                {
                    // 忽略单条并发异常继续处理下一条
                }
            }
            return count;
        }

        /// <summary>生成随机临时密码（去掉易混淆字符 0/O/1/l/I）</summary>
        private static string GenerateTemporaryPassword()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
            byte[] data = new byte[10];
            RandomNumberGenerator.Fill(data);
            var sb = new System.Text.StringBuilder(10);
            foreach (byte b in data) sb.Append(chars[b % chars.Length]);
            return sb.ToString();
        }
    }
}