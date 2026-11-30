// 本文件实现 Phase 3 涉及的 SQL Server 仓储：软件合规授权、USB 防泄密取证、CMDB 分类与网段规则。
// 所有仓储均提供幂等 EnsureSchema 建表逻辑，并真实透传 SQL 错误（杜绝静默吞错）。
package repository

import (
	"context"
	"database/sql"
	"fmt"
	"strings"

	"github.com/jmoiron/sqlx"

	"itassetmanager-web/internal/model"
)

// ==================== 1. 软件与授权合规仓储 ====================

type SoftwareAuditRepository struct {
	database *sqlx.DB
}

func NewSoftwareAuditRepository(database *sqlx.DB) *SoftwareAuditRepository {
	return &SoftwareAuditRepository{database: database}
}

// EnsureSchema 幂等确保软件合规策略表、商业许可证台账表与资产软件表存在。
func (repo *SoftwareAuditRepository) EnsureSchema(ctx context.Context) error {
	const ddl = `
IF OBJECT_ID(N'dbo.Assets_Software') IS NULL
BEGIN
    CREATE TABLE dbo.Assets_Software (
        Software_ID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Assets_Software PRIMARY KEY,
        SW_No           NVARCHAR(100) NOT NULL,
        Display_Name    NVARCHAR(255) NULL,
        Display_Version NVARCHAR(100) NULL,
        Publisher       NVARCHAR(255) NULL
    );
    CREATE INDEX IX_Assets_Software_SW_No ON dbo.Assets_Software(SW_No);
END;
IF OBJECT_ID(N'dbo.Software_Policies') IS NULL
BEGIN
    CREATE TABLE dbo.Software_Policies (
        Policy_Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Software_Policies PRIMARY KEY,
        Software_Pattern NVARCHAR(255) NOT NULL,
        Policy_Type      NVARCHAR(50)  NOT NULL,
        Max_Seats        INT           NOT NULL DEFAULT(0),
        Risk_Level       NVARCHAR(50)  NOT NULL DEFAULT(N'高危'),
        Remark           NVARCHAR(500) NULL,
        Created_At       DATETIME      NOT NULL DEFAULT(GETDATE()),
        Updated_At       DATETIME      NOT NULL DEFAULT(GETDATE())
    );
    INSERT INTO dbo.Software_Policies (Software_Pattern, Policy_Type, Max_Seats, Risk_Level, Remark) VALUES
        (N'向日葵', N'Blacklist', 0, N'高危', N'未经审批的外部远程控制工具'),
        (N'ToDesk', N'Blacklist', 0, N'高危', N'未经审批的外部远程接入软件'),
        (N'TeamViewer', N'Blacklist', 0, N'高危', N'商业远程协助工具，存在合规风险'),
        (N'KMS', N'Blacklist', 0, N'高危', N'非法激活工具'),
        (N'Office', N'License', 100, N'提示', N'Microsoft Office 办公套件正版授权'),
        (N'AutoCAD', N'License', 20, N'提示', N'Autodesk AutoCAD 商业授权');
END;
IF OBJECT_ID(N'dbo.Software_Licenses') IS NULL
BEGIN
    CREATE TABLE dbo.Software_Licenses (
        License_Id    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Software_Licenses PRIMARY KEY,
        Software_Name NVARCHAR(255) NOT NULL,
        Publisher     NVARCHAR(255) NULL,
        License_Type  NVARCHAR(100) NOT NULL DEFAULT(N'单机绑定 (Per Device)'),
        Total_Seats   INT           NOT NULL DEFAULT(1),
        Purchase_Cost DECIMAL(18,2) NOT NULL DEFAULT(0),
        Purchase_Date DATE          NULL
    );
END;`
	_, err := repo.database.ExecContext(ctx, ddl)
	return err
}

// ListAggregatedSoftware 聚合活跃未删除终端的软件安装统计，并按厂区范围与合规策略进行标记。
func (repo *SoftwareAuditRepository) ListAggregatedSoftware(
	ctx context.Context,
	search string,
	scopedSite string,
) ([]model.SoftwareAggregateItem, []model.SoftwarePolicy, []model.SoftwareLicenseRecord, error) {
	whereClauses := []string{
		"ISNULL(s.Display_Name, N'') <> N''",
		"(a.IsDeleted IS NULL OR a.IsDeleted = 0)",
	}
	var queryArgs []any
	if trimmedSite := strings.TrimSpace(scopedSite); trimmedSite != "" {
		whereClauses = append(whereClauses, "a.Site = @site")
		queryArgs = append(queryArgs, sql.Named("site", trimmedSite))
	}
	if kw := strings.TrimSpace(search); kw != "" {
		whereClauses = append(whereClauses, "(s.Display_Name LIKE @kw OR ISNULL(s.Publisher, N'') LIKE @kw)")
		queryArgs = append(queryArgs, sql.Named("kw", "%"+kw+"%"))
	}

	aggSQL := fmt.Sprintf(`
SELECT TOP 300
    s.Display_Name,
    MAX(ISNULL(s.Publisher, N'')) AS Publisher,
    COUNT(DISTINCT s.SW_No) AS Install_Count
FROM dbo.Assets_Software s
INNER JOIN dbo.Assets_Master a ON s.SW_No = a.SW_No
WHERE %s
GROUP BY s.Display_Name
ORDER BY Install_Count DESC, s.Display_Name ASC`, strings.Join(whereClauses, " AND "))

	var softwareList []model.SoftwareAggregateItem
	if err := repo.database.SelectContext(ctx, &softwareList, aggSQL, queryArgs...); err != nil {
		return nil, nil, nil, fmt.Errorf("查询软件聚合清单失败: %w", err)
	}
	if softwareList == nil {
		softwareList = []model.SoftwareAggregateItem{}
	}

	var policies []model.SoftwarePolicy
	if err := repo.database.SelectContext(ctx, &policies, `
SELECT Policy_Id, Software_Pattern, Policy_Type, Max_Seats, Risk_Level, ISNULL(Remark, N'') AS Remark, Updated_At
FROM dbo.Software_Policies
ORDER BY Policy_Type ASC, Policy_Id DESC`); err != nil {
		return nil, nil, nil, fmt.Errorf("查询软件合规策略失败: %w", err)
	}
	if policies == nil {
		policies = []model.SoftwarePolicy{}
	}

	var licenses []model.SoftwareLicenseRecord
	if err := repo.database.SelectContext(ctx, &licenses, `
SELECT License_Id, Software_Name, ISNULL(Publisher, N'') AS Publisher, License_Type, Total_Seats, CAST(ISNULL(Purchase_Cost, 0) AS FLOAT) AS Purchase_Cost
FROM dbo.Software_Licenses
ORDER BY License_Id DESC`); err != nil {
		return nil, nil, nil, fmt.Errorf("查询商业许可证台账失败: %w", err)
	}
	if licenses == nil {
		licenses = []model.SoftwareLicenseRecord{}
	}

	// 将每款软件与黑名单/授权席位策略做匹配标记（跳过空关键字防止误命中全网软件）
	for index := range softwareList {
		item := &softwareList[index]
		item.PolicyType = "Normal"
		lowerName := strings.ToLower(item.DisplayName)
		for _, pol := range policies {
			trimmedPattern := strings.ToLower(strings.TrimSpace(pol.SoftwarePattern))
			if trimmedPattern == "" {
				continue
			}
			if strings.Contains(lowerName, trimmedPattern) {
				item.MatchedPolicy = pol.SoftwarePattern
				item.PolicyType = pol.PolicyType
				item.RiskLevel = pol.RiskLevel
				item.MaxSeats = pol.MaxSeats
				if pol.PolicyType == "License" && pol.MaxSeats > 0 && item.InstallCount > pol.MaxSeats {
					item.IsOverSeated = true
				}
				break
			}
		}
	}

	return softwareList, policies, licenses, nil
}

func (repo *SoftwareAuditRepository) SavePolicy(ctx context.Context, pol *model.SoftwarePolicy) error {
	_, err := repo.database.ExecContext(ctx, `
INSERT INTO dbo.Software_Policies (Software_Pattern, Policy_Type, Max_Seats, Risk_Level, Remark, Created_At, Updated_At)
VALUES (@pat, @type, @seats, @risk, @remark, GETDATE(), GETDATE())`,
		sql.Named("pat", strings.TrimSpace(pol.SoftwarePattern)),
		sql.Named("type", defaultString(pol.PolicyType, "Blacklist")),
		sql.Named("seats", pol.MaxSeats),
		sql.Named("risk", defaultString(pol.RiskLevel, "高危")),
		sql.Named("remark", pol.Remark),
	)
	return err
}

func (repo *SoftwareAuditRepository) DeletePolicy(ctx context.Context, policyID int) error {
	_, err := repo.database.ExecContext(ctx, `DELETE FROM dbo.Software_Policies WHERE Policy_Id = @id`, sql.Named("id", policyID))
	return err
}

// ==================== 2. USB 防泄密取证仓储 ====================

type UsbAuditRepository struct {
	database *sqlx.DB
}

func NewUsbAuditRepository(database *sqlx.DB) *UsbAuditRepository {
	return &UsbAuditRepository{database: database}
}

// EnsureSchema 幂等确保 USB 插拔日志表与受信白名单表存在。
func (repo *UsbAuditRepository) EnsureSchema(ctx context.Context) error {
	const ddl = `
IF OBJECT_ID(N'dbo.Asset_Usb_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Usb_Logs (
        Log_ID          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Usb_Logs PRIMARY KEY,
        SW_No           NVARCHAR(50)  NOT NULL,
        Host_Name       NVARCHAR(100) NULL,
        Device_Name     NVARCHAR(255) NULL,
        Device_Serial   NVARCHAR(150) NOT NULL,
        Vendor_ID       NVARCHAR(100) NULL,
        Drive_Letter    NVARCHAR(10)  NULL,
        Volume_Label    NVARCHAR(100) NULL,
        First_Connected DATETIME2     NULL,
        Last_Connected  DATETIME2     NULL,
        Last_User       NVARCHAR(100) NULL,
        Created_At      DATETIME2     NOT NULL CONSTRAINT DF_Asset_Usb_Logs_CreatedAt DEFAULT(GETDATE())
    );
    CREATE INDEX IX_Asset_Usb_Logs_SwNo ON dbo.Asset_Usb_Logs(SW_No);
    CREATE INDEX IX_Asset_Usb_Logs_Serial ON dbo.Asset_Usb_Logs(Device_Serial);
END;
IF OBJECT_ID(N'dbo.Authorized_Usb_Devices') IS NULL
BEGIN
    CREATE TABLE dbo.Authorized_Usb_Devices (
        ID             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Authorized_Usb_Devices PRIMARY KEY,
        Device_Serial  NVARCHAR(150) NOT NULL,
        Device_Name    NVARCHAR(255) NOT NULL,
        Capacity       NVARCHAR(50)  NULL,
        Assigned_To    NVARCHAR(100) NULL,
        Department     NVARCHAR(100) NULL,
        Security_Level NVARCHAR(50)  NOT NULL CONSTRAINT DF_Authorized_Usb_SecLevel DEFAULT(N'受控读写'),
        Operator       NVARCHAR(100) NULL,
        Remark         NVARCHAR(500) NULL,
        Created_At     DATETIME2     NOT NULL CONSTRAINT DF_Authorized_Usb_CreatedAt DEFAULT(GETDATE())
    );
    CREATE UNIQUE INDEX IX_Authorized_Usb_Serial ON dbo.Authorized_Usb_Devices(Device_Serial);
END;`
	_, err := repo.database.ExecContext(ctx, ddl)
	return err
}

func (repo *UsbAuditRepository) ListLogsAndWhitelist(ctx context.Context, onlyUnauthorized bool, search string) ([]model.UsbAuditLog, []model.AuthorizedUsbDevice, error) {
	whereClauses := []string{"1=1"}
	var queryArgs []any
	if onlyUnauthorized {
		whereClauses = append(whereClauses, "A.ID IS NULL")
	}
	if kw := strings.TrimSpace(search); kw != "" {
		whereClauses = append(whereClauses, "(L.SW_No LIKE @kw OR ISNULL(L.Host_Name, N'') LIKE @kw OR ISNULL(L.Device_Name, N'') LIKE @kw OR L.Device_Serial LIKE @kw)")
		queryArgs = append(queryArgs, sql.Named("kw", "%"+kw+"%"))
	}

	logsSQL := fmt.Sprintf(`
SELECT TOP 300
    L.Log_ID,
    ISNULL(L.SW_No, N'') AS SW_No,
    ISNULL(L.Host_Name, N'') AS Host_Name,
    ISNULL(L.Device_Name, N'') AS Device_Name,
    ISNULL(L.Device_Serial, N'') AS Device_Serial,
    ISNULL(L.Vendor_ID, N'') AS Vendor_ID,
    ISNULL(L.Drive_Letter, N'') AS Drive_Letter,
    ISNULL(L.Volume_Label, N'') AS Volume_Label,
    L.First_Connected,
    L.Last_Connected,
    ISNULL(L.Last_User, N'') AS Last_User,
    CAST(CASE WHEN A.ID IS NOT NULL THEN 1 ELSE 0 END AS BIT) AS Is_Authorized
FROM dbo.Asset_Usb_Logs L
LEFT JOIN dbo.Authorized_Usb_Devices A
    ON UPPER(LTRIM(RTRIM(L.Device_Serial))) = UPPER(LTRIM(RTRIM(A.Device_Serial)))
WHERE %s
ORDER BY ISNULL(L.Last_Connected, L.First_Connected) DESC, L.Log_ID DESC`, strings.Join(whereClauses, " AND "))

	var logs []model.UsbAuditLog
	if err := repo.database.SelectContext(ctx, &logs, logsSQL, queryArgs...); err != nil {
		return nil, nil, fmt.Errorf("查询 USB 取证日志失败: %w", err)
	}
	if logs == nil {
		logs = []model.UsbAuditLog{}
	}

	var whitelist []model.AuthorizedUsbDevice
	if err := repo.database.SelectContext(ctx, &whitelist, `
SELECT ID, Device_Serial, Device_Name, ISNULL(Capacity, N'') AS Capacity,
       ISNULL(Assigned_To, N'') AS Assigned_To, ISNULL(Department, N'') AS Department,
       ISNULL(Security_Level, N'受控读写') AS Security_Level, ISNULL(Operator, N'') AS Operator,
       ISNULL(Remark, N'') AS Remark, Created_At
FROM dbo.Authorized_Usb_Devices
ORDER BY ID DESC`); err != nil {
		return nil, nil, fmt.Errorf("查询受信 USB 白名单失败: %w", err)
	}
	if whitelist == nil {
		whitelist = []model.AuthorizedUsbDevice{}
	}

	return logs, whitelist, nil
}

func (repo *UsbAuditRepository) AddWhitelist(ctx context.Context, device *model.AuthorizedUsbDevice, operatorName string) error {
	_, err := repo.database.ExecContext(ctx, `
INSERT INTO dbo.Authorized_Usb_Devices (Device_Serial, Device_Name, Capacity, Assigned_To, Department, Security_Level, Operator, Remark, Created_At)
VALUES (@serial, @name, @cap, @assigned, @dept, @level, @op, @remark, GETDATE())`,
		sql.Named("serial", strings.TrimSpace(device.DeviceSerial)),
		sql.Named("name", defaultString(device.DeviceName, "企业加密U盘")),
		sql.Named("cap", device.Capacity),
		sql.Named("assigned", device.AssignedTo),
		sql.Named("dept", device.Department),
		sql.Named("level", defaultString(device.SecurityLevel, "受控读写")),
		sql.Named("op", operatorName),
		sql.Named("remark", device.Remark),
	)
	return err
}

func (repo *UsbAuditRepository) DeleteWhitelist(ctx context.Context, whitelistID int) error {
	_, err := repo.database.ExecContext(ctx, `DELETE FROM dbo.Authorized_Usb_Devices WHERE ID = @id`, sql.Named("id", whitelistID))
	return err
}

// ==================== 3. CMDB 自动分类与 IPAM 网段仓储 ====================

type ClassificationRepository struct {
	database *sqlx.DB
}

func NewClassificationRepository(database *sqlx.DB) *ClassificationRepository {
	return &ClassificationRepository{database: database}
}

// EnsureSchema 幂等确保 CMDB 分类规则表与 IPAM 网段安全策略表存在。
func (repo *ClassificationRepository) EnsureSchema(ctx context.Context) error {
	const ddl = `
IF OBJECT_ID(N'dbo.Classification_Rules') IS NULL
BEGIN
    CREATE TABLE dbo.Classification_Rules (
        Rule_Id               INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Classification_Rules PRIMARY KEY,
        Rule_Name             NVARCHAR(100)  NOT NULL,
        Priority              INT            NOT NULL DEFAULT(100),
        Is_Enabled            BIT            NOT NULL DEFAULT(1),
        Description           NVARCHAR(1000) NULL,
        Subnet_Cidr           NVARCHAR(100)  NULL,
        Manufacturer_Pattern  NVARCHAR(500)  NULL,
        Model_Pattern         NVARCHAR(1000) NULL,
        Hostname_Pattern      NVARCHAR(500)  NULL,
        Mac_Oui_Pattern       NVARCHAR(100)  NULL,
        Ports_Pattern         NVARCHAR(100)  NULL,
        Chassis_Types_Pattern NVARCHAR(100)  NULL,
        Snmp_Descr_Pattern    NVARCHAR(500)  NULL,
        Target_Device_Type    NVARCHAR(50)   NULL,
        Target_Network_Mode   NVARCHAR(50)   NULL,
        Target_Is_Virtual     BIT            NULL,
        Target_Virtual_Platform NVARCHAR(50) NULL,
        Confidence            INT            NOT NULL DEFAULT(95),
        Created_At            DATETIME       NOT NULL DEFAULT(GETDATE()),
        Updated_At            DATETIME       NOT NULL DEFAULT(GETDATE())
    );
END;
IF OBJECT_ID(N'dbo.Subnet_Zone_Rules') IS NULL
BEGIN
    CREATE TABLE dbo.Subnet_Zone_Rules (
        Subnet_Id           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Subnet_Zone_Rules PRIMARY KEY,
        Subnet_Cidr         NVARCHAR(100) NOT NULL,
        Zone_Name           NVARCHAR(100) NOT NULL,
        Site                NVARCHAR(100) NULL,
        Dept                NVARCHAR(100) NULL,
        Network_Mode        NVARCHAR(50)  NOT NULL DEFAULT(N'办公网在线'),
        Default_Device_Type NVARCHAR(50)  NULL DEFAULT(N'台式电脑'),
        Security_Level      NVARCHAR(50)  NOT NULL DEFAULT(N'受限隔离'),
        Remark              NVARCHAR(255) NULL,
        Is_Enabled          BIT           NOT NULL DEFAULT(1),
        Created_At          DATETIME      NOT NULL DEFAULT(GETDATE())
    );
END;`
	_, err := repo.database.ExecContext(ctx, ddl)
	return err
}

func (repo *ClassificationRepository) ListRulesAndSubnets(ctx context.Context) ([]model.ClassificationRule, []model.SubnetZoneRule, error) {
	var rules []model.ClassificationRule
	if err := repo.database.SelectContext(ctx, &rules, `
SELECT Rule_Id, Rule_Name, Priority, Is_Enabled, ISNULL(Description, N'') AS Description,
       ISNULL(Subnet_Cidr, N'') AS Subnet_Cidr,
       ISNULL(Manufacturer_Pattern, N'') AS Manufacturer_Pattern,
       ISNULL(Model_Pattern, N'') AS Model_Pattern,
       ISNULL(Hostname_Pattern, N'') AS Hostname_Pattern,
       ISNULL(Mac_Oui_Pattern, N'') AS Mac_Oui_Pattern,
       ISNULL(Ports_Pattern, N'') AS Ports_Pattern,
       ISNULL(Chassis_Types_Pattern, N'') AS Chassis_Types_Pattern,
       ISNULL(Snmp_Descr_Pattern, N'') AS Snmp_Descr_Pattern,
       ISNULL(Target_Device_Type, N'') AS Target_Device_Type,
       ISNULL(Target_Network_Mode, N'') AS Target_Network_Mode,
       Confidence
FROM dbo.Classification_Rules
ORDER BY Priority ASC, Rule_Id ASC`); err != nil {
		return nil, nil, fmt.Errorf("查询 CMDB 分类规则失败: %w", err)
	}
	if rules == nil {
		rules = []model.ClassificationRule{}
	}

	var subnets []model.SubnetZoneRule
	if err := repo.database.SelectContext(ctx, &subnets, `
SELECT Subnet_Id, Subnet_Cidr, Zone_Name, ISNULL(Site, N'') AS Site, ISNULL(Dept, N'') AS Dept,
       Network_Mode, ISNULL(Default_Device_Type, N'') AS Default_Device_Type,
       Security_Level, ISNULL(Remark, N'') AS Remark, Is_Enabled
FROM dbo.Subnet_Zone_Rules
ORDER BY Subnet_Id ASC`); err != nil {
		return nil, nil, fmt.Errorf("查询 IPAM 网段策略失败: %w", err)
	}
	if subnets == nil {
		subnets = []model.SubnetZoneRule{}
	}

	return rules, subnets, nil
}

func (repo *ClassificationRepository) SaveRule(ctx context.Context, rule *model.ClassificationRule) error {
	enabledVal := 0
	if rule.IsEnabled {
		enabledVal = 1
	}
	_, err := repo.database.ExecContext(ctx, `
INSERT INTO dbo.Classification_Rules
    (Rule_Name, Priority, Is_Enabled, Description, Subnet_Cidr, Manufacturer_Pattern, Model_Pattern, Hostname_Pattern, Target_Device_Type, Target_Network_Mode, Confidence, Created_At, Updated_At)
VALUES
    (@name, @prio, @enabled, @desc, @subnet, @mfg, @model, @host, @devType, @netMode, @conf, GETDATE(), GETDATE())`,
		sql.Named("name", strings.TrimSpace(rule.RuleName)),
		sql.Named("prio", rule.Priority),
		sql.Named("enabled", enabledVal),
		sql.Named("desc", rule.Description),
		sql.Named("subnet", rule.SubnetCIDR),
		sql.Named("mfg", rule.ManufacturerPattern),
		sql.Named("model", rule.ModelPattern),
		sql.Named("host", rule.HostnamePattern),
		sql.Named("devType", rule.TargetDeviceType),
		sql.Named("netMode", rule.TargetNetworkMode),
		sql.Named("conf", rule.Confidence),
	)
	return err
}

func (repo *ClassificationRepository) DeleteRule(ctx context.Context, ruleID int) error {
	_, err := repo.database.ExecContext(ctx, `DELETE FROM dbo.Classification_Rules WHERE Rule_Id = @id`, sql.Named("id", ruleID))
	return err
}

func (repo *ClassificationRepository) SaveSubnet(ctx context.Context, subnet *model.SubnetZoneRule) error {
	_, err := repo.database.ExecContext(ctx, `
INSERT INTO dbo.Subnet_Zone_Rules
    (Subnet_Cidr, Zone_Name, Site, Dept, Network_Mode, Default_Device_Type, Security_Level, Remark, Is_Enabled, Created_At)
VALUES
    (@cidr, @zone, @site, @dept, @netMode, @devType, @secLevel, @remark, 1, GETDATE())`,
		sql.Named("cidr", strings.TrimSpace(subnet.SubnetCIDR)),
		sql.Named("zone", strings.TrimSpace(subnet.ZoneName)),
		sql.Named("site", subnet.Site),
		sql.Named("dept", subnet.Department),
		sql.Named("netMode", defaultString(subnet.NetworkMode, "办公网在线")),
		sql.Named("devType", defaultString(subnet.DefaultDeviceType, "台式电脑")),
		sql.Named("secLevel", defaultString(subnet.SecurityLevel, "普通办公业务")),
		sql.Named("remark", subnet.Remark),
	)
	return err
}

func (repo *ClassificationRepository) DeleteSubnet(ctx context.Context, subnetID int) error {
	_, err := repo.database.ExecContext(ctx, `DELETE FROM dbo.Subnet_Zone_Rules WHERE Subnet_Id = @id`, sql.Named("id", subnetID))
	return err
}

// ApplyClassificationDiffs 在单个数据库事务中批量将仿真确认后的分类与网络模式写回正式台账。
// 包含厂区隔离限制（scopedSite）与非空字段保护（防止空字符串覆盖既有分类）。
func (repo *ClassificationRepository) ApplyClassificationDiffs(
	ctx context.Context,
	diffs []model.ClassificationDryRunDiff,
	scopedSite string,
	operatorName string,
) (int, error) {
	dbTx, txErr := repo.database.BeginTxx(ctx, nil)
	if txErr != nil {
		return 0, txErr
	}
	defer func() { _ = dbTx.Rollback() }()

	trimmedSite := strings.TrimSpace(scopedSite)
	appliedCount := 0
	for _, diff := range diffs {
		trimmedSwNo := strings.TrimSpace(diff.SwNo)
		newType := strings.TrimSpace(diff.NewDeviceType)
		newMode := strings.TrimSpace(diff.NewNetworkMode)
		if trimmedSwNo == "" || (newType == "" && newMode == "") {
			continue
		}

		updateSQL := `
UPDATE dbo.Assets_Master
SET Device_Type = CASE WHEN @devType <> N'' THEN @devType ELSE Device_Type END,
    Network_Mode = CASE WHEN @netMode <> N'' THEN @netMode ELSE Network_Mode END,
    UpdatedAt = GETDATE()
WHERE SW_No = @swNo
  AND (IsDeleted IS NULL OR IsDeleted = 0)
  AND ISNULL(Status, N'') NOT IN (N'报废', N'Retired')`
		queryArgs := []any{
			sql.Named("devType", newType),
			sql.Named("netMode", newMode),
			sql.Named("swNo", trimmedSwNo),
		}
		if trimmedSite != "" {
			updateSQL += " AND Site = @scopedSite"
			queryArgs = append(queryArgs, sql.Named("scopedSite", trimmedSite))
		}

		execRes, err := dbTx.ExecContext(ctx, updateSQL, queryArgs...)
		if err != nil {
			return 0, err
		}
		if affectedRows, _ := execRes.RowsAffected(); affectedRows > 0 {
			appliedCount++
			if _, logErr := dbTx.ExecContext(ctx, `
INSERT INTO dbo.Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
VALUES (@swNo, N'自动分类', @details, @op, GETDATE())`,
				sql.Named("swNo", trimmedSwNo),
				sql.Named("details", fmt.Sprintf("规则【%s】批量生效：%s", diff.MatchedRuleName, diff.ChangeSummary)),
				sql.Named("op", operatorName),
			); logErr != nil {
				return 0, logErr
			}
		}
	}

	if commitErr := dbTx.Commit(); commitErr != nil {
		return 0, commitErr
	}
	return appliedCount, nil
}
