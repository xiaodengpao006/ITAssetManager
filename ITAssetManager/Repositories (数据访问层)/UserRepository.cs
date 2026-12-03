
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
            if (string.IsNullOrWhiteSpace(username))
                throw new ArgumentException("用户名不能为空。", nameof(username));
            if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
                throw new ArgumentException("初始密码长度不能少于 6 位。", nameof(password));
            if (string.IsNullOrWhiteSpace(role) || !AllowedRoles.Contains(role.Trim()))
                throw new ArgumentException($"无效的角色标识：{role}", nameof(role));

            string insertSql = "INSERT INTO Users (Username, Password, Real_Name, Role, Assigned_Site) VALUES (@user, @pwd, @realName, @role, @assignedSite)";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@user", username.Trim()),
                new SqlParameter("@pwd", CryptoHelper.HashPassword(password)),
                new SqlParameter("@realName", (realName ?? string.Empty).Trim()),
                new SqlParameter("@role", role.Trim()),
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

        private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
        {
            "SuperAdmin", "Admin", "System", "SiteAdmin", "Helpdesk", "Auditor", "User"
        };

        public static bool IsAdminRole(string? role) =>
            string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(role, "SuperAdmin", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(role, "System", StringComparison.OrdinalIgnoreCase);

        public async Task<bool> DeleteUserAsync(string username)
        {
            CurrentUser.EnsureAdmin("删除用户");
            if (string.IsNullOrWhiteSpace(username))
                throw new ArgumentException("用户名不能为空。", nameof(username));
            if (string.Equals(CurrentUser.Username, username.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("禁止删除当前已登录的管理员账号，防止系统管理锁死。");

            // 防止误删系统最后一个管理员
            string checkSql = "SELECT Role FROM Users WHERE Username = @user";
            var dt = await SqlHelper.ExecuteTableAsync(checkSql, new SqlParameter("@user", username.Trim()));
            if (dt != null && dt.Rows.Count > 0 && IsAdminRole(dt.Rows[0]["Role"]?.ToString()))
            {
                object? cntObj = await SqlHelper.ExecuteScalarAsync(
                    "SELECT COUNT(1) FROM Users WHERE LOWER(Role) IN ('admin', 'superadmin', 'system')");
                int adminCount = cntObj != null && cntObj != DBNull.Value ? Convert.ToInt32(cntObj) : 0;
                if (adminCount <= 1)
                    throw new InvalidOperationException("禁止删除系统唯一剩余的管理员账号。");
            }

            string deleteSql = "DELETE FROM Users WHERE Username = @user";
            int rows = await SqlHelper.ExecuteNonQueryAsync(deleteSql, new SqlParameter("@user", username.Trim()));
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

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (int Failures, DateTimeOffset LockUntil)> s_loginAttempts = new(StringComparer.OrdinalIgnoreCase);

        public async Task<bool> ChangePasswordAsync(string username, string newPassword)
        {
            if (string.IsNullOrWhiteSpace(CurrentUser.Username))
            {
                throw new UnauthorizedAccessException("权限不足：请先登录后再修改密码。");
            }
            if (string.IsNullOrWhiteSpace(username))
            {
                throw new ArgumentException("用户名不能为空。", nameof(username));
            }
            if (!CurrentUser.IsAdmin && !string.Equals(CurrentUser.Username, username.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAccessException("权限不足：仅允许修改本人密码或由系统管理员重置。");
            }
            if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
            {
                throw new ArgumentException("新密码长度不能少于 6 位。", nameof(newPassword));
            }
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
        /// 登录认证：按账号取回存储值做哈希/明文校验，内置防暴力破解锁定；
        /// 旧版明文或旧版低迭代哈希校验通过后自动升级至高强度 PBKDF2。
        /// </summary>
        public async Task<User?> AuthenticateAsync(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username) || password == null) return null;
            string key = username.Trim();

            if (s_loginAttempts.TryGetValue(key, out var state) && state.LockUntil > DateTimeOffset.UtcNow)
            {
                int remainSec = Math.Max(1, (int)Math.Ceiling((state.LockUntil - DateTimeOffset.UtcNow).TotalSeconds));
                throw new InvalidOperationException($"该账号连续登录失败次数过多，请 {remainSec} 秒后重试。");
            }

            string sql = "SELECT User_ID, Username, Password, Real_Name, Role, Assigned_Site FROM Users WHERE Username = @user";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@user", key));
            if (dt == null || dt.Rows.Count == 0)
            {
                RecordLoginFailure(key);
                return null;
            }

            DataRow row = dt.Rows[0];
            string stored = row["Password"]?.ToString() ?? string.Empty;

            if (!CryptoHelper.VerifyPassword(password, stored))
            {
                RecordLoginFailure(key);
                return null;
            }

            s_loginAttempts.TryRemove(key, out _);

            // 迁移：旧明文或旧版 100k 哈希 → 自动升级至当前高强度 PBKDF2 哈希
            if (CryptoHelper.NeedsRehash(stored))
            {
                try
                {
                    await SqlHelper.ExecuteNonQueryAsync(
                        "UPDATE Users SET Password = @hash WHERE Username = @user",
                        new SqlParameter("@hash", CryptoHelper.HashPassword(password)),
                        new SqlParameter("@user", key));
                }
                catch (Exception ex)
                {
                    AppLogger.Warn($"UserRepository.AuthenticateAsync 自动升级账号 [{key}] 密码哈希失败（请检查 Users.Password 列宽）", ex);
                }
            }

            return new User
            {
                UserId = Convert.ToInt32(row["User_ID"]),
                Username = row["Username"]?.ToString() ?? key,
                Password = string.Empty,
                RealName = row["Real_Name"]?.ToString() ?? key,
                Role = row["Role"]?.ToString() ?? "User",
                AssignedSite = row.Table.Columns.Contains("Assigned_Site") ? (row["Assigned_Site"]?.ToString() ?? string.Empty) : string.Empty
            };
        }

        private static void RecordLoginFailure(string username)
        {
            s_loginAttempts.AddOrUpdate(
                username,
                _ => (1, DateTimeOffset.MinValue),
                (_, prev) =>
                {
                    int next = prev.Failures + 1;
                    DateTimeOffset lockUntil = next >= 5
                        ? DateTimeOffset.UtcNow.AddSeconds(Math.Min(300, 15 * (1 << Math.Min(4, next - 5))))
                        : DateTimeOffset.MinValue;
                    return (next, lockUntil);
                });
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
        /// 更新用户真实姓名与角色（仅管理员可调用）
        /// </summary>
        public async Task<bool> UpdateUserAsync(string username, string realName, string role, string assignedSite = "")
        {
            CurrentUser.EnsureAdmin("修改用户角色与管辖厂区");
            if (string.IsNullOrWhiteSpace(username))
                throw new ArgumentException("用户名不能为空。", nameof(username));
            if (string.IsNullOrWhiteSpace(role) || !AllowedRoles.Contains(role.Trim()))
                throw new ArgumentException($"无效的角色标识：{role}", nameof(role));

            if (!IsAdminRole(role.Trim()))
            {
                if (string.Equals(CurrentUser.Username, username.Trim(), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("禁止将当前已登录的管理员降级为非管理员角色。");

                var curDt = await SqlHelper.ExecuteTableAsync("SELECT Role FROM Users WHERE Username = @user", new SqlParameter("@user", username.Trim()));
                if (curDt != null && curDt.Rows.Count > 0 && IsAdminRole(curDt.Rows[0]["Role"]?.ToString()))
                {
                    object? cntObj = await SqlHelper.ExecuteScalarAsync(
                        "SELECT COUNT(1) FROM Users WHERE LOWER(Role) IN ('admin', 'superadmin', 'system')");
                    int adminCount = cntObj != null && cntObj != DBNull.Value ? Convert.ToInt32(cntObj) : 0;
                    if (adminCount <= 1)
                        throw new InvalidOperationException("禁止降级系统唯一剩余的管理员账号。");
                }
            }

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
        /// 批量为多名用户快速开通账号（每账号独立随机盐哈希）
        /// </summary>
        public async Task<int> BatchCreateUsersAsync(List<(string username, string realName, string role)> users)
        {
            CurrentUser.EnsureAdmin("批量开通用户");
            if (users == null || users.Count == 0) return 0;
            int count = 0;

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

                // 每账号独立生成随机盐（杜绝批量建号共享同一盐值）
                string uniqueHash = CryptoHelper.HashPassword("123456");

                string insertSql = "INSERT INTO Users (Username, Password, Real_Name, Role) VALUES (@user, @pwd, @realName, @role)";
                SqlParameter[] parameters = new SqlParameter[]
                {
                    new SqlParameter("@user", safeUser),
                    new SqlParameter("@pwd", uniqueHash),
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
                catch (Exception ex)
                {
                    AppLogger.Warn($"UserRepository.BatchCreateUsersAsync 跳过账号 [{safeUser}]", ex);
                }
            }
            return count;
        }

        /// <summary>生成无偏加密随机临时密码（去掉易混淆字符 0/O/1/l/I）</summary>
        private static string GenerateTemporaryPassword()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
            var sb = new System.Text.StringBuilder(12);
            for (int i = 0; i < 12; i++)
            {
                sb.Append(chars[RandomNumberGenerator.GetInt32(chars.Length)]);
            }
            return sb.ToString();
        }
    }
}