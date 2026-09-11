using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// 资产软件清单与合规安全审计数据访问层（Assets_Software 与 Software_Policies 表）
    /// 涵盖资产已装软件同步、全网软件聚合与穿透反查、多维版本下钻、商用授权席位合规、高危违规黑名单审计
    /// </summary>
    public class SoftwareRepository
    {
        /// <summary>
        /// 自动确保策略规则表 Software_Policies 存在，并注入常用企业安全黑名单与商业授权初始种子
        /// </summary>
        public async Task<bool> EnsureSoftwarePolicyTableAsync()
        {
            try
            {
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Software_Policies') IS NULL
                    BEGIN
                        CREATE TABLE Software_Policies (
                            Policy_Id INT IDENTITY(1,1) PRIMARY KEY,
                            Software_Pattern NVARCHAR(255) NOT NULL,
                            Policy_Type NVARCHAR(50) NOT NULL, -- 'Blacklist' or 'License'
                            Max_Seats INT NOT NULL DEFAULT 0,
                            Risk_Level NVARCHAR(50) NOT NULL DEFAULT '高危',
                            Remark NVARCHAR(500) NULL,
                            Created_At DATETIME NOT NULL DEFAULT GETDATE(),
                            Updated_At DATETIME NOT NULL DEFAULT GETDATE()
                        );
                        CREATE INDEX IX_Software_Policies_Pattern ON Software_Policies(Software_Pattern);
                        CREATE INDEX IX_Software_Policies_Type ON Software_Policies(Policy_Type);

                        -- 插入常用高危/违规软件黑名单种子
                        INSERT INTO Software_Policies (Software_Pattern, Policy_Type, Risk_Level, Remark) VALUES
                        (N'向日葵', N'Blacklist', N'高危', N'未经审批的外部远程控制工具，存在网络穿透安全隐患'),
                        (N'ToDesk', N'Blacklist', N'高危', N'未经审批的外部远程接入软件'),
                        (N'TeamViewer', N'Blacklist', N'高危', N'商业远程协助工具，未经授权使用可能引发法务合规风险'),
                        (N'AnyDesk', N'Blacklist', N'高危', N'外部远程桌面工具'),
                        (N'迅雷', N'Blacklist', N'中危', N'P2P加速下载工具，大量占用局域网带宽'),
                        (N'BitComet', N'Blacklist', N'中危', N'BT/P2P种子下载工具'),
                        (N'比特彗星', N'Blacklist', N'中危', N'BT/P2P种子下载工具'),
                        (N'KMS', N'Blacklist', N'高危', N'非法激活与破解工具，常伴随木马后门病毒'),
                        (N'百度网盘', N'Blacklist', N'提示', N'个人云盘同步，存在商业机密与源码外泄风险'),
                        (N'鲁大师', N'Blacklist', N'提示', N'附带大量弹窗推广与驻留自启动服务');

                        -- 插入常用商业软件正版授权席位种子
                        INSERT INTO Software_Policies (Software_Pattern, Policy_Type, Max_Seats, Risk_Level, Remark) VALUES
                        (N'Office', N'License', 100, N'提示', N'Microsoft Office 办公套件企业批量授权'),
                        (N'Microsoft 365', N'License', 80, N'提示', N'M365 商业订阅授权席位'),
                        (N'AutoCAD', N'License', 20, N'提示', N'Autodesk 工业制图专业正版授权'),
                        (N'Project', N'License', 15, N'提示', N'Microsoft Project 项目管理软件'),
                        (N'Visio', N'License', 15, N'提示', N'Microsoft Visio 专业图表绘制软件');
                    END");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("初始化软件策略表失败：" + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 同步单台资产的软件清单（事务原子全量覆盖）：
        /// 先删除旧软件记录，再批量写入最新清点记录，确保卸载与新增软件 100% 准确同步且无脏数据残留。
        /// </summary>
        public async Task<bool> SyncSoftwareAsync(string swNo, IEnumerable<SoftwareInfo>? softwareList)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return false;

            List<(string Sql, SqlParameter[] Parameters)> commands = new();
            commands.Add(("DELETE FROM Assets_Software WHERE SW_No = @swNo",
                new[] { new SqlParameter("@swNo", swNo) }));

            if (softwareList != null)
            {
                foreach (var s in softwareList)
                {
                    if (string.IsNullOrWhiteSpace(s.DisplayName)) continue;

                    commands.Add((@"INSERT INTO Assets_Software (SW_No, Display_Name, Display_Version, Publisher, Install_Date, Install_Location, Collected_At)
                                     VALUES (@swNo, @name, @version, @publisher, @installDate, @installLocation, GETDATE())",
                        new[]
                        {
                            new SqlParameter("@swNo", swNo),
                            new SqlParameter("@name", s.DisplayName.Trim()),
                            new SqlParameter("@version", s.DisplayVersion ?? string.Empty),
                            new SqlParameter("@publisher", s.Publisher ?? string.Empty),
                            new SqlParameter("@installDate", s.InstallDate ?? string.Empty),
                            new SqlParameter("@installLocation", s.InstallLocation ?? string.Empty)
                        }));
                }
            }

            try
            {
                await SqlHelper.ExecuteInTransactionAsync(commands.ToArray());
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"同步软件清单失败 [{swNo}]：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 查询某资产的已入库软件清单（含版本、厂商、安装日期、安装路径与采集时间）
        /// </summary>
        public async Task<List<SoftwareInfo>> GetSoftwareBySwNoAsync(string swNo)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return new List<SoftwareInfo>();

            DataTable dt = await SqlHelper.ExecuteTableAsync(
                @"SELECT Display_Name, Display_Version, Publisher, Install_Date, Install_Location, 
                         CONVERT(VARCHAR(19), Collected_At, 120) AS Collected_At
                  FROM Assets_Software
                  WHERE SW_No = @swNo
                  ORDER BY Display_Name",
                new SqlParameter("@swNo", swNo));

            List<SoftwareInfo> list = new List<SoftwareInfo>();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new SoftwareInfo
                {
                    DisplayName = row["Display_Name"]?.ToString() ?? string.Empty,
                    DisplayVersion = row["Display_Version"]?.ToString() ?? string.Empty,
                    Publisher = row["Publisher"]?.ToString() ?? string.Empty,
                    InstallDate = row["Install_Date"]?.ToString() ?? string.Empty,
                    InstallLocation = row["Install_Location"]?.ToString() ?? string.Empty,
                    CollectedAt = row["Collected_At"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }

        /// <summary>
        /// 全网已装软件聚合汇总（按软件名称聚合，统计全网安装终端台数、代表版本、发布商及最新采集时间）
        /// 支持按厂区和部门多维联动筛选，自动排除软删除资产。
        /// </summary>
        public async Task<List<GlobalSoftwareSummary>> GetGlobalSoftwareSummaryFilteredAsync(string? keyword = null, string? site = null, string? dept = null)
        {
            string kw = (keyword ?? string.Empty).Trim();
            string sSite = (site ?? string.Empty).Trim();
            string sDept = (dept ?? string.Empty).Trim();

            if (sSite == "全部" || sSite == "全部厂区") sSite = string.Empty;
            if (sDept == "全部" || sDept == "全部部门") sDept = string.Empty;

            string sql = @"
                SELECT 
                    s.Display_Name,
                    MAX(ISNULL(s.Publisher, '')) AS Publisher,
                    COUNT(DISTINCT s.SW_No) AS InstallCount,
                    MAX(ISNULL(s.Display_Version, '')) AS SampleVersion,
                    ISNULL(CONVERT(VARCHAR(19), MAX(s.Collected_At), 120), '') AS LatestCollectedAt
                FROM Assets_Software s
                INNER JOIN Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                WHERE (@keyword = '' OR s.Display_Name LIKE '%' + @keyword + '%' OR s.Publisher LIKE '%' + @keyword + '%')
                  AND (@site = '' OR m.Site = @site)
                  AND (@dept = '' OR m.Department = @dept)
                GROUP BY s.Display_Name
                ORDER BY COUNT(DISTINCT s.SW_No) DESC, s.Display_Name ASC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@keyword", kw),
                new SqlParameter("@site", sSite),
                new SqlParameter("@dept", sDept));

            List<GlobalSoftwareSummary> list = new List<GlobalSoftwareSummary>();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new GlobalSoftwareSummary
                {
                    DisplayName = row["Display_Name"]?.ToString() ?? string.Empty,
                    Publisher = row["Publisher"]?.ToString() ?? string.Empty,
                    InstallCount = row["InstallCount"] is int c ? c : Convert.ToInt32(row["InstallCount"]),
                    SampleVersion = row["SampleVersion"]?.ToString() ?? string.Empty,
                    LatestCollectedAt = row["LatestCollectedAt"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }

        public Task<List<GlobalSoftwareSummary>> GetGlobalSoftwareSummaryAsync(string? keyword = null)
            => GetGlobalSoftwareSummaryFilteredAsync(keyword, null, null);

        /// <summary>
        /// 全网软件穿透查询：获取安装了指定软件的所有资产列表（关联主机名、使用人、部门、厂区、安装日期等）
        /// 支持厂区和部门多维联动筛选，自动排除软删除资产。
        /// </summary>
        public async Task<List<SoftwareInstalledAsset>> GetAssetsBySoftwareNameAsync(string softwareName, string? site = null, string? dept = null)
        {
            if (string.IsNullOrWhiteSpace(softwareName)) return new List<SoftwareInstalledAsset>();

            string sSite = (site ?? string.Empty).Trim();
            string sDept = (dept ?? string.Empty).Trim();
            if (sSite == "全部" || sSite == "全部厂区") sSite = string.Empty;
            if (sDept == "全部" || sDept == "全部部门") sDept = string.Empty;

            string sql = @"
                SELECT 
                    m.SW_No,
                    ISNULL(m.Asset_Name, '') AS Asset_Name,
                    ISNULL(m.Owner_Chinese_Name, '') AS Owner_Chinese_Name,
                    ISNULL(m.Department, '') AS Department,
                    ISNULL(m.Site, '') AS Site,
                    ISNULL(m.IP_Address, '') AS IP_Address,
                    ISNULL(m.Host_Name, '') AS Host_Name,
                    ISNULL(s.Display_Version, '') AS Display_Version,
                    ISNULL(s.Install_Date, '') AS Install_Date,
                    ISNULL(s.Install_Location, '') AS Install_Location,
                    ISNULL(CONVERT(VARCHAR(19), s.Collected_At, 120), '') AS Collected_At
                FROM Assets_Software s
                INNER JOIN Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                WHERE s.Display_Name = @softwareName
                  AND (@site = '' OR m.Site = @site)
                  AND (@dept = '' OR m.Department = @dept)
                ORDER BY m.SW_No ASC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@softwareName", softwareName),
                new SqlParameter("@site", sSite),
                new SqlParameter("@dept", sDept));

            List<SoftwareInstalledAsset> list = new List<SoftwareInstalledAsset>();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new SoftwareInstalledAsset
                {
                    SwNo = row["SW_No"]?.ToString() ?? string.Empty,
                    AssetName = row["Asset_Name"]?.ToString() ?? string.Empty,
                    OwnerName = row["Owner_Chinese_Name"]?.ToString() ?? string.Empty,
                    Department = row["Department"]?.ToString() ?? string.Empty,
                    Site = row["Site"]?.ToString() ?? string.Empty,
                    IPAddress = row["IP_Address"]?.ToString() ?? string.Empty,
                    HostName = row["Host_Name"]?.ToString() ?? string.Empty,
                    DisplayVersion = row["Display_Version"]?.ToString() ?? string.Empty,
                    InstallDate = row["Install_Date"]?.ToString() ?? string.Empty,
                    InstallLocation = row["Install_Location"]?.ToString() ?? string.Empty,
                    CollectedAt = row["Collected_At"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }

        /// <summary>
        /// 软件版本分布下钻统计（Version Breakdown）：
        /// 分析指定软件在全网安装的具体版本占比情况（如 Chrome 128.0、121.0 各占几台及百分比）
        /// </summary>
        public async Task<List<SoftwareVersionDistribution>> GetSoftwareVersionDistributionAsync(string softwareName, string? site = null, string? dept = null)
        {
            if (string.IsNullOrWhiteSpace(softwareName)) return new List<SoftwareVersionDistribution>();

            string sSite = (site ?? string.Empty).Trim();
            string sDept = (dept ?? string.Empty).Trim();
            if (sSite == "全部" || sSite == "全部厂区") sSite = string.Empty;
            if (sDept == "全部" || sDept == "全部部门") sDept = string.Empty;

            string sql = @"
                SELECT 
                    CASE WHEN ISNULL(LTRIM(RTRIM(s.Display_Version)), '') = '' THEN '未知版本' ELSE LTRIM(RTRIM(s.Display_Version)) END AS Ver,
                    COUNT(DISTINCT s.SW_No) AS Cnt
                FROM Assets_Software s
                INNER JOIN Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                WHERE s.Display_Name = @softwareName
                  AND (@site = '' OR m.Site = @site)
                  AND (@dept = '' OR m.Department = @dept)
                GROUP BY CASE WHEN ISNULL(LTRIM(RTRIM(s.Display_Version)), '') = '' THEN '未知版本' ELSE LTRIM(RTRIM(s.Display_Version)) END
                ORDER BY COUNT(DISTINCT s.SW_No) DESC, Ver ASC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@softwareName", softwareName),
                new SqlParameter("@site", sSite),
                new SqlParameter("@dept", sDept));

            List<SoftwareVersionDistribution> list = new();
            if (dt == null || dt.Rows.Count == 0) return list;

            int total = 0;
            foreach (DataRow row in dt.Rows)
            {
                total += Convert.ToInt32(row["Cnt"]);
            }

            foreach (DataRow row in dt.Rows)
            {
                int cnt = Convert.ToInt32(row["Cnt"]);
                double pct = total > 0 ? (double)cnt / total * 100.0 : 0;
                list.Add(new SoftwareVersionDistribution
                {
                    Version = row["Ver"]?.ToString() ?? "未知版本",
                    Count = cnt,
                    Percentage = pct
                });
            }
            return list;
        }

        /// <summary>
        /// 批量查询所有资产已安装软件（按 SW_No 分组字典返回），供企业报表导出高速动态匹配（如 Office/Project/Visio 等），
        /// 仅需单次 SQL 往返，杜绝 N+1 查询瓶颈。
        /// </summary>
        public async Task<Dictionary<string, List<string>>> GetAllSoftwareGroupedBySwNoAsync()
        {
            var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            DataTable dt = await SqlHelper.ExecuteTableAsync(
                @"SELECT SW_No, Display_Name FROM Assets_Software WHERE SW_No IS NOT NULL AND Display_Name IS NOT NULL");

            if (dt == null) return map;

            foreach (DataRow row in dt.Rows)
            {
                string swNo = row["SW_No"]?.ToString() ?? string.Empty;
                string name = row["Display_Name"]?.ToString() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(swNo) || string.IsNullOrWhiteSpace(name)) continue;

                if (!map.TryGetValue(swNo, out var swList))
                {
                    swList = new List<string>();
                    map[swNo] = swList;
                }
                swList.Add(name);
            }
            return map;
        }

        #region 软件策略规则与正版授权/黑名单管理 (Software_Policies)

        /// <summary>
        /// 获取所有管控策略规则（支持按类型筛选 Blacklist / License）
        /// </summary>
        public async Task<List<SoftwarePolicy>> GetSoftwarePoliciesAsync(string? policyType = null)
        {
            await EnsureSoftwarePolicyTableAsync();

            string type = (policyType ?? string.Empty).Trim();
            string sql = @"
                SELECT Policy_Id, Software_Pattern, Policy_Type, Max_Seats, Risk_Level, Remark, Created_At, Updated_At
                FROM Software_Policies
                WHERE (@type = '' OR Policy_Type = @type)
                ORDER BY Policy_Type ASC, Risk_Level DESC, Software_Pattern ASC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@type", type));
            List<SoftwarePolicy> list = new();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new SoftwarePolicy
                {
                    PolicyId = Convert.ToInt32(row["Policy_Id"]),
                    SoftwarePattern = row["Software_Pattern"]?.ToString() ?? string.Empty,
                    PolicyType = row["Policy_Type"]?.ToString() ?? SoftwarePolicyTypes.Blacklist,
                    MaxSeats = row["Max_Seats"] is int s ? s : Convert.ToInt32(row["Max_Seats"] ?? 0),
                    RiskLevel = row["Risk_Level"]?.ToString() ?? RiskLevels.High,
                    Remark = row["Remark"]?.ToString() ?? string.Empty,
                    CreatedAt = row["Created_At"] is DateTime cat ? cat : DateTime.Now,
                    UpdatedAt = row["Updated_At"] is DateTime uat ? uat : DateTime.Now
                });
            }
            return list;
        }

        /// <summary>
        /// 保存策略规则（新增或更新）
        /// </summary>
        public async Task<bool> SaveSoftwarePolicyAsync(SoftwarePolicy policy)
        {
            if (policy == null || string.IsNullOrWhiteSpace(policy.SoftwarePattern)) return false;
            await EnsureSoftwarePolicyTableAsync();

            if (policy.PolicyId <= 0)
            {
                string sql = @"
                    INSERT INTO Software_Policies (Software_Pattern, Policy_Type, Max_Seats, Risk_Level, Remark, Created_At, Updated_At)
                    VALUES (@pattern, @type, @seats, @risk, @remark, GETDATE(), GETDATE())";
                int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                    new SqlParameter("@pattern", policy.SoftwarePattern.Trim()),
                    new SqlParameter("@type", policy.PolicyType ?? SoftwarePolicyTypes.Blacklist),
                    new SqlParameter("@seats", policy.MaxSeats),
                    new SqlParameter("@risk", policy.RiskLevel ?? RiskLevels.High),
                    new SqlParameter("@remark", policy.Remark ?? string.Empty));
                return rows > 0;
            }
            else
            {
                string sql = @"
                    UPDATE Software_Policies 
                    SET Software_Pattern = @pattern, Policy_Type = @type, Max_Seats = @seats, Risk_Level = @risk, Remark = @remark, Updated_At = GETDATE()
                    WHERE Policy_Id = @id";
                int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                    new SqlParameter("@id", policy.PolicyId),
                    new SqlParameter("@pattern", policy.SoftwarePattern.Trim()),
                    new SqlParameter("@type", policy.PolicyType ?? SoftwarePolicyTypes.Blacklist),
                    new SqlParameter("@seats", policy.MaxSeats),
                    new SqlParameter("@risk", policy.RiskLevel ?? RiskLevels.High),
                    new SqlParameter("@remark", policy.Remark ?? string.Empty));
                return rows > 0;
            }
        }

        /// <summary>
        /// 删除指定的策略规则
        /// </summary>
        public async Task<bool> DeleteSoftwarePolicyAsync(int policyId)
        {
            await EnsureSoftwarePolicyTableAsync();
            int rows = await SqlHelper.ExecuteNonQueryAsync(
                "DELETE FROM Software_Policies WHERE Policy_Id = @id",
                new SqlParameter("@id", policyId));
            return rows > 0;
        }

        /// <summary>
        /// 快速重置/恢复默认出厂策略库
        /// </summary>
        public async Task<bool> ResetDefaultPoliciesAsync()
        {
            await EnsureSoftwarePolicyTableAsync();
            await SqlHelper.ExecuteNonQueryAsync(@"
                DELETE FROM Software_Policies;
                INSERT INTO Software_Policies (Software_Pattern, Policy_Type, Risk_Level, Remark) VALUES
                (N'向日葵', N'Blacklist', N'高危', N'未经审批的外部远程控制工具，存在网络穿透安全隐患'),
                (N'ToDesk', N'Blacklist', N'高危', N'未经审批的外部远程接入软件'),
                (N'TeamViewer', N'Blacklist', N'高危', N'商业远程协助工具，未经授权使用可能引发法务合规风险'),
                (N'AnyDesk', N'Blacklist', N'高危', N'外部远程桌面工具'),
                (N'迅雷', N'Blacklist', N'中危', N'P2P加速下载工具，大量占用局域网带宽'),
                (N'BitComet', N'Blacklist', N'中危', N'BT/P2P种子下载工具'),
                (N'比特彗星', N'Blacklist', N'中危', N'BT/P2P种子下载工具'),
                (N'KMS', N'Blacklist', N'高危', N'非法激活与破解工具，常伴随木马后门病毒'),
                (N'百度网盘', N'Blacklist', N'提示', N'个人云盘同步，存在商业机密与源码外泄风险'),
                (N'鲁大师', N'Blacklist', N'提示', N'附带大量弹窗推广与驻留自启动服务');

                INSERT INTO Software_Policies (Software_Pattern, Policy_Type, Max_Seats, Risk_Level, Remark) VALUES
                (N'Office', N'License', 100, N'提示', N'Microsoft Office 办公套件企业批量授权'),
                (N'Microsoft 365', N'License', 80, N'提示', N'M365 商业订阅授权席位'),
                (N'AutoCAD', N'License', 20, N'提示', N'Autodesk 工业制图专业正版授权'),
                (N'Project', N'License', 15, N'提示', N'Microsoft Project 项目管理软件'),
                (N'Visio', N'License', 15, N'提示', N'Microsoft Visio 专业图表绘制软件');");
            return true;
        }

        #endregion

        #region 正版商用授权（License Seats）合规追踪

        /// <summary>
        /// 获取全网正版商用授权席位合规看板数据（对标 Snipe-IT 授权席位管理）
        /// 汇总每项商业管控软件的购买席位、实装席位、剩余席位及合规状态
        /// </summary>
        public async Task<List<LicenseComplianceItem>> GetLicenseComplianceSummaryAsync()
        {
            await EnsureSoftwarePolicyTableAsync();
            var policies = await GetSoftwarePoliciesAsync(SoftwarePolicyTypes.License);
            List<LicenseComplianceItem> result = new();

            foreach (var p in policies)
            {
                string sql = @"
                    SELECT COUNT(DISTINCT s.SW_No) AS InstalledCount
                    FROM Assets_Software s
                    INNER JOIN Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                    WHERE s.Display_Name LIKE '%' + @pattern + '%'";

                DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@pattern", p.SoftwarePattern));
                int installed = 0;
                if (dt != null && dt.Rows.Count > 0)
                {
                    installed = Convert.ToInt32(dt.Rows[0]["InstalledCount"]);
                }

                result.Add(new LicenseComplianceItem
                {
                    PolicyId = p.PolicyId,
                    SoftwarePattern = p.SoftwarePattern,
                    MaxSeats = p.MaxSeats,
                    InstalledSeats = installed,
                    Remark = p.Remark
                });
            }
            return result;
        }

        #endregion

        #region 高危违规软件黑名单安全审计 (Security Audit)

        /// <summary>
        /// 查询全网命中黑名单/违规软件的全部终端清单（对标 GLPI 安全审计看板）
        /// 自动排除已软删除资产，支持关键字快速检索。
        /// </summary>
        public async Task<List<RiskSoftwareAssetItem>> GetRiskSoftwareAssetsAsync(string? keyword = null)
        {
            await EnsureSoftwarePolicyTableAsync();

            string kw = (keyword ?? string.Empty).Trim();
            string sql = @"
                SELECT 
                    m.SW_No,
                    ISNULL(m.Host_Name, '') AS Host_Name,
                    ISNULL(m.Owner_Chinese_Name, '') AS Owner_Name,
                    ISNULL(m.Department, '') AS Department,
                    ISNULL(m.Site, '') AS Site,
                    ISNULL(m.IP_Address, '') AS IP_Address,
                    s.Display_Name AS Software_Name,
                    ISNULL(s.Display_Version, '') AS Display_Version,
                    p.Risk_Level,
                    ISNULL(p.Remark, '') AS Risk_Reason,
                    ISNULL(s.Install_Date, '') AS Install_Date,
                    ISNULL(s.Install_Location, '') AS Install_Location,
                    ISNULL(CONVERT(VARCHAR(19), s.Collected_At, 120), '') AS Collected_At
                FROM Assets_Software s
                INNER JOIN Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                INNER JOIN Software_Policies p ON p.Policy_Type = 'Blacklist' AND s.Display_Name LIKE '%' + p.Software_Pattern + '%'
                WHERE (@keyword = '' 
                       OR s.Display_Name LIKE '%' + @keyword + '%' 
                       OR m.Host_Name LIKE '%' + @keyword + '%' 
                       OR m.Owner_Chinese_Name LIKE '%' + @keyword + '%' 
                       OR m.SW_No LIKE '%' + @keyword + '%'
                       OR m.IP_Address LIKE '%' + @keyword + '%')
                ORDER BY 
                    CASE p.Risk_Level WHEN '高危' THEN 1 WHEN '中危' THEN 2 ELSE 3 END ASC,
                    m.SW_No ASC, s.Display_Name ASC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@keyword", kw));
            List<RiskSoftwareAssetItem> list = new();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new RiskSoftwareAssetItem
                {
                    SwNo = row["SW_No"]?.ToString() ?? string.Empty,
                    HostName = row["Host_Name"]?.ToString() ?? string.Empty,
                    OwnerName = row["Owner_Name"]?.ToString() ?? string.Empty,
                    Department = row["Department"]?.ToString() ?? string.Empty,
                    Site = row["Site"]?.ToString() ?? string.Empty,
                    IPAddress = row["IP_Address"]?.ToString() ?? string.Empty,
                    SoftwareName = row["Software_Name"]?.ToString() ?? string.Empty,
                    DisplayVersion = row["Display_Version"]?.ToString() ?? string.Empty,
                    RiskLevel = row["Risk_Level"]?.ToString() ?? RiskLevels.High,
                    RiskReason = row["Risk_Reason"]?.ToString() ?? string.Empty,
                    InstallDate = row["Install_Date"]?.ToString() ?? string.Empty,
                    InstallLocation = row["Install_Location"]?.ToString() ?? string.Empty,
                    CollectedAt = row["Collected_At"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }

        /// <summary>
        /// 检查某台资产是否安装了企业禁止/违规软件（供主窗体抽屉快速展示安全警告）
        /// </summary>
        public async Task<List<RiskSoftwareAssetItem>> CheckRiskSoftwareForAssetAsync(string swNo)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return new List<RiskSoftwareAssetItem>();
            await EnsureSoftwarePolicyTableAsync();

            string sql = @"
                SELECT 
                    s.Display_Name AS Software_Name,
                    ISNULL(s.Display_Version, '') AS Display_Version,
                    p.Risk_Level,
                    ISNULL(p.Remark, '') AS Risk_Reason
                FROM Assets_Software s
                INNER JOIN Software_Policies p ON p.Policy_Type = 'Blacklist' AND s.Display_Name LIKE '%' + p.Software_Pattern + '%'
                WHERE s.SW_No = @swNo
                ORDER BY CASE p.Risk_Level WHEN '高危' THEN 1 WHEN '中危' THEN 2 ELSE 3 END ASC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@swNo", swNo));
            List<RiskSoftwareAssetItem> list = new();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new RiskSoftwareAssetItem
                {
                    SwNo = swNo,
                    SoftwareName = row["Software_Name"]?.ToString() ?? string.Empty,
                    DisplayVersion = row["Display_Version"]?.ToString() ?? string.Empty,
                    RiskLevel = row["Risk_Level"]?.ToString() ?? RiskLevels.High,
                    RiskReason = row["Risk_Reason"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }

        #endregion
    }
}
