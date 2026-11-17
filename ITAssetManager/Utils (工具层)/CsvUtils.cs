using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ITAssetManager
{
    /// <summary>
    /// CSV 工具：RFC4180 转义（含 Excel 公式注入防护）与 RFC4180 解析。
    /// WinForms / WPF 各窗体共用同一份实现，避免重复代码，且便于单元测试防回归。
    /// </summary>
    public static class CsvUtils
    {
        /// <summary>
        /// RFC4180 转义 + Excel 公式注入防护：
        /// - 以 = + - @ 开头的值前置单引号（防止 Excel 把单元格当公式执行）；
        /// - 含逗号 / 双引号 / 换行的值用双引号包裹，内部双引号翻倍（""）。
        /// </summary>
        public static string Escape(string? value)
        {
            string v = value ?? string.Empty;

            if (v.Length > 0 && "=+-@\t\r".Contains(v[0]))
            {
                v = "'" + v;
            }

            if (v.Contains(',') || v.Contains('"') || v.Contains('\n') || v.Contains('\r'))
            {
                v = "\"" + v.Replace("\"", "\"\"") + "\"";
            }

            return v;
        }

        /// <summary>
        /// RFC4180 解析：支持双引号包裹字段、"" 转义引号、CRLF / LF 换行。
        /// 引号未闭合时抛出 <see cref="InvalidDataException"/>。
        /// </summary>
        public static List<string[]> Parse(string content)
        {
            List<string[]> records = new List<string[]>();
            List<string> row = new List<string>();
            StringBuilder field = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < content.Length; i++)
            {
                char ch = content[i];
                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < content.Length && content[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(ch);
                    }
                    continue;
                }

                if (ch == '"' && field.Length == 0)
                {
                    inQuotes = true;
                }
                else if (ch == ',')
                {
                    row.Add(field.ToString());
                    field.Clear();
                }
                else if (ch == '\r' || ch == '\n')
                {
                    if (ch == '\r' && i + 1 < content.Length && content[i + 1] == '\n')
                    {
                        i++;
                    }
                    row.Add(field.ToString());
                    field.Clear();
                    if (!IsBlankRow(row))
                    {
                        records.Add(row.ToArray());
                    }
                    row.Clear();
                }
                else
                {
                    field.Append(ch);
                }
            }

            if (inQuotes)
            {
                throw new InvalidDataException("CSV 引号未闭合，文件格式不正确。");
            }

            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                if (!IsBlankRow(row))
                {
                    records.Add(row.ToArray());
                }
            }

            return records;
        }

        /// <summary>
        /// 供 Excel 打开的 CSV 统一导出编码：带 BOM 的 UTF-8（EF BB BF）。
        /// Excel 检测到 BOM 后会强制以 UTF-8 打开，中文字符绝不乱码。
        /// </summary>
        public static readonly Encoding Utf8Bom = new UTF8Encoding(true);

        static CsvUtils()
        {
            // 注册 GBK / CodePage 936 支持（.NET Core / .NET 10 必需）
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        /// <summary>
        /// 自适应编码读取文本（支持 UTF-8 with BOM、UTF-8 without BOM、UTF-16、Excel GBK/ANSI）
        /// </summary>
        public static string ReadAllTextSmart(string filePath)
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            return DecodeBytesSmart(bytes);
        }

        /// <summary>
        /// 自适应按行读取文本
        /// </summary>
        public static string[] ReadAllLinesSmart(string filePath)
        {
            string text = ReadAllTextSmart(filePath);
            return text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        }

        /// <summary>
        /// 字节流自适应解码（BOM 优先 -> 严格 UTF-8 校验 -> 失败平滑回退 GBK）
        /// </summary>
        public static string DecodeBytesSmart(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return string.Empty;

            // 1. 探测常见 BOM 头
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            }
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            }
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            }

            // 2. 严格按 RFC 3629 校验是否为合法 UTF-8 字节序
            if (IsValidUtf8(bytes))
            {
                return Encoding.UTF8.GetString(bytes);
            }

            // 3. 校验失败即为非 UTF-8（典型的 Excel 默认 ANSI/GBK 另存场景），平滑回退到 GBK/936
            try
            {
                Encoding gbk = Encoding.GetEncoding(936);
                return gbk.GetString(bytes);
            }
            catch
            {
                return Encoding.Default.GetString(bytes);
            }
        }

        private static bool IsValidUtf8(byte[] bytes)
        {
            int i = 0;
            while (i < bytes.Length)
            {
                byte b = bytes[i];
                if (b <= 0x7F)
                {
                    i++;
                }
                else if ((b & 0xE0) == 0xC0)
                {
                    if (i + 1 >= bytes.Length || (bytes[i + 1] & 0xC0) != 0x80) return false;
                    i += 2;
                }
                else if ((b & 0xF0) == 0xE0)
                {
                    if (i + 2 >= bytes.Length || (bytes[i + 1] & 0xC0) != 0x80 || (bytes[i + 2] & 0xC0) != 0x80) return false;
                    i += 3;
                }
                else if ((b & 0xF8) == 0xF0)
                {
                    if (i + 3 >= bytes.Length || (bytes[i + 1] & 0xC0) != 0x80 || (bytes[i + 2] & 0xC0) != 0x80 || (bytes[i + 3] & 0xC0) != 0x80) return false;
                    i += 4;
                }
                else
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>整行为空（无任何字段内容）时视为空行，跳过（连续换行、文件末尾空行等）</summary>
        private static bool IsBlankRow(List<string> row)
        {
            return row.Count == 1 && row[0].Length == 0;
        }
    }
}
