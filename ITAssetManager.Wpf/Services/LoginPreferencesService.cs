using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ITAssetManager.Wpf.Services
{
    public class LoginPreferences
    {
        public string Username { get; set; } = string.Empty;
        public string EncryptedPassword { get; set; } = string.Empty;
        public bool RememberUsername { get; set; }
        public bool RememberPassword { get; set; }
        public string CustomConnectionString { get; set; } = string.Empty;
    }

    public static class LoginPreferencesService
    {
        private static readonly string ConfigDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ITAssetManager");

        private static readonly string ConfigPath = Path.Combine(ConfigDir, "login_prefs.json");

        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("ITAssetManager_DPAPI_Entropy_2026");

        public static LoginPreferences Load()
        {
            try
            {
                if (!File.Exists(ConfigPath))
                    return new LoginPreferences();

                string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                var prefs = JsonSerializer.Deserialize<LoginPreferences>(json);
                if (prefs == null) return new LoginPreferences();

                // 透明解密 DPAPI 保护的自定义连接串（向下兼容历史明文格式）
                if (!string.IsNullOrWhiteSpace(prefs.CustomConnectionString) &&
                    prefs.CustomConnectionString.StartsWith("DPAPI:", StringComparison.Ordinal))
                {
                    prefs.CustomConnectionString = DecryptPassword(prefs.CustomConnectionString.Substring("DPAPI:".Length));
                }

                return prefs;
            }
            catch
            {
                return new LoginPreferences();
            }
        }

        public static string DecryptPassword(string cipherText)
        {
            if (string.IsNullOrWhiteSpace(cipherText)) return string.Empty;
            try
            {
                byte[] cipherBytes = Convert.FromBase64String(cipherText);
                byte[] plainBytes = ProtectedData.Unprotect(cipherBytes, Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plainBytes);
            }
            catch
            {
                return string.Empty;
            }
        }

        public static string EncryptPassword(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return string.Empty;
            try
            {
                byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
                byte[] cipherBytes = ProtectedData.Protect(plainBytes, Entropy, DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(cipherBytes);
            }
            catch
            {
                return string.Empty;
            }
        }

        public static void Save(string username, string password, bool rememberUsername, bool rememberPassword)
        {
            try
            {
                if (!Directory.Exists(ConfigDir))
                {
                    Directory.CreateDirectory(ConfigDir);
                }

                var current = Load();
                current.Username = rememberUsername ? username : string.Empty;
                current.RememberUsername = rememberUsername;
                current.RememberPassword = rememberPassword;
                current.EncryptedPassword = rememberPassword ? EncryptPassword(password) : string.Empty;
                string rawConn = current.CustomConnectionString;

                if (!rememberUsername && !rememberPassword && string.IsNullOrEmpty(rawConn))
                {
                    if (File.Exists(ConfigPath))
                    {
                        File.Delete(ConfigPath);
                    }
                    return;
                }

                if (!string.IsNullOrEmpty(rawConn))
                {
                    string encConn = EncryptPassword(rawConn);
                    current.CustomConnectionString = string.IsNullOrEmpty(encConn) ? string.Empty : "DPAPI:" + encConn;
                }

                string json = JsonSerializer.Serialize(current, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigPath, json, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("LoginPreferencesService.Save 失败", ex);
            }
        }

        public static void SaveCustomConnectionString(string connStr)
        {
            try
            {
                if (!Directory.Exists(ConfigDir))
                {
                    Directory.CreateDirectory(ConfigDir);
                }

                var current = Load();
                if (string.IsNullOrWhiteSpace(connStr))
                {
                    current.CustomConnectionString = string.Empty;
                }
                else
                {
                    string enc = EncryptPassword(connStr);
                    current.CustomConnectionString = string.IsNullOrEmpty(enc) ? string.Empty : "DPAPI:" + enc;
                }

                string json = JsonSerializer.Serialize(current, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(ConfigPath, json, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("LoginPreferencesService.SaveCustomConnectionString 失败", ex);
            }
        }
    }
}
