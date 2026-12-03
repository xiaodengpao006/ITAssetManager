using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// 资产软件清单、归一化字典、商业授权席位流转与合规安全审计数据访问层
    /// 涵盖：
    /// 1. 资产已装软件同步（HKLM+HKCU、体积、路径、架构与变更履历自动差量生成）
    /// 2. 软件归一化与分类清洗规则库（对标 GLPI Software Dictionary，内置 50+ 款主流企业软件清洗规则）
    /// 3. 商业授权许可证主档与资产/工号席位精细流转（对标 Snipe-IT，双向比对“装了未授权”与“授权未装”）
    /// 4. 全网软件安装分布聚合与穿透反查、多维版本下钻
    /// 5. 高危违规黑名单审计（向日葵、ToDesk、KMS 等分级预警）
    /// 6. 全网系统补丁（KB/QFE）与终端安全防病毒/防火墙健康度（Assets_Hotfixes 与 Assets_Security）
    /// </summary>
    public class SoftwareRepository
    {
        // 内存缓存归一化规则，避免每次同步重复查库
        private static List<SoftwareCatalogRule>? _cachedRules = null;
        private static DateTime _rulesCacheTime = DateTime.MinValue;
        private static volatile bool _policyTableEnsured;
        private static readonly System.Threading.SemaphoreSlim _schemaLock = new(1, 1);

        /// <summary>
        /// 自动确保策略表、扩展列、补丁表、安全健康度表、变更履历表、规则库与许可证席位表完整存在
        /// </summary>
        public async Task<bool> EnsureSoftwarePolicyTableAsync()
        {
            if (_policyTableEnsured) return true;
            await _schemaLock.WaitAsync();
            try
            {
                if (_policyTableEnsured) return true;
                // 1) 软件合规策略表 (Software_Policies)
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

                // 2) 扩展 Assets_Software 表列（体积、路径、来源、架构、归一化名称、分类）
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Assets_Software') IS NOT NULL
                    BEGIN
                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Assets_Software') AND name = 'Estimated_Size_MB')
                            ALTER TABLE Assets_Software ADD Estimated_Size_MB DECIMAL(10,2) NULL;
                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Assets_Software') AND name = 'Install_Location')
                            ALTER TABLE Assets_Software ADD Install_Location NVARCHAR(500) NULL;
                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Assets_Software') AND name = 'Install_Source')
                            ALTER TABLE Assets_Software ADD Install_Source NVARCHAR(50) NULL DEFAULT 'HKLM';
                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Assets_Software') AND name = 'Architecture')
                            ALTER TABLE Assets_Software ADD Architecture NVARCHAR(20) NULL DEFAULT 'x64';
                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Assets_Software') AND name = 'Canonical_Name')
                            ALTER TABLE Assets_Software ADD Canonical_Name NVARCHAR(255) NULL;
                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Assets_Software') AND name = 'Category')
                            ALTER TABLE Assets_Software ADD Category NVARCHAR(100) NULL;
                    END");

                // 3) 系统已装补丁表 (Assets_Hotfixes)
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Assets_Hotfixes') IS NULL
                    BEGIN
                        CREATE TABLE Assets_Hotfixes (
                            Hotfix_Id INT IDENTITY(1,1) PRIMARY KEY,
                            SW_No NVARCHAR(50) NOT NULL,
                            Hotfix_Code NVARCHAR(50) NOT NULL,
                            Description NVARCHAR(255) NULL,
                            Installed_On NVARCHAR(50) NULL,
                            Installed_By NVARCHAR(100) NULL,
                            Collected_At DATETIME NOT NULL DEFAULT GETDATE()
                        );
                        CREATE INDEX IX_Assets_Hotfixes_SWNo ON Assets_Hotfixes(SW_No);
                        CREATE INDEX IX_Assets_Hotfixes_Code ON Assets_Hotfixes(Hotfix_Code);
                    END");

                // 4) 终端防病毒与安全健康度表 (Assets_Security)
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Assets_Security') IS NULL
                    BEGIN
                        CREATE TABLE Assets_Security (
                            SW_No NVARCHAR(50) PRIMARY KEY,
                            AV_Product_Name NVARCHAR(200) NULL,
                            AV_RealTime_Protection BIT NOT NULL DEFAULT 0,
                            AV_Definitions_UpToDate BIT NOT NULL DEFAULT 0,
                            Firewall_Enabled BIT NOT NULL DEFAULT 0,
                            Last_Scan_Time DATETIME NULL,
                            Updated_At DATETIME NOT NULL DEFAULT GETDATE()
                        );
                    END");

                // 5) 全网软件变更审计流水表 (Assets_Software_History)
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Assets_Software_History') IS NULL
                    BEGIN
                        CREATE TABLE Assets_Software_History (
                            History_Id BIGINT IDENTITY(1,1) PRIMARY KEY,
                            SW_No NVARCHAR(50) NOT NULL,
                            Software_Name NVARCHAR(255) NOT NULL,
                            Software_Version NVARCHAR(100) NULL,
                            Action_Type NVARCHAR(20) NOT NULL, -- 'INSTALL' or 'UNINSTALL'
                            Publisher NVARCHAR(255) NULL,
                            Detected_At DATETIME NOT NULL DEFAULT GETDATE()
                        );
                        CREATE INDEX IX_Assets_Software_History_SWNo ON Assets_Software_History(SW_No);
                        CREATE INDEX IX_Assets_Software_History_Date ON Assets_Software_History(Detected_At DESC);
                    END");

                // 6) 软件归一化规则库 (Software_Catalog_Rules)
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Software_Catalog_Rules') IS NULL
                    BEGIN
                        CREATE TABLE Software_Catalog_Rules (
                            Rule_Id INT IDENTITY(1,1) PRIMARY KEY,
                            Match_Pattern NVARCHAR(255) NOT NULL,
                            Canonical_Name NVARCHAR(255) NOT NULL,
                            Category NVARCHAR(100) NOT NULL,
                            Default_Publisher NVARCHAR(255) NULL,
                            Is_Active BIT NOT NULL DEFAULT 1,
                            Created_At DATETIME NOT NULL DEFAULT GETDATE()
                        );
                        CREATE INDEX IX_Software_Catalog_Rules_Pattern ON Software_Catalog_Rules(Match_Pattern);
                    END");

                // 自动预置 50+ 款主流企业软件归一化与分类清洗规则
                string checkRulesSql = "SELECT COUNT(*) FROM Software_Catalog_Rules";
                int ruleCount = Convert.ToInt32(await SqlHelper.ExecuteScalarAsync(checkRulesSql));
                if (ruleCount == 0)
                {
                    await SeedCatalogRulesAsync();
                }

                // 7) 商业许可证主档 (Software_Licenses)
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Software_Licenses') IS NULL
                    BEGIN
                        CREATE TABLE Software_Licenses (
                            License_Id INT IDENTITY(1,1) PRIMARY KEY,
                            Software_Name NVARCHAR(255) NOT NULL,
                            Publisher NVARCHAR(255) NULL,
                            License_Type NVARCHAR(100) NOT NULL DEFAULT N'单机绑定 (Per Device)',
                            Total_Seats INT NOT NULL DEFAULT 1,
                            Purchase_Cost DECIMAL(18,2) NOT NULL DEFAULT 0,
                            Purchase_Date DATE NULL,
                            Expire_Date DATE NULL,
                            Supplier NVARCHAR(255) NULL,
                            Contract_No NVARCHAR(100) NULL,
                            License_Key NVARCHAR(500) NULL,
                            Remark NVARCHAR(1000) NULL,
                            Created_At DATETIME NOT NULL DEFAULT GETDATE()
                        );
                        CREATE INDEX IX_Software_Licenses_Name ON Software_Licenses(Software_Name);

                        -- 插入常用商业许可证初始示例
                        INSERT INTO Software_Licenses (Software_Name, Publisher, License_Type, Total_Seats, Purchase_Cost, Expire_Date, Supplier, Contract_No, Remark) VALUES
                        (N'Microsoft 365 商业高级版', N'Microsoft Corporation', N'按年订阅 (SaaS/Subscription)', 120, 115200.00, DATEADD(MONTH, 6, GETDATE()), N'微软授权经销商', N'MS-2026-001', N'全员 Office 365 套件及 Teams 协作订阅'),
                        (N'AutoCAD 2026 机械设计专业版', N'Autodesk', N'单机绑定 (Per Device)', 25, 175000.00, DATEADD(YEAR, 1, GETDATE()), N'欧特克中国', N'AD-2026-889', N'工程研发部机械结构制图正版授权'),
                        (N'Adobe Creative Cloud 全部应用程序', N'Adobe Systems', N'用户绑定 (Per User)', 15, 75000.00, DATEADD(MONTH, 3, GETDATE()), N'Adobe 官方合作伙伴', N'ADOBE-2026-66', N'品牌设计中心与市场部专业媒体工具套件');
                    END");

                // 8) 商业许可证席位分配表 (Software_License_Seats)
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Software_License_Seats') IS NULL
                    BEGIN
                        CREATE TABLE Software_License_Seats (
                            Seat_Id INT IDENTITY(1,1) PRIMARY KEY,
                            License_Id INT NOT NULL,
                            SW_No NVARCHAR(50) NULL,
                            User_Emp_No NVARCHAR(100) NULL,
                            Assigned_At DATETIME NOT NULL DEFAULT GETDATE(),
                            Assigned_By NVARCHAR(100) NULL,
                            Notes NVARCHAR(500) NULL
                        );
                        CREATE INDEX IX_Software_License_Seats_LicenseId ON Software_License_Seats(License_Id);
                        CREATE INDEX IX_Software_License_Seats_SWNo ON Software_License_Seats(SW_No);
                    END");

                // 7) 深信服 2026 年最新终端安全威胁库与软件归一化规则体系增量热升级
                await UpgradeSangfor2026PoliciesAsync();
                await UpgradeSangfor2026CatalogRulesAsync();

                _policyTableEnsured = true;
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("初始化软件策略与扩展数据架构失败：" + ex.Message);
                return false;
            }
            finally
            {
                _schemaLock.Release();
            }
        }

        #region 深信服 2026 年最新终端安全威胁库与软件归一化规则体系

        private static readonly (string Pattern, string PolicyType, int Seats, string Risk, string Remark)[] Sangfor2026ThreatPolicies =
        {
            // --- 1. 隐蔽远控与内网穿透隧道 (违规外联高危阻断) ---
            ("向日葵", "Blacklist", 0, "高危", "未经审批的外部远程控制工具，存在网络穿透安全隐患"),
            ("ToDesk", "Blacklist", 0, "高危", "未经审批的外部远程接入软件"),
            ("TeamViewer", "Blacklist", 0, "高危", "商业远程协助工具，未经授权使用可能引发法务合规风险"),
            ("AnyDesk", "Blacklist", 0, "高危", "外部远程桌面工具"),
            ("RustDesk", "Blacklist", 0, "高危", "【深信服2026阻断】开源私有化远程桌面工具，常用于绕过企业内网管控与合规审计"),
            ("frp", "Blacklist", 0, "高危", "【深信服2026阻断】Fast Reverse Proxy 反向代理隧道，高频勒索与渗透穿透载荷"),
            ("frpc", "Blacklist", 0, "高危", "【深信服2026阻断】FRP 内网穿透客户端组件，隐蔽外联隧道"),
            ("nps", "Blacklist", 0, "高危", "【深信服2026阻断】轻量级内网穿透反向代理客户端"),
            ("npc", "Blacklist", 0, "高危", "【深信服2026阻断】NPS 穿透代理执行程序"),
            ("ngrok", "Blacklist", 0, "高危", "【深信服2026阻断】外部内网反向代理穿透隧道"),
            ("Tailscale", "Blacklist", 0, "高危", "【深信服2026阻断】Mesh VPN 虚拟组网，违规穿透企业内网边界与隔离网段"),
            ("ZeroTier", "Blacklist", 0, "高危", "【深信服2026阻断】P2P 虚拟局域网异地组网，涉嫌违规外联"),
            ("Cloudflared", "Blacklist", 0, "高危", "【深信服2026阻断】Cloudflare Argo 隐蔽反向隧道客户端"),

            // --- 2. 勒索载荷、黑客横向渗透与凭据窃取 (深信服 EDR 勒索阻断核心) ---
            ("XMRig", "Blacklist", 0, "高危", "【深信服2026阻断】门罗币隐蔽恶意挖矿程序，耗尽系统核心计算资源"),
            ("xmrig", "Blacklist", 0, "高危", "【深信服2026阻断】恶意挖矿木马变种及矿工组件"),
            ("Mimikatz", "Blacklist", 0, "高危", "【深信服2026阻断】Windows LSASS 内存明文密码与凭据窃取攻击工具"),
            ("mimikatz", "Blacklist", 0, "高危", "【深信服2026阻断】凭据窃取攻击载荷"),
            ("Cobalt Strike", "Blacklist", 0, "高危", "【深信服2026阻断】APT 攻击与红队高危 C2 远控载荷"),
            ("Sliver", "Blacklist", 0, "高危", "【深信服2026阻断】新一代跨平台开源 C2 远控后门框架"),
            ("Havoc", "Blacklist", 0, "高危", "【深信服2026阻断】现代 C2 框架与免杀内存渗透载荷"),
            ("fscan", "Blacklist", 0, "高危", "【深信服2026阻断】内网一键自动化全网横向移动与漏洞渗透扫描器"),
            ("Goby", "Blacklist", 0, "高危", "【深信服2026阻断】网络安全实战攻击与漏洞利用框架"),
            ("Hashcat", "Blacklist", 0, "高危", "【深信服2026阻断】多线程密码哈希暴力破解攻击工具"),

            // --- 3. 非法破解激活与后门投递 (正版合规与防病毒核心) ---
            ("KMS", "Blacklist", 0, "高危", "非法激活与破解工具，常伴随木马后门病毒"),
            ("KMSAuto", "Blacklist", 0, "高危", "【深信服2026阻断】盗版非法激活工具，黑产供应链高频投毒样本"),
            ("HEU_KMS", "Blacklist", 0, "高危", "【深信服2026阻断】KMS 破解激活工具，篡改系统核心安全组件"),
            ("MAS", "Blacklist", 0, "高危", "【深信服2026阻断】Microsoft-Activation-Scripts 绕过授权激活脚本"),
            ("KMSpico", "Blacklist", 0, "高危", "【深信服2026阻断】非正规破解器，常植入远控木马与信息窃取器"),
            ("AAct", "Blacklist", 0, "高危", "【深信服2026阻断】非法激活工具"),

            // --- 4. 违规翻墙代理与暗网外联 (深信服 AC 审计核心) ---
            ("Clash", "Blacklist", 0, "高危", "【深信服2026阻断】翻墙代理客户端，常作为隐蔽外部通信通道"),
            ("Clash Verge", "Blacklist", 0, "高危", "【深信服2026阻断】现代翻墙代理客户端"),
            ("Mihomo", "Blacklist", 0, "高危", "【深信服2026阻断】Clash-Meta 翻墙代理核心引擎"),
            ("v2ray", "Blacklist", 0, "高危", "【深信服2026阻断】混淆穿透翻墙代理"),
            ("V2RayN", "Blacklist", 0, "高危", "【深信服2026阻断】翻墙网络代理客户端"),
            ("Xray", "Blacklist", 0, "高危", "【深信服2026阻断】穿透网络混淆代理客户端"),
            ("Shadowsocks", "Blacklist", 0, "高危", "【深信服2026阻断】翻墙代理工具"),
            ("Tor Browser", "Blacklist", 0, "高危", "【深信服2026阻断】暗网洋葱路由浏览器，涉及机密勒索与非法通道"),

            // --- 5. 数据防泄密 DLP 与敏感文件外发 ---
            ("百度网盘", "Blacklist", 0, "提示", "个人云盘同步，存在商业机密与源码外泄风险"),
            ("夸克网盘", "Blacklist", 0, "提示", "【深信服2026审计】个人网盘同步，存在商业秘密与研发代码外泄隐患"),
            ("阿里云盘", "Blacklist", 0, "提示", "【深信服2026审计】个人云盘未审批上传企业内部资料隐患"),
            ("Telegram", "Blacklist", 0, "中危", "【深信服2026审计】端到端加密即时通讯，逃避企业安全合规审计"),

            // --- 6. 网络抓包与嗅探 (非网络管理员机违规) ---
            ("Wireshark", "Blacklist", 0, "中危", "【深信服2026审计】局域网网络抓包嗅探工具，非网管人员终端严禁部署"),
            ("Npcap", "Blacklist", 0, "中危", "【深信服2026审计】底层网络数据包捕获驱动，存在内网流量嗅探风险"),

            // --- 7. P2P 带宽滥用与流氓弹窗捆绑 ---
            ("迅雷", "Blacklist", 0, "中危", "P2P加速下载工具，大量占用局域网带宽"),
            ("BitComet", "Blacklist", 0, "中危", "BT/P2P种子下载工具"),
            ("比特彗星", "Blacklist", 0, "中危", "BT/P2P种子下载工具"),
            ("uTorrent", "Blacklist", 0, "中危", "【深信服2026审计】P2P 种子下载工具，耗尽局域网带宽"),
            ("qBittorrent", "Blacklist", 0, "中危", "【深信服2026审计】P2P BT/磁力下载工具"),
            ("2345", "Blacklist", 0, "提示", "【深信服2026治理】2345 全家桶流氓捆绑与主页挟持软件"),
            ("鲁大师", "Blacklist", 0, "提示", "附带大量弹窗推广与驻留自启动服务"),
            ("驱动精灵", "Blacklist", 0, "提示", "【深信服2026治理】附带大量广告推广弹窗与静默后台自启")
        };

        private static readonly (string Pattern, string Canonical, string Category, string Publisher)[] Sangfor2026CatalogRules =
        {
            // --- 终端安全与桌管防护 (深信服全家桶与国产安全生态) ---
            ("(?i)(深信服|Sangfor).*(EDR|终端安全|EDR Agent|ZES)", "深信服 EDR 终端安全软件", "安全防病毒", "深信服科技"),
            ("(?i)(aTrust|深信服零信任|Sangfor aTrust)", "深信服 aTrust 零信任客户端", "安全防病毒", "深信服科技"),
            ("(?i)(EasyConnect|Sangfor.*VPN)", "深信服 EasyConnect SSL VPN", "远程接入", "深信服科技"),
            ("(?i)(火绒安全|Huorong)", "火绒安全企业版", "安全防病毒", "火绒网络安全"),
            ("(?i)(奇安信|天擎|QAX)", "奇安信天擎终端安全", "安全防病毒", "奇安信科技"),
            ("(?i)(联软|UniAccess)", "联软 UniAccess 桌面管控", "安全防病毒", "联软科技"),
            ("(?i)(天融信|Topsec)", "天融信终端威胁防御系统", "安全防病毒", "天融信科技"),
            ("(?i)(亚信安全|Trend Micro|OfficeScan)", "亚信安全信服网终端防毒", "安全防病毒", "亚信安全"),
            ("(?i)Windows Defender", "Microsoft Defender Antivirus", "安全防病毒", "Microsoft Corporation"),

            // --- 2026 现代 AI 生产力与新一代研发工具链 ---
            ("(?i)Cursor", "Cursor AI 代码编辑器", "研发工具", "Anysphere"),
            ("(?i)Trae", "Trae AI 原生 IDE", "研发工具", "ByteDance"),
            ("(?i)Apifox", "Apifox 接口设计协同平台", "研发工具", "Apifox Inc."),
            ("(?i)(Kubernetes|kubectl)", "Kubernetes CLI", "运维工具", "Cloud Native Computing Foundation"),
            ("(?i)Figma", "Figma 界面设计客户端", "设计制造", "Figma Inc."),
            ("(?i)Blender", "Blender 3D 创作套件", "设计制造", "Blender Foundation"),
            ("(?i)Altium Designer", "Altium Designer 电子PCB设计", "设计制造", "Altium"),
            ("(?i)Keyshot", "KeyShot 工业3D渲染器", "设计制造", "Luxion"),
            ("(?i)(Rust|rustc|cargo)", "Rust 编程语言工具链", "研发工具", "Rust Foundation"),
            ("(?i)Go Programming Language", "Go 语言开发环境", "研发工具", "Google LLC")
        };

        private async Task UpgradeSangfor2026PoliciesAsync()
        {
            try
            {
                foreach (var p in Sangfor2026ThreatPolicies)
                {
                    await SqlHelper.ExecuteNonQueryAsync(@"
                        IF NOT EXISTS (SELECT 1 FROM Software_Policies WHERE Software_Pattern = @pat)
                        BEGIN
                            INSERT INTO Software_Policies (Software_Pattern, Policy_Type, Max_Seats, Risk_Level, Remark, Created_At, Updated_At)
                            VALUES (@pat, @type, @seats, @risk, @remark, GETDATE(), GETDATE())
                        END",
                        new SqlParameter("@pat", p.Pattern),
                        new SqlParameter("@type", p.PolicyType),
                        new SqlParameter("@seats", p.Seats),
                        new SqlParameter("@risk", p.Risk),
                        new SqlParameter("@remark", p.Remark));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("升级深信服 2026 威胁拦截规则库失败：" + ex.Message);
            }
        }

        private async Task UpgradeSangfor2026CatalogRulesAsync()
        {
            try
            {
                foreach (var s in Sangfor2026CatalogRules)
                {
                    await SqlHelper.ExecuteNonQueryAsync(@"
                        IF NOT EXISTS (SELECT 1 FROM Software_Catalog_Rules WHERE Match_Pattern = @pat)
                        BEGIN
                            INSERT INTO Software_Catalog_Rules (Match_Pattern, Canonical_Name, Category, Default_Publisher, Is_Active)
                            VALUES (@pat, @canon, @cat, @pub, 1)
                        END",
                        new SqlParameter("@pat", s.Pattern),
                        new SqlParameter("@canon", s.Canonical),
                        new SqlParameter("@cat", s.Category),
                        new SqlParameter("@pub", s.Publisher));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("升级深信服 2026 软件归一化规则库失败：" + ex.Message);
            }
        }

        #endregion

        #region 软件归一化规则库初始化种子 (50+ 主流企业级应用)

        private async Task SeedCatalogRulesAsync()
        {
            var seedList = new (string Pattern, string Canonical, string Category, string Publisher)[]
            {
                // 办公套件
                ("(?i)(Microsoft Office|Office 16|Office 15|Office 2019|Office 2021|Office 2016|Office 365|Microsoft 365)", "Microsoft Office", "办公套件", "Microsoft Corporation"),
                ("(?i)(WPS Office|WPS文字|WPS表格|WPS演示)", "WPS Office", "办公套件", "金山办公"),
                ("(?i)Microsoft Project", "Microsoft Project", "办公套件", "Microsoft Corporation"),
                ("(?i)Microsoft Visio", "Microsoft Visio", "办公套件", "Microsoft Corporation"),
                ("(?i)(Adobe Acrobat|Acrobat Reader)", "Adobe Acrobat Reader", "办公套件", "Adobe Systems"),
                ("(?i)(Foxit.*(PDF|Reader)|福昕阅读器|福昕高级PDF编辑器)", "福昕 PDF 编辑器/阅读器", "办公套件", "福昕软件"),

                // 协同通讯
                ("(?i)(^WeChat|微信|Weixin)", "微信 (WeChat)", "即时通讯", "Tencent"),
                ("(?i)(WXWork|企业微信)", "企业微信", "协同办公", "Tencent"),
                ("(?i)(DingTalk|钉钉)", "钉钉 (DingTalk)", "协同办公", "Alibaba"),
                ("(?i)(Feishu|Lark|飞书)", "飞书 (Feishu)", "协同办公", "ByteDance"),
                ("(?i)(TencentMeeting|腾讯会议|Wemeet)", "腾讯会议", "协同办公", "Tencent"),
                ("(?i)(Zoom|Zoom Workplace)", "Zoom", "协同办公", "Zoom Video Communications"),
                ("(?i)(Teams|Microsoft Teams)", "Microsoft Teams", "协同办公", "Microsoft Corporation"),

                // Web 浏览器
                ("(?i)Google Chrome", "Google Chrome", "Web 浏览器", "Google LLC"),
                ("(?i)Microsoft Edge", "Microsoft Edge", "Web 浏览器", "Microsoft Corporation"),
                ("(?i)Mozilla Firefox", "Mozilla Firefox", "Web 浏览器", "Mozilla Foundation"),
                ("(?i)(360se|360chrome|360极速浏览器|360安全浏览器)", "360 浏览器", "Web 浏览器", "360安全科技"),

                // 研发工具
                ("(?i)(Visual Studio Code|VS Code|VSCode)", "Visual Studio Code", "研发工具", "Microsoft Corporation"),
                ("(?i)Microsoft Visual Studio (2019|2022|2017)", "Microsoft Visual Studio", "研发工具", "Microsoft Corporation"),
                ("(?i)(^Git version|Git for Windows|^Git$)", "Git", "研发工具", "The Git Development Community"),
                (@"(?i)Node\.js", "Node.js", "研发工具", "OpenJS Foundation"),
                (@"(?i)Python (3\.\d+|2\.\d+)", "Python", "研发工具", "Python Software Foundation"),
                (@"(?i)(JDK|Java\(TM\) SE Development Kit|Java SE Development Kit|OpenJDK)", "Java Development Kit (JDK)", "研发工具", "Oracle / OpenJDK"),
                ("(?i)Docker Desktop", "Docker Desktop", "研发工具", "Docker Inc."),
                ("(?i)Postman", "Postman", "研发工具", "Postman Inc."),
                ("(?i)(IntelliJ IDEA|PyCharm|WebStorm|GoLand)", "JetBrains IDE", "研发工具", "JetBrains s.r.o."),
                ("(?i)Navicat.*", "Navicat", "研发工具", "PremiumSoft"),
                ("(?i)DBeaver", "DBeaver", "研发工具", "DBeaver Corp."),
                (@"(?i)Notepad\+\+", "Notepad++", "研发工具", "Don HO"),
                ("(?i)Sublime Text", "Sublime Text", "研发工具", "Sublime HQ Pty Ltd"),

                // 设计制造
                ("(?i)(AutoCAD|Autodesk AutoCAD)", "AutoCAD", "设计制造", "Autodesk"),
                ("(?i)(SolidWorks|SOLIDWORKS)", "SolidWorks", "设计制造", "Dassault Systèmes"),
                ("(?i)Adobe Photoshop", "Adobe Photoshop", "设计制造", "Adobe Systems"),
                ("(?i)Adobe Illustrator", "Adobe Illustrator", "设计制造", "Adobe Systems"),
                ("(?i)Adobe Premiere Pro", "Adobe Premiere Pro", "设计制造", "Adobe Systems"),
                ("(?i)CorelDRAW", "CorelDRAW", "设计制造", "Corel Corporation"),

                // 系统与实用工具
                ("(?i)7-Zip", "7-Zip", "系统工具", "Igor Pavlov"),
                ("(?i)WinRAR", "WinRAR", "系统工具", "win.rar GmbH"),
                ("(?i)(Bandizip|BandiZip)", "Bandizip", "系统工具", "Bandisoft"),
                ("(?i)Everything", "Everything 快速搜索", "系统工具", "voidtools"),
                ("(?i)(Snipaste|PixPin)", "Snipaste / PixPin 截图", "实用工具", "Snipaste / PixPin"),
                ("(?i)PotPlayer", "PotPlayer 播放器", "多媒体", "Kakao Corp"),

                // 安全与运维工具
                ("(?i)火绒安全软件", "火绒安全软件", "安全防病毒", "火绒网络安全"),
                ("(?i)(360安全卫士|360杀毒)", "360 安全卫士", "安全防病毒", "360安全科技"),
                ("(?i)(向日葵|Sunlogin)", "向日葵远程控制", "远程接入", "Oray"),
                ("(?i)ToDesk", "ToDesk 远程桌面", "远程接入", "久尺网络"),
                ("(?i)TeamViewer", "TeamViewer", "远程接入", "TeamViewer Germany GmbH"),
                ("(?i)AnyDesk", "AnyDesk", "远程接入", "AnyDesk Software GmbH"),
                ("(?i)(Xshell|Xftp)", "Xshell / Xftp", "运维工具", "NetSarang Computer, Inc."),
                ("(?i)MobaXterm", "MobaXterm", "运维工具", "Mobatek"),
                ("(?i)PuTTY", "PuTTY", "运维工具", "Simon Tatham"),
                ("(?i)(Wireshark|WireShark)", "Wireshark 抓包工具", "运维工具", "Wireshark Foundation")
            };

            foreach (var s in seedList)
            {
                await SqlHelper.ExecuteNonQueryAsync(@"
                    INSERT INTO Software_Catalog_Rules (Match_Pattern, Canonical_Name, Category, Default_Publisher, Is_Active)
                    VALUES (@pat, @canon, @cat, @pub, 1)",
                    new SqlParameter("@pat", s.Pattern),
                    new SqlParameter("@canon", s.Canonical),
                    new SqlParameter("@cat", s.Category),
                    new SqlParameter("@pub", s.Publisher));
            }
        }

        #endregion

        #region 软件数据同步、归一化与变更履历自动差量

        /// <summary>
        /// 同步单台资产的软件清单：
        /// 1. 应用归一化清洗规则库自动打标 Canonical_Name 与 Category；
        /// 2. 与该主机历史软件快照差量比对，自动写入 Assets_Software_History 变更流水；
        /// 3. 事务原子覆盖写入 Assets_Software 表。
        /// </summary>
        public async Task<bool> SyncSoftwareAsync(string swNo, IEnumerable<SoftwareInfo>? softwareList)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return false;
            await EnsureSoftwarePolicyTableAsync();

            List<SoftwareCatalogRule> rules = await GetActiveCatalogRulesCachedAsync();

            var currentList = (softwareList ?? Enumerable.Empty<SoftwareInfo>())
                .Where(s => !string.IsNullOrWhiteSpace(s.DisplayName))
                .ToList();

            // 1) 归一化清洗打标
            foreach (var s in currentList)
            {
                ApplyNormalization(s, rules);
            }

            // 2) 提取旧清单比对差量生成变动日志
            try
            {
                DataTable oldDt = await SqlHelper.ExecuteTableAsync(
                    "SELECT Display_Name, Display_Version, Publisher FROM Assets_Software WHERE SW_No = @swNo",
                    new SqlParameter("@swNo", swNo));

                var oldMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (oldDt != null)
                {
                    foreach (DataRow r in oldDt.Rows)
                    {
                        string name = r["Display_Name"]?.ToString() ?? "";
                        if (!string.IsNullOrEmpty(name)) oldMap[name] = r["Display_Version"]?.ToString() ?? "";
                    }
                }

                var newMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var s in currentList)
                {
                    newMap[s.DisplayName] = s.DisplayVersion;
                }

                // 识别新装
                foreach (var s in currentList)
                {
                    if (!oldMap.ContainsKey(s.DisplayName))
                    {
                        await RecordSoftwareChangeAsync(swNo, s.DisplayName, s.DisplayVersion, "INSTALL", s.Publisher);
                    }
                }

                // 识别卸载
                if (oldDt != null)
                {
                    foreach (DataRow r in oldDt.Rows)
                    {
                        string oldName = r["Display_Name"]?.ToString() ?? "";
                        if (!string.IsNullOrEmpty(oldName) && !newMap.ContainsKey(oldName))
                        {
                            await RecordSoftwareChangeAsync(swNo, oldName, r["Display_Version"]?.ToString() ?? "", "UNINSTALL", r["Publisher"]?.ToString() ?? "");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"生成软件变更差量履历失败 [{swNo}]：" + ex.Message);
            }

            // 3) 事务原子写入 Assets_Software
            List<(string Sql, SqlParameter[] Parameters)> commands = new();
            commands.Add(("DELETE FROM Assets_Software WHERE SW_No = @swNo",
                new[] { new SqlParameter("@swNo", swNo) }));

            foreach (var s in currentList)
            {
                commands.Add((@"INSERT INTO Assets_Software 
                                (SW_No, Display_Name, Display_Version, Publisher, Install_Date, Install_Location, Estimated_Size_MB, Install_Source, Architecture, Canonical_Name, Category, Collected_At)
                                VALUES (@swNo, @name, @version, @publisher, @installDate, @installLocation, @size, @src, @arch, @canon, @cat, GETDATE())",
                    new[]
                    {
                        new SqlParameter("@swNo", swNo),
                        new SqlParameter("@name", s.DisplayName.Trim()),
                        new SqlParameter("@version", s.DisplayVersion ?? string.Empty),
                        new SqlParameter("@publisher", s.Publisher ?? string.Empty),
                        new SqlParameter("@installDate", s.InstallDate ?? string.Empty),
                        new SqlParameter("@installLocation", s.InstallLocation ?? string.Empty),
                        new SqlParameter("@size", (object?)s.EstimatedSizeMB ?? DBNull.Value),
                        new SqlParameter("@src", s.InstallSource ?? "HKLM"),
                        new SqlParameter("@arch", s.Architecture ?? "x64"),
                        new SqlParameter("@canon", string.IsNullOrEmpty(s.CanonicalName) ? s.DisplayName : s.CanonicalName),
                        new SqlParameter("@cat", string.IsNullOrEmpty(s.Category) ? "未分类" : s.Category)
                    }));
            }

            try
            {
                await SqlHelper.ExecuteInTransactionAsync(commands.ToArray());
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Warn($"同步软件清单失败 [{swNo}]", ex);
                return false;
            }
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Regex?> s_ruleRegexCache = new(StringComparer.Ordinal);

        private static Regex? GetOrCompileRuleRegex(string pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern)) return null;
            return s_ruleRegexCache.GetOrAdd(pattern, p =>
            {
                try
                {
                    return new Regex(p, RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));
                }
                catch
                {
                    return null;
                }
            });
        }

        private static void ApplyNormalization(SoftwareInfo s, List<SoftwareCatalogRule> rules)
        {
            // 0. 厂商自动对齐与统一清洗
            if (!string.IsNullOrWhiteSpace(s.Publisher))
            {
                s.Publisher = NormalizePublisher(s.Publisher);
            }

            // 1. 显式规则匹配优先（带 100ms ReDoS 防护与缓存编译正则）
            foreach (var rule in rules)
            {
                try
                {
                    var rx = GetOrCompileRuleRegex(rule.MatchPattern);
                    if (rx != null && rx.IsMatch(s.DisplayName))
                    {
                        s.CanonicalName = rule.CanonicalName;
                        s.Category = rule.Category;
                        if (string.IsNullOrWhiteSpace(s.Publisher) && !string.IsNullOrWhiteSpace(rule.DefaultPublisher))
                        {
                            s.Publisher = NormalizePublisher(rule.DefaultPublisher);
                        }
                        return;
                    }
                }
                catch { }
            }

            // 2. 启发式归一化清洗引擎（SAM Heuristic Normalization Engine）
            s.CanonicalName = CleanSoftwareDisplayName(s.DisplayName);

            // 3. 自动类别启发式推导
            s.Category = DeduceSoftwareCategory(s.DisplayName, s.Publisher);
        }

        private static string CleanSoftwareDisplayName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return string.Empty;
            string text = rawName.Trim();

            // 剥离架构后缀 (x64, x86, 64-bit, 32-bit, 64位, 32位)
            text = Regex.Replace(text, @"\s*\((?:x64|x86|64[- ]?bit|32[- ]?bit|64位|32位|ARM64)\)", "", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"\s+(?:x64|x86|64bit|32bit|64位|32位)\b", "", RegexOptions.IgnoreCase);

            // 剥离语言/本地化标签 (MUI, CHS, CHT, ENU, 简体中文, 繁体中文等)
            text = Regex.Replace(text, @"\s*\((?:MUI|CHS|CHT|ENU|zh[-_]CN|en[-_]US|简体中文|繁體中文)\)", "", RegexOptions.IgnoreCase);

            // 剥离部署与安装包后缀 (Setup, Installer, Install)
            text = Regex.Replace(text, @"\s+(?:Setup|Installer|Install)\b", "", RegexOptions.IgnoreCase);

            // 剥离末尾冗余长版本号 (如 "Google Chrome 124.0.6367.61" -> "Google Chrome", "Git version 2.44.0" -> "Git")
            text = Regex.Replace(text, @"\s+(?:version\s+)?v?\d+(\.\d+){1,4}(?:[-_][a-zA-Z0-9]+)?$", "", RegexOptions.IgnoreCase);

            return text.Trim();
        }

        private static string NormalizePublisher(string rawPub)
        {
            if (string.IsNullOrWhiteSpace(rawPub)) return string.Empty;
            string pub = rawPub.Trim();

            if (Regex.IsMatch(pub, @"(?i)\b(Microsoft)\b")) return "Microsoft";
            if (Regex.IsMatch(pub, @"(?i)\b(Google)\b")) return "Google";
            if (Regex.IsMatch(pub, @"(?i)\b(Adobe)\b")) return "Adobe";
            if (Regex.IsMatch(pub, @"(?i)\b(Oracle)\b")) return "Oracle";
            if (Regex.IsMatch(pub, @"(?i)\b(Apple)\b")) return "Apple";
            if (Regex.IsMatch(pub, @"(?i)\b(Intel)\b")) return "Intel";
            if (Regex.IsMatch(pub, @"(?i)\b(NVIDIA)\b")) return "NVIDIA";
            if (Regex.IsMatch(pub, @"(?i)(Tencent|腾讯)")) return "腾讯科技";
            if (Regex.IsMatch(pub, @"(?i)(Kingsoft|金山)")) return "金山办公";
            if (Regex.IsMatch(pub, @"(?i)(Sangfor|深信服)")) return "深信服科技";
            if (Regex.IsMatch(pub, @"(?i)(Lenovo|联想)")) return "联想集团";

            return pub;
        }

        private static string DeduceSoftwareCategory(string name, string? publisher)
        {
            string n = name.ToLowerInvariant();

            if (n.Contains("driver") || n.Contains("驱动") || n.Contains("graphics") || n.Contains("realtek") || n.Contains("chipset"))
                return "系统驱动";

            if (Regex.IsMatch(name, @"(?i)\bKB\d{6,}\b") || n.Contains("hotfix") || n.Contains("security update") || n.Contains("安全更新"))
                return "补丁更新";

            if (n.Contains("redistributable") || n.Contains(".net runtime") || n.Contains("framework") || n.Contains("visual c++") || n.Contains("sdk"))
                return "开发运行库";

            if (n.Contains("browser") || n.Contains("浏览器") || n.Contains("chrome") || n.Contains("firefox") || n.Contains("edge"))
                return "浏览器";

            if (n.Contains("wechat") || n.Contains("微信") || n.Contains("dingtalk") || n.Contains("钉钉") || n.Contains("feishu") || n.Contains("飞书") || n.Contains("teams") || n.Contains("zoom"))
                return "即时通信";

            return "未分类其他";
        }

        private async Task<List<SoftwareCatalogRule>> GetActiveCatalogRulesCachedAsync()
        {
            if (_cachedRules != null && (DateTime.Now - _rulesCacheTime).TotalMinutes < 10)
            {
                return _cachedRules;
            }

            var rules = await GetCatalogRulesAsync(activeOnly: true);
            _cachedRules = rules;
            _rulesCacheTime = DateTime.Now;
            return rules;
        }

        public static void InvalidateRulesCache()
        {
            _cachedRules = null;
            s_ruleRegexCache.Clear();
        }

        private static string EscapeLike(string value)
            => value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");

        private static string ResolveSiteFilter(string? site)
        {
            string? scoped = CurrentUser.ScopedSite;
            if (!string.IsNullOrWhiteSpace(scoped)) return scoped;
            string s = (site ?? string.Empty).Trim();
            return (s == "全部" || s == "全部厂区") ? string.Empty : s;
        }

        private static string ResolveOperator(string? op)
        {
            if (!string.IsNullOrWhiteSpace(op) && !string.Equals(op, "Admin", StringComparison.OrdinalIgnoreCase)) return op.Trim();
            if (!string.IsNullOrWhiteSpace(CurrentUser.RealName)) return CurrentUser.RealName.Trim();
            if (!string.IsNullOrWhiteSpace(CurrentUser.Username)) return CurrentUser.Username.Trim();
            return "IT管理员";
        }

        private static async Task RecordSoftwareChangeAsync(string swNo, string name, string version, string actionType, string publisher)
        {
            try
            {
                string sql = @"INSERT INTO Assets_Software_History (SW_No, Software_Name, Software_Version, Action_Type, Publisher, Detected_At)
                               VALUES (@swNo, @name, @version, @action, @pub, GETDATE())";
                await SqlHelper.ExecuteNonQueryAsync(sql,
                    new SqlParameter("@swNo", swNo),
                    new SqlParameter("@name", name),
                    new SqlParameter("@version", version ?? string.Empty),
                    new SqlParameter("@action", actionType),
                    new SqlParameter("@pub", publisher ?? string.Empty));
            }
            catch { }
        }

        #endregion

        #region 系统补丁与终端安全健康度同步 (Assets_Hotfixes & Assets_Security)

        /// <summary>
        /// 同步单台资产的已安装补丁清单 (Assets_Hotfixes)
        /// </summary>
        public async Task<bool> SyncHotfixesAsync(string swNo, IEnumerable<HotfixInfo>? hotfixes)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return false;
            await EnsureSoftwarePolicyTableAsync();

            List<(string Sql, SqlParameter[] Parameters)> commands = new();
            commands.Add(("DELETE FROM Assets_Hotfixes WHERE SW_No = @swNo",
                new[] { new SqlParameter("@swNo", swNo) }));

            if (hotfixes != null)
            {
                foreach (var h in hotfixes)
                {
                    if (string.IsNullOrWhiteSpace(h.HotfixCode)) continue;
                    commands.Add((@"INSERT INTO Assets_Hotfixes (SW_No, Hotfix_Code, Description, Installed_On, Installed_By, Collected_At)
                                     VALUES (@swNo, @code, @desc, @installedOn, @installedBy, GETDATE())",
                        new[]
                        {
                            new SqlParameter("@swNo", swNo),
                            new SqlParameter("@code", h.HotfixCode.Trim()),
                            new SqlParameter("@desc", h.Description ?? string.Empty),
                            new SqlParameter("@installedOn", h.InstalledOn ?? string.Empty),
                            new SqlParameter("@installedBy", h.InstalledBy ?? string.Empty)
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
                Console.WriteLine($"同步补丁清单失败 [{swNo}]：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 同步单台资产的安全健康度（防病毒软件与防火墙）
        /// </summary>
        public async Task<bool> SyncSecurityHealthAsync(string swNo, SecurityHealthInfo? security)
        {
            if (string.IsNullOrWhiteSpace(swNo) || security == null) return false;
            await EnsureSoftwarePolicyTableAsync();

            string sql = @"
                IF EXISTS (SELECT 1 FROM Assets_Security WHERE SW_No = @swNo)
                BEGIN
                    UPDATE Assets_Security
                    SET AV_Product_Name = @av,
                        AV_RealTime_Protection = @rt,
                        AV_Definitions_UpToDate = @def,
                        Firewall_Enabled = @fw,
                        Last_Scan_Time = @scan,
                        Updated_At = GETDATE()
                    WHERE SW_No = @swNo
                END
                ELSE
                BEGIN
                    INSERT INTO Assets_Security (SW_No, AV_Product_Name, AV_RealTime_Protection, AV_Definitions_UpToDate, Firewall_Enabled, Last_Scan_Time, Updated_At)
                    VALUES (@swNo, @av, @rt, @def, @fw, @scan, GETDATE())
                END";

            try
            {
                await SqlHelper.ExecuteNonQueryAsync(sql,
                    new SqlParameter("@swNo", swNo),
                    new SqlParameter("@av", security.AntivirusProduct ?? string.Empty),
                    new SqlParameter("@rt", security.IsRealTimeProtectionEnabled),
                    new SqlParameter("@def", security.IsDefinitionsUpToDate),
                    new SqlParameter("@fw", security.IsFirewallEnabled),
                    new SqlParameter("@scan", (object?)security.LastScanTime ?? DBNull.Value));
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"同步终端安全健康度失败 [{swNo}]：{ex.Message}");
                return false;
            }
        }

        #endregion

        #region 查询资产已装软件、补丁与聚合视图

        /// <summary>
        /// 查询某资产的已入库软件清单（含版本、厂商、安装日期、安装路径、占用大小、来源架构与采集时间）
        /// </summary>
        public async Task<List<SoftwareInfo>> GetSoftwareBySwNoAsync(string swNo)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return new List<SoftwareInfo>();
            await EnsureSoftwarePolicyTableAsync();

            DataTable dt = await SqlHelper.ExecuteTableAsync(
                @"SELECT Display_Name, Display_Version, Publisher, Install_Date, Install_Location,
                         Estimated_Size_MB, Install_Source, Architecture, Canonical_Name, Category,
                         CONVERT(VARCHAR(19), Collected_At, 120) AS Collected_At
                  FROM Assets_Software
                  WHERE SW_No = @swNo
                  ORDER BY Display_Name",
                new SqlParameter("@swNo", swNo));

            List<SoftwareInfo> list = new List<SoftwareInfo>();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                double? size = null;
                if (row["Estimated_Size_MB"] != DBNull.Value && double.TryParse(row["Estimated_Size_MB"]?.ToString(), out double sVal))
                {
                    size = sVal;
                }

                list.Add(new SoftwareInfo
                {
                    DisplayName = row["Display_Name"]?.ToString() ?? string.Empty,
                    DisplayVersion = row["Display_Version"]?.ToString() ?? string.Empty,
                    Publisher = row["Publisher"]?.ToString() ?? string.Empty,
                    InstallDate = row["Install_Date"]?.ToString() ?? string.Empty,
                    InstallLocation = row["Install_Location"]?.ToString() ?? string.Empty,
                    EstimatedSizeMB = size,
                    InstallSource = row["Install_Source"]?.ToString() ?? "HKLM",
                    Architecture = row["Architecture"]?.ToString() ?? "x64",
                    CanonicalName = row["Canonical_Name"]?.ToString() ?? string.Empty,
                    Category = row["Category"]?.ToString() ?? string.Empty,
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
            await EnsureSoftwarePolicyTableAsync();

            string kw = EscapeLike((keyword ?? string.Empty).Trim());
            string sSite = ResolveSiteFilter(site);
            string sDept = (dept ?? string.Empty).Trim();
            if (sDept == "全部" || sDept == "全部部门") sDept = string.Empty;

            string sql = @"
                SELECT 
                    s.Display_Name,
                    MAX(ISNULL(s.Publisher, '')) AS Publisher,
                    COUNT(DISTINCT s.SW_No) AS InstallCount,
                    MAX(ISNULL(s.Display_Version, '')) AS SampleVersion,
                    ISNULL(CONVERT(VARCHAR(19), MAX(s.Collected_At), 120), '') AS LatestCollectedAt,
                    MAX(ISNULL(s.Canonical_Name, s.Display_Name)) AS CanonicalName,
                    MAX(ISNULL(s.Category, '未分类')) AS Category
                FROM Assets_Software s
                INNER JOIN Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                WHERE (@keyword = '' OR s.Display_Name LIKE '%' + @keyword + '%' ESCAPE '\' OR s.Publisher LIKE '%' + @keyword + '%' ESCAPE '\' OR s.Canonical_Name LIKE '%' + @keyword + '%' ESCAPE '\' OR s.Category LIKE '%' + @keyword + '%' ESCAPE '\')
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
                    LatestCollectedAt = row["LatestCollectedAt"]?.ToString() ?? string.Empty,
                    CanonicalName = row["CanonicalName"]?.ToString() ?? string.Empty,
                    Category = row["Category"]?.ToString() ?? "未分类"
                });
            }
            return list;
        }

        /// <summary>轻量级统计指定厂区/部门已覆盖采集软件的终端台数（替代全表拉取）</summary>
        public async Task<int> GetCoveredMachinesCountAsync(string? site = null, string? dept = null)
        {
            await EnsureSoftwarePolicyTableAsync();
            string sSite = ResolveSiteFilter(site);
            string sDept = (dept ?? string.Empty).Trim();
            if (sDept == "全部" || sDept == "全部部门") sDept = string.Empty;

            const string sql = @"
                SELECT COUNT(DISTINCT s.SW_No)
                FROM dbo.Assets_Software s
                INNER JOIN dbo.Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                WHERE (@site = '' OR m.Site = @site)
                  AND (@dept = '' OR m.Department = @dept)";
            object? obj = await SqlHelper.ExecuteScalarAsync(sql,
                new SqlParameter("@site", sSite),
                new SqlParameter("@dept", sDept));
            return obj != null && obj != DBNull.Value ? Convert.ToInt32(obj) : 0;
        }

        public Task<List<GlobalSoftwareSummary>> GetGlobalSoftwareSummaryAsync(string? keyword = null)
            => GetGlobalSoftwareSummaryFilteredAsync(keyword, null, null);

        /// <summary>
        /// 全网软件穿透查询：获取安装了指定软件的所有资产列表（关联主机名、使用人、部门、厂区、安装日期、大小与来源）
        /// 支持厂区和部门多维联动筛选，自动排除软删除资产。
        /// </summary>
        public async Task<List<SoftwareInstalledAsset>> GetAssetsBySoftwareNameAsync(string softwareName, string? site = null, string? dept = null)
        {
            if (string.IsNullOrWhiteSpace(softwareName)) return new List<SoftwareInstalledAsset>();
            await EnsureSoftwarePolicyTableAsync();

            string sSite = ResolveSiteFilter(site);
            string sDept = (dept ?? string.Empty).Trim();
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
                    s.Estimated_Size_MB,
                    ISNULL(s.Install_Source, 'HKLM') AS Install_Source,
                    ISNULL(s.Architecture, 'x64') AS Architecture,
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
                double? size = null;
                if (row["Estimated_Size_MB"] != DBNull.Value && double.TryParse(row["Estimated_Size_MB"]?.ToString(), out double sVal))
                {
                    size = sVal;
                }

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
                    EstimatedSizeMB = size,
                    InstallSource = row["Install_Source"]?.ToString() ?? "HKLM",
                    Architecture = row["Architecture"]?.ToString() ?? "x64",
                    CollectedAt = row["Collected_At"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }

        /// <summary>
        /// 软件版本分布下钻统计（Version Breakdown）
        /// </summary>
        public async Task<List<SoftwareVersionDistribution>> GetSoftwareVersionDistributionAsync(string softwareName, string? site = null, string? dept = null)
        {
            if (string.IsNullOrWhiteSpace(softwareName)) return new List<SoftwareVersionDistribution>();
            await EnsureSoftwarePolicyTableAsync();

            string sSite = ResolveSiteFilter(site);
            string sDept = (dept ?? string.Empty).Trim();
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

        public async Task<Dictionary<string, List<string>>> GetAllSoftwareGroupedBySwNoAsync()
        {
            var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            string sSite = ResolveSiteFilter(null);
            DataTable dt = await SqlHelper.ExecuteTableAsync(
                @"SELECT s.SW_No, s.Display_Name
                  FROM dbo.Assets_Software s
                  INNER JOIN dbo.Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                  WHERE s.SW_No IS NOT NULL AND s.Display_Name IS NOT NULL
                    AND (@site = '' OR m.Site = @site)",
                new SqlParameter("@site", sSite));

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

        #endregion

        #region 商业软件许可证与席位精细流转 (Software_Licenses & Software_License_Seats)

        public async Task<List<SoftwareLicense>> GetLicensesAsync(string? keyword = null)
        {
            await EnsureSoftwarePolicyTableAsync();
            string kw = EscapeLike((keyword ?? string.Empty).Trim());

            string sql = @"
                SELECT 
                    l.License_Id, l.Software_Name, l.Publisher, l.License_Type, l.Total_Seats,
                    COUNT(s.Seat_Id) AS Assigned_Seats,
                    l.Purchase_Cost, l.Purchase_Date, l.Expire_Date,
                    l.Supplier, l.Contract_No, l.License_Key, l.Remark, l.Created_At
                FROM Software_Licenses l
                LEFT JOIN Software_License_Seats s ON l.License_Id = s.License_Id
                WHERE (@keyword = ''
                       OR l.Software_Name LIKE N'%' + @keyword + N'%' ESCAPE '\'
                       OR l.Publisher LIKE N'%' + @keyword + N'%' ESCAPE '\'
                       OR l.Contract_No LIKE N'%' + @keyword + N'%' ESCAPE '\'
                       OR l.Supplier LIKE N'%' + @keyword + N'%' ESCAPE '\')
                GROUP BY l.License_Id, l.Software_Name, l.Publisher, l.License_Type, l.Total_Seats,
                         l.Purchase_Cost, l.Purchase_Date, l.Expire_Date, l.Supplier, l.Contract_No, l.License_Key, l.Remark, l.Created_At
                ORDER BY l.License_Id DESC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@keyword", kw));
            List<SoftwareLicense> list = new();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new SoftwareLicense
                {
                    LicenseId = Convert.ToInt32(row["License_Id"]),
                    SoftwareName = row["Software_Name"]?.ToString() ?? string.Empty,
                    Publisher = row["Publisher"]?.ToString() ?? string.Empty,
                    LicenseType = row["License_Type"]?.ToString() ?? LicenseTypes.PerDevice,
                    TotalSeats = Convert.ToInt32(row["Total_Seats"]),
                    AssignedSeats = Convert.ToInt32(row["Assigned_Seats"]),
                    PurchaseCost = row["Purchase_Cost"] != DBNull.Value ? Convert.ToDecimal(row["Purchase_Cost"]) : 0m,
                    PurchaseDate = row["Purchase_Date"] != DBNull.Value ? Convert.ToDateTime(row["Purchase_Date"]) : null,
                    ExpireDate = row["Expire_Date"] != DBNull.Value ? Convert.ToDateTime(row["Expire_Date"]) : null,
                    Supplier = row["Supplier"]?.ToString() ?? string.Empty,
                    ContractNo = row["Contract_No"]?.ToString() ?? string.Empty,
                    LicenseKey = row["License_Key"]?.ToString() ?? string.Empty,
                    Remark = row["Remark"]?.ToString() ?? string.Empty,
                    CreatedAt = Convert.ToDateTime(row["Created_At"])
                });
            }
            return list;
        }

        public async Task<bool> AddLicenseAsync(SoftwareLicense license)
        {
            CurrentUser.EnsureAdmin("新增商业软件许可证");
            if (license == null) throw new ArgumentNullException(nameof(license));
            if (string.IsNullOrWhiteSpace(license.SoftwareName))
                throw new ArgumentException("商业软件名称不能为空。", nameof(license));

            await EnsureSoftwarePolicyTableAsync();
            string sql = @"
                INSERT INTO Software_Licenses 
                (Software_Name, Publisher, License_Type, Total_Seats, Purchase_Cost, Purchase_Date, Expire_Date, Supplier, Contract_No, License_Key, Remark, Created_At)
                VALUES (@name, @pub, @type, @seats, @cost, @pDate, @eDate, @sup, @cNo, @key, @remark, GETDATE())";

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@name", license.SoftwareName.Trim()),
                new SqlParameter("@pub", (license.Publisher ?? string.Empty).Trim()),
                new SqlParameter("@type", string.IsNullOrWhiteSpace(license.LicenseType) ? LicenseTypes.PerDevice : license.LicenseType.Trim()),
                new SqlParameter("@seats", Math.Max(0, license.TotalSeats)),
                new SqlParameter("@cost", Math.Max(0m, license.PurchaseCost)),
                new SqlParameter("@pDate", (object?)license.PurchaseDate ?? DBNull.Value),
                new SqlParameter("@eDate", (object?)license.ExpireDate ?? DBNull.Value),
                new SqlParameter("@sup", (license.Supplier ?? string.Empty).Trim()),
                new SqlParameter("@cNo", (license.ContractNo ?? string.Empty).Trim()),
                new SqlParameter("@key", (license.LicenseKey ?? string.Empty).Trim()),
                new SqlParameter("@remark", (license.Remark ?? string.Empty).Trim()));
            return rows > 0;
        }

        public async Task<bool> UpdateLicenseAsync(SoftwareLicense license)
        {
            CurrentUser.EnsureAdmin("修改商业软件许可证");
            if (license == null) throw new ArgumentNullException(nameof(license));
            if (string.IsNullOrWhiteSpace(license.SoftwareName))
                throw new ArgumentException("商业软件名称不能为空。", nameof(license));

            await EnsureSoftwarePolicyTableAsync();
            string sql = @"
                UPDATE Software_Licenses
                SET Software_Name = @name,
                    Publisher = @pub,
                    License_Type = @type,
                    Total_Seats = @seats,
                    Purchase_Cost = @cost,
                    Purchase_Date = @pDate,
                    Expire_Date = @eDate,
                    Supplier = @sup,
                    Contract_No = @cNo,
                    License_Key = @key,
                    Remark = @remark
                WHERE License_Id = @id";

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@id", license.LicenseId),
                new SqlParameter("@name", license.SoftwareName.Trim()),
                new SqlParameter("@pub", (license.Publisher ?? string.Empty).Trim()),
                new SqlParameter("@type", string.IsNullOrWhiteSpace(license.LicenseType) ? LicenseTypes.PerDevice : license.LicenseType.Trim()),
                new SqlParameter("@seats", Math.Max(0, license.TotalSeats)),
                new SqlParameter("@cost", Math.Max(0m, license.PurchaseCost)),
                new SqlParameter("@pDate", (object?)license.PurchaseDate ?? DBNull.Value),
                new SqlParameter("@eDate", (object?)license.ExpireDate ?? DBNull.Value),
                new SqlParameter("@sup", (license.Supplier ?? string.Empty).Trim()),
                new SqlParameter("@cNo", (license.ContractNo ?? string.Empty).Trim()),
                new SqlParameter("@key", (license.LicenseKey ?? string.Empty).Trim()),
                new SqlParameter("@remark", (license.Remark ?? string.Empty).Trim()));
            return rows > 0;
        }

        public async Task<bool> SaveLicenseAsync(SoftwareLicense license)
        {
            CurrentUser.EnsureAdmin("管理商业软件许可证");
            return license.LicenseId > 0 ? await UpdateLicenseAsync(license) : await AddLicenseAsync(license);
        }

        public async Task<bool> DeleteLicenseAsync(int licenseId)
        {
            CurrentUser.EnsureAdmin("删除商业软件许可证");
            await EnsureSoftwarePolicyTableAsync();
            // 事务内原子级联删除席位与主档
            int rows = await SqlHelper.ExecuteInTransactionAsync(
                ("DELETE FROM Software_License_Seats WHERE License_Id = @id;", new[] { new SqlParameter("@id", licenseId) }),
                ("DELETE FROM Software_Licenses WHERE License_Id = @id;", new[] { new SqlParameter("@id", licenseId) })
            ).ConfigureAwait(false);
            return rows > 0;
        }

        /// <summary>
        /// 查询某许可证的所有席位分配列表（关联资产使用人、部门、主机名及实际检测安装状态；使用 EXISTS 消除笛卡尔积重复行）
        /// </summary>
        public async Task<List<SoftwareLicenseSeat>> GetLicenseSeatsAsync(int licenseId)
        {
            await EnsureSoftwarePolicyTableAsync();
            string sSite = ResolveSiteFilter(null);

            string sql = @"
                SELECT 
                    s.Seat_Id, s.License_Id, l.Software_Name,
                    s.SW_No, s.User_Emp_No, s.Assigned_At, s.Assigned_By, s.Notes,
                    ISNULL(m.Asset_Name, '') AS Asset_Name,
                    ISNULL(m.Host_Name, '') AS Host_Name,
                    ISNULL(m.Department, '') AS Department,
                    ISNULL(m.Owner_Chinese_Name, '') AS Owner_Chinese_Name,
                    CASE WHEN s.SW_No IS NOT NULL AND LTRIM(RTRIM(s.SW_No)) <> '' AND EXISTS (
                        SELECT 1 FROM Assets_Software soft
                        WHERE soft.SW_No = s.SW_No
                          AND (soft.Display_Name LIKE N'%' + l.Software_Name + N'%'
                               OR soft.Canonical_Name LIKE N'%' + l.Software_Name + N'%')
                    ) THEN 1 ELSE 0 END AS IsDetectedInstalled
                FROM Software_License_Seats s
                INNER JOIN Software_Licenses l ON s.License_Id = l.License_Id
                LEFT JOIN Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                WHERE s.License_Id = @licenseId
                  AND (@site = '' OR s.SW_No IS NULL OR LTRIM(RTRIM(s.SW_No)) = '' OR m.Site = @site)
                ORDER BY s.Assigned_At DESC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@licenseId", licenseId),
                new SqlParameter("@site", sSite));
            List<SoftwareLicenseSeat> list = new();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new SoftwareLicenseSeat
                {
                    SeatId = Convert.ToInt32(row["Seat_Id"]),
                    LicenseId = Convert.ToInt32(row["License_Id"]),
                    SoftwareName = row["Software_Name"]?.ToString() ?? string.Empty,
                    SwNo = row["SW_No"]?.ToString() ?? string.Empty,
                    AssetName = row["Asset_Name"]?.ToString() ?? string.Empty,
                    HostName = row["Host_Name"]?.ToString() ?? string.Empty,
                    Department = row["Department"]?.ToString() ?? string.Empty,
                    OwnerName = row["Owner_Chinese_Name"]?.ToString() ?? string.Empty,
                    UserEmpNo = row["User_Emp_No"]?.ToString() ?? string.Empty,
                    AssignedAt = Convert.ToDateTime(row["Assigned_At"]),
                    AssignedBy = row["Assigned_By"]?.ToString() ?? string.Empty,
                    Notes = row["Notes"]?.ToString() ?? string.Empty,
                    IsDetectedInstalled = Convert.ToInt32(row["IsDetectedInstalled"]) == 1
                });
            }
            return list;
        }

        public async Task<bool> AssignSeatAsync(int licenseId, string? swNo = null, string? userEmpNo = null, string? assignedBy = null, string? notes = "")
        {
            CurrentUser.EnsureCanEdit("分配商业软件席位");
            await EnsureSoftwarePolicyTableAsync();

            string? cleanSwNo = string.IsNullOrWhiteSpace(swNo) ? null : swNo.Trim();
            string? cleanEmpNo = string.IsNullOrWhiteSpace(userEmpNo) ? null : userEmpNo.Trim();
            if (cleanSwNo == null && cleanEmpNo == null)
                throw new ArgumentException("资产编号与员工工号不能同时为空。");

            string? scopedSite = CurrentUser.ScopedSite;
            if (cleanSwNo != null && !string.IsNullOrWhiteSpace(scopedSite))
            {
                object? assetSiteObj = await SqlHelper.ExecuteScalarAsync(
                    "SELECT TOP 1 ISNULL(Site, '') FROM Assets_Master WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)",
                    new SqlParameter("@swNo", cleanSwNo));
                string assetSite = assetSiteObj?.ToString()?.Trim() ?? string.Empty;
                if (string.IsNullOrEmpty(assetSite) || !string.Equals(assetSite, scopedSite, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UnauthorizedAccessException($"越权操作：资产【{cleanSwNo}】不存在或不属于当前授权厂区【{scopedSite}】。");
                }
            }

            if (cleanSwNo != null)
            {
                object? dupObj = await SqlHelper.ExecuteScalarAsync(
                    "SELECT COUNT(1) FROM Software_License_Seats WHERE License_Id = @lid AND SW_No = @swno",
                    new SqlParameter("@lid", licenseId),
                    new SqlParameter("@swno", cleanSwNo));
                if (dupObj != null && dupObj != DBNull.Value && Convert.ToInt32(dupObj) > 0)
                {
                    throw new InvalidOperationException($"资产【{cleanSwNo}】已分配此许可证席位，无需重复绑定。");
                }
            }

            string op = ResolveOperator(assignedBy);
            string sql = @"
                INSERT INTO Software_License_Seats (License_Id, SW_No, User_Emp_No, Assigned_At, Assigned_By, Notes)
                VALUES (@lid, @swno, @emp, GETDATE(), @by, @notes)";

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@lid", licenseId),
                new SqlParameter("@swno", (object?)cleanSwNo ?? DBNull.Value),
                new SqlParameter("@emp", (object?)cleanEmpNo ?? DBNull.Value),
                new SqlParameter("@by", op),
                new SqlParameter("@notes", (notes ?? string.Empty).Trim()));
            return rows > 0;
        }

        public async Task<bool> RemoveSeatAsync(int seatId)
        {
            CurrentUser.EnsureCanEdit("收回商业软件席位");
            await EnsureSoftwarePolicyTableAsync();

            string sSite = ResolveSiteFilter(null);
            string sql = @"
                DELETE s
                FROM Software_License_Seats s
                LEFT JOIN Assets_Master m ON s.SW_No = m.SW_No
                WHERE s.Seat_Id = @id
                  AND (@site = '' OR s.SW_No IS NULL OR LTRIM(RTRIM(s.SW_No)) = '' OR m.Site = @site)";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@id", seatId),
                new SqlParameter("@site", sSite));
            return rows > 0;
        }

        public async Task<List<SoftwareLicenseSeat>> GetSeatsByLicenseIdAsync(int licenseId) => await GetLicenseSeatsAsync(licenseId);

        /// <summary>
        /// 双向合规审计对比：针对某许可证，查询：
        /// 1. 违规未授权安装（电脑安装了该软件，但没有被分配 Seat 席位，且使用人也未按用户维度授权）
        /// 2. 闲置已分配未装（分配了席位，但电脑上未检测到安装）
        /// </summary>
        public async Task<(List<SoftwareInstalledAsset> UnlicensedInstalled, List<SoftwareLicenseSeat> AssignedNotInstalled)> GetLicenseAuditDiffAsync(int licenseId, string? softwareName = null)
        {
            await EnsureSoftwarePolicyTableAsync();
            var unlicensedInstalled = new List<SoftwareInstalledAsset>();
            var assignedNotInstalled = new List<SoftwareLicenseSeat>();

            string softName = (softwareName ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(softName))
            {
                DataTable licDt = await SqlHelper.ExecuteTableAsync("SELECT Software_Name FROM Software_Licenses WHERE License_Id = @id", new SqlParameter("@id", licenseId));
                if (licDt == null || licDt.Rows.Count == 0) return (unlicensedInstalled, assignedNotInstalled);
                softName = licDt.Rows[0]["Software_Name"]?.ToString() ?? "";
            }
            if (string.IsNullOrWhiteSpace(softName)) return (unlicensedInstalled, assignedNotInstalled);

            string sSite = ResolveSiteFilter(null);
            string escapedName = EscapeLike(softName);

            // 1) 违规已装但未分配席位（按 SW_No 去重，且兼容按人头 User_Emp_No 授权）
            string sqlUnlicensed = @"
                WITH Matched AS (
                    SELECT 
                        m.SW_No, m.Asset_Name, m.Owner_Chinese_Name, m.Department, m.Site, m.IP_Address, m.Host_Name,
                        s.Display_Version, s.Install_Date, s.Install_Location,
                        ROW_NUMBER() OVER (PARTITION BY m.SW_No ORDER BY s.Collected_At DESC) AS rn
                    FROM Assets_Software s
                    INNER JOIN Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                    WHERE (s.Display_Name LIKE N'%' + @name + N'%' ESCAPE '\'
                           OR s.Canonical_Name LIKE N'%' + @name + N'%' ESCAPE '\')
                      AND (@site = '' OR m.Site = @site)
                      AND NOT EXISTS (
                          SELECT 1 FROM Software_License_Seats seat
                          WHERE seat.License_Id = @id
                            AND (
                                (seat.SW_No IS NOT NULL AND LTRIM(RTRIM(seat.SW_No)) <> '' AND seat.SW_No = m.SW_No)
                                OR (seat.User_Emp_No IS NOT NULL AND LTRIM(RTRIM(seat.User_Emp_No)) <> ''
                                    AND (seat.User_Emp_No = m.Owner_English_Name OR seat.User_Emp_No = m.Owner_Chinese_Name))
                            )
                      )
                )
                SELECT SW_No, Asset_Name, Owner_Chinese_Name, Department, Site, IP_Address, Host_Name,
                       Display_Version, Install_Date, Install_Location
                FROM Matched
                WHERE rn = 1
                ORDER BY SW_No ASC";

            DataTable dt1 = await SqlHelper.ExecuteTableAsync(sqlUnlicensed,
                new SqlParameter("@name", escapedName),
                new SqlParameter("@site", sSite),
                new SqlParameter("@id", licenseId));

            if (dt1 != null)
            {
                foreach (DataRow r in dt1.Rows)
                {
                    unlicensedInstalled.Add(new SoftwareInstalledAsset
                    {
                        SwNo = r["SW_No"]?.ToString() ?? "",
                        AssetName = r["Asset_Name"]?.ToString() ?? "",
                        OwnerName = r["Owner_Chinese_Name"]?.ToString() ?? "",
                        Department = r["Department"]?.ToString() ?? "",
                        Site = r["Site"]?.ToString() ?? "",
                        IPAddress = r["IP_Address"]?.ToString() ?? "",
                        HostName = r["Host_Name"]?.ToString() ?? "",
                        DisplayVersion = r["Display_Version"]?.ToString() ?? "",
                        InstallDate = r["Install_Date"]?.ToString() ?? "",
                        InstallLocation = r["Install_Location"]?.ToString() ?? ""
                    });
                }
            }

            // 2) 闲置：分配了席位但未检测到安装
            var seats = await GetLicenseSeatsAsync(licenseId);
            foreach (var seat in seats)
            {
                if (!seat.IsDetectedInstalled)
                {
                    assignedNotInstalled.Add(seat);
                }
            }

            return (unlicensedInstalled, assignedNotInstalled);
        }

        #endregion

        #region 全网软件变更审计流水 (Assets_Software_History)

        public async Task<List<SoftwareChangeHistory>> GetSoftwareHistoryAsync(string? keyword = null, string? actionType = null, DateTime? fromDate = null)
        {
            await EnsureSoftwarePolicyTableAsync();
            string kw = EscapeLike((keyword ?? string.Empty).Trim());
            string act = (actionType ?? string.Empty).Trim();
            if (act == "全部" || act == "全部动作") act = string.Empty;
            string sSite = ResolveSiteFilter(null);

            string sql = @"
                SELECT TOP 1000
                    h.History_Id, h.SW_No, h.Software_Name, h.Software_Version, h.Action_Type, h.Publisher, h.Detected_At,
                    ISNULL(m.Host_Name, '') AS Host_Name,
                    ISNULL(m.Department, '') AS Department,
                    ISNULL(m.Owner_Chinese_Name, '') AS Owner_Chinese_Name
                FROM Assets_Software_History h
                LEFT JOIN Assets_Master m ON h.SW_No = m.SW_No
                WHERE (@keyword = ''
                       OR h.SW_No LIKE N'%' + @keyword + N'%' ESCAPE '\'
                       OR h.Software_Name LIKE N'%' + @keyword + N'%' ESCAPE '\'
                       OR m.Host_Name LIKE N'%' + @keyword + N'%' ESCAPE '\'
                       OR m.Owner_Chinese_Name LIKE N'%' + @keyword + N'%' ESCAPE '\')
                  AND (@action = '' OR h.Action_Type = @action)
                  AND (@from IS NULL OR h.Detected_At >= @from)
                  AND (@site = '' OR m.Site = @site)
                ORDER BY h.Detected_At DESC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@keyword", kw),
                new SqlParameter("@action", act),
                new SqlParameter("@from", (object?)fromDate ?? DBNull.Value),
                new SqlParameter("@site", sSite));

            List<SoftwareChangeHistory> list = new();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new SoftwareChangeHistory
                {
                    HistoryId = Convert.ToInt64(row["History_Id"]),
                    SwNo = row["SW_No"]?.ToString() ?? string.Empty,
                    HostName = row["Host_Name"]?.ToString() ?? string.Empty,
                    Department = row["Department"]?.ToString() ?? string.Empty,
                    OwnerName = row["Owner_Chinese_Name"]?.ToString() ?? string.Empty,
                    SoftwareName = row["Software_Name"]?.ToString() ?? string.Empty,
                    SoftwareVersion = row["Software_Version"]?.ToString() ?? string.Empty,
                    ActionType = row["Action_Type"]?.ToString() ?? "INSTALL",
                    Publisher = row["Publisher"]?.ToString() ?? string.Empty,
                    DetectedAt = Convert.ToDateTime(row["Detected_At"])
                });
            }
            return list;
        }

        #endregion

        #region 系统补丁与终端安全健康度查询 (Assets_Hotfixes & Assets_Security)

        public async Task<List<HotfixAssetItem>> GetHotfixesAsync(string? keyword = null, string? site = null, string? dept = null)
        {
            await EnsureSoftwarePolicyTableAsync();
            string kw = EscapeLike((keyword ?? string.Empty).Trim());
            string sSite = ResolveSiteFilter(site);
            string sDept = (dept ?? string.Empty).Trim();
            if (sDept == "全部" || sDept == "全部部门") sDept = string.Empty;

            string sql = @"
                SELECT TOP 1000
                    h.Hotfix_Id, h.SW_No, h.Hotfix_Code, h.Description, h.Installed_On, h.Installed_By, h.Collected_At,
                    ISNULL(m.Host_Name, '') AS Host_Name,
                    ISNULL(m.Department, '') AS Department,
                    ISNULL(m.Owner_Chinese_Name, '') AS Owner_Chinese_Name
                FROM Assets_Hotfixes h
                INNER JOIN Assets_Master m ON h.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                WHERE (@keyword = ''
                       OR h.Hotfix_Code LIKE N'%' + @keyword + N'%' ESCAPE '\'
                       OR h.Description LIKE N'%' + @keyword + N'%' ESCAPE '\'
                       OR h.SW_No LIKE N'%' + @keyword + N'%' ESCAPE '\'
                       OR m.Host_Name LIKE N'%' + @keyword + N'%' ESCAPE '\')
                  AND (@site = '' OR m.Site = @site)
                  AND (@dept = '' OR m.Department = @dept)
                ORDER BY h.Collected_At DESC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@keyword", kw),
                new SqlParameter("@site", sSite),
                new SqlParameter("@dept", sDept));

            List<HotfixAssetItem> list = new();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new HotfixAssetItem
                {
                    SwNo = row["SW_No"]?.ToString() ?? string.Empty,
                    HostName = row["Host_Name"]?.ToString() ?? string.Empty,
                    Department = row["Department"]?.ToString() ?? string.Empty,
                    OwnerName = row["Owner_Chinese_Name"]?.ToString() ?? string.Empty,
                    HotfixCode = row["Hotfix_Code"]?.ToString() ?? string.Empty,
                    Description = row["Description"]?.ToString() ?? string.Empty,
                    InstalledOn = row["Installed_On"]?.ToString() ?? string.Empty,
                    InstalledBy = row["Installed_By"]?.ToString() ?? string.Empty,
                    CollectedAt = Convert.ToDateTime(row["Collected_At"])
                });
            }
            return list;
        }

        public async Task<List<SecurityAssetItem>> GetSecurityAssetListAsync(string? site = null, string? dept = null, bool riskOnly = false)
        {
            await EnsureSoftwarePolicyTableAsync();
            string sSite = ResolveSiteFilter(site);
            string sDept = (dept ?? string.Empty).Trim();
            if (sDept == "全部" || sDept == "全部部门") sDept = string.Empty;

            string sql = @"
                SELECT 
                    sec.SW_No, sec.AV_Product_Name, sec.AV_RealTime_Protection, sec.AV_Definitions_UpToDate, sec.Firewall_Enabled, sec.Last_Scan_Time, sec.Updated_At,
                    ISNULL(m.Host_Name, '') AS Host_Name,
                    ISNULL(m.Department, '') AS Department,
                    ISNULL(m.Owner_Chinese_Name, '') AS Owner_Chinese_Name,
                    ISNULL(m.IP_Address, '') AS IP_Address
                FROM Assets_Security sec
                INNER JOIN Assets_Master m ON sec.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                WHERE (@site = '' OR m.Site = @site)
                  AND (@dept = '' OR m.Department = @dept)
                  AND (@riskOnly = 0 OR sec.AV_RealTime_Protection = 0 OR sec.AV_Definitions_UpToDate = 0 OR sec.Firewall_Enabled = 0)
                ORDER BY (CASE WHEN sec.AV_RealTime_Protection = 0 OR sec.Firewall_Enabled = 0 THEN 0 ELSE 1 END) ASC, sec.Updated_At DESC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@site", sSite),
                new SqlParameter("@dept", sDept),
                new SqlParameter("@riskOnly", riskOnly ? 1 : 0));

            List<SecurityAssetItem> list = new();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new SecurityAssetItem
                {
                    SwNo = row["SW_No"]?.ToString() ?? string.Empty,
                    HostName = row["Host_Name"]?.ToString() ?? string.Empty,
                    Department = row["Department"]?.ToString() ?? string.Empty,
                    OwnerName = row["Owner_Chinese_Name"]?.ToString() ?? string.Empty,
                    IPAddress = row["IP_Address"]?.ToString() ?? string.Empty,
                    AntivirusProduct = row["AV_Product_Name"]?.ToString() ?? string.Empty,
                    IsRealTimeProtectionEnabled = Convert.ToBoolean(row["AV_RealTime_Protection"]),
                    IsDefinitionsUpToDate = Convert.ToBoolean(row["AV_Definitions_UpToDate"]),
                    IsFirewallEnabled = Convert.ToBoolean(row["Firewall_Enabled"]),
                    LastScanTime = row["Last_Scan_Time"] != DBNull.Value ? Convert.ToDateTime(row["Last_Scan_Time"]) : null,
                    UpdatedAt = Convert.ToDateTime(row["Updated_At"])
                });
            }
            return list;
        }

        #endregion

        #region 软件归一化规则库 CRUD (Software_Catalog_Rules)

        public async Task<List<SoftwareCatalogRule>> GetCatalogRulesAsync(bool activeOnly = false)
        {
            await EnsureSoftwarePolicyTableAsync();
            string sql = @"
                SELECT Rule_Id, Match_Pattern, Canonical_Name, Category, Default_Publisher, Is_Active, Created_At
                FROM Software_Catalog_Rules
                WHERE (@activeOnly = 0 OR Is_Active = 1)
                ORDER BY Rule_Id ASC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@activeOnly", activeOnly ? 1 : 0));
            List<SoftwareCatalogRule> list = new();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new SoftwareCatalogRule
                {
                    RuleId = Convert.ToInt32(row["Rule_Id"]),
                    MatchPattern = row["Match_Pattern"]?.ToString() ?? string.Empty,
                    CanonicalName = row["Canonical_Name"]?.ToString() ?? string.Empty,
                    Category = row["Category"]?.ToString() ?? string.Empty,
                    DefaultPublisher = row["Default_Publisher"]?.ToString() ?? string.Empty,
                    IsActive = Convert.ToBoolean(row["Is_Active"]),
                    CreatedAt = Convert.ToDateTime(row["Created_At"])
                });
            }
            return list;
        }

        private static void ValidateRegexPattern(string pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern))
                throw new ArgumentException("匹配正则表达式不能为空。");
            try
            {
                _ = new Regex(pattern, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));
            }
            catch (ArgumentException ex)
            {
                throw new ArgumentException($"正则表达式语法无效：{ex.Message}", nameof(pattern), ex);
            }
        }

        public async Task<bool> AddCatalogRuleAsync(SoftwareCatalogRule rule)
        {
            CurrentUser.EnsureAdmin("新增软件归一化规则");
            if (rule == null) throw new ArgumentNullException(nameof(rule));
            string pattern = (rule.MatchPattern ?? string.Empty).Trim();
            ValidateRegexPattern(pattern);

            await EnsureSoftwarePolicyTableAsync();
            string sql = @"
                INSERT INTO Software_Catalog_Rules (Match_Pattern, Canonical_Name, Category, Default_Publisher, Is_Active)
                VALUES (@pat, @canon, @cat, @pub, @active)";

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@pat", pattern),
                new SqlParameter("@canon", (rule.CanonicalName ?? string.Empty).Trim()),
                new SqlParameter("@cat", (rule.Category ?? string.Empty).Trim()),
                new SqlParameter("@pub", (rule.DefaultPublisher ?? string.Empty).Trim()),
                new SqlParameter("@active", rule.IsActive));
            InvalidateRulesCache();
            return rows > 0;
        }

        public async Task<bool> UpdateCatalogRuleAsync(SoftwareCatalogRule rule)
        {
            CurrentUser.EnsureAdmin("修改软件归一化规则");
            if (rule == null) throw new ArgumentNullException(nameof(rule));
            string pattern = (rule.MatchPattern ?? string.Empty).Trim();
            ValidateRegexPattern(pattern);

            await EnsureSoftwarePolicyTableAsync();
            string sql = @"
                UPDATE Software_Catalog_Rules
                SET Match_Pattern = @pat,
                    Canonical_Name = @canon,
                    Category = @cat,
                    Default_Publisher = @pub,
                    Is_Active = @active
                WHERE Rule_Id = @id";

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@id", rule.RuleId),
                new SqlParameter("@pat", pattern),
                new SqlParameter("@canon", (rule.CanonicalName ?? string.Empty).Trim()),
                new SqlParameter("@cat", (rule.Category ?? string.Empty).Trim()),
                new SqlParameter("@pub", (rule.DefaultPublisher ?? string.Empty).Trim()),
                new SqlParameter("@active", rule.IsActive));
            InvalidateRulesCache();
            return rows > 0;
        }

        public async Task<bool> DeleteCatalogRuleAsync(int ruleId)
        {
            CurrentUser.EnsureAdmin("删除软件归一化规则");
            await EnsureSoftwarePolicyTableAsync();
            string sql = "DELETE FROM Software_Catalog_Rules WHERE Rule_Id = @id";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@id", ruleId));
            InvalidateRulesCache();
            return rows > 0;
        }

        public async Task<bool> SaveCatalogRuleAsync(SoftwareCatalogRule rule)
        {
            CurrentUser.EnsureAdmin("维护软件归一化规则");
            return rule.RuleId > 0 ? await UpdateCatalogRuleAsync(rule) : await AddCatalogRuleAsync(rule);
        }

        #endregion

        #region 现有黑名单与策略管理方法 (保持完全向下兼容)

        public async Task<List<SoftwarePolicy>> GetSoftwarePoliciesAsync(string? policyType = null)
        {
            await EnsureSoftwarePolicyTableAsync();

            string type = (policyType ?? string.Empty).Trim();
            string sql = @"
                SELECT Policy_Id, Software_Pattern, Policy_Type, Max_Seats, Risk_Level, Remark, Created_At, Updated_At
                FROM Software_Policies
                WHERE (@type = '' OR Policy_Type = @type)
                ORDER BY Created_At DESC";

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
                    MaxSeats = row["Max_Seats"] is int s ? s : Convert.ToInt32(row["Max_Seats"]),
                    RiskLevel = row["Risk_Level"]?.ToString() ?? RiskLevels.High,
                    Remark = row["Remark"]?.ToString() ?? string.Empty,
                    CreatedAt = Convert.ToDateTime(row["Created_At"]),
                    UpdatedAt = Convert.ToDateTime(row["Updated_At"])
                });
            }
            return list;
        }

        public async Task<bool> AddPolicyAsync(SoftwarePolicy policy)
        {
            CurrentUser.EnsureAdmin("新增软件合规策略");
            if (policy == null) throw new ArgumentNullException(nameof(policy));
            if (string.IsNullOrWhiteSpace(policy.SoftwarePattern))
                throw new ArgumentException("软件匹配特征词不能为空。", nameof(policy));

            await EnsureSoftwarePolicyTableAsync();
            string sql = @"
                INSERT INTO Software_Policies (Software_Pattern, Policy_Type, Max_Seats, Risk_Level, Remark, Created_At, Updated_At)
                VALUES (@pattern, @type, @seats, @level, @remark, GETDATE(), GETDATE())";

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@pattern", policy.SoftwarePattern.Trim()),
                new SqlParameter("@type", policy.PolicyType),
                new SqlParameter("@seats", Math.Max(0, policy.MaxSeats)),
                new SqlParameter("@level", policy.RiskLevel),
                new SqlParameter("@remark", (policy.Remark ?? string.Empty).Trim()));
            return rows > 0;
        }

        public async Task<bool> UpdatePolicyAsync(SoftwarePolicy policy)
        {
            CurrentUser.EnsureAdmin("修改软件合规策略");
            if (policy == null) throw new ArgumentNullException(nameof(policy));
            if (string.IsNullOrWhiteSpace(policy.SoftwarePattern))
                throw new ArgumentException("软件匹配特征词不能为空。", nameof(policy));

            await EnsureSoftwarePolicyTableAsync();
            string sql = @"
                UPDATE Software_Policies
                SET Software_Pattern = @pattern,
                    Policy_Type = @type,
                    Max_Seats = @seats,
                    Risk_Level = @level,
                    Remark = @remark,
                    Updated_At = GETDATE()
                WHERE Policy_Id = @id";

            int rows = await SqlHelper.ExecuteNonQueryAsync(sql,
                new SqlParameter("@id", policy.PolicyId),
                new SqlParameter("@pattern", policy.SoftwarePattern.Trim()),
                new SqlParameter("@type", policy.PolicyType),
                new SqlParameter("@seats", Math.Max(0, policy.MaxSeats)),
                new SqlParameter("@level", policy.RiskLevel),
                new SqlParameter("@remark", (policy.Remark ?? string.Empty).Trim()));
            return rows > 0;
        }

        public async Task<bool> DeletePolicyAsync(int policyId)
        {
            CurrentUser.EnsureAdmin("删除软件合规策略");
            await EnsureSoftwarePolicyTableAsync();
            string sql = "DELETE FROM Software_Policies WHERE Policy_Id = @id";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@id", policyId));
            return rows > 0;
        }

        public async Task<List<LicenseComplianceItem>> GetLicenseComplianceListAsync()
        {
            await EnsureSoftwarePolicyTableAsync();
            string sSite = ResolveSiteFilter(null);
            var policies = await GetSoftwarePoliciesAsync(SoftwarePolicyTypes.License);
            var result = new List<LicenseComplianceItem>();

            foreach (var p in policies)
            {
                if (string.IsNullOrWhiteSpace(p.SoftwarePattern)) continue;
                string escapedPattern = EscapeLike(p.SoftwarePattern.Trim());
                string sql = @"
                    SELECT COUNT(DISTINCT s.SW_No)
                    FROM Assets_Software s
                    INNER JOIN Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                    WHERE (s.Display_Name LIKE N'%' + @pattern + N'%' ESCAPE '\'
                           OR s.Canonical_Name LIKE N'%' + @pattern + N'%' ESCAPE '\')
                      AND (@site = '' OR m.Site = @site)";

                object? countObj = await SqlHelper.ExecuteScalarAsync(sql,
                    new SqlParameter("@pattern", escapedPattern),
                    new SqlParameter("@site", sSite));
                int installed = countObj != null && countObj != DBNull.Value ? Convert.ToInt32(countObj) : 0;

                result.Add(new LicenseComplianceItem
                {
                    PolicyId = p.PolicyId,
                    SoftwarePattern = p.SoftwarePattern,
                    MaxSeats = p.MaxSeats,
                    InstalledSeats = installed,
                    Remark = p.Remark
                });
            }

            return result.OrderByDescending(r => r.InstalledSeats > r.MaxSeats)
                         .ThenBy(r => r.RemainingSeats)
                         .ToList();
        }

        public async Task<List<RiskSoftwareAssetItem>> GetRiskAssetsListAsync(string? site = null, string? dept = null)
        {
            await EnsureSoftwarePolicyTableAsync();

            string sSite = ResolveSiteFilter(site);
            string sDept = (dept ?? string.Empty).Trim();
            if (sDept == "全部" || sDept == "全部部门") sDept = string.Empty;

            // 按 (SW_No, Display_Name) 去重，若命中多条黑名单策略，优先保留最高风险等级
            string sql = @"
                WITH RankedHits AS (
                    SELECT 
                        m.SW_No,
                        ISNULL(m.Host_Name, '') AS Host_Name,
                        ISNULL(m.Owner_Chinese_Name, '') AS Owner_Chinese_Name,
                        ISNULL(m.Department, '') AS Department,
                        ISNULL(m.Site, '') AS Site,
                        ISNULL(m.IP_Address, '') AS IP_Address,
                        s.Display_Name AS Software_Name,
                        ISNULL(s.Display_Version, '') AS Display_Version,
                        p.Risk_Level,
                        ISNULL(p.Remark, '') AS Risk_Reason,
                        ISNULL(s.Install_Date, '') AS Install_Date,
                        ISNULL(s.Install_Location, '') AS Install_Location,
                        ISNULL(CONVERT(VARCHAR(19), s.Collected_At, 120), '') AS Collected_At,
                        CASE p.Risk_Level WHEN N'高危' THEN 1 WHEN N'中危' THEN 2 ELSE 3 END AS Risk_Order,
                        ROW_NUMBER() OVER (
                            PARTITION BY m.SW_No, s.Display_Name
                            ORDER BY CASE p.Risk_Level WHEN N'高危' THEN 1 WHEN N'中危' THEN 2 ELSE 3 END ASC, p.Policy_Id ASC
                        ) AS rn
                    FROM Assets_Software s
                    INNER JOIN Software_Policies p
                        ON p.Policy_Type = 'Blacklist'
                       AND LEN(LTRIM(RTRIM(ISNULL(p.Software_Pattern, '')))) > 0
                       AND s.Display_Name LIKE N'%' + p.Software_Pattern + N'%'
                    INNER JOIN Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                    WHERE (@site = '' OR m.Site = @site)
                      AND (@dept = '' OR m.Department = @dept)
                )
                SELECT SW_No, Host_Name, Owner_Chinese_Name, Department, Site, IP_Address,
                       Software_Name, Display_Version, Risk_Level, Risk_Reason,
                       Install_Date, Install_Location, Collected_At
                FROM RankedHits
                WHERE rn = 1
                ORDER BY Risk_Order ASC, SW_No ASC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@site", sSite),
                new SqlParameter("@dept", sDept));

            List<RiskSoftwareAssetItem> list = new();
            if (dt == null) return list;

            foreach (DataRow row in dt.Rows)
            {
                list.Add(new RiskSoftwareAssetItem
                {
                    SwNo = row["SW_No"]?.ToString() ?? string.Empty,
                    HostName = row["Host_Name"]?.ToString() ?? string.Empty,
                    OwnerName = row["Owner_Chinese_Name"]?.ToString() ?? string.Empty,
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

        public async Task<List<RiskSoftwareAssetItem>> CheckRiskSoftwareForAssetAsync(string swNo)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return new List<RiskSoftwareAssetItem>();
            await EnsureSoftwarePolicyTableAsync();
            string sSite = ResolveSiteFilter(null);

            string sql = @"
                WITH RankedHits AS (
                    SELECT 
                        s.Display_Name AS Software_Name,
                        ISNULL(s.Display_Version, '') AS Display_Version,
                        p.Risk_Level,
                        ISNULL(p.Remark, '') AS Risk_Reason,
                        CASE p.Risk_Level WHEN N'高危' THEN 1 WHEN N'中危' THEN 2 ELSE 3 END AS Risk_Order,
                        ROW_NUMBER() OVER (
                            PARTITION BY s.Display_Name
                            ORDER BY CASE p.Risk_Level WHEN N'高危' THEN 1 WHEN N'中危' THEN 2 ELSE 3 END ASC, p.Policy_Id ASC
                        ) AS rn
                    FROM Assets_Software s
                    INNER JOIN Assets_Master m ON s.SW_No = m.SW_No AND (m.IsDeleted IS NULL OR m.IsDeleted = 0)
                    INNER JOIN Software_Policies p
                        ON p.Policy_Type = 'Blacklist'
                       AND LEN(LTRIM(RTRIM(ISNULL(p.Software_Pattern, '')))) > 0
                       AND s.Display_Name LIKE N'%' + p.Software_Pattern + N'%'
                    WHERE s.SW_No = @swNo
                      AND (@site = '' OR m.Site = @site)
                )
                SELECT Software_Name, Display_Version, Risk_Level, Risk_Reason
                FROM RankedHits
                WHERE rn = 1
                ORDER BY Risk_Order ASC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@site", sSite));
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

        public async Task<bool> SaveSoftwarePolicyAsync(SoftwarePolicy policy)
        {
            CurrentUser.EnsureAdmin("维护软件合规策略");
            return policy.PolicyId > 0 ? await UpdatePolicyAsync(policy) : await AddPolicyAsync(policy);
        }

        public async Task<bool> DeleteSoftwarePolicyAsync(int policyId)
        {
            CurrentUser.EnsureAdmin("删除软件合规策略");
            return await DeletePolicyAsync(policyId);
        }

        public async Task<bool> EnsureSoftwareTablesAsync() => await EnsureSoftwarePolicyTableAsync();

        public async Task<List<RiskSoftwareAssetItem>> GetRiskSoftwareAssetsAsync(string? site = null, string? dept = null)
            => await GetRiskAssetsListAsync(site, dept);

        public async Task<List<SoftwareChangeHistory>> GetSoftwareChangeHistoryAsync(string? keyword = null, string? actionType = null, int days = 0)
        {
            DateTime? fromDate = days > 0 ? DateTime.Now.Date.AddDays(-days) : null;
            return await GetSoftwareHistoryAsync(keyword, actionType, fromDate);
        }

        public async Task<List<HotfixAssetItem>> GetHotfixAssetsAsync(string? keyword = null, string? site = null, string? dept = null)
            => await GetHotfixesAsync(keyword, site, dept);

        public async Task<List<SecurityAssetItem>> GetSecurityAssetsAsync(string? site = null, string? dept = null)
            => await GetSecurityAssetListAsync(site, dept);

        #endregion
    }
}
