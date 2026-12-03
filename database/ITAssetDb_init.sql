/* =============================================================================
 * ITAssetDb 数据库初始化脚本（IT 资产管理系统）
 * -----------------------------------------------------------------------------
 * 用途：内嵌于程序集，每次启动由 DatabaseInitializer.EnsureDatabase 幂等执行，
 *       同时承担两种职责：
 *         1. 新机器建库：库不存在时建库 + 建表 + 种子；
 *         2. 旧机器结构升级：库已存在时重跑本脚本，缺失的表/列/种子自动补齐，
 *            已有数据原封不动。因此“本地开发加表、公司电脑部署新版”无需
 *            备份/还原即可结构对齐、数据不丢。
 *
 * 覆盖范围：
 *   1. 数据库 ITAssetDb（不存在时创建，排序规则 Chinese_PRC_CI_AS）
 *   2. 全部 9 张业务表 + 主键/自增/唯一约束/索引
 *   3. 种子数据：默认管理员账号、设备类型/状态/厂区字典
 *
 * 幂等性：所有对象均带存在性判断（IF OBJECT_ID / IF NOT EXISTS），
 *         对已有数据库重复执行不会报错、不会破坏已有数据。
 *
 * 开发期新增结构的约定（必须带防护，否则公司电脑重跑会报错/丢数据）：
 *   新增表：   IF OBJECT_ID(N'dbo.XXX') IS NULL BEGIN CREATE TABLE dbo.XXX(...) END
 *   新增列：   IF COL_LENGTH(N'dbo.XXX', N'列名') IS NULL
 *              BEGIN ALTER TABLE dbo.XXX ADD 列名 NVARCHAR(50) NULL END
 *   新增种子： IF NOT EXISTS (SELECT 1 FROM dbo.XXX WHERE ...) BEGIN INSERT ... END
 *   禁止：无条件 CREATE/ALTER/INSERT、DROP 已有对象、修改已有列类型。
 *
 * 应用自动迁移（无需在此处理）：
 *   - AssetRepository.EnsureSchemaAsync 启动时自动补 Assets_Master 缺失列
 *   - AssetRepository.EnsureSoftwareTableAsync 自动建 Assets_Software
 *   - DictRepository.EnsureSchemaAsync 自动建 Asset_Dict 并补种子
 * ========================================================================== */

/* ---------------------- 1. 数据库 ---------------------- */
IF DB_ID(N'ITAssetDb') IS NULL
BEGIN
    CREATE DATABASE [ITAssetDb] COLLATE Chinese_PRC_CI_AS;
END
GO

USE [ITAssetDb];
GO

/* ==================== 2. 用户表 ==================== */
IF OBJECT_ID(N'dbo.Users') IS NULL
BEGIN
    CREATE TABLE dbo.Users (
        User_ID       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
        Username      NVARCHAR(50)  NOT NULL,
        Password      NVARCHAR(128) NOT NULL,   -- PBKDF2+盐 哈希存储（PBKDF2$盐$哈希，约 76 字符，50 宽会截断）
        Real_Name     NVARCHAR(50)  NOT NULL,
        Role          NVARCHAR(20)  NULL,       -- SuperAdmin / Admin / SiteAdmin / Helpdesk / Auditor / User
        Assigned_Site NVARCHAR(50)  NULL,       -- 管辖厂区（如 '全部' / 'BGX' / 'TRP' / 'BPS'，用于分权分域数据隔离）
        CONSTRAINT UQ_Users_Username UNIQUE (Username)
    );
END
GO

/* ==================== 3. 资产主表 ====================
 * 说明：列定义与线上库一致；应用核心字段为下方无“遗留”注释的列，
 *       “遗留”列为早期 Excel 台账结构保留列（应用不读写，仅为数据兼容保留）。
 */
IF OBJECT_ID(N'dbo.Assets_Master') IS NULL
BEGIN
    CREATE TABLE dbo.Assets_Master (
        SW_No                  NVARCHAR(20)   NOT NULL CONSTRAINT PK_Assets_Master PRIMARY KEY,  -- 资产编号
        Site                   NVARCHAR(50)   NULL,      -- 厂区
        Asset_Number           NVARCHAR(50)   NULL,      -- 遗留
        D365_Asset_Number      NVARCHAR(50)   NULL,      -- 遗留
        Device_Type            NVARCHAR(50)   NULL,      -- 设备类型（字典 Asset_Dict/DeviceType）
        Status                 NVARCHAR(30)   NULL,      -- 状态（在用/闲置/备用/维修中/借出/报废）
        Usage                  NVARCHAR(50)   NULL,      -- 遗留
        Department             NVARCHAR(100)  NULL,      -- 使用部门
        Owner_English_Name     NVARCHAR(100)  NULL,      -- 遗留
        Owner_Chinese_Name     NVARCHAR(100)  NULL,      -- 责任人姓名
        Host_Name              NVARCHAR(100)  NULL,      -- 主机名
        Host_SN                NVARCHAR(100)  NULL,      -- 序列号
        Brand                  NVARCHAR(100)  NULL,      -- 品牌
        Model                  NVARCHAR(100)  NULL,      -- 型号
        Processor              NVARCHAR(500)  NULL,      -- 处理器
        RAM                    NVARCHAR(200)  NULL,      -- 内存
        Memory_Type            NVARCHAR(50)   NULL,      -- 内存类型（DDR3/DDR4/DDR5）
        Memory_Detail          NVARCHAR(500)  NULL,      -- 内存插槽明细
        Memory_Slots           NVARCHAR(100)  NULL,      -- 内存插槽与扩容状态
        Hard_disk              NVARCHAR(500)  NULL,      -- 硬盘
        Disk_Type              NVARCHAR(100)  NULL,      -- 硬盘类型
        Disk_Model             NVARCHAR(200)  NULL,      -- 硬盘型号
        Monitor                NVARCHAR(500)  NULL,      -- 显示器
        OS                     NVARCHAR(300)  NULL,      -- 操作系统
        Antivirus              NVARCHAR(500)  NULL,      -- 防毒软件
        Buy_Date               DATE           NULL,      -- 购买日期
        Buy_Price              DECIMAL(18,2)  NULL,      -- 采购原值
        PO_Number              NVARCHAR(100)  NULL,      -- 采购合同/PO单号
        Invoice_No             NVARCHAR(100)  NULL,      -- 发票号码
        Vendor                 NVARCHAR(100)  NULL,      -- 供应商/渠道商
        Depreciation_Years     INT            NULL CONSTRAINT DF_Assets_Master_DeprYears DEFAULT(3),  -- 折旧年限(年)
        Salvage_Rate           DECIMAL(5,2)   NULL CONSTRAINT DF_Assets_Master_SalvageRate DEFAULT(5.0), -- 净残值率(%)
        Warranty_Level         NVARCHAR(50)   NULL,      -- 维保等级(7x24x4h / 5x8 / 原厂延保)
        Support_Contact        NVARCHAR(100)  NULL,      -- 维保技术支持联系人/电话
        Warranty               NVARCHAR(100)  NULL,      -- 保修期至 / 维保期限
        Upgrade_Year           INT            NULL,      -- 遗留
        Maintennance_History   NVARCHAR(200)  NULL,      -- 遗留
        Remark                 NVARCHAR(200)  NULL,      -- 遗留
        CreatedDate            DATE           NULL,      -- 遗留
        RAM_GB                 DECIMAL(18,2)  NULL,      -- 遗留
        Disk_GB                DECIMAL(18,2)  NULL,      -- 遗留
        OS_Family              NVARCHAR(30)   NULL,      -- 遗留
        OS_Compliance          BIT            NULL,      -- 遗留
        CPU_Gen                INT            NULL,      -- 遗留
        Age_Years_Calc         INT            NULL,      -- 遗留
        UpdatedAt              DATETIME2      NOT NULL CONSTRAINT DF_Assets_Master_UpdatedAt DEFAULT(GETDATE()), -- 最后修改时间
        IsDeleted              INT            NOT NULL CONSTRAINT DF_Assets_Master_IsDeleted DEFAULT(0),          -- 软删除标记
        DeletedAt              DATETIME       NULL,      -- 删除时间
        Discovery_Compare      NVARCHAR(500)  NULL,      -- 采集比对结果（新机/疑似换机/比对失败/一致）
        Asset_Name             NVARCHAR(200)  NULL,      -- 名称（网络设备）
        IP_Address             NVARCHAR(255)  NULL,      -- IP 地址（网络设备，多 IP 分号拼接）
        Floor                  NVARCHAR(50)   NULL,      -- 楼层（网络设备）
        Net_Status             NVARCHAR(20)   NULL,      -- 网络运行状态（在线/离线/异常/维护中/未知，与 STATUS 资产状态分离）
        Last_Check_Time        DATETIME2      NULL,      -- 最后检测时间
        Ping_Latency           INT            NULL,      -- 最近一次 Ping 延迟(ms)
        VLAN                   NVARCHAR(50)   NULL,      -- 管理 VLAN
        Gateway                NVARCHAR(64)   NULL,      -- 网关
        Dns_Servers            NVARCHAR(255)  NULL,      -- DNS（分号分隔）
        Cabinet                NVARCHAR(50)   NULL,      -- 机房/机柜位置
        Ssd_Wear_Life          INT            NULL,      -- Agent实测SSD剩余寿命(%)
        Bsod_Count_30d         INT            NULL,      -- Agent实测近30天蓝屏次数
        Primary_User_14d       NVARCHAR(100)  NULL       -- Agent实测近14天高频主使用人
    );

    -- 常用筛选索引（与线上库一致）
    CREATE INDEX IX_Assets_Dept   ON dbo.Assets_Master(Department);
    CREATE INDEX IX_Assets_Owner  ON dbo.Assets_Master(Owner_Chinese_Name);
    CREATE INDEX IX_Assets_Status ON dbo.Assets_Master(Status);
    CREATE NONCLUSTERED INDEX IX_Assets_Master_PerfLookup 
        ON dbo.Assets_Master(IsDeleted, Status, Site, Device_Type)
        INCLUDE (Department, Owner_Chinese_Name, Host_Name, Host_SN, IP_Address, Asset_Name);
    CREATE NONCLUSTERED INDEX IX_Assets_Master_HostName ON dbo.Assets_Master(Host_Name);
    CREATE NONCLUSTERED INDEX IX_Assets_Master_IPAddress ON dbo.Assets_Master(IP_Address);
    CREATE NONCLUSTERED INDEX IX_Assets_Master_HostSN ON dbo.Assets_Master(Host_SN);
    CREATE NONCLUSTERED INDEX IX_Assets_Master_Owner ON dbo.Assets_Master(Owner_Chinese_Name);
    CREATE NONCLUSTERED INDEX IX_Assets_Master_ActiveFilters 
        ON dbo.Assets_Master(Site, Department, Device_Type, Status)
        INCLUDE (SW_No, Owner_Chinese_Name, Host_Name, Host_SN, IP_Address, Asset_Name)
        WHERE (IsDeleted = 0);
    CREATE NONCLUSTERED INDEX IX_Assets_Master_SWNoActive
        ON dbo.Assets_Master(SW_No)
        INCLUDE (Status, Department, Site, Host_Name)
        WHERE (IsDeleted = 0);
END
GO

/* ==================== 4. 资产操作日志 ==================== */
IF OBJECT_ID(N'dbo.Asset_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Logs (
        Log_ID         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Logs PRIMARY KEY,
        SW_No          NVARCHAR(100) NOT NULL,   -- 关联资产编号
        Action_Type    NVARCHAR(50)  NOT NULL,   -- 新增设备/修改设备/删除设备/设备转移/设备维修/盘点修正/批量导入...
        Change_Details NVARCHAR(MAX) NULL,       -- 变更详情
        Operator       NVARCHAR(50)  NULL,       -- 操作人（真实姓名）
        Log_Time       DATETIME      NULL        -- 操作时间
    );
END
GO

/* ==================== 4b. 网络检测历史 ==================== */
IF OBJECT_ID(N'dbo.Network_Check_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.Network_Check_Logs (
        Check_ID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Network_Check_Logs PRIMARY KEY,
        SW_No        NVARCHAR(100) NOT NULL,   -- 关联资产编号
        Check_Time   DATETIME2 NOT NULL CONSTRAINT DF_Network_Check_Logs_Check_Time DEFAULT(GETDATE()), -- 检测时间
        Net_Status   NVARCHAR(20) NULL,        -- 本次检测得出的网络状态
        Ping_Ms      INT NULL,                 -- Ping 延迟(ms)
        Dns_Ok       BIT NULL,                 -- DNS 解析是否成功
        Tcp_Ports    NVARCHAR(500) NULL,       -- 端口探测结果（如 22:开放;80:关闭;443:开放）
        Operator     NVARCHAR(50) NULL         -- 操作人
    );

    CREATE INDEX IX_Network_Check_Logs_SWNo ON dbo.Network_Check_Logs(SW_No);
END
GO

/* ==================== 5. 设备转移日志 ==================== */
IF OBJECT_ID(N'dbo.Assets_Transfer_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.Assets_Transfer_Logs (
        Transfer_ID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Assets_Transfer_Logs PRIMARY KEY,
        SW_No       NVARCHAR(100) NOT NULL,   -- 关联资产编号
        Host_Name   NVARCHAR(100) NULL,
        From_Owner  NVARCHAR(100) NULL,
        From_EmpNo  NVARCHAR(50)  NULL,
        From_Dept   NVARCHAR(100) NULL,
        From_Date   DATETIME      NULL,
        To_Owner    NVARCHAR(100) NOT NULL,
        To_EmpNo    NVARCHAR(50)  NULL,
        To_Title    NVARCHAR(100) NULL,
        To_Dept     NVARCHAR(100) NULL,
        To_Date     DATETIME      NULL,
        Remark      NVARCHAR(500) NULL
    );
END
GO

/* ==================== 6. 维修工单 / 知识库（共用一张表） ==================== */
IF OBJECT_ID(N'dbo.IT_Troubleshooting_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.IT_Troubleshooting_Logs (
        Ticket_ID      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_IT_Troubleshooting_Logs PRIMARY KEY,
        SW_No          NVARCHAR(100) NULL,   -- 关联资产编号（可空）
        Requester      NVARCHAR(100) NOT NULL,  -- 报修人
        Repair_Date    DATETIME      NULL,   -- 维修日期
        Issue_Category NVARCHAR(50)  NULL,   -- 问题分类
        Symptom        NVARCHAR(MAX) NOT NULL,  -- 故障现象
        Is_Resolved    BIT           NULL,   -- 0=待跟进 1=已解决
        Solution       NVARCHAR(MAX) NULL,   -- 解决方案
        Keywords       NVARCHAR(200) NULL,   -- 关键字标签（检索用）
        Handler        NVARCHAR(100) NULL    -- 处理人
    );

    CREATE INDEX IX_Trouble_Keywords ON dbo.IT_Troubleshooting_Logs(Keywords);
END
GO

/* ==================== 7. 盘点任务 ==================== */
IF OBJECT_ID(N'dbo.Inventory_Tasks') IS NULL
BEGIN
    CREATE TABLE dbo.Inventory_Tasks (
        Task_ID      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Inventory_Tasks PRIMARY KEY,
        Task_Name    NVARCHAR(100) NOT NULL,                                               -- 任务名称
        Created_Date DATETIME2     NOT NULL CONSTRAINT DF_InvTasks_CreatedDate DEFAULT(GETDATE()), -- 创建时间
        STATUS       NVARCHAR(20)  NOT NULL CONSTRAINT DF_InvTasks_Status DEFAULT(N'进行中'),      -- 状态（进行中/已完成）
        Created_By   NVARCHAR(50)  NULL,                                                   -- 创建人
        Site         NVARCHAR(50)  NULL,                                                   -- 所属厂区（空或全部表示全厂区）
        Finished_At  DATETIME2     NULL,                                                   -- 归档时间
        Finished_By  NVARCHAR(50)  NULL                                                    -- 归档人
    );
END
GO

/* ==================== 8. 盘点明细 ==================== */
IF OBJECT_ID(N'dbo.Inventory_Details') IS NULL
BEGIN
    CREATE TABLE dbo.Inventory_Details (
        Detail_ID           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Inventory_Details PRIMARY KEY,
        Task_ID             INT           NOT NULL,                                        -- 关联任务
        SW_No               NVARCHAR(100) NOT NULL,                                        -- 资产编号
        Scan_Status         NVARCHAR(20)  NOT NULL CONSTRAINT DF_InvDetails_ScanStatus DEFAULT(N'待盘点'), -- 待盘点 / 已盘点 / 盘盈 / 疑丢失
        Scan_Time           DATETIME2     NULL,                                            -- 盘点时间
        Operator            NVARCHAR(50)  NULL,                                            -- 盘点人
        Snapshot_Owner      NVARCHAR(100) NULL,                                            -- 盘点建账时责任人快照
        Snapshot_Dept       NVARCHAR(100) NULL,                                            -- 盘点建账时部门快照
        Snapshot_Site       NVARCHAR(50)  NULL,                                            -- 盘点建账时厂区快照
        Snapshot_Model      NVARCHAR(150) NULL,                                            -- 盘点建账时型号快照
        Snapshot_DeviceType NVARCHAR(50)  NULL,                                            -- 盘点建账时设备类型快照
        Snapshot_SN         NVARCHAR(100) NULL,                                            -- 盘点建账时序列号快照
        Diff_Remark         NVARCHAR(200) NULL                                             -- 现场差异备注
    );
    CREATE UNIQUE INDEX UX_InvDetails_Task_SWNo ON dbo.Inventory_Details(Task_ID, SW_No);
    CREATE INDEX IX_InvDetails_SWNo ON dbo.Inventory_Details(SW_No);
END
GO

/* ==================== 9. 资产软件清单 ==================== */
IF OBJECT_ID(N'dbo.Assets_Software') IS NULL
BEGIN
    CREATE TABLE dbo.Assets_Software (
        Software_ID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Assets_Software PRIMARY KEY,
        SW_No           NVARCHAR(100) NOT NULL,  -- 关联资产编号
        Display_Name    NVARCHAR(255) NULL,      -- 软件名称
        Display_Version NVARCHAR(100) NULL,      -- 版本号
        Publisher       NVARCHAR(255) NULL       -- 发布商
    );

    CREATE INDEX IX_Assets_Software_SW_No ON dbo.Assets_Software(SW_No);
END
GO

/* ==================== 10. 字典表（设备类型/状态/厂区/部门/品牌） ==================== */
IF OBJECT_ID(N'dbo.Asset_Dict') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Dict (
        Dict_ID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Dict PRIMARY KEY,
        Dict_Type  NVARCHAR(50)  NOT NULL,   -- DeviceType / Status / Site / Department / Brand
        Dict_Value NVARCHAR(100) NOT NULL,   -- 规范值
        Sort_Order INT           NOT NULL CONSTRAINT DF_Asset_Dict_SortOrder DEFAULT(0),
        Is_Active  BIT           NOT NULL CONSTRAINT DF_Asset_Dict_IsActive DEFAULT(1),
        CONSTRAINT UQ_Asset_Dict UNIQUE (Dict_Type, Dict_Value)
    );
END
GO

/* ==================== 11. 资产关联表（CMDB） ==================== */
IF OBJECT_ID(N'dbo.Asset_Relations') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Relations (
        Relation_ID   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Relations PRIMARY KEY,
        SW_No         NVARCHAR(50)  NOT NULL,   -- 源资产
        Related_SW_No NVARCHAR(50)  NOT NULL,   -- 关联资产
        Relation_Type NVARCHAR(50)  NOT NULL,   -- 主机-显示器 / 网络连接 / 机柜配套 / 外设配件 / 软件绑定 / 其他
        Remark        NVARCHAR(200) NULL,
        Operator      NVARCHAR(50)  NULL,
        Created_At    DATETIME2     NOT NULL CONSTRAINT DF_Asset_Relations_Created_At DEFAULT(GETDATE())
    );
    CREATE INDEX IX_Asset_Relations_SW_No ON dbo.Asset_Relations(SW_No);
    CREATE INDEX IX_Asset_Relations_Related_SW_No ON dbo.Asset_Relations(Related_SW_No);
END
GO

/* ==================== 11b. Agent 上报暂存表（本地 Agent 采集回传） ====================
 * 说明：GPO 登录脚本触发的客户端 Agent 采集后经 HTTP API 上报，
 *       原始 JSON 落本表；已知资产（按序列号/主机名匹配）由接收服务自动刷新台账，
 *       未知机器留在本表待 WPF Agent 控制台人工审核入库。
 */
IF OBJECT_ID(N'dbo.Agent_Reports') IS NULL
BEGIN
    CREATE TABLE dbo.Agent_Reports (
        Report_ID   BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Agent_Reports PRIMARY KEY,
        Host_Name   NVARCHAR(100) NULL,      -- 上报主机名
        Host_SN     NVARCHAR(100) NULL,      -- BIOS 序列号（匹配台账优先键）
        Ip_Address  NVARCHAR(200) NULL,      -- 客户端自报 IP（分号分隔）
        Payload     NVARCHAR(MAX) NULL,      -- 原始采集 JSON（与 MachineDiscoveryResult 对齐）
        Source_IP   NVARCHAR(50)  NULL,      -- 上报来源 IP（服务端取连接地址）
        Received_At DATETIME2     NOT NULL CONSTRAINT DF_Agent_Reports_Received_At DEFAULT(GETDATE()), -- 接收时间
        Ingested    BIT           NOT NULL CONSTRAINT DF_Agent_Reports_Ingested DEFAULT(0),            -- 是否已入台账
        Ingested_At DATETIME2     NULL,      -- 入库时间
        Ingested_By NVARCHAR(50)  NULL       -- 入库操作人
    );

    CREATE INDEX IX_Agent_Reports_Host_Name ON dbo.Agent_Reports(Host_Name);
    CREATE INDEX IX_Agent_Reports_Received_At ON dbo.Agent_Reports(Received_At);
END
GO

-- 资产主表：Agent 最近上报时间（Agent 模式下“在线/心跳”依据）
IF COL_LENGTH(N'dbo.Assets_Master', N'Agent_LastSeen') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Agent_LastSeen DATETIME2 NULL;
END
GO

-- 资产主表：最后一次真实网络心跳（扫描/WMI/巡检探测在线时写入），状态机失联判定权威口径
IF COL_LENGTH(N'dbo.Assets_Master', N'Last_Network_Seen') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Last_Network_Seen DATETIME2 NULL;
END
GO

-- 资产主表：硬件精细化字段（内存类型/插槽/明细、硬盘型号/类型）
IF COL_LENGTH(N'dbo.Assets_Master', N'Memory_Type') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Memory_Type NVARCHAR(50) NULL;
END
IF COL_LENGTH(N'dbo.Assets_Master', N'Memory_Detail') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Memory_Detail NVARCHAR(500) NULL;
END
IF COL_LENGTH(N'dbo.Assets_Master', N'Memory_Slots') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Memory_Slots NVARCHAR(100) NULL;
END
IF COL_LENGTH(N'dbo.Assets_Master', N'Disk_Type') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Disk_Type NVARCHAR(100) NULL;
END
IF COL_LENGTH(N'dbo.Assets_Master', N'Disk_Model') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Disk_Model NVARCHAR(200) NULL;
END
GO

/* ==================== 12. 种子数据 ==================== */

-- 默认管理员（admin / 12345678）。仅当无任何用户时写入。
-- 注意：此种子保留旧版明文值，应用首次用该账号登录时（UserRepository.AuthenticateAsync）
-- 会自动升级为 PBKDF2 哈希存储；已存在的线上库旧明文密码同样在首次登录时自动升级。
IF NOT EXISTS (SELECT 1 FROM dbo.Users)
BEGIN
    SET IDENTITY_INSERT dbo.Users ON;
    INSERT INTO dbo.Users (User_ID, Username, Password, Real_Name, Role)
    VALUES (1, N'admin', N'12345678', N'系统管理员', N'Admin');
    SET IDENTITY_INSERT dbo.Users OFF;
END
GO

-- 字典种子：设备类型（与 AssetDeviceTypes.All 一致）
IF NOT EXISTS (SELECT 1 FROM dbo.Asset_Dict WHERE Dict_Type = N'DeviceType')
BEGIN
    INSERT INTO dbo.Asset_Dict (Dict_Type, Dict_Value, Sort_Order) VALUES
        (N'DeviceType', N'台式电脑',   1),
        (N'DeviceType', N'笔记本电脑', 2),
        (N'DeviceType', N'显示器',     3),
        (N'DeviceType', N'服务器',     4),
        (N'DeviceType', N'安卓手机',   5),
        (N'DeviceType', N'苹果手机',   6),
        (N'DeviceType', N'平板电脑',   7),
        (N'DeviceType', N'路由器',     8),
        (N'DeviceType', N'交换机',     9),
        (N'DeviceType', N'打印机',     10);
END
GO

-- 字典种子：厂区
IF NOT EXISTS (SELECT 1 FROM dbo.Asset_Dict WHERE Dict_Type = N'Site')
BEGIN
    INSERT INTO dbo.Asset_Dict (Dict_Type, Dict_Value, Sort_Order) VALUES
        (N'Site', N'BGX', 1),
        (N'Site', N'TRP', 2),
        (N'Site', N'BPS', 3);
END
GO

-- 字典种子：状态（与 AssetStatus 一致）
IF NOT EXISTS (SELECT 1 FROM dbo.Asset_Dict WHERE Dict_Type = N'Status')
BEGIN
    INSERT INTO dbo.Asset_Dict (Dict_Type, Dict_Value, Sort_Order) VALUES
        (N'Status', N'在用',   1),
        (N'Status', N'闲置',   2),
        (N'Status', N'备用',   3),
        (N'Status', N'维修中', 4),
        (N'Status', N'借出',   5),
        (N'Status', N'报废',   6);
END
GO

IF COL_LENGTH(N'dbo.Assets_Master', N'PO_Number') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD PO_Number NVARCHAR(100) NULL;
END
IF COL_LENGTH(N'dbo.Assets_Master', N'Invoice_No') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Invoice_No NVARCHAR(100) NULL;
END
IF COL_LENGTH(N'dbo.Assets_Master', N'Vendor') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Vendor NVARCHAR(100) NULL;
END
IF COL_LENGTH(N'dbo.Assets_Master', N'Depreciation_Years') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Depreciation_Years INT NULL CONSTRAINT DF_Assets_Master_DeprYears DEFAULT(3);
END
IF COL_LENGTH(N'dbo.Assets_Master', N'Salvage_Rate') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Salvage_Rate DECIMAL(5,2) NULL CONSTRAINT DF_Assets_Master_SalvageRate DEFAULT(5.0);
END
IF COL_LENGTH(N'dbo.Assets_Master', N'Warranty_Level') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Warranty_Level NVARCHAR(50) NULL;
END
IF COL_LENGTH(N'dbo.Assets_Master', N'Support_Contact') IS NULL
BEGIN
    ALTER TABLE dbo.Assets_Master ADD Support_Contact NVARCHAR(100) NULL;
END
IF COL_LENGTH(N'dbo.Users', N'Assigned_Site') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD Assigned_Site NVARCHAR(50) NULL;
END
IF COL_LENGTH(N'dbo.Asset_Logs', N'Field_Name') IS NULL
BEGIN
    ALTER TABLE dbo.Asset_Logs ADD Field_Name NVARCHAR(50) NULL;
END
IF COL_LENGTH(N'dbo.Asset_Logs', N'Old_Value') IS NULL
BEGIN
    ALTER TABLE dbo.Asset_Logs ADD Old_Value NVARCHAR(500) NULL;
END
IF COL_LENGTH(N'dbo.Asset_Logs', N'New_Value') IS NULL
BEGIN
    ALTER TABLE dbo.Asset_Logs ADD New_Value NVARCHAR(500) NULL;
END
GO

/* ==================== 13. IT 耗材与周边外设库存表 ==================== */
IF OBJECT_ID(N'dbo.Consumables') IS NULL
BEGIN
    CREATE TABLE dbo.Consumables (
        Consumable_ID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Consumables PRIMARY KEY,
        Category      NVARCHAR(50)  NOT NULL,   -- 打印耗材 / 线缆转接 / 键鼠外设 / 办公备件 / 存储介质
        Name          NVARCHAR(100) NOT NULL,   -- 耗材名称（如：HP CE285A 黑色墨盒）
        Model         NVARCHAR(100) NULL,       -- 规格型号
        Unit          NVARCHAR(20)  NOT NULL CONSTRAINT DF_Consumables_Unit DEFAULT(N'个'),   -- 计量单位（支/盒/个/条/包）
        Current_Stock INT           NOT NULL CONSTRAINT DF_Consumables_Current_Stock DEFAULT(0),
        Safe_Stock    INT           NOT NULL CONSTRAINT DF_Consumables_Safe_Stock DEFAULT(5), -- 低库存预警线
        Location      NVARCHAR(100) NULL,       -- 存放位置（如：IT机房 A03 货架第2层）
        Unit_Price    DECIMAL(18,2) NULL,       -- 参考单价
        Supplier      NVARCHAR(100) NULL,       -- 供货商
        Remark        NVARCHAR(200) NULL,
        Created_At    DATETIME2     NOT NULL CONSTRAINT DF_Consumables_Created_At DEFAULT(GETDATE()),
        Updated_At    DATETIME2     NOT NULL CONSTRAINT DF_Consumables_Updated_At DEFAULT(GETDATE())
    );
    CREATE INDEX IX_Consumables_Category ON dbo.Consumables(Category);
    CREATE INDEX IX_Consumables_Name ON dbo.Consumables(Name);
END
ELSE
BEGIN
    IF COL_LENGTH(N'dbo.Consumables', N'Current_Stock') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables', N'Quantity') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables.Quantity', 'Current_Stock', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables ADD Current_Stock INT NOT NULL CONSTRAINT DF_Consumables_Current_Stock DEFAULT(0);
    END;

    IF COL_LENGTH(N'dbo.Consumables', N'Safe_Stock') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables', N'Safe_Quantity') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables.Safe_Quantity', 'Safe_Stock', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables ADD Safe_Stock INT NOT NULL CONSTRAINT DF_Consumables_Safe_Stock DEFAULT(5);
    END;

    IF COL_LENGTH(N'dbo.Consumables', N'Supplier') IS NULL
        ALTER TABLE dbo.Consumables ADD Supplier NVARCHAR(100) NULL;

    IF COL_LENGTH(N'dbo.Consumables', N'Unit') IS NULL
        ALTER TABLE dbo.Consumables ADD Unit NVARCHAR(20) NOT NULL CONSTRAINT DF_Consumables_Unit DEFAULT(N'个');
END
GO

/* ==================== 14. 耗材出入库流水表 ==================== */
IF OBJECT_ID(N'dbo.Consumables_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.Consumables_Logs (
        Log_ID          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Consumables_Logs PRIMARY KEY,
        Consumable_ID   INT NOT NULL,           -- 关联耗材
        Action_Type     NVARCHAR(20) NOT NULL,  -- 入库 / 领用出库 / 损耗报废 / 盘点调整
        Quantity        INT NOT NULL,           -- 变动数量（正数）
        Balance_After   INT NOT NULL,           -- 变动后库存结余
        Recipient_Name  NVARCHAR(50) NULL,      -- 领用人/经办人
        Department      NVARCHAR(100) NULL,     -- 领用部门
        Related_SW_No   NVARCHAR(50) NULL,      -- 关联资产编号（如给哪台电脑或打印机领用）
        Operator        NVARCHAR(50) NOT NULL,  -- 操作网管
        Log_Time        DATETIME2 NOT NULL CONSTRAINT DF_Consumables_Logs_Log_Time DEFAULT(GETDATE()),
        Remark          NVARCHAR(200) NULL
    );
    CREATE INDEX IX_Consumables_Logs_CID ON dbo.Consumables_Logs(Consumable_ID);
    CREATE INDEX IX_Consumables_Logs_Time ON dbo.Consumables_Logs(Log_Time);
END
ELSE
BEGIN
    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Action_Type') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables_Logs', N'Operation_Type') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables_Logs.Operation_Type', 'Action_Type', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables_Logs ADD Action_Type NVARCHAR(20) NOT NULL CONSTRAINT DF_Consumables_Logs_ActionType DEFAULT(N'领用出库');
    END;

    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Balance_After') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables_Logs', N'Balance') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables_Logs.Balance', 'Balance_After', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables_Logs ADD Balance_After INT NOT NULL CONSTRAINT DF_Consumables_Logs_BalanceAfter DEFAULT(0);
    END;

    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Recipient_Name') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables_Logs', N'Recipient') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables_Logs.Recipient', 'Recipient_Name', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables_Logs ADD Recipient_Name NVARCHAR(50) NULL;
    END;

    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Log_Time') IS NULL
    BEGIN
        IF COL_LENGTH(N'dbo.Consumables_Logs', N'Operated_At') IS NOT NULL
            EXEC sp_rename 'dbo.Consumables_Logs.Operated_At', 'Log_Time', 'COLUMN';
        ELSE
            ALTER TABLE dbo.Consumables_Logs ADD Log_Time DATETIME2 NOT NULL CONSTRAINT DF_Consumables_Logs_Log_Time DEFAULT(GETDATE());
    END;

    IF COL_LENGTH(N'dbo.Consumables_Logs', N'Related_SW_No') IS NULL
        ALTER TABLE dbo.Consumables_Logs ADD Related_SW_No NVARCHAR(50) NULL;
END
GO

/* ==================== 15. 网络设备配置文件版本库 ==================== */
IF OBJECT_ID(N'dbo.Network_Device_Configs') IS NULL
BEGIN
    CREATE TABLE dbo.Network_Device_Configs (
        Config_ID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Network_Device_Configs PRIMARY KEY,
        SW_No         NVARCHAR(50)  NOT NULL,   -- 设备资产编号
        IP_Address    NVARCHAR(50)  NULL,       -- 设备 IP
        Config_Type   NVARCHAR(50)  NOT NULL,   -- running-config / startup-config / routing-table
        Version_Tag   NVARCHAR(50)  NULL,       -- 版本标签（如 v1.0 初始上线 / 202611 割接后）
        Config_Text   NVARCHAR(MAX) NOT NULL,   -- 完整配置文本
        File_Hash     NVARCHAR(64)  NULL,       -- SHA256 哈希
        Backup_Time   DATETIME2     NOT NULL CONSTRAINT DF_NetDev_Configs_Time DEFAULT(GETDATE()),
        Operator      NVARCHAR(50)  NOT NULL,   -- 备份操作人
        Remark        NVARCHAR(500) NULL        -- 变更/备份备注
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
END
GO

-- 种子数据：耗材示例
IF NOT EXISTS (SELECT 1 FROM dbo.Consumables)
BEGIN
    EXEC(N'INSERT INTO dbo.Consumables (Category, Name, Model, Unit, Current_Stock, Safe_Stock, Location, Unit_Price, Supplier, Remark)
    VALUES
        (N''打印耗材'', N''HP 黑色激光硒鼓'', N''HP CE285A / 85A'', N''盒'', 8, 3, N''IT机房 A01货架'', 165.00, N''晨光文仪'', N''适配各厂区财务与前台激光打印机''),
        (N''线缆转接'', N''Type-C 转 HDMI/VGA 拓展坞'', N''绿联 6合1 4K@60Hz'', N''个'', 15, 5, N''IT服务台抽屉 B02'', 129.00, N''京东企业购'', N''适配轻薄本与会议室投屏''),
        (N''键鼠外设'', N''罗技无线键鼠套装'', N''MK270 2.4G无线'', N''套'', 20, 6, N''IT机房 B01货架'', 109.00, N''京东企业购'', N''新入职员工标准配发外设''),
        (N''线缆转接'', N''超六类千兆网线 (3米)'', N''Cat6 双屏蔽纯铜'', N''条'', 45, 10, N''IT服务台 C01货架'', 12.00, N''山泽数码'', N''工位工卡网络跳线''),
        (N''办公备件'', N''联想 65W PD 氮化镓电源'', N''Type-C 笔记本便携适配器'', N''个'', 6, 2, N''IT机房 A03货架'', 99.00, N''联想商用直销'', N''研发与移动办公应急备用'');');
END
GO

/* ==================== 16. 资产月度快照与历史趋势归档表 ==================== */
IF OBJECT_ID(N'dbo.Asset_Monthly_Snapshots') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Monthly_Snapshots (
        Snapshot_ID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Monthly_Snapshots PRIMARY KEY,
        Snapshot_Month  NVARCHAR(7) NOT NULL, -- 如 '2026-08', '2026-09', '2026-10', '2026-11'
        Total_Count     INT NOT NULL,
        In_Use_Count    INT NOT NULL,
        Idle_Count      INT NOT NULL,
        Retired_Count   INT NOT NULL,
        Total_Buy_Price DECIMAL(18,2) NOT NULL,
        Total_Net_Value DECIMAL(18,2) NOT NULL,
        Win11_Count     INT NOT NULL DEFAULT(0),
        Win10_Count     INT NOT NULL DEFAULT(0),
        Legacy_OS_Count INT NOT NULL DEFAULT(0),
        Created_At      DATETIME2 NOT NULL CONSTRAINT DF_Snapshots_Time DEFAULT(GETDATE()),
        Operator        NVARCHAR(50) NOT NULL
    );
    CREATE UNIQUE INDEX IX_Snapshots_Month ON dbo.Asset_Monthly_Snapshots(Snapshot_Month);
END
GO

/* ==================== 17. CMDB 配置项多维拓扑关系表 ==================== */
IF OBJECT_ID(N'dbo.CI_Relationships') IS NULL
BEGIN
    CREATE TABLE dbo.CI_Relationships (
        Relation_ID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CI_Relationships PRIMARY KEY,
        Source_SwNo NVARCHAR(64) NOT NULL,
        Target_SwNo NVARCHAR(64) NOT NULL,
        Relation_Type NVARCHAR(32) NOT NULL CONSTRAINT DF_CI_Rel_Type DEFAULT('RunsOn'),
        Description NVARCHAR(256) NULL,
        Impact_Weight INT NOT NULL CONSTRAINT DF_CI_Rel_Weight DEFAULT(5),
        Created_At DATETIME NOT NULL CONSTRAINT DF_CI_Rel_Time DEFAULT(GETDATE()),
        Created_By NVARCHAR(64) NOT NULL CONSTRAINT DF_CI_Rel_By DEFAULT('Admin')
    );
    CREATE INDEX IX_CI_Relationships_Source ON dbo.CI_Relationships(Source_SwNo);
    CREATE INDEX IX_CI_Relationships_Target ON dbo.CI_Relationships(Target_SwNo);
END
GO

/* ==================== 18. 分布式边缘探针网络与巡检任务表 ==================== */
IF OBJECT_ID(N'dbo.Edge_Probes') IS NULL
BEGIN
    CREATE TABLE dbo.Edge_Probes (
        Probe_ID NVARCHAR(64) NOT NULL CONSTRAINT PK_Edge_Probes PRIMARY KEY,
        Name NVARCHAR(128) NOT NULL,
        Site NVARCHAR(64) NOT NULL,
        IP_Address NVARCHAR(64) NULL,
        Covered_Subnets NVARCHAR(512) NULL,
        Status NVARCHAR(32) NOT NULL CONSTRAINT DF_Edge_Probes_Status DEFAULT(N'在线'),
        Last_Heartbeat DATETIME NOT NULL CONSTRAINT DF_Edge_Probes_Heartbeat DEFAULT(GETDATE()),
        Discovered_Count INT NOT NULL CONSTRAINT DF_Edge_Probes_Discovered DEFAULT(0),
        Version NVARCHAR(32) NOT NULL CONSTRAINT DF_Edge_Probes_Version DEFAULT(N'3.0-Edge'),
        Is_Active BIT NOT NULL CONSTRAINT DF_Edge_Probes_IsActive DEFAULT(1),
        Notes NVARCHAR(256) NULL
    );
END
GO

IF OBJECT_ID(N'dbo.Edge_Probe_Tasks') IS NULL
BEGIN
    CREATE TABLE dbo.Edge_Probe_Tasks (
        Task_ID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Edge_Probe_Tasks PRIMARY KEY,
        Probe_ID NVARCHAR(64) NOT NULL,
        Target_Subnet NVARCHAR(128) NOT NULL,
        Scan_Mode NVARCHAR(64) NOT NULL CONSTRAINT DF_Edge_Probe_Tasks_Mode DEFAULT(N'ARP+ICMP快速发现'),
        Status NVARCHAR(32) NOT NULL CONSTRAINT DF_Edge_Probe_Tasks_Status DEFAULT(N'待执行'),
        Created_At DATETIME NOT NULL CONSTRAINT DF_Edge_Probe_Tasks_Time DEFAULT(GETDATE()),
        Executed_At DATETIME NULL,
        Result_Summary NVARCHAR(512) NULL
    );
END
GO

PRINT 'ITAssetDb 初始化脚本执行完成（幂等，重复执行安全）。';
GO
