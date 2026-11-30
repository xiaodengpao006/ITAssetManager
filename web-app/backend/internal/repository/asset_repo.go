package repository

import (
	"context"
	"database/sql"
	"errors"
	"fmt"
	"strings"
	"time"

	"github.com/jmoiron/sqlx"

	"itassetmanager-web/internal/model"
)

// assetSelectColumns 统一封装 Assets_Master 表的投影列，使用 ISNULL 防止 Go 扫描 NULL 到 string 时报错。
const assetSelectColumns = `
    ISNULL(SW_No, N'') AS SW_No,
    ISNULL(Site, N'') AS Site,
    ISNULL(Department, N'') AS Department,
    ISNULL(Device_Type, N'') AS Device_Type,
    ISNULL(Status, N'') AS Status,
    ISNULL(Owner_Chinese_Name, N'') AS Owner_Chinese_Name,
    ISNULL(Host_Name, N'') AS Host_Name,
    ISNULL(Host_SN, N'') AS Host_SN,
    ISNULL(Brand, N'') AS Brand,
    ISNULL(Model, N'') AS Model,
    ISNULL(Processor, N'') AS Processor,
    ISNULL(RAM, N'') AS RAM,
    ISNULL(Memory_Type, N'') AS Memory_Type,
    ISNULL(Memory_Detail, N'') AS Memory_Detail,
    ISNULL(Memory_Slots, N'') AS Memory_Slots,
    ISNULL(Hard_disk, N'') AS Hard_disk,
    ISNULL(Disk_Type, N'') AS Disk_Type,
    ISNULL(Disk_Model, N'') AS Disk_Model,
    ISNULL(Disk_Serials, N'') AS Disk_Serials,
    ISNULL(Video_Controller, N'') AS Video_Controller,
    ISNULL(Monitor, N'') AS Monitor,
    ISNULL(Battery, N'') AS Battery,
    ISNULL(Last_Boot, N'') AS Last_Boot,
    ISNULL(OS, N'') AS OS,
    ISNULL(Antivirus, N'') AS Antivirus,
    ISNULL(CONVERT(NVARCHAR(10), Buy_Date, 23), N'') AS Buy_Date,
    Buy_Price,
    ISNULL(Warranty, N'') AS Warranty,
    ISNULL(Warranty_Level, N'') AS Warranty_Level,
    ISNULL(Vendor, N'') AS Vendor,
    ISNULL(PO_Number, N'') AS PO_Number,
    ISNULL(Invoice_No, N'') AS Invoice_No,
    ISNULL(Remark, N'') AS Remark,
    ISNULL(Asset_Name, N'') AS Asset_Name,
    ISNULL(IP_Address, N'') AS IP_Address,
    ISNULL(MAC_Address, N'') AS MAC_Address,
    ISNULL(Floor, N'') AS Floor,
    ISNULL(Cabinet, N'') AS Cabinet,
    ISNULL(VLAN, N'') AS VLAN,
    ISNULL(Gateway, N'') AS Gateway,
    ISNULL(Net_Status, N'未知') AS Net_Status,
    Ping_Latency,
    Last_Check_Time,
    ISNULL(NULLIF(Network_Mode, N''), N'办公网在线') AS Network_Mode,
    ISNULL(InTune, N'') AS InTune,
    ISNULL(Automox, N'') AS Automox,
    ISNULL(CanupgradeToWin11, N'') AS CanupgradeToWin11,
    ISNULL(Hardware_Integrity_Rate, 100) AS Hardware_Integrity_Rate,
    Ssd_Wear_Life,
    Bsod_Count_30d,
    ISNULL(Primary_User_14d, N'') AS Primary_User_14d,
    Last_Network_Seen,
    Agent_LastSeen,
    UpdatedAt,
    DeletedAt`

// networkTypesSQL 定义归属于「网络」工作台的设备类型集合。
const networkTypesSQL = `N'路由器', N'交换机', N'打印机', N'防火墙', N'无线AP', N'网络存储'`

// AssetRepository 封装 dbo.Assets_Master、dbo.Asset_Logs、dbo.Assets_Transfer_Logs 等表的读写操作。
type AssetRepository struct {
	database *sqlx.DB
}

// NewAssetRepository 创建资产仓储实例。
func NewAssetRepository(database *sqlx.DB) *AssetRepository {
	return &AssetRepository{database: database}
}

// EnsureExtendedColumns 在服务启动时幂等检查并补齐实机遥测、硬件扩展与治理列，兼容纯 ITAssetDb_init.sql 新库与历史库。
func (repo *AssetRepository) EnsureExtendedColumns(ctx context.Context) error {
	const alterTableDDL = `
IF OBJECT_ID(N'dbo.Assets_Master') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Assets_Master', N'MAC_Address') IS NULL
        ALTER TABLE dbo.Assets_Master ADD MAC_Address NVARCHAR(100) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Disk_Serials') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Disk_Serials NVARCHAR(500) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Video_Controller') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Video_Controller NVARCHAR(500) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Battery') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Battery NVARCHAR(100) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Last_Boot') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Last_Boot NVARCHAR(100) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'InTune') IS NULL
        ALTER TABLE dbo.Assets_Master ADD InTune NVARCHAR(50) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Automox') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Automox NVARCHAR(50) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'CanupgradeToWin11') IS NULL
        ALTER TABLE dbo.Assets_Master ADD CanupgradeToWin11 NVARCHAR(50) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Last_Audit_Date') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Last_Audit_Date DATETIME2 NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Audit_Operator') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Audit_Operator NVARCHAR(50) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Ssd_Wear_Life') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Ssd_Wear_Life INT NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Bsod_Count_30d') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Bsod_Count_30d INT NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Primary_User_14d') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Primary_User_14d NVARCHAR(100) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Network_Mode') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Network_Mode NVARCHAR(50) NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Hardware_Integrity_Rate') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Hardware_Integrity_Rate INT NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Last_Network_Seen') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Last_Network_Seen DATETIME2 NULL;
    IF COL_LENGTH(N'dbo.Assets_Master', N'Agent_LastSeen') IS NULL
        ALTER TABLE dbo.Assets_Master ADD Agent_LastSeen DATETIME2 NULL;
END`
	_, execErr := repo.database.ExecContext(ctx, alterTableDDL)
	return execErr
}

// buildAssetWhere 根据筛选条件拼装参数化 WHERE 子句，所有用户输入都经 sql.Named 传参，杜绝 SQL 注入。
func buildAssetWhere(assetFilter model.AssetFilter, onlyDeleted bool) (string, []any) {
	whereClauses := []string{}
	queryArgs := []any{}

	if onlyDeleted {
		whereClauses = append(whereClauses, "IsDeleted = 1")
	} else {
		whereClauses = append(whereClauses, "(IsDeleted IS NULL OR IsDeleted = 0)")
	}

	if assetFilter.OnlyNetwork {
		whereClauses = append(whereClauses, fmt.Sprintf("Device_Type IN (%s)", networkTypesSQL))
	} else if !onlyDeleted && !assetFilter.ShowRetired && assetFilter.Status == "" {
		whereClauses = append(whereClauses, "ISNULL(Status, N'') NOT IN (N'报废', N'Retired')")
	}

	if siteValue := strings.TrimSpace(assetFilter.Site); siteValue != "" && siteValue != "全部" {
		whereClauses = append(whereClauses, "Site = @site")
		queryArgs = append(queryArgs, sql.Named("site", siteValue))
	}
	if deptValue := strings.TrimSpace(assetFilter.Department); deptValue != "" && deptValue != "全部" {
		whereClauses = append(whereClauses, "Department = @dept")
		queryArgs = append(queryArgs, sql.Named("dept", deptValue))
	}
	if deviceTypeValue := strings.TrimSpace(assetFilter.DeviceType); deviceTypeValue != "" && deviceTypeValue != "全部" {
		whereClauses = append(whereClauses, "Device_Type = @deviceType")
		queryArgs = append(queryArgs, sql.Named("deviceType", deviceTypeValue))
	}
	if statusValue := strings.TrimSpace(assetFilter.Status); statusValue != "" && statusValue != "全部" {
		whereClauses = append(whereClauses, "Status = @status")
		queryArgs = append(queryArgs, sql.Named("status", statusValue))
	}
	if netStatusValue := strings.TrimSpace(assetFilter.NetStatus); netStatusValue != "" && netStatusValue != "全部" {
		whereClauses = append(whereClauses, "ISNULL(Net_Status, N'未知') = @netStatus")
		queryArgs = append(queryArgs, sql.Named("netStatus", netStatusValue))
	}
	if networkModeValue := strings.TrimSpace(assetFilter.NetworkMode); networkModeValue != "" && networkModeValue != "全部" {
		whereClauses = append(whereClauses, "ISNULL(NULLIF(Network_Mode, N''), N'办公网在线') = @networkMode")
		queryArgs = append(queryArgs, sql.Named("networkMode", networkModeValue))
	}
	if keyword := strings.TrimSpace(assetFilter.Search); keyword != "" {
		likePattern := "%" + escapeSQLLikeLiteral(keyword) + "%"
		whereClauses = append(whereClauses, `(
			SW_No LIKE @searchPattern OR
			ISNULL(Owner_Chinese_Name, N'') LIKE @searchPattern OR
			ISNULL(Host_Name, N'') LIKE @searchPattern OR
			ISNULL(Host_SN, N'') LIKE @searchPattern OR
			ISNULL(IP_Address, N'') LIKE @searchPattern OR
			ISNULL(MAC_Address, N'') LIKE @searchPattern OR
			ISNULL(Asset_Name, N'') LIKE @searchPattern OR
			ISNULL(Department, N'') LIKE @searchPattern OR
			ISNULL(Brand, N'') LIKE @searchPattern OR
			ISNULL(Model, N'') LIKE @searchPattern
		)`)
		queryArgs = append(queryArgs, sql.Named("searchPattern", likePattern))
	}

	return "WHERE " + strings.Join(whereClauses, " AND "), queryArgs
}

// resolveOrderBy 使用白名单映射排序列名，防止非法排序字段导致 SQL 注入或语法错误。
func resolveOrderBy(sortField string, isDescending bool) string {
	allowedSortColumns := map[string]string{
		"swNo":       "SW_No",
		"site":       "Site",
		"department": "Department",
		"deviceType": "Device_Type",
		"status":     "Status",
		"ownerName":  "Owner_Chinese_Name",
		"hostName":   "Host_Name",
		"ipAddress":  "IP_Address",
		"netStatus":  "Net_Status",
		"buyDate":    "Buy_Date",
		"updatedAt":  "UpdatedAt",
		"deletedAt":  "DeletedAt",
	}
	sqlColumn, isAllowed := allowedSortColumns[sortField]
	if !isAllowed {
		sqlColumn = "UpdatedAt"
		isDescending = true
	}
	sortDirection := "ASC"
	if isDescending {
		sortDirection = "DESC"
	}
	return fmt.Sprintf("ORDER BY %s %s, SW_No ASC", sqlColumn, sortDirection)
}

// List 按条件分页查询资产台账（onlyDeleted=true 时查询回收站数据）。
func (repo *AssetRepository) List(ctx context.Context, assetFilter model.AssetFilter, onlyDeleted bool) (*model.PagedAssets, error) {
	if assetFilter.Page < 1 {
		assetFilter.Page = 1
	}
	if assetFilter.PageSize <= 0 {
		assetFilter.PageSize = 50
	}
	if assetFilter.PageSize > 500 {
		assetFilter.PageSize = 500
	}

	whereClause, queryArgs := buildAssetWhere(assetFilter, onlyDeleted)

	var totalCount int
	countSQL := "SELECT COUNT(1) FROM dbo.Assets_Master " + whereClause
	if countErr := repo.database.GetContext(ctx, &totalCount, countSQL, queryArgs...); countErr != nil {
		return nil, countErr
	}

	orderByClause := resolveOrderBy(assetFilter.SortBy, assetFilter.SortDesc)
	offsetRows := (assetFilter.Page - 1) * assetFilter.PageSize
	pagedArgs := append(append([]any{}, queryArgs...),
		sql.Named("offset", offsetRows),
		sql.Named("pageSize", assetFilter.PageSize),
	)

	listSQL := fmt.Sprintf(`
SELECT %s
FROM dbo.Assets_Master
%s
%s
OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY`, assetSelectColumns, whereClause, orderByClause)

	var assetItems []model.Asset
	if listErr := repo.database.SelectContext(ctx, &assetItems, listSQL, pagedArgs...); listErr != nil {
		return nil, listErr
	}
	if assetItems == nil {
		assetItems = []model.Asset{}
	}
	return &model.PagedAssets{
		Items:    assetItems,
		Total:    totalCount,
		Page:     assetFilter.Page,
		PageSize: assetFilter.PageSize,
	}, nil
}

// ListAllForExport 导出或批量检测专用查询（上限 10,000 条防止单次内存峰值过高）。
func (repo *AssetRepository) ListAllForExport(ctx context.Context, assetFilter model.AssetFilter) ([]model.Asset, error) {
	whereClause, queryArgs := buildAssetWhere(assetFilter, false)
	querySQL := fmt.Sprintf(`SELECT TOP 10000 %s FROM dbo.Assets_Master %s ORDER BY SW_No ASC`, assetSelectColumns, whereClause)
	var assetItems []model.Asset
	if queryErr := repo.database.SelectContext(ctx, &assetItems, querySQL, queryArgs...); queryErr != nil {
		return nil, queryErr
	}
	return assetItems, nil
}

// GetBySwNo 按主键 SW_No 查询单条资产记录。
func (repo *AssetRepository) GetBySwNo(ctx context.Context, assetSwNo string) (*model.Asset, error) {
	querySQL := fmt.Sprintf(`SELECT TOP 1 %s FROM dbo.Assets_Master WHERE SW_No = @swNo`, assetSelectColumns)
	var foundAsset model.Asset
	queryErr := repo.database.GetContext(ctx, &foundAsset, querySQL, sql.Named("swNo", strings.TrimSpace(assetSwNo)))
	if errors.Is(queryErr, sql.ErrNoRows) {
		return nil, nil
	}
	if queryErr != nil {
		return nil, queryErr
	}
	return &foundAsset, nil
}

// GetLogs 按资产编号查询最近的变更履历。
func (repo *AssetRepository) GetLogs(ctx context.Context, assetSwNo string, maxCount int) ([]model.AssetLog, error) {
	if maxCount <= 0 || maxCount > 200 {
		maxCount = 50
	}
	querySQL := fmt.Sprintf(`
SELECT TOP %d
    Log_ID,
    ISNULL(SW_No, N'') AS SW_No,
    ISNULL(Action_Type, N'') AS Action_Type,
    ISNULL(Change_Details, N'') AS Change_Details,
    ISNULL(Operator, N'') AS Operator,
    Log_Time
FROM dbo.Asset_Logs
WHERE SW_No = @swNo
ORDER BY Log_Time DESC, Log_ID DESC`, maxCount)
	var logItems []model.AssetLog
	if queryErr := repo.database.SelectContext(ctx, &logItems, querySQL, sql.Named("swNo", strings.TrimSpace(assetSwNo))); queryErr != nil {
		return nil, queryErr
	}
	if logItems == nil {
		logItems = []model.AssetLog{}
	}
	return logItems, nil
}

// WriteLog 写入一条资产操作审计日志。
func (repo *AssetRepository) WriteLog(ctx context.Context, assetSwNo, actionType, changeDetails, operatorName string) error {
	const insertSQL = `
INSERT INTO dbo.Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
VALUES (@swNo, @actionType, @details, @operator, GETDATE())`
	_, execErr := repo.database.ExecContext(ctx, insertSQL,
		sql.Named("swNo", assetSwNo),
		sql.Named("actionType", actionType),
		sql.Named("details", changeDetails),
		sql.Named("operator", operatorName),
	)
	return execErr
}

// parseOptionalBuyDate 校验购买日期格式（YYYY-MM-DD）；空字符串返回 nil 表示写入 SQL NULL。
func parseOptionalBuyDate(rawBuyDate string) (any, error) {
	trimmedDate := strings.TrimSpace(rawBuyDate)
	if trimmedDate == "" {
		return nil, nil
	}
	if _, parseErr := time.Parse("2006-01-02", trimmedDate); parseErr != nil {
		return nil, errors.New("购买日期格式无效，请使用 YYYY-MM-DD（例如 2026-05-01）")
	}
	return trimmedDate, nil
}

// Create 新增资产记录（含全部硬件扩展列），并同步写入操作审计日志。
func (repo *AssetRepository) Create(ctx context.Context, newAsset *model.Asset, operatorName string) error {
	if strings.TrimSpace(newAsset.Status) == "" {
		newAsset.Status = "在用"
	}
	if strings.TrimSpace(newAsset.NetworkMode) == "" {
		newAsset.NetworkMode = "办公网在线"
	}

	buyDateValue, dateErr := parseOptionalBuyDate(newAsset.BuyDate)
	if dateErr != nil {
		return dateErr
	}

	const insertSQL = `
INSERT INTO dbo.Assets_Master (
    SW_No, Site, Department, Device_Type, Status, Owner_Chinese_Name,
    Host_Name, Host_SN, Brand, Model, Processor, RAM, Hard_disk,
    Disk_Type, Disk_Model, Disk_Serials, Video_Controller, Monitor, Battery, Last_Boot,
    Memory_Type, Memory_Detail, Memory_Slots, OS, Antivirus,
    Buy_Date, Buy_Price, Warranty, Warranty_Level, Vendor, PO_Number, Invoice_No, Remark,
    Asset_Name, IP_Address, MAC_Address, Floor, Cabinet, VLAN, Gateway,
    Net_Status, Network_Mode, IsDeleted, UpdatedAt
) VALUES (
    @swNo, @site, @dept, @deviceType, @status, @ownerName,
    @hostName, @hostSN, @brand, @model, @cpu, @ram, @disk,
    @diskType, @diskModel, @diskSerials, @gpu, @monitor, @battery, @lastBoot,
    @memType, @memDetail, @memSlots, @os, @av,
    @buyDate, @buyPrice, @warranty, @warrantyLevel, @vendor, @po, @invoice, @remark,
    @assetName, @ip, @mac, @floor, @cabinet, @vlan, @gateway,
    @netStatus, @networkMode, 0, GETDATE()
)`
	_, execErr := repo.database.ExecContext(ctx, insertSQL,
		sql.Named("swNo", strings.TrimSpace(newAsset.SwNo)),
		sql.Named("site", newAsset.Site),
		sql.Named("dept", newAsset.Department),
		sql.Named("deviceType", newAsset.DeviceType),
		sql.Named("status", newAsset.Status),
		sql.Named("ownerName", newAsset.OwnerName),
		sql.Named("hostName", newAsset.HostName),
		sql.Named("hostSN", newAsset.HostSN),
		sql.Named("brand", newAsset.Brand),
		sql.Named("model", newAsset.Model),
		sql.Named("cpu", newAsset.Processor),
		sql.Named("ram", newAsset.RAM),
		sql.Named("disk", newAsset.HardDisk),
		sql.Named("diskType", newAsset.DiskType),
		sql.Named("diskModel", newAsset.DiskModel),
		sql.Named("diskSerials", newAsset.DiskSerials),
		sql.Named("gpu", newAsset.VideoController),
		sql.Named("monitor", newAsset.Monitor),
		sql.Named("battery", newAsset.Battery),
		sql.Named("lastBoot", newAsset.LastBoot),
		sql.Named("memType", newAsset.MemoryType),
		sql.Named("memDetail", newAsset.MemoryDetail),
		sql.Named("memSlots", newAsset.MemorySlots),
		sql.Named("os", newAsset.OS),
		sql.Named("av", newAsset.Antivirus),
		sql.Named("buyDate", buyDateValue),
		sql.Named("buyPrice", newAsset.BuyPrice),
		sql.Named("warranty", newAsset.Warranty),
		sql.Named("warrantyLevel", newAsset.WarrantyLevel),
		sql.Named("vendor", newAsset.Vendor),
		sql.Named("po", newAsset.PoNumber),
		sql.Named("invoice", newAsset.InvoiceNo),
		sql.Named("remark", newAsset.Remark),
		sql.Named("assetName", newAsset.AssetName),
		sql.Named("ip", newAsset.IPAddress),
		sql.Named("mac", newAsset.MacAddress),
		sql.Named("floor", newAsset.Floor),
		sql.Named("cabinet", newAsset.Cabinet),
		sql.Named("vlan", newAsset.VLAN),
		sql.Named("gateway", newAsset.Gateway),
		sql.Named("netStatus", defaultString(newAsset.NetStatus, "未知")),
		sql.Named("networkMode", newAsset.NetworkMode),
	)
	if execErr != nil {
		return execErr
	}
	_ = repo.WriteLog(ctx, newAsset.SwNo, "新增设备", fmt.Sprintf("Web 端新增资产（%s / %s / %s）", newAsset.DeviceType, newAsset.Brand, newAsset.Model), operatorName)
	return nil
}

// Update 更新资产属性（包含厂区隔离校验与状态机保护：已「报废」资产禁止改回其他状态）。
func (repo *AssetRepository) Update(ctx context.Context, assetSwNo string, updatedAsset *model.Asset, scopedSite, operatorName string) error {
	buyDateValue, dateErr := parseOptionalBuyDate(updatedAsset.BuyDate)
	if dateErr != nil {
		return dateErr
	}

	siteCondition := ""
	queryArgs := []any{
		sql.Named("swNo", strings.TrimSpace(assetSwNo)),
		sql.Named("site", updatedAsset.Site),
		sql.Named("dept", updatedAsset.Department),
		sql.Named("deviceType", updatedAsset.DeviceType),
		sql.Named("status", updatedAsset.Status),
		sql.Named("ownerName", updatedAsset.OwnerName),
		sql.Named("hostName", updatedAsset.HostName),
		sql.Named("hostSN", updatedAsset.HostSN),
		sql.Named("brand", updatedAsset.Brand),
		sql.Named("model", updatedAsset.Model),
		sql.Named("cpu", updatedAsset.Processor),
		sql.Named("ram", updatedAsset.RAM),
		sql.Named("disk", updatedAsset.HardDisk),
		sql.Named("diskType", updatedAsset.DiskType),
		sql.Named("diskModel", updatedAsset.DiskModel),
		sql.Named("diskSerials", updatedAsset.DiskSerials),
		sql.Named("gpu", updatedAsset.VideoController),
		sql.Named("monitor", updatedAsset.Monitor),
		sql.Named("battery", updatedAsset.Battery),
		sql.Named("lastBoot", updatedAsset.LastBoot),
		sql.Named("memType", updatedAsset.MemoryType),
		sql.Named("memDetail", updatedAsset.MemoryDetail),
		sql.Named("memSlots", updatedAsset.MemorySlots),
		sql.Named("os", updatedAsset.OS),
		sql.Named("av", updatedAsset.Antivirus),
		sql.Named("buyDate", buyDateValue),
		sql.Named("buyPrice", updatedAsset.BuyPrice),
		sql.Named("warranty", updatedAsset.Warranty),
		sql.Named("warrantyLevel", updatedAsset.WarrantyLevel),
		sql.Named("vendor", updatedAsset.Vendor),
		sql.Named("po", updatedAsset.PoNumber),
		sql.Named("invoice", updatedAsset.InvoiceNo),
		sql.Named("remark", updatedAsset.Remark),
		sql.Named("assetName", updatedAsset.AssetName),
		sql.Named("ip", updatedAsset.IPAddress),
		sql.Named("mac", updatedAsset.MacAddress),
		sql.Named("floor", updatedAsset.Floor),
		sql.Named("cabinet", updatedAsset.Cabinet),
		sql.Named("vlan", updatedAsset.VLAN),
		sql.Named("gateway", updatedAsset.Gateway),
		sql.Named("networkMode", defaultString(updatedAsset.NetworkMode, "办公网在线")),
	}
	if strings.TrimSpace(scopedSite) != "" {
		siteCondition = " AND Site = @scopedSite"
		queryArgs = append(queryArgs, sql.Named("scopedSite", strings.TrimSpace(scopedSite)))
	}

	updateSQL := fmt.Sprintf(`
UPDATE dbo.Assets_Master
SET Site = @site,
    Department = @dept,
    Device_Type = @deviceType,
    Status = @status,
    Owner_Chinese_Name = @ownerName,
    Host_Name = @hostName,
    Host_SN = @hostSN,
    Brand = @brand,
    Model = @model,
    Processor = @cpu,
    RAM = @ram,
    Hard_disk = @disk,
    Disk_Type = @diskType,
    Disk_Model = @diskModel,
    Disk_Serials = @diskSerials,
    Video_Controller = @gpu,
    Monitor = @monitor,
    Battery = @battery,
    Last_Boot = @lastBoot,
    Memory_Type = @memType,
    Memory_Detail = @memDetail,
    Memory_Slots = @memSlots,
    OS = @os,
    Antivirus = @av,
    Buy_Date = @buyDate,
    Buy_Price = @buyPrice,
    Warranty = @warranty,
    Warranty_Level = @warrantyLevel,
    Vendor = @vendor,
    PO_Number = @po,
    Invoice_No = @invoice,
    Remark = @remark,
    Asset_Name = @assetName,
    IP_Address = @ip,
    MAC_Address = @mac,
    Floor = @floor,
    Cabinet = @cabinet,
    VLAN = @vlan,
    Gateway = @gateway,
    Network_Mode = @networkMode,
    UpdatedAt = GETDATE()
WHERE SW_No = @swNo
  AND (IsDeleted IS NULL OR IsDeleted = 0)
  AND NOT (Status IN (N'报废', N'Retired') AND @status NOT IN (N'报废', N'Retired'))%s`, siteCondition)

	execResult, execErr := repo.database.ExecContext(ctx, updateSQL, queryArgs...)
	if execErr != nil {
		return execErr
	}
	affectedRows, _ := execResult.RowsAffected()
	if affectedRows == 0 {
		return errors.New("资产不存在、无权修改其他厂区资产、已删除，或处于【报废】终态禁止回退")
	}
	_ = repo.WriteLog(ctx, assetSwNo, "修改设备", fmt.Sprintf("Web 端更新资产信息（责任人:%s / 部门:%s / 状态:%s）", updatedAsset.OwnerName, updatedAsset.Department, updatedAsset.Status), operatorName)
	return nil
}

// Transfer 在单个数据库事务中完成“更新主表归属 + 写入转移明细 + 写入操作审计日志”。
// 同时校验厂区数据范围与 RowsAffected，杜绝跨厂区越权与软删除资产幽灵流水。
func (repo *AssetRepository) Transfer(ctx context.Context, assetSwNo string, transferReq *model.TransferRequest, scopedSite, operatorName string) error {
	existingAsset, findErr := repo.GetBySwNo(ctx, assetSwNo)
	if findErr != nil {
		return findErr
	}
	if existingAsset == nil {
		return sql.ErrNoRows
	}
	if strings.TrimSpace(scopedSite) != "" && !strings.EqualFold(existingAsset.Site, strings.TrimSpace(scopedSite)) {
		return errors.New("无权办理其他厂区资产的转移")
	}
	if existingAsset.Status == "报废" || existingAsset.Status == "Retired" {
		return errors.New("报废资产禁止办理转移")
	}

	targetDept := defaultString(transferReq.ToDept, existingAsset.Department)
	targetSite := defaultString(transferReq.ToSite, existingAsset.Site)
	if strings.TrimSpace(scopedSite) != "" {
		// 单厂区管理员不允许将资产跨厂区移出管辖范围
		targetSite = strings.TrimSpace(scopedSite)
	}
	targetStatus := defaultString(transferReq.ToStatus, "在用")

	// 开启事务：defer Rollback() 确保任意一步失败都自动回滚，Commit() 成功后 Rollback() 为空操作
	dbTx, txErr := repo.database.BeginTxx(ctx, nil)
	if txErr != nil {
		return txErr
	}
	defer func() { _ = dbTx.Rollback() }()

	siteCondition := ""
	updateArgs := []any{
		sql.Named("toOwner", strings.TrimSpace(transferReq.ToOwner)),
		sql.Named("toDept", targetDept),
		sql.Named("toSite", targetSite),
		sql.Named("toStatus", targetStatus),
		sql.Named("swNo", strings.TrimSpace(assetSwNo)),
	}
	if strings.TrimSpace(scopedSite) != "" {
		siteCondition = " AND Site = @scopedSite"
		updateArgs = append(updateArgs, sql.Named("scopedSite", strings.TrimSpace(scopedSite)))
	}

	updateAssetSQL := fmt.Sprintf(`
UPDATE dbo.Assets_Master
SET Owner_Chinese_Name = @toOwner,
    Department = @toDept,
    Site = @toSite,
    Status = @toStatus,
    UpdatedAt = GETDATE()
WHERE SW_No = @swNo
  AND (IsDeleted IS NULL OR IsDeleted = 0)
  AND ISNULL(Status, N'') NOT IN (N'报废', N'Retired')%s`, siteCondition)
	updateResult, updateErr := dbTx.ExecContext(ctx, updateAssetSQL, updateArgs...)
	if updateErr != nil {
		return updateErr
	}
	if affectedRows, _ := updateResult.RowsAffected(); affectedRows == 0 {
		return errors.New("资产不存在、已移入回收站或处于报废终态，无法办理转移")
	}

	const insertTransferSQL = `
INSERT INTO dbo.Assets_Transfer_Logs
    (SW_No, Host_Name, From_Owner, From_Dept, From_Date, To_Owner, To_EmpNo, To_Title, To_Dept, To_Date, Remark)
VALUES
    (@swNo, @hostName, @fromOwner, @fromDept, GETDATE(), @toOwner, @toEmpNo, @toTitle, @toDept, GETDATE(), @remark)`
	if _, err := dbTx.ExecContext(ctx, insertTransferSQL,
		sql.Named("swNo", strings.TrimSpace(assetSwNo)),
		sql.Named("hostName", existingAsset.HostName),
		sql.Named("fromOwner", existingAsset.OwnerName),
		sql.Named("fromDept", existingAsset.Department),
		sql.Named("toOwner", strings.TrimSpace(transferReq.ToOwner)),
		sql.Named("toEmpNo", transferReq.ToEmpNo),
		sql.Named("toTitle", transferReq.ToTitle),
		sql.Named("toDept", targetDept),
		sql.Named("remark", transferReq.Remark),
	); err != nil {
		return err
	}

	changeSummary := fmt.Sprintf("责任人: %s(%s) → %s(%s); 备注: %s",
		existingAsset.OwnerName, existingAsset.Department, transferReq.ToOwner, targetDept, transferReq.Remark)
	const insertLogSQL = `
INSERT INTO dbo.Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
VALUES (@swNo, N'设备转移', @details, @operator, GETDATE())`
	if _, err := dbTx.ExecContext(ctx, insertLogSQL,
		sql.Named("swNo", strings.TrimSpace(assetSwNo)),
		sql.Named("details", changeSummary),
		sql.Named("operator", operatorName),
	); err != nil {
		return err
	}

	return dbTx.Commit()
}

// SoftDelete 批量软删除资产（移入回收站，IsDeleted = 1），支持厂区数据隔离。
func (repo *AssetRepository) SoftDelete(ctx context.Context, assetSwNos []string, scopedSite, operatorName string) (int, error) {
	deletedCount := 0
	trimmedSite := strings.TrimSpace(scopedSite)
	for _, assetSwNo := range assetSwNos {
		trimmedSwNo := strings.TrimSpace(assetSwNo)
		if trimmedSwNo == "" {
			continue
		}
		deleteSQL := `
UPDATE dbo.Assets_Master
SET IsDeleted = 1, DeletedAt = GETDATE(), UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)`
		queryArgs := []any{sql.Named("swNo", trimmedSwNo)}
		if trimmedSite != "" {
			deleteSQL += " AND Site = @scopedSite"
			queryArgs = append(queryArgs, sql.Named("scopedSite", trimmedSite))
		}
		execResult, execErr := repo.database.ExecContext(ctx, deleteSQL, queryArgs...)
		if execErr != nil {
			return deletedCount, execErr
		}
		if affectedRows, _ := execResult.RowsAffected(); affectedRows > 0 {
			deletedCount++
			_ = repo.WriteLog(ctx, trimmedSwNo, "移入回收站", "Web 端软删除资产", operatorName)
		}
	}
	return deletedCount, nil
}

// Restore 从回收站恢复资产到正式台账（IsDeleted = 0），支持厂区数据隔离。
func (repo *AssetRepository) Restore(ctx context.Context, assetSwNos []string, scopedSite, operatorName string) (int, error) {
	restoredCount := 0
	trimmedSite := strings.TrimSpace(scopedSite)
	for _, assetSwNo := range assetSwNos {
		trimmedSwNo := strings.TrimSpace(assetSwNo)
		if trimmedSwNo == "" {
			continue
		}
		restoreSQL := `
UPDATE dbo.Assets_Master
SET IsDeleted = 0, DeletedAt = NULL, UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND IsDeleted = 1`
		queryArgs := []any{sql.Named("swNo", trimmedSwNo)}
		if trimmedSite != "" {
			restoreSQL += " AND Site = @scopedSite"
			queryArgs = append(queryArgs, sql.Named("scopedSite", trimmedSite))
		}
		execResult, execErr := repo.database.ExecContext(ctx, restoreSQL, queryArgs...)
		if execErr != nil {
			return restoredCount, execErr
		}
		if affectedRows, _ := execResult.RowsAffected(); affectedRows > 0 {
			restoredCount++
			_ = repo.WriteLog(ctx, trimmedSwNo, "恢复资产", "从回收站恢复资产至台账", operatorName)
		}
	}
	return restoredCount, nil
}

// HardDelete 从回收站永久物理删除记录（仅限管理员，且强制校验 IsDeleted = 1 防误删在用资产）。
func (repo *AssetRepository) HardDelete(ctx context.Context, assetSwNos []string, operatorName string) (int, error) {
	purgedCount := 0
	for _, assetSwNo := range assetSwNos {
		trimmedSwNo := strings.TrimSpace(assetSwNo)
		if trimmedSwNo == "" {
			continue
		}
		execResult, execErr := repo.database.ExecContext(ctx, `DELETE FROM dbo.Assets_Master WHERE SW_No = @swNo AND IsDeleted = 1`, sql.Named("swNo", trimmedSwNo))
		if execErr != nil {
			return purgedCount, execErr
		}
		if affectedRows, _ := execResult.RowsAffected(); affectedRows > 0 {
			purgedCount++
			_ = repo.WriteLog(ctx, trimmedSwNo, "彻底清除", "管理员从回收站永久删除记录", operatorName)
		}
	}
	return purgedCount, nil
}

// UpdateNetworkCheck 将单次网络探测结果写回资产主表并追加检测历史记录。
func (repo *AssetRepository) UpdateNetworkCheck(
	ctx context.Context,
	assetSwNo string,
	netStatus string,
	latencyMs *int,
	openPortsText string,
	operatorName string,
) error {
	const updateSQL = `
UPDATE dbo.Assets_Master
SET Net_Status = @netStatus,
    Ping_Latency = @latency,
    Last_Check_Time = GETDATE(),
    Last_Network_Seen = CASE WHEN @netStatus = N'在线' THEN GETDATE() ELSE Last_Network_Seen END
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)`
	_, execErr := repo.database.ExecContext(ctx, updateSQL,
		sql.Named("netStatus", netStatus),
		sql.Named("latency", latencyMs),
		sql.Named("swNo", assetSwNo),
	)
	if execErr != nil {
		return execErr
	}
	_, _ = repo.database.ExecContext(ctx, `
INSERT INTO dbo.Network_Check_Logs (SW_No, Check_Time, Net_Status, Ping_Ms, Dns_Ok, Tcp_Ports, Operator)
VALUES (@swNo, GETDATE(), @netStatus, @latency, 1, @ports, @operator)`,
		sql.Named("swNo", assetSwNo),
		sql.Named("netStatus", netStatus),
		sql.Named("latency", latencyMs),
		sql.Named("ports", openPortsText),
		sql.Named("operator", operatorName),
	)
	return nil
}

// GetKpiSummary 一次 SQL 聚合计算终端台账顶部 KPI 卡片数值。
func (repo *AssetRepository) GetKpiSummary(ctx context.Context, scopedSite string) (*model.AssetKpiSummary, error) {
	whereClause := "WHERE (IsDeleted IS NULL OR IsDeleted = 0)"
	var queryArgs []any
	if scopedSite != "" {
		whereClause += " AND Site = @site"
		queryArgs = append(queryArgs, sql.Named("site", scopedSite))
	}
	querySQL := fmt.Sprintf(`
SELECT
    COUNT(1) AS Total,
    ISNULL(SUM(CASE WHEN Status IN (N'在用', N'In Use') THEN 1 ELSE 0 END), 0) AS InUse,
    ISNULL(SUM(CASE WHEN Status IN (N'闲置', N'In Stock') THEN 1 ELSE 0 END), 0) AS Idle,
    ISNULL(SUM(CASE WHEN Status IN (N'备用', N'Spare') THEN 1 ELSE 0 END), 0) AS Spare,
    ISNULL(SUM(CASE WHEN Status IN (N'维修中', N'In Repair') THEN 1 ELSE 0 END), 0) AS InRepair,
    ISNULL(SUM(CASE WHEN Status IN (N'借出', N'Borrowed') THEN 1 ELSE 0 END), 0) AS Borrowed,
    ISNULL(SUM(CASE WHEN Status IN (N'报废', N'Retired') THEN 1 ELSE 0 END), 0) AS Retired,
    ISNULL(SUM(CASE WHEN Agent_LastSeen >= DATEADD(DAY, -7, GETDATE()) THEN 1 ELSE 0 END), 0) AS OnlineAgent,
    ISNULL(SUM(CASE WHEN (Ssd_Wear_Life IS NOT NULL AND Ssd_Wear_Life <= 30) OR (Bsod_Count_30d IS NOT NULL AND Bsod_Count_30d >= 3) THEN 1 ELSE 0 END), 0) AS RiskHealth
FROM dbo.Assets_Master %s`, whereClause)

	var summaryRow struct {
		Total       int `db:"Total"`
		InUse       int `db:"InUse"`
		Idle        int `db:"Idle"`
		Spare       int `db:"Spare"`
		InRepair    int `db:"InRepair"`
		Borrowed    int `db:"Borrowed"`
		Retired     int `db:"Retired"`
		OnlineAgent int `db:"OnlineAgent"`
		RiskHealth  int `db:"RiskHealth"`
	}
	if queryErr := repo.database.GetContext(ctx, &summaryRow, querySQL, queryArgs...); queryErr != nil {
		return nil, queryErr
	}
	return &model.AssetKpiSummary{
		Total:       summaryRow.Total,
		InUse:       summaryRow.InUse,
		Idle:        summaryRow.Idle,
		Spare:       summaryRow.Spare,
		InRepair:    summaryRow.InRepair,
		Borrowed:    summaryRow.Borrowed,
		Retired:     summaryRow.Retired,
		OnlineAgent: summaryRow.OnlineAgent,
		RiskHealth:  summaryRow.RiskHealth,
	}, nil
}

// GetNetworkKpiSummary 聚合网络设施的在线/离线/异常计数及综合可用率。
func (repo *AssetRepository) GetNetworkKpiSummary(ctx context.Context, scopedSite string) (*model.NetworkKpiSummary, error) {
	whereClause := fmt.Sprintf("WHERE (IsDeleted IS NULL OR IsDeleted = 0) AND Device_Type IN (%s)", networkTypesSQL)
	var queryArgs []any
	if scopedSite != "" {
		whereClause += " AND Site = @site"
		queryArgs = append(queryArgs, sql.Named("site", scopedSite))
	}
	querySQL := fmt.Sprintf(`
SELECT
    COUNT(1) AS Total,
    ISNULL(SUM(CASE WHEN Net_Status = N'在线' THEN 1 ELSE 0 END), 0) AS Online,
    ISNULL(SUM(CASE WHEN Net_Status = N'离线' THEN 1 ELSE 0 END), 0) AS Offline,
    ISNULL(SUM(CASE WHEN Net_Status = N'异常' THEN 1 ELSE 0 END), 0) AS Abnormal
FROM dbo.Assets_Master %s`, whereClause)

	var netRow struct {
		Total    int `db:"Total"`
		Online   int `db:"Online"`
		Offline  int `db:"Offline"`
		Abnormal int `db:"Abnormal"`
	}
	if queryErr := repo.database.GetContext(ctx, &netRow, querySQL, queryArgs...); queryErr != nil {
		return nil, queryErr
	}
	onlineRate := 0.0
	if netRow.Total > 0 {
		onlineRate = float64(netRow.Online) * 100.0 / float64(netRow.Total)
	}
	return &model.NetworkKpiSummary{
		Total:      netRow.Total,
		Online:     netRow.Online,
		Offline:    netRow.Offline,
		Abnormal:   netRow.Abnormal,
		OnlineRate: onlineRate,
	}, nil
}

// GetMetaOptions 从当前台账提取厂区、部门、品牌下拉项，并结合静态规范枚举返回。
func (repo *AssetRepository) GetMetaOptions(ctx context.Context, scopedSite string) (*model.MetaOptions, error) {
	metaOptions := &model.MetaOptions{
		Sites:       []string{},
		Departments: []string{},
		DeviceTypes: model.AllDeviceTypes,
		Statuses:    model.AllAssetStatuses,
		Brands:      []string{},
		Roles:       model.AllUserRoles,
	}

	if scopedSite != "" {
		metaOptions.Sites = []string{scopedSite}
	} else {
		_ = repo.database.SelectContext(ctx, &metaOptions.Sites, `
SELECT DISTINCT Site FROM dbo.Assets_Master
WHERE (IsDeleted IS NULL OR IsDeleted = 0) AND ISNULL(Site, N'') <> N''
ORDER BY Site`)
	}

	deptWhere := "WHERE (IsDeleted IS NULL OR IsDeleted = 0) AND ISNULL(Department, N'') <> N''"
	var queryArgs []any
	if scopedSite != "" {
		deptWhere += " AND Site = @site"
		queryArgs = append(queryArgs, sql.Named("site", scopedSite))
	}
	_ = repo.database.SelectContext(ctx, &metaOptions.Departments, "SELECT DISTINCT Department FROM dbo.Assets_Master "+deptWhere+" ORDER BY Department", queryArgs...)
	_ = repo.database.SelectContext(ctx, &metaOptions.Brands, "SELECT DISTINCT Brand FROM dbo.Assets_Master WHERE (IsDeleted IS NULL OR IsDeleted = 0) AND ISNULL(Brand, N'') <> N'' ORDER BY Brand")

	return metaOptions, nil
}

// GetAssetSoftware 查询单台设备已采集的软件清单（上限 200 条），供详情抽屉展示。
func (repo *AssetRepository) GetAssetSoftware(ctx context.Context, assetSwNo string) ([]model.AssetSoftwareItem, error) {
	const querySQL = `
SELECT TOP 200
    Software_ID,
    ISNULL(SW_No, N'') AS SW_No,
    ISNULL(Display_Name, N'') AS Display_Name,
    ISNULL(Display_Version, N'') AS Display_Version,
    ISNULL(Publisher, N'') AS Publisher
FROM dbo.Assets_Software
WHERE SW_No = @swNo
ORDER BY Display_Name ASC`
	var items []model.AssetSoftwareItem
	if err := repo.database.SelectContext(ctx, &items, querySQL, sql.Named("swNo", strings.TrimSpace(assetSwNo))); err != nil {
		return []model.AssetSoftwareItem{}, err
	}
	if items == nil {
		items = []model.AssetSoftwareItem{}
	}
	return items, nil
}

// GetAssetWorkOrders 查询单台设备关联的最近 30 条 ITSM 报修工单记录。
func (repo *AssetRepository) GetAssetWorkOrders(ctx context.Context, assetSwNo string) ([]model.WorkOrderTicket, error) {
	const querySQL = `
SELECT TOP 30
    Ticket_ID,
    ISNULL(SW_No, N'') AS SW_No,
    Repair_Date,
    ISNULL(Requester, N'') AS Requester,
    ISNULL(Issue_Category, N'其他') AS Issue_Category,
    ISNULL(Symptom, N'') AS Symptom,
    ISNULL(Is_Resolved, 0) AS Is_Resolved,
    ISNULL(Solution, N'') AS Solution,
    ISNULL(Keywords, N'') AS Keywords,
    ISNULL(Handler, N'') AS Handler
FROM dbo.IT_Troubleshooting_Logs
WHERE SW_No = @swNo
ORDER BY Repair_Date DESC, Ticket_ID DESC`
	var tickets []model.WorkOrderTicket
	if err := repo.database.SelectContext(ctx, &tickets, querySQL, sql.Named("swNo", strings.TrimSpace(assetSwNo))); err != nil {
		return []model.WorkOrderTicket{}, err
	}
	if tickets == nil {
		tickets = []model.WorkOrderTicket{}
	}
	return tickets, nil
}

// BatchUpsertFromImport 在单个事务中批量导入 Excel 资产：
// - 不存在的 SW_No 执行新增入库；
// - 已存在且未删除、未报废（且符合厂区隔离范围）的 SW_No 执行字段增量更新；
// - 任一行数据库失败自动整体回滚。
func (repo *AssetRepository) BatchUpsertFromImport(
	ctx context.Context,
	importAssets []model.Asset,
	scopedSite string,
	operatorName string,
) (createdCount, updatedCount, skippedCount int, warnings []string, err error) {
	dbTx, txErr := repo.database.BeginTxx(ctx, nil)
	if txErr != nil {
		return 0, 0, 0, nil, txErr
	}
	defer func() { _ = dbTx.Rollback() }()

	trimmedScopedSite := strings.TrimSpace(scopedSite)
	warnings = []string{}

	for rowIdx, rawAsset := range importAssets {
		swNo := strings.TrimSpace(rawAsset.SwNo)
		if swNo == "" {
			skippedCount++
			continue
		}
		if trimmedScopedSite != "" {
			rawAsset.Site = trimmedScopedSite
		}
		if strings.TrimSpace(rawAsset.Status) == "" {
			rawAsset.Status = "在用"
		}
		if strings.TrimSpace(rawAsset.NetworkMode) == "" {
			rawAsset.NetworkMode = "办公网在线"
		}
		buyDateVal, dateErr := parseOptionalBuyDate(rawAsset.BuyDate)
		if dateErr != nil {
			skippedCount++
			warnings = append(warnings, fmt.Sprintf("第 %d 项 [%s] 购买日期无效已跳过：%s", rowIdx+1, swNo, rawAsset.BuyDate))
			continue
		}

		var existingMeta struct {
			Site      string `db:"Site"`
			Status    string `db:"Status"`
			IsDeleted int    `db:"IsDeleted"`
		}
		findErr := dbTx.GetContext(ctx, &existingMeta, `
SELECT ISNULL(Site, N'') AS Site, ISNULL(Status, N'') AS Status, ISNULL(IsDeleted, 0) AS IsDeleted
FROM dbo.Assets_Master WHERE SW_No = @swNo`, sql.Named("swNo", swNo))

		if errors.Is(findErr, sql.ErrNoRows) {
			if _, insErr := dbTx.ExecContext(ctx, `
INSERT INTO dbo.Assets_Master (
    SW_No, Site, Department, Device_Type, Status, Owner_Chinese_Name,
    Host_Name, Host_SN, Brand, Model, Processor, RAM, Hard_disk, OS,
    IP_Address, MAC_Address, Buy_Date, Buy_Price, Warranty, Vendor,
    Network_Mode, Remark, Net_Status, IsDeleted, UpdatedAt
) VALUES (
    @swNo, @site, @dept, @devType, @status, @owner,
    @hostName, @hostSN, @brand, @model, @cpu, @ram, @disk, @os,
    @ip, @mac, @buyDate, @buyPrice, @warranty, @vendor,
    @netMode, @remark, N'未知', 0, GETDATE()
)`,
				sql.Named("swNo", swNo),
				sql.Named("site", rawAsset.Site),
				sql.Named("dept", rawAsset.Department),
				sql.Named("devType", defaultString(rawAsset.DeviceType, "台式电脑")),
				sql.Named("status", rawAsset.Status),
				sql.Named("owner", rawAsset.OwnerName),
				sql.Named("hostName", rawAsset.HostName),
				sql.Named("hostSN", rawAsset.HostSN),
				sql.Named("brand", rawAsset.Brand),
				sql.Named("model", rawAsset.Model),
				sql.Named("cpu", rawAsset.Processor),
				sql.Named("ram", rawAsset.RAM),
				sql.Named("disk", rawAsset.HardDisk),
				sql.Named("os", rawAsset.OS),
				sql.Named("ip", rawAsset.IPAddress),
				sql.Named("mac", rawAsset.MacAddress),
				sql.Named("buyDate", buyDateVal),
				sql.Named("buyPrice", rawAsset.BuyPrice),
				sql.Named("warranty", rawAsset.Warranty),
				sql.Named("vendor", rawAsset.Vendor),
				sql.Named("netMode", rawAsset.NetworkMode),
				sql.Named("remark", rawAsset.Remark),
			); insErr != nil {
				return 0, 0, 0, warnings, fmt.Errorf("新增资产 %s 失败: %w", swNo, insErr)
			}
			_, _ = dbTx.ExecContext(ctx, `
INSERT INTO dbo.Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
VALUES (@swNo, N'批量导入', N'Excel 批量导入新建资产', @op, GETDATE())`,
				sql.Named("swNo", swNo), sql.Named("op", operatorName))
			createdCount++
			continue
		}
		if findErr != nil {
			return 0, 0, 0, warnings, findErr
		}

		// 已存在记录：保护回收站、报废终态与跨厂区资产
		if existingMeta.IsDeleted == 1 {
			skippedCount++
			warnings = append(warnings, fmt.Sprintf("[%s] 当前位于回收站，已跳过覆盖", swNo))
			continue
		}
		if existingMeta.Status == "报废" || existingMeta.Status == "Retired" {
			skippedCount++
			warnings = append(warnings, fmt.Sprintf("[%s] 处于报废终态，已跳过覆盖", swNo))
			continue
		}
		if trimmedScopedSite != "" && !strings.EqualFold(existingMeta.Site, trimmedScopedSite) {
			skippedCount++
			warnings = append(warnings, fmt.Sprintf("[%s] 属于其他厂区，无权覆盖", swNo))
			continue
		}

		if _, updErr := dbTx.ExecContext(ctx, `
UPDATE dbo.Assets_Master
SET Site = CASE WHEN @site <> N'' THEN @site ELSE Site END,
    Department = CASE WHEN @dept <> N'' THEN @dept ELSE Department END,
    Device_Type = CASE WHEN @devType <> N'' THEN @devType ELSE Device_Type END,
    Status = CASE WHEN @status <> N'' THEN @status ELSE Status END,
    Owner_Chinese_Name = CASE WHEN @owner <> N'' THEN @owner ELSE Owner_Chinese_Name END,
    Host_Name = CASE WHEN @hostName <> N'' THEN @hostName ELSE Host_Name END,
    Host_SN = CASE WHEN @hostSN <> N'' THEN @hostSN ELSE Host_SN END,
    Brand = CASE WHEN @brand <> N'' THEN @brand ELSE Brand END,
    Model = CASE WHEN @model <> N'' THEN @model ELSE Model END,
    Processor = CASE WHEN @cpu <> N'' THEN @cpu ELSE Processor END,
    RAM = CASE WHEN @ram <> N'' THEN @ram ELSE RAM END,
    Hard_disk = CASE WHEN @disk <> N'' THEN @disk ELSE Hard_disk END,
    OS = CASE WHEN @os <> N'' THEN @os ELSE OS END,
    IP_Address = CASE WHEN @ip <> N'' THEN @ip ELSE IP_Address END,
    MAC_Address = CASE WHEN @mac <> N'' THEN @mac ELSE MAC_Address END,
    Buy_Date = COALESCE(@buyDate, Buy_Date),
    Buy_Price = COALESCE(@buyPrice, Buy_Price),
    Warranty = CASE WHEN @warranty <> N'' THEN @warranty ELSE Warranty END,
    Vendor = CASE WHEN @vendor <> N'' THEN @vendor ELSE Vendor END,
    Remark = CASE WHEN @remark <> N'' THEN @remark ELSE Remark END,
    UpdatedAt = GETDATE()
WHERE SW_No = @swNo`,
			sql.Named("site", rawAsset.Site),
			sql.Named("dept", rawAsset.Department),
			sql.Named("devType", rawAsset.DeviceType),
			sql.Named("status", rawAsset.Status),
			sql.Named("owner", rawAsset.OwnerName),
			sql.Named("hostName", rawAsset.HostName),
			sql.Named("hostSN", rawAsset.HostSN),
			sql.Named("brand", rawAsset.Brand),
			sql.Named("model", rawAsset.Model),
			sql.Named("cpu", rawAsset.Processor),
			sql.Named("ram", rawAsset.RAM),
			sql.Named("disk", rawAsset.HardDisk),
			sql.Named("os", rawAsset.OS),
			sql.Named("ip", rawAsset.IPAddress),
			sql.Named("mac", rawAsset.MacAddress),
			sql.Named("buyDate", buyDateVal),
			sql.Named("buyPrice", rawAsset.BuyPrice),
			sql.Named("warranty", rawAsset.Warranty),
			sql.Named("vendor", rawAsset.Vendor),
			sql.Named("remark", rawAsset.Remark),
			sql.Named("swNo", swNo),
		); updErr != nil {
			return 0, 0, 0, warnings, fmt.Errorf("更新资产 %s 失败: %w", swNo, updErr)
		}
		_, _ = dbTx.ExecContext(ctx, `
INSERT INTO dbo.Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
VALUES (@swNo, N'批量导入', N'Excel 批量导入增量更新', @op, GETDATE())`,
			sql.Named("swNo", swNo), sql.Named("op", operatorName))
		updatedCount++
	}

	if commitErr := dbTx.Commit(); commitErr != nil {
		return 0, 0, 0, warnings, commitErr
	}
	return createdCount, updatedCount, skippedCount, warnings, nil
}

// escapeSQLLikeLiteral 转义 SQL Server LIKE 子句中的通配符（[ / % / _），防止用户输入触发意外全表匹配。
func escapeSQLLikeLiteral(rawKeyword string) string {
	replacer := strings.NewReplacer("[", "[[]", "%", "[%]", "_", "[_]")
	return replacer.Replace(rawKeyword)
}

func defaultString(value, fallback string) string {
	if strings.TrimSpace(value) == "" {
		return fallback
	}
	return strings.TrimSpace(value)
}
