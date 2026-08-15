using System;
using System.Security.Cryptography;

namespace ITAssetManager
{
    /// <summary>
    /// 密码安全工具：使用 PBKDF2（Rfc2898DeriveBytes）加盐哈希，杜绝明文存储。
    /// 存储格式：<salt(16字节 Base64)>.<hash(32字节 Base64)>
    /// </summary>
    public static class PasswordHelper
    {
        private const int SaltSize = 16;      // 128 位盐
        private const int HashSize = 32;      // 256 位哈希
        private const int Iterations = 10000; // 迭代次数

        /// <summary>
        /// 对明文密码生成加盐哈希
        /// </summary>
        public static string HashPassword(string plainPassword)
        {
            if (plainPassword == null) throw new ArgumentNullException(nameof(plainPassword));

            byte[] salt = new byte[SaltSize];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }

            byte[] hash = ComputeHash(plainPassword, salt);
            return Convert.ToBase64String(salt) + "." + Convert.ToBase64String(hash);
        }

        /// <summary>
        /// 校验明文密码与存储的哈希是否匹配
        /// </summary>
        public static bool Verify(string plainPassword, string storedHash)
        {
            if (string.IsNullOrEmpty(plainPassword) || string.IsNullOrEmpty(storedHash)) return false;

            // 兼容旧数据：如果存储值不是"盐.哈希"格式，则视为历史明文（按原样比对，保持登录可用）
            int dotIndex = storedHash.IndexOf('.');
            if (dotIndex <= 0 || dotIndex >= storedHash.Length - 1)
            {
                return string.Equals(plainPassword, storedHash, StringComparison.Ordinal);
            }

            try
            {
                byte[] salt = Convert.FromBase64String(storedHash.Substring(0, dotIndex));
                byte[] expectedHash = Convert.FromBase64String(storedHash.Substring(dotIndex + 1));
                byte[] actualHash = ComputeHash(plainPassword, salt);
                return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
            }
            catch
            {
                return false;
            }
        }

        private static byte[] ComputeHash(string plainPassword, byte[] salt)
        {
            using (Rfc2898DeriveBytes pbkdf2 = new Rfc2898DeriveBytes(plainPassword, salt, Iterations, HashAlgorithmName.SHA256))
            {
                return pbkdf2.GetBytes(HashSize);
            }
        }
    }
}