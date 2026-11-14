using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// 企业自动化分类规则引擎数据访问层 (CMDB Auto-Classification & IPAM Subnet Rules)
    /// </summary>
    public class ClassificationRepository
    {
        private static List<ClassificationRule>? _cachedRules;
        private static List<SubnetZoneRule>? _cachedSubnets;
        private static DateTime _rulesCacheTime = DateTime.MinValue;

        /// <summary>
        /// 确保 Classification_Rules 与 Subnet_Zone_Rules 表及 Assets 虚拟化/置信度字段存在
        /// </summary>
        public async Task<bool> EnsureClassificationSchemaAsync()
        {
            try
            {
                // 1. 分类规则表 Classification_Rules
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Classification_Rules') IS NULL
                    BEGIN
                        CREATE TABLE Classification_Rules (
                            Rule_Id INT IDENTITY(1,1) PRIMARY KEY,
                            Rule_Name NVARCHAR(100) NOT NULL,
                            Priority INT NOT NULL DEFAULT 100,
                            Is_Enabled BIT NOT NULL DEFAULT 1,
                            Description NVARCHAR(500) NULL,
                            Subnet_Cidr NVARCHAR(100) NULL,
                            Manufacturer_Pattern NVARCHAR(200) NULL,
                            Model_Pattern NVARCHAR(200) NULL,
                            Hostname_Pattern NVARCHAR(200) NULL,
                            Mac_Oui_Pattern NVARCHAR(100) NULL,
                            Ports_Pattern NVARCHAR(100) NULL,
                            Chassis_Types_Pattern NVARCHAR(100) NULL,
                            Snmp_Descr_Pattern NVARCHAR(200) NULL,
                            Target_Device_Type NVARCHAR(50) NULL,
                            Target_Network_Mode NVARCHAR(50) NULL,
                            Target_Is_Virtual BIT NULL,
                            Target_Virtual_Platform NVARCHAR(50) NULL,
                            Confidence INT NOT NULL DEFAULT 95,
                            Created_At DATETIME NOT NULL DEFAULT GETDATE(),
                            Updated_At DATETIME NOT NULL DEFAULT GETDATE()
                        );
                        CREATE INDEX IX_Classification_Rules_Priority ON Classification_Rules(Priority);

                        -- 插入全球IT经理级企业开箱即用高置信度分类规则种子
                        INSERT INTO Classification_Rules 
                        (Rule_Name, Priority, Is_Enabled, Description, Manufacturer_Pattern, Model_Pattern, Hostname_Pattern, Mac_Oui_Pattern, Ports_Pattern, Chassis_Types_Pattern, Snmp_Descr_Pattern, Target_Device_Type, Target_Network_Mode, Target_Is_Virtual, Target_Virtual_Platform, Confidence)
                        VALUES
                        (N'VMware 虚拟机节点', 10, 1, N'通过VMware OUI、Model与厂商识别虚拟计算资源', N'VMware', N'VMware|Virtual Platform', NULL, N'00:0C:29|00:50:56|00:05:69', NULL, NULL, NULL, N'虚拟机·计算节点', NULL, 1, N'VMware', 99),
                        (N'Hyper-V / Azure 虚机', 15, 1, N'微软虚拟化计算平台与云虚机', N'Microsoft Corporation', N'Virtual Machine|Hyper-V', NULL, N'00:15:5D', NULL, NULL, NULL, N'虚拟机·计算节点', NULL, 1, N'Hyper-V', 99),
                        (N'研华/西门子车间工控机', 20, 1, N'工业自动化、SMT与车间产线控制器，默认纳入生产受控隔离', N'Advantech|Siemens|EVOC|研华|研祥|西门子', N'IPC-|MIC-|AIMB-|SIMATIC', N'^SMT-|^MES-|^LINE-|^PLC-', NULL, NULL, NULL, NULL, N'工业工控机', N'生产网隔离', 0, N'物理机', 98),
                        (N'微型迷你主机 (NUC/Tiny)', 30, 1, N'Intel NUC或联想Tiny等桌面微型小主机', NULL, N'NUC|Mini PC|Tiny|Micro|QM7|DeskMini', NULL, NULL, NULL, NULL, NULL, N'微型迷你主机', NULL, 0, N'物理机', 95),
                        (N'一体机电脑 (All-in-One)', 35, 1, N'屏幕与主机一体化商用办公电脑', NULL, N'All-in-One|AIO|一体机|启天A|ThinkCentre M', NULL, NULL, NULL, NULL, NULL, N'一体电脑', NULL, 0, N'物理机', 95),
                        (N'网络打印机/数码复合机', 40, 1, N'开放 RAW 9100 / LPD 515 或特征包含主流打印品牌', NULL, N'LaserJet|PageWide|OfficeJet|DocuPrint|bizhub|ApeosPort|iR-ADV', NULL, NULL, N'9100|515|631', NULL, N'printer|laserjet|canon|epson|ricoh|xerox|brother|kyocera|pantum', N'网络打印机', N'办公网在线', 0, N'物理机', 96),
                        (N'企业核心/接入交换机', 50, 1, N'网络交换机与三层核心路由器', NULL, N'Catalyst|S57|RG-S|CloudEngine|EdgeSwitch', NULL, NULL, N'23|22', NULL, N'cisco|huawei|h3c|ruijie|vrp|switch|交换机', N'交换机', NULL, 0, N'物理机', 95),
                        (N'企业网络存储 NAS', 60, 1, N'群晖、威联通或TrueNAS网络存储设备', NULL, N'DiskStation|RackStation|QNAP|TrueNAS', NULL, NULL, NULL, NULL, N'synology|qnap|truenas|diskstation|网络存储', N'网络存储NAS', NULL, 0, N'物理机', 96),
                        (N'智能安防/IPC网络摄像机', 70, 1, N'海康威视、大华等安防IPC或NVR录像机', N'Hikvision|Dahua|海康|大华', N'DS-|IPC-|NVR|DVR', NULL, NULL, N'8000|554', NULL, N'hikvision|dahua|网络摄像机', N'安防监控', N'生产网隔离', 0, N'物理机', 96),
                        (N'物理机架式服务器', 80, 1, N'Dell/HPE/联想机架式与刀片物理服务器', N'Dell|HP|Hewlett|Lenovo|Inspur|浪潮', N'PowerEdge|ProLiant|ThinkSystem|NF5280', NULL, NULL, NULL, N'17|23|28', NULL, N'机架服务器', NULL, 0, N'物理机', 95),
                        (N'便携式笔记本电脑', 90, 1, N'Win32_SystemEnclosure ChassisTypes = 8/9/10/14', NULL, NULL, NULL, NULL, NULL, N'8|9|10|14', NULL, N'笔记本电脑', NULL, 0, N'物理机', 95),
                        (N'标准商用台式机', 100, 1, N'标准商用机箱与立式塔式电脑', NULL, NULL, NULL, NULL, NULL, N'3|4|5|6|7', NULL, N'台式电脑', NULL, 0, N'物理机', 90),
                        (N'移动智能平板与手持终端', 25, 1, N'苹果 iPad、联想小新Pad/TB系列、华为 MatePad、安卓平板与移动手持扫码终端', N'Apple|Lenovo|Huawei|Xiaomi|Samsung|Honor|OPPO|vivo|联想|华为|苹果|小米', N'iPad|TB[0-9]|Pad|Tab|MatePad|MediaPad|Galaxy Tab|MIIX|Yoga Duet|手持|PDA', N'Pad|iPad|Tablet|PDA|手持', NULL, NULL, N'11|30|31|32', N'android|harmonyos|ios|ipad|tablet|pad', N'平板电脑', N'办公网在线', 0, N'物理机', 98);
                    END");

                // 2. IPAM 网段与安全区域规划表 Subnet_Zone_Rules
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Subnet_Zone_Rules') IS NULL
                    BEGIN
                        CREATE TABLE Subnet_Zone_Rules (
                            Subnet_Id INT IDENTITY(1,1) PRIMARY KEY,
                            Subnet_Cidr NVARCHAR(100) NOT NULL,
                            Zone_Name NVARCHAR(100) NOT NULL,
                            Site NVARCHAR(100) NULL,
                            Dept NVARCHAR(100) NULL,
                            Network_Mode NVARCHAR(50) NOT NULL DEFAULT '办公网在线',
                            Default_Device_Type NVARCHAR(50) NULL DEFAULT '台式电脑',
                            Security_Level NVARCHAR(50) NOT NULL DEFAULT '受限隔离',
                            Remark NVARCHAR(255) NULL,
                            Is_Enabled BIT NOT NULL DEFAULT 1,
                            Created_At DATETIME NOT NULL DEFAULT GETDATE()
                        );
                        CREATE INDEX IX_Subnet_Zone_Rules_Cidr ON Subnet_Zone_Rules(Subnet_Cidr);

                        INSERT INTO Subnet_Zone_Rules (Subnet_Cidr, Zone_Name, Site, Dept, Network_Mode, Default_Device_Type, Security_Level, Remark)
                        VALUES
                        (N'10.190.48.0/24', N'SMT贴片一厂工控区', N'松山湖一期', N'制造一部', N'生产网隔离', N'工业工控机', N'生产受控隔离', N'贴片机与AOI工控机专有网段'),
                        (N'10.190.50.0/24', N'总部综合研发区', N'深圳总部', N'研发中心', N'办公网在线', N'台式电脑', N'核心研发网络', N'千兆桌面研发终端'),
                        (N'10.190.52.0/24', N'总装测试车间工控区', N'松山湖一期', N'制造二部', N'生产网隔离', N'工业工控机', N'生产受控隔离', N'测试台架与PLC主机专网'),
                        (N'10.190.54.0/24', N'行政与财务管理区', N'深圳总部', N'行政财务部', N'办公网在线', N'笔记本电脑', N'普通办公业务', N'移动办公与财务用网'),
                        (N'10.190.58.0/24', N'核心机房带外管理区', N'深圳总部', N'IT基础架构部', N'生产网隔离', N'网络设备', N'高密管理核心', N'交换机/iLO/带外网口');
                    END");

                // 3. 扩展 Assets 表虚拟化与置信度列
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('Assets') IS NOT NULL
                    BEGIN
                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Assets') AND name = 'Is_Virtual')
                            ALTER TABLE Assets ADD Is_Virtual BIT NOT NULL DEFAULT 0;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Assets') AND name = 'Virtual_Platform')
                            ALTER TABLE Assets ADD Virtual_Platform NVARCHAR(50) NULL DEFAULT '物理机';

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Assets') AND name = 'Classification_Confidence')
                            ALTER TABLE Assets ADD Classification_Confidence INT NULL DEFAULT 100;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('Assets') AND name = 'Classified_By_Rule')
                            ALTER TABLE Assets ADD Classified_By_Rule NVARCHAR(100) NULL;
                    END");

                // 4. 深信服 2026 年 CMDB 资产自动化识别与安全分类规则增量升级
                await UpgradeSangfor2026ClassificationRulesAsync();

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"EnsureClassificationSchemaAsync failed: {ex.Message}");
                return false;
            }
        }

        #region 深信服 2026 年 CMDB 智能资产分类规则体系

        private static readonly (string RuleName, int Priority, string Desc, string? Mfr, string? Model, string? Hostname, string? Mac, string? Ports, string? Chassis, string? Snmp, string TargetType, string? NetMode, bool? IsVirt, string? Platform, int Confidence)[] Sangfor2026ClassificationRules =
        {
            // 1. 深信服下一代防火墙与安全网关设备
            (
                "深信服安全设备 (NGAF/AC/aTrust/SIP)",
                18,
                "深信服下一代防火墙、上网行为管理网关、零信任网关与安全态势感知探针",
                "Sangfor|深信服",
                "NGAF|AC-|AF-|SIP-|aGate|AD-|EDR-|SG-",
                null,
                null,
                "4430|8443|443",
                null,
                "sangfor|深信服|ngaf|ac-|af-|sip|edr|agate",
                "网络设备",
                "管理网在线",
                false,
                "物理机",
                99
            ),

            // 2. AI 智算与 GPU 深度学习算力节点 (2026 算力中心核心)
            (
                "AI 智算与 GPU 深度学习服务器",
                12,
                "NVIDIA DGX/HGX 高密算力集群、国产昇腾/寒武纪 AI 大模型训练与推理节点",
                "NVIDIA|Inspur|Huawei|华为|浪潮",
                "DGX|HGX|A100|H100|H800|H20|B200|Atlas|昇腾|寒武纪",
                "^AI-|^GPU-|^TRAIN-|^INFER-|^LLM-",
                null,
                null,
                "17|23|28",
                null,
                "计算终端",
                "算力网隔离",
                false,
                "物理机",
                98
            ),

            // 3. 企业级 Wi-Fi 6/7 无线控制器与高密 AP
            (
                "企业级无线控制器与 AP 节点",
                48,
                "企业级 Wi-Fi 6/7 瘦 AP 与智能无线接入控制器",
                "Sangfor|Ruijie|Huawei|H3C|深信服|锐捷|华为|新华三",
                "AP-|WAP-|AirEngine|RG-AP|NAP-|WX-|AirOS",
                "^AP-|^WIFI-|^WAP-",
                null,
                null,
                null,
                "ap|wireless|access point|airengine|ruijie|sangfor",
                "网络设备",
                "办公网在线",
                false,
                "物理机",
                96
            ),

            // 4. 工业边缘网关与智能仓储 AGV 调度台
            (
                "工业边缘网关与 AGV 控制调度台",
                22,
                "工业物联网边缘网关、PLC 通信转接模块与智能仓储 AGV 自动化调度控制台",
                "Advantech|InHand|研华|映翰通|西门子",
                "Gateway|AR502|EG-|IR900|IG502",
                "^AGV-|^WMS-|^GW-|^IOT-|^SCADA-",
                null,
                null,
                null,
                "gateway|industrial|scada|plc|iot",
                "工业工控机",
                "生产网隔离",
                false,
                "物理机",
                97
            ),

            // 5. 云原生容器计算节点 (K8s/PVE/KVM/OpenStack)
            (
                "云原生容器计算宿主机",
                14,
                "Kubernetes 容器计算节点、Proxmox VE 或 OpenStack 虚拟化集群宿主机",
                null,
                "Proxmox|KVM|OpenStack",
                "^K8S-|^NODE-|^PVE-|^KVM-|^OPENSTACK-",
                null,
                "6443|10250|8006",
                null,
                null,
                "计算终端",
                "办公网在线",
                false,
                "物理机",
                97
            ),

            // 6. 移动智能平板与手持终端 (iPad/小新Pad/MatePad/Android/PDA)
            (
                "移动智能平板与手持终端",
                25,
                "苹果 iPad、联想小新Pad/TB系列、华为 MatePad、安卓平板与移动手持扫码终端",
                "Apple|Lenovo|Huawei|Xiaomi|Samsung|Honor|OPPO|vivo|联想|华为|苹果|小米",
                "iPad|TB[0-9]|Pad|Tab|MatePad|MediaPad|Galaxy Tab|MIIX|Yoga Duet|手持|PDA",
                "Pad|iPad|Tablet|PDA|手持",
                null,
                null,
                "11|30|31|32",
                "android|harmonyos|ios|ipad|tablet|pad",
                "平板电脑",
                "办公网在线",
                false,
                "物理机",
                98
            )
        };

        private async Task UpgradeSangfor2026ClassificationRulesAsync()
        {
            try
            {
                foreach (var r in Sangfor2026ClassificationRules)
                {
                    await SqlHelper.ExecuteNonQueryAsync(@"
                        IF NOT EXISTS (SELECT 1 FROM Classification_Rules WHERE Rule_Name = @name)
                        BEGIN
                            INSERT INTO Classification_Rules 
                            (Rule_Name, Priority, Is_Enabled, Description, Manufacturer_Pattern, Model_Pattern, Hostname_Pattern, Mac_Oui_Pattern, Ports_Pattern, Chassis_Types_Pattern, Snmp_Descr_Pattern, Target_Device_Type, Target_Network_Mode, Target_Is_Virtual, Target_Virtual_Platform, Confidence)
                            VALUES
                            (@name, @priority, 1, @desc, @mfr, @model, @host, @mac, @ports, @chassis, @snmp, @targetType, @netMode, @isVirt, @platform, @conf)
                        END",
                        new SqlParameter("@name", r.RuleName),
                        new SqlParameter("@priority", r.Priority),
                        new SqlParameter("@desc", (object?)r.Desc ?? DBNull.Value),
                        new SqlParameter("@mfr", (object?)r.Mfr ?? DBNull.Value),
                        new SqlParameter("@model", (object?)r.Model ?? DBNull.Value),
                        new SqlParameter("@host", (object?)r.Hostname ?? DBNull.Value),
                        new SqlParameter("@mac", (object?)r.Mac ?? DBNull.Value),
                        new SqlParameter("@ports", (object?)r.Ports ?? DBNull.Value),
                        new SqlParameter("@chassis", (object?)r.Chassis ?? DBNull.Value),
                        new SqlParameter("@snmp", (object?)r.Snmp ?? DBNull.Value),
                        new SqlParameter("@targetType", r.TargetType),
                        new SqlParameter("@netMode", (object?)r.NetMode ?? DBNull.Value),
                        new SqlParameter("@isVirt", (object?)r.IsVirt ?? DBNull.Value),
                        new SqlParameter("@platform", (object?)r.Platform ?? DBNull.Value),
                        new SqlParameter("@conf", r.Confidence));
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"UpgradeSangfor2026ClassificationRulesAsync 异常: {ex.Message}");
            }
        }

        #endregion

        /// <summary>
        /// 获取所有分类规则 (按优先级升序排，值越小越优先)
        /// </summary>
        public async Task<List<ClassificationRule>> GetAllRulesAsync(bool enabledOnly = false)
        {
            if (_cachedRules != null && (DateTime.Now - _rulesCacheTime).TotalMinutes < 5 && !enabledOnly)
            {
                return _cachedRules;
            }

            var list = new List<ClassificationRule>();
            string sql = "SELECT * FROM Classification_Rules " +
                         (enabledOnly ? "WHERE Is_Enabled = 1 " : "") +
                         "ORDER BY Priority ASC, Rule_Id ASC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql);
            foreach (DataRow row in dt.Rows)
            {
                list.Add(new ClassificationRule
                {
                    RuleId = Convert.ToInt32(row["Rule_Id"]),
                    RuleName = row["Rule_Name"]?.ToString() ?? "",
                    Priority = Convert.ToInt32(row["Priority"]),
                    IsEnabled = Convert.ToBoolean(row["Is_Enabled"]),
                    Description = row["Description"]?.ToString() ?? "",
                    SubnetCidr = row["Subnet_Cidr"]?.ToString(),
                    ManufacturerPattern = row["Manufacturer_Pattern"]?.ToString(),
                    ModelPattern = row["Model_Pattern"]?.ToString(),
                    HostnamePattern = row["Hostname_Pattern"]?.ToString(),
                    MacOuiPattern = row["Mac_Oui_Pattern"]?.ToString(),
                    PortsPattern = row["Ports_Pattern"]?.ToString(),
                    ChassisTypesPattern = row["Chassis_Types_Pattern"]?.ToString(),
                    SnmpDescrPattern = row["Snmp_Descr_Pattern"]?.ToString(),
                    TargetDeviceType = row["Target_Device_Type"]?.ToString(),
                    TargetNetworkMode = row["Target_Network_Mode"]?.ToString(),
                    TargetIsVirtual = row["Target_Is_Virtual"] != DBNull.Value ? Convert.ToBoolean(row["Target_Is_Virtual"]) : null,
                    TargetVirtualPlatform = row["Target_Virtual_Platform"]?.ToString(),
                    Confidence = Convert.ToInt32(row["Confidence"]),
                    CreatedAt = Convert.ToDateTime(row["Created_At"]),
                    UpdatedAt = Convert.ToDateTime(row["Updated_At"])
                });
            }

            if (!enabledOnly)
            {
                _cachedRules = list;
                _rulesCacheTime = DateTime.Now;
            }

            return list;
        }

        /// <summary>
        /// 获取所有 IPAM 网段安全区域规则
        /// </summary>
        public async Task<List<SubnetZoneRule>> GetAllSubnetRulesAsync(bool enabledOnly = false)
        {
            if (_cachedSubnets != null && (DateTime.Now - _rulesCacheTime).TotalMinutes < 5 && !enabledOnly)
            {
                return _cachedSubnets;
            }

            var list = new List<SubnetZoneRule>();
            string sql = "SELECT * FROM Subnet_Zone_Rules " +
                         (enabledOnly ? "WHERE Is_Enabled = 1 " : "") +
                         "ORDER BY Subnet_Id ASC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql);
            foreach (DataRow row in dt.Rows)
            {
                list.Add(new SubnetZoneRule
                {
                    SubnetId = Convert.ToInt32(row["Subnet_Id"]),
                    SubnetCidr = row["Subnet_Cidr"]?.ToString() ?? "",
                    ZoneName = row["Zone_Name"]?.ToString() ?? "",
                    Site = row["Site"]?.ToString() ?? "",
                    Dept = row["Dept"]?.ToString() ?? "",
                    NetworkMode = row["Network_Mode"]?.ToString() ?? "办公网在线",
                    DefaultDeviceType = row["Default_Device_Type"]?.ToString() ?? "台式电脑",
                    SecurityLevel = row["Security_Level"]?.ToString() ?? "受限隔离",
                    Remark = row["Remark"]?.ToString() ?? "",
                    IsEnabled = Convert.ToBoolean(row["Is_Enabled"]),
                    CreatedAt = Convert.ToDateTime(row["Created_At"])
                });
            }

            if (!enabledOnly)
            {
                _cachedSubnets = list;
            }

            return list;
        }

        /// <summary>
        /// 新增或更新分类规则
        /// </summary>
        public async Task<int> SaveRuleAsync(ClassificationRule rule)
        {
            _cachedRules = null;
            if (rule.RuleId == 0)
            {
                string sql = @"
                    INSERT INTO Classification_Rules 
                    (Rule_Name, Priority, Is_Enabled, Description, Subnet_Cidr, Manufacturer_Pattern, Model_Pattern, Hostname_Pattern, Mac_Oui_Pattern, Ports_Pattern, Chassis_Types_Pattern, Snmp_Descr_Pattern, Target_Device_Type, Target_Network_Mode, Target_Is_Virtual, Target_Virtual_Platform, Confidence, Created_At, Updated_At)
                    VALUES 
                    (@name, @priority, @enabled, @desc, @subnet, @mfg, @model, @host, @oui, @ports, @chassis, @snmp, @targetType, @targetMode, @targetVirt, @targetPlatform, @confidence, GETDATE(), GETDATE());
                    SELECT SCOPE_IDENTITY();";
                object result = await SqlHelper.ExecuteScalarAsync(sql, GetRuleParameters(rule));
                return Convert.ToInt32(result);
            }
            else
            {
                string sql = @"
                    UPDATE Classification_Rules SET
                        Rule_Name = @name,
                        Priority = @priority,
                        Is_Enabled = @enabled,
                        Description = @desc,
                        Subnet_Cidr = @subnet,
                        Manufacturer_Pattern = @mfg,
                        Model_Pattern = @model,
                        Hostname_Pattern = @host,
                        Mac_Oui_Pattern = @oui,
                        Ports_Pattern = @ports,
                        Chassis_Types_Pattern = @chassis,
                        Snmp_Descr_Pattern = @snmp,
                        Target_Device_Type = @targetType,
                        Target_Network_Mode = @targetMode,
                        Target_Is_Virtual = @targetVirt,
                        Target_Virtual_Platform = @targetPlatform,
                        Confidence = @confidence,
                        Updated_At = GETDATE()
                    WHERE Rule_Id = @id;";
                var pList = GetRuleParameters(rule).ToList();
                pList.Add(new SqlParameter("@id", rule.RuleId));
                return await SqlHelper.ExecuteNonQueryAsync(sql, pList.ToArray());
            }
        }

        /// <summary>
        /// 删除分类规则
        /// </summary>
        public async Task<bool> DeleteRuleAsync(int ruleId)
        {
            _cachedRules = null;
            int count = await SqlHelper.ExecuteNonQueryAsync("DELETE FROM Classification_Rules WHERE Rule_Id = @id", new SqlParameter("@id", ruleId));
            return count > 0;
        }

        /// <summary>
        /// 保存或更新 IPAM 网段区域规则
        /// </summary>
        public async Task<int> SaveSubnetRuleAsync(SubnetZoneRule rule)
        {
            _cachedSubnets = null;
            if (rule.SubnetId == 0)
            {
                string sql = @"
                    INSERT INTO Subnet_Zone_Rules 
                    (Subnet_Cidr, Zone_Name, Site, Dept, Network_Mode, Default_Device_Type, Security_Level, Remark, Is_Enabled, Created_At)
                    VALUES 
                    (@cidr, @zone, @site, @dept, @netMode, @devType, @secLevel, @remark, @enabled, GETDATE());
                    SELECT SCOPE_IDENTITY();";
                var ps = new[]
                {
                    new SqlParameter("@cidr", rule.SubnetCidr),
                    new SqlParameter("@zone", rule.ZoneName),
                    new SqlParameter("@site", (object?)rule.Site ?? DBNull.Value),
                    new SqlParameter("@dept", (object?)rule.Dept ?? DBNull.Value),
                    new SqlParameter("@netMode", rule.NetworkMode),
                    new SqlParameter("@devType", (object?)rule.DefaultDeviceType ?? DBNull.Value),
                    new SqlParameter("@secLevel", rule.SecurityLevel),
                    new SqlParameter("@remark", (object?)rule.Remark ?? DBNull.Value),
                    new SqlParameter("@enabled", rule.IsEnabled)
                };
                object result = await SqlHelper.ExecuteScalarAsync(sql, ps);
                return Convert.ToInt32(result);
            }
            else
            {
                string sql = @"
                    UPDATE Subnet_Zone_Rules SET
                        Subnet_Cidr = @cidr,
                        Zone_Name = @zone,
                        Site = @site,
                        Dept = @dept,
                        Network_Mode = @netMode,
                        Default_Device_Type = @devType,
                        Security_Level = @secLevel,
                        Remark = @remark,
                        Is_Enabled = @enabled
                    WHERE Subnet_Id = @id;";
                var ps = new[]
                {
                    new SqlParameter("@id", rule.SubnetId),
                    new SqlParameter("@cidr", rule.SubnetCidr),
                    new SqlParameter("@zone", rule.ZoneName),
                    new SqlParameter("@site", (object?)rule.Site ?? DBNull.Value),
                    new SqlParameter("@dept", (object?)rule.Dept ?? DBNull.Value),
                    new SqlParameter("@netMode", rule.NetworkMode),
                    new SqlParameter("@devType", (object?)rule.DefaultDeviceType ?? DBNull.Value),
                    new SqlParameter("@secLevel", rule.SecurityLevel),
                    new SqlParameter("@remark", (object?)rule.Remark ?? DBNull.Value),
                    new SqlParameter("@enabled", rule.IsEnabled)
                };
                return await SqlHelper.ExecuteNonQueryAsync(sql, ps);
            }
        }

        /// <summary>
        /// 删除 IPAM 网段区域规则
        /// </summary>
        public async Task<bool> DeleteSubnetRuleAsync(int subnetId)
        {
            _cachedSubnets = null;
            int count = await SqlHelper.ExecuteNonQueryAsync("DELETE FROM Subnet_Zone_Rules WHERE Subnet_Id = @id", new SqlParameter("@id", subnetId));
            return count > 0;
        }

        private SqlParameter[] GetRuleParameters(ClassificationRule r)
        {
            return new[]
            {
                new SqlParameter("@name", r.RuleName),
                new SqlParameter("@priority", r.Priority),
                new SqlParameter("@enabled", r.IsEnabled),
                new SqlParameter("@desc", (object?)r.Description ?? DBNull.Value),
                new SqlParameter("@subnet", (object?)r.SubnetCidr ?? DBNull.Value),
                new SqlParameter("@mfg", (object?)r.ManufacturerPattern ?? DBNull.Value),
                new SqlParameter("@model", (object?)r.ModelPattern ?? DBNull.Value),
                new SqlParameter("@host", (object?)r.HostnamePattern ?? DBNull.Value),
                new SqlParameter("@oui", (object?)r.MacOuiPattern ?? DBNull.Value),
                new SqlParameter("@ports", (object?)r.PortsPattern ?? DBNull.Value),
                new SqlParameter("@chassis", (object?)r.ChassisTypesPattern ?? DBNull.Value),
                new SqlParameter("@snmp", (object?)r.SnmpDescrPattern ?? DBNull.Value),
                new SqlParameter("@targetType", (object?)r.TargetDeviceType ?? DBNull.Value),
                new SqlParameter("@targetMode", (object?)r.TargetNetworkMode ?? DBNull.Value),
                new SqlParameter("@targetVirt", (object?)r.TargetIsVirtual ?? DBNull.Value),
                new SqlParameter("@targetPlatform", (object?)r.TargetVirtualPlatform ?? DBNull.Value),
                new SqlParameter("@confidence", r.Confidence)
            };
        }

        /// <summary>
        /// 规则仿真试运行 (Dry-Run)：评估全部存量资产在最新规则集下的重新判定情况，不修改数据库
        /// </summary>
        public async Task<ClassificationDryRunResult> DryRunClassificationAsync(
            List<ClassificationRule>? rules = null,
            List<SubnetZoneRule>? subnets = null)
        {
            rules ??= await GetAllRulesAsync(enabledOnly: true);
            subnets ??= await GetAllSubnetRulesAsync(enabledOnly: true);

            var repo = new AssetRepository();
            var assets = await repo.GetFilteredAssetListAsync("", "", "", "", showRetired: false, searchKey: "", onlySuspicious: false);

            var result = new ClassificationDryRunResult
            {
                TotalEvaluated = assets.Count
            };

            foreach (var a in assets)
            {
                var decision = AssetClassificationEngine.Evaluate(a, rules, subnets);

                var item = new ClassificationChangeItem
                {
                    SwNo = a.SwNo,
                    HostName = a.HostName,
                    IPAddress = a.IPAddress,
                    MacAddress = a.MacAddress,
                    Model = a.Model,
                    Dept = a.Department,
                    OldDeviceType = a.DeviceType ?? "",
                    NewDeviceType = decision.DeviceType ?? a.DeviceType ?? "",
                    OldNetworkMode = a.NetworkMode ?? "办公网在线",
                    NewNetworkMode = decision.NetworkMode ?? a.NetworkMode ?? "办公网在线",
                    OldIsVirtual = a.IsVirtual,
                    NewIsVirtual = decision.IsVirtual,
                    OldPlatform = a.VirtualPlatform ?? "物理机",
                    NewPlatform = decision.VirtualPlatform ?? "物理机",
                    MatchedRuleName = decision.MatchedRuleName,
                    Confidence = decision.Confidence
                };

                if (item.NewIsVirtual) result.VirtualCount++;
                if (item.NewDeviceType.Contains("工控")) result.IndustrialCount++;
                if (item.Confidence < 60) result.ShadowItCount++;

                if (!string.IsNullOrEmpty(decision.MatchedRuleName) && decision.MatchedRuleName != "未匹配规则")
                {
                    result.MatchedCount++;
                }

                if (item.HasChanged)
                {
                    result.ChangedCount++;
                }

                result.Changes.Add(item);
            }

            return result;
        }

        /// <summary>
        /// 批量应用试运行对账决策至真实数据库
        /// </summary>
        public async Task<int> ApplyClassificationBatchAsync(List<ClassificationChangeItem> changes, string operatorName)
        {
            int updated = 0;
            var changedList = changes.Where(c => c.HasChanged).ToList();

            foreach (var item in changedList)
            {
                string sql = @"
                    UPDATE Assets SET
                        Device_Type = @devType,
                        Network_Mode = @netMode,
                        Is_Virtual = @isVirt,
                        Virtual_Platform = @platform,
                        Classification_Confidence = @conf,
                        Classified_By_Rule = @rule,
                        Updated_At = GETDATE()
                    WHERE SW_No = @swNo";

                var ps = new[]
                {
                    new SqlParameter("@devType", item.NewDeviceType),
                    new SqlParameter("@netMode", item.NewNetworkMode),
                    new SqlParameter("@isVirt", item.NewIsVirtual),
                    new SqlParameter("@platform", item.NewPlatform),
                    new SqlParameter("@conf", item.Confidence),
                    new SqlParameter("@rule", item.MatchedRuleName),
                    new SqlParameter("@swNo", item.SwNo)
                };

                int r = await SqlHelper.ExecuteNonQueryAsync(sql, ps);
                if (r > 0) updated++;
            }

            return updated;
        }
    }
}
