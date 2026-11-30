// 本文件实现 Phase 3 七大高级工作台 HTTP 处理器：
// 扫描(Discovery)、授权(Software)、取证(USB)、预警(Anomalies)、迁移(OS Migration)、盘活(Reutilization)、分类(Classification)。
package handler

import (
	"fmt"
	"net/http"
	"strconv"
	"strings"

	"github.com/gin-gonic/gin"

	"itassetmanager-web/internal/auth"
	"itassetmanager-web/internal/model"
	"itassetmanager-web/internal/repository"
	"itassetmanager-web/internal/service"
)

// Phase3Handler 聚合 Phase 3 全部业务仓储与评估引擎依赖。
type Phase3Handler struct {
	assetRepo          *repository.AssetRepository
	softwareAuditRepo  *repository.SoftwareAuditRepository
	usbAuditRepo       *repository.UsbAuditRepository
	classificationRepo *repository.ClassificationRepository
}

func NewPhase3Handler(
	assetRepo *repository.AssetRepository,
	softwareAuditRepo *repository.SoftwareAuditRepository,
	usbAuditRepo *repository.UsbAuditRepository,
	classificationRepo *repository.ClassificationRepository,
) *Phase3Handler {
	return &Phase3Handler{
		assetRepo:          assetRepo,
		softwareAuditRepo:  softwareAuditRepo,
		usbAuditRepo:       usbAuditRepo,
		classificationRepo: classificationRepo,
	}
}

// ==================== 1. 局域网主动扫描 ====================

// RunSubnetScan 解析网段并发起 Go 高并发协程池扫描，同时与现有台账比对标注已知/新设备。
func (phase3 *Phase3Handler) RunSubnetScan(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var req model.SubnetScanRequest
	if err := ginCtx.ShouldBindJSON(&req); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请输入要扫描的 CIDR 网段或 IP 区间"})
		return
	}

	targetIPs, parseErr := service.ExpandTargetIPRange(req.TargetRange)
	if parseErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": parseErr.Error()})
		return
	}

	// 预先加载现有台账 IP -> SW_No 映射，扫描完成后立即标注新旧设备
	existingAssets, _ := phase3.assetRepo.ListAllForExport(ginCtx.Request.Context(), model.AssetFilter{
		Site:        currentUser.ScopedSite(),
		ShowRetired: false,
	})
	knownIPToSwNo := make(map[string]string, len(existingAssets))
	for _, assetItem := range existingAssets {
		for _, ipPart := range strings.Split(assetItem.IPAddress, ";") {
			cleanIP := strings.TrimSpace(ipPart)
			if cleanIP != "" {
				knownIPToSwNo[cleanIP] = assetItem.SwNo
			}
		}
	}

	discovered := service.ScanSubnetConcurrent(ginCtx.Request.Context(), targetIPs, req.Concurrency, knownIPToSwNo)
	newCount := 0
	for _, host := range discovered {
		if !host.IsKnownAsset {
			newCount++
		}
	}

	ginCtx.JSON(http.StatusOK, gin.H{
		"scannedCount": len(targetIPs),
		"onlineCount":  len(discovered),
		"newCount":     newCount,
		"items":        discovered,
	})
}

// IngestDiscoveredHosts 将扫描发现的新设备一键批量入库至 Assets_Master。
func (phase3 *Phase3Handler) IngestDiscoveredHosts(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var payload struct {
		Site  string                       `json:"site"`
		Hosts []model.DiscoveredHostResult `json:"hosts" binding:"required,min=1"`
	}
	if err := ginCtx.ShouldBindJSON(&payload); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请先勾选待入库的扫描设备"})
		return
	}

	targetSite := strings.TrimSpace(payload.Site)
	if scoped := currentUser.ScopedSite(); scoped != "" {
		targetSite = scoped
	}

	createdCount := 0
	for _, host := range payload.Hosts {
		if host.IsKnownAsset || strings.TrimSpace(host.IPAddress) == "" {
			continue
		}
		swNo := "NET-" + strings.ReplaceAll(host.IPAddress, ".", "-")
		if len(swNo) > 20 {
			swNo = swNo[:20]
		}
		if existing, _ := phase3.assetRepo.GetBySwNo(ginCtx.Request.Context(), swNo); existing != nil {
			continue
		}
		assetRecord := &model.Asset{
			SwNo:        swNo,
			Site:        targetSite,
			DeviceType:  host.GuessedDeviceType,
			Status:      "在用",
			AssetName:   host.HostName,
			HostName:    host.HostName,
			IPAddress:   host.IPAddress,
			NetStatus:   "在线",
			NetworkMode: "办公网在线",
			Remark:      fmt.Sprintf("局域网扫描自动发现（开放端口：%s）", host.OpenPorts),
		}
		if err := phase3.assetRepo.Create(ginCtx.Request.Context(), assetRecord, currentUser.DisplayOperator()); err == nil {
			createdCount++
		}
	}

	ginCtx.JSON(http.StatusOK, gin.H{
		"ingested": createdCount,
		"message":  fmt.Sprintf("已将 %d 台新发现设备入库台账", createdCount),
	})
}

// ==================== 2. 软件与商业授权合规 ====================

func (phase3 *Phase3Handler) GetSoftwareAuditOverview(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	softwareList, policies, licenses, err := phase3.softwareAuditRepo.ListAggregatedSoftware(
		ginCtx.Request.Context(),
		ginCtx.Query("search"),
		currentUser.ScopedSite(),
	)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}

	blacklistHits, overSeatCount := 0, 0
	for _, item := range softwareList {
		if item.PolicyType == "Blacklist" {
			blacklistHits++
		}
		if item.IsOverSeated {
			overSeatCount++
		}
	}

	ginCtx.JSON(http.StatusOK, gin.H{
		"software": softwareList,
		"policies": policies,
		"licenses": licenses,
		"kpi": gin.H{
			"distinctSoftware": len(softwareList),
			"blacklistHits":    blacklistHits,
			"overSeatCount":    overSeatCount,
			"policyCount":      len(policies),
		},
	})
}

func (phase3 *Phase3Handler) CreateSoftwarePolicy(ginCtx *gin.Context) {
	var pol model.SoftwarePolicy
	if err := ginCtx.ShouldBindJSON(&pol); err != nil || strings.TrimSpace(pol.SoftwarePattern) == "" {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请填写软件匹配关键字"})
		return
	}
	if err := phase3.softwareAuditRepo.SavePolicy(ginCtx.Request.Context(), &pol); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusCreated, gin.H{"message": "软件合规策略已添加"})
}

func (phase3 *Phase3Handler) DeleteSoftwarePolicy(ginCtx *gin.Context) {
	policyID, _ := strconv.Atoi(ginCtx.Param("id"))
	if err := phase3.softwareAuditRepo.DeletePolicy(ginCtx.Request.Context(), policyID); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "策略已删除"})
}

// ==================== 3. USB 移动介质防泄密取证 ====================

func (phase3 *Phase3Handler) GetUsbAuditOverview(ginCtx *gin.Context) {
	onlyUnauthorized := ginCtx.Query("onlyUnauthorized") == "true"
	logs, whitelist, err := phase3.usbAuditRepo.ListLogsAndWhitelist(
		ginCtx.Request.Context(),
		onlyUnauthorized,
		ginCtx.Query("search"),
	)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}

	unauthorizedCount := 0
	for _, logItem := range logs {
		if !logItem.IsAuthorized {
			unauthorizedCount++
		}
	}

	ginCtx.JSON(http.StatusOK, gin.H{
		"logs":      logs,
		"whitelist": whitelist,
		"kpi": gin.H{
			"totalLogs":         len(logs),
			"unauthorizedCount": unauthorizedCount,
			"whitelistCount":    len(whitelist),
		},
	})
}

func (phase3 *Phase3Handler) AddUsbWhitelist(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var device model.AuthorizedUsbDevice
	if err := ginCtx.ShouldBindJSON(&device); err != nil || strings.TrimSpace(device.DeviceSerial) == "" {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请填写 USB 设备硬件序列号"})
		return
	}
	if err := phase3.usbAuditRepo.AddWhitelist(ginCtx.Request.Context(), &device, currentUser.DisplayOperator()); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "添加白名单失败（序列号可能已存在）: " + err.Error()})
		return
	}
	ginCtx.JSON(http.StatusCreated, gin.H{"message": "已加入企业受信 U 盘白名单"})
}

func (phase3 *Phase3Handler) DeleteUsbWhitelist(ginCtx *gin.Context) {
	whitelistID, _ := strconv.Atoi(ginCtx.Param("id"))
	if err := phase3.usbAuditRepo.DeleteWhitelist(ginCtx.Request.Context(), whitelistID); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "已从白名单移除"})
}

// ==================== 4. 多维风险与异常预警 ====================

func (phase3 *Phase3Handler) ListAnomalies(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	assets, err := phase3.assetRepo.ListAllForExport(ginCtx.Request.Context(), model.AssetFilter{
		Site:        currentUser.ScopedSite(),
		ShowRetired: false,
	})
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}

	anomalies := service.EvaluateAssetAnomalies(assets)
	highCount, medCount, tipCount := 0, 0, 0
	for _, item := range anomalies {
		switch item.Severity {
		case "高危":
			highCount++
		case "中危":
			medCount++
		default:
			tipCount++
		}
	}

	ginCtx.JSON(http.StatusOK, gin.H{
		"items": anomalies,
		"kpi": gin.H{
			"total":  len(anomalies),
			"high":   highCount,
			"medium": medCount,
			"tip":    tipCount,
		},
	})
}

// ==================== 5. Windows 11 升级迁移评估 ====================

func (phase3 *Phase3Handler) GetOsMigrationReport(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	assets, err := phase3.assetRepo.ListAllForExport(ginCtx.Request.Context(), model.AssetFilter{
		Site:        currentUser.ScopedSite(),
		ShowRetired: false,
	})
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	items, kpi := service.EvaluateOsMigration(assets)
	ginCtx.JSON(http.StatusOK, gin.H{"items": items, "kpi": kpi})
}

// ==================== 6. 闲置资产盘活匹配 ====================

func (phase3 *Phase3Handler) GetReutilizationPool(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	allAssets, err := phase3.assetRepo.ListAllForExport(ginCtx.Request.Context(), model.AssetFilter{
		Site:        currentUser.ScopedSite(),
		ShowRetired: false,
	})
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}

	idleAssets := []model.Asset{}
	totalOriginalValue := 0.0
	highSpecCount := 0
	for _, assetItem := range allAssets {
		if assetItem.Status == "闲置" || assetItem.Status == "备用" {
			idleAssets = append(idleAssets, assetItem)
			if assetItem.BuyPrice != nil {
				totalOriginalValue += *assetItem.BuyPrice
			}
			if service.ParseRamGB(assetItem.RAM) >= 16 {
				highSpecCount++
			}
		}
	}

	ginCtx.JSON(http.StatusOK, gin.H{
		"items": idleAssets,
		"kpi": gin.H{
			"idleCount":          len(idleAssets),
			"totalOriginalValue": totalOriginalValue,
			"estimatedNetValue":  totalOriginalValue * 0.65,
			"highSpecCount":      highSpecCount,
		},
	})
}

func (phase3 *Phase3Handler) MatchReutilizationDemand(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var req model.ReutilizationMatchRequest
	if err := ginCtx.ShouldBindJSON(&req); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "匹配参数无效"})
		return
	}

	allAssets, err := phase3.assetRepo.ListAllForExport(ginCtx.Request.Context(), model.AssetFilter{
		Site:        currentUser.ScopedSite(),
		ShowRetired: false,
	})
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}

	idleAssets := []model.Asset{}
	for _, assetItem := range allAssets {
		if assetItem.Status == "闲置" || assetItem.Status == "备用" {
			idleAssets = append(idleAssets, assetItem)
		}
	}

	matchResult := service.MatchIdleAssetForDemand(idleAssets, req)
	ginCtx.JSON(http.StatusOK, matchResult)
}

// ==================== 7. CMDB 自动分类与 IPAM 网段规划 ====================

func (phase3 *Phase3Handler) GetClassificationOverview(ginCtx *gin.Context) {
	rules, subnets, err := phase3.classificationRepo.ListRulesAndSubnets(ginCtx.Request.Context())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{
		"rules":   rules,
		"subnets": subnets,
	})
}

func (phase3 *Phase3Handler) CreateClassificationRule(ginCtx *gin.Context) {
	var rule model.ClassificationRule
	if err := ginCtx.ShouldBindJSON(&rule); err != nil || strings.TrimSpace(rule.RuleName) == "" {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请填写规则名称"})
		return
	}
	if rule.Confidence <= 0 {
		rule.Confidence = 95
	}
	if err := phase3.classificationRepo.SaveRule(ginCtx.Request.Context(), &rule); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusCreated, gin.H{"message": "分类规则已新增"})
}

func (phase3 *Phase3Handler) DeleteClassificationRule(ginCtx *gin.Context) {
	ruleID, _ := strconv.Atoi(ginCtx.Param("id"))
	if err := phase3.classificationRepo.DeleteRule(ginCtx.Request.Context(), ruleID); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "分类规则已删除"})
}

func (phase3 *Phase3Handler) CreateSubnetZone(ginCtx *gin.Context) {
	var subnet model.SubnetZoneRule
	if err := ginCtx.ShouldBindJSON(&subnet); err != nil || strings.TrimSpace(subnet.SubnetCIDR) == "" {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请填写网段 CIDR 与区域名称"})
		return
	}
	if err := phase3.classificationRepo.SaveSubnet(ginCtx.Request.Context(), &subnet); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusCreated, gin.H{"message": "IPAM 网段策略已新增"})
}

func (phase3 *Phase3Handler) DeleteSubnetZone(ginCtx *gin.Context) {
	subnetID, _ := strconv.Atoi(ginCtx.Param("id"))
	if err := phase3.classificationRepo.DeleteSubnet(ginCtx.Request.Context(), subnetID); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "IPAM 网段策略已删除"})
}

func (phase3 *Phase3Handler) DryRunClassification(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	rules, subnets, err := phase3.classificationRepo.ListRulesAndSubnets(ginCtx.Request.Context())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	assets, err := phase3.assetRepo.ListAllForExport(ginCtx.Request.Context(), model.AssetFilter{
		Site:        currentUser.ScopedSite(),
		ShowRetired: false,
	})
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}

	diffs := service.SimulateClassificationDryRun(assets, rules, subnets)
	ginCtx.JSON(http.StatusOK, gin.H{
		"evaluatedCount": len(assets),
		"changedCount":   len(diffs),
		"diffs":          diffs,
	})
}

func (phase3 *Phase3Handler) ApplyClassificationBatch(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var payload struct {
		Diffs []model.ClassificationDryRunDiff `json:"diffs" binding:"required,min=1"`
	}
	if err := ginCtx.ShouldBindJSON(&payload); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "没有待生效的分类差异项"})
		return
	}
	applied, err := phase3.classificationRepo.ApplyClassificationDiffs(
		ginCtx.Request.Context(),
		payload.Diffs,
		currentUser.ScopedSite(),
		currentUser.DisplayOperator(),
	)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{
		"applied": applied,
		"message": fmt.Sprintf("批量分类生效完成：已更新 %d 台资产", applied),
	})
}
