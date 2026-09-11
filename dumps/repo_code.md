This file is a merged representation of a subset of the codebase, containing specifically included files and files not matching ignore patterns, combined into a single document by Repomix.

# File Summary

## Purpose
This file contains a packed representation of a subset of the repository's contents that is considered the most important context.
It is designed to be easily consumable by AI systems for analysis, code review,
or other automated processes.

## File Format
The content is organized as follows:
1. This summary section
2. Repository information
3. Directory structure
4. Repository files (if enabled)
5. Multiple file entries, each consisting of:
  a. A header with the file path (## File: path/to/file)
  b. The full contents of the file in a code block

## Usage Guidelines
- This file should be treated as read-only. Any changes should be made to the
  original repository files, not this packed version.
- When processing this file, use the file path to distinguish
  between different files in the repository.
- Be aware that this file may contain sensitive information. Handle it with
  the same level of security as you would the original repository.

## Notes
- Some files may have been excluded based on .gitignore rules and Repomix's configuration
- Binary files are not included in this packed representation. Please refer to the Repository Structure section for a complete list of file paths, including binary files
- Only files matching these patterns are included: **/*Repository*.cs, **/*Sql*.cs, **/*Helper*.cs, **/*Model*.cs, **/*Entity*.cs
- Files matching these patterns are excluded: **/bin/**, **/obj/**
- Files matching patterns in .gitignore are excluded
- Files matching default ignore patterns are excluded
- Files are sorted by Git change count (files with more changes are at the bottom)

# Directory Structure
```
ITAssetManager/
  Models (数据模型层)/
    AssetDiscoveryModels.cs
    CryptoHelper.cs
    PasswordHelper.cs
    SqlHelper.cs
  Repositories (数据访问层)/
    AgentReportRepository.cs
    AssetRepository.cs
    DictRepository.cs
    InventoryRepository.cs
    KnowledgeBaseRepository.cs
    SoftwareRepository.cs
    UserRepository.cs
    WorkOrderRepository.cs
  Utils (工具层)/
    ComboHelper.cs
    DialogHelper.cs
ITAssetManager.Wpf/
  Utils/
    UiHelper.cs
  ViewModels/
    AssetEditViewModel.cs
    MainViewModel.cs
    UiModels.cs
```

# Files

## File: ITAssetManager/Models (数据模型层)/AssetDiscoveryModels.cs
```csharp
using System;
using System.Collections.Generic;

namespace ITAssetManager
{
    /// <summary>
    /// 远程连接凭据：默认使用当前 Windows 登录凭据；也可指定域账号
    /// </summary>
    public class DiscoveryCredentials
    {
        public bool UseCurrentUser { get; set; } = true;
        public string Domain { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    /// <summary>
    /// 单台机器的采集结果（Success=false 时为失败原因；字段与 Assets_Master 对齐，便于一键入库）
    /// </summary>
    public class MachineDiscoveryResult
    {
        public string Host { get; set; } = string.Empty;          // 用户输入的主机名/IP
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;  // 失败原因（离线/权限不足/超时等）
        public bool IsSelected { get; set; } = true;              // 结果表格勾选列（入库用）

        // —— 资产字段（映射 Assets_Master）——
        public string SwNo { get; set; } = string.Empty;          // 资产编号（采集后自动生成）
        public string Site { get; set; } = string.Empty;          // 厂区（入库前可填）
        public string DeviceType { get; set; } = string.Empty;    // 台式机/笔记本/服务器
        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string HostSN { get; set; } = string.Empty;        // BIOS 序列号
        public string HostName { get; set; } = string.Empty;
        public string Processor { get; set; } = string.Empty;
        public string RAM { get; set; } = string.Empty;
        public string HardDisk { get; set; } = string.Empty;
        public string OS { get; set; } = string.Empty;
        public string Antivirus { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;     // 当前登录用户（AD 反查前为域账号/本地账号；反查后为真实姓名）

        // —— AD 域反查（采集流程中由 AdDirectoryService 填充；非域/本地账户时为空）——
        /// <summary>采集到的原始登录账号（DOMAIN\user 或 本地主机\user），供 AD 反查使用</summary>
        public string RawLogonAccount { get; set; } = string.Empty;
        /// <summary>是否已成功从 AD 反查出人员/组织信息（导入台账时据此覆盖负责人/部门/厂区）</summary>
        public bool AdEnriched { get; set; }
        public string AdDisplayName { get; set; } = string.Empty;   // displayName：真实姓名（张三）
        public string AdSamAccountName { get; set; } = string.Empty; // sAMAccountName：登录名（zhangsan）
        public string AdDepartment { get; set; } = string.Empty;   // AD department -> 使用部门
        public string AdEmail { get; set; } = string.Empty;        // mail
        public string AdPhone { get; set; } = string.Empty;        // telephoneNumber / mobile
        public string AdOuPath { get; set; } = string.Empty;        // 计算机对象 distinguishedName（OU 路径）
        public string AdSite { get; set; } = string.Empty;         // 由 OU 链解析的厂区
        public string AdLastLogonText { get; set; } = string.Empty;// 域控最后活跃时间（yyyy-MM-dd 或 未知）
        /// <summary>域活跃状态：在线 / 30天未登录 / 未加域 / 本地账户</summary>
        public string AdDomainStatus { get; set; } = string.Empty;

        /// <summary>当前登录人展示：AD 反查成功显示“张三 (zhangsan)”，否则回退原始账号</summary>
        public string AdLoginDisplay
            => AdEnriched && !string.IsNullOrEmpty(AdDisplayName)
                ? $"{AdDisplayName} ({AdSamAccountName})"
                : (AdDomainStatus == "本地账户" && !string.IsNullOrEmpty(RawLogonAccount)
                    ? RawLogonAccount + " (本地)"
                    : (string.IsNullOrEmpty(RawLogonAccount) ? OwnerName : RawLogonAccount));

        public List<SoftwareInfo> Software { get; set; } = new List<SoftwareInfo>();

        // —— 网络 / 电池 / 硬盘 / 开机 / 显示器（新增采集）——
        public string IPAddress { get; set; } = string.Empty;      // 本机 IPv4 列表（分号分隔，过滤虚拟网卡）
        public string MacAddress { get; set; } = string.Empty;     // 本机 MAC 列表（分号分隔，过滤虚拟网卡）
        public string BatteryHealth { get; set; } = string.Empty;  // 电池健康度（笔记本；台式机为空）
        public string DiskInterfaceType { get; set; } = string.Empty; // 硬盘接口/介质类型（SATA SSD / NVMe / SATA HDD）
        public string LastBootTime { get; set; } = string.Empty;   // 上次开机时间（如 “2026-08-10 08:30（3 天前）”）
        public string Monitor { get; set; } = string.Empty;        // 显示器型号（分号分隔，过滤无型号的通用监视器）

        // —— 硬件变更比对（防盗/盘点：硬盘序列号 + 显卡，与台账历史比对）——
        public string DiskSerials { get; set; } = string.Empty;    // 硬盘序列号（分号分隔，过滤 USB 移动盘）
        public string VideoController { get; set; } = string.Empty; // 显卡/显示适配器（分号分隔）

        // —— 系统与安全合规 ——
        public int? DiskFreePercent { get; set; }                  // C 盘剩余百分比（null=不可得）
        public string LastPatchDate { get; set; } = string.Empty;  // 最近一次 Windows 补丁安装日期（yyyy-MM-dd）
        public string SangforClient { get; set; } = string.Empty;  // 深信服准入客户端（已安装/未安装）
        public string SecurityBaseline { get; set; } = string.Empty; // 安全基线摘要（补丁时间 + 准入客户端）

        // —— 表格显示辅助 ——
        public int SoftwareCount => Software.Count;

        /// <summary>状态列摘要：成功/失败（完整失败原因见 ErrorToolTip / 日志 / 导出报告）</summary>
        /// <summary>状态列摘要：成功=成功；失败=“失败 · 分类”，归因更直观（完整原因见 ToolTip/日志/导出报告）</summary>
        public string StatusText => Success ? "成功" : "失败 · " + FailureCategory;

        /// <summary>状态列 ToolTip：仅失败时展示完整错误原因（成功行无提示）</summary>
        public string? ErrorToolTip => Success ? null : ErrorMessage;

        /// <summary>
        /// 失败分类（成功=成功；失败按原因归类 RPC不可达/离线/权限不足/超时/其他），
        /// 供结果表格“失败分类”列与整行着色使用。纯逻辑，可单元测试。
        /// </summary>
        public string FailureCategory => Success ? "成功" : AssetDiscoveryService.ClassifyFailure(ErrorMessage);

        public string CompareResult { get; set; } = string.Empty; // 与台账比对结果(新机/疑似换机/配置变化/一致)

        /// <summary>
        /// 硬件变更标记（比对后由窗口填充）：空=无变更；否则如 “🚨 内存减少(16 GB→8 GB)；硬盘序列号变更”。
        /// 供结果表格“硬件变更”列标红展示，直接服务于资产防盗与盘点。
        /// </summary>
        public string HardwareChange { get; set; } = string.Empty;

        /// <summary>是否有硬件变更（表格整行标红触发条件；纯逻辑，可单元测试）</summary>
        public bool HasHardwareChange => !string.IsNullOrEmpty(HardwareChange);

        /// <summary>C 盘剩余空间偏低（&lt;10% 视为爆满预警，表格标红）</summary>
        public bool DiskFull => DiskFreePercent.HasValue && DiskFreePercent.Value < 10;

        /// <summary>最近补丁距今超过 90 天（安全合规预警）</summary>
        public bool PatchStale { get; set; }

        /// <summary>
        /// 机器唯一键（用于入库去重）：同一台电脑多 IP 采集会产生多条结果，
        /// 以 序列号 → 主机名 → 主机/IP 的优先级归一化，避免台账重复入库。
        /// </summary>
        public string MachineKey
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(HostSN)) return "SN:" + HostSN.Trim().ToUpperInvariant();
                if (!string.IsNullOrWhiteSpace(HostName)) return "HN:" + HostName.Trim().ToUpperInvariant();
                return "IP:" + Host.Trim().ToUpperInvariant();
            }
        }
    }

    /// <summary>
    /// 已安装软件条目（写入 Assets_Software 表）
    /// </summary>
    public class SoftwareInfo
    {
        public string DisplayName { get; set; } = string.Empty;
        public string DisplayVersion { get; set; } = string.Empty;
        public string Publisher { get; set; } = string.Empty;
    }

    /// <summary>
    /// 采集项选项（P3 自定义采集）：在模式预设基础上精确指定要采集的可选慢项。
    /// 核心硬件（序列号/品牌/型号/CPU/内存/硬盘/OS/设备类型/网络 IP/MAC/硬盘接口/上次开机）
    /// 始终采集、不参与勾选——它们是机器身份与入库必需字段，且查询开销小。
    /// </summary>
    public sealed class CollectOptions
    {
        /// <summary>模式显示名（快速/标准/完整/自定义），用于状态栏与设置持久化</summary>
        public string Mode { get; set; } = AssetDiscoveryService.CollectModeStandard;

        /// <summary>软件清单（最慢，需远程注册表逐项枚举）</summary>
        public bool Software { get; set; }

        /// <summary>防毒软件（SecurityCenter2 查询）</summary>
        public bool Antivirus { get; set; }

        /// <summary>显示器型号</summary>
        public bool Monitor { get; set; }

        /// <summary>电池健康度</summary>
        public bool Battery { get; set; }

        /// <summary>
        /// 由模式预设生成：快速=全不选；标准=防毒/显示器/电池（默认）；完整=全部含软件。
        /// 纯逻辑，可单元测试；未知模式按标准处理。
        /// </summary>
        public static CollectOptions FromMode(string mode)
        {
            switch (mode)
            {
                case AssetDiscoveryService.CollectModeQuick:
                    return new CollectOptions { Mode = mode };
                case AssetDiscoveryService.CollectModeFull:
                    return new CollectOptions { Mode = mode, Software = true, Antivirus = true, Monitor = true, Battery = true };
                default:
                    return new CollectOptions { Mode = mode, Antivirus = true, Monitor = true, Battery = true };
            }
        }
    }

    /// <summary>
    /// 四探针分离预检结果：Ping / TCP 135 / WMI 连接 / WMI 查询权限 各自独立判定。
    /// 用于批量预检时精确定位失败环节（离线？防火墙拦 135？凭据拒？权限不足？）。
    /// </summary>
    public class HostProbeResult
    {
        public string Host { get; set; } = string.Empty;
        public bool PingOk { get; set; }
        public int? PingMs { get; set; }
        public bool Tcp135Ok { get; set; }
        public bool WmiOk { get; set; }
        public bool PermissionOk { get; set; }

        /// <summary>失败原因汇总（成功为空；多环节失败时用“；”连接，供日志/详情展示）</summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>四探针全部通过才视为正常</summary>
        public bool IsHealthy => PingOk && Tcp135Ok && WmiOk && PermissionOk;
    }
}
```

## File: ITAssetManager/Models (数据模型层)/CryptoHelper.cs
```csharp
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
```

## File: ITAssetManager/Models (数据模型层)/PasswordHelper.cs
```csharp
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
```

## File: ITAssetManager/Models (数据模型层)/SqlHelper.cs
```csharp
using System;
using System.Data;
using System.Configuration;
using System.IO;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    public static class SqlHelper
    {
        // 连接串解析优先级：
        //   1) 程序目录下存在 DbConnStr.local.txt → 直接使用其内容（明文，多设备部署免改 App.config / 免加密）
        //   2) 否则 → App.config 中 DbConnStr（AES 加密存储）
        private static string connStr = ResolveConnectionString();

        /// <summary>
        /// 解析最终连接串：仅在 App.config 显式开启 AllowLocalPlaintextConnStr=true 时，
        /// 才读取程序目录下的 DbConnStr.local.txt 明文覆盖文件；否则一律使用 App.config 加密连接串。
        /// </summary>
        private static string ResolveConnectionString()
        {
            // 1) 可选的外部覆盖文件（明文）：默认不读取（安全优先）。仅当 appSettings 显式开启时才生效，
            //    用于多设备部署时某台设备连不同的 SQL Server（如中心服务器）。
            if (IsPlaintextOverrideEnabled())
            {
                try
                {
                    string overridePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DbConnStr.local.txt");
                    if (File.Exists(overridePath))
                    {
                        string text = File.ReadAllText(overridePath).Trim();
                        if (!string.IsNullOrEmpty(text))
                        {
                            return text;
                        }
                    }
                }
                catch
                {
                    // 覆盖文件读取失败时静默回退到 App.config
                }
            }

            // 2) 回退：App.config 中 AES 加密的连接串
            return CryptoHelper.Decrypt(
                System.Configuration.ConfigurationManager.ConnectionStrings["DbConnStr"]?.ConnectionString ?? string.Empty);
        }

        /// <summary>
        /// 是否允许读取明文覆盖文件：默认关闭，需在 App.config 的 appSettings 中显式设置
        /// AllowLocalPlaintextConnStr=true 才会生效。
        /// </summary>
        private static bool IsPlaintextOverrideEnabled()
        {
            try
            {
                string? value = System.Configuration.ConfigurationManager.AppSettings["AllowLocalPlaintextConnStr"];
                return bool.TryParse(value, out bool enabled) && enabled;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 解密后的完整连接串（数据库初始化器 DatabaseInitializer 启动建库时使用）
        /// </summary>
        public static string ConnectionString => connStr;

        /// <summary>
        /// 异步版 SELECT：执行查询返回 DataTable
        /// (SqlDataAdapter.Fill 无异步版本，故改用 ExecuteReaderAsync 异步取流 + dt.Load 同步装载)
        /// </summary>
        public static async Task<DataTable> ExecuteTableAsync(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection conn = new SqlConnection(connStr))
            {
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    if (parameters != null && parameters.Length > 0)
                    {
                        cmd.Parameters.AddRange(parameters);
                    }

                    await conn.OpenAsync();

                    using (SqlDataReader reader = await cmd.ExecuteReaderAsync())
                    {
                        // DataTable 无 LoadAsync：异步读取流 + 同步装载（网络 I/O 已异步化）
                        DataTable dt = new DataTable();
                        dt.Load(reader);
                        return dt;
                    }
                }
            }
        }

        /// <summary>
        /// 异步版写操作：执行 INSERT、UPDATE、DELETE，返回受影响的行数
        /// </summary>
        public static async Task<int> ExecuteNonQueryAsync(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection conn = new SqlConnection(connStr))
            {
                using (SqlCommand cmd = new SqlCommand(sql, conn))
                {
                    if (parameters != null && parameters.Length > 0)
                    {
                        cmd.Parameters.AddRange(parameters);
                    }

                    await conn.OpenAsync();
                    return await cmd.ExecuteNonQueryAsync();
                }
            }
        }

        /// <summary>
        /// 异步版事务（核心版）：在单个事务中执行任意一组数据库操作，全部成功才提交，任一出错整体回滚。
        /// action 内创建的 SqlCommand 必须绑定传入的 conn 与 tx（如需要在事务中途取 SCOPE_IDENTITY() 等标量）。
        /// isolationLevel 默认 READ COMMITTED（与 SQL Server 默认隔离级别一致，保持原有行为）。
        /// </summary>
        public static async Task<T> ExecuteInTransactionAsync<T>(
            Func<SqlConnection, SqlTransaction, Task<T>> action,
            IsolationLevel isolationLevel = IsolationLevel.ReadCommitted)
        {
            using (SqlConnection conn = new SqlConnection(connStr))
            {
                await conn.OpenAsync();

                using (SqlTransaction tx = (SqlTransaction)await conn.BeginTransactionAsync(isolationLevel))
                {
                    try
                    {
                        T result = await action(conn, tx);
                        await tx.CommitAsync();
                        return result;
                    }
                    catch
                    {
                        // 回滚失败（如连接已断）时静默处理，不得掩盖原始异常
                        try { await tx.RollbackAsync(); }
                        catch { }
                        throw;
                    }
                }
            }
        }

        /// <summary>
        /// 异步版事务：在单个事务中依次执行多条写语句（默认 READ COMMITTED），全部成功才提交，任一出错整体回滚。
        /// 返回所有语句影响行数的累计值（而非最后一条），供调用方判断整体执行效果。
        /// </summary>
        public static Task<int> ExecuteInTransactionAsync(params (string Sql, SqlParameter[] Parameters)[] commands)
            => ExecuteInTransactionAsync(commands, IsolationLevel.ReadCommitted);

        /// <summary>
        /// 异步版事务：在单个事务中依次执行多条写语句，全部成功才提交，任一出错整体回滚。
        /// 可通过 isolationLevel 指定隔离级别（如 Serializable/ReadCommitted）。
        /// 返回所有语句影响行数的累计值（而非最后一条），供调用方判断整体执行效果。
        /// </summary>
        public static Task<int> ExecuteInTransactionAsync(
            (string Sql, SqlParameter[] Parameters)[] commands,
            IsolationLevel isolationLevel)
        {
            return ExecuteInTransactionAsync(async (conn, tx) =>
            {
                int total = 0;
                foreach (var (Sql, Parameters) in commands)
                {
                    using (SqlCommand cmd = new SqlCommand(Sql, conn, tx))
                    {
                        if (Parameters != null && Parameters.Length > 0)
                        {
                            cmd.Parameters.AddRange(Parameters);
                        }
                        total += await cmd.ExecuteNonQueryAsync();
                    }
                }
                return total;
            }, isolationLevel);
        }

        /// <summary>
        /// 构建“写入资产操作日志”的 INSERT 命令。
        /// WriteLogAsync 与需要把日志写入与业务操作放进同一事务的仓储（如资产报废）共用，保证日志 SQL 单点维护。
        /// </summary>
        public static (string Sql, SqlParameter[] Parameters) BuildLogCommand(string swNo, string actionType, string details, string operatorName = "Admin")
        {
            string sql = @"
        INSERT INTO Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
        VALUES (@swNo, @actionType, @details, @operatorName, GETDATE())";

            SqlParameter[] parameters = new SqlParameter[]
            {
        new SqlParameter("@swNo", swNo),
        new SqlParameter("@actionType", actionType),
        new SqlParameter("@details", details),
        new SqlParameter("@operatorName", operatorName)
            };

            return (sql, parameters);
        }

        /// <summary>
        /// 异步版：写入资产操作日志（日志失败静默处理，不阻断主业务流程）
        /// </summary>
        public static async Task WriteLogAsync(string swNo, string actionType, string details, string operatorName = "Admin")
        {
            var (sql, parameters) = BuildLogCommand(swNo, actionType, details, operatorName);

            try
            {
                await ExecuteNonQueryAsync(sql, parameters);
            }
            catch (Exception ex)
            {
                // 日志记录失败不应阻断主业务流程
                Console.WriteLine("日志写入失败：" + ex.Message);
            }
        }
    }
}
```

## File: ITAssetManager/Repositories (数据访问层)/AgentReportRepository.cs
```csharp
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// Agent 上报记录（Agent_Reports 暂存表）：GPO 登录脚本触发的客户端 Agent 采集后，
    /// 经 HTTP API 回传的原始 JSON。已知资产由接收服务自动刷新台账，
    /// 未知机器留待 WPF Agent 控制台人工审核入库。
    /// </summary>
    public class AgentReport
    {
        public long ReportId { get; set; }
        public string HostName { get; set; } = string.Empty;
        public string HostSN { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;

        /// <summary>原始采集 JSON（与 MachineDiscoveryResult 序列化结构对齐）</summary>
        public string Payload { get; set; } = string.Empty;

        /// <summary>上报来源 IP（服务端取连接地址）</summary>
        public string SourceIp { get; set; } = string.Empty;

        public DateTime ReceivedAt { get; set; }
        public bool Ingested { get; set; }
        public DateTime? IngestedAt { get; set; }
        public string IngestedBy { get; set; } = string.Empty;

        /// <summary>控制台表格勾选标记（入台账用；与 MachineDiscoveryResult.IsSelected 同一约定）</summary>
        public bool IsSelected { get; set; }

        /// <summary>关联台账资产编号（控制台加载时批量解析填充；空 = 台账中无此机器，待入库）</summary>
        public string MatchedSwNo { get; set; } = string.Empty;

        /// <summary>状态列：已入库（谁入的）/ 已知资产（台账已有，自动刷新中）/ 待入库（新机器待审核）</summary>
        public string StatusText => Ingested
            ? "已入库" + (string.IsNullOrEmpty(IngestedBy) ? string.Empty : " · " + IngestedBy)
            : (string.IsNullOrEmpty(MatchedSwNo) ? "待入库" : $"已知资产 · {MatchedSwNo}");

        /// <summary>可勾选入台账：仅未入库且台账中尚无此机器的记录</summary>
        public bool CanIngest => !Ingested && string.IsNullOrEmpty(MatchedSwNo);
    }

    /// <summary>
    /// Agent 上报暂存表数据访问：写入上报、查询最近/待入库记录、匹配台账、标记已入库。
    /// </summary>
    public class AgentReportRepository
    {
        // ==================== 写入 ====================

        /// <summary>写入一条 Agent 上报（接收服务端调用；Received_At 由库默认值填充）</summary>
        public async Task<bool> InsertReportAsync(string hostName, string hostSn, string ipAddress, string payload, string sourceIp)
        {
            string sql = @"
                INSERT INTO Agent_Reports (Host_Name, Host_SN, Ip_Address, Payload, Source_IP)
                VALUES (@hostName, @hostSn, @ipAddress, @payload, @sourceIp)";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@hostName", Truncate(hostName, 100)),
                new SqlParameter("@hostSn", Truncate(hostSn, 100)),
                new SqlParameter("@ipAddress", Truncate(ipAddress, 200)),
                new SqlParameter("@payload", payload ?? string.Empty),
                new SqlParameter("@sourceIp", Truncate(sourceIp, 50)));
            return rows > 0;
        }

        // ==================== 查询 ====================

        /// <summary>最近上报记录（按接收时间倒序）</summary>
        public async Task<List<AgentReport>> GetRecentReportsAsync(int limit = 200)
        {
            string sql = $@"
                SELECT TOP {Math.Clamp(limit, 1, 1000)} *
                FROM Agent_Reports
                ORDER BY Received_At DESC";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql);
            List<AgentReport> list = new List<AgentReport>();
            foreach (DataRow row in dt.Rows) list.Add(Map(row));
            return list;
        }

        /// <summary>待审核记录：未入库且台账中无对应机器（序列号/主机名均未命中）的上报，每台只取最新一条</summary>
        public async Task<List<AgentReport>> GetPendingReportsAsync(int limit = 200)
        {
            string sql = $@"
                SELECT TOP {Math.Clamp(limit, 1, 1000)} r.*
                FROM Agent_Reports r
                CROSS APPLY (
                    SELECT MAX(r2.Report_ID) AS MaxId
                    FROM Agent_Reports r2
                    WHERE r2.Ingested = 0
                      AND ISNULL(r2.Host_SN, '') = ISNULL(r.Host_SN, '')
                      AND ISNULL(r2.Host_Name, '') = ISNULL(r.Host_Name, '')
                ) latest
                WHERE r.Ingested = 0
                  AND r.Report_ID = latest.MaxId
                  AND NOT EXISTS (
                      SELECT 1 FROM Assets_Master a
                      WHERE (a.IsDeleted IS NULL OR a.IsDeleted = 0)
                        AND (
                            (ISNULL(r.Host_SN, '') <> '' AND a.Host_SN = r.Host_SN)
                            OR (ISNULL(r.Host_SN, '') = '' AND ISNULL(r.Host_Name, '') <> '' AND a.Host_Name = r.Host_Name)
                        )
                  )
                ORDER BY r.Received_At DESC";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql);
            List<AgentReport> list = new List<AgentReport>();
            foreach (DataRow row in dt.Rows) list.Add(Map(row));
            return list;
        }

        /// <summary>
        /// 按机器身份匹配台账资产编号：序列号优先，其次主机名（与 MachineDiscoveryResult.MachineKey 优先级一致）；
        /// 未命中返回 null。
        /// </summary>
        public async Task<string?> GetKnownSwNoByHostKeyAsync(string hostSn, string hostName)
        {
            string sql = @"
                SELECT TOP 1 SW_No FROM Assets_Master
                WHERE (IsDeleted IS NULL OR IsDeleted = 0)
                  AND (
                    (@hostSn <> '' AND Host_SN = @hostSn)
                    OR (@hostSn = '' AND @hostName <> '' AND Host_Name = @hostName)
                  )";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@hostSn", hostSn ?? string.Empty),
                new SqlParameter("@hostName", hostName ?? string.Empty));
            return dt.Rows.Count > 0 ? dt.Rows[0]["SW_No"]?.ToString() : null;
        }

        // ==================== 状态更新 ====================

        /// <summary>标记上报记录已入台账（WPF 控制台人工入库后调用）</summary>
        public async Task MarkIngestedAsync(long reportId, string operatorName)
        {
            string sql = @"
                UPDATE Agent_Reports
                SET Ingested = 1, Ingested_At = GETDATE(), Ingested_By = @operatorName
                WHERE Report_ID = @reportId";
            await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@reportId", reportId),
                new SqlParameter("@operatorName", operatorName ?? string.Empty));
        }

        /// <summary>刷新台账资产的 Agent 最近上报时间（心跳）；软删除资产不刷新</summary>
        public async Task TouchAssetAgentSeenAsync(string swNo)
        {
            string sql = @"
                UPDATE Assets_Master
                SET Agent_LastSeen = GETDATE()
                WHERE SW_No = @swNo
                  AND (IsDeleted IS NULL OR IsDeleted = 0)";
            await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@swNo", swNo));
        }

        // ==================== 映射 ====================

        private static AgentReport Map(DataRow row)
        {
            return new AgentReport
            {
                ReportId = Convert.ToInt64(row["Report_ID"]),
                HostName = row["Host_Name"]?.ToString() ?? string.Empty,
                HostSN = row["Host_SN"]?.ToString() ?? string.Empty,
                IpAddress = row["Ip_Address"]?.ToString() ?? string.Empty,
                Payload = row["Payload"]?.ToString() ?? string.Empty,
                SourceIp = row["Source_IP"]?.ToString() ?? string.Empty,
                ReceivedAt = row["Received_At"] is DBNull ? DateTime.MinValue : Convert.ToDateTime(row["Received_At"]),
                Ingested = row["Ingested"] is not DBNull && Convert.ToBoolean(row["Ingested"]),
                IngestedAt = row["Ingested_At"] is DBNull ? null : Convert.ToDateTime(row["Ingested_At"]),
                IngestedBy = row["Ingested_By"]?.ToString() ?? string.Empty
            };
        }

        /// <summary>按列宽截断（防止采集值超长导致 SQL 截断异常）</summary>
        private static string Truncate(string? value, int maxLength)
        {
            string s = value ?? string.Empty;
            return s.Length <= maxLength ? s : s.Substring(0, maxLength);
        }
    }
}
```

## File: ITAssetManager/Repositories (数据访问层)/AssetRepository.cs
```csharp
using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// 资产数据访问层：专门负责与数据库打交道，将 SQL 语句与 UI 界面解耦
    /// </summary>
    public class AssetRepository
    {
        /// <summary>
        /// 1. 获取主界面过滤后的资产台账数据（支持厂区、部门、类型、状态筛选及多字段万能模糊搜索）
        /// </summary>
        /// <summary>
        /// 获取过滤后的强类型资产对象列表；pageSize &lt;= 0 时不分页返回全量（导出报表用）。
        /// sortColumn 为排序白名单列名（见 SortableColumns），为空时默认按资产编号升序。
        /// </summary>
        public async Task<List<Asset>> GetFilteredAssetListAsync(string site, string dept, string deviceType, string status, bool? showRetired, string searchKey, bool? onlySuspicious, int offset = 0, int pageSize = 0, string? sortColumn = null, bool sortAscending = true)
        {
            DataTable dt = await GetFilteredAssetsAsync(site, dept, deviceType, status, showRetired, searchKey, onlySuspicious, offset, pageSize, sortColumn, sortAscending);

            List<Asset> list = new List<Asset>();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new Asset
                {
                    SwNo = row["资产编号"]?.ToString() ?? string.Empty,
                    OwnerName = row["姓名"]?.ToString() ?? string.Empty,
                    Department = row["使用部门"]?.ToString() ?? string.Empty,
                    HostName = row["主机名"]?.ToString() ?? string.Empty,
                    Status = row["状态"]?.ToString() ?? string.Empty,
                    DeviceType = row["设备类型"]?.ToString() ?? string.Empty,
                    Site = row["厂区"]?.ToString() ?? string.Empty,
                    Brand = row["品牌"]?.ToString() ?? string.Empty,
                    Model = row["型号"]?.ToString() ?? string.Empty,
                    HostSN = row["序列号"]?.ToString() ?? string.Empty,
                    Processor = row["处理器"]?.ToString() ?? string.Empty,
                    RAM = row["内存"]?.ToString() ?? string.Empty,
                    HardDisk = row["硬盘"]?.ToString() ?? string.Empty,
                    OS = row["操作系统"]?.ToString() ?? string.Empty,
                    Antivirus = row["防毒软件"]?.ToString() ?? string.Empty,
                    BuyDate = row["购买日期"]?.ToString() ?? string.Empty,
                    UpdatedAt = row["最后修改时间"] == DBNull.Value ? null : Convert.ToDateTime(row["最后修改时间"]),
                    DiscoveryCompare = row["采集比对"]?.ToString() ?? string.Empty,
                    AssetName = row["名称"]?.ToString() ?? string.Empty,
                    IPAddress = row["IP地址"]?.ToString() ?? string.Empty,
                    MacAddress = row["MAC地址"]?.ToString() ?? string.Empty,
                    DiskType = row["硬盘类型"]?.ToString() ?? string.Empty,
                    Monitor = row["显示器"]?.ToString() ?? string.Empty,
                    Battery = row["电池健康"]?.ToString() ?? string.Empty,
                    LastBoot = row["上次开机"]?.ToString() ?? string.Empty,
                    Floor = row["楼层"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }

        /// <summary>
        /// 3. 获取顶部的 KPI 统计卡片数据
        /// </summary>
        private const string KpiStatisticsSql = @"
            SELECT 
                COUNT(*) AS Total,
                ISNULL(SUM(CASE WHEN STATUS IN ('In Use', '在使用', '在用') THEN 1 ELSE 0 END), 0) AS InUseCount,
                ISNULL(SUM(CASE WHEN STATUS IN ('In Stock', '闲置', '库存') THEN 1 ELSE 0 END), 0) AS InStockCount,
                ISNULL(SUM(CASE WHEN STATUS IN ('Spare', '备用') THEN 1 ELSE 0 END), 0) AS SpareCount,
                ISNULL(SUM(CASE WHEN STATUS IN ('In Repair', '维修中') THEN 1 ELSE 0 END), 0) AS InRepairCount,
                ISNULL(SUM(CASE WHEN STATUS IN ('Borrowed', '借出') THEN 1 ELSE 0 END), 0) AS BorrowedCount,
                ISNULL(SUM(CASE WHEN STATUS IN ('Retired', '报废') THEN 1 ELSE 0 END), 0) AS RetiredCount,
                ISNULL(SUM(CASE WHEN Discovery_Compare LIKE '%疑似换机%' OR Discovery_Compare LIKE '%新机%' OR Discovery_Compare LIKE '%新资产%' OR Discovery_Compare LIKE '%配置变化%' OR Discovery_Compare LIKE '%比对失败%' THEN 1 ELSE 0 END), 0) AS SuspiciousCount
            FROM Assets_Master
            WHERE IsDeleted IS NULL OR IsDeleted = 0";

        /// <summary>
        /// 异步版 KPI 统计
        /// </summary>
        public async Task<DataTable> GetKpiStatisticsAsync()
        {
            return await SqlHelper.ExecuteTableAsync(KpiStatisticsSql);
        }

        /// <summary>
        /// 4. 数据库结构自动迁移：为 Assets_Master 补齐回收站所需的 IsDeleted / DeletedAt 列
        /// </summary>
        public async Task<bool> EnsureSchemaAsync()
        {
            try
            {
                // 一次查询同时检查所有迁移列是否存在，减少往返
                DataTable colCheck = await SqlHelper.ExecuteTableAsync(
                    @"SELECT
                        ISNULL(SUM(CASE WHEN name = 'IsDeleted' THEN 1 ELSE 0 END), 0) AS HasIsDeleted,
                        ISNULL(SUM(CASE WHEN name = 'DeletedAt' THEN 1 ELSE 0 END), 0) AS HasDeletedAt,
                        ISNULL(SUM(CASE WHEN name = 'Discovery_Compare' THEN 1 ELSE 0 END), 0) AS HasDiscoveryCompare,
                        ISNULL(SUM(CASE WHEN name = 'Asset_Name' THEN 1 ELSE 0 END), 0) AS HasAssetName,
                        ISNULL(SUM(CASE WHEN name = 'IP_Address' THEN 1 ELSE 0 END), 0) AS HasIPAddress,
                        ISNULL(SUM(CASE WHEN name = 'IP_Address' AND max_length >= 510 THEN 1 ELSE 0 END), 0) AS HasWideIPAddress,
                        ISNULL(SUM(CASE WHEN name = 'MAC_Address' THEN 1 ELSE 0 END), 0) AS HasMacAddress,
                        ISNULL(SUM(CASE WHEN name = 'Disk_Type' THEN 1 ELSE 0 END), 0) AS HasDiskType,
                        ISNULL(SUM(CASE WHEN name = 'Monitor' THEN 1 ELSE 0 END), 0) AS HasMonitor,
                        ISNULL(SUM(CASE WHEN name = 'Battery' THEN 1 ELSE 0 END), 0) AS HasBattery,
                        ISNULL(SUM(CASE WHEN name = 'Last_Boot' THEN 1 ELSE 0 END), 0) AS HasLastBoot,
                        ISNULL(SUM(CASE WHEN name = 'Floor' THEN 1 ELSE 0 END), 0) AS HasFloor,
                        ISNULL(SUM(CASE WHEN name = 'Net_Status' THEN 1 ELSE 0 END), 0) AS HasNetStatus,
                        ISNULL(SUM(CASE WHEN name = 'Last_Check_Time' THEN 1 ELSE 0 END), 0) AS HasLastCheckTime,
                        ISNULL(SUM(CASE WHEN name = 'Ping_Latency' THEN 1 ELSE 0 END), 0) AS HasPingLatency,
                        ISNULL(SUM(CASE WHEN name = 'VLAN' THEN 1 ELSE 0 END), 0) AS HasVlan,
                        ISNULL(SUM(CASE WHEN name = 'Gateway' THEN 1 ELSE 0 END), 0) AS HasGateway,
                        ISNULL(SUM(CASE WHEN name = 'Dns_Servers' THEN 1 ELSE 0 END), 0) AS HasDnsServers,
                        ISNULL(SUM(CASE WHEN name = 'Cabinet' THEN 1 ELSE 0 END), 0) AS HasCabinet,
                        ISNULL(SUM(CASE WHEN name = 'Disk_Serials' THEN 1 ELSE 0 END), 0) AS HasDiskSerials,
                        ISNULL(SUM(CASE WHEN name = 'Video_Controller' THEN 1 ELSE 0 END), 0) AS HasVideoController
                      FROM sys.columns
                      WHERE object_id = OBJECT_ID('Assets_Master') AND name IN ('IsDeleted', 'DeletedAt', 'Discovery_Compare', 'Asset_Name', 'IP_Address', 'MAC_Address', 'Disk_Type', 'Monitor', 'Battery', 'Last_Boot', 'Floor', 'Net_Status', 'Last_Check_Time', 'Ping_Latency', 'VLAN', 'Gateway', 'Dns_Servers', 'Cabinet', 'Disk_Serials', 'Video_Controller')");

                bool hasIsDeleted = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasIsDeleted"]) > 0;
                bool hasDeletedAt = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasDeletedAt"]) > 0;
                bool hasDiscoveryCompare = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasDiscoveryCompare"]) > 0;
                bool hasAssetName = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasAssetName"]) > 0;
                bool hasIPAddress = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasIPAddress"]) > 0;
                bool hasWideIPAddress = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasWideIPAddress"]) > 0;
                bool hasMacAddress = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasMacAddress"]) > 0;
                bool hasDiskType = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasDiskType"]) > 0;
                bool hasMonitor = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasMonitor"]) > 0;
                bool hasBattery = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasBattery"]) > 0;
                bool hasLastBoot = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasLastBoot"]) > 0;
                bool hasFloor = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasFloor"]) > 0;
                bool hasNetStatus = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasNetStatus"]) > 0;
                bool hasLastCheckTime = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasLastCheckTime"]) > 0;
                bool hasPingLatency = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasPingLatency"]) > 0;
                bool hasVlan = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasVlan"]) > 0;
                bool hasGateway = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasGateway"]) > 0;
                bool hasDnsServers = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasDnsServers"]) > 0;
                bool hasCabinet = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasCabinet"]) > 0;
                bool hasDiskSerials = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasDiskSerials"]) > 0;
                bool hasVideoController = colCheck.Rows.Count > 0 && Convert.ToInt32(colCheck.Rows[0]["HasVideoController"]) > 0;

                if (!hasIsDeleted)
                {
                    await SqlHelper.ExecuteNonQueryAsync(
                        "ALTER TABLE Assets_Master ADD IsDeleted INT NOT NULL CONSTRAINT DF_Assets_Master_IsDeleted DEFAULT(0)");
                }

                if (!hasDeletedAt)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD DeletedAt DATETIME NULL");
                }

                if (!hasDiscoveryCompare)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Discovery_Compare NVARCHAR(500) NULL");
                }

                if (!hasAssetName)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Asset_Name NVARCHAR(200) NULL");
                }

                if (!hasIPAddress)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD IP_Address NVARCHAR(255) NULL");
                }
                else if (!hasWideIPAddress)
                {
                    // 老库的 IP_Address 可能是 NVARCHAR(64)：多 IP 分号拼接易超长导致入库截断失败，统一加宽到 255
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ALTER COLUMN IP_Address NVARCHAR(255) NULL");
                }

                if (!hasMacAddress)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD MAC_Address NVARCHAR(255) NULL");
                }

                if (!hasDiskType)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Disk_Type NVARCHAR(100) NULL");
                }

                if (!hasMonitor)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Monitor NVARCHAR(255) NULL");
                }

                if (!hasBattery)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Battery NVARCHAR(100) NULL");
                }

                if (!hasLastBoot)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Last_Boot NVARCHAR(50) NULL");
                }

                if (!hasFloor)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Floor NVARCHAR(50) NULL");
                }

                // —— 网络运维中心（网络设备模块）：网络运行状态与资产状态分离，全部可空，非网络设备行不受影响 ——
                if (!hasNetStatus)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Net_Status NVARCHAR(20) NULL");
                }

                if (!hasLastCheckTime)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Last_Check_Time DATETIME2 NULL");
                }

                if (!hasPingLatency)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Ping_Latency INT NULL");
                }

                if (!hasVlan)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD VLAN NVARCHAR(50) NULL");
                }

                if (!hasGateway)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Gateway NVARCHAR(64) NULL");
                }

                if (!hasDnsServers)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Dns_Servers NVARCHAR(255) NULL");
                }

                if (!hasCabinet)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Cabinet NVARCHAR(50) NULL");
                }

                // —— 硬件变更比对（资产防盗/盘点）：硬盘序列号 + 显卡，入库时建立基线，采集时比对变更 ——
                if (!hasDiskSerials)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Disk_Serials NVARCHAR(500) NULL");
                }

                if (!hasVideoController)
                {
                    await SqlHelper.ExecuteNonQueryAsync("ALTER TABLE Assets_Master ADD Video_Controller NVARCHAR(500) NULL");
                }

                // 网络检测历史表（幂等）：追加型日志，为 Phase 6 监控预置数据源
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID(N'dbo.Network_Check_Logs') IS NULL
                    BEGIN
                        CREATE TABLE dbo.Network_Check_Logs (
                            Check_ID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Network_Check_Logs PRIMARY KEY,
                            SW_No        NVARCHAR(100) NOT NULL,
                            Check_Time   DATETIME2 NOT NULL CONSTRAINT DF_Network_Check_Logs_Check_Time DEFAULT(GETDATE()),
                            Net_Status   NVARCHAR(20) NULL,
                            Ping_Ms      INT NULL,
                            Dns_Ok       BIT NULL,
                            Tcp_Ports    NVARCHAR(500) NULL,
                            Operator     NVARCHAR(50) NULL
                        );
                        CREATE INDEX IX_Network_Check_Logs_SWNo ON dbo.Network_Check_Logs(SW_No);
                    END");

                // 采集任务表（幂等）：资产收集每次采集落一条摘要（创建=进行中，完成/取消时回填），为采集历史查询提供数据源
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID(N'dbo.Discovery_Tasks') IS NULL
                    BEGIN
                        CREATE TABLE dbo.Discovery_Tasks (
                            Task_ID        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Discovery_Tasks PRIMARY KEY,
                            Task_Name      NVARCHAR(200) NOT NULL,
                            Started_At     DATETIME2 NOT NULL CONSTRAINT DF_Discovery_Tasks_Started_At DEFAULT(GETDATE()),
                            Finished_At    DATETIME2 NULL,
                            Total_Hosts    INT NOT NULL CONSTRAINT DF_Discovery_Tasks_Total_Hosts DEFAULT(0),
                            Success_Count  INT NOT NULL CONSTRAINT DF_Discovery_Tasks_Success_Count DEFAULT(0),
                            Failed_Count   INT NOT NULL CONSTRAINT DF_Discovery_Tasks_Failed_Count DEFAULT(0),
                            Status         NVARCHAR(20) NOT NULL CONSTRAINT DF_Discovery_Tasks_Status DEFAULT(N'进行中'),
                            Summary        NVARCHAR(500) NULL,
                            Operator       NVARCHAR(50) NULL
                        );
                        CREATE INDEX IX_Discovery_Tasks_Started_At ON dbo.Discovery_Tasks(Started_At DESC);
                    END");

                // 采集历史（P3）：任务表补充 总主机列表/失败主机列表 两列（老库幂等补列，供历史查询与失败重采）
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF COL_LENGTH('dbo.Discovery_Tasks', 'Hosts_Total') IS NULL
                        ALTER TABLE dbo.Discovery_Tasks ADD Hosts_Total NVARCHAR(MAX) NULL;
                    IF COL_LENGTH('dbo.Discovery_Tasks', 'Hosts_Failed') IS NULL
                        ALTER TABLE dbo.Discovery_Tasks ADD Hosts_Failed NVARCHAR(MAX) NULL;");

                // WMI 放行脚本审计表（幂等）：记录谁/何时/对哪些主机生成并导出了放行脚本，
                // 以及是否已在目标机执行（人工标记）——脚本在目标机手动运行，程序无法自动感知，靠人工回填。
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID(N'dbo.Wmi_Script_Logs') IS NULL
                    BEGIN
                        CREATE TABLE dbo.Wmi_Script_Logs (
                            Log_ID        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Wmi_Script_Logs PRIMARY KEY,
                            Action_Type   NVARCHAR(20) NOT NULL CONSTRAINT DF_Wmi_Script_Logs_Action DEFAULT(N'导出'),
                            Host_Count    INT NOT NULL CONSTRAINT DF_Wmi_Script_Logs_Host_Count DEFAULT(0),
                            Hosts         NVARCHAR(MAX) NULL,
                            Script_Path   NVARCHAR(500) NULL,
                            Operator      NVARCHAR(50) NULL,
                            Generated_At  DATETIME2 NOT NULL CONSTRAINT DF_Wmi_Script_Logs_Generated_At DEFAULT(GETDATE()),
                            Executed_At   DATETIME2 NULL,
                            Executed_By   NVARCHAR(50) NULL
                        );
                        CREATE INDEX IX_Wmi_Script_Logs_Generated_At ON dbo.Wmi_Script_Logs(Generated_At DESC);
                    END");

                await EnsureHostSnUniqueIndexAsync();

                // 资产关联表（CMDB，幂等）：记录资产间关系（如 主机-显示器、网络连接、机柜配套），
                // 双向查询（出向/入向）以支撑“这台设备跟哪些资产有关联”的运维视角。
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID(N'dbo.Asset_Relations') IS NULL
                    BEGIN
                        CREATE TABLE dbo.Asset_Relations (
                            Relation_ID   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Relations PRIMARY KEY,
                            SW_No         NVARCHAR(50) NOT NULL,
                            Related_SW_No NVARCHAR(50) NOT NULL,
                            Relation_Type NVARCHAR(50) NOT NULL,
                            Remark        NVARCHAR(200) NULL,
                            Operator      NVARCHAR(50) NULL,
                            Created_At    DATETIME2 NOT NULL CONSTRAINT DF_Asset_Relations_Created_At DEFAULT(GETDATE())
                        );
                        CREATE INDEX IX_Asset_Relations_SW_No ON dbo.Asset_Relations(SW_No);
                        CREATE INDEX IX_Asset_Relations_Related_SW_No ON dbo.Asset_Relations(Related_SW_No);
                    END");

                // 设备类型历史值统一：英文 → 规范中文（幂等，二次启动无匹配不生效）
                foreach (var (oldValue, newValue) in AssetDeviceTypes.LegacyMappings)
                {
                    await SqlHelper.ExecuteNonQueryAsync(
                        "UPDATE Assets_Master SET Device_Type = @newValue WHERE Device_Type = @oldValue",
                        new SqlParameter("@newValue", newValue),
                        new SqlParameter("@oldValue", oldValue));
                }

                // 状态历史值统一：英文 → 规范中文（幂等）；NULL/空值按应用默认补“闲置”，保证 KPI 口径完整
                foreach (var (oldValue, newValue) in AssetStatus.LegacyMappings)
                {
                    await SqlHelper.ExecuteNonQueryAsync(
                        "UPDATE Assets_Master SET STATUS = @newValue WHERE STATUS = @oldValue",
                        new SqlParameter("@newValue", newValue),
                        new SqlParameter("@oldValue", oldValue));
                }

                await SqlHelper.ExecuteNonQueryAsync(
                    "UPDATE Assets_Master SET STATUS = @default WHERE STATUS IS NULL OR STATUS = ''",
                    new SqlParameter("@default", AssetStatus.InStock));

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("数据库结构迁移失败：" + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 为 Host_SN 建立“过滤唯一索引”：非空序列号全局唯一（从数据库层面杜绝同一台机器重复入库），
        /// NULL/空序列号不参与约束（采集不到序列号的机器仍可正常入库）。
        /// 迁移步骤：
        ///   1) 占位序列号（N/A、To Be Filled 等）归一化为空，避免无意义占用唯一约束；
        ///   2) 若仍存在重复的非空序列号（历史重复数据），不强制建索引——逐组输出冲突资产编号供人工清理，
        ///      清理后下次启动自动建索引（幂等）。
        /// </summary>
        private async Task EnsureHostSnUniqueIndexAsync()
        {
            const string indexName = "UX_Assets_Master_HostSN";

            // 已存在则跳过（幂等）
            DataTable indexCheck = await SqlHelper.ExecuteTableAsync(
                "SELECT COUNT(*) FROM sys.indexes WHERE object_id = OBJECT_ID('Assets_Master') AND name = @indexName",
                new SqlParameter("@indexName", indexName));
            if (indexCheck != null && indexCheck.Rows.Count > 0 && Convert.ToInt32(indexCheck.Rows[0][0]) > 0) return;

            // 1) 占位序列号（N/A 等，与采集端 CleanVendorValue 口径一致）与纯空格序列号归一化为空，
            //    避免无意义占用唯一约束（过滤索引仅限简单谓词，故归一化后用 Host_SN <> '' 判断）
            await SqlHelper.ExecuteNonQueryAsync(@"
                UPDATE Assets_Master SET Host_SN = ''
                WHERE Host_SN IS NOT NULL
                  AND (
                    LTRIM(RTRIM(Host_SN)) IN ('N/A', 'NA', 'None', 'none')
                    OR LTRIM(RTRIM(Host_SN)) LIKE 'To Be Filled%'
                    OR LTRIM(RTRIM(Host_SN)) LIKE 'Default string%'
                    OR LTRIM(RTRIM(Host_SN)) = ''
                  )");

            // 注意：重复序列号不再自动改写（旧版曾把同序列号机器改为“资产编号-DUP”，
            // 会静默破坏真实序列号）。现在只提示不处理，由用户在界面【重复序列号】中人工核对。

            // 2) 检查重复的非空序列号
            DataTable dup = await SqlHelper.ExecuteTableAsync(@"
                SELECT Host_SN, COUNT(*) AS Cnt,
                       STUFF((SELECT ',' + SW_No FROM Assets_Master d
                              WHERE d.Host_SN = m.Host_SN AND d.Host_SN IS NOT NULL
                                AND LTRIM(RTRIM(d.Host_SN)) <> ''
                              FOR XML PATH('')), 1, 1, '') AS SwNos
                FROM Assets_Master m
                WHERE m.Host_SN IS NOT NULL AND LTRIM(RTRIM(m.Host_SN)) <> ''
                GROUP BY m.Host_SN
                HAVING COUNT(*) > 1");

            if (dup != null && dup.Rows.Count > 0)
            {
                // 历史重复数据挡路：不强制建索引，逐组提示人工清理（主界面【重复序列号】可查看）
                Console.WriteLine("[警告] 存在 " + dup.Rows.Count + " 组重复序列号，暂不创建唯一索引（可在主界面【重复序列号】中查看，清理后下次启动自动创建）：");
                foreach (DataRow row in dup.Rows)
                {
                    Console.WriteLine("    " + row["Host_SN"] + " × " + row["Cnt"] + " → 资产编号: " + row["SwNos"]);
                }
                return;
            }

            // 3) 无重复 → 建过滤唯一索引（NULL/空序列号不参与唯一约束）
            await SqlHelper.ExecuteNonQueryAsync(@"
                CREATE UNIQUE NONCLUSTERED INDEX " + indexName + @"
                ON Assets_Master(Host_SN)
                WHERE Host_SN IS NOT NULL AND Host_SN <> ''");
            Console.WriteLine("已创建序列号唯一索引 " + indexName + "，从数据库层杜绝同一台机器重复入库。");
        }

        /// <summary>
        /// 数据库结构自动迁移：确保 Assets_Software 表存在（资产收集 / 软件清单用）
        /// </summary>
        public async Task<bool> EnsureSoftwareTableAsync()
        {
            try
            {
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Assets_Software') IS NULL
                    BEGIN
                        CREATE TABLE Assets_Software (
                            Software_ID INT IDENTITY(1,1) PRIMARY KEY,
                            SW_No NVARCHAR(100) NOT NULL,
                            Display_Name NVARCHAR(255) NULL,
                            Display_Version NVARCHAR(100) NULL,
                            Publisher NVARCHAR(255) NULL
                        );
                        CREATE INDEX IX_Assets_Software_SW_No ON Assets_Software(SW_No);
                    END");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("软件表迁移失败：" + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 更新资产的采集比对结果（资产收集功能；入库或查重跳过时调用）
        /// </summary>
        public async Task<bool> UpdateDiscoveryCompareAsync(string swNo, string compareText)
        {
            int rows = await SqlHelper.ExecuteNonQueryAsync(
                "UPDATE Assets_Master SET Discovery_Compare = @compare, UpdatedAt = GETDATE() WHERE SW_No = @swNo",
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@compare", compareText ?? string.Empty));
            return rows > 0;
        }

        /// <summary>
        /// 采集比对结果落库（P0-1 变更履历闭环）：更新 Discovery_Compare，并在比对值**确实发生变化**
        /// 且属于「配置变化/疑似换机」时写入资产变更履历（Asset_Logs，含新旧值明细）。
        /// 相同比对值重复采集不重复写履历（防日志噪音）；“新资产/与台账一致/比对失败”不写履历。
        /// 注：先读旧值再更新+写日志，非单事务（与回填 UpdateDiscoveryExtrasAsync 同一约定）。
        /// </summary>
        public async Task<bool> ApplyCompareResultAsync(string swNo, string compareText, string operatorName)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return false;

            DataTable dt = await SqlHelper.ExecuteTableAsync(
                "SELECT Discovery_Compare FROM Assets_Master WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)",
                new SqlParameter("@swNo", swNo));
            string oldText = dt != null && dt.Rows.Count > 0
                ? dt.Rows[0]["Discovery_Compare"]?.ToString() ?? string.Empty
                : string.Empty;

            bool valueChanged = !string.Equals(oldText, compareText ?? string.Empty, StringComparison.Ordinal);
            if (valueChanged)
            {
                await SqlHelper.ExecuteNonQueryAsync(
                    "UPDATE Assets_Master SET Discovery_Compare = @compare, UpdatedAt = GETDATE() " +
                    "WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)",
                    new SqlParameter("@swNo", swNo),
                    new SqlParameter("@compare", compareText ?? string.Empty));
            }

            bool isChange = compareText != null &&
                (compareText.StartsWith("配置变化", StringComparison.Ordinal) ||
                 compareText.Contains("疑似换机"));
            if (isChange && valueChanged)
            {
                await SqlHelper.WriteLogAsync(swNo, "采集比对", "采集发现" + compareText, operatorName);
            }
            return valueChanged;
        }

        /// <summary>
        /// 分页拉取某资产的操作日志（按时间倒序；limit 可传 1 条多余的探测值用于判断“还有更多”）。
        /// 抽屉履历（MainViewModel）与履历窗口（LogHistoryWindow）共用，保证口径一致；
        /// 列名带中文别名，便于 DataGrid 直接绑定。
        /// </summary>
        public async Task<DataTable> GetAssetLogsPageAsync(string swNo, int offset, int limit)
        {
            string sql = @"
                SELECT
                    Log_Time AS '操作时间',
                    Action_Type AS '操作类型',
                    Operator AS '操作人',
                    Change_Details AS '详细变更内容'
                FROM Asset_Logs
                WHERE SW_No = @swNo
                ORDER BY Log_Time DESC
                OFFSET @offset ROWS FETCH NEXT @limit ROWS ONLY";

            return await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@offset", offset),
                new SqlParameter("@limit", limit));
        }

        /// <summary>
        /// 判断资产编号是否已存在于主表（入库前查重）
        /// </summary>
        public async Task<bool> IsSwNoExistsAsync(string swNo)
        {
            DataTable dt = await SqlHelper.ExecuteTableAsync(
                "SELECT COUNT(*) FROM Assets_Master WHERE SW_No = @swNo",
                new SqlParameter("@swNo", swNo));
            return dt != null && dt.Rows.Count > 0 && Convert.ToInt32(dt.Rows[0][0]) > 0;
        }

        /// <summary>
        /// 异步版软删除
        /// </summary>
        public async Task<int> SoftDeleteAssetAsync(string swNo)
        {
            string sql = @"UPDATE Assets_Master 
                           SET IsDeleted = 1, DeletedAt = GETDATE(), UpdatedAt = GETDATE()
                           WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)";
            return await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@swNo", swNo));
        }

        /// <summary>
        /// 异步版恢复设备
        /// </summary>
        public async Task<int> RestoreAssetAsync(string swNo)
        {
            string sql = @"UPDATE Assets_Master 
                           SET IsDeleted = 0, DeletedAt = NULL, UpdatedAt = GETDATE()
                           WHERE SW_No = @swNo AND IsDeleted = 1";
            return await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@swNo", swNo));
        }

        /// <summary>
        /// 办理设备报废（事务）：状态更新与报废日志在同一个事务内完成，任一步失败整体回滚，
        /// 不会出现“状态已改但日志丢失”的半成品；仅对存在、未软删除且**尚未报废**的资产生效
        /// （STATUS 兼容中英文规范值），已报废设备重复报废会命中守卫整体回滚，不产生重复日志。
        /// </summary>
        public async Task<bool> RetireAssetAsync(string swNo, string operatorName)
        {
            string updateSql = @"
        UPDATE Assets_Master
        SET STATUS = @status, UpdatedAt = GETDATE()
        WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)
          AND STATUS NOT IN (N'报废', N'Retired');
        IF @@ROWCOUNT = 0
        BEGIN
            THROW 50002, N'资产不存在、已删除或已报废，报废已回滚。', 1;
        END";

            SqlParameter[] updateParams = new SqlParameter[]
            {
        new SqlParameter("@swNo", swNo),
        new SqlParameter("@status", AssetStatus.Retired)
            };

            try
            {
                await SqlHelper.ExecuteInTransactionAsync(
                    (updateSql, updateParams),
                    SqlHelper.BuildLogCommand(swNo, "设备报废", "管理员办理设备报废操作", operatorName));
                return true;
            }
            catch (SqlException ex) when (ex.Number == 50002)
            {
                return false;
            }
        }

        /// <summary>
        /// 异步版彻底删除：级联清理所有关联表（日志/转移/盘点明细/软件清单），避免遗留孤儿数据
        /// </summary>
        public async Task<int> PurgeAssetAsync(string swNo)
        {
            SqlParameter[] logP = { new SqlParameter("@swNo", swNo) };
            SqlParameter[] transferP = { new SqlParameter("@swNo", swNo) };
            SqlParameter[] invP = { new SqlParameter("@swNo", swNo) };
            SqlParameter[] swP = { new SqlParameter("@swNo", swNo) };
            SqlParameter[] masterP = { new SqlParameter("@swNo", swNo) };
            return await SqlHelper.ExecuteInTransactionAsync(
                ("DELETE FROM Asset_Logs WHERE SW_No = @swNo", logP),
                ("DELETE FROM Assets_Transfer_Logs WHERE SW_No = @swNo", transferP),
                ("DELETE FROM Inventory_Details WHERE SW_No = @swNo", invP),
                ("DELETE FROM Assets_Software WHERE SW_No = @swNo", swP),
                ("DELETE FROM Assets_Master WHERE SW_No = @swNo AND IsDeleted = 1", masterP));
        }

        /// <summary>
        /// 异步版回收站列表
        /// </summary>
        public async Task<DataTable> GetRecycleBinAssetsAsync()
        {
            var (sql, parameters) = BuildRecycleBinQuery();
            return await SqlHelper.ExecuteTableAsync(sql, parameters);
        }

        private static (string Sql, SqlParameter[] Parameters) BuildRecycleBinQuery()
        {
            string sql = @"
            SELECT 
                SW_No AS '资产编号', 
                Owner_Chinese_Name AS '姓名', 
                Department AS '使用部门', 
                Host_Name AS '主机名', 
                STATUS AS '状态', 
                Device_Type AS '设备类型', 
                Site AS '厂区', 
                Brand AS '品牌', 
                Model AS '型号',
                DeletedAt AS '删除时间'
            FROM Assets_Master 
            WHERE IsDeleted = 1
            ORDER BY DeletedAt DESC";

            return (sql, Array.Empty<SqlParameter>());
        }

        /// <summary>
        /// 异步版图表分析
        /// </summary>
        public async Task<DataTable> GetDashboardDataAsync(string dimension)
        {
            var (sql, parameters) = BuildDashboardQuery(dimension);
            return await SqlHelper.ExecuteTableAsync(sql, parameters);
        }

        private static (string Sql, SqlParameter[] Parameters) BuildDashboardQuery(string dimension)
        {
            string groupExpr;
            switch (dimension)
            {
                case "部门":
                    groupExpr = "ISNULL(NULLIF(Department, ''), '未分配')";
                    break;
                case "类型":
                    groupExpr = "ISNULL(NULLIF(Device_Type, ''), '未分类')";
                    break;
                case "厂区":
                    groupExpr = "ISNULL(NULLIF(Site, ''), '未分配')";
                    break;
                default:
                    groupExpr = "STATUS";
                    break;
            }

            string sql = $@"
                SELECT {groupExpr} AS Label, COUNT(*) AS Cnt 
                FROM Assets_Master 
                WHERE (IsDeleted IS NULL OR IsDeleted = 0)
                GROUP BY {groupExpr}
                ORDER BY Cnt DESC";

            return (sql, Array.Empty<SqlParameter>());
        }

        /// <summary>
        /// 重复序列号检测：列出所有“同一序列号对应多条资产”的记录（排除占位序列号），
        /// 便于在界面上一键自查。供主界面「重复序列号」按钮使用。
        /// </summary>
        public async Task<DataTable> GetDuplicateSerialsAsync()
        {
            string sql = @"
                SELECT SW_No AS '资产编号', Host_SN AS '序列号', Owner_Chinese_Name AS '姓名',
                       Department AS '使用部门', STATUS AS '状态', Site AS '厂区'
                FROM Assets_Master
                WHERE (IsDeleted IS NULL OR IsDeleted = 0)
                  AND Host_SN IS NOT NULL AND LTRIM(RTRIM(Host_SN)) <> ''
                  AND LTRIM(RTRIM(Host_SN)) NOT IN ('N/A', 'NA', 'None', 'none')
                  AND LTRIM(RTRIM(Host_SN)) NOT LIKE 'To Be Filled%'
                  AND LTRIM(RTRIM(Host_SN)) NOT LIKE 'Default string%'
                  AND Host_SN IN (
                      SELECT Host_SN FROM Assets_Master
                      WHERE Host_SN IS NOT NULL AND LTRIM(RTRIM(Host_SN)) <> ''
                        AND LTRIM(RTRIM(Host_SN)) NOT IN ('N/A', 'NA', 'None', 'none')
                        AND LTRIM(RTRIM(Host_SN)) NOT LIKE 'To Be Filled%'
                        AND LTRIM(RTRIM(Host_SN)) NOT LIKE 'Default string%'
                      GROUP BY Host_SN HAVING COUNT(*) > 1)
                ORDER BY Host_SN, SW_No";
            return await SqlHelper.ExecuteTableAsync(sql);
        }

        /// <summary>
        /// 异步版去重选项
        /// </summary>
        public async Task<DataTable> GetDistinctOptionsAsync(string column)
        {
            var (sql, parameters) = BuildDistinctOptionsQuery(column);
            return await SqlHelper.ExecuteTableAsync(sql, parameters);
        }

        /// <summary>
        /// 资产关联(CMDB)：查询某资产的全部关联，既含它指向别人的“出向”，也含别人指向它的“入向”，
        /// 便于“这台设备跟哪些资产有关”的运维视角（如 主机→显示器、终端→交换机端口）。
        /// </summary>
        public async Task<DataTable> GetAssetRelationsAsync(string swNo)
        {
            string sql = @"
                SELECT r.Relation_ID,
                       CASE WHEN r.SW_No = @swNo THEN N'出向' ELSE N'入向' END AS '方向',
                       a.SW_No AS '资产编号', a.Asset_Name AS '名称', a.Device_Type AS '设备类型',
                       a.STATUS AS '状态', a.Owner_Chinese_Name AS '使用人', a.Department AS '部门',
                       r.Relation_Type AS '关联类型', r.Remark AS '备注', r.Operator AS '操作人', r.Created_At AS '创建时间'
                FROM Asset_Relations r
                JOIN Assets_Master a ON a.SW_No = CASE WHEN r.SW_No = @swNo THEN r.Related_SW_No ELSE r.SW_No END
                WHERE r.SW_No = @swNo OR r.Related_SW_No = @swNo
                ORDER BY r.Created_At DESC";
            return await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@swNo", swNo));
        }

        /// <summary>
        /// 新增资产关联：双向校验两边资产都存在、不可自关联、不可重复；成功后写资产履历。
        /// 返回 null 表示成功，否则返回错误提示文本。
        /// </summary>
        public async Task<string?> AddAssetRelationAsync(string swNo, string relatedSwNo, string relationType, string? remark, string operatorName)
        {
            if (string.Equals(swNo, relatedSwNo, StringComparison.OrdinalIgnoreCase))
                return "不能将资产与自身建立关联。";

            if (!await IsSwNoExistsAsync(swNo) || !await IsSwNoExistsAsync(relatedSwNo))
                return "关联的资产编号不存在，请先确认两台设备都已入库。";

            DataTable dup = await SqlHelper.ExecuteTableAsync(
                @"SELECT COUNT(*) FROM Asset_Relations
                  WHERE (SW_No = @a AND Related_SW_No = @b) OR (SW_No = @b AND Related_SW_No = @a)",
                new SqlParameter("@a", swNo), new SqlParameter("@b", relatedSwNo));
            if (dup.Rows.Count > 0 && Convert.ToInt32(dup.Rows[0][0]) > 0)
                return "该关联已存在，请勿重复添加。";

            await SqlHelper.ExecuteNonQueryAsync(@"
                INSERT INTO Asset_Relations (SW_No, Related_SW_No, Relation_Type, Remark, Operator)
                VALUES (@swNo, @related, @type, @remark, @op)",
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@related", relatedSwNo),
                new SqlParameter("@type", relationType),
                new SqlParameter("@remark", (object?)remark ?? DBNull.Value),
                new SqlParameter("@op", operatorName));

            await SqlHelper.WriteLogAsync(swNo, "新增关联",
                $"与资产【{relatedSwNo}】建立关联（{relationType}）", operatorName);
            return null;
        }

        /// <summary>
        /// 解除资产关联：按 Relation_ID 删除并写履历（记录在“源资产”侧）。
        /// </summary>
        public async Task RemoveAssetRelationAsync(int relationId, string operatorName)
        {
            DataTable row = await SqlHelper.ExecuteTableAsync(
                "SELECT SW_No, Related_SW_No, Relation_Type FROM Asset_Relations WHERE Relation_ID = @id",
                new SqlParameter("@id", relationId));
            if (row.Rows.Count == 0) return;

            string swNo = row.Rows[0]["SW_No"].ToString() ?? "";
            string related = row.Rows[0]["Related_SW_No"].ToString() ?? "";
            string type = row.Rows[0]["Relation_Type"].ToString() ?? "";

            await SqlHelper.ExecuteNonQueryAsync(
                "DELETE FROM Asset_Relations WHERE Relation_ID = @id",
                new SqlParameter("@id", relationId));

            await SqlHelper.WriteLogAsync(swNo, "解除关联",
                $"解除与资产【{related}】的关联（{type}）", operatorName);
        }

        /// <summary>
        /// 批量修改资产状态：单事务内对多台资产更新状态并逐台写履历，任一出错整体回滚。
        /// 跳过已报废资产（报废请走专用批量报废，避免误改历史）。
        /// </summary>
        public async Task<int> BatchUpdateStatusAsync(string[] swNos, string newStatus, string operatorName)
        {
            var commands = new List<(string Sql, SqlParameter[] Parameters)>();
            foreach (string swNo in swNos)
            {
                commands.Add((
                    "UPDATE Assets_Master SET STATUS = @status, UpdatedAt = GETDATE() WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0) AND STATUS NOT IN (N'报废', N'Retired')",
                    new SqlParameter[] { new SqlParameter("@status", newStatus), new SqlParameter("@swNo", swNo) }));
                commands.Add(SqlHelper.BuildLogCommand(swNo, "批量改状态",
                    $"批量操作：状态改为【{newStatus}】", operatorName));
            }
            return await SqlHelper.ExecuteInTransactionAsync(commands.ToArray());
        }

        /// <summary>
        /// 批量转移：单事务内将多台资产的责任人/部门统一变更并逐台写履历（含转出→转入描述）。
        /// </summary>
        public async Task<int> BatchTransferAsync(string[] swNos, string toOwner, string toDept, DateTime toDate, string operatorName)
        {
            var commands = new List<(string Sql, SqlParameter[] Parameters)>();
            foreach (string swNo in swNos)
            {
                commands.Add((
                    "UPDATE Assets_Master SET Owner_Chinese_Name = @owner, Department = @dept, UpdatedAt = GETDATE() WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0) AND STATUS NOT IN (N'报废', N'Retired')",
                    new SqlParameter[] { new SqlParameter("@swNo", swNo), new SqlParameter("@owner", toOwner), new SqlParameter("@dept", toDept) }));
                commands.Add((
                    "INSERT INTO Assets_Transfer_Logs (SW_No, From_Owner, From_Dept, To_Owner, To_Dept, To_Date, Remark) VALUES (@swNo, N'批量转移', N'-', @owner, @dept, @toDate, @remark)",
                    new SqlParameter[]
                    {
                        new SqlParameter("@swNo", swNo),
                        new SqlParameter("@owner", toOwner),
                        new SqlParameter("@dept", toDept),
                        new SqlParameter("@toDate", toDate),
                        new SqlParameter("@remark", $"批量转移至【{toOwner}】（{toDept}）")
                    }));
                commands.Add(SqlHelper.BuildLogCommand(swNo, "批量转移",
                    $"批量操作：转移至【{toOwner}】（{toDept}）", operatorName));
            }
            return await SqlHelper.ExecuteInTransactionAsync(commands.ToArray());
        }

        /// <summary>
        /// 批量报废：单事务内将多台资产置为报废并逐台写履历；已报废资产自动跳过（不报错）。
        /// </summary>
        public async Task<int> BatchRetireAsync(string[] swNos, string operatorName)
        {
            var commands = new List<(string Sql, SqlParameter[] Parameters)>();
            foreach (string swNo in swNos)
            {
                commands.Add((
                    "UPDATE Assets_Master SET STATUS = @status, UpdatedAt = GETDATE() WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0) AND STATUS NOT IN (N'报废', N'Retired')",
                    new SqlParameter[] { new SqlParameter("@swNo", swNo), new SqlParameter("@status", AssetStatus.Retired) }));
                commands.Add(SqlHelper.BuildLogCommand(swNo, "批量报废",
                    "批量操作：管理员办理设备报废", operatorName));
            }
            return await SqlHelper.ExecuteInTransactionAsync(commands.ToArray());
        }

        private static (string Sql, SqlParameter[] Parameters) BuildDistinctOptionsQuery(string column)
        {
            // 白名单映射，column 不可来自用户输入，杜绝 SQL 注入
            string safeColumn = column switch
            {
                "Site" => "Site",
                "Department" => "Department",
                "Device_Type" => "Device_Type",
                "STATUS" => "STATUS",
                "Brand" => "Brand",
                "Floor" => "Floor",
                "Owner_Chinese_Name" => "Owner_Chinese_Name",
                _ => throw new ArgumentException("不支持的筛选列：" + column)
            };

            string sql = $@"
                SELECT DISTINCT {safeColumn} AS OptionValue
                FROM Assets_Master
                WHERE (IsDeleted IS NULL OR IsDeleted = 0)
                  AND {safeColumn} IS NOT NULL
                  AND LTRIM(RTRIM(CONVERT(NVARCHAR(200), {safeColumn}))) <> ''
                ORDER BY {safeColumn}";

            return (sql, Array.Empty<SqlParameter>());
        }
        /// <summary>
        /// 办理设备转移事务：记录转移日志并更新资产主表
        /// </summary>
        public async Task<bool> TransferAssetAsync(
            string swNo, string hostName,
            string fromOwner, string fromEmpNo, string fromDept, DateTime fromDate,
            string toOwner, string toEmpNo, string toTitle, string toDept, DateTime toDate,
            string remark, string operatorName)
        {
            // 预检资产存在且未软删除，避免对不存在的资产写入"幽灵"转移日志
            DataTable exists = await SqlHelper.ExecuteTableAsync(
                "SELECT COUNT(*) FROM Assets_Master WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)",
                new SqlParameter("@swNo", swNo));
            if (exists == null || exists.Rows.Count == 0 || Convert.ToInt32(exists.Rows[0][0]) == 0)
            {
                return false;
            }

            // 预检与更新在同一事务内由 SQL 的 @@ROWCOUNT 守卫兜底：
            // 若预检后资产被并发删除，UPDATE 影响 0 行即 THROW 触发整体回滚，杜绝"幽灵"转移日志。
            string insertSql = @"
        INSERT INTO Assets_Transfer_Logs 
        (SW_No, Host_Name, From_Owner, From_EmpNo, From_Dept, From_Date, To_Owner, To_EmpNo, To_Title, To_Dept, To_Date, Remark)
        VALUES 
        (@swNo, @hostName, @fromOwner, @fromEmpNo, @fromDept, @fromDate, @toOwner, @toEmpNo, @toTitle, @toDept, @toDate, @remark);";

            string updateSql = @"
        UPDATE Assets_Master 
        SET Owner_Chinese_Name = @toOwner, 
            Department = @toDept, 
            UpdatedAt = GETDATE() 
        WHERE SW_No = @swNo 
          AND (IsDeleted IS NULL OR IsDeleted = 0)
          AND STATUS <> '报废';
        IF @@ROWCOUNT = 0
        BEGIN
            THROW 50001, N'资产不存在、已删除或已报废，转移已回滚。', 1;
        END";

            SqlParameter[] logParams = new SqlParameter[]
            {
        new SqlParameter("@swNo", swNo),
        new SqlParameter("@hostName", hostName),
        new SqlParameter("@fromOwner", fromOwner),
        new SqlParameter("@fromEmpNo", fromEmpNo),
        new SqlParameter("@fromDept", fromDept),
        new SqlParameter("@fromDate", fromDate),
        new SqlParameter("@toOwner", toOwner),
        new SqlParameter("@toEmpNo", toEmpNo),
        new SqlParameter("@toTitle", toTitle),
        new SqlParameter("@toDept", toDept),
        new SqlParameter("@toDate", toDate),
        new SqlParameter("@remark", remark)
            };

            SqlParameter[] ownerParams = new SqlParameter[]
            {
        new SqlParameter("@swNo", swNo),
        new SqlParameter("@toOwner", toOwner),
        new SqlParameter("@toDept", toDept)
            };

            try
            {
                await SqlHelper.ExecuteInTransactionAsync((insertSql, logParams), (updateSql, ownerParams));
            }
            catch (SqlException ex) when (ex.Number == 50001)
            {
                return false;
            }

            string logDetails = $"【设备转移】转出人:[{fromOwner}]({fromDept}) -> 接收人:[{toOwner}]({toDept})";
            await SqlHelper.WriteLogAsync(swNo, "设备转移", logDetails, operatorName);
            return true;
        }
        /// <summary>
        /// 根据资产编号获取单条设备完整实体对象（强类型）
        /// </summary>
        public async Task<Asset?> GetAssetBySwNoAsync(string swNo)
        {
            string sql = "SELECT * FROM Assets_Master WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@swNo", swNo));

            if (dt == null || dt.Rows.Count == 0) return null;
            return MapAssetRow(dt.Rows[0]);
        }

        /// <summary>
        /// 按机器身份在台账中查重：序列号优先，序列号为空时按主机名匹配，两者都未命中时按 MAC 兜底。
        /// 用于资产收集入库前去重——同一台机器经多个 IP 采集（或台账中已存在但资产编号不同）时避免重复入库。
        /// MAC 兜底覆盖「无序列号 + 主机名缺失/变更」的多网卡、品牌机场景：
        /// 序列号/主机名优先级不变，MAC 仅在身份未命中时参与匹配，避免多网卡误配到其他资产。
        /// </summary>
        public async Task<Asset?> GetAssetByHostKeyAsync(string hostName, string hostSn, string? macAddress = null)
        {
            string sql = @"
                SELECT TOP 1 * FROM Assets_Master
                WHERE (IsDeleted IS NULL OR IsDeleted = 0)
                  AND (
                    (@hostSn <> '' AND [Host_SN] = @hostSn)
                    OR (@hostSn = '' AND @hostName <> '' AND Host_Name = @hostName)
                  )";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@hostSn", hostSn ?? string.Empty),
                new SqlParameter("@hostName", hostName ?? string.Empty));

            if (dt != null && dt.Rows.Count > 0) return MapAssetRow(dt.Rows[0]);

            // MAC 兜底：仅身份未命中时按归一化 MAC 匹配（跨格式 AA-BB-CC / aa:bb:cc 统一比较）
            string mac = NormalizeMac(macAddress);
            if (mac.Length == 0) return null;

            DataTable macDt = await SqlHelper.ExecuteTableAsync(@"
                SELECT TOP 1 * FROM Assets_Master
                WHERE (IsDeleted IS NULL OR IsDeleted = 0)
                  AND MAC_Address IS NOT NULL AND MAC_Address <> ''
                  AND REPLACE(REPLACE(REPLACE(UPPER(MAC_Address), '-', ''), ':', ''), ' ', '') = @mac",
                new SqlParameter("@mac", mac));

            if (macDt == null || macDt.Rows.Count == 0) return null;
            return MapAssetRow(macDt.Rows[0]);
        }

        /// <summary>
        /// MAC 归一化：大写 + 去除分隔符（-、:、空格），用于跨格式身份比对；无效输入返回空串。
        /// 纯函数可单测（台账 MAC 可能来自 CSV 导入 aa:bb:cc… 或采集 AA-BB-CC…，统一口径后比对）。
        /// </summary>
        public static string NormalizeMac(string? mac)
        {
            if (string.IsNullOrWhiteSpace(mac)) return string.Empty;
            return mac.Trim().ToUpperInvariant()
                .Replace("-", string.Empty)
                .Replace(":", string.Empty)
                .Replace(" ", string.Empty);
        }

        /// <summary>DataRow → Asset 强类型映射（GetAssetBySwNoAsync / GetAssetByHostKeyAsync 共用）</summary>
        private static Asset MapAssetRow(DataRow row)
        {
            return new Asset
            {
                SwNo = row["SW_No"]?.ToString() ?? string.Empty,
                Site = row["Site"]?.ToString() ?? string.Empty,
                Department = row["Department"]?.ToString() ?? string.Empty,
                DeviceType = row["Device_Type"]?.ToString() ?? string.Empty,
                Brand = row["Brand"]?.ToString() ?? string.Empty,
                Model = row["Model"]?.ToString() ?? string.Empty,
                HostSN = row["Host_SN"]?.ToString() ?? string.Empty,
                HostName = row["Host_Name"]?.ToString() ?? string.Empty,
                Processor = row["Processor"]?.ToString() ?? string.Empty,
                RAM = row["RAM"]?.ToString() ?? string.Empty,
                HardDisk = row["Hard_disk"]?.ToString() ?? string.Empty,
                OS = row["OS"]?.ToString() ?? string.Empty,
                Antivirus = row["Antivirus"]?.ToString() ?? string.Empty,
                OwnerName = row["Owner_Chinese_Name"]?.ToString() ?? string.Empty,
                Status = row["STATUS"]?.ToString() ?? string.Empty,
                BuyDate = row["Buy_Date"]?.ToString() ?? string.Empty,
                UpdatedAt = row["UpdatedAt"] == DBNull.Value ? null : Convert.ToDateTime(row["UpdatedAt"]),                    AssetName = row["Asset_Name"]?.ToString() ?? string.Empty,
                IPAddress = row["IP_Address"]?.ToString() ?? string.Empty,
                MacAddress = row["MAC_Address"]?.ToString() ?? string.Empty,
                DiskType = row["Disk_Type"]?.ToString() ?? string.Empty,
                Monitor = row["Monitor"]?.ToString() ?? string.Empty,
                Battery = row["Battery"]?.ToString() ?? string.Empty,
                LastBoot = row["Last_Boot"]?.ToString() ?? string.Empty,
                Floor = row["Floor"]?.ToString() ?? string.Empty,
                // 硬件变更比对基线（老库未迁移时列不存在，防御性跳过）
                DiskSerials = row.Table.Columns.Contains("Disk_Serials") ? row["Disk_Serials"]?.ToString() ?? string.Empty : string.Empty,
                VideoController = row.Table.Columns.Contains("Video_Controller") ? row["Video_Controller"]?.ToString() ?? string.Empty : string.Empty
            };
        }

        /// <summary>
        /// 接收强类型 Asset 实体进行更新
        /// </summary>
        public async Task<bool> UpdateAssetAsync(Asset asset, string logDetails, string operatorName)
        {
            string sql = @"
                UPDATE Assets_Master 
                SET Site = @site, 
                    Department = @department,
                    Device_Type = @deviceType, 
                    Brand = @brand,
                    Model = @model,
                    Owner_Chinese_Name = @ownerCN, 
                    [Host_SN] = @hostSN, 
                    Host_Name = @hostName,
                    Processor = @cpu, 
                    RAM = @ram, 
                    Hard_disk = @disk, 
                    OS = @os, 
                    Antivirus = @antivirus,
                    STATUS = @status,
                    Asset_Name = @assetName,
                    IP_Address = @ipAddress,
                    Floor = @floor,
                    Buy_Date = @buyDate,
                    UpdatedAt = GETDATE()
                WHERE SW_No = @swNo
                  -- 状态机守卫：报废为终态，禁止从报废改回其他状态（仓储层兜底，防绕过 UI 校验）
                  AND NOT (STATUS = '报废' AND @status <> '报废')";

            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@swNo", asset.SwNo),
                new SqlParameter("@site", asset.Site),
                new SqlParameter("@department", asset.Department),
                new SqlParameter("@deviceType", asset.DeviceType),
                new SqlParameter("@brand", asset.Brand),
                new SqlParameter("@model", asset.Model),
                new SqlParameter("@ownerCN", asset.OwnerName),
                new SqlParameter("@hostSN", asset.HostSN),
                new SqlParameter("@hostName", asset.HostName),
                new SqlParameter("@cpu", asset.Processor),
                new SqlParameter("@ram", asset.RAM),
                new SqlParameter("@disk", asset.HardDisk),
                new SqlParameter("@os", asset.OS),
                new SqlParameter("@antivirus", asset.Antivirus),
                new SqlParameter("@status", asset.Status),
                new SqlParameter("@assetName", asset.AssetName),
                new SqlParameter("@ipAddress", asset.IPAddress),
                new SqlParameter("@floor", asset.Floor),
                new SqlParameter("@buyDate", string.IsNullOrWhiteSpace(asset.BuyDate) ? (object)DBNull.Value : asset.BuyDate)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            if (rows > 0)
            {
                await SqlHelper.WriteLogAsync(asset.SwNo, "修改设备", logDetails, operatorName);
                return true;
            }
            return false;
        }

        /// <summary>
        /// 新增单台设备并记录日志
        /// </summary>
        /// <summary>
        /// 新增单台设备（完整字段）并记录日志
        /// </summary>
        public async Task<bool> AddAssetAsync(Asset asset, string operatorName)
        {
            var (sql, parameters) = BuildAssetInsert(asset);
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            if (rows > 0)
            {
                await SqlHelper.WriteLogAsync(asset.SwNo, "新增设备", $"新设备入库 {asset.DeviceTag}，姓名:[{asset.OwnerName}]", operatorName);
                return true;
            }
            return false;
        }

        /// <summary>构建 Assets_Master 完整 INSERT 语句与参数（AddAssetAsync / AddAssetWithSoftwareAsync 共用）</summary>
        private static (string Sql, SqlParameter[] Parameters) BuildAssetInsert(Asset asset)
        {
            string sql = @"
                INSERT INTO Assets_Master 
                (SW_No, Site, Department, Device_Type, Brand, Model, Owner_Chinese_Name, [Host_SN], Host_Name,
                 Processor, RAM, Hard_disk, OS, Antivirus, Buy_Date, STATUS, Asset_Name, IP_Address, MAC_Address,
                 Disk_Type, Monitor, Battery, Last_Boot, Floor, Disk_Serials, Video_Controller, UpdatedAt)
                VALUES 
                (@swNo, @site, @department, @deviceType, @brand, @model, @ownerCN, @hostSN, @hostName,
                 @cpu, @ram, @disk, @os, @antivirus, @buyDate, @status, @assetName, @ipAddress, @macAddress,
                 @diskType, @monitor, @battery, @lastBoot, @floor, @diskSerials, @videoController, GETDATE())";

            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@swNo", asset.SwNo),
                new SqlParameter("@site", asset.Site),
                new SqlParameter("@department", asset.Department),
                new SqlParameter("@deviceType", asset.DeviceType),
                new SqlParameter("@brand", asset.Brand),
                new SqlParameter("@model", asset.Model),
                new SqlParameter("@ownerCN", asset.OwnerName),
                new SqlParameter("@hostSN", asset.HostSN),
                new SqlParameter("@hostName", asset.HostName),
                new SqlParameter("@cpu", asset.Processor),
                new SqlParameter("@ram", asset.RAM),
                new SqlParameter("@disk", asset.HardDisk),
                new SqlParameter("@os", asset.OS),
                new SqlParameter("@antivirus", asset.Antivirus),
                new SqlParameter("@buyDate", string.IsNullOrWhiteSpace(asset.BuyDate) ? (object)DBNull.Value : asset.BuyDate),
                new SqlParameter("@status", string.IsNullOrEmpty(asset.Status) ? AssetStatus.InStock : asset.Status),
                new SqlParameter("@assetName", asset.AssetName),
                new SqlParameter("@ipAddress", asset.IPAddress),
                new SqlParameter("@macAddress", asset.MacAddress),
                new SqlParameter("@diskType", asset.DiskType),
                new SqlParameter("@monitor", asset.Monitor),
                new SqlParameter("@battery", asset.Battery),
                new SqlParameter("@lastBoot", asset.LastBoot),
                new SqlParameter("@floor", asset.Floor),
                new SqlParameter("@diskSerials", asset.DiskSerials),
                new SqlParameter("@videoController", asset.VideoController)
            };
            return (sql, parameters);
        }

        /// <summary>
        /// 单台机器入库（事务）：资产主表 INSERT 与软件清单整批替换在**同一个事务**内完成，
        /// 任一步失败整体回滚——不会出现“资产已入库但软件清单没写进去”的半成品。
        /// 异常直接抛出（事务已回滚），由调用方逐台捕获记录原因并继续下一台。
        /// </summary>
        public async Task<bool> AddAssetWithSoftwareAsync(Asset asset, List<SoftwareInfo>? software, string operatorName)
        {
            var (sql, parameters) = BuildAssetInsert(asset);
            List<(string Sql, SqlParameter[] Parameters)> commands = new List<(string, SqlParameter[])> { (sql, parameters) };

            if (software != null && software.Count > 0)
            {
                commands.Add(("DELETE FROM Assets_Software WHERE SW_No = @swNo",
                    new[] { new SqlParameter("@swNo", asset.SwNo) }));

                foreach (SoftwareInfo s in software)
                {
                    commands.Add((@"INSERT INTO Assets_Software (SW_No, Display_Name, Display_Version, Publisher)
                                     VALUES (@swNo, @name, @version, @publisher)",
                        new[]
                        {
                            new SqlParameter("@swNo", asset.SwNo),
                            new SqlParameter("@name", s.DisplayName ?? string.Empty),
                            new SqlParameter("@version", s.DisplayVersion ?? string.Empty),
                            new SqlParameter("@publisher", s.Publisher ?? string.Empty)
                        }));
                }
            }

            await SqlHelper.ExecuteInTransactionAsync(commands.ToArray());
            await SqlHelper.WriteLogAsync(asset.SwNo, "新增设备", $"新设备入库 {asset.DeviceTag}，姓名:[{asset.OwnerName}]", operatorName);
            return true;
        }

        /// <summary>
        /// 只回填采集补充字段（IP/MAC/硬盘类型/显示器/电池/上次开机），不触碰其他字段。
        /// 用于资产收集入库时，把已存在的存量资产（序列号/主机名命中）的采集信息更新为本次采集值。
        /// </summary>
        public async Task<bool> UpdateDiscoveryExtrasAsync(
            string swNo, string ipAddress, string macAddress, string diskType, string monitor,
            string battery, string lastBoot, string operatorName,
            string diskSerials = "", string videoController = "")
        {
            string sql = @"UPDATE Assets_Master
                           SET IP_Address = @ipAddress, MAC_Address = @macAddress,
                               Disk_Type = @diskType, Monitor = @monitor,
                               Battery = @battery, Last_Boot = @lastBoot,
                               Disk_Serials = @diskSerials, Video_Controller = @videoController,
                               UpdatedAt = GETDATE()
                           WHERE SW_No = @swNo
                             -- 软删除守卫：已删除资产不回填（与 ApplyCompareResultAsync 同约定，防复活已删记录）
                             AND (IsDeleted IS NULL OR IsDeleted = 0)";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@ipAddress", ipAddress ?? string.Empty),
                new SqlParameter("@macAddress", macAddress ?? string.Empty),
                new SqlParameter("@diskType", diskType ?? string.Empty),
                new SqlParameter("@monitor", monitor ?? string.Empty),
                new SqlParameter("@battery", battery ?? string.Empty),
                new SqlParameter("@lastBoot", lastBoot ?? string.Empty),
                new SqlParameter("@diskSerials", diskSerials ?? string.Empty),
                new SqlParameter("@videoController", videoController ?? string.Empty),
                new SqlParameter("@swNo", swNo));
            if (rows > 0)
            {
                await SqlHelper.WriteLogAsync(swNo, "资产收集", "采集回填硬件信息（IP/MAC/硬盘/显示器/电池/开机/硬盘序列号/显卡）", operatorName);
            }
            return rows > 0;
        }

        /// <summary>
        /// 用本次采集结果更新台账中已存在的资产（“新信息替换旧信息”）。
        /// 仅更新机器侧可推导字段（设备类型/品牌/型号/序列号/主机名/CPU/内存/硬盘/OS/防毒/IP/MAC/硬盘类型/
        /// 显示器/电池/上次开机/硬盘序列号/显卡），不触碰人工管理字段（资产编号/厂区/部门/负责人/状态/购买日期等）。
        /// 先读旧值逐字段对比，有变化才 UPDATE 并写变更履历（含 旧值→新值 明细），无变化不产生日志噪音；
        /// 资产不存在或已软删除返回 null（不更新不写日志）。返回变更摘要（空串=无变化）。
        /// </summary>
        public async Task<string?> UpdateAssetFromDiscoveryAsync(string swNo, MachineDiscoveryResult result, string operatorName)
        {
            if (string.IsNullOrWhiteSpace(swNo) || result == null) return null;

            DataTable dt = await SqlHelper.ExecuteTableAsync(
                "SELECT TOP 1 * FROM Assets_Master WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)",
                new SqlParameter("@swNo", swNo));
            if (dt == null || dt.Rows.Count == 0) return null;
            DataRow old = dt.Rows[0];

            List<string> changes = new List<string>();
            AddDiscoveryChange(changes, "设备类型", old["Device_Type"], result.DeviceType);
            AddDiscoveryChange(changes, "品牌", old["Brand"], result.Brand);
            AddDiscoveryChange(changes, "型号", old["Model"], result.Model);
            AddDiscoveryChange(changes, "序列号", old["Host_SN"], result.HostSN);
            AddDiscoveryChange(changes, "主机名", old["Host_Name"], result.HostName);
            AddDiscoveryChange(changes, "CPU", old["Processor"], result.Processor);
            AddDiscoveryChange(changes, "内存", old["RAM"], result.RAM);
            AddDiscoveryChange(changes, "硬盘", old["Hard_disk"], result.HardDisk);
            AddDiscoveryChange(changes, "操作系统", old["OS"], result.OS);
            AddDiscoveryChange(changes, "防毒软件", old["Antivirus"], result.Antivirus);
            AddDiscoveryChange(changes, "IP 地址", old["IP_Address"], result.IPAddress);
            AddDiscoveryChange(changes, "MAC 地址", old["MAC_Address"], result.MacAddress);
            AddDiscoveryChange(changes, "硬盘类型", old["Disk_Type"], result.DiskInterfaceType);
            AddDiscoveryChange(changes, "显示器", old["Monitor"], result.Monitor);
            AddDiscoveryChange(changes, "电池", old["Battery"], result.BatteryHealth);
            AddDiscoveryChange(changes, "上次开机", old["Last_Boot"], result.LastBootTime);
            AddDiscoveryChange(changes, "硬盘序列号", SafeRowValue(old, "Disk_Serials"), result.DiskSerials);
            AddDiscoveryChange(changes, "显卡", SafeRowValue(old, "Video_Controller"), result.VideoController);

            // AD 域反查增强：仅在采集已成功补全人员/组织信息（AdEnriched）且新值非空时才覆盖负责人/部门/厂区，
            // 避免无 AD 数据时把台账已有值清空；与“导入即信任 AD 为权威来源”的设计一致。
            bool syncAdMeta = result.AdEnriched
                && (!string.IsNullOrWhiteSpace(result.AdDisplayName)
                    || !string.IsNullOrWhiteSpace(result.AdDepartment)
                    || !string.IsNullOrWhiteSpace(result.AdSite));
            if (syncAdMeta)
            {
                if (!string.IsNullOrWhiteSpace(result.AdDisplayName))
                    AddDiscoveryChange(changes, "负责人", old["Owner_Chinese_Name"], result.AdDisplayName);
                if (!string.IsNullOrWhiteSpace(result.AdDepartment))
                    AddDiscoveryChange(changes, "部门", old["Department"], result.AdDepartment);
                if (!string.IsNullOrWhiteSpace(result.AdSite))
                    AddDiscoveryChange(changes, "厂区", old["Site"], result.AdSite);
            }

            if (changes.Count == 0) return string.Empty;

            string sql = @"
                UPDATE Assets_Master
                SET Device_Type = @deviceType, Brand = @brand, Model = @model,
                    [Host_SN] = @hostSN, Host_Name = @hostName,
                    Processor = @cpu, RAM = @ram, Hard_disk = @disk, OS = @os, Antivirus = @antivirus,
                    IP_Address = @ipAddress, MAC_Address = @macAddress,
                    Disk_Type = @diskType, Monitor = @monitor, Battery = @battery, Last_Boot = @lastBoot,
                    Disk_Serials = @diskSerials, Video_Controller = @videoController,
                    UpdatedAt = GETDATE()";
            if (syncAdMeta)
            {
                sql = sql + @",
                    Owner_Chinese_Name = @ownerCN,
                    Department = @department,
                    Site = @site";
            }
            sql = sql + @"
                WHERE SW_No = @swNo
                  -- 软删除守卫：已删除资产不更新（与 ApplyCompareResultAsync 同约定，防复活已删记录）
                  AND (IsDeleted IS NULL OR IsDeleted = 0)";
            List<SqlParameter> updateParams = new List<SqlParameter>
            {
                new SqlParameter("@deviceType", result.DeviceType ?? string.Empty),
                new SqlParameter("@brand", result.Brand ?? string.Empty),
                new SqlParameter("@model", result.Model ?? string.Empty),
                new SqlParameter("@hostSN", result.HostSN ?? string.Empty),
                new SqlParameter("@hostName", result.HostName ?? string.Empty),
                new SqlParameter("@cpu", result.Processor ?? string.Empty),
                new SqlParameter("@ram", result.RAM ?? string.Empty),
                new SqlParameter("@disk", result.HardDisk ?? string.Empty),
                new SqlParameter("@os", result.OS ?? string.Empty),
                new SqlParameter("@antivirus", result.Antivirus ?? string.Empty),
                new SqlParameter("@ipAddress", result.IPAddress ?? string.Empty),
                new SqlParameter("@macAddress", result.MacAddress ?? string.Empty),
                new SqlParameter("@diskType", result.DiskInterfaceType ?? string.Empty),
                new SqlParameter("@monitor", result.Monitor ?? string.Empty),
                new SqlParameter("@battery", result.BatteryHealth ?? string.Empty),
                new SqlParameter("@lastBoot", result.LastBootTime ?? string.Empty),
                new SqlParameter("@diskSerials", result.DiskSerials ?? string.Empty),
                new SqlParameter("@videoController", result.VideoController ?? string.Empty),
                new SqlParameter("@swNo", swNo)
            };
            if (syncAdMeta)
            {
                updateParams.Add(new SqlParameter("@ownerCN", result.AdDisplayName ?? string.Empty));
                updateParams.Add(new SqlParameter("@department", result.AdDepartment ?? string.Empty));
                updateParams.Add(new SqlParameter("@site", result.AdSite ?? string.Empty));
            }
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, updateParams.ToArray());
            if (rows > 0)
            {
                await SqlHelper.WriteLogAsync(swNo, "资产收集", "采集更新：" + string.Join("；", changes), operatorName);
            }
            return string.Join("；", changes);
        }

        /// <summary>读行中某列（老库未迁移时列不存在，防御性跳过，与 MapAssetRow 同约定）</summary>
        private static string SafeRowValue(DataRow row, string column)
            => row.Table.Columns.Contains(column) ? row[column]?.ToString() ?? string.Empty : string.Empty;

        /// <summary>采集值 vs 台账旧值 变化判定：忽略大小写/首尾空白，有差异才加入变更明细</summary>
        private static void AddDiscoveryChange(List<string> changes, string name, object? oldValue, string newValue)
        {
            string o = oldValue?.ToString()?.Trim() ?? string.Empty;
            string n = (newValue ?? string.Empty).Trim();
            if (!string.Equals(o, n, StringComparison.OrdinalIgnoreCase))
            {
                changes.Add(name + " [" + o + " -> " + n + "]");
            }
        }

        /// <summary>
        /// 创建采集任务（Discovery_Tasks 插入一行，Status=进行中），返回 Task_ID；失败返回 0。
        /// hostsTotal 记录本批全部主机列表（供历史查询与失败重采回放）。
        /// 与 InventoryRepository 的 SCOPE_IDENTITY 取 ID 方式一致（INSERT + 同作用域取自增值）。
        /// </summary>
        public async Task<int> CreateDiscoveryTaskAsync(string taskName, int totalHosts, string hostsTotal, string operatorName)
        {
            string sql = "INSERT INTO Discovery_Tasks (Task_Name, Total_Hosts, Status, Operator, Hosts_Total) VALUES (@name, @total, N'进行中', @operator, @hostsTotal); SELECT SCOPE_IDENTITY();";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@name", taskName ?? string.Empty),
                new SqlParameter("@total", totalHosts),
                new SqlParameter("@hostsTotal", string.IsNullOrWhiteSpace(hostsTotal) ? (object)DBNull.Value : hostsTotal),
                new SqlParameter("@operator", operatorName ?? "Admin")
            };
            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                using (SqlCommand cmd = new SqlCommand(sql, conn, tx))
                {
                    cmd.Parameters.AddRange(parameters);
                    object? id = await cmd.ExecuteScalarAsync();
                    return id == null || id == DBNull.Value ? 0 : Convert.ToInt32(id);
                }
            });
        }

        /// <summary>
        /// 采集任务完成回填：写入结束时间、成功/失败计数、状态（已完成/已取消）、摘要与失败主机列表。
        /// </summary>
        public async Task<bool> CompleteDiscoveryTaskAsync(int taskId, int successCount, int failedCount, string status, string summary, string hostsFailed)
        {
            if (taskId <= 0) return false;
            int rows = await SqlHelper.ExecuteNonQueryAsync(@"
                UPDATE Discovery_Tasks
                SET Finished_At = GETDATE(),
                    Success_Count = @success,
                    Failed_Count = @failed,
                    Status = @status,
                    Summary = @summary,
                    Hosts_Failed = @hostsFailed
                WHERE Task_ID = @taskId",
                new SqlParameter("@success", successCount),
                new SqlParameter("@failed", failedCount),
                new SqlParameter("@status", status ?? "已完成"),
                new SqlParameter("@summary", string.IsNullOrWhiteSpace(summary) ? (object)DBNull.Value : summary),
                new SqlParameter("@hostsFailed", string.IsNullOrWhiteSpace(hostsFailed) ? (object)DBNull.Value : hostsFailed),
                new SqlParameter("@taskId", taskId));
            return rows > 0;
        }

        /// <summary>采集任务历史列表（按开始时间倒序，最多 200 条；供采集历史窗口展示）</summary>
        public async Task<DataTable> GetDiscoveryTasksAsync()
        {
            return await SqlHelper.ExecuteTableAsync(@"
                SELECT Task_ID, Task_Name, Started_At, Finished_At, Total_Hosts, Success_Count, Failed_Count,
                       Status, Summary, Operator, Hosts_Total, Hosts_Failed
                FROM Discovery_Tasks
                ORDER BY Started_At DESC");
        }

        /// <summary>
        /// 记录 WMI 放行脚本审计事件（导出），返回 Log_ID；失败返回 0。
        /// 记录谁/何时/对哪些主机生成了脚本及保存路径（P3 WMI 脚本执行审计）。
        /// </summary>
        public async Task<int> CreateWmiScriptLogAsync(string actionType, int hostCount, string hosts, string scriptPath, string operatorName)
        {
            string sql = @"INSERT INTO Wmi_Script_Logs (Action_Type, Host_Count, Hosts, Script_Path, Operator)
                           VALUES (@action, @count, @hosts, @path, @op); SELECT SCOPE_IDENTITY();";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@action", string.IsNullOrWhiteSpace(actionType) ? "导出" : actionType),
                new SqlParameter("@count", hostCount),
                new SqlParameter("@hosts", string.IsNullOrWhiteSpace(hosts) ? (object)DBNull.Value : hosts),
                new SqlParameter("@path", string.IsNullOrWhiteSpace(scriptPath) ? (object)DBNull.Value : scriptPath),
                new SqlParameter("@op", operatorName ?? "Admin")
            };
            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                using (SqlCommand cmd = new SqlCommand(sql, conn, tx))
                {
                    cmd.Parameters.AddRange(parameters);
                    object? id = await cmd.ExecuteScalarAsync();
                    return id == null || id == DBNull.Value ? 0 : Convert.ToInt32(id);
                }
            });
        }

        /// <summary>标记 WMI 放行脚本已在目标机执行（人工回填；已标记的不重复覆盖）</summary>
        public async Task<bool> MarkWmiScriptExecutedAsync(int logId, string operatorName)
        {
            if (logId <= 0) return false;
            return await SqlHelper.ExecuteNonQueryAsync(@"
                UPDATE Wmi_Script_Logs
                SET Executed_At = GETDATE(), Executed_By = @op
                WHERE Log_ID = @id AND Executed_At IS NULL",
                new SqlParameter("@id", logId),
                new SqlParameter("@op", operatorName ?? "Admin")) > 0;
        }

        /// <summary>查询 WMI 脚本审计记录（按生成时间倒序，最多 200 条）</summary>
        public async Task<DataTable> GetWmiScriptLogsAsync()
        {
            return await SqlHelper.ExecuteTableAsync(@"
                SELECT Log_ID, Action_Type, Host_Count, Hosts, Script_Path, Operator, Generated_At, Executed_At, Executed_By
                FROM Wmi_Script_Logs
                ORDER BY Generated_At DESC");
        }

        /// <summary>
        /// 网络设备清单（打印机/路由器/交换机），筛选 + 搜索全部在仓储层参数化完成（list 与 KPI 各自独立查询）。
        /// 筛选：厂区/楼层/设备类型/资产状态(STATUS)/网络状态(Net_Status)/品牌/负责人；
        /// 搜索：名称/资产编号/IP/MAC/序列号 模糊匹配。空参数表示不限制。
        /// </summary>
        public async Task<DataTable> GetNetworkDevicesAsync(
            string site = "", string floor = "", string deviceType = "",
            string assetStatus = "", string netStatus = "",
            string brand = "", string owner = "", string searchKey = "")
        {
            var (sql, parameters) = BuildNetworkDevicesQuery(site, floor, deviceType, assetStatus, netStatus, brand, owner, searchKey);
            return await SqlHelper.ExecuteTableAsync(sql, parameters);
        }

        /// <summary>
        /// 网络设备 KPI：总数 + 在线/离线/异常/维护中（未知 = 总数 − 已分类，由调用方计算）。
        /// 单行聚合查询，口径 = 未软删除的 路由器/交换机/打印机。
        /// </summary>
        public async Task<DataTable> GetNetworkDeviceKpiAsync()
        {
            string sql = @"
                SELECT 
                    COUNT(*) AS Total,
                    -- 无匹配行时 SUM 返回 NULL（0 台设备也会出这一行，COUNT=0 但 SUM=NULL），
                    -- 必须 ISNULL 兜底为 0，否则 C# 侧 Convert.ToInt32(row[""Online""]) 抛 DBNull 转换异常
                    ISNULL(SUM(CASE WHEN Net_Status = N'在线' THEN 1 ELSE 0 END), 0) AS Online,
                    ISNULL(SUM(CASE WHEN Net_Status = N'离线' THEN 1 ELSE 0 END), 0) AS Offline,
                    ISNULL(SUM(CASE WHEN Net_Status = N'异常' THEN 1 ELSE 0 END), 0) AS Abnormal,
                    ISNULL(SUM(CASE WHEN Net_Status = N'维护中' THEN 1 ELSE 0 END), 0) AS Maintenance
                FROM Assets_Master
                WHERE Device_Type IN (N'路由器', N'交换机', N'打印机')
                  AND (IsDeleted IS NULL OR IsDeleted = 0)";

            return await SqlHelper.ExecuteTableAsync(sql);
        }

        /// <summary>
        /// 网络设备详情（单行，资产字段 + 网络专属字段），供详情页展示；
        /// 网络设备与资产本就是同一行数据，天然联动资产履历/维修记录/转移/工单。
        /// </summary>
        public async Task<DataTable> GetNetworkDeviceDetailAsync(string swNo)
        {
            string sql = @"
                SELECT 
                    SW_No AS '资产编号', Site AS '厂区', Department AS '部门',
                    Device_Type AS '设备类型', Brand AS '品牌', Model AS '型号',
                    [Host_SN] AS '序列号', Owner_Chinese_Name AS '负责人',
                    STATUS AS '资产状态', Asset_Name AS '名称',
                    IP_Address AS '管理IP', MAC_Address AS 'MAC地址',
                    Floor AS '楼层', VLAN AS 'VLAN', Gateway AS '网关',
                    Dns_Servers AS 'DNS', Cabinet AS '机房',
                    Net_Status AS '网络状态', Last_Check_Time AS '最后检测', Ping_Latency AS 'Ping延迟',
                    Buy_Date AS '购买日期'
                FROM Assets_Master
                WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)";

            return await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@swNo", swNo));
        }

        /// <summary>组装网络设备列表查询（WHERE 全参数化，筛选/搜索空值不追加条件）</summary>
        private static (string Sql, SqlParameter[] Parameters) BuildNetworkDevicesQuery(
            string site, string floor, string deviceType, string assetStatus, string netStatus,
            string brand, string owner, string searchKey)
        {
            string where = "Device_Type IN (N'路由器', N'交换机', N'打印机') AND (IsDeleted IS NULL OR IsDeleted = 0)";
            List<SqlParameter> ps = new List<SqlParameter>();

            if (!string.IsNullOrEmpty(site)) { where += " AND Site = @site"; ps.Add(new SqlParameter("@site", site)); }
            if (!string.IsNullOrEmpty(floor)) { where += " AND Floor = @floor"; ps.Add(new SqlParameter("@floor", floor)); }
            if (!string.IsNullOrEmpty(deviceType)) { where += " AND Device_Type = @deviceType"; ps.Add(new SqlParameter("@deviceType", deviceType)); }
            if (!string.IsNullOrEmpty(assetStatus)) { where += " AND STATUS = @assetStatus"; ps.Add(new SqlParameter("@assetStatus", assetStatus)); }
            if (!string.IsNullOrEmpty(netStatus))
            {
                // “未知”包含从未检测（Net_Status 为 NULL）的设备
                where += netStatus == NetStatus.Unknown
                    ? " AND (Net_Status IS NULL OR Net_Status = @netStatus)"
                    : " AND Net_Status = @netStatus";
                ps.Add(new SqlParameter("@netStatus", netStatus));
            }
            if (!string.IsNullOrEmpty(brand)) { where += " AND Brand = @brand"; ps.Add(new SqlParameter("@brand", brand)); }
            if (!string.IsNullOrEmpty(owner)) { where += " AND Owner_Chinese_Name = @owner"; ps.Add(new SqlParameter("@owner", owner)); }
            if (!string.IsNullOrEmpty(searchKey))
            {
                where += " AND (Asset_Name LIKE @k OR SW_No LIKE @k OR IP_Address LIKE @k OR MAC_Address LIKE @k OR Host_SN LIKE @k)";
                ps.Add(new SqlParameter("@k", "%" + searchKey + "%"));
            }

            string sql = $@"
                SELECT 
                    Site AS '厂区', Floor AS '楼层', Asset_Name AS '名称',
                    Device_Type AS '设备类型', Model AS '型号',
                    IP_Address AS 'IP地址', MAC_Address AS 'MAC地址',
                    Owner_Chinese_Name AS '负责人', Department AS '部门', Brand AS '品牌',
                    SW_No AS '资产编号', [Host_SN] AS '序列号', STATUS AS '资产状态',
                    Net_Status AS '网络状态', Last_Check_Time AS '最后检测', Ping_Latency AS 'Ping延迟'
                FROM Assets_Master
                WHERE {where}
                ORDER BY Floor, Device_Type, Asset_Name";

            return (sql, ps.ToArray());
        }

        /// <summary>
        /// 保存一次网络检测结果（事务）：检测历史写入 Network_Check_Logs + 回填 Net_Status/Last_Check_Time/Ping_Latency，
        /// 任一步失败整体回滚。维护中（人工置位）设备保留维护中状态，仅记录检测与刷新检测时间。
        /// </summary>
        public async Task SaveNetworkCheckAsync(
            string swNo, string netStatus, int? pingMs, bool? dnsOk, string? tcpPorts, string operatorName)
        {
            string insertSql = @"
                INSERT INTO Network_Check_Logs (SW_No, Net_Status, Ping_Ms, Dns_Ok, Tcp_Ports, Operator, Check_Time)
                VALUES (@swNo, @status, @ping, @dns, @ports, @operatorName, GETDATE())";

            string updateSql = @"
                UPDATE Assets_Master 
                SET Net_Status = CASE WHEN Net_Status = N'维护中' THEN Net_Status ELSE @status END,
                    Last_Check_Time = GETDATE(),
                    Ping_Latency = @ping
                WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)";

            SqlParameter[] insertParams = new SqlParameter[]
            {
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@status", netStatus),
                new SqlParameter("@ping", (object?)pingMs ?? DBNull.Value),
                new SqlParameter("@dns", (object?)dnsOk ?? DBNull.Value),
                new SqlParameter("@ports", (object?)tcpPorts ?? DBNull.Value),
                new SqlParameter("@operatorName", operatorName)
            };

            SqlParameter[] updateParams = new SqlParameter[]
            {
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@status", netStatus),
                new SqlParameter("@ping", (object?)pingMs ?? DBNull.Value)
            };

            await SqlHelper.ExecuteInTransactionAsync((insertSql, insertParams), (updateSql, updateParams));
        }

        /// <summary>某设备最近的检测记录（Network_Check_Logs，倒序，列名带中文别名）</summary>
        public async Task<DataTable> GetNetworkCheckHistoryAsync(string swNo, int limit = 50)
        {
            string sql = @"
                SELECT TOP (@limit)
                    Check_Time AS '检测时间',
                    Net_Status AS '网络状态',
                    Ping_Ms AS 'Ping延迟',
                    CASE WHEN Dns_Ok = 1 THEN N'正常' WHEN Dns_Ok = 0 THEN N'失败' ELSE NULL END AS 'DNS',
                    Tcp_Ports AS '端口',
                    Operator AS '操作人'
                FROM Network_Check_Logs
                WHERE SW_No = @swNo
                ORDER BY Check_Time DESC";

            return await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@limit", limit));
        }

        /// <summary>
        /// 按管理 IP 在台账中查重（网络扫描入库前用）：IP_Address 可能为多 IP 分号拼接，
        /// 精确匹配任意一段即命中；返回已存在的资产编号，未命中返回 null。
        /// </summary>
        public async Task<string?> FindNetworkDeviceByIpAsync(string ip)
        {
            string sql = @"
                SELECT TOP 1 SW_No FROM Assets_Master
                WHERE (IsDeleted IS NULL OR IsDeleted = 0)
                  AND (IP_Address = @ip OR IP_Address LIKE @ip + ';%' OR IP_Address LIKE '%;' + @ip OR IP_Address LIKE '%;' + @ip + ';%')";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@ip", ip));
            if (dt == null || dt.Rows.Count == 0) return null;
            return dt.Rows[0][0]?.ToString();
        }

        /// <summary>生成下一个网络设备资产编号（NET0001…，按现有 NET 前缀最大值 +1）</summary>
        public async Task<string> GenerateNetworkSwNoAsync()
        {
            DataTable dt = await SqlHelper.ExecuteTableAsync(
                "SELECT TOP 1 SW_No FROM Assets_Master WHERE SW_No LIKE N'NET%' ORDER BY SW_No DESC");
            int next = 1;
            if (dt != null && dt.Rows.Count > 0)
            {
                string? last = dt.Rows[0][0]?.ToString();
                if (!string.IsNullOrEmpty(last) && last.Length > 3 && int.TryParse(last.Substring(3), out int n))
                {
                    next = n + 1;
                }
            }
            return "NET" + next.ToString("D4");
        }

        /// <summary>
        /// 网络扫描发现设备入库（事务）：按 IP 查重 → 生成 NET 编号 → 主表 INSERT + 回填网络状态 + 扫描日志，
        /// 任一步失败整体回滚；编号冲突自动重试一次。
        /// 返回 (是否入库, 资产编号, 结果说明)：Added=false 时 Reason 为 "IP 已存在" 或 "编号生成冲突"。
        /// </summary>
        public async Task<(bool Added, string SwNo, string Reason)> AddDiscoveredNetworkDeviceAsync(string ip, string name, string mac, string operatorName)
        {
            string? existing = await FindNetworkDeviceByIpAsync(ip);
            if (existing != null) return (false, existing, "IP 已存在");

            for (int attempt = 0; attempt < 2; attempt++)
            {
                string swNo = await GenerateNetworkSwNoAsync();

                Asset asset = new Asset
                {
                    SwNo = swNo,
                    DeviceType = AssetDeviceTypes.Switch, // 扫描发现的设备默认按交换机入库，可后续在编辑中改类型
                    AssetName = string.IsNullOrWhiteSpace(name) ? ip : name,
                    IPAddress = ip,
                    MacAddress = mac ?? "",             // 扫描解析的 MAC（ARP 表 / SendARP），可空
                    Status = AssetStatus.InStock,         // 发现设备默认“闲置”（未分配使用人/部门），在用需人工登记
                    Site = "",
                    Department = "",
                    Brand = "",
                    Model = "",
                    OwnerName = "",
                    HostSN = "",
                    HostName = name ?? ""
                };

                var (insertSql, insertParams) = BuildAssetInsert(asset);
                string updateSql = @"
                    UPDATE Assets_Master
                    SET Net_Status = N'在线', Last_Check_Time = GETDATE()
                    WHERE SW_No = @swNo";
                SqlParameter[] updateParams = { new SqlParameter("@swNo", swNo) };

                try
                {
                    await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
                    {
                        using (SqlCommand cmd = new SqlCommand(insertSql, conn, tx))
                        {
                            cmd.Parameters.AddRange(insertParams);
                            await cmd.ExecuteNonQueryAsync();
                        }
                        using (SqlCommand cmd = new SqlCommand(updateSql, conn, tx))
                        {
                            cmd.Parameters.AddRange(updateParams);
                            await cmd.ExecuteNonQueryAsync();
                        }
                        string macNote = string.IsNullOrEmpty(mac) ? "" : $"，MAC {mac}";
                        var (logSql, logParams) = SqlHelper.BuildLogCommand(swNo, "网络扫描", $"网络扫描发现并入库 {ip}（{asset.AssetName}{macNote}）", operatorName);
                        using (SqlCommand cmd = new SqlCommand(logSql, conn, tx))
                        {
                            if (logParams != null && logParams.Length > 0) cmd.Parameters.AddRange(logParams);
                            await cmd.ExecuteNonQueryAsync();
                        }
                        return 0;
                    }, System.Data.IsolationLevel.ReadCommitted);

                    return (true, swNo, "已入库");
                }
                catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
                {
                    // 资产编号并发冲突（极小概率），重试生成新编号
                }
            }
            return (false, "", "编号生成冲突");
        }

        /// <summary>
        /// 异步版：获取主界面过滤后的资产台账数据 DataTable；pageSize &lt;= 0 时不分页。
        /// </summary>
        public async Task<DataTable> GetFilteredAssetsAsync(string site, string dept, string deviceType, string status, bool? showRetired, string searchKey, bool? onlySuspicious, int offset = 0, int pageSize = 0, string? sortColumn = null, bool sortAscending = true)
        {
            var (sql, parameters) = BuildFilteredAssetsQuery(site, dept, deviceType, status, showRetired, searchKey, onlySuspicious, offset, pageSize, sortColumn, sortAscending);
            return await SqlHelper.ExecuteTableAsync(sql, parameters);
        }

        /// <summary>
        /// 异步版：获取过滤后资产总条数（供分页显示总页数与记录数，避免物化全表）。
        /// </summary>
        public async Task<int> GetFilteredAssetCountAsync(string site, string dept, string deviceType, string status, bool? showRetired, string searchKey, bool? onlySuspicious)
        {
            var (whereSql, parameters) = BuildFilteredAssetsWhere(site, dept, deviceType, status, showRetired, searchKey, onlySuspicious);
            DataTable dt = await SqlHelper.ExecuteTableAsync($"SELECT COUNT(*) FROM Assets_Master {whereSql}", parameters);
            if (dt == null || dt.Rows.Count == 0) return 0;
            return Convert.ToInt32(dt.Rows[0][0]);
        }

        /// <summary>
        /// 组装过滤条件 WHERE 子句（台账列表与计数共用，保证口径一致）。
        /// </summary>
        private static (string WhereSql, SqlParameter[] Parameters) BuildFilteredAssetsWhere(string site, string dept, string deviceType, string status, bool? showRetired, string searchKey, bool? onlySuspicious)
        {
            string whereSql = "WHERE 1=1 AND (IsDeleted IS NULL OR IsDeleted = 0)";
            List<SqlParameter> paramList = new List<SqlParameter>();

            if (!string.IsNullOrEmpty(site) && site != "全部厂区")
            {
                whereSql += " AND Site = @site";
                paramList.Add(new SqlParameter("@site", site));
            }

            if (!string.IsNullOrEmpty(dept) && dept != "全部部门")
            {
                whereSql += " AND Department = @dept";
                paramList.Add(new SqlParameter("@dept", dept));
            }

            if (!string.IsNullOrEmpty(deviceType) && deviceType != "全部类型")
            {
                whereSql += " AND Device_Type = @devType";
                paramList.Add(new SqlParameter("@devType", deviceType));
            }

            if (!string.IsNullOrEmpty(status) && status != "全部状态")
            {
                whereSql += " AND STATUS = @status";
                paramList.Add(new SqlParameter("@status", status));
            }
            else if (showRetired.HasValue && showRetired.Value == false)
            {
                whereSql += " AND STATUS != 'Retired' AND STATUS != '报废'";
            }

            if (!string.IsNullOrWhiteSpace(searchKey) && searchKey != "输入姓名" && searchKey != "搜索")
            {
                string cleanKey = searchKey.Trim();
                whereSql += @" AND (
                    Owner_Chinese_Name LIKE @search 
                    OR SW_No LIKE @search 
                    OR Host_Name LIKE @search 
                    OR Host_SN LIKE @search 
                    OR Brand LIKE @search 
                    OR Model LIKE @search
                )";
                paramList.Add(new SqlParameter("@search", "%" + cleanKey + "%"));
            }

            if (onlySuspicious.HasValue && onlySuspicious.Value)
            {
                // 仅看可疑资产：新资产 / 配置变化 / 疑似换机 / 比对失败
                whereSql += @" AND (Discovery_Compare LIKE '%新资产%'
                         OR Discovery_Compare LIKE '%配置变化%'
                         OR Discovery_Compare LIKE '%疑似换机%'
                         OR Discovery_Compare LIKE '%新机%'
                         OR Discovery_Compare LIKE '%比对失败%')";
            }

            return (whereSql, paramList.ToArray());
        }

        /// <summary>
        /// 台账表头可排序列白名单（列头排序只允许这些列，防止 SQL 注入）
        /// </summary>
        private static readonly HashSet<string> SortableColumns = new HashSet<string>
        {
            "SW_No", "Asset_Name", "Device_Type", "Owner_Chinese_Name",
            "STATUS", "Department", "Processor", "Discovery_Compare"
        };

        /// <summary>把外部传入的排序列解析为白名单内的物理列名（非法/空值回退为默认列）</summary>
        private static string ResolveSortColumn(string? sortColumn)
        {
            return !string.IsNullOrEmpty(sortColumn) && SortableColumns.Contains(sortColumn) ? sortColumn : "SW_No";
        }

        private static (string Sql, SqlParameter[] Parameters) BuildFilteredAssetsQuery(string site, string dept, string deviceType, string status, bool? showRetired, string searchKey, bool? onlySuspicious, int offset, int pageSize, string? sortColumn = null, bool sortAscending = true)
        {
            var (whereSql, whereParams) = BuildFilteredAssetsWhere(site, dept, deviceType, status, showRetired, searchKey, onlySuspicious);

            string sql = $@"
            SELECT 
                SW_No AS '资产编号', 
                Owner_Chinese_Name AS '姓名', 
                Department AS '使用部门', 
                Host_Name AS '主机名', 
                STATUS AS '状态', 
                Device_Type AS '设备类型', 
                Site AS '厂区', 
                Brand AS '品牌', 
                Model AS '型号',
                [Host_SN] AS '序列号', 
                Processor AS '处理器', 
                RAM AS '内存', 
                Hard_disk AS '硬盘', 
                OS AS '操作系统', 
                Antivirus AS '防毒软件', 
                Buy_Date AS '购买日期', 
                UpdatedAt AS '最后修改时间', 
                Discovery_Compare AS '采集比对',
                Asset_Name AS '名称',
                IP_Address AS 'IP地址',
                MAC_Address AS 'MAC地址',
                Disk_Type AS '硬盘类型',
                Monitor AS '显示器',
                Battery AS '电池健康',
                Last_Boot AS '上次开机',
                Floor AS '楼层'
            FROM Assets_Master {whereSql}";

            // 解析出白名单内的物理排序列（非法/空值回退为 SW_No）
            string resolvedSort = ResolveSortColumn(sortColumn);
            // 稳定次序附加列：当主排序列本身已是 SW_No 时，不可再追加同名 SW_No，
            // 否则会生成 ORDER BY SW_No DESC, SW_No ASC 触发 SQL 报错“排序依据列表中多次指定了某一列”。
            string tiebreaker = resolvedSort == "SW_No" ? string.Empty : ", SW_No ASC";

            if (pageSize > 0)
            {
                string orderBy = $"{resolvedSort} {(sortAscending ? "ASC" : "DESC")}{tiebreaker}";
                sql += $" ORDER BY {orderBy} OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY";
                List<SqlParameter> ps = new List<SqlParameter>(whereParams);
                ps.Add(new SqlParameter("@offset", offset));
                ps.Add(new SqlParameter("@pageSize", pageSize));
                return (sql, ps.ToArray());
            }

            if (!string.IsNullOrEmpty(sortColumn))
            {
                // 不分页（导出报表）时也尊重当前排序
                sql += $" ORDER BY {resolvedSort} {(sortAscending ? "ASC" : "DESC")}{tiebreaker}";
            }

            return (sql, whereParams);
        }
    }
}
```

## File: ITAssetManager/Repositories (数据访问层)/DictRepository.cs
```csharp
using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 字典表仓储：设备类型 / 状态等下拉规范值，可在界面维护（Asset_Dict），无需改代码即可新增类型。
    /// </summary>
    public class DictRepository
    {
        public const string TypeDeviceType = "DeviceType";
        public const string TypeStatus = "Status";
        public const string TypeSite = "Site";
        public const string TypeDepartment = "Department";
        public const string TypeBrand = "Brand";

        /// <summary>
        /// 建表 + 种子数据（仅当对应类型为空时写入内置规范值，用户自定义值不会被覆盖）
        /// </summary>
        public async Task<bool> EnsureSchemaAsync()
        {
            try
            {
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Asset_Dict') IS NULL
                    BEGIN
                        CREATE TABLE Asset_Dict (
                            Dict_ID INT IDENTITY(1,1) PRIMARY KEY,
                            Dict_Type NVARCHAR(50) NOT NULL,
                            Dict_Value NVARCHAR(100) NOT NULL,
                            Sort_Order INT NOT NULL DEFAULT(0),
                            Is_Active BIT NOT NULL DEFAULT(1),
                            CONSTRAINT UQ_Asset_Dict UNIQUE (Dict_Type, Dict_Value)
                        );
                    END");

                // 设备类型种子
                await SeedIfEmptyAsync(TypeDeviceType, AssetDeviceTypes.All);
                // 状态种子
                await SeedIfEmptyAsync(TypeStatus, new[]
                {
                    AssetStatus.InUse, AssetStatus.InStock, AssetStatus.Spare,
                    AssetStatus.InRepair, AssetStatus.Borrowed, AssetStatus.Retired
                });
                // 厂区种子（部门/品牌为开放值：不预置种子，运行时与库中历史值合并）
                await SeedIfEmptyAsync(TypeSite, new[] { "BGX", "TRP", "BPS" });

                // 状态字典历史值统一：英文 → 规范中文（幂等；配合主表迁移，下拉/筛选随之变中文）
                foreach (var (oldValue, newValue) in AssetStatus.LegacyMappings)
                {
                    await SqlHelper.ExecuteNonQueryAsync(
                        "UPDATE Asset_Dict SET Dict_Value = @newValue WHERE Dict_Type = @type AND Dict_Value = @oldValue",
                        new SqlParameter("@type", TypeStatus),
                        new SqlParameter("@newValue", newValue),
                        new SqlParameter("@oldValue", oldValue));
                }

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("字典表迁移失败：" + ex.Message);
                return false;
            }
        }

        private static async Task SeedIfEmptyAsync(string dictType, string[] values)
        {
            DataTable count = await SqlHelper.ExecuteTableAsync(
                "SELECT COUNT(*) AS Cnt FROM Asset_Dict WHERE Dict_Type = @type",
                new SqlParameter("@type", dictType));

            if (count.Rows.Count == 0 || Convert.ToInt32(count.Rows[0]["Cnt"]) > 0) return;

            for (int i = 0; i < values.Length; i++)
            {
                await SqlHelper.ExecuteNonQueryAsync(
                    "INSERT INTO Asset_Dict (Dict_Type, Dict_Value, Sort_Order) VALUES (@type, @value, @sort)",
                    new SqlParameter("@type", dictType),
                    new SqlParameter("@value", values[i]),
                    new SqlParameter("@sort", i + 1));
            }
        }

        /// <summary>
        /// 获取某类型全部启用值（按排序）
        /// </summary>
        public async Task<string[]> GetItemsAsync(string dictType)
        {
            DataTable dt = await SqlHelper.ExecuteTableAsync(
                "SELECT Dict_Value FROM Asset_Dict WHERE Dict_Type = @type AND Is_Active = 1 ORDER BY Sort_Order, Dict_ID",
                new SqlParameter("@type", dictType));

            List<string> list = new List<string>();
            if (dt != null)
            {
                foreach (DataRow row in dt.Rows)
                {
                    list.Add(row["Dict_Value"].ToString() ?? "");
                }
            }
            return list.ToArray();
        }

        /// <summary>
        /// 全部字典项（字典维护窗体用）
        /// </summary>
        public async Task<DataTable> GetAllItemsAsync()
        {
            return await SqlHelper.ExecuteTableAsync(
                "SELECT Dict_ID, Dict_Type, Dict_Value, Sort_Order, Is_Active FROM Asset_Dict ORDER BY Dict_Type, Sort_Order, Dict_ID");
        }

        /// <summary>
        /// 一键同步：把 Assets_Master 中不在字典里的历史值批量补录（返回新增条数）
        /// </summary>
        public async Task<int> SyncFromAssetsAsync(string dictType)
        {
            string column = DictColumn(dictType); // 列名来自内部映射，非用户输入
            string sql = $@"
                INSERT INTO Asset_Dict (Dict_Type, Dict_Value, Sort_Order)
                SELECT DISTINCT @type, {column}, 0 FROM Assets_Master
                WHERE {column} IS NOT NULL
                  AND LTRIM(RTRIM(CONVERT(NVARCHAR(200), {column}))) <> ''
                  AND NOT EXISTS (
                      SELECT 1 FROM Asset_Dict d
                      WHERE d.Dict_Type = @type AND d.Dict_Value = {column}
                  )";
            return await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@type", dictType));
        }

        /// <summary>
        /// 启用/停用字典值（停用后不出现在下拉中，但保留在库）
        /// </summary>
        public async Task<bool> SetActiveAsync(int dictId, bool active)
        {
            int rows = await SqlHelper.ExecuteNonQueryAsync(
                "UPDATE Asset_Dict SET Is_Active = @active WHERE Dict_ID = @id",
                new SqlParameter("@active", active),
                new SqlParameter("@id", dictId));
            return rows > 0;
        }

        /// <summary>
        /// 新增字典项；重复值返回 false
        /// </summary>
        public async Task<bool> AddItemAsync(string dictType, string value)
        {
            try
            {
                int rows = await SqlHelper.ExecuteNonQueryAsync(
                    "INSERT INTO Asset_Dict (Dict_Type, Dict_Value, Sort_Order) VALUES (@type, @value, 0)",
                    new SqlParameter("@type", dictType),
                    new SqlParameter("@value", value));
                return rows > 0;
            }
            catch (SqlException)
            {
                return false; // 唯一约束冲突 = 已存在
            }
        }

        public async Task<bool> DeleteItemAsync(int dictId)
        {
            int rows = await SqlHelper.ExecuteNonQueryAsync(
                "DELETE FROM Asset_Dict WHERE Dict_ID = @id",
                new SqlParameter("@id", dictId));
            return rows > 0;
        }

        /// <summary>
        /// 统计某字典值在 Assets_Master 中的使用数量（重命名确认提示用）
        /// </summary>
        public async Task<int> GetUsageCountAsync(string dictType, string value)
        {
            string column = DictColumn(dictType); // 列名来自内部映射，非用户输入
            DataTable dt = await SqlHelper.ExecuteTableAsync(
                $"SELECT COUNT(*) AS Cnt FROM Assets_Master WHERE {column} = @v",
                new SqlParameter("@v", value));
            return dt.Rows.Count > 0 ? Convert.ToInt32(dt.Rows[0]["Cnt"]) : 0;
        }

        /// <summary>
        /// 重命名字典值并同步更新 Assets_Master 中对应旧值（同一事务，任一失败整体回滚）
        /// </summary>
        public async Task<bool> RenameItemAsync(int dictId, string newValue, string oldValue, string dictType)
        {
            string column = DictColumn(dictType); // 列名来自内部映射，非用户输入
            try
            {
                await SqlHelper.ExecuteInTransactionAsync(
                    ("UPDATE Asset_Dict SET Dict_Value = @new WHERE Dict_ID = @id",
                     new[] { new SqlParameter("@new", newValue), new SqlParameter("@id", dictId) }),
                    ($"UPDATE Assets_Master SET {column} = @new WHERE {column} = @old",
                     new[] { new SqlParameter("@new", newValue), new SqlParameter("@old", oldValue) }));
                return true;
            }
            catch (SqlException)
            {
                return false; // 唯一约束冲突 = 新值已存在于字典
            }
        }

        /// <summary>
        /// 字典类型 → Assets_Master 列名映射
        /// </summary>
        private static string DictColumn(string dictType) => dictType switch
        {
            TypeDeviceType => "Device_Type",
            TypeStatus => "STATUS",
            TypeSite => "Site",
            TypeDepartment => "Department",
            TypeBrand => "Brand",
            _ => "Device_Type"
        };
    }
}
```

## File: ITAssetManager/Repositories (数据访问层)/InventoryRepository.cs
```csharp
using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Threading.Tasks;

namespace ITAssetManager
{
    public class InventoryRepository
    {
        public async Task<DataTable> GetTasksAsync()
        {
            string sql = "SELECT Task_ID, Task_Name, STATUS FROM Inventory_Tasks ORDER BY Task_ID DESC";
            return await SqlHelper.ExecuteTableAsync(sql);
        }

        public async Task<int> CreateTaskAsync(string taskName, string operatorName)
        {
            // 建任务 + 明细快照在同一个事务内完成：第二步失败时整体回滚，不会留下“无明细的空任务”
            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                // 1) 建任务并取回自增主键
                string insertTaskSql = "INSERT INTO Inventory_Tasks (Task_Name, Created_By) VALUES (@name, @user); SELECT SCOPE_IDENTITY();";
                SqlParameter[] taskParams = new SqlParameter[]
                {
                    new SqlParameter("@name", taskName),
                    new SqlParameter("@user", operatorName)
                };

                int newTaskId;
                using (SqlCommand cmd = new SqlCommand(insertTaskSql, conn, tx))
                {
                    cmd.Parameters.AddRange(taskParams);
                    newTaskId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                // 2) 按台账快照生成待盘点明细
                string insertDetailsSql = @"
                    INSERT INTO Inventory_Details (Task_ID, SW_No, Scan_Status)
                    SELECT @taskId, SW_No, '待盘点' 
                    FROM Assets_Master 
                    WHERE STATUS != '报废' AND STATUS != 'Retired'
                      AND (IsDeleted IS NULL OR IsDeleted = 0)";

                using (SqlCommand cmd = new SqlCommand(insertDetailsSql, conn, tx))
                {
                    cmd.Parameters.Add(new SqlParameter("@taskId", newTaskId));
                    await cmd.ExecuteNonQueryAsync();
                }

                return newTaskId;
            });
        }

        public async Task<DataTable> GetInventoryDetailsAsync(int taskId)
        {
            string sql = @"
                SELECT 
                    d.Detail_ID AS '明细ID',
                    d.SW_No AS '资产编号',
                    ISNULL(a.Owner_Chinese_Name, '未知/未登记') AS '姓名',
                    ISNULL(a.Department, '未知部门') AS '使用部门',
                    ISNULL(a.Device_Type, '未知类型') AS '设备类型',
                    ISNULL(a.Model, '未知型号') AS '型号',
                    d.Scan_Status AS '盘点状态',
                    d.Scan_Time AS '盘点时间',
                    d.Operator AS '盘点人'
                FROM Inventory_Details d
                LEFT JOIN Assets_Master a ON d.SW_No = a.SW_No
                WHERE d.Task_ID = @taskId
                ORDER BY CASE WHEN d.Scan_Status = '已盘点' THEN 0 WHEN d.Scan_Status = '疑丢失' THEN 1 ELSE 2 END, d.Scan_Time DESC";

            return await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@taskId", taskId));
        }

        public async Task<bool> IsAssetInTaskAsync(int taskId, string swNo)
        {
            string checkSql = "SELECT COUNT(*) FROM Inventory_Details WHERE Task_ID = @taskId AND SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo)
            };

            DataTable dt = await SqlHelper.ExecuteTableAsync(checkSql, parameters);
            return Convert.ToInt32(dt.Rows[0][0]) > 0;
        }

        public async Task<bool> AddProfitAssetAsync(int taskId, string swNo, string operatorName)
        {
            string sql = "INSERT INTO Inventory_Details (Task_ID, SW_No, Scan_Status, Scan_Time, Operator) VALUES (@taskId, @swNo, '已盘点', GETDATE(), @operator)";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@operator", operatorName)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        public async Task<bool> MarkInventoriedAsync(int taskId, string swNo, string operatorName)
        {
            string sql = @"
                UPDATE Inventory_Details 
                SET Scan_Status = '已盘点', Scan_Time = GETDATE(), Operator = @operator 
                WHERE Task_ID = @taskId AND SW_No = @swNo";

            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@operator", operatorName)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        public async Task<bool> ResetToPendingAsync(int taskId, string swNo)
        {
            string sql = "UPDATE Inventory_Details SET Scan_Status = '待盘点', Scan_Time = NULL, Operator = NULL WHERE Task_ID = @taskId AND SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        public async Task<bool> RemoveDetailAsync(int taskId, string swNo)
        {
            string sql = "DELETE FROM Inventory_Details WHERE Task_ID = @taskId AND SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        public async Task<bool> DeleteTaskBatchAsync(int taskId)
        {
            SqlParameter[] detailsP = { new SqlParameter("@taskId", taskId) };
            SqlParameter[] taskP = { new SqlParameter("@taskId", taskId) };
            int rows = await SqlHelper.ExecuteInTransactionAsync(
                ("DELETE FROM Inventory_Details WHERE Task_ID = @taskId", detailsP),
                ("DELETE FROM Inventory_Tasks WHERE Task_ID = @taskId", taskP));
            return rows > 0;
        }

        public async Task<bool> CorrectOwnerAndDeptAsync(string swNo, string newOwner, string newDept, string operatorName)
        {
            string updateSql = "UPDATE Assets_Master SET Owner_Chinese_Name = @owner, Department = @dept WHERE SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@owner", newOwner),
                new SqlParameter("@dept", newDept),
                new SqlParameter("@swNo", swNo)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(updateSql, parameters);
            if (rows > 0)
            {
                await SqlHelper.WriteLogAsync(swNo, "盘点修正", $"盘点修正责任人为:[{newOwner}]，部门:[{newDept}]", operatorName);
                return true;
            }
            return false;
        }

        public async Task<bool> MarkMissingAsync(int taskId, string swNo, string operatorName)
        {
            string sql = "UPDATE Inventory_Details SET Scan_Status = '疑丢失', Scan_Time = GETDATE(), Operator = @operator WHERE Task_ID = @taskId AND SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@operator", operatorName),
                new SqlParameter("@taskId", taskId),
                new SqlParameter("@swNo", swNo)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        public async Task<bool> FinishTaskAsync(int taskId)
        {
            string sql = "UPDATE Inventory_Tasks SET STATUS = '已完成' WHERE Task_ID = @taskId";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@taskId", taskId));
            return rows > 0;
        }
    }
}
```

## File: ITAssetManager/Repositories (数据访问层)/KnowledgeBaseRepository.cs
```csharp
using Microsoft.Data.SqlClient;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;

namespace ITAssetManager
{
    public class KnowledgeBaseRepository
    {
        public async Task<DataTable> GetKnowledgeAsync(string keyword)
        {
            string sql = @"
                SELECT 
                    Ticket_ID AS '工单号', 
                    Repair_Date AS '维修日期', 
                    Issue_Category AS '分类', 
                    SW_No AS '关联资产', 
                    Requester AS '报修人', 
                    Symptom AS '故障现象', 
                    Solution AS '解决方案', 
                    Keywords AS '关键字标签',
                    CASE WHEN Is_Resolved = 1 THEN '已解决' ELSE '待跟进' END AS '状态',
                    Handler AS '处理人'
                FROM IT_Troubleshooting_Logs
                WHERE 1=1";

            List<SqlParameter> paramList = new List<SqlParameter>();

            if (!string.IsNullOrEmpty(keyword))
            {
                sql += " AND (Symptom LIKE @key OR Solution LIKE @key OR Keywords LIKE @key OR Issue_Category LIKE @key)";
                paramList.Add(new SqlParameter("@key", "%" + keyword + "%"));
            }

            sql += " ORDER BY Ticket_ID DESC";

            return await SqlHelper.ExecuteTableAsync(sql, paramList.ToArray());
        }

        public async Task<bool> DeleteKnowledgeAsync(string ticketId)
        {
            string deleteSql = "DELETE FROM IT_Troubleshooting_Logs WHERE Ticket_ID = @id";
            int rows = await SqlHelper.ExecuteNonQueryAsync(deleteSql, new SqlParameter("@id", ticketId));
            return rows > 0;
        }
    }
}
```

## File: ITAssetManager/Repositories (数据访问层)/SoftwareRepository.cs
```csharp
using Microsoft.Data.SqlClient;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 资产软件清单数据访问层（Assets_Software 表）
    /// </summary>
    public class SoftwareRepository
    {
        /// <summary>
        /// 查询某资产的已入库软件清单
        /// </summary>
        public async Task<List<SoftwareInfo>> GetSoftwareBySwNoAsync(string swNo)
        {
            System.Data.DataTable dt = await SqlHelper.ExecuteTableAsync(
                @"SELECT Display_Name, Display_Version, Publisher
                  FROM Assets_Software
                  WHERE SW_No = @swNo
                  ORDER BY Display_Name",
                new SqlParameter("@swNo", swNo));

            List<SoftwareInfo> list = new List<SoftwareInfo>();
            if (dt == null) return list;

            foreach (System.Data.DataRow row in dt.Rows)
            {
                list.Add(new SoftwareInfo
                {
                    DisplayName = row["Display_Name"]?.ToString() ?? string.Empty,
                    DisplayVersion = row["Display_Version"]?.ToString() ?? string.Empty,
                    Publisher = row["Publisher"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }
    }
}
```

## File: ITAssetManager/Repositories (数据访问层)/UserRepository.cs
```csharp
using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace ITAssetManager
{
    public class UserRepository
    {
        public async Task<List<User>> GetUsersAsync()
        {
            // 不取 Password 列，避免明文/哈希泄露到 UI 层
            string sql = "SELECT User_ID, Username, Real_Name, Role FROM Users ORDER BY User_ID DESC";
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
                    Role = row["Role"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }

        public async Task<bool> AddUserAsync(User user)
        {
            return await AddUserAsync(user.Username, user.Password, user.RealName, user.Role);
        }

        public async Task<bool> AddUserAsync(string username, string password, string realName, string role)
        {
            string insertSql = "INSERT INTO Users (Username, Password, Real_Name, Role) VALUES (@user, @pwd, @realName, @role)";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@user", username),
                new SqlParameter("@pwd", CryptoHelper.HashPassword(password)),
                new SqlParameter("@realName", realName),
                new SqlParameter("@role", role)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(insertSql, parameters);
            return rows > 0;
        }

        /// <summary>
        /// 重置密码为随机临时密码（已哈希存储），返回临时明文供界面告知用户；失败返回 null。
        /// </summary>
        public async Task<string?> ResetPasswordAsync(string username)
        {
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
            string sql = "SELECT User_ID, Username, Password, Real_Name, Role FROM Users WHERE Username = @user";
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
                Role = row["Role"]?.ToString() ?? "User"
            };
        }

        /// <summary>
        /// 检查登录账号是否存在
        /// </summary>
        public async Task<bool> IsUsernameExistsAsync(string username)
        {
            string checkSql = "SELECT COUNT(*) FROM Users WHERE Username = @user";
            DataTable dt = await SqlHelper.ExecuteTableAsync(checkSql, new SqlParameter("@user", username));
            return Convert.ToInt32(dt.Rows[0][0]) > 0;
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
```

## File: ITAssetManager/Repositories (数据访问层)/WorkOrderRepository.cs
```csharp
using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Threading.Tasks;

namespace ITAssetManager
{
    public class WorkOrderRepository
    {
        /// <summary>
        /// 登记维修工单（事务）：工单入库 + 资产日志写入在同一个事务内完成。
        /// 工单联动：登记【未解决】工单且资产处于 在用/闲置/备用/借出 时，自动置为「维修中」并写入日志；
        /// 报废/维修中资产不重复改动。任一步失败整体回滚，不会出现"工单已建但状态/日志缺失"。
        /// </summary>
        public async Task<bool> AddWorkOrderAsync(
            string swNo, string requester, string category,
            string symptom, bool isResolved, string solution,
            string keywords, string handler)
        {
            string insertSql = @"
                INSERT INTO IT_Troubleshooting_Logs 
                (SW_No, Repair_Date, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords, Handler)
                VALUES 
                (@swNo, GETDATE(), @requester, @category, @symptom, @isResolved, @solution, @keywords, @handler)";

            SqlParameter[] insertParams = new SqlParameter[]
            {
                new SqlParameter("@swNo", string.IsNullOrEmpty(swNo) ? (object)DBNull.Value : swNo),
                new SqlParameter("@requester", requester),
                new SqlParameter("@category", category),
                new SqlParameter("@symptom", symptom),
                new SqlParameter("@isResolved", isResolved ? 1 : 0),
                new SqlParameter("@solution", solution),
                new SqlParameter("@keywords", keywords),
                new SqlParameter("@handler", handler)
            };

            string updateStatusSql = @"
                UPDATE Assets_Master 
                SET STATUS = @inRepair, UpdatedAt = GETDATE()
                WHERE SW_No = @swNo 
                  AND (IsDeleted IS NULL OR IsDeleted = 0)
                  AND STATUS IN (@inUse, @inStock, @spare, @borrowed)";

            SqlParameter[] updateStatusParams = new SqlParameter[]
            {
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@inRepair", AssetStatus.InRepair),
                new SqlParameter("@inUse", AssetStatus.InUse),
                new SqlParameter("@inStock", AssetStatus.InStock),
                new SqlParameter("@spare", AssetStatus.Spare),
                new SqlParameter("@borrowed", AssetStatus.Borrowed)
            };

            try
            {
                int total = await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
                {
                    int count = 0;

                    using (SqlCommand cmd = new SqlCommand(insertSql, conn, tx))
                    {
                        cmd.Parameters.AddRange(insertParams);
                        count += await cmd.ExecuteNonQueryAsync();
                    }

                    // 工单联动：未解决工单 → 在用/闲置/备用/借出 资产自动置「维修中」（报废/维修中不重复改动）
                    int statusChanged = 0;
                    if (!isResolved && !string.IsNullOrEmpty(swNo))
                    {
                        using (SqlCommand cmd = new SqlCommand(updateStatusSql, conn, tx))
                        {
                            cmd.Parameters.AddRange(updateStatusParams);
                            statusChanged = await cmd.ExecuteNonQueryAsync();
                        }
                    }

                    // 资产日志与工单同事务（状态自动变更时在日志中注明）
                    if (!string.IsNullOrEmpty(swNo))
                    {
                        string logText = $"报修人:[{requester}]，现象:[{symptom}]，解决状态:[{(isResolved ? "已解决" : "待跟进")}]"
                            + (statusChanged > 0 ? "，资产状态已自动置为维修中" : "");
                        var (logSql, logParams) = SqlHelper.BuildLogCommand(swNo, "设备维修", logText, handler);
                        using (SqlCommand logCmd = new SqlCommand(logSql, conn, tx))
                        {
                            if (logParams != null && logParams.Length > 0)
                            {
                                logCmd.Parameters.AddRange(logParams);
                            }
                            count += await logCmd.ExecuteNonQueryAsync();
                        }
                    }

                    return count;
                }, IsolationLevel.ReadCommitted);

                return total > 0;
            }
            catch (Exception ex)
            {
                // 事务整体回滚，工单不落库；日志仅输出到控制台，不向上抛原始 SQL 给用户
                Console.WriteLine("维修工单登记失败（事务已回滚）：" + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 某资产的维修工单历史（按时间倒序，列名带中文别名，供详情页 DataGrid 直接绑定）。
        /// </summary>
        public async Task<DataTable> GetWorkOrdersAsync(string swNo, int limit = 50)
        {
            string sql = @"
                SELECT TOP (@limit)
                    Repair_Date AS '报修时间',
                    Requester AS '报修人',
                    Issue_Category AS '问题分类',
                    Symptom AS '故障现象',
                    CASE WHEN Is_Resolved = 1 THEN N'已解决' ELSE N'待跟进' END AS '解决状态',
                    Solution AS '解决方案',
                    Handler AS '处理人'
                FROM IT_Troubleshooting_Logs
                WHERE SW_No = @swNo
                ORDER BY Repair_Date DESC";

            return await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@limit", limit));
        }
    }
}
```

## File: ITAssetManager/Utils (工具层)/ComboHelper.cs
```csharp
using System;
using System.Data;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ITAssetManager
{
    /// <summary>
    /// 下拉框统一数据源辅助：所有下拉框都从数据库动态加载（与主界面筛选口径一致），失败时兜底常用选项
    /// </summary>
    public static class ComboHelper
    {
        /// <summary>
        /// 将指定列的去重值加载进下拉框。已包含的项不重复添加，失败时使用 fallback。
        /// </summary>
        public static async Task LoadOptionsAsync(ComboBox combo, string column, string[] fallback)
        {
            try
            {
                DataTable dt = await Task.Run(() => new AssetRepository().GetDistinctOptions(column));
                if (dt != null && dt.Rows.Count > 0)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        string? val = row["OptionValue"]?.ToString();
                        if (string.IsNullOrWhiteSpace(val)) continue;
                        if (!combo.Items.Contains(val))
                        {
                            combo.Items.Add(val);
                        }
                    }
                    return;
                }
            }
            catch
            {
                // 忽略数据库异常，走兜底选项
            }

            foreach (string item in fallback)
            {
                if (!combo.Items.Contains(item))
                {
                    combo.Items.Add(item);
                }
            }
        }
    }
}
```

## File: ITAssetManager/Utils (工具层)/DialogHelper.cs
```csharp
using System;
using System.IO;
using System.Windows.Forms;

namespace ITAssetManager
{
    /// <summary>
    /// 文件对话框（打开/保存）辅助：记住用户最后一次使用的目录，
    /// 避免每次打开都跳回程序所在盘（D 盘）。
    /// </summary>
    public static class DialogHelper
    {
        private static readonly string SettingsDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ITAssetManager");

        private static readonly string LastDirPath = Path.Combine(SettingsDir, "lastdir.txt");

        /// <summary>
        /// 读取上次使用的目录；不存在时返回桌面，避免对话框跳回程序所在盘。
        /// </summary>
        public static string GetLastDirectory()
        {
            try
            {
                if (File.Exists(LastDirPath))
                {
                    string dir = File.ReadAllText(LastDirPath).Trim();
                    if (Directory.Exists(dir)) return dir;
                }
            }
            catch
            {
                // 读取失败时走兜底路径
            }

            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }

        /// <summary>
        /// 打开文件对话框前调用：把初始目录设为上次使用的目录。
        /// </summary>
        public static void PrepareOpen(FileDialog dialog)
        {
            dialog.InitialDirectory = GetLastDirectory();
        }

        /// <summary>
        /// 保存文件对话框前调用：把初始目录设为上次使用的目录。
        /// </summary>
        public static void PrepareSave(FileDialog dialog)
        {
            dialog.InitialDirectory = GetLastDirectory();
        }

        /// <summary>
        /// 对话框返回 OK 后调用：记住用户本次选择的目录，供下次打开。
        /// </summary>
        public static void Remember(FileDialog dialog)
        {
            try
            {
                if (string.IsNullOrEmpty(dialog.FileName)) return;

                string? dir = Path.GetDirectoryName(dialog.FileName);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

                if (!Directory.Exists(SettingsDir))
                {
                    Directory.CreateDirectory(SettingsDir);
                }

                File.WriteAllText(LastDirPath, dir);
            }
            catch
            {
                // 记住目录失败不应影响主流程
            }
        }
    }
}
```

## File: ITAssetManager.Wpf/Utils/UiHelper.cs
```csharp
using System.Windows;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// 窗口辅助：让功能弹窗始终以主窗口为 Owner，从而按 WindowStartupLocation=CenterOwner 居中于主界面。
    /// </summary>
    public static class UiHelper
    {
        public static bool? ShowDialogCentered(this Window window)
        {
            if (window.Owner is null
                && Application.Current.MainWindow is { } main
                && !ReferenceEquals(window, main))
            {
                window.Owner = main;
            }
            return window.ShowDialog();
        }
    }
}
```

## File: ITAssetManager.Wpf/ViewModels/AssetEditViewModel.cs
```csharp
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Windows;
using ITAssetManager;

namespace ITAssetManager.Wpf.ViewModels
{
    /// <summary>
    /// 新增/编辑设备 的 ViewModel（MVVM 改造示范）。
    /// - 所有表单字段：ObservableProperty（双向绑定，输入即更新）
    /// - 保存/取消：RelayCommand（命令，不再用 Click 事件）
    /// - 下拉选项：ItemsSource + SelectedItem 绑定
    /// - 网络设备字段显隐：由 DeviceType 派生的 IsNetworkDevice（NotifyPropertyChangedFor 联动）
    /// - 与仓储交互：完全在 ViewModel 中完成，View 只做显示
    /// </summary>
    public partial class AssetEditViewModel : ObservableObject
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly DictRepository _dictRepository = new();

        private readonly string? _editSwNo;

        /// <summary>保存成功后请求窗口关闭（View 订阅此事件）</summary>
        public event Action? RequestClose;

        public AssetEditViewModel(string? editSwNo = null)
        {
            _editSwNo = editSwNo;
            SwNo = editSwNo ?? "";
            ModeTitle = editSwNo == null ? "添加设备" : $"编辑设备 - [{editSwNo}]";
            SaveButtonText = editSwNo == null ? "确认保存" : "确认修改";
            IsReadOnly = editSwNo != null;
        }

        // ==================== 表单字段（双向绑定） ====================

        [ObservableProperty]
        private string modeTitle;

        [ObservableProperty]
        private string saveButtonText;

        [ObservableProperty]
        private bool isReadOnly;

        [ObservableProperty]
        private string swNo = "";

        [ObservableProperty]
        private string site = "";

        [ObservableProperty]
        private string department = "";

        [ObservableProperty]
        private string brand = "";

        [ObservableProperty]
        private string model = "";

        [ObservableProperty]
        private string ownerName = "";

        [ObservableProperty]
        private string status = "";

        [ObservableProperty]
        private string hostSN = "";

        [ObservableProperty]
        private string hostName = "";

        [ObservableProperty]
        private string processor = "";

        [ObservableProperty]
        private string ram = "";

        [ObservableProperty]
        private string hardDisk = "";

        [ObservableProperty]
        private string os = "";

        [ObservableProperty]
        private string antivirus = "";

        [ObservableProperty]
        private DateTime? buyDate = DateTime.Today;

        [ObservableProperty]
        private string assetName = "";

        [ObservableProperty]
        private string ipAddress = "";

        [ObservableProperty]
        private string floor = "";

        /// <summary>设备类型是否为网络设备 → 控制"名称/IP/楼层"分组显隐（DeviceType 变化时联动通知）</summary>
        [NotifyPropertyChangedFor(nameof(IsNetworkDevice))]
        [ObservableProperty]
        private string deviceType = "";

        public bool IsNetworkDevice
            => AssetDeviceTypes.NetworkTypes.Contains(DeviceType);

        // ==================== 下拉选项（ItemsSource） ====================

        [ObservableProperty]
        private ObservableCollection<string> deviceTypeOptions = new();

        [ObservableProperty]
        private ObservableCollection<string> statusOptions = new();

        [ObservableProperty]
        private ObservableCollection<string> siteOptions = new();

        [ObservableProperty]
        private ObservableCollection<string> departmentOptions = new();

        [ObservableProperty]
        private ObservableCollection<string> brandOptions = new();

        [ObservableProperty]
        private ObservableCollection<string> antivirusOptions = new();

        // ==================== 加载数据 ====================

        /// <summary>窗口 Loaded 时调用：先加载下拉选项，编辑模式再回填资产数据</summary>
        public async Task InitializeAsync()
        {
            await LoadOptionsAsync();

            if (!string.IsNullOrEmpty(_editSwNo))
            {
                await LoadAssetAsync(_editSwNo);
            }
        }

        private async Task LoadOptionsAsync()
        {
            try
            {
                DeviceTypeOptions = ToCollection(await MergeDictAndDistinctAsync(
                    DictRepository.TypeDeviceType, "Device_Type"));
                // 状态/厂区与主界面筛选同口径：字典 + 台账历史值合并（否则历史非字典值编辑时下拉空白），
                // 字典为空时仍回退内置规范值兜底
                StatusOptions = ToCollection(await MergeDictAndDistinctAsync(
                    DictRepository.TypeStatus, "STATUS",
                    new[] { AssetStatus.InUse, AssetStatus.InStock, AssetStatus.Spare,
                            AssetStatus.InRepair, AssetStatus.Borrowed, AssetStatus.Retired }));
                SiteOptions = ToCollection(await MergeDictAndDistinctAsync(
                    DictRepository.TypeSite, "Site", new[] { "BGX", "TRP", "BPS" }));
                DepartmentOptions = ToCollection(await MergeDictAndDistinctAsync(
                    DictRepository.TypeDepartment, "Department"));
                BrandOptions = ToCollection(await MergeDictAndDistinctAsync(
                    DictRepository.TypeBrand, "Brand"));
                AntivirusOptions = ToCollection(new[] { "ESET", "CheckPoint" });  // 与 WinForms 版硬编码项一致
            }
            catch (Exception ex)
            {
                Console.WriteLine("下拉值加载失败：" + ex.Message);
            }
        }

        private async Task LoadAssetAsync(string swNo)
        {
            Asset? asset = await _assetRepository.GetAssetBySwNoAsync(swNo);
            if (asset == null) return;

            SwNo = asset.SwNo ?? "";
            Site = asset.Site ?? "";
            Department = asset.Department ?? "";
            DeviceType = asset.DeviceType ?? "";
            Brand = asset.Brand ?? "";
            Model = asset.Model ?? "";
            OwnerName = asset.OwnerName ?? "";
            Status = asset.Status ?? "";
            HostSN = asset.HostSN ?? "";
            HostName = asset.HostName ?? "";
            Processor = asset.Processor ?? "";
            Ram = asset.RAM ?? "";
            HardDisk = asset.HardDisk ?? "";
            Os = asset.OS ?? "";
            Antivirus = asset.Antivirus ?? "";
            AssetName = asset.AssetName ?? "";
            IpAddress = asset.IPAddress ?? "";
            Floor = asset.Floor ?? "";

            // 台账购买日期为空时保持 null（绝不能回退到初始的“今天”，否则编辑一次就把空日期写成今天）
            BuyDate = DateTime.TryParse(asset.BuyDate, out DateTime buy) ? buy : (DateTime?)null;
        }

        private static ObservableCollection<string> ToCollection(IEnumerable<string> items)
            => new(items);

        private static async Task<string[]> MergeDictAndDistinctAsync(string dictType, string column, string[]? fallback = null)
        {
            List<string> items = new();
            foreach (string v in await new DictRepository().GetItemsAsync(dictType))
            {
                if (!items.Contains(v)) items.Add(v);
            }
            // 字典为空时回退内置规范值，保证下拉不至于空白
            if (items.Count == 0 && fallback != null) items.AddRange(fallback);
            try
            {
                System.Data.DataTable dt = await new AssetRepository().GetDistinctOptionsAsync(column);
                foreach (System.Data.DataRow row in dt.Rows)
                {
                    string? v = row["OptionValue"]?.ToString();
                    if (!string.IsNullOrEmpty(v) && !items.Contains(v)) items.Add(v);
                }
            }
            catch
            {
                // 历史值合并失败不影响字典值
            }
            return items.ToArray();
        }

        // ==================== 命令 ====================

        [RelayCommand]
        private void Cancel()
        {
            RequestClose?.Invoke();
        }

        [RelayCommand]
        private async Task SaveAsync()
        {
            // 保存兜底拦截：新增/编辑为管理员功能（入口层已控制，此处防绕过）
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("新增/编辑资产为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string swNo = SwNo.Trim();
            if (string.IsNullOrEmpty(swNo))
            {
                MessageBox.Show("请输入资产编号！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (string.IsNullOrEmpty(OwnerName.Trim()))
            {
                MessageBox.Show("请输入姓名！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 状态机约束：报废为终态，禁止从报废改回其他状态（逆向流转需业务确认，不在此放开）
            if (_editSwNo != null)
            {
                Asset? current = await _assetRepository.GetAssetBySwNoAsync(_editSwNo);
                if (current != null && current.Status == AssetStatus.Retired && Status != AssetStatus.Retired)
                {
                    MessageBox.Show("该设备已【报废】，不能改为其他状态。", "状态机限制",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            // 业务不变量：在用设备必须登记使用部门（使用人已有全局必填校验）
            if (Status == AssetStatus.InUse && string.IsNullOrEmpty(Department.Trim()))
            {
                MessageBox.Show("【在用】状态的设备必须填写使用部门！", "校验失败",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Asset newAsset = new Asset
            {
                SwNo = swNo,
                Site = (Site ?? "").Trim(),
                Department = (Department ?? "").Trim(),
                DeviceType = (DeviceType ?? "").Trim(),
                Brand = (Brand ?? "").Trim(),
                Model = (Model ?? "").Trim(),
                OwnerName = (OwnerName ?? "").Trim(),
                HostSN = (HostSN ?? "").Trim(),
                HostName = (HostName ?? "").Trim(),
                Processor = (Processor ?? "").Trim(),
                RAM = (Ram ?? "").Trim(),
                HardDisk = (HardDisk ?? "").Trim(),
                OS = (Os ?? "").Trim(),
                Antivirus = (Antivirus ?? "").Trim(),
                Status = (Status ?? "").Trim(),
                BuyDate = BuyDate?.ToString("yyyy-MM-dd") ?? "",
                AssetName = (AssetName ?? "").Trim(),
                IPAddress = (IpAddress ?? "").Trim(),
                Floor = (Floor ?? "").Trim()
            };

            try
            {
                bool success;
                if (_editSwNo == null)
                {
                    success = await _assetRepository.AddAssetAsync(newAsset, CurrentUser.RealName ?? "IT管理员");
                    if (success)
                    {
                        MessageBox.Show("设备信息完整录入成功！", "入库成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                else
                {
                    Asset? oldAsset = await _assetRepository.GetAssetBySwNoAsync(_editSwNo);
                    if (oldAsset == null)
                    {
                        MessageBox.Show("错误：未找到该设备记录！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    List<string> changeList = new();
                    // diff 覆盖全部可编辑字段（与表单字段一一对应），避免“改了硬件但履历写未修改”
                    AddChange(changeList, "厂区", oldAsset.Site, newAsset.Site);
                    AddChange(changeList, "部门", oldAsset.Department, newAsset.Department);
                    AddChange(changeList, "设备类型", oldAsset.DeviceType, newAsset.DeviceType);
                    AddChange(changeList, "姓名", oldAsset.OwnerName, newAsset.OwnerName);
                    AddChange(changeList, "状态", oldAsset.Status, newAsset.Status);
                    AddChange(changeList, "序列号", oldAsset.HostSN, newAsset.HostSN);
                    AddChange(changeList, "主机名", oldAsset.HostName, newAsset.HostName);
                    AddChange(changeList, "品牌", oldAsset.Brand, newAsset.Brand);
                    AddChange(changeList, "型号", oldAsset.Model, newAsset.Model);
                    AddChange(changeList, "处理器", oldAsset.Processor, newAsset.Processor);
                    AddChange(changeList, "内存", oldAsset.RAM, newAsset.RAM);
                    AddChange(changeList, "硬盘", oldAsset.HardDisk, newAsset.HardDisk);
                    AddChange(changeList, "操作系统", oldAsset.OS, newAsset.OS);
                    AddChange(changeList, "防毒软件", oldAsset.Antivirus, newAsset.Antivirus);
                    AddChange(changeList, "购买日期", oldAsset.BuyDate, newAsset.BuyDate);
                    AddChange(changeList, "名称", oldAsset.AssetName, newAsset.AssetName);
                    AddChange(changeList, "IP地址", oldAsset.IPAddress, newAsset.IPAddress);
                    AddChange(changeList, "楼层", oldAsset.Floor, newAsset.Floor);

                    string logDetails = changeList.Count > 0
                        ? $"{oldAsset.DeviceTag} 修改项：" + string.Join("; ", changeList)
                        : $"{oldAsset.DeviceTag} 未修改任何内容";

                    newAsset.SwNo = _editSwNo;
                    success = await _assetRepository.UpdateAssetAsync(newAsset, logDetails, CurrentUser.RealName ?? "IT管理员");
                    if (success)
                    {
                        MessageBox.Show("所有设备信息修改成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        // 0 行 = 资产已被删除，或命中状态机守卫（报废不能改状态）
                        MessageBox.Show("保存失败：该设备可能已被删除，或已【报废】不能修改状态，本次修改未生效。", "提示",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }

                if (success)
                {
                    RequestClose?.Invoke();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存失败，具体原因：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static void AddChange(List<string> list, string field, string oldValue, string newValue)
        {
            // 统一规整为「非空字符串 + 去首尾空格」再比对，杜绝 null vs "" 或仅首尾空格差异
            // 产生的虚假变更履历（如 DB 存 NULL、表单提交空串时误记一条“修改”）。
            oldValue = (oldValue ?? "").Trim();
            newValue = (newValue ?? "").Trim();
            if (oldValue != newValue)
            {
                list.Add($"{field}:[{oldValue}]->[{newValue}]");
            }
        }
    }
}
```

## File: ITAssetManager.Wpf/ViewModels/MainViewModel.cs
```csharp
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf.ViewModels
{
    /// <summary>
    /// 主界面 ViewModel（MVVM 化）：
    /// - KPI 卡片：绑定 + INotifyPropertyChanged 自动刷新
    /// - 多维筛选/模糊搜索：SelectedItem / Text 双向绑定，变化即重载
    /// - 资产表格：ObservableCollection&lt;Asset&gt; + SelectedItem
    /// - 右键菜单/侧边导航/工具栏：全部 RelayCommand
    /// - 权限：IsAdmin 驱动管理功能的显隐
    /// </summary>
    public partial class MainViewModel : ObservableObject
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly DictRepository _dictRepository = new();

        /// <summary>加载版本号：防止快速切换筛选时旧查询结果覆盖新结果</summary>
        private int _loadVersion;

        /// <summary>筛选项初始化期间抑制重复加载</summary>
        private bool _suppressFilterLoad;

        // ==================== KPI ====================

        [ObservableProperty]
        private string total = "-";

        [ObservableProperty]
        private string inUseCount = "-";

        [ObservableProperty]
        private string inStockCount = "-";

        [ObservableProperty]
        private string spareCount = "-";

        [ObservableProperty]
        private string retiredCount = "-";

        [ObservableProperty]
        private string suspiciousCount = "-";

        // ==================== 筛选 ====================

        [ObservableProperty]
        private string[] siteOptions = System.Array.Empty<string>();

        [ObservableProperty]
        private string[] deptOptions = System.Array.Empty<string>();

        [ObservableProperty]
        private string[] typeOptions = System.Array.Empty<string>();

        [ObservableProperty]
        private string[] statusOptions = System.Array.Empty<string>();

        [ObservableProperty]
        private string selectedSite = "全部厂区";

        [ObservableProperty]
        private string selectedDept = "全部部门";

        [ObservableProperty]
        private string selectedType = "全部类型";

        [ObservableProperty]
        private string selectedStatus = "全部状态";

        [ObservableProperty]
        private string searchText = "";

        [ObservableProperty]
        private bool onlySuspicious;

        /// <summary>是否包含已报废设备（默认不勾选，与 WinForms 版一致：默认隐藏报废资产）</summary>
        [ObservableProperty]
        private bool showRetired;

        // ==================== 表格 ====================

        public ObservableCollection<Asset> Assets { get; } = new();

        /// <summary>
        /// 表格当前选中行；变化时刷新所有“需选中设备”入口的可用状态（工具栏/侧边栏/右键菜单置灰或点亮），
        /// 并驱动筛选栏 ↔ 选中项上下文命令栏的切换（HasSelection）。
        /// </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSelection))]
        [NotifyPropertyChangedFor(nameof(ShowSelectionBar))]
        [NotifyPropertyChangedFor(nameof(ShowBatchBar))]
        [NotifyCanExecuteChangedFor(nameof(NavigateCommand))]
        [NotifyCanExecuteChangedFor(nameof(EditAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(CopyAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(ShowLogHistoryCommand))]
        [NotifyCanExecuteChangedFor(nameof(TransferAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(ShowQrCodeCommand))]
        [NotifyCanExecuteChangedFor(nameof(RetireAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(ReportWorkOrderCommand))]
        [NotifyCanExecuteChangedFor(nameof(OpenRelationCommand))]
        private Asset? selectedAsset;

        /// <summary>是否已选中资产：true 时筛选栏下方出现选中项操作栏</summary>
        public bool HasSelection => SelectedAsset != null;

        // ==================== 台账分页 ====================

        /// <summary>台账每页条数（服务端 OFFSET/FETCH，避免全表物化进内存）</summary>
        private const int AssetPageSize = 200;

        /// <summary>当前页码（0 起）</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPrevPage))]
        [NotifyPropertyChangedFor(nameof(HasNextPage))]
        [NotifyPropertyChangedFor(nameof(PageInfo))]
        [NotifyCanExecuteChangedFor(nameof(PrevPageCommand))]
        [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
        private int currentPage;

        /// <summary>当前筛选下的资产总条数（来自 COUNT 查询，供分页与状态栏）</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPrevPage))]
        [NotifyPropertyChangedFor(nameof(HasNextPage))]
        [NotifyPropertyChangedFor(nameof(PageInfo))]
        [NotifyCanExecuteChangedFor(nameof(PrevPageCommand))]
        [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
        private int totalCount;

        public bool HasPrevPage => CurrentPage > 0;

        public bool HasNextPage => (CurrentPage + 1) * AssetPageSize < TotalCount;

        public string PageInfo => TotalCount == 0 ? "" : $"第 {CurrentPage + 1} 页 · 共 {TotalCount} 条";

        // ==================== 台账排序（服务端排序，白名单列名见 AssetRepository.SortableColumns） ====================

        /// <summary>当前排序列（物理列名，空 = 默认按资产编号）</summary>
        [ObservableProperty]
        private string? sortColumn;

        /// <summary>当前排序方向（true = 升序）</summary>
        [ObservableProperty]
        private bool sortAscending = true;

        /// <summary>
        /// 表格列头排序入口：由 DataGrid.Sorting 事件调用（已拦截默认客户端排序）。
        /// 统一的三态状态机（单一事实来源，前端箭头由 View 依据此处状态同步）：
        ///   - 点击同一列：升序 -> 降序 -> 取消(默认排序) -> 升序 … 循环；
        ///   - 点击新列：清除前一列排序状态，新列默认升序。
        /// 切换排序会重置到第 1 页，但保留全部筛选/搜索/KPI 条件。
        /// </summary>
        public void SetSort(string sortColumn)
        {
            if (string.IsNullOrWhiteSpace(sortColumn)) return;

            if (string.Equals(SortColumn, sortColumn, StringComparison.OrdinalIgnoreCase))
            {
                // 同列循环：升序 -> 降序 -> 取消（回退默认主键排序）
                if (!SortAscending)
                    SortColumn = null;      // 降序后再点 -> None（默认排序兜底）
                else
                    SortAscending = false;  // 升序 -> 降序
            }
            else
            {
                // 新列：清除上一列状态，默认升序
                SortColumn = sortColumn;
                SortAscending = true;
            }

            CurrentPage = 0; // 排序后回到首页，避免停留在旧次序的页码
            _ = LoadAssetsAsync();
        }

        [RelayCommand(CanExecute = nameof(HasPrevPage))]
        private void PrevPage()
        {
            if (CurrentPage <= 0) return;
            CurrentPage--;
            _ = LoadAssetsAsync();
        }

        [RelayCommand(CanExecute = nameof(HasNextPage))]
        private void NextPage()
        {
            CurrentPage++;
            _ = LoadAssetsAsync();
        }

        // ==================== 布局 / 抽屉 ====================

        /// <summary>侧边栏是否折叠（220px ↔ 64px）</summary>
        [ObservableProperty]
        private bool isSidebarCollapsed;

        /// <summary>详情抽屉是否打开</summary>
        [ObservableProperty]
        private bool isDrawerOpen;

        /// <summary>抽屉字段分组：基本信息 / 硬件配置 / 网络与采购</summary>
        public ObservableCollection<FieldItem> DetailsBasic { get; } = new();
        public ObservableCollection<FieldItem> DetailsHardware { get; } = new();
        public ObservableCollection<FieldItem> DetailsNetwork { get; } = new();

        /// <summary>抽屉内变更履历（分页加载，每页 8 条）</summary>
        public ObservableCollection<LogEntryInfo> SelectedLogs { get; } = new();

        /// <summary>履历分页大小</summary>
        private const int LogPageSize = 8;

        /// <summary>已加载的履历条数（用于 OFFSET 分页）</summary>
        private int _logOffset;

        /// <summary>是否还有更多履历可加载（“加载更多”按钮显隐）</summary>
        [ObservableProperty]
        private bool hasMoreLogs;

        /// <summary>状态分布条数据（在用/闲置/备用/报废）</summary>
        public ObservableCollection<KpiSegment> Distribution { get; } = new();

        // ==================== 多选 / 批量操作 ====================

        /// <summary>表格多选集合（由 MainWindow 的 DataGrid.SelectedItems 同步而来）</summary>
        public ObservableCollection<Asset> MultiSelectedAssets { get; } = new();

        /// <summary>多选数量；&gt;1 时切换为批量操作栏</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasMultiSelection))]
        [NotifyPropertyChangedFor(nameof(ShowSelectionBar))]
        [NotifyPropertyChangedFor(nameof(ShowBatchBar))]
        [NotifyCanExecuteChangedFor(nameof(BatchStatusCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchTransferCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchRetireCommand))]
        private int multiSelectedCount;

        /// <summary>是否处于多选状态（&gt;1 台）</summary>
        public bool HasMultiSelection => MultiSelectedCount > 1;

        /// <summary>显示单选上下文命令栏（选中 1 台且非多选）</summary>
        public bool ShowSelectionBar => HasSelection && !HasMultiSelection;

        /// <summary>显示批量操作栏（多选 &gt;1 台）</summary>
        public bool ShowBatchBar => HasMultiSelection;

        /// <summary>抽屉内关联资产（CMDB，随选中资产加载）</summary>
        public ObservableCollection<RelationBrief> SelectedRelations { get; } = new();

        /// <summary>
        /// 由 MainWindow 同步表格多选集合：清空后重建，并刷新批量操作栏显隐。
        /// </summary>
        public void SyncMultiSelection(System.Collections.IList items)
        {
            MultiSelectedAssets.Clear();
            foreach (Asset a in items)
            {
                MultiSelectedAssets.Add(a);
            }
            MultiSelectedCount = MultiSelectedAssets.Count;
        }

        // ==================== 抽屉数据 ====================

        /// <summary>
        /// KPI 卡片点击筛选：在用 / 闲置 / 疑似异常 / 全部。
        /// 直接改筛选状态（触发 OnFilterChanged 自动重载），并主动刷新一次兜底（重复点击同卡片时值未变也要重载）。
        /// </summary>
        [RelayCommand]
        private async Task KpiFilterAsync(string? tag)
        {
            switch (tag)
            {
                case "inUse":
                    SelectedStatus = AssetStatus.InUse;
                    OnlySuspicious = false;
                    break;
                case "inStock":
                    SelectedStatus = AssetStatus.InStock;
                    OnlySuspicious = false;
                    break;
                case "suspicious":
                    OnlySuspicious = true;
                    break;
                default: // "all"
                    SelectedStatus = "全部状态";
                    OnlySuspicious = false;
                    break;
            }
            // 注意：SelectedStatus / OnlySuspicious 的 setter 已通过 OnFilterChanged() 自动触发 LoadAssetsAsync，
            // 此处不再重复查询，避免 KPI 点击时重复拉取台账数据。
        }

        /// <summary>切换详情抽屉：无选中资产时忽略</summary>
        [RelayCommand]
        private void ToggleDrawer()
        {
            if (IsDrawerOpen)
            {
                IsDrawerOpen = false;
            }
            else if (SelectedAsset != null)
            {
                IsDrawerOpen = true;
            }
        }

        [RelayCommand]
        private void OpenDrawer()
        {
            if (SelectedAsset != null) IsDrawerOpen = true;
        }

        [RelayCommand]
        private void CloseDrawer() => IsDrawerOpen = false;

        /// <summary>取消选中：筛选栏重新出现</summary>
        [RelayCommand]
        private void DeselectAsset() => SelectedAsset = null;

        /// <summary>选中变化：填充抽屉字段、加载最近履历与关联资产；取消选中时关闭抽屉</summary>
        partial void OnSelectedAssetChanged(Asset? value)
        {
            if (value == null)
            {
                IsDrawerOpen = false;
                DetailsBasic.Clear();
                DetailsHardware.Clear();
                DetailsNetwork.Clear();
                SelectedLogs.Clear();
                SelectedRelations.Clear();
                return;
            }

            RebuildSelectedDetails(value);
            _logOffset = 0;
            SelectedLogs.Clear();
            HasMoreLogs = false;
            _ = LoadLogPageAsync(value.SwNo);
            _ = LoadRelationsAsync(value.SwNo);
        }

        private void RebuildSelectedDetails(Asset a)
        {
            DetailsBasic.Clear();
            DetailsHardware.Clear();
            DetailsNetwork.Clear();

            DetailsBasic.Add(new FieldItem("资产编号", a.SwNo));
            DetailsBasic.Add(new FieldItem("名称", a.AssetName));
            DetailsBasic.Add(new FieldItem("设备类型", a.DeviceType));
            DetailsBasic.Add(new FieldItem("使用人", a.OwnerName));
            DetailsBasic.Add(new FieldItem("使用部门", a.Department));
            DetailsBasic.Add(new FieldItem("厂区", a.Site));
            DetailsBasic.Add(new FieldItem("主机名", a.HostName));

            DetailsHardware.Add(new FieldItem("品牌", a.Brand));
            DetailsHardware.Add(new FieldItem("型号", a.Model));
            DetailsHardware.Add(new FieldItem("序列号", a.HostSN));
            DetailsHardware.Add(new FieldItem("处理器", a.Processor));
            DetailsHardware.Add(new FieldItem("内存", a.RAM));
            DetailsHardware.Add(new FieldItem("硬盘", a.HardDisk));
            DetailsHardware.Add(new FieldItem("硬盘类型", a.DiskType));
            DetailsHardware.Add(new FieldItem("显示器", a.Monitor));
            DetailsHardware.Add(new FieldItem("电池健康", a.Battery));
            DetailsHardware.Add(new FieldItem("操作系统", a.OS));
            DetailsHardware.Add(new FieldItem("防毒软件", a.Antivirus));

            DetailsNetwork.Add(new FieldItem("IP 地址", a.IPAddress));
            DetailsNetwork.Add(new FieldItem("MAC 地址", a.MacAddress));
            DetailsNetwork.Add(new FieldItem("购买日期", a.BuyDate));
            DetailsNetwork.Add(new FieldItem("楼层", a.Floor));
            DetailsNetwork.Add(new FieldItem("上次开机", a.LastBoot));
            DetailsNetwork.Add(new FieldItem("采集比对", a.DiscoveryCompare));
        }

        /// <summary>加载下一页变更履历（“加载更多”按钮）</summary>
        [RelayCommand]
        private async Task LoadMoreLogsAsync()
        {
            if (SelectedAsset == null || !HasMoreLogs) return;
            await LoadLogPageAsync(SelectedAsset.SwNo);
        }

        /// <summary>
        /// 分页拉取变更履历：一次取 LogPageSize + 1 条，多出的 1 条用于判断是否还有下一页。
        /// 与 LogHistoryWindow 同口径（按时间倒序）。
        /// </summary>
        private async Task LoadLogPageAsync(string swNo)
        {
            try
            {
                // 与 LogHistoryWindow 同口径（按时间倒序、分页），SQL 集中在 AssetRepository
                DataTable dt = await _assetRepository.GetAssetLogsPageAsync(swNo, _logOffset, LogPageSize + 1);

                // 竞态保护：查询期间用户可能已切换到其它资产，旧数据不得写入新资产抽屉
                if (SelectedAsset?.SwNo != swNo) return;

                int added = 0;
                foreach (DataRow row in dt.Rows)
                {
                    if (added == LogPageSize) break; // 第 9 条只用于探测“还有更多”
                    SelectedLogs.Add(new LogEntryInfo
                    {
                        Time = row["操作时间"] is DateTime t ? t : null,
                        Action = row["操作类型"]?.ToString() ?? "",
                        Operator = row["操作人"]?.ToString() ?? "",
                        Details = row["详细变更内容"]?.ToString() ?? ""
                    });
                    added++;
                }

                _logOffset += added;
                HasMoreLogs = dt.Rows.Count > LogPageSize;
            }
            catch (Exception ex)
            {
                Console.WriteLine("抽屉履历加载失败：" + ex.Message);
                HasMoreLogs = false;
            }
        }

        /// <summary>加载选中资产的关联资产（抽屉「关联资产」段）</summary>
        private async System.Threading.Tasks.Task LoadRelationsAsync(string swNo)
        {
            try
            {
                DataTable dt = await _assetRepository.GetAssetRelationsAsync(swNo);

                // 竞态保护：查询期间用户可能已切换到其它资产，旧数据不得写入新资产抽屉
                if (SelectedAsset?.SwNo != swNo) return;

                SelectedRelations.Clear();
                if (dt == null) return;
                foreach (DataRow row in dt.Rows)
                {
                    SelectedRelations.Add(new RelationBrief
                    {
                        Direction = row["方向"]?.ToString() ?? "",
                        RelatedSwNo = row["资产编号"]?.ToString() ?? "",
                        AssetName = row["名称"]?.ToString() ?? "",
                        DeviceType = row["设备类型"]?.ToString() ?? "",
                        OwnerName = row["使用人"]?.ToString() ?? "",
                        RelationType = row["关联类型"]?.ToString() ?? ""
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("抽屉关联资产加载失败：" + ex.Message);
            }
        }

        /// <summary>打开资产关联管理窗口（CMDB）</summary>
        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void OpenRelation(Asset? asset)
        {
            if (asset == null) return;
            new AssetRelationWindow(asset.SwNo).ShowDialogCentered();
            _ = LoadRelationsAsync(asset.SwNo);
        }

        // ==================== 批量操作 ====================

        /// <summary>批量修改状态：弹出批量状态窗口，成功后刷新台账</summary>
        [RelayCommand(CanExecute = nameof(HasMultiSelection))]
        private async System.Threading.Tasks.Task BatchStatusAsync()
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("批量操作为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            BatchAssetWindow win = new(BatchAssetWindow.BatchMode.Status, SwNoArray());
            if (win.ShowDialogCentered() == true)
            {
                await ReloadAsync();
            }
        }

        /// <summary>批量转移：弹出批量转移窗口（责任人/部门/日期），成功后刷新台账</summary>
        [RelayCommand(CanExecute = nameof(HasMultiSelection))]
        private async System.Threading.Tasks.Task BatchTransferAsync()
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("批量操作为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            BatchAssetWindow win = new(BatchAssetWindow.BatchMode.Transfer, SwNoArray());
            if (win.ShowDialogCentered() == true)
            {
                await ReloadAsync();
            }
        }

        /// <summary>批量报废：确认后对选中的全部设备报废（跳过已报废）</summary>
        [RelayCommand(CanExecute = nameof(HasMultiSelection))]
        private async System.Threading.Tasks.Task BatchRetireAsync()
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("批量操作为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (MessageBox.Show($"确定将选中的 {MultiSelectedCount} 台设备批量报废吗？\n该操作会同时写入各设备履历。",
                    "批量报废确认", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                await _assetRepository.BatchRetireAsync(SwNoArray(), CurrentUser.RealName ?? "IT管理员");
                await ReloadAsync();
                MessageBox.Show($"已批量报废 {MultiSelectedCount} 台设备。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量报废失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string[] SwNoArray() => MultiSelectedAssets.Select(a => a.SwNo).ToArray();

        /// <summary>状态分布条：在用 / 闲置 / 备用 / 报废 按占比伸缩</summary>
        private void RebuildDistribution(DataRow row)
        {
            double total = ParseDouble(row["Total"]);
            Distribution.Clear();
            Distribution.Add(new KpiSegment("在用", ParseDouble(row["InUseCount"]), total));
            Distribution.Add(new KpiSegment("闲置", ParseDouble(row["InStockCount"]), total));
            Distribution.Add(new KpiSegment("备用", ParseDouble(row["SpareCount"]), total));
            Distribution.Add(new KpiSegment("报废", ParseDouble(row["RetiredCount"]), total));
        }

        private static double ParseDouble(object? value)
            => double.TryParse(value?.ToString(), out double d) ? d : 0;

        // ==================== 状态 / 用户 ====================

        [ObservableProperty]
        private string statusText = "就绪";

        /// <summary>管理员权限：驱动新增/编辑/报废/删除/回收站等功能的显隐</summary>
        public bool IsAdmin => CurrentUser.IsAdmin;

        public string UserInfo => $"{CurrentUser.RealName}（{CurrentUser.Role}）";

        /// <summary>侧边栏头像字符（姓名首字）</summary>
        public string UserAvatarChar => string.IsNullOrWhiteSpace(CurrentUser.RealName) ? "?" : CurrentUser.RealName.Trim()[..1];

        // ==================== 初始化 ====================

        public async Task InitializeAsync()
        {
            try
            {
                await _assetRepository.EnsureSchemaAsync();
                await _dictRepository.EnsureSchemaAsync();

                await LoadFilterOptionsAsync();
                await LoadDashboardAsync();
                await LoadAssetsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("数据加载失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task LoadFilterOptionsAsync()
        {
            _suppressFilterLoad = true;
            try
            {
                // 字典值 + 台账历史值合并（与编辑窗 AssetEditViewModel 同口径）：
                // 部门等开放值字典里没有种子，若只读字典会出现“只有全部部门”的空下拉
                SiteOptions = await LoadOptionsAsync(DictRepository.TypeSite, "Site", "全部厂区");
                DeptOptions = await LoadOptionsAsync(DictRepository.TypeDepartment, "Department", "全部部门");
                TypeOptions = await LoadOptionsAsync(DictRepository.TypeDeviceType, "Device_Type", "全部类型");
                StatusOptions = await LoadOptionsAsync(DictRepository.TypeStatus, "STATUS", "全部状态");

                SelectedSite = "全部厂区";
                SelectedDept = "全部部门";
                SelectedType = "全部类型";
                SelectedStatus = "全部状态";
            }
            finally
            {
                _suppressFilterLoad = false;
            }
        }

        private static async Task<string[]> LoadOptionsAsync(string dictType, string column, string allLabel)
        {
            List<string> items = new() { allLabel };
            foreach (string v in await new DictRepository().GetItemsAsync(dictType))
            {
                    if (!items.Contains(v, StringComparer.OrdinalIgnoreCase)) items.Add(v);
            }

            // 台账中不在字典里的历史值一并补入下拉（保证筛选项永远覆盖存量数据，且去重）
            try
            {
                DataTable dt = await new AssetRepository().GetDistinctOptionsAsync(column);
                foreach (DataRow row in dt.Rows)
                {
                    string? v = row["OptionValue"]?.ToString();
                    if (!string.IsNullOrEmpty(v) && !items.Contains(v, StringComparer.OrdinalIgnoreCase)) items.Add(v);
                }
            }
            catch
            {
                // 历史值合并失败不影响字典值
            }
            return items.ToArray();
        }

        // 筛选变化 → 自动重载（双向绑定驱动）
        partial void OnSelectedSiteChanged(string value) => OnFilterChanged();
        partial void OnSelectedDeptChanged(string value) => OnFilterChanged();
        partial void OnSelectedTypeChanged(string value) => OnFilterChanged();
        partial void OnSelectedStatusChanged(string value) => OnFilterChanged();
        partial void OnOnlySuspiciousChanged(bool value) => OnFilterChanged();
        partial void OnShowRetiredChanged(bool value) => OnFilterChanged();

        private void OnFilterChanged()
        {
            if (_suppressFilterLoad) return;
            CurrentPage = 0;
            _ = LoadAssetsAsync();
        }

        private async Task LoadDashboardAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetKpiStatisticsAsync();
                if (dt == null || dt.Rows.Count == 0) return;

                DataRow row = dt.Rows[0];
                Total = row["Total"]?.ToString() ?? "0";
                InUseCount = row["InUseCount"]?.ToString() ?? "0";
                InStockCount = row["InStockCount"]?.ToString() ?? "0";
                SpareCount = row["SpareCount"]?.ToString() ?? "0";
                RetiredCount = row["RetiredCount"]?.ToString() ?? "0";
                SuspiciousCount = row["SuspiciousCount"]?.ToString() ?? "0";

                RebuildDistribution(row);
            }
            catch (Exception ex)
            {
                Console.WriteLine("KPI 加载失败：" + ex.Message);
            }
        }

        private async Task LoadAssetsAsync()
        {
            int version = ++_loadVersion;
            try
            {
                int total = await _assetRepository.GetFilteredAssetCountAsync(
                    SelectedSite, SelectedDept, SelectedType, SelectedStatus,
                    ShowRetired, SearchText.Trim(), OnlySuspicious);
                if (version != _loadVersion) return; // 过期结果丢弃

                // 当前页超出范围（筛选后数据变少）时回退到最后一页
                int maxPage = Math.Max(0, (total + AssetPageSize - 1) / AssetPageSize - 1);
                if (CurrentPage > maxPage) CurrentPage = maxPage;

                List<Asset> list = await _assetRepository.GetFilteredAssetListAsync(
                    SelectedSite, SelectedDept, SelectedType, SelectedStatus,
                    ShowRetired, SearchText.Trim(), OnlySuspicious,
                    CurrentPage * AssetPageSize, AssetPageSize, SortColumn, SortAscending);
                if (version != _loadVersion) return; // 过期结果丢弃

                TotalCount = total;
                Assets.Clear();
                foreach (Asset a in list) Assets.Add(a);
                StatusText = $"共 {TotalCount} 条记录" + (OnlySuspicious ? "（仅可疑资产）" : "");
            }
            catch (Exception ex)
            {
                if (version == _loadVersion)
                {
                    StatusText = "加载失败：" + ex.Message;
                }
            }
        }

        private async Task ReloadAsync()
        {
            await LoadDashboardAsync();
            await LoadAssetsAsync();
        }

        // ==================== 工具栏命令 ====================

        /// <summary>请求把焦点移到搜索框（Ctrl+K；聚焦是 UI 操作，由 View 订阅此事件执行）</summary>
        public event Action? RequestFocusSearch;

        [RelayCommand]
        private async Task SearchAsync() => await LoadAssetsAsync();

        [RelayCommand]
        private void FocusSearch() => RequestFocusSearch?.Invoke();

        [RelayCommand]
        private async Task RefreshAsync() => await ReloadAsync();

        /// <summary>重复序列号检测：列出同一序列号对应多条资产的记录，便于自查</summary>
        [RelayCommand]
        private void ShowDuplicateSerials()
        {
            new DuplicateSerialsWindow() { Owner = Application.Current.MainWindow }.ShowDialog();
        }

        /// <summary>导出报表：按当前筛选条件导出全量 CSV（与 WinForms 版口径一致）</summary>
        [RelayCommand]
        private async Task ExportReportAsync()
        {
            try
            {
                List<Asset> list = await _assetRepository.GetFilteredAssetListAsync(
                    SelectedSite, SelectedDept, SelectedType, SelectedStatus,
                    ShowRetired, SearchText.Trim(), OnlySuspicious,
                    sortColumn: SortColumn, sortAscending: SortAscending);

                if (list.Count == 0)
                {
                    MessageBox.Show("当前筛选条件下没有数据可以导出！", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                Microsoft.Win32.SaveFileDialog sfd = new()
                {
                    Filter = "CSV 表格文件 (*.csv)|*.csv",
                    FileName = $"IT资产台账导出_{DateTime.Now:yyyyMMdd_HHmmss}"
                };

                if (sfd.ShowDialog() != true) return;

                System.Text.StringBuilder sb = new();
                string[] headers = new[] { "资产编号", "姓名", "使用部门", "主机名", "状态", "设备类型", "厂区", "品牌", "型号", "序列号", "处理器", "内存", "硬盘", "操作系统", "防毒软件", "购买日期", "名称", "IP地址", "楼层" };
                sb.AppendLine(string.Join(",", headers.Select(CsvEscape)));

                foreach (Asset a in list)
                {
                    string[] row =
                    {
                        a.SwNo, a.OwnerName, a.Department, a.HostName, a.Status, a.DeviceType,
                        a.Site, a.Brand, a.Model, a.HostSN, a.Processor, a.RAM, a.HardDisk,
                        a.OS, a.Antivirus, a.BuyDate, a.AssetName, a.IPAddress, a.Floor
                    };
                    sb.AppendLine(string.Join(",", row.Select(CsvEscape)));
                }

                System.IO.File.WriteAllText(sfd.FileName, sb.ToString(), new System.Text.UTF8Encoding(false));
                MessageBox.Show($"数据导出成功！共导出 {list.Count} 条。", "成功",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>CSV 单元格转义：RFC4180 引号包裹 + 防 Excel 公式注入（与共享 CsvUtils 一致）</summary>
        private static string CsvEscape(string value) => CsvUtils.Escape(value);

        /// <summary>登记设备报修：预填选中设备的资产编号（与 WinForms 版右键入口一致）</summary>
        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void ReportWorkOrder(Asset? asset)
        {
            if (asset == null) return;
            new WorkOrderWindow(asset.SwNo) { Owner = Application.Current.MainWindow }.ShowDialog();
        }

        [RelayCommand]
        private async Task AddAssetAsync()
        {
            AssetEditWindow addWin = new();
            if (addWin.ShowDialogCentered() == true)
            {
                await ReloadAsync();
            }
        }

        // ==================== 右键命令 ====================

        private bool CanEditAsset(Asset? asset) => asset != null && IsAdmin;

        [RelayCommand(CanExecute = nameof(CanEditAsset))]
        private async Task EditAssetAsync(Asset? asset)
        {
            if (asset == null || !IsAdmin) return;

            AssetEditWindow editWin = new(asset.SwNo);
            if (editWin.ShowDialogCentered() == true)
            {
                await ReloadAsync();
            }
        }

        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void CopyAsset(Asset? asset)
        {
            if (asset == null) return;

            StringBuilder sb = new();
            sb.AppendLine($"资产编号：{asset.SwNo}");
            sb.AppendLine($"姓名：{asset.OwnerName}");
            sb.AppendLine($"使用部门：{asset.Department}");
            sb.AppendLine($"主机名：{asset.HostName}");
            sb.AppendLine($"状态：{asset.Status}");
            sb.AppendLine($"设备类型：{asset.DeviceType}");
            sb.AppendLine($"厂区：{asset.Site}");
            sb.AppendLine($"品牌：{asset.Brand}");
            sb.AppendLine($"型号：{asset.Model}");
            sb.AppendLine($"序列号：{asset.HostSN}");
            sb.AppendLine($"处理器：{asset.Processor}");
            sb.AppendLine($"内存：{asset.RAM}");
            sb.AppendLine($"硬盘：{asset.HardDisk}");
            sb.AppendLine($"操作系统：{asset.OS}");
            sb.AppendLine($"防毒软件：{asset.Antivirus}");
            sb.AppendLine($"购买日期：{asset.BuyDate}");
            sb.AppendLine($"名称：{asset.AssetName}");
            sb.AppendLine($"IP地址：{asset.IPAddress}");
            sb.AppendLine($"楼层：{asset.Floor}");

            Clipboard.SetText(sb.ToString().TrimEnd());
            MessageBox.Show("设备信息已复制到剪贴板！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void ShowLogHistory(Asset? asset)
        {
            if (asset == null) return;
            new LogHistoryWindow(asset.SwNo) { Owner = Application.Current.MainWindow }.ShowDialog();
        }

        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private async Task TransferAssetAsync(Asset? asset)
        {
            if (asset == null) return;

            // 与批量转移一致：转移会改写责任人/部门，属管理员写操作
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("设备转移为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            TransferWindow transferWin = new(asset.SwNo);
            if (transferWin.ShowDialog() == true)
            {
                await ReloadAsync();
            }
        }

        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void ShowQrCode(Asset? asset)
        {
            if (asset == null) return;
            new QrCodeWindow(asset.SwNo) { Owner = Application.Current.MainWindow }.ShowDialog();
        }

        private bool CanRetireAsset(Asset? asset) => asset != null && IsAdmin;

        [RelayCommand(CanExecute = nameof(CanRetireAsset))]
        private async Task RetireAssetAsync(Asset? asset)
        {
            if (asset == null || !IsAdmin) return;

            if (MessageBox.Show($"你确定要将【{asset.OwnerName}】名下的设备【{asset.SwNo}】作废吗？",
                    "报废确认", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                // 状态更新与报废日志在同一事务内完成（AssetRepository.RetireAssetAsync）
                bool ok = await _assetRepository.RetireAssetAsync(asset.SwNo, CurrentUser.RealName ?? "IT管理员");
                if (ok)
                {
                    MessageBox.Show("操作成功！该设备已标记为报废。", "成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    await ReloadAsync();
                }
                else
                {
                    MessageBox.Show("操作失败，该设备可能已被删除或已处于报废状态。", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("状态更新失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool CanDeleteAsset(Asset? asset) => asset != null && IsAdmin;

        [RelayCommand(CanExecute = nameof(CanDeleteAsset))]
        private async Task DeleteAssetAsync(Asset? asset)
        {
            if (asset == null || !IsAdmin) return;

            if (MessageBox.Show($"确定要将【{asset.OwnerName}】的设备【{asset.SwNo}】移入回收站吗？\n" +
                                "移入回收站后设备将不再显示在资产列表中，可在回收站中恢复或彻底删除。",
                    "移入回收站", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                int rows = await _assetRepository.SoftDeleteAssetAsync(asset.SwNo);
                if (rows > 0)
                {
                    await SqlHelper.WriteLogAsync(asset.SwNo, "删除设备",
                        "设备移入回收站", CurrentUser.RealName ?? "IT管理员");
                    MessageBox.Show("操作成功！该设备已移入回收站。", "成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    await ReloadAsync();
                }
                else
                {
                    MessageBox.Show("操作失败，可能设备已被删除。", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("删除失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==================== 侧边导航 / 退出 ====================

        /// <summary>通用判断：参数是否指向一台选中的设备（供复制/履历/转移/二维码等命令复用）</summary>
        private static bool HasSelectedAsset(Asset? asset) => asset != null;

        /// <summary>
        /// 侧边导航可用性：需要选中设备的入口（设备转移/二维码/变更履历）在表格无选中时禁用（置灰），
        /// 选中后自动点亮。其余入口始终可用。
        /// </summary>
        private bool CanNavigate(string? moduleTag)
        {
            return moduleTag is not ("transfer" or "qrCode" or "logHistory") || SelectedAsset != null;
        }

        [RelayCommand(CanExecute = nameof(CanNavigate))]
        private async Task NavigateAsync(string? moduleTag)
        {
            switch (moduleTag)
            {
                case "ledger":
                    return; // 本窗口
                case "recycleBin":
                    OpenRecycleBin();
                    return;
                case "dashboard":
                    new DashboardWindow().ShowDialogCentered();
                    return;
                case "workOrder":
                    new WorkOrderWindow().ShowDialogCentered();
                    return;
                case "knowledgeBase":
                    new KnowledgeBaseWindow().ShowDialogCentered();
                    return;
                case "inventory":
                    new InventoryWindow().ShowDialogCentered();
                    return;
                case "dictManager":
                    new DictManagerWindow().ShowDialogCentered();
                    return;
                case "userManagement":
                    new UserManagementWindow().ShowDialogCentered();
                    return;
                case "networkDevices":
                    new NetworkDevicesWindow().ShowDialogCentered();
                    return;
                case "discovery":
                    new AssetDiscoveryWindow().ShowDialogCentered();
                    return;
                case "agentConsole":
                    // Agent 采集控制台：GPO 登录脚本 + 本地 Agent 上报的查看/入库/部署包生成
                    new AgentConsoleWindow().ShowDialogCentered();
                    return;
                case "import":
                    // 批量导入为管理员功能（侧栏已隐藏，此处为入口二重保险）
                    if (!CurrentUser.IsAdmin)
                    {
                        MessageBox.Show("批量导入为管理员功能，当前账号无权使用！", "无权限",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    new ImportWindow().ShowDialogCentered();
                    return;
                case "changePwd":
                    new ChangePasswordWindow().ShowDialogCentered();
                    return;
                case "transfer":
                    // 表格已选中设备 → 直接办理转移（与右键菜单一致）；否则给出指引
                    if (SelectedAsset != null)
                    {
                        await TransferAssetAsync(SelectedAsset);
                        return;
                    }
                    break;
                case "qrCode":
                    if (SelectedAsset != null)
                    {
                        ShowQrCode(SelectedAsset);
                        return;
                    }
                    break;
                case "logHistory":
                    if (SelectedAsset != null)
                    {
                        ShowLogHistory(SelectedAsset);
                        return;
                    }
                    break;
                default:
                    MessageBox.Show("该模块尚未实现。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
            }

            // 无选中设备时给出可操作指引（而非仅告知“只能右键”）
            MessageBox.Show("请先在资产表格中选中一台设备，再点击本入口；\n或在表格中直接右键该设备，从菜单选择对应操作。",
                "提示", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void OpenRecycleBin()
        {
            RecycleBinWindow binWin = new();
            binWin.ShowDialogCentered();
            await ReloadAsync();
        }

        [RelayCommand]
        private void Exit() => Application.Current.Shutdown();
    }

    /// <summary>抽屉「关联资产」行的简要信息</summary>
    public class RelationBrief
    {
        public string Direction { get; set; } = "";
        public string RelatedSwNo { get; set; } = "";
        public string AssetName { get; set; } = "";
        public string DeviceType { get; set; } = "";
        public string OwnerName { get; set; } = "";
        public string RelationType { get; set; } = "";
    }
}
```

## File: ITAssetManager.Wpf/ViewModels/UiModels.cs
```csharp
namespace ITAssetManager.Wpf.ViewModels
{
    /// <summary>
    /// 状态分布条的一段：名称 / 数量 / 占比（百分比 + 星号宽度，供 Grid ColumnDefinition 绑定）。
    /// </summary>
    public sealed record KpiSegment(string Name, double Value, double Total)
    {
        public double Percent => Total > 0 ? Value / Total * 100.0 : 0.0;

        /// <summary>如 "62.50*"，直接绑定到 ColumnDefinition.Width 实现按占比伸缩</summary>
        public string StarWidth => $"{Percent:F2}*";
    }

    /// <summary>抽屉字段（标签 + 值；空值显示为 “-”）</summary>
    public sealed record FieldItem
    {
        public FieldItem(string label, string? value)
        {
            Label = label;
            Value = string.IsNullOrWhiteSpace(value) ? "-" : value;
        }

        public string Label { get; init; }
        public string Value { get; init; }
    }

    /// <summary>变更履历条目（抽屉内最近记录预览）</summary>
    public class LogEntryInfo
    {
        public DateTime? Time { get; set; }
        public string Action { get; set; } = string.Empty;
        public string Operator { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
    }
}
```
