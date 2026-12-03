using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// 网络设备配置版本备份仓储层
    /// </summary>
    public class NetworkDeviceConfigRepository
    {
        private static volatile bool _schemaEnsured;
        private static readonly System.Threading.SemaphoreSlim _schemaLock = new(1, 1);

        public async Task<bool> EnsureSchemaAsync()
        {
            if (_schemaEnsured) return true;
            await _schemaLock.WaitAsync();
            try
            {
                if (_schemaEnsured) return true;
                string sql = @"
IF OBJECT_ID(N'dbo.Network_Device_Configs') IS NULL
BEGIN
    CREATE TABLE dbo.Network_Device_Configs (
        Config_ID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Network_Device_Configs PRIMARY KEY,
        SW_No         NVARCHAR(50)  NOT NULL,
        IP_Address    NVARCHAR(50)  NULL,
        Config_Type   NVARCHAR(50)  NOT NULL,
        Version_Tag   NVARCHAR(50)  NULL,
        Config_Text   NVARCHAR(MAX) NOT NULL,
        File_Hash     NVARCHAR(64)  NULL,
        Backup_Time   DATETIME2     NOT NULL CONSTRAINT DF_NetDev_Configs_Time DEFAULT(GETDATE()),
        Operator      NVARCHAR(50)  NOT NULL,
        Remark        NVARCHAR(500) NULL
    );
    CREATE INDEX IX_NetDev_Configs_SWNo ON dbo.Network_Device_Configs(SW_No);
END
ELSE
BEGIN
    IF COL_LENGTH(N'dbo.Network_Device_Configs', N'IP_Address') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Network_Device_Configs', N'Device_IP') IS NOT NULL
            EXEC sp_rename 'dbo.Network_Device_Configs.Device_IP', 'IP_Address', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Network_Device_Configs ADD IP_Address NVARCHAR(50) NULL;
    END;

    IF COL_LENGTH(N'dbo.Network_Device_Configs', N'Config_Type') IS NULL
        ALTER TABLE dbo.Network_Device_Configs ADD Config_Type NVARCHAR(50) NOT NULL CONSTRAINT DF_NetDev_Configs_Type DEFAULT(N'running-config');

    IF COL_LENGTH(N'dbo.Network_Device_Configs', N'Version_Tag') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Network_Device_Configs', N'Version_Label') IS NOT NULL
            EXEC sp_rename 'dbo.Network_Device_Configs.Version_Label', 'Version_Tag', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Network_Device_Configs ADD Version_Tag NVARCHAR(50) NULL;
    END;

    IF COL_LENGTH(N'dbo.Network_Device_Configs', N'File_Hash') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Network_Device_Configs', N'Config_Hash') IS NOT NULL
            EXEC sp_rename 'dbo.Network_Device_Configs.Config_Hash', 'File_Hash', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Network_Device_Configs ADD File_Hash NVARCHAR(64) NULL;
    END;
END;";
                await SqlHelper.ExecuteNonQueryAsync(sql);
                _schemaEnsured = true;
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("NetworkDeviceConfigRepository.EnsureSchemaAsync", ex);
                return false;
            }
            finally
            {
                _schemaLock.Release();
            }
        }

        public async Task<int> SaveConfigBackupAsync(string swNo, string ip, string configType, string versionTag, string configText, string operatorName, string remark)
        {
            CurrentUser.EnsureCanEdit("备份网络设备配置");
            if (!await EnsureSchemaAsync())
            {
                throw new InvalidOperationException("初始化网络设备配置表结构失败。");
            }
            string hash = ComputeSha256(configText ?? "");
            string safeOperator = string.IsNullOrWhiteSpace(operatorName)
                ? (string.IsNullOrWhiteSpace(CurrentUser.RealName) ? "IT运维" : CurrentUser.RealName)
                : operatorName.Trim();

            string sql = @"
INSERT INTO Network_Device_Configs (SW_No, IP_Address, Config_Type, Version_Tag, Config_Text, File_Hash, Backup_Time, Operator, Remark)
VALUES (@SW_No, @IP, @Type, @Version, @Text, @Hash, GETDATE(), @Op, @Remark);
SELECT SCOPE_IDENTITY();";

            object? res = await SqlHelper.ExecuteScalarAsync(sql,
                new SqlParameter("@SW_No", swNo ?? ""),
                new SqlParameter("@IP", ip ?? ""),
                new SqlParameter("@Type", string.IsNullOrWhiteSpace(configType) ? "running-config" : configType.Trim()),
                new SqlParameter("@Version", versionTag ?? ""),
                new SqlParameter("@Text", configText ?? ""),
                new SqlParameter("@Hash", hash),
                new SqlParameter("@Op", safeOperator),
                new SqlParameter("@Remark", remark ?? ""));

            return res != null && res != DBNull.Value ? Convert.ToInt32(res) : 0;
        }

        public Task<List<NetworkDeviceConfig>> GetConfigsAsync(string swNo) => GetConfigsBySwNoAsync(swNo);

        public async Task<int> SaveConfigAsync(NetworkDeviceConfig cfg)
        {
            CurrentUser.EnsureCanEdit("保存网络设备配置");
            if (string.IsNullOrEmpty(cfg.FileHash))
            {
                cfg.FileHash = ComputeSha256(cfg.ConfigText ?? "");
            }
            int id = await SaveConfigBackupAsync(
                cfg.SwNo ?? string.Empty,
                cfg.IPAddress ?? string.Empty,
                cfg.ConfigType ?? "running-config",
                cfg.VersionTag ?? string.Empty,
                cfg.ConfigText ?? string.Empty,
                cfg.Operator ?? string.Empty,
                cfg.Remark ?? string.Empty);
            cfg.ConfigId = id;
            return id;
        }

        public async Task<List<NetworkDeviceConfig>> GetConfigsBySwNoAsync(string swNo)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return new List<NetworkDeviceConfig>();
            if (!await EnsureSchemaAsync()) return new List<NetworkDeviceConfig>();
            string sql = "SELECT * FROM Network_Device_Configs WHERE SW_No = @SW_No ORDER BY Config_ID DESC";
            return await SqlHelper.ExecuteReaderAsync(sql, reader => new NetworkDeviceConfig
            {
                ConfigId = Convert.ToInt32(reader["Config_ID"]),
                SwNo = reader["SW_No"]?.ToString() ?? string.Empty,
                IPAddress = reader["IP_Address"]?.ToString() ?? string.Empty,
                ConfigType = reader["Config_Type"]?.ToString() ?? string.Empty,
                VersionTag = reader["Version_Tag"]?.ToString() ?? string.Empty,
                ConfigText = CurrentUser.CanEditAssets ? (reader["Config_Text"]?.ToString() ?? string.Empty) : "[无权查看配置明文]",
                FileHash = reader["File_Hash"]?.ToString() ?? string.Empty,
                BackupTime = Convert.ToDateTime(reader["Backup_Time"]),
                Operator = reader["Operator"]?.ToString() ?? string.Empty,
                Remark = reader["Remark"]?.ToString() ?? string.Empty
            }, new SqlParameter("@SW_No", swNo.Trim()));
        }

        public async Task<NetworkDeviceConfig?> GetLatestConfigAsync(string swNo)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return null;
            if (!await EnsureSchemaAsync()) return null;
            string sql = "SELECT TOP 1 * FROM Network_Device_Configs WHERE SW_No = @SW_No ORDER BY Config_ID DESC";
            var list = await SqlHelper.ExecuteReaderAsync(sql, reader => new NetworkDeviceConfig
            {
                ConfigId = Convert.ToInt32(reader["Config_ID"]),
                SwNo = reader["SW_No"]?.ToString() ?? string.Empty,
                IPAddress = reader["IP_Address"]?.ToString() ?? string.Empty,
                ConfigType = reader["Config_Type"]?.ToString() ?? string.Empty,
                VersionTag = reader["Version_Tag"]?.ToString() ?? string.Empty,
                ConfigText = CurrentUser.CanEditAssets ? (reader["Config_Text"]?.ToString() ?? string.Empty) : "[无权查看配置明文]",
                FileHash = reader["File_Hash"]?.ToString() ?? string.Empty,
                BackupTime = Convert.ToDateTime(reader["Backup_Time"]),
                Operator = reader["Operator"]?.ToString() ?? string.Empty,
                Remark = reader["Remark"]?.ToString() ?? string.Empty
            }, new SqlParameter("@SW_No", swNo.Trim()));

            return list.Count > 0 ? list[0] : null;
        }

        public async Task<bool> DeleteConfigAsync(int configId)
        {
            CurrentUser.EnsureAdmin("删除网络设备配置备份");
            if (!await EnsureSchemaAsync()) return false;
            string sql = "DELETE FROM Network_Device_Configs WHERE Config_ID = @Id";
            int affected = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@Id", configId));
            return affected > 0;
        }

        private static string ComputeSha256(string input)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
            StringBuilder sb = new();
            foreach (byte b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
