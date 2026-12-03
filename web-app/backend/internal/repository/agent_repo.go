package repository

import (
	"context"
	"database/sql"
	"encoding/json"
	"errors"
	"fmt"
	"strings"
	"time"

	"github.com/jmoiron/sqlx"

	"itassetmanager-web/internal/model"
)

// AgentRepository 封装 dbo.Agent_Reports 表的探针上报接收、暂存查询与审核入库。
type AgentRepository struct {
	database  *sqlx.DB
	assetRepo *AssetRepository
}

// NewAgentRepository 创建探针上报仓储实例。
func NewAgentRepository(database *sqlx.DB, assetRepo *AssetRepository) *AgentRepository {
	return &AgentRepository{database: database, assetRepo: assetRepo}
}

// HandleIncomingReport 处理 ITAssetAgent.exe 上报的 JSON 数据：
// 1. 原始 JSON 写入 Agent_Reports 暂存表；
// 2. 按 Host_SN（优先）或 Host_Name 匹配 Assets_Master；
// 3. 命中已有资产时自动刷新动态硬件字段、实机遥测（SSD/蓝屏/主使用人）与心跳时间；未命中则等待人工审核入库。
func (repo *AgentRepository) HandleIncomingReport(ctx context.Context, rawJSONPayload, clientSourceIP string) (string, error) {
	var discoveryPayload model.MachineDiscoveryPayload
	if unmarshalErr := json.Unmarshal([]byte(rawJSONPayload), &discoveryPayload); unmarshalErr != nil {
		return "", fmt.Errorf("JSON 解析失败: %w", unmarshalErr)
	}
	if strings.TrimSpace(discoveryPayload.HostName) == "" && strings.TrimSpace(discoveryPayload.HostSN) == "" {
		return "", errors.New("上报载荷缺少 HostName 与 HostSN")
	}

	const insertReportSQL = `
INSERT INTO dbo.Agent_Reports (Host_Name, Host_SN, Ip_Address, Payload, Source_IP)
VALUES (@hostName, @hostSN, @ipAddress, @payload, @sourceIP)`
	if _, insertErr := repo.database.ExecContext(ctx, insertReportSQL,
		sql.Named("hostName", truncateRunes(discoveryPayload.HostName, 100)),
		sql.Named("hostSN", truncateRunes(discoveryPayload.HostSN, 100)),
		sql.Named("ipAddress", truncateRunes(discoveryPayload.IPAddress, 200)),
		sql.Named("payload", rawJSONPayload),
		sql.Named("sourceIP", truncateRunes(clientSourceIP, 50)),
	); insertErr != nil {
		return "", insertErr
	}

	matchedSwNo, lookupErr := repo.findKnownSwNo(ctx, discoveryPayload.HostSN, discoveryPayload.HostName)
	if lookupErr != nil {
		return "", lookupErr
	}
	if matchedSwNo == "" {
		return fmt.Sprintf("新机器 %s 已登记至待审核列表", defaultString(discoveryPayload.HostName, discoveryPayload.HostSN)), nil
	}

	const refreshAssetSQL = `
UPDATE dbo.Assets_Master
SET IP_Address = CASE WHEN @ip <> N'' THEN @ip ELSE IP_Address END,
    MAC_Address = CASE WHEN @mac <> N'' THEN @mac ELSE MAC_Address END,
    Disk_Type = CASE WHEN @diskType <> N'' THEN @diskType ELSE Disk_Type END,
    Disk_Model = CASE WHEN @diskModel <> N'' THEN @diskModel ELSE Disk_Model END,
    Memory_Type = CASE WHEN @memType <> N'' THEN @memType ELSE Memory_Type END,
    Memory_Detail = CASE WHEN @memDetail <> N'' THEN @memDetail ELSE Memory_Detail END,
    Memory_Slots = CASE WHEN @memSlots <> N'' THEN @memSlots ELSE Memory_Slots END,
    Monitor = CASE WHEN @monitor <> N'' THEN @monitor ELSE Monitor END,
    Battery = CASE WHEN @battery <> N'' THEN @battery ELSE Battery END,
    Last_Boot = CASE WHEN @lastBoot <> N'' THEN @lastBoot ELSE Last_Boot END,
    Disk_Serials = CASE WHEN @diskSerials <> N'' THEN @diskSerials ELSE Disk_Serials END,
    Video_Controller = CASE WHEN @gpu <> N'' THEN @gpu ELSE Video_Controller END,
    Ssd_Wear_Life = COALESCE(@ssdWearLife, Ssd_Wear_Life),
    Bsod_Count_30d = COALESCE(@bsod30d, Bsod_Count_30d),
    Primary_User_14d = CASE WHEN @primaryUser14d <> N'' THEN @primaryUser14d ELSE Primary_User_14d END,
    Agent_LastSeen = GETDATE(),
    Last_Network_Seen = GETDATE(),
    UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)`

	_, updateErr := repo.database.ExecContext(ctx, refreshAssetSQL,
		sql.Named("ip", truncateRunes(discoveryPayload.IPAddress, 255)),
		sql.Named("mac", truncateRunes(discoveryPayload.MacAddress, 100)),
		sql.Named("diskType", truncateRunes(discoveryPayload.DiskInterfaceType, 100)),
		sql.Named("diskModel", truncateRunes(discoveryPayload.DiskModel, 200)),
		sql.Named("memType", truncateRunes(discoveryPayload.MemoryType, 50)),
		sql.Named("memDetail", truncateRunes(discoveryPayload.MemoryDetail, 500)),
		sql.Named("memSlots", truncateRunes(discoveryPayload.MemorySlots, 100)),
		sql.Named("monitor", truncateRunes(discoveryPayload.Monitor, 500)),
		sql.Named("battery", truncateRunes(discoveryPayload.BatteryHealth, 100)),
		sql.Named("lastBoot", truncateRunes(discoveryPayload.LastBootTime, 100)),
		sql.Named("diskSerials", truncateRunes(discoveryPayload.DiskSerials, 500)),
		sql.Named("gpu", truncateRunes(discoveryPayload.VideoController, 500)),
		sql.Named("ssdWearLife", discoveryPayload.SsdRemainingLifePercent),
		sql.Named("bsod30d", discoveryPayload.BsodCount30d),
		sql.Named("primaryUser14d", truncateRunes(discoveryPayload.PrimaryUser14d, 100)),
		sql.Named("swNo", matchedSwNo),
	)
	if updateErr != nil {
		return "", updateErr
	}

	// 同步落库该终端本次上报的已装软件清单与 USB 移动存储取证痕迹，确保「授权」与「取证」工作台持续更新
	repo.syncAgentSoftwareAndUsb(ctx, matchedSwNo, defaultString(discoveryPayload.HostName, matchedSwNo), &discoveryPayload)

	return fmt.Sprintf("已知资产 %s 已自动刷新硬件、软件与实机遥测心跳", matchedSwNo), nil
}

// syncAgentSoftwareAndUsb 将 Agent 采集的软件清单（Assets_Software）与移动存储记录（Asset_Usb_Logs）幂等写入数据库。
func (repo *AgentRepository) syncAgentSoftwareAndUsb(
	ctx context.Context,
	assetSwNo string,
	hostName string,
	payload *model.MachineDiscoveryPayload,
) {
	// 1. 事务全量替换该机器的已装软件清单（仅当载荷包含软件数据时执行，防止心跳包清空既有软件）
	if len(payload.Software) > 0 {
		if dbTx, txErr := repo.database.BeginTxx(ctx, nil); txErr == nil {
			defer func() { _ = dbTx.Rollback() }()
			if _, delErr := dbTx.ExecContext(ctx, `DELETE FROM dbo.Assets_Software WHERE SW_No = @swNo`, sql.Named("swNo", assetSwNo)); delErr == nil {
				for _, sw := range payload.Software {
					cleanName := truncateRunes(sw.DisplayName, 255)
					if cleanName == "" {
						continue
					}
					_, _ = dbTx.ExecContext(ctx, `
INSERT INTO dbo.Assets_Software (SW_No, Display_Name, Display_Version, Publisher)
VALUES (@swNo, @name, @ver, @pub)`,
						sql.Named("swNo", assetSwNo),
						sql.Named("name", cleanName),
						sql.Named("ver", truncateRunes(sw.DisplayVersion, 100)),
						sql.Named("pub", truncateRunes(sw.Publisher, 255)),
					)
				}
				_ = dbTx.Commit()
			}
		}
	}

	// 2. 按 (SW_No, Device_Serial) 幂等写入或刷新 USB 插拔取证记录
	for _, usbRec := range payload.UsbHistories {
		serial := truncateRunes(usbRec.DeviceSerial, 150)
		if serial == "" {
			continue
		}
		firstTime := parseOptionalTimestamp(usbRec.FirstConnected)
		lastTime := parseOptionalTimestamp(usbRec.LastConnected)
		_, _ = repo.database.ExecContext(ctx, `
IF EXISTS (SELECT 1 FROM dbo.Asset_Usb_Logs WHERE SW_No = @swNo AND Device_Serial = @serial)
BEGIN
    UPDATE dbo.Asset_Usb_Logs
    SET Host_Name = CASE WHEN @hostName <> N'' THEN @hostName ELSE Host_Name END,
        Device_Name = CASE WHEN @name <> N'' THEN @name ELSE Device_Name END,
        Vendor_ID = CASE WHEN @vid <> N'' THEN @vid ELSE Vendor_ID END,
        Drive_Letter = CASE WHEN @letter <> N'' THEN @letter ELSE Drive_Letter END,
        Volume_Label = CASE WHEN @vol <> N'' THEN @vol ELSE Volume_Label END,
        First_Connected = CASE WHEN First_Connected IS NULL THEN @first ELSE First_Connected END,
        Last_Connected = COALESCE(@last, Last_Connected, GETDATE()),
        Last_User = CASE WHEN @lastUser <> N'' THEN @lastUser ELSE Last_User END
    WHERE SW_No = @swNo AND Device_Serial = @serial;
END
ELSE
BEGIN
    INSERT INTO dbo.Asset_Usb_Logs
        (SW_No, Host_Name, Device_Name, Device_Serial, Vendor_ID, Drive_Letter, Volume_Label, First_Connected, Last_Connected, Last_User)
    VALUES
        (@swNo, @hostName, @name, @serial, @vid, @letter, @vol, COALESCE(@first, GETDATE()), COALESCE(@last, GETDATE()), @lastUser);
END`,
			sql.Named("swNo", assetSwNo),
			sql.Named("hostName", truncateRunes(hostName, 100)),
			sql.Named("name", truncateRunes(usbRec.DeviceName, 255)),
			sql.Named("serial", serial),
			sql.Named("vid", truncateRunes(usbRec.VendorID, 100)),
			sql.Named("letter", truncateRunes(usbRec.DriveLetter, 10)),
			sql.Named("vol", truncateRunes(usbRec.VolumeLabel, 100)),
			sql.Named("first", firstTime),
			sql.Named("last", lastTime),
			sql.Named("lastUser", truncateRunes(usbRec.LastUser, 100)),
		)
	}
}

func parseOptionalTimestamp(rawText string) any {
	trimmed := strings.TrimSpace(rawText)
	if trimmed == "" {
		return nil
	}
	layouts := []string{
		time.RFC3339,
		"2006-01-02T15:04:05",
		"2006-01-02 15:04:05",
		"2006-01-02",
	}
	for _, layout := range layouts {
		if parsed, err := time.Parse(layout, trimmed); err == nil {
			return parsed
		}
	}
	return nil
}

// findKnownSwNo 按序列号优先、主机名次之的顺序在正式台账中检索已有资产编号。
func (repo *AgentRepository) findKnownSwNo(ctx context.Context, hostSN, hostName string) (string, error) {
	if trimmedSN := strings.TrimSpace(hostSN); trimmedSN != "" {
		var matchedSwNo string
		err := repo.database.GetContext(ctx, &matchedSwNo, `
SELECT TOP 1 SW_No FROM dbo.Assets_Master
WHERE (IsDeleted IS NULL OR IsDeleted = 0) AND Host_SN = @sn`, sql.Named("sn", trimmedSN))
		if err == nil && matchedSwNo != "" {
			return matchedSwNo, nil
		}
	}
	if trimmedHost := strings.TrimSpace(hostName); trimmedHost != "" {
		var matchedSwNo string
		err := repo.database.GetContext(ctx, &matchedSwNo, `
SELECT TOP 1 SW_No FROM dbo.Assets_Master
WHERE (IsDeleted IS NULL OR IsDeleted = 0) AND Host_Name = @hn`, sql.Named("hn", trimmedHost))
		if err == nil && matchedSwNo != "" {
			return matchedSwNo, nil
		}
	}
	return "", nil
}

// ListReports 返回 Agent 上报列表与顶部 KPI 统计摘要。
func (repo *AgentRepository) ListReports(ctx context.Context, onlyPending bool, maxRows int) ([]model.AgentReport, *model.AgentKpiSummary, error) {
	if maxRows <= 0 || maxRows > 500 {
		maxRows = 200
	}

	var kpiSummary model.AgentKpiSummary
	_ = repo.database.GetContext(ctx, &kpiSummary.TotalReports, `SELECT COUNT(1) FROM dbo.Agent_Reports`)
	_ = repo.database.GetContext(ctx, &kpiSummary.IngestedCount, `SELECT COUNT(1) FROM dbo.Agent_Reports WHERE Ingested = 1`)
	_ = repo.database.GetContext(ctx, &kpiSummary.DistinctHosts, `SELECT COUNT(DISTINCT ISNULL(NULLIF(Host_SN, N''), Host_Name)) FROM dbo.Agent_Reports`)
	_ = repo.database.GetContext(ctx, &kpiSummary.PendingCount, `
SELECT COUNT(1)
FROM (
    SELECT MAX(Report_ID) AS MaxId
    FROM dbo.Agent_Reports r
    WHERE r.Ingested = 0
      AND NOT EXISTS (
          SELECT 1 FROM dbo.Assets_Master a
          WHERE (a.IsDeleted IS NULL OR a.IsDeleted = 0)
            AND ((ISNULL(r.Host_SN, N'') <> N'' AND a.Host_SN = r.Host_SN)
              OR (ISNULL(r.Host_SN, N'') = N'' AND ISNULL(r.Host_Name, N'') <> N'' AND a.Host_Name = r.Host_Name))
      )
    GROUP BY ISNULL(r.Host_SN, N''), ISNULL(r.Host_Name, N'')
) pending_groups`)

	var querySQL string
	if onlyPending {
		querySQL = fmt.Sprintf(`
SELECT TOP %d
    r.Report_ID,
    ISNULL(r.Host_Name, N'') AS Host_Name,
    ISNULL(r.Host_SN, N'') AS Host_SN,
    ISNULL(r.Ip_Address, N'') AS Ip_Address,
    ISNULL(r.Source_IP, N'') AS Source_IP,
    r.Received_At,
    r.Ingested,
    r.Ingested_At,
    ISNULL(r.Ingested_By, N'') AS Ingested_By,
    N'' AS Matched_SW_No
FROM dbo.Agent_Reports r
CROSS APPLY (
    SELECT MAX(r2.Report_ID) AS MaxId
    FROM dbo.Agent_Reports r2
    WHERE r2.Ingested = 0
      AND ISNULL(r2.Host_SN, N'') = ISNULL(r.Host_SN, N'')
      AND ISNULL(r2.Host_Name, N'') = ISNULL(r.Host_Name, N'')
) latest
WHERE r.Ingested = 0
  AND r.Report_ID = latest.MaxId
  AND NOT EXISTS (
      SELECT 1 FROM dbo.Assets_Master a
      WHERE (a.IsDeleted IS NULL OR a.IsDeleted = 0)
        AND ((ISNULL(r.Host_SN, N'') <> N'' AND a.Host_SN = r.Host_SN)
          OR (ISNULL(r.Host_SN, N'') = N'' AND ISNULL(r.Host_Name, N'') <> N'' AND a.Host_Name = r.Host_Name))
  )
ORDER BY r.Received_At DESC`, maxRows)
	} else {
		querySQL = fmt.Sprintf(`
SELECT TOP %d
    r.Report_ID,
    ISNULL(r.Host_Name, N'') AS Host_Name,
    ISNULL(r.Host_SN, N'') AS Host_SN,
    ISNULL(r.Ip_Address, N'') AS Ip_Address,
    ISNULL(r.Source_IP, N'') AS Source_IP,
    r.Received_At,
    r.Ingested,
    r.Ingested_At,
    ISNULL(r.Ingested_By, N'') AS Ingested_By,
    ISNULL((
        SELECT TOP 1 a.SW_No FROM dbo.Assets_Master a
        WHERE (a.IsDeleted IS NULL OR a.IsDeleted = 0)
          AND ((ISNULL(r.Host_SN, N'') <> N'' AND a.Host_SN = r.Host_SN)
            OR (ISNULL(r.Host_SN, N'') = N'' AND ISNULL(r.Host_Name, N'') <> N'' AND a.Host_Name = r.Host_Name))
    ), N'') AS Matched_SW_No
FROM dbo.Agent_Reports r
ORDER BY r.Received_At DESC`, maxRows)
	}

	var reportList []model.AgentReport
	if queryErr := repo.database.SelectContext(ctx, &reportList, querySQL); queryErr != nil {
		return nil, &kpiSummary, queryErr
	}
	if reportList == nil {
		reportList = []model.AgentReport{}
	}
	for index := range reportList {
		reportItem := &reportList[index]
		if reportItem.Ingested {
			reportItem.StatusText = "已入库"
			if reportItem.IngestedBy != "" {
				reportItem.StatusText += " · " + reportItem.IngestedBy
			}
			reportItem.CanIngest = false
		} else if reportItem.MatchedSwNo != "" {
			reportItem.StatusText = "已知资产 · " + reportItem.MatchedSwNo
			reportItem.CanIngest = false
		} else {
			reportItem.StatusText = "待入库"
			reportItem.CanIngest = true
		}
	}
	return reportList, &kpiSummary, nil
}

// IngestReports 将人工审核勾选的待入库上报记录转为正式资产并标记 Ingested = 1。
func (repo *AgentRepository) IngestReports(ctx context.Context, reportIDs []int64, defaultSite, operatorName string) (int, error) {
	ingestedCount := 0
	for _, reportID := range reportIDs {
		var rawRecord struct {
			HostName string `db:"Host_Name"`
			HostSN   string `db:"Host_SN"`
			Payload  string `db:"Payload"`
		}
		if findErr := repo.database.GetContext(ctx, &rawRecord, `
SELECT ISNULL(Host_Name, N'') AS Host_Name, ISNULL(Host_SN, N'') AS Host_SN, ISNULL(Payload, N'') AS Payload
FROM dbo.Agent_Reports WHERE Report_ID = @id`, sql.Named("id", reportID)); findErr != nil {
			continue
		}

		var discoveryPayload model.MachineDiscoveryPayload
		_ = json.Unmarshal([]byte(rawRecord.Payload), &discoveryPayload)

		// 先按序列号/主机名检查该设备是否已在正式台账中存在，避免重复建档
		knownSwNo, _ := repo.findKnownSwNo(ctx,
			defaultString(discoveryPayload.HostSN, rawRecord.HostSN),
			defaultString(discoveryPayload.HostName, rawRecord.HostName),
		)
		if knownSwNo != "" {
			_, _ = repo.database.ExecContext(ctx, `
UPDATE dbo.Agent_Reports
SET Ingested = 1, Ingested_At = GETDATE(), Ingested_By = @op
WHERE Report_ID = @id`, sql.Named("op", operatorName), sql.Named("id", reportID))
			continue
		}

		assetSwNo := defaultString(discoveryPayload.SwNo, defaultString(discoveryPayload.HostName, rawRecord.HostName))
		if assetSwNo == "" {
			assetSwNo = fmt.Sprintf("AG-%d", reportID)
		}
		assetSwNo = truncateRunes(assetSwNo, 20)

		// 若截断后的 SW_No 与其他资产（含回收站记录）主键冲突，自动改用无冲突的 AG-<ReportID> 编号
		if collidingAsset, _ := repo.assetRepo.GetBySwNo(ctx, assetSwNo); collidingAsset != nil {
			assetSwNo = truncateRunes(fmt.Sprintf("AG-%d", reportID), 20)
			if secondCheck, _ := repo.assetRepo.GetBySwNo(ctx, assetSwNo); secondCheck != nil {
				continue
			}
		}

		resolvedOwner := defaultString(discoveryPayload.AdDisplayName, discoveryPayload.OwnerName)
		resolvedSite := defaultString(defaultSite, discoveryPayload.Site)
		newAsset := &model.Asset{
			SwNo:                    assetSwNo,
			Site:                    resolvedSite,
			Department:              discoveryPayload.AdDepartment,
			DeviceType:              defaultString(discoveryPayload.DeviceType, "台式电脑"),
			Status:                  "在用",
			OwnerName:               resolvedOwner,
			HostName:                defaultString(discoveryPayload.HostName, rawRecord.HostName),
			HostSN:                  defaultString(discoveryPayload.HostSN, rawRecord.HostSN),
			Brand:                   discoveryPayload.Brand,
			Model:                   discoveryPayload.Model,
			Processor:               discoveryPayload.Processor,
			RAM:                     discoveryPayload.RAM,
			MemoryType:              discoveryPayload.MemoryType,
			MemoryDetail:            discoveryPayload.MemoryDetail,
			MemorySlots:             discoveryPayload.MemorySlots,
			HardDisk:                discoveryPayload.HardDisk,
			DiskType:                discoveryPayload.DiskInterfaceType,
			DiskModel:               discoveryPayload.DiskModel,
			DiskSerials:             discoveryPayload.DiskSerials,
			VideoController:         discoveryPayload.VideoController,
			OS:                      discoveryPayload.OS,
			Antivirus:               discoveryPayload.Antivirus,
			IPAddress:               discoveryPayload.IPAddress,
			MacAddress:              discoveryPayload.MacAddress,
			Monitor:                 discoveryPayload.Monitor,
			Battery:                 discoveryPayload.BatteryHealth,
			LastBoot:                discoveryPayload.LastBootTime,
			NetStatus:               "在线",
			NetworkMode:             "办公网在线",
			SsdRemainingLifePercent: discoveryPayload.SsdRemainingLifePercent,
			BsodCount30d:            discoveryPayload.BsodCount30d,
			PrimaryUser14d:          discoveryPayload.PrimaryUser14d,
		}
		if createErr := repo.assetRepo.Create(ctx, newAsset, operatorName); createErr != nil {
			return ingestedCount, createErr
		}
		_, _ = repo.database.ExecContext(ctx, `
UPDATE dbo.Assets_Master
SET Ssd_Wear_Life = @ssd, Bsod_Count_30d = @bsod, Primary_User_14d = @pu, Agent_LastSeen = GETDATE(), Last_Network_Seen = GETDATE()
WHERE SW_No = @swNo`,
			sql.Named("ssd", discoveryPayload.SsdRemainingLifePercent),
			sql.Named("bsod", discoveryPayload.BsodCount30d),
			sql.Named("pu", truncateRunes(discoveryPayload.PrimaryUser14d, 100)),
			sql.Named("swNo", assetSwNo),
		)
		repo.syncAgentSoftwareAndUsb(ctx, assetSwNo, defaultString(discoveryPayload.HostName, rawRecord.HostName), &discoveryPayload)

		_, _ = repo.database.ExecContext(ctx, `
UPDATE dbo.Agent_Reports
SET Ingested = 1, Ingested_At = GETDATE(), Ingested_By = @op
WHERE Report_ID = @id`, sql.Named("op", operatorName), sql.Named("id", reportID))
		ingestedCount++
	}
	return ingestedCount, nil
}

// truncateRunes 按 Unicode 字符数（rune）安全截断，避免把中文 UTF-8 字节截断成乱码。
func truncateRunes(text string, maxLength int) string {
	runes := []rune(strings.TrimSpace(text))
	if len(runes) <= maxLength {
		return string(runes)
	}
	return string(runes[:maxLength])
}
