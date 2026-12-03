using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// U 盘/移动存储插拔日志与企业受信白名单数据访问仓库
    /// </summary>
    public class UsbRepository
    {
        private static volatile bool _schemaEnsured = false;
        private static readonly SemaphoreSlim _schemaLock = new SemaphoreSlim(1, 1);

        public async Task<bool> EnsureSchemaAsync()
        {
            if (_schemaEnsured) return true;
            await _schemaLock.WaitAsync();
            try
            {
                if (_schemaEnsured) return true;

                // 1. 创建移动存储插拔取证日志表
                string sqlLogs = @"
IF OBJECT_ID(N'dbo.Asset_Usb_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Usb_Logs (
        Log_ID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Usb_Logs PRIMARY KEY,
        SW_No NVARCHAR(50) NOT NULL,
        Host_Name NVARCHAR(100) NULL,
        Device_Name NVARCHAR(255) NULL,
        Device_Serial NVARCHAR(150) NOT NULL,
        Vendor_ID NVARCHAR(100) NULL,
        Drive_Letter NVARCHAR(10) NULL,
        Volume_Label NVARCHAR(100) NULL,
        First_Connected DATETIME2 NULL,
        Last_Connected DATETIME2 NULL,
        Last_User NVARCHAR(100) NULL,
        Created_At DATETIME2 NOT NULL CONSTRAINT DF_Asset_Usb_Logs_CreatedAt DEFAULT(GETDATE())
    );
    CREATE INDEX IX_Asset_Usb_Logs_SwNo ON dbo.Asset_Usb_Logs(SW_No);
    CREATE INDEX IX_Asset_Usb_Logs_Serial ON dbo.Asset_Usb_Logs(Device_Serial);
END";
                await SqlHelper.ExecuteNonQueryAsync(sqlLogs);

                // 2. 创建企业受信 U 盘白名单登记表
                string sqlAuth = @"
IF OBJECT_ID(N'dbo.Authorized_Usb_Devices') IS NULL
BEGIN
    CREATE TABLE dbo.Authorized_Usb_Devices (
        ID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Authorized_Usb_Devices PRIMARY KEY,
        Device_Serial NVARCHAR(150) NOT NULL,
        Device_Name NVARCHAR(255) NOT NULL,
        Capacity NVARCHAR(50) NULL,
        Assigned_To NVARCHAR(100) NULL,
        Department NVARCHAR(100) NULL,
        Security_Level NVARCHAR(50) NOT NULL CONSTRAINT DF_Authorized_Usb_SecLevel DEFAULT(N'受控读写'),
        Operator NVARCHAR(100) NULL,
        Remark NVARCHAR(500) NULL,
        Created_At DATETIME2 NOT NULL CONSTRAINT DF_Authorized_Usb_CreatedAt DEFAULT(GETDATE())
    );
    CREATE UNIQUE INDEX IX_Authorized_Usb_Serial ON dbo.Authorized_Usb_Devices(Device_Serial);
END";
                await SqlHelper.ExecuteNonQueryAsync(sqlAuth);

                _schemaEnsured = true;
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("UsbRepository.EnsureSchemaAsync 异常", ex);
                return false;
            }
            finally
            {
                _schemaLock.Release();
            }
        }

        /// <summary>
        /// 查询指定设备的历史 U 盘插拔记录（联动白名单标记是否受信 + 多厂区隔离）
        /// </summary>
        public async Task<List<UsbHistoryRecord>> GetUsbLogsBySwNoAsync(string swNo)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return new List<UsbHistoryRecord>();
            await EnsureSchemaAsync();

            string scopedSite = CurrentUser.ScopedSite;
            string siteJoin = string.IsNullOrWhiteSpace(scopedSite)
                ? string.Empty
                : " INNER JOIN dbo.Assets_Master M ON L.SW_No = M.SW_No AND (M.IsDeleted IS NULL OR M.IsDeleted = 0) AND M.Site = @ScopedSite";

            string sql = $@"
SELECT L.*, 
       CASE WHEN A.ID IS NOT NULL THEN 1 ELSE 0 END AS Is_Authorized
FROM dbo.Asset_Usb_Logs L{siteJoin}
LEFT JOIN dbo.Authorized_Usb_Devices A ON UPPER(LTRIM(RTRIM(L.Device_Serial))) = UPPER(LTRIM(RTRIM(A.Device_Serial)))
WHERE L.SW_No = @SwNo
ORDER BY ISNULL(L.Last_Connected, L.First_Connected) DESC, L.Log_ID DESC";

            var parameters = new List<SqlParameter> { new SqlParameter("@SwNo", swNo.Trim()) };
            if (!string.IsNullOrWhiteSpace(scopedSite))
            {
                parameters.Add(new SqlParameter("@ScopedSite", scopedSite));
            }
            return await SqlHelper.ExecuteReaderAsync(sql, MapUsbRow, parameters.ToArray());
        }

        /// <summary>
        /// 批量保存或更新设备的 U 盘插拔痕迹（根据 SW_No 与 Device_Serial 幂等更新，单一数据库事务原子落库）
        /// </summary>
        public async Task<int> BatchSaveUsbLogsAsync(string swNo, string hostName, List<UsbHistoryRecord> records)
        {
            CurrentUser.EnsureCanEdit("写入移动存储取证日志");
            if (string.IsNullOrWhiteSpace(swNo) || records == null || records.Count == 0) return 0;
            await EnsureSchemaAsync();

            const string sql = @"
IF EXISTS (SELECT 1 FROM dbo.Asset_Usb_Logs WHERE SW_No = @swNo AND Device_Serial = @serial)
BEGIN
    UPDATE dbo.Asset_Usb_Logs
    SET Host_Name = @hostName,
        Device_Name = CASE WHEN LEN(@name) > 0 THEN @name ELSE Device_Name END,
        Vendor_ID = CASE WHEN LEN(@vid) > 0 THEN @vid ELSE Vendor_ID END,
        Drive_Letter = CASE WHEN LEN(@letter) > 0 THEN @letter ELSE Drive_Letter END,
        Volume_Label = CASE WHEN LEN(@volume) > 0 THEN @volume ELSE Volume_Label END,
        First_Connected = CASE WHEN First_Connected IS NULL OR (First_Connected > @first AND @first IS NOT NULL) THEN @first ELSE First_Connected END,
        Last_Connected = CASE WHEN @last IS NOT NULL THEN @last ELSE Last_Connected END,
        Last_User = CASE WHEN LEN(@user) > 0 THEN @user ELSE Last_User END
    WHERE SW_No = @swNo AND Device_Serial = @serial;
END
ELSE
BEGIN
    INSERT INTO dbo.Asset_Usb_Logs
    (SW_No, Host_Name, Device_Name, Device_Serial, Vendor_ID, Drive_Letter, Volume_Label, First_Connected, Last_Connected, Last_User)
    VALUES
    (@swNo, @hostName, @name, @serial, @vid, @letter, @volume, @first, @last, @user);
END";

            string safeSwNo = swNo.Trim();
            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                int saved = 0;
                foreach (var r in records)
                {
                    if (string.IsNullOrWhiteSpace(r.DeviceSerial)) continue;

                    using var cmd = new SqlCommand(sql, conn, tx);
                    cmd.Parameters.Add(new SqlParameter("@swNo", safeSwNo));
                    cmd.Parameters.Add(new SqlParameter("@hostName", hostName ?? string.Empty));
                    cmd.Parameters.Add(new SqlParameter("@name", r.DeviceName ?? string.Empty));
                    cmd.Parameters.Add(new SqlParameter("@serial", r.DeviceSerial.Trim()));
                    cmd.Parameters.Add(new SqlParameter("@vid", r.VendorId ?? string.Empty));
                    cmd.Parameters.Add(new SqlParameter("@letter", r.DriveLetter ?? string.Empty));
                    cmd.Parameters.Add(new SqlParameter("@volume", r.VolumeLabel ?? string.Empty));
                    cmd.Parameters.Add(new SqlParameter("@first", (object?)r.FirstConnected ?? DBNull.Value));
                    cmd.Parameters.Add(new SqlParameter("@last", (object?)r.LastConnected ?? DBNull.Value));
                    cmd.Parameters.Add(new SqlParameter("@user", r.LastUser ?? string.Empty));
                    await cmd.ExecuteNonQueryAsync();
                    saved++;
                }
                return saved;
            });
        }

        /// <summary>
        /// 员工离职退库场景：近 30/90 天未受控私人 U 盘接入风险排查与评估（强厂区隔离 + 键鼠外设噪声过滤）
        /// </summary>
        public async Task<UsbRiskAssessment> CheckOffboardingUsbRiskAsync(string swNo, int days = 30)
        {
            var assessment = new UsbRiskAssessment { RecentDays = days };
            if (string.IsNullOrWhiteSpace(swNo)) return assessment;
            await EnsureSchemaAsync();

            string? scopedSite = CurrentUser.ScopedSite;
            string siteJoin = string.IsNullOrWhiteSpace(scopedSite)
                ? string.Empty
                : " INNER JOIN dbo.Assets_Master M ON L.SW_No = M.SW_No AND (M.IsDeleted IS NULL OR M.IsDeleted = 0) AND M.Site = @ScopedSite";

            string sql = $@"
SELECT L.*, 0 AS Is_Authorized
FROM dbo.Asset_Usb_Logs L
LEFT JOIN dbo.Authorized_Usb_Devices A ON UPPER(LTRIM(RTRIM(L.Device_Serial))) = UPPER(LTRIM(RTRIM(A.Device_Serial))){siteJoin}
WHERE L.SW_No = @SwNo
  AND A.ID IS NULL -- 仅查非受信私人移动存储
  AND (L.Last_Connected >= DATEADD(day, -@days, GETDATE()) OR L.First_Connected >= DATEADD(day, -@days, GETDATE()))
ORDER BY ISNULL(L.Last_Connected, L.First_Connected) DESC";

            var ps = new List<SqlParameter>
            {
                new("@SwNo", swNo.Trim()),
                new("@days", days)
            };
            if (!string.IsNullOrWhiteSpace(scopedSite)) ps.Add(new SqlParameter("@ScopedSite", scopedSite));

            var rawRisky = await SqlHelper.ExecuteReaderAsync(sql, MapUsbRow, ps.ToArray());

            // 剔除键鼠/集线器/音频/蓝牙接收器等非存储类外设噪声，降低离职核查误报
            static bool IsPeripheralNoise(UsbHistoryRecord r)
            {
                string n = (r.DeviceName ?? string.Empty).ToLowerInvariant();
                return n.Contains("mouse") || n.Contains("keyboard") || n.Contains("hid ") ||
                       n.Contains("hub") || n.Contains("webcam") || n.Contains("camera") ||
                       n.Contains("audio") || n.Contains("headset") || n.Contains("bluetooth") ||
                       n.Contains("receiver") || n.Contains("printer");
            }

            var risky = rawRisky.Where(r => !IsPeripheralNoise(r)).ToList();
            assessment.RiskyDevices = risky;
            assessment.UncontrolledUsbCount = risky.Count;
            assessment.HasRecentUncontrolledUsb = risky.Count > 0;
            return assessment;
        }

        /// <summary>
        /// 获取所有企业受信受控 U 盘白名单列表
        /// </summary>
        public async Task<List<AuthorizedUsbDevice>> GetAuthorizedUsbDevicesAsync()
        {
            await EnsureSchemaAsync();
            string sql = "SELECT * FROM dbo.Authorized_Usb_Devices ORDER BY ID DESC";
            return await SqlHelper.ExecuteReaderAsync(sql, reader => new AuthorizedUsbDevice
            {
                Id = Convert.ToInt32(reader["ID"]),
                DeviceSerial = reader["Device_Serial"]?.ToString() ?? string.Empty,
                DeviceName = reader["Device_Name"]?.ToString() ?? string.Empty,
                Capacity = reader["Capacity"]?.ToString() ?? string.Empty,
                AssignedTo = reader["Assigned_To"]?.ToString() ?? string.Empty,
                Department = reader["Department"]?.ToString() ?? string.Empty,
                SecurityLevel = reader["Security_Level"]?.ToString() ?? "受控读写",
                Operator = reader["Operator"]?.ToString() ?? string.Empty,
                Remark = reader["Remark"]?.ToString() ?? string.Empty,
                CreatedAt = Convert.ToDateTime(reader["Created_At"])
            });
        }

        /// <summary>
        /// 登记或更新企业受信受控 U 盘
        /// </summary>
        public async Task<bool> SaveAuthorizedUsbDeviceAsync(AuthorizedUsbDevice device, string operatorName)
        {
            CurrentUser.EnsureAdmin("维护企业受信移动存储白名单");
            if (device == null || string.IsNullOrWhiteSpace(device.DeviceSerial)) return false;
            await EnsureSchemaAsync();

            string sql = @"
IF EXISTS (SELECT 1 FROM dbo.Authorized_Usb_Devices WHERE Device_Serial = @serial)
BEGIN
    UPDATE dbo.Authorized_Usb_Devices
    SET Device_Name = @name, Capacity = @cap, Assigned_To = @owner, Department = @dept,
        Security_Level = @sec, Operator = @op, Remark = @remark
    WHERE Device_Serial = @serial;
END
ELSE
BEGIN
    INSERT INTO dbo.Authorized_Usb_Devices
    (Device_Serial, Device_Name, Capacity, Assigned_To, Department, Security_Level, Operator, Remark, Created_At)
    VALUES
    (@serial, @name, @cap, @owner, @dept, @sec, @op, @remark, GETDATE());
END";

            var parameters = new SqlParameter[]
            {
                new SqlParameter("@serial", device.DeviceSerial.Trim()),
                new SqlParameter("@name", device.DeviceName.Trim()),
                new SqlParameter("@cap", device.Capacity ?? string.Empty),
                new SqlParameter("@owner", device.AssignedTo ?? string.Empty),
                new SqlParameter("@dept", device.Department ?? string.Empty),
                new SqlParameter("@sec", device.SecurityLevel ?? "受控读写"),
                new SqlParameter("@op", operatorName ?? "Admin"),
                new SqlParameter("@remark", device.Remark ?? string.Empty)
            };

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, parameters);
            return rows > 0;
        }

        /// <summary>
        /// 删除指定受信 U 盘
        /// </summary>
        public async Task<bool> DeleteAuthorizedUsbDeviceAsync(int id)
        {
            CurrentUser.EnsureAdmin("移除企业受信移动存储白名单");
            await EnsureSchemaAsync();
            string sql = "DELETE FROM dbo.Authorized_Usb_Devices WHERE ID = @id";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@id", id));
            return rows > 0;
        }

        /// <summary>
        /// 全网移动存储安全态势 KPI 统计指标计算
        /// </summary>
        public async Task<UsbAuditStats> GetUsbAuditStatsAsync()
        {
            await EnsureSchemaAsync();
            var stats = new UsbAuditStats();
            try
            {
                string? scopedSite = CurrentUser.ScopedSite;
                string siteJoin = string.IsNullOrWhiteSpace(scopedSite)
                    ? string.Empty
                    : " INNER JOIN dbo.Assets_Master M ON L.SW_No = M.SW_No AND (M.IsDeleted IS NULL OR M.IsDeleted = 0) AND M.Site = @ScopedSite";
                var siteParams = string.IsNullOrWhiteSpace(scopedSite)
                    ? Array.Empty<SqlParameter>()
                    : new[] { new SqlParameter("@ScopedSite", scopedSite) };

                string sql = $@"
SELECT 
    COUNT(1) AS TotalLogs,
    COUNT(DISTINCT L.Device_Serial) AS TotalDevices,
    COUNT(DISTINCT L.SW_No) AS TotalHosts,
    SUM(CASE WHEN A.ID IS NULL THEN 1 ELSE 0 END) AS UnauthorizedCount,
    SUM(CASE WHEN L.Last_Connected >= DATEADD(hour, -24, GETDATE()) THEN 1 ELSE 0 END) AS RecentActiveCount
FROM dbo.Asset_Usb_Logs L
LEFT JOIN dbo.Authorized_Usb_Devices A ON UPPER(LTRIM(RTRIM(L.Device_Serial))) = UPPER(LTRIM(RTRIM(A.Device_Serial))){siteJoin}";

                var dt = await SqlHelper.ExecuteTableAsync(sql, siteParams);
                if (dt.Rows.Count > 0)
                {
                    var r = dt.Rows[0];
                    stats.TotalRecords = r["TotalLogs"] != DBNull.Value ? Convert.ToInt32(r["TotalLogs"]) : 0;
                    stats.TotalDevices = r["TotalDevices"] != DBNull.Value ? Convert.ToInt32(r["TotalDevices"]) : 0;
                    stats.TotalHosts = r["TotalHosts"] != DBNull.Value ? Convert.ToInt32(r["TotalHosts"]) : 0;
                    stats.UnauthorizedCount = r["UnauthorizedCount"] != DBNull.Value ? Convert.ToInt32(r["UnauthorizedCount"]) : 0;
                    stats.RecentActiveCount = r["RecentActiveCount"] != DBNull.Value ? Convert.ToInt32(r["RecentActiveCount"]) : 0;
                }

                string sqlAuth = "SELECT COUNT(1) FROM dbo.Authorized_Usb_Devices";
                var authObj = await SqlHelper.ExecuteScalarAsync(sqlAuth);
                stats.AuthorizedWhitelistCount = authObj != null && authObj != DBNull.Value ? Convert.ToInt32(authObj) : 0;

                string sqlLarge = $@"
SELECT COUNT(1) FROM dbo.Asset_Usb_Logs L{siteJoin}
WHERE LOWER(L.Device_Name) LIKE '%hard drive%' OR LOWER(L.Device_Name) LIKE '%hdd%' OR LOWER(L.Device_Name) LIKE '%ssd%'
   OR LOWER(L.Device_Name) LIKE '%seagate%' OR LOWER(L.Device_Name) LIKE '%western digital%' OR LOWER(L.Device_Name) LIKE '%wd %'
   OR LOWER(L.Device_Name) LIKE '%elements%' OR LOWER(L.Device_Name) LIKE '%backup plus%' OR LOWER(L.Device_Name) LIKE '%passport%'
   OR LOWER(L.Device_Name) LIKE '%toshiba%' OR LOWER(L.Device_Name) LIKE '%portable%'";
                var largeParams = string.IsNullOrWhiteSpace(scopedSite)
                    ? Array.Empty<SqlParameter>()
                    : new[] { new SqlParameter("@ScopedSite", scopedSite) };
                var largeObj = await SqlHelper.ExecuteScalarAsync(sqlLarge, largeParams);
                stats.LargeDriveCount = largeObj != null && largeObj != DBNull.Value ? Convert.ToInt32(largeObj) : 0;
            }
            catch (Exception ex)
            {
                AppLogger.Error("UsbRepository.GetUsbAuditStatsAsync 异常", ex);
            }
            return stats;
        }

        /// <summary>
        /// 查询全网移动存储合规与取证审计明细列表（支持全文检索与分类筛选）
        /// </summary>
        public async Task<List<UsbAuditRecord>> GetAllUsbAuditRecordsAsync(string? keyword = null, string? filterCategory = null)
        {
            await EnsureSchemaAsync();
            string sql = @"
SELECT L.*,
       M.Owner_Chinese_Name AS OwnerName, M.Department, M.Site, M.IP_Address AS IPAddress, M.Status AS AssetStatus,
       CASE WHEN A.ID IS NOT NULL THEN 1 ELSE 0 END AS Is_Authorized
FROM dbo.Asset_Usb_Logs L
LEFT JOIN dbo.Assets_Master M ON L.SW_No = M.SW_No AND (M.IsDeleted IS NULL OR M.IsDeleted = 0)
LEFT JOIN dbo.Authorized_Usb_Devices A ON UPPER(LTRIM(RTRIM(L.Device_Serial))) = UPPER(LTRIM(RTRIM(A.Device_Serial)))
WHERE 1=1 ";

            var parameters = new List<SqlParameter>();
            string? scopedSite = CurrentUser.ScopedSite;
            if (!string.IsNullOrWhiteSpace(scopedSite))
            {
                sql += " AND M.Site = @ScopedSite";
                parameters.Add(new SqlParameter("@ScopedSite", scopedSite));
            }
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                sql += @" AND (
                    L.SW_No LIKE @kw OR 
                    L.Host_Name LIKE @kw OR 
                    L.Device_Name LIKE @kw OR 
                    L.Device_Serial LIKE @kw OR 
                    M.Owner_Chinese_Name LIKE @kw OR 
                    M.Department LIKE @kw OR
                    M.IP_Address LIKE @kw
                )";
                parameters.Add(new SqlParameter("@kw", $"%{keyword.Trim()}%"));
            }

            sql += " ORDER BY ISNULL(L.Last_Connected, L.First_Connected) DESC, L.Log_ID DESC";

            var rows = await SqlHelper.ExecuteReaderAsync(sql, reader =>
            {
                return new UsbAuditRecord
                {
                    LogId = Convert.ToInt32(reader["Log_ID"]),
                    SwNo = reader["SW_No"]?.ToString() ?? string.Empty,
                    HostName = reader["Host_Name"]?.ToString() ?? string.Empty,
                    DeviceName = reader["Device_Name"]?.ToString() ?? string.Empty,
                    DeviceSerial = reader["Device_Serial"]?.ToString() ?? string.Empty,
                    VendorId = reader["Vendor_ID"]?.ToString() ?? string.Empty,
                    DriveLetter = reader["Drive_Letter"]?.ToString() ?? string.Empty,
                    VolumeLabel = reader["Volume_Label"]?.ToString() ?? string.Empty,
                    FirstConnected = reader["First_Connected"] != DBNull.Value ? Convert.ToDateTime(reader["First_Connected"]) : null,
                    LastConnected = reader["Last_Connected"] != DBNull.Value ? Convert.ToDateTime(reader["Last_Connected"]) : null,
                    LastUser = reader["Last_User"]?.ToString() ?? string.Empty,
                    IsAuthorized = reader["Is_Authorized"] != DBNull.Value && Convert.ToInt32(reader["Is_Authorized"]) == 1,
                    OwnerName = reader["OwnerName"]?.ToString() ?? string.Empty,
                    Department = reader["Department"]?.ToString() ?? string.Empty,
                    Site = reader["Site"]?.ToString() ?? string.Empty,
                    IpAddress = reader["IPAddress"]?.ToString() ?? string.Empty,
                    AssetStatus = reader["AssetStatus"]?.ToString() ?? string.Empty
                };
            }, parameters.ToArray());

            if (string.Equals(filterCategory, "unauthorized", StringComparison.OrdinalIgnoreCase))
            {
                rows = rows.Where(r => !r.IsAuthorized).ToList();
            }
            else if (string.Equals(filterCategory, "largeDrive", StringComparison.OrdinalIgnoreCase))
            {
                rows = rows.Where(r => r.IsLargeExternalDrive).ToList();
            }
            else if (string.Equals(filterCategory, "recentActive", StringComparison.OrdinalIgnoreCase))
            {
                rows = rows.Where(r => r.IsRecentlyConnected).ToList();
            }
            else if (string.Equals(filterCategory, "authorized", StringComparison.OrdinalIgnoreCase))
            {
                rows = rows.Where(r => r.IsAuthorized).ToList();
            }
            else if (string.Equals(filterCategory, "storageOnly", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(filterCategory, "suppressNoise", StringComparison.OrdinalIgnoreCase))
            {
                rows = rows.Where(r => !r.IsPeripheralNoise).ToList();
            }

            return rows;
        }

        private static UsbHistoryRecord MapUsbRow(SqlDataReader reader)
        {
            return new UsbHistoryRecord
            {
                LogId = Convert.ToInt32(reader["Log_ID"]),
                SwNo = reader["SW_No"]?.ToString() ?? string.Empty,
                HostName = reader["Host_Name"]?.ToString() ?? string.Empty,
                DeviceName = reader["Device_Name"]?.ToString() ?? string.Empty,
                DeviceSerial = reader["Device_Serial"]?.ToString() ?? string.Empty,
                VendorId = reader["Vendor_ID"]?.ToString() ?? string.Empty,
                DriveLetter = reader["Drive_Letter"]?.ToString() ?? string.Empty,
                VolumeLabel = reader["Volume_Label"]?.ToString() ?? string.Empty,
                FirstConnected = reader["First_Connected"] != DBNull.Value ? Convert.ToDateTime(reader["First_Connected"]) : null,
                LastConnected = reader["Last_Connected"] != DBNull.Value ? Convert.ToDateTime(reader["Last_Connected"]) : null,
                LastUser = reader["Last_User"]?.ToString() ?? string.Empty,
                IsAuthorized = reader["Is_Authorized"] != DBNull.Value && Convert.ToInt32(reader["Is_Authorized"]) == 1
            };
        }
    }
}
