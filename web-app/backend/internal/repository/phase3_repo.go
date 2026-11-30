// 本文件实现 Phase 3 涉及的 SQL Server 仓储：软件合规授权、USB 防泄密取证、CMDB 分类与网段规则。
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

func (repo *SoftwareAuditRepository) ListAggregatedSoftware(ctx context.Context, search string) ([]model.SoftwareAggregateItem, []model.SoftwarePolicy, []model.SoftwareLicenseRecord, error) {
	whereClause := "WHERE ISNULL(Display_Name, N'') <> N''"
	var queryArgs []any
	if kw := strings.TrimSpace(search); kw != "" {
		whereClause += " AND (Display_Name LIKE @kw OR ISNULL(Publisher, N'') LIKE @kw)"
		queryArgs = append(queryArgs, sql.Named("kw", "%"+kw+"%"))
	}

	aggSQL := fmt.Sprintf(`
SELECT TOP 300
    Display_Name,
    MAX(ISNULL(Publisher, N'')) AS Publisher,
    COUNT(DISTINCT SW_No) AS Install_Count
FROM dbo.Assets_Software
%s
GROUP BY Display_Name
ORDER BY Install_Count DESC, Display_Name ASC`, whereClause)

	var softwareList []model.SoftwareAggregateItem
	_ = repo.database.SelectContext(ctx, &softwareList, aggSQL, queryArgs...)
	if softwareList == nil {
		softwareList = []model.SoftwareAggregateItem{}
	}

	var policies []model.SoftwarePolicy
	_ = repo.database.SelectContext(ctx, &policies, `
SELECT Policy_Id, Software_Pattern, Policy_Type, Max_Seats, Risk_Level, ISNULL(Remark, N'') AS Remark, Updated_At
FROM dbo.Software_Policies
ORDER BY Policy_Type ASC, Policy_Id DESC`)
	if policies == nil {
		policies = []model.SoftwarePolicy{}
	}

	var licenses []model.SoftwareLicenseRecord
	_ = repo.database.SelectContext(ctx, &licenses, `
SELECT License_Id, Software_Name, ISNULL(Publisher, N'') AS Publisher, License_Type, Total_Seats, CAST(ISNULL(Purchase_Cost, 0) AS FLOAT) AS Purchase_Cost
FROM dbo.Software_Licenses
ORDER BY License_Id DESC`)
	if licenses == nil {
		licenses = []model.SoftwareLicenseRecord{}
	}

	// 将每款软件与黑名单/授权席位策略做匹配标记
	for index := range softwareList {
		item := &softwareList[index]
		item.PolicyType = "Normal"
		lowerName := strings.ToLower(item.DisplayName)
		for _, pol := range policies {
			if strings.Contains(lowerName, strings.ToLower(strings.TrimSpace(pol.SoftwarePattern))) {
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
	_ = repo.database.SelectContext(ctx, &logs, logsSQL, queryArgs...)
	if logs == nil {
		logs = []model.UsbAuditLog{}
	}

	var whitelist []model.AuthorizedUsbDevice
	_ = repo.database.SelectContext(ctx, &whitelist, `
SELECT ID, Device_Serial, Device_Name, ISNULL(Capacity, N'') AS Capacity,
       ISNULL(Assigned_To, N'') AS Assigned_To, ISNULL(Department, N'') AS Department,
       ISNULL(Security_Level, N'受控读写') AS Security_Level, ISNULL(Operator, N'') AS Operator,
       ISNULL(Remark, N'') AS Remark, Created_At
FROM dbo.Authorized_Usb_Devices
ORDER BY ID DESC`)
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

func (repo *ClassificationRepository) ListRulesAndSubnets(ctx context.Context) ([]model.ClassificationRule, []model.SubnetZoneRule, error) {
	var rules []model.ClassificationRule
	_ = repo.database.SelectContext(ctx, &rules, `
SELECT Rule_Id, Rule_Name, Priority, Is_Enabled, ISNULL(Description, N'') AS Description,
       ISNULL(Manufacturer_Pattern, N'') AS Manufacturer_Pattern,
       ISNULL(Model_Pattern, N'') AS Model_Pattern,
       ISNULL(Hostname_Pattern, N'') AS Hostname_Pattern,
       ISNULL(Target_Device_Type, N'') AS Target_Device_Type,
       ISNULL(Target_Network_Mode, N'') AS Target_Network_Mode,
       Confidence
FROM dbo.Classification_Rules
ORDER BY Priority ASC, Rule_Id ASC`)
	if rules == nil {
		rules = []model.ClassificationRule{}
	}

	var subnets []model.SubnetZoneRule
	_ = repo.database.SelectContext(ctx, &subnets, `
SELECT Subnet_Id, Subnet_Cidr, Zone_Name, ISNULL(Site, N'') AS Site, ISNULL(Dept, N'') AS Dept,
       Network_Mode, ISNULL(Default_Device_Type, N'') AS Default_Device_Type,
       Security_Level, ISNULL(Remark, N'') AS Remark, Is_Enabled
FROM dbo.Subnet_Zone_Rules
ORDER BY Subnet_Id ASC`)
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
    (Rule_Name, Priority, Is_Enabled, Description, Manufacturer_Pattern, Model_Pattern, Hostname_Pattern, Target_Device_Type, Target_Network_Mode, Confidence, Created_At, Updated_At)
VALUES
    (@name, @prio, @enabled, @desc, @mfg, @model, @host, @devType, @netMode, @conf, GETDATE(), GETDATE())`,
		sql.Named("name", strings.TrimSpace(rule.RuleName)),
		sql.Named("prio", rule.Priority),
		sql.Named("enabled", enabledVal),
		sql.Named("desc", rule.Description),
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

// ApplyClassificationDiffs 批量将仿真试跑确认后的分类与网络模式写回正式台账，并记录审计日志。
func (repo *ClassificationRepository) ApplyClassificationDiffs(ctx context.Context, diffs []model.ClassificationDryRunDiff, operatorName string) (int, error) {
	appliedCount := 0
	for _, diff := range diffs {
		res, err := repo.database.ExecContext(ctx, `
UPDATE dbo.Assets_Master
SET Device_Type = @devType, Network_Mode = @netMode, UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)`,
			sql.Named("devType", diff.NewDeviceType),
			sql.Named("netMode", diff.NewNetworkMode),
			sql.Named("swNo", diff.SwNo),
		)
		if err != nil {
			return appliedCount, err
		}
		if n, _ := res.RowsAffected(); n > 0 {
			appliedCount++
			_, _ = repo.database.ExecContext(ctx, `
INSERT INTO dbo.Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
VALUES (@swNo, N'自动分类', @details, @op, GETDATE())`,
				sql.Named("swNo", diff.SwNo),
				sql.Named("details", fmt.Sprintf("规则【%s】批量生效：%s", diff.MatchedRuleName, diff.ChangeSummary)),
				sql.Named("op", operatorName),
			)
		}
	}
	return appliedCount, nil
}
