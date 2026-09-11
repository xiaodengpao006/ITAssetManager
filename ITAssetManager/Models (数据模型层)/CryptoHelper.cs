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

        // 1. 加密函数：把明文连接字符串变成密文乱码
        public static string Encrypt(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return plainText;
            try
            {
                using (Aes aes = Aes.Create())
                {
                    aes.Key = Key;
                    aes.IV = IV;
                    ICryptoTransform encryptor = aes.CreateEncryptor(aes.Key, aes.IV);
                    using (MemoryStream ms = new MemoryStream())
                    {
                        using (CryptoStream cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
                        {
                            using (StreamWriter sw = new StreamWriter(cs))
                            {
                                sw.Write(plainText);
                            }
                        }
                        return Convert.ToBase64String(ms.ToArray());
                    }
                }
            }
            catch
            {
                return plainText;
            }
        }

        // ==================== 密码哈希（PBKDF2 + 盐） ====================

        /// <summary>哈希格式前缀：PBKDF2$盐$哈希，用于区分旧版明文存储与新版哈希</summary>
        public const string HashPrefix = "PBKDF2$";

        private const int Pbkdf2Iterations = 100_000;
        private const int SaltSize = 16;
        private const int HashSize = 32;

        /// <summary>
        /// 对明文密码做 PBKDF2-SHA256 加盐哈希，返回 "PBKDF2$盐$哈希" 格式字符串。
        /// 盐为每次随机生成，同一密码两次哈希结果不同。
        /// </summary>
        public static string HashPassword(string password)
        {
            byte[] salt = new byte[SaltSize];
            RandomNumberGenerator.Fill(salt);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, HashSize);
            return $"{HashPrefix}{Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
        }

        /// <summary>
        /// 校验密码：新版哈希走 PBKDF2 校验（恒定时间比较），旧版明文直接比对（兼容迁移，
        /// 登录成功后由调用方把明文升级为哈希）。
        /// </summary>
        public static bool VerifyPassword(string password, string stored)
        {
            if (string.IsNullOrEmpty(stored)) return false;

            if (stored.StartsWith(HashPrefix, StringComparison.Ordinal))
            {
                string[] parts = stored.Split('$');
                if (parts.Length != 3) return false;

                byte[] salt;
                byte[] expected;
                try
                {
                    salt = Convert.FromBase64String(parts[1]);
                    expected = Convert.FromBase64String(parts[2]);
                }
                catch
                {
                    return false;
                }

                byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, expected.Length);
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }

            // 旧版明文存储：直接比对（仅用于迁移期，登录后会被替换为哈希）
            return string.Equals(stored, password, StringComparison.Ordinal);
        }

        /// <summary>判断存储值是否为新版哈希格式</summary>
        public static bool IsHashed(string stored)
            => !string.IsNullOrEmpty(stored) && stored.StartsWith(HashPrefix, StringComparison.Ordinal);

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