using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ITAssetManager
{
    public static class CryptoHelper
    {
        // 🌟 密钥与向量（自定义的 32 字节 Key 与 16 字节 IV）
        private static readonly byte[] Key = Encoding.UTF8.GetBytes("BGX_ITAssetManager_Key_20260804!");
        private static readonly byte[] IV = Encoding.UTF8.GetBytes("BGX_Vector_12345");

        // 🌟 1. 加密函数：把明文连接字符串变成密文乱码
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

        // 🌟 2. 解密函数：读取 App.config 密文并解密为真实连接串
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