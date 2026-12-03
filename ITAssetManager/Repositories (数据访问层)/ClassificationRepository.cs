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
                    END

                    -- 确保 Classification_Rules 正则与描述字段支持大容量多型号匹配
                    IF OBJECT_ID('Classification_Rules') IS NOT NULL
                    BEGIN
                        ALTER TABLE Classification_Rules ALTER COLUMN Model_Pattern NVARCHAR(1000) NULL;
                        ALTER TABLE Classification_Rules ALTER COLUMN Manufacturer_Pattern NVARCHAR(500) NULL;
                        ALTER TABLE Classification_Rules ALTER COLUMN Hostname_Pattern NVARCHAR(500) NULL;
                        ALTER TABLE Classification_Rules ALTER COLUMN Snmp_Descr_Pattern NVARCHAR(500) NULL;
                        ALTER TABLE Classification_Rules ALTER COLUMN Description NVARCHAR(1000) NULL;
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
                        (N'10.190.48.0/24', N'核心网络与基础设施区', N'总部园区', N'网络与IT运维', N'数据中心DMZ', N'网络设备', N'高密管理核心', N'核心与汇聚交换机、防火墙、深信服网关、无线AC/AP管理与基础设施服务器'),
                        (N'10.190.50.0/24', N'IP语音电话专网', N'总部园区', N'综合运维', N'办公网在线', N'网络设备', N'受控业务网络', N'企业VoIP话机、语音网关与呼叫中心专网'),
                        (N'10.190.51.0/24', N'核心业务服务器区', N'总部园区', N'数据中心', N'数据中心DMZ', N'机架服务器', N'高密管理核心', N'企业核心业务系统、数据库、虚拟化与应用服务器集群'),
                        (N'10.190.52.0/24', N'二楼有线办公网', N'总部园区', N'二楼办公区', N'办公网在线', N'台式电脑', N'普通办公业务', N'二楼桌面工位有线网络连接'),
                        (N'10.190.53.0/24', N'三楼有线办公网', N'总部园区', N'三楼办公区', N'办公网在线', N'台式电脑', N'普通办公业务', N'三楼桌面工位有线网络连接'),
                        (N'10.190.54.0/24', N'四楼有线办公网', N'总部园区', N'四楼研发部', N'办公网在线', N'台式电脑', N'普通办公研发', N'四楼研发与技术部门桌面工位有线网络连接'),
                        (N'10.190.55.0/24', N'五楼有线办公网', N'总部园区', N'五楼研发部', N'办公网在线', N'台式电脑', N'普通办公研发', N'五楼研发与技术部门桌面工位有线网络连接'),
                        (N'10.190.56.0/24', N'六楼有线办公网', N'总部园区', N'六楼管理部', N'办公网在线', N'台式电脑', N'普通办公业务', N'六楼高管与职能管理部门桌面工位有线网络连接'),
                        (N'10.190.58.0/24', N'企业员工无线网络', N'总部园区', N'全员通用', N'办公网在线', N'笔记本电脑', N'普通办公业务', N'全网员工WiFi无线覆盖，支持笔记本、小新Pad/iPad平板、智能手机等多终端无缝漫游'),
                        (N'10.190.59.0/24', N'外部访客无线隔离', N'总部园区', N'对外接待', N'办公网在线', N'平板电脑', N'访客外包网段', N'访客/供应商/外包无线Portal认证专网，需凭专属账号密码登录，严格禁止互访内网及横向移动'),
                        (N'10.190.60.0/24', N'MES车间制造专网', N'制造基地', N'智能制造部', N'生产网隔离', N'工业工控机', N'生产受控隔离', N'生产车间MES系统、产线工控机与PLC专网，与办公网物理/逻辑严格隔离，免于失联超时告警');
                    END");

                // 3. 扩展 Assets_Master 表虚拟化、置信度与网络模式列
                await SqlHelper.ExecuteNonQueryAsync(@"
                    IF OBJECT_ID('dbo.Assets_Master') IS NOT NULL
                    BEGIN
                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Assets_Master') AND name = 'Is_Virtual')
                            ALTER TABLE dbo.Assets_Master ADD Is_Virtual BIT NOT NULL DEFAULT 0;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Assets_Master') AND name = 'Virtual_Platform')
                            ALTER TABLE dbo.Assets_Master ADD Virtual_Platform NVARCHAR(50) NULL DEFAULT '物理机';

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Assets_Master') AND name = 'Classification_Confidence')
                            ALTER TABLE dbo.Assets_Master ADD Classification_Confidence INT NULL DEFAULT 100;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Assets_Master') AND name = 'Classified_By_Rule')
                            ALTER TABLE dbo.Assets_Master ADD Classified_By_Rule NVARCHAR(100) NULL;

                        IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.Assets_Master') AND name = 'Network_Mode')
                            ALTER TABLE dbo.Assets_Master ADD Network_Mode NVARCHAR(50) NULL DEFAULT '办公网在线';
                    END");

                // 4. 深信服 2026 年 CMDB 资产自动化识别与安全分类规则增量升级
                await UpgradeSangfor2026ClassificationRulesAsync();

                // 5. 按照企业网络规划架构同步与对齐 11 大标准 IPAM 网段安全区域
                if (CurrentUser.IsAdmin) await SyncStandardSubnetZoneRulesAsync();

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

            // 6. 移动智能平板与手持终端 (按型号与厂商识别，如 iPad/小新Pad/MatePad/Android)
            (
                "移动智能平板与手持终端",
                25,
                "苹果 iPad、联想小新Pad/TB系列、华为 MatePad、安卓平板与移动手持扫码终端",
                "Apple|Lenovo|Huawei|Xiaomi|Samsung|Honor|OPPO|vivo|联想|华为|苹果|小米",
                "iPad|TB[0-9]|Pad|Tab|MatePad|MediaPad|Galaxy Tab|MIIX|Yoga Duet|手持|PDA",
                null,
                null,
                null,
                null,
                null,
                "平板电脑",
                "办公网在线",
                false,
                "物理机",
                99
            ),

            // 7. 移动平板与智能终端 (按主机名特征识别)
            (
                "移动智能终端 (主机名特征)",
                26,
                "主机名包含 Pad、iPad、Tablet、PDA 或 手持 的移动智能设备",
                null,
                null,
                "Pad|iPad|Tablet|PDA|手持",
                null,
                null,
                null,
                null,
                "平板电脑",
                "办公网在线",
                false,
                "物理机",
                96
            ),

            // 8. 企业级网络存储与 SAN/DAS 阵列 (Dell PowerVault / EMC / NetApp / OceanStor / Synology)
            (
                "企业级网络存储与SAN阵列",
                55,
                "Dell PowerVault ME系列 (ME5012/ME5024/ME4012)、EMC Unity/PowerStore、NetApp、华为OceanStor及企业级NAS/SAN存储阵列",
                "Dell|EMC|NetApp|Inspur|Huawei|华为|浪潮|联想|Lenovo|HP|HPE|Synology|QNAP|TrueNAS|群晖|威联通",
                "ME[0-9]{4}|ME[45][0-9]{3}|PowerVault|Unity|StoreOnce|OceanStor|NetApp|FAS[0-9]|AFF|DiskStation|RackStation|QNAP|TrueNAS|MD[0-9]{4}|PowerStore|PowerScale|Isilon|XtremIO|SC[0-9]{4}|MSA[0-9]|3PAR|Nimble|Primera|Alletra|AS[0-9]{4}",
                null,
                null,
                null,
                null,
                null,
                "网络存储NAS",
                null,
                false,
                "物理机",
                99
            ),

            // 9. IBM 与联想 System x / ThinkSystem 机架服务器
            (
                "IBM与联想System-x机架服务器",
                75,
                "IBM与联想 System x 系列 (x3250/x3550/x3650/x3850/x3950/Flex) 企业级机架式服务器",
                "IBM|Lenovo|联想",
                "System\\s*[Xx]|x3[0-9]{3}|x3250|x3550|x3650|x3850|x3950|ThinkSystem|ThinkServer|BladeCenter|Flex\\s*System|xSeries",
                null,
                null,
                null,
                null,
                null,
                "机架服务器",
                null,
                false,
                "物理机",
                99
            ),

            // 10. 数据中心与 ICT 自建/组装服务器 (ICT Assembled Servers)
            (
                "数据中心与ICT自建服务器",
                78,
                "ICT部门与数据中心自建/组装服务器 (如 smtapms/FileServer/ESXi/PVE/私有服务节点)",
                null,
                "Assemble|组装|自定义|Custom|OEM",
                "(?i)(.*(server|svr|apms|fileserver|file|nas|backup|smt|esxi|pve|dc|vcenter|db|app).*|^[A-Z0-9]+-(ESXi|SVR|SRV|DB|APP|WSD).*|smtapms)",
                null,
                null,
                null,
                null,
                "机架服务器",
                null,
                false,
                "物理机",
                92
            ),

            // 11. 物理机架式服务器 (通用规则强化升级)
            (
                "物理机架式服务器",
                80,
                "Dell PowerEdge、HPE ProLiant、IBM/联想、浪潮、华为、新华三等机架式与刀片物理服务器",
                "Dell|HP|Hewlett|Lenovo|IBM|Inspur|浪潮|Huawei|华为|H3C|新华三|Supermicro|超微|Cisco|思科|曙光|Sugon",
                "PowerEdge|ProLiant|ThinkSystem|ThinkServer|System\\s*[Xx]|x3[0-9]{3}|NF[0-9]{4}|RH[0-9]{4}|FusionServer|TaiShan|UniServer|SuperServer|SYS-|R[0-9]{4}|DL[0-9]{2,3}|BL[0-9]{2,3}|ML[0-9]{2,3}",
                null,
                null,
                null,
                null,
                null,
                "机架服务器",
                null,
                false,
                "物理机",
                98
            ),

            // 12. 企业网络存储 NAS (规则库强化)
            (
                "企业网络存储 NAS",
                60,
                "群晖、威联通、TrueNAS或企业级网络存储NAS设备",
                null,
                "DiskStation|RackStation|QNAP|TrueNAS|FreeNAS|ReadyNAS|ME[0-9]{4}|PowerVault",
                null,
                null,
                null,
                null,
                "synology|qnap|truenas|diskstation|网络存储|storage|nas",
                "网络存储NAS",
                null,
                false,
                "物理机",
                96
            )
        };

        private async Task UpgradeSangfor2026ClassificationRulesAsync()
        {
            try
            {
                foreach (var r in Sangfor2026ClassificationRules)
                {
                    await SqlHelper.ExecuteNonQueryAsync(@"
                        IF EXISTS (SELECT 1 FROM Classification_Rules WHERE Rule_Name = @name)
                        BEGIN
                            UPDATE Classification_Rules SET
                                Priority = @priority,
                                Description = @desc,
                                Manufacturer_Pattern = @mfr,
                                Model_Pattern = @model,
                                Hostname_Pattern = @host,
                                Mac_Oui_Pattern = @mac,
                                Ports_Pattern = @ports,
                                Chassis_Types_Pattern = @chassis,
                                Snmp_Descr_Pattern = @snmp,
                                Target_Device_Type = @targetType,
                                Target_Network_Mode = @netMode,
                                Target_Is_Virtual = @isVirt,
                                Target_Virtual_Platform = @platform,
                                Confidence = @conf,
                                Updated_At = GETDATE()
                            WHERE Rule_Name = @name;
                        END
                        ELSE
                        BEGIN
                            INSERT INTO Classification_Rules 
                            (Rule_Name, Priority, Is_Enabled, Description, Manufacturer_Pattern, Model_Pattern, Hostname_Pattern, Mac_Oui_Pattern, Ports_Pattern, Chassis_Types_Pattern, Snmp_Descr_Pattern, Target_Device_Type, Target_Network_Mode, Target_Is_Virtual, Target_Virtual_Platform, Confidence)
                            VALUES
                            (@name, @priority, 1, @desc, @mfr, @model, @host, @mac, @ports, @chassis, @snmp, @targetType, @netMode, @isVirt, @platform, @conf);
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
                _cachedRules = null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"UpgradeSangfor2026ClassificationRulesAsync 异常: {ex.Message}");
            }
        }

        #endregion

        #region 企业 11 大标准 IPAM 网段安全区域规范体系

        private static readonly (string Cidr, string ZoneName, string Site, string Dept, string NetMode, string DevType, string SecLevel, string Remark)[] StandardEnterpriseSubnets =
        {
            // 1. VLAN 48: 交换机/防火墙/深信服/AC/AP/服务器等核心基础设施
            (
                "10.190.48.0/24",
                "核心网络与基础设施区",
                "总部园区",
                "网络与IT运维",
                "数据中心DMZ",
                "网络设备",
                "高密管理核心",
                "核心与汇聚交换机、防火墙、深信服网关、无线AC/AP管理与基础设施服务器"
            ),

            // 2. VLAN 50: IP语音电话专网
            (
                "10.190.50.0/24",
                "IP语音电话专网",
                "总部园区",
                "综合运维",
                "办公网在线",
                "网络设备",
                "受控业务网络",
                "企业VoIP话机、语音网关与呼叫中心专网"
            ),

            // 3. VLAN 51: 核心业务服务器区
            (
                "10.190.51.0/24",
                "核心业务服务器区",
                "总部园区",
                "数据中心",
                "数据中心DMZ",
                "机架服务器",
                "高密管理核心",
                "企业核心业务系统、数据库、虚拟化与应用服务器集群"
            ),

            // 4. VLAN 52: 二楼有线办公网
            (
                "10.190.52.0/24",
                "二楼有线办公网",
                "总部园区",
                "二楼办公区",
                "办公网在线",
                "台式电脑",
                "普通办公业务",
                "二楼桌面工位有线网络连接"
            ),

            // 5. VLAN 53: 三楼有线办公网
            (
                "10.190.53.0/24",
                "三楼有线办公网",
                "总部园区",
                "三楼办公区",
                "办公网在线",
                "台式电脑",
                "普通办公业务",
                "三楼桌面工位有线网络连接"
            ),

            // 6. VLAN 54: 四楼有线办公网
            (
                "10.190.54.0/24",
                "四楼有线办公网",
                "总部园区",
                "四楼研发部",
                "办公网在线",
                "台式电脑",
                "普通办公研发",
                "四楼研发与技术部门桌面工位有线网络连接"
            ),

            // 7. VLAN 55: 五楼有线办公网
            (
                "10.190.55.0/24",
                "五楼有线办公网",
                "总部园区",
                "五楼研发部",
                "办公网在线",
                "台式电脑",
                "普通办公研发",
                "五楼研发与技术部门桌面工位有线网络连接"
            ),

            // 8. VLAN 56: 六楼有线办公网
            (
                "10.190.56.0/24",
                "六楼有线办公网",
                "总部园区",
                "六楼管理部",
                "办公网在线",
                "台式电脑",
                "普通办公业务",
                "六楼高管与职能管理部门桌面工位有线网络连接"
            ),

            // 9. VLAN 58: 企业员工无线网络 (电脑、平板、手机等)
            (
                "10.190.58.0/24",
                "企业员工无线网络",
                "总部园区",
                "全员通用",
                "办公网在线",
                "笔记本电脑",
                "普通办公业务",
                "全网员工WiFi无线覆盖，支持笔记本、小新Pad/iPad平板、智能手机等多终端无缝漫游"
            ),

            // 10. VLAN 59: 外部访客无线隔离 (需Portal账号密码认证)
            (
                "10.190.59.0/24",
                "外部访客无线隔离",
                "总部园区",
                "对外接待",
                "办公网在线",
                "平板电脑",
                "访客外包网段",
                "访客/供应商/外包无线Portal认证专网，需凭专属账号密码登录，严格禁止互访内网及横向移动"
            ),

            // 11. VLAN 60: MES车间制造专网 (与办公网严格物理/逻辑隔离)
            (
                "10.190.60.0/24",
                "MES车间制造专网",
                "制造基地",
                "智能制造部",
                "生产网隔离",
                "工业工控机",
                "生产受控隔离",
                "生产车间MES系统、产线工控机与PLC专网，与办公网物理/逻辑严格隔离，免于失联超时告警"
            )
        };

        /// <summary>
        /// 同步企业 11 大标准 IPAM 规划网段至数据库
        /// </summary>
        public async Task SyncStandardSubnetZoneRulesAsync()
        {
            CurrentUser.EnsureAdmin("同步标准子网分区规则");
            try
            {
                foreach (var s in StandardEnterpriseSubnets)
                {
                    await SqlHelper.ExecuteNonQueryAsync(@"
                        IF EXISTS (SELECT 1 FROM Subnet_Zone_Rules WHERE Subnet_Cidr = @cidr)
                        BEGIN
                            UPDATE Subnet_Zone_Rules SET
                                Zone_Name = @zone,
                                Site = @site,
                                Dept = @dept,
                                Network_Mode = @netMode,
                                Default_Device_Type = @devType,
                                Security_Level = @secLevel,
                                Remark = @remark,
                                Is_Enabled = 1
                            WHERE Subnet_Cidr = @cidr;
                        END
                        ELSE
                        BEGIN
                            INSERT INTO Subnet_Zone_Rules 
                            (Subnet_Cidr, Zone_Name, Site, Dept, Network_Mode, Default_Device_Type, Security_Level, Remark, Is_Enabled)
                            VALUES 
                            (@cidr, @zone, @site, @dept, @netMode, @devType, @secLevel, @remark, 1);
                        END",
                        new SqlParameter("@cidr", s.Cidr),
                        new SqlParameter("@zone", s.ZoneName),
                        new SqlParameter("@site", s.Site),
                        new SqlParameter("@dept", s.Dept),
                        new SqlParameter("@netMode", s.NetMode),
                        new SqlParameter("@devType", s.DevType),
                        new SqlParameter("@secLevel", s.SecLevel),
                        new SqlParameter("@remark", s.Remark));
                }
                _cachedSubnets = null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SyncStandardSubnetZoneRulesAsync 异常: {ex.Message}");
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
            CurrentUser.EnsureAdmin("保存资产分类规则");
            _cachedRules = null;
            if (rule.RuleId == 0)
            {
                string sql = @"
                    INSERT INTO Classification_Rules 
                    (Rule_Name, Priority, Is_Enabled, Description, Subnet_Cidr, Manufacturer_Pattern, Model_Pattern, Hostname_Pattern, Mac_Oui_Pattern, Ports_Pattern, Chassis_Types_Pattern, Snmp_Descr_Pattern, Target_Device_Type, Target_Network_Mode, Target_Is_Virtual, Target_Virtual_Platform, Confidence, Created_At, Updated_At)
                    VALUES 
                    (@name, @priority, @enabled, @desc, @subnet, @mfg, @model, @host, @oui, @ports, @chassis, @snmp, @targetType, @targetMode, @targetVirt, @targetPlatform, @confidence, GETDATE(), GETDATE());
                    SELECT SCOPE_IDENTITY();";
                object? result = await SqlHelper.ExecuteScalarAsync(sql, GetRuleParameters(rule));
                return result != null && result != DBNull.Value ? Convert.ToInt32(result) : 0;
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
            CurrentUser.EnsureAdmin("删除资产分类规则");
            _cachedRules = null;
            int count = await SqlHelper.ExecuteNonQueryAsync("DELETE FROM Classification_Rules WHERE Rule_Id = @id", new SqlParameter("@id", ruleId));
            return count > 0;
        }

        /// <summary>
        /// 保存或更新 IPAM 网段区域规则
        /// </summary>
        public async Task<int> SaveSubnetRuleAsync(SubnetZoneRule rule)
        {
            CurrentUser.EnsureAdmin("保存子网分区规则");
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
                object? result = await SqlHelper.ExecuteScalarAsync(sql, ps);
                return result != null && result != DBNull.Value ? Convert.ToInt32(result) : 0;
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
            CurrentUser.EnsureAdmin("删除子网分区规则");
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
            string scopedSite = CurrentUser.ScopedSite;
            var assets = await repo.GetFilteredAssetListAsync(scopedSite, "", "", "", showRetired: false, searchKey: "", onlySuspicious: false);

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
        /// 批量应用试运行对账决策至真实数据库（单一数据库事务 + 多厂区隔离 + 软删过滤）
        /// </summary>
        public async Task<int> ApplyClassificationBatchAsync(List<ClassificationChangeItem> changes, string operatorName)
        {
            CurrentUser.EnsureCanEdit("批量应用资产分类结果");
            if (changes == null || changes.Count == 0) return 0;
            var changedList = changes.Where(c => c.HasChanged).ToList();
            if (changedList.Count == 0) return 0;

            string scopedSite = CurrentUser.ScopedSite;
            string siteFilter = string.IsNullOrWhiteSpace(scopedSite) ? string.Empty : " AND Site = @scopedSite";
            string safeOp = string.IsNullOrWhiteSpace(operatorName) ? "IT管理员" : operatorName;

            return await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
            {
                int updated = 0;
                string sql = $@"
                    UPDATE dbo.Assets_Master SET
                        Device_Type = @devType,
                        Network_Mode = @netMode,
                        Is_Virtual = @isVirt,
                        Virtual_Platform = @platform,
                        Classification_Confidence = @conf,
                        Classified_By_Rule = @rule,
                        UpdatedAt = GETDATE()
                    WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0){siteFilter}";

                foreach (var item in changedList)
                {
                    int r;
                    using (var cmd = new SqlCommand(sql, conn, tx))
                    {
                        cmd.Parameters.Add(new SqlParameter("@devType", item.NewDeviceType));
                        cmd.Parameters.Add(new SqlParameter("@netMode", item.NewNetworkMode));
                        cmd.Parameters.Add(new SqlParameter("@isVirt", item.NewIsVirtual));
                        cmd.Parameters.Add(new SqlParameter("@platform", item.NewPlatform));
                        cmd.Parameters.Add(new SqlParameter("@conf", item.Confidence));
                        cmd.Parameters.Add(new SqlParameter("@rule", item.MatchedRuleName));
                        cmd.Parameters.Add(new SqlParameter("@swNo", item.SwNo));
                        if (!string.IsNullOrWhiteSpace(scopedSite))
                        {
                            cmd.Parameters.Add(new SqlParameter("@scopedSite", scopedSite));
                        }
                        r = await cmd.ExecuteNonQueryAsync();
                    }

                    if (r > 0)
                    {
                        updated++;
                        var (logSql, logParams) = SqlHelper.BuildLogCommand(
                            item.SwNo,
                            "分类规则对账",
                            $"系统自动化分类引擎批量应用：{item.ChangeSummary} (命中规则:{item.MatchedRuleName}, 置信度:{item.Confidence}%)",
                            safeOp);
                        using var logCmd = new SqlCommand(logSql, conn, tx);
                        logCmd.Parameters.AddRange(logParams);
                        await logCmd.ExecuteNonQueryAsync();
                    }
                }

                return updated;
            });
        }
    }
}
