using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ITAssetManager
{
    public static class CryptoHelper
    {
        // 密钥与向量（自定义的 32 字节 Key 与 16 字节 IV）
        private static readonly byte[] Key = Encoding.UTF8.GetBytes("BGX_ITAssetManager_Key_20260804!");
        private static readonly byte[] IV = Encoding.UTF8.GetBytes("BGX_Vector_12345");

        // 1. 加密函数：把明文连接字符串变成密文（Fail-Closed：加密失败抛出异常，绝不静默返回明文）
        public static string Encrypt(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return plainText;
            using (Aes aes = Aes.Create())
            {
                aes.Key = Key;
                aes.IV = IV;
                using ICryptoTransform encryptor = aes.CreateEncryptor(aes.Key, aes.IV);
                using MemoryStream ms = new MemoryStream();
                using (CryptoStream cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
                using (StreamWriter sw = new StreamWriter(cs))
                {
                    sw.Write(plainText);
                }
                return Convert.ToBase64String(ms.ToArray());
            }
        }

        // ==================== 密码哈希（PBKDF2-SHA256 + 随机盐 + 版本化迭代数） ====================

        /// <summary>哈希格式前缀：PBKDF2$迭代数$盐$哈希（兼容旧版 PBKDF2$盐$哈希）</summary>
        public const string HashPrefix = "PBKDF2$";

        private const int LegacyPbkdf2Iterations = 100_000;
        private const int CurrentPbkdf2Iterations = 600_000;
        private const int MinAllowedIterations = 100_000;
        private const int MaxAllowedIterations = 2_000_000;
        private const int SaltSize = 16;
        private const int HashSize = 32;

        /// <summary>
        /// 对明文密码做 PBKDF2-SHA256 加盐哈希（OWASP 600,000 轮），返回 "PBKDF2$600000$盐$哈希"。
        /// 盐为每次随机生成，同一密码两次哈希结果不同。
        /// </summary>
        public static string HashPassword(string password)
        {
            byte[] salt = new byte[SaltSize];
            RandomNumberGenerator.Fill(salt);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, CurrentPbkdf2Iterations, HashAlgorithmName.SHA256, HashSize);
            return $"{HashPrefix}{CurrentPbkdf2Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
        }

        /// <summary>
        /// 校验密码：支持新版 4 段格式 PBKDF2$迭代数$盐$哈希、旧版 3 段格式 PBKDF2$盐$哈希（100k 轮）
        /// 及历史迁移期明文，采用恒定时间比较防时序侧信道攻击。
        /// </summary>
        public static bool VerifyPassword(string password, string stored)
        {
            if (string.IsNullOrEmpty(stored) || password == null) return false;

            if (stored.StartsWith(HashPrefix, StringComparison.Ordinal))
            {
                string[] parts = stored.Split('$');
                int iterations;
                string saltB64;
                string hashB64;

                if (parts.Length == 4)
                {
                    if (!int.TryParse(parts[1], out iterations) ||
                        iterations < MinAllowedIterations || iterations > MaxAllowedIterations)
                    {
                        return false;
                    }
                    saltB64 = parts[2];
                    hashB64 = parts[3];
                }
                else if (parts.Length == 3)
                {
                    iterations = LegacyPbkdf2Iterations;
                    saltB64 = parts[1];
                    hashB64 = parts[2];
                }
                else
                {
                    return false;
                }

                byte[] salt;
                byte[] expected;
                try
                {
                    salt = Convert.FromBase64String(saltB64);
                    expected = Convert.FromBase64String(hashB64);
                }
                catch
                {
                    return false;
                }

                if (salt.Length < 8 || expected.Length != HashSize) return false;

                byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashSize);
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }

            // 旧版明文存储：恒定时间比较（仅用于迁移期，登录后会被自动升级为哈希）
            byte[] storedBytes = Encoding.UTF8.GetBytes(stored);
            byte[] inputBytes = Encoding.UTF8.GetBytes(password);
            return CryptographicOperations.FixedTimeEquals(storedBytes, inputBytes);
        }

        /// <summary>判断存储值是否为哈希格式</summary>
        public static bool IsHashed(string stored)
            => !string.IsNullOrEmpty(stored) && stored.StartsWith(HashPrefix, StringComparison.Ordinal);

        /// <summary>判断存储值是否需要升级至当前最高强度哈希（明文或旧版 100k 轮哈希）</summary>
        public static bool NeedsRehash(string stored)
        {
            if (!IsHashed(stored)) return true;
            string[] parts = stored.Split('$');
            if (parts.Length != 4) return true;
            return !int.TryParse(parts[1], out int iterations) || iterations < CurrentPbkdf2Iterations;
        }

        // 2. 解密函数：读取 App.config 密文并解密为真实连接串
        public static string Decrypt(string cipherText)
        {
            if (string.IsNullOrEmpty(cipherText)) return cipherText;
            try
            {
                byte[] buffer = Convert.FromBase64String(cipherText);
                using (Aes aes = Aes.Create())
                {
                    aes.Key = Key;
                    aes.IV = IV;
                    ICryptoTransform decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
                    using (MemoryStream ms = new MemoryStream(buffer))
                    {
                        using (CryptoStream cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read))
                        {
                            using (StreamReader sr = new StreamReader(cs))
                            {
                                return sr.ReadToEnd();
                            }
                        }
                    }
                }
            }
            catch
            {
                // 如果解密失败（比如用户填入的本来就是明文），自动原样返回，防止程序崩溃
                return cipherText;
            }
        }
    }
}