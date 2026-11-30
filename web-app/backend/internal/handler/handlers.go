// package handler 负责接收 HTTP 请求、校验输入参数、调用仓储/服务层并返回标准 JSON 响应。
package handler

import (
	"fmt"
	"io"
	"net/http"
	"strconv"
	"strings"
	"sync"
	"time"

	"github.com/gin-gonic/gin"

	"itassetmanager-web/internal/auth"
	"itassetmanager-web/internal/model"
	"itassetmanager-web/internal/repository"
	"itassetmanager-web/internal/service"
)

// APIHandler 聚合全部业务依赖，对应各个 REST API 处理方法。
type APIHandler struct {
	userRepo      *repository.UserRepository
	assetRepo     *repository.AssetRepository
	agentRepo     *repository.AgentRepository
	dashboardRepo *repository.DashboardRepository
	tokenManager  *auth.TokenManager
	loginLimiter  *auth.LoginRateLimiter
	agentToken    string
	webAddr       string
	agentAddr     string
}

// NewAPIHandler 构造函数（Go 惯例：用 NewXxx 代替其他语言的构造函数）。
func NewAPIHandler(
	userRepo *repository.UserRepository,
	assetRepo *repository.AssetRepository,
	agentRepo *repository.AgentRepository,
	dashboardRepo *repository.DashboardRepository,
	tokenManager *auth.TokenManager,
	agentToken string,
	webAddr string,
	agentAddr string,
) *APIHandler {
	return &APIHandler{
		userRepo:      userRepo,
		assetRepo:     assetRepo,
		agentRepo:     agentRepo,
		dashboardRepo: dashboardRepo,
		tokenManager:  tokenManager,
		loginLimiter:  auth.NewLoginRateLimiter(10, 5*time.Minute, 10*time.Minute),
		agentToken:    agentToken,
		webAddr:       webAddr,
		agentAddr:     agentAddr,
	}
}

// ==================== 健康探测与下拉字典 ====================

// Health 返回服务运行状态与当前服务器时间，供内网监控或 Agent 探活调用。
func (apiHandler *APIHandler) Health(ginCtx *gin.Context) {
	ginCtx.JSON(http.StatusOK, gin.H{
		"status":  "ok",
		"service": "ITAssetManager.Web.Go",
		"version": "3.1.0",
		"time":    time.Now().Format("2006-01-02 15:04:05"),
	})
}

// MetaOptions 返回筛选下拉框使用的厂区、部门、设备类型、状态与角色字典。
func (apiHandler *APIHandler) MetaOptions(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	options, err := apiHandler.assetRepo.GetMetaOptions(ginCtx.Request.Context(), currentUser.ScopedSite())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, options)
}

// ==================== 用户认证 ====================

// Login 校验用户名和密码（兼容历史 PBKDF2 与明文自动升级），通过后签发 JWT。
func (apiHandler *APIHandler) Login(ginCtx *gin.Context) {
	var loginPayload struct {
		Username string `json:"username" binding:"required"`
		Password string `json:"password" binding:"required"`
	}
	if bindErr := ginCtx.ShouldBindJSON(&loginPayload); bindErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请输入账号与密码"})
		return
	}

	clientIP := ginCtx.ClientIP()
	if allowed, _, lockHint := apiHandler.loginLimiter.CheckAllowed(clientIP, loginPayload.Username); !allowed {
		ginCtx.JSON(http.StatusTooManyRequests, gin.H{"error": lockHint})
		return
	}

	userRecord, findErr := apiHandler.userRepo.FindByUsername(ginCtx.Request.Context(), loginPayload.Username)
	if findErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": "查询账号失败: " + findErr.Error()})
		return
	}
	if userRecord == nil {
		apiHandler.loginLimiter.RecordFailure(clientIP, loginPayload.Username)
		ginCtx.JSON(http.StatusUnauthorized, gin.H{"error": "账号或密码错误"})
		return
	}

	isMatched, needsHashUpgrade := auth.VerifyPassword(loginPayload.Password, userRecord.Password)
	if !isMatched {
		apiHandler.loginLimiter.RecordFailure(clientIP, loginPayload.Username)
		ginCtx.JSON(http.StatusUnauthorized, gin.H{"error": "账号或密码错误"})
		return
	}
	apiHandler.loginLimiter.RecordSuccess(clientIP, loginPayload.Username)
	if needsHashUpgrade {
		if upgradedHash, hashErr := auth.HashPassword(loginPayload.Password); hashErr == nil {
			_ = apiHandler.userRepo.UpdatePassword(ginCtx.Request.Context(), userRecord.Username, upgradedHash)
		}
	}

	signedToken, expiresAt, issueErr := apiHandler.tokenManager.Issue(
		userRecord.UserID,
		userRecord.Username,
		userRecord.RealName,
		userRecord.Role,
		userRecord.AssignedSite,
	)
	if issueErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": "签发令牌失败"})
		return
	}

	userClaims := &auth.Claims{
		UserID:       userRecord.UserID,
		Username:     userRecord.Username,
		RealName:     userRecord.RealName,
		Role:         userRecord.Role,
		AssignedSite: userRecord.AssignedSite,
	}

	ginCtx.JSON(http.StatusOK, gin.H{
		"token":     signedToken,
		"expiresAt": expiresAt.Format(time.RFC3339),
		"user": gin.H{
			"userId":          userRecord.UserID,
			"username":        userRecord.Username,
			"realName":        userRecord.RealName,
			"role":            userRecord.Role,
			"assignedSite":    userRecord.AssignedSite,
			"isAdmin":         userClaims.IsAdmin(),
			"canEditAssets":   userClaims.CanEditAssets(),
			"canDeleteAssets": userClaims.CanDeleteAssets(),
			"canManageSystem": userClaims.CanManageSystem(),
		},
	})
}

// Me 返回当前 JWT 对应的登录用户身份和权限标志。
func (apiHandler *APIHandler) Me(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	ginCtx.JSON(http.StatusOK, gin.H{
		"userId":          currentUser.UserID,
		"username":        currentUser.Username,
		"realName":        currentUser.RealName,
		"role":            currentUser.Role,
		"assignedSite":    currentUser.AssignedSite,
		"isAdmin":         currentUser.IsAdmin(),
		"canEditAssets":   currentUser.CanEditAssets(),
		"canDeleteAssets": currentUser.CanDeleteAssets(),
		"canManageSystem": currentUser.CanManageSystem(),
	})
}

// ChangePassword 允许已登录用户校验原密码后更新自己的登录密码。
func (apiHandler *APIHandler) ChangePassword(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var passwordPayload struct {
		OldPassword string `json:"oldPassword" binding:"required"`
		NewPassword string `json:"newPassword" binding:"required,min=6"`
	}
	if bindErr := ginCtx.ShouldBindJSON(&passwordPayload); bindErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请填写原密码，且新密码不少于 6 位"})
		return
	}

	userRecord, findErr := apiHandler.userRepo.FindByUsername(ginCtx.Request.Context(), currentUser.Username)
	if findErr != nil || userRecord == nil {
		ginCtx.JSON(http.StatusNotFound, gin.H{"error": "账号不存在"})
		return
	}
	isMatched, _ := auth.VerifyPassword(passwordPayload.OldPassword, userRecord.Password)
	if !isMatched {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "原密码不正确"})
		return
	}

	newPasswordHash, hashErr := auth.HashPassword(passwordPayload.NewPassword)
	if hashErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": "密码加密失败"})
		return
	}
	if updateErr := apiHandler.userRepo.UpdatePassword(ginCtx.Request.Context(), currentUser.Username, newPasswordHash); updateErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": updateErr.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "密码修改成功"})
}

// ==================== 大盘 ====================

// Dashboard 返回大盘统计卡片、分类图表和最近变更流。
func (apiHandler *APIHandler) Dashboard(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	dashboardData, err := apiHandler.dashboardRepo.GetDashboard(ginCtx.Request.Context(), currentUser.ScopedSite())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, dashboardData)
}

// ==================== 终端台账 ====================

// parseAssetFilter 从 URL 查询参数提取分页和筛选条件，并强制应用 SiteAdmin 的厂区隔离范围。
func parseAssetFilter(ginCtx *gin.Context, currentUser *auth.Claims, onlyNetwork bool) model.AssetFilter {
	pageNumber, _ := strconv.Atoi(ginCtx.DefaultQuery("page", "1"))
	pageSize, _ := strconv.Atoi(ginCtx.DefaultQuery("pageSize", "50"))

	selectedSite := ginCtx.Query("site")
	if scopedSite := currentUser.ScopedSite(); scopedSite != "" {
		selectedSite = scopedSite
	}

	return model.AssetFilter{
		Site:        selectedSite,
		Department:  ginCtx.Query("department"),
		DeviceType:  ginCtx.Query("deviceType"),
		Status:      ginCtx.Query("status"),
		NetStatus:   ginCtx.Query("netStatus"),
		NetworkMode: ginCtx.Query("networkMode"),
		Search:      ginCtx.Query("search"),
		ShowRetired: ginCtx.Query("showRetired") == "true" || ginCtx.Query("showRetired") == "1",
		OnlyNetwork: onlyNetwork,
		Page:        pageNumber,
		PageSize:    pageSize,
		SortBy:      ginCtx.Query("sortBy"),
		SortDesc:    ginCtx.DefaultQuery("sortDesc", "true") == "true",
	}
}

func (apiHandler *APIHandler) ListAssets(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	assetFilter := parseAssetFilter(ginCtx, currentUser, false)
	pagedAssets, err := apiHandler.assetRepo.List(ginCtx.Request.Context(), assetFilter, false)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, pagedAssets)
}

func (apiHandler *APIHandler) AssetKpi(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	kpiSummary, err := apiHandler.assetRepo.GetKpiSummary(ginCtx.Request.Context(), currentUser.ScopedSite())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, kpiSummary)
}

func (apiHandler *APIHandler) GetAsset(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	assetSwNo := ginCtx.Param("swNo")

	assetRecord, err := apiHandler.assetRepo.GetBySwNo(ginCtx.Request.Context(), assetSwNo)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	if assetRecord == nil {
		ginCtx.JSON(http.StatusNotFound, gin.H{"error": "资产不存在"})
		return
	}
	if scopedSite := currentUser.ScopedSite(); scopedSite != "" && !strings.EqualFold(assetRecord.Site, scopedSite) {
		ginCtx.JSON(http.StatusForbidden, gin.H{"error": "无权查看其他厂区资产"})
		return
	}

	auditLogs, _ := apiHandler.assetRepo.GetLogs(ginCtx.Request.Context(), assetSwNo, 50)
	softwareItems, _ := apiHandler.assetRepo.GetAssetSoftware(ginCtx.Request.Context(), assetSwNo)
	workOrders, _ := apiHandler.assetRepo.GetAssetWorkOrders(ginCtx.Request.Context(), assetSwNo)
	ginCtx.JSON(http.StatusOK, gin.H{
		"asset":      assetRecord,
		"logs":       auditLogs,
		"software":   softwareItems,
		"workOrders": workOrders,
	})
}

func (apiHandler *APIHandler) CreateAsset(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var newAsset model.Asset
	if bindErr := ginCtx.ShouldBindJSON(&newAsset); bindErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请求格式无效: " + bindErr.Error()})
		return
	}
	if strings.TrimSpace(newAsset.SwNo) == "" {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "资产编号 (SW_No) 不能为空"})
		return
	}
	if scopedSite := currentUser.ScopedSite(); scopedSite != "" {
		newAsset.Site = scopedSite
	}
	if createErr := apiHandler.assetRepo.Create(ginCtx.Request.Context(), &newAsset, currentUser.DisplayOperator()); createErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "新增失败: " + createErr.Error()})
		return
	}
	ginCtx.JSON(http.StatusCreated, gin.H{"message": "新增成功", "swNo": newAsset.SwNo})
}

func (apiHandler *APIHandler) UpdateAsset(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	assetSwNo := ginCtx.Param("swNo")
	var updatedAsset model.Asset
	if bindErr := ginCtx.ShouldBindJSON(&updatedAsset); bindErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请求格式无效: " + bindErr.Error()})
		return
	}
	scopedSite := currentUser.ScopedSite()
	if scopedSite != "" {
		updatedAsset.Site = scopedSite
	}
	if updateErr := apiHandler.assetRepo.Update(ginCtx.Request.Context(), assetSwNo, &updatedAsset, scopedSite, currentUser.DisplayOperator()); updateErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": updateErr.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "保存成功"})
}

func (apiHandler *APIHandler) TransferAsset(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	assetSwNo := ginCtx.Param("swNo")
	var transferPayload model.TransferRequest
	if bindErr := ginCtx.ShouldBindJSON(&transferPayload); bindErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请填写接收人姓名"})
		return
	}
	if transferErr := apiHandler.assetRepo.Transfer(ginCtx.Request.Context(), assetSwNo, &transferPayload, currentUser.ScopedSite(), currentUser.DisplayOperator()); transferErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": transferErr.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "转移办理完成"})
}

func (apiHandler *APIHandler) BatchSoftDelete(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var batchPayload struct {
		SwNos []string `json:"swNos" binding:"required,min=1"`
	}
	if bindErr := ginCtx.ShouldBindJSON(&batchPayload); bindErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请至少选择一台资产"})
		return
	}
	deletedCount, deleteErr := apiHandler.assetRepo.SoftDelete(ginCtx.Request.Context(), batchPayload.SwNos, currentUser.ScopedSite(), currentUser.DisplayOperator())
	if deleteErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": deleteErr.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"deleted": deletedCount, "message": fmt.Sprintf("已将 %d 台资产移入回收站", deletedCount)})
}

func (apiHandler *APIHandler) ExportAssets(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	assetFilter := parseAssetFilter(ginCtx, currentUser, ginCtx.Query("onlyNetwork") == "true")
	exportItems, queryErr := apiHandler.assetRepo.ListAllForExport(ginCtx.Request.Context(), assetFilter)
	if queryErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": queryErr.Error()})
		return
	}
	excelBytes, exportErr := service.ExportAssetsExcel(exportItems)
	if exportErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": "生成 Excel 失败: " + exportErr.Error()})
		return
	}
	downloadFileName := fmt.Sprintf("ITAsset_Ledger_%s.xlsx", time.Now().Format("20060102_1504"))
	ginCtx.Header("Content-Disposition", fmt.Sprintf(`attachment; filename="%s"`, downloadFileName))
	ginCtx.Data(http.StatusOK, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", excelBytes)
}

// DownloadAssetImportTemplate 下载带示范行的标准 Excel 批量导入模板。
func (apiHandler *APIHandler) DownloadAssetImportTemplate(ginCtx *gin.Context) {
	templateBytes, genErr := service.GenerateAssetImportTemplate()
	if genErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": "生成导入模板失败: " + genErr.Error()})
		return
	}
	ginCtx.Header("Content-Disposition", `attachment; filename="ITAsset_Import_Template.xlsx"`)
	ginCtx.Data(http.StatusOK, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", templateBytes)
}

// ImportAssetsExcel 接收用户上传的 .xlsx 文件，支持 dryRun=true 预检预览与正式事务入库。
func (apiHandler *APIHandler) ImportAssetsExcel(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	isDryRun := ginCtx.Query("dryRun") == "true" || ginCtx.Query("dryRun") == "1"

	fileHeader, fileErr := ginCtx.FormFile("file")
	if fileErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请上传 .xlsx 格式的 Excel 文件"})
		return
	}
	if fileHeader.Size > 15<<20 {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "单个 Excel 文件不能超过 15 MB"})
		return
	}
	openedFile, openErr := fileHeader.Open()
	if openErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "读取上传文件失败"})
		return
	}
	defer func() { _ = openedFile.Close() }()

	rawFileBytes, readErr := io.ReadAll(io.LimitReader(openedFile, 15<<20))
	if readErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "读取文件内容失败"})
		return
	}

	parsedAssets, parseWarnings, parseErr := service.ParseAssetsExcelImport(rawFileBytes)
	if parseErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": parseErr.Error(), "warnings": parseWarnings})
		return
	}

	if isDryRun {
		previewLimit := len(parsedAssets)
		if previewLimit > 30 {
			previewLimit = 30
		}
		ginCtx.JSON(http.StatusOK, model.AssetImportResult{
			DryRun:      true,
			TotalRows:   len(parsedAssets),
			Warnings:    parseWarnings,
			PreviewRows: parsedAssets[:previewLimit],
			Message:     fmt.Sprintf("预检完成：共解析 %d 条有效资产（告警 %d 条），确认无误后点击开始导入", len(parsedAssets), len(parseWarnings)),
		})
		return
	}

	created, updated, skipped, dbWarnings, importErr := apiHandler.assetRepo.BatchUpsertFromImport(
		ginCtx.Request.Context(),
		parsedAssets,
		currentUser.ScopedSite(),
		currentUser.DisplayOperator(),
	)
	if importErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "批量导入失败（事务已全部回滚）: " + importErr.Error()})
		return
	}

	allWarnings := append(parseWarnings, dbWarnings...)
	ginCtx.JSON(http.StatusOK, model.AssetImportResult{
		DryRun:    false,
		TotalRows: len(parsedAssets),
		Created:   created,
		Updated:   updated,
		Skipped:   skipped,
		Warnings:  allWarnings,
		Message:   fmt.Sprintf("批量导入完成：新增 %d 台，更新 %d 台，跳过 %d 台", created, updated, skipped),
	})
}

func (apiHandler *APIHandler) ProbeSingleAsset(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	assetSwNo := ginCtx.Param("swNo")
	assetRecord, err := apiHandler.assetRepo.GetBySwNo(ginCtx.Request.Context(), assetSwNo)
	if err != nil || assetRecord == nil {
		ginCtx.JSON(http.StatusNotFound, gin.H{"error": "资产不存在"})
		return
	}
	if scopedSite := currentUser.ScopedSite(); scopedSite != "" && !strings.EqualFold(assetRecord.Site, scopedSite) {
		ginCtx.JSON(http.StatusForbidden, gin.H{"error": "无权探测其他厂区资产"})
		return
	}
	probeTarget := assetRecord.IPAddress
	if strings.TrimSpace(probeTarget) == "" {
		probeTarget = assetRecord.HostName
	}
	probeResult := service.ProbeHost(ginCtx.Request.Context(), probeTarget)
	_ = apiHandler.assetRepo.UpdateNetworkCheck(
		ginCtx.Request.Context(),
		assetSwNo,
		probeResult.NetStatus,
		probeResult.LatencyMs,
		probeResult.OpenPorts,
		currentUser.DisplayOperator(),
	)
	ginCtx.JSON(http.StatusOK, probeResult)
}

// ==================== 网络设备 ====================

func (apiHandler *APIHandler) ListNetworkDevices(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	networkFilter := parseAssetFilter(ginCtx, currentUser, true)
	pagedDevices, err := apiHandler.assetRepo.List(ginCtx.Request.Context(), networkFilter, false)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, pagedDevices)
}

func (apiHandler *APIHandler) NetworkKpi(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	networkKpi, err := apiHandler.assetRepo.GetNetworkKpiSummary(ginCtx.Request.Context(), currentUser.ScopedSite())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, networkKpi)
}

// CheckAllNetworkDevices 使用带信号量限流（最多 16 并发）的协程池批量检测网络设备连通性。
func (apiHandler *APIHandler) CheckAllNetworkDevices(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	networkFilter := parseAssetFilter(ginCtx, currentUser, true)
	deviceList, queryErr := apiHandler.assetRepo.ListAllForExport(ginCtx.Request.Context(), networkFilter)
	if queryErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": queryErr.Error()})
		return
	}

	requestCtx := ginCtx.Request.Context()
	// 容量为 16 的缓冲通道作为信号量，控制同时运行的探测协程数上限
	concurrencySemaphore := make(chan struct{}, 16)
	var checkWaitGroup sync.WaitGroup
	var counterMutex sync.Mutex
	onlineCount, offlineCount := 0, 0

probeLoop:
	for _, deviceItem := range deviceList {
		if strings.TrimSpace(deviceItem.IPAddress) == "" {
			continue
		}
		select {
		case <-requestCtx.Done():
			break probeLoop
		case concurrencySemaphore <- struct{}{}:
		}
		checkWaitGroup.Add(1)
		go func(assetSwNo, targetIP string) {
			defer checkWaitGroup.Done()
			defer func() { <-concurrencySemaphore }() // 结束时释放槽位

			probeResult := service.ProbeHost(requestCtx, targetIP)
			_ = apiHandler.assetRepo.UpdateNetworkCheck(
				requestCtx,
				assetSwNo,
				probeResult.NetStatus,
				probeResult.LatencyMs,
				probeResult.OpenPorts,
				currentUser.DisplayOperator(),
			)

			counterMutex.Lock()
			if probeResult.Online {
				onlineCount++
			} else {
				offlineCount++
			}
			counterMutex.Unlock()
		}(deviceItem.SwNo, deviceItem.IPAddress)
	}
	checkWaitGroup.Wait()

	ginCtx.JSON(http.StatusOK, gin.H{
		"checked": onlineCount + offlineCount,
		"online":  onlineCount,
		"offline": offlineCount,
		"message": fmt.Sprintf("全网探测完成：在线 %d 台，离线 %d 台", onlineCount, offlineCount),
	})
}

// ==================== 回收站 ====================

func (apiHandler *APIHandler) ListRecycleBin(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	recycleFilter := parseAssetFilter(ginCtx, currentUser, false)
	if recycleFilter.SortBy == "" {
		recycleFilter.SortBy = "deletedAt"
		recycleFilter.SortDesc = true
	}
	pagedDeleted, err := apiHandler.assetRepo.List(ginCtx.Request.Context(), recycleFilter, true)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, pagedDeleted)
}

func (apiHandler *APIHandler) RestoreRecycleBin(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var restorePayload struct {
		SwNos []string `json:"swNos" binding:"required,min=1"`
	}
	if bindErr := ginCtx.ShouldBindJSON(&restorePayload); bindErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请选择要恢复的资产"})
		return
	}
	restoredCount, err := apiHandler.assetRepo.Restore(ginCtx.Request.Context(), restorePayload.SwNos, currentUser.ScopedSite(), currentUser.DisplayOperator())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"restored": restoredCount, "message": fmt.Sprintf("已恢复 %d 台资产", restoredCount)})
}

func (apiHandler *APIHandler) PurgeRecycleBin(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var purgePayload struct {
		SwNos []string `json:"swNos" binding:"required,min=1"`
	}
	if bindErr := ginCtx.ShouldBindJSON(&purgePayload); bindErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请选择要永久清除的资产"})
		return
	}
	purgedCount, err := apiHandler.assetRepo.HardDelete(ginCtx.Request.Context(), purgePayload.SwNos, currentUser.DisplayOperator())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"purged": purgedCount, "message": fmt.Sprintf("已永久清除 %d 条记录", purgedCount)})
}

// ==================== Agent 探针上报与控制台 ====================

// ReceiveAgentReport 兼容现有 C# ITAssetAgent.exe 的 JSON POST 上报协议（限制单次载荷最大 10MB）。
func (apiHandler *APIHandler) ReceiveAgentReport(ginCtx *gin.Context) {
	rawBodyBytes, readErr := io.ReadAll(io.LimitReader(ginCtx.Request.Body, 10<<20))
	if readErr != nil || len(strings.TrimSpace(string(rawBodyBytes))) == 0 {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请求体为空"})
		return
	}
	resultMessage, handleErr := apiHandler.agentRepo.HandleIncomingReport(
		ginCtx.Request.Context(),
		string(rawBodyBytes),
		ginCtx.ClientIP(),
	)
	if handleErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": handleErr.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"result": resultMessage})
}

func (apiHandler *APIHandler) ListAgentReports(ginCtx *gin.Context) {
	onlyPending := ginCtx.Query("pendingOnly") == "true" || ginCtx.Query("pendingOnly") == "1"
	maxRows, _ := strconv.Atoi(ginCtx.DefaultQuery("limit", "200"))
	reportList, agentKpi, err := apiHandler.agentRepo.ListReports(ginCtx.Request.Context(), onlyPending, maxRows)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{
		"items":      reportList,
		"kpi":        agentKpi,
		"agentPort":  apiHandler.agentAddr,
		"tokenReady": apiHandler.agentToken != "",
	})
}

func (apiHandler *APIHandler) IngestAgentReports(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var ingestPayload struct {
		ReportIDs   []int64 `json:"reportIds" binding:"required,min=1"`
		DefaultSite string  `json:"defaultSite"`
	}
	if bindErr := ginCtx.ShouldBindJSON(&ingestPayload); bindErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请选择待入库的 Agent 上报记录"})
		return
	}
	targetSite := ingestPayload.DefaultSite
	if scopedSite := currentUser.ScopedSite(); scopedSite != "" {
		targetSite = scopedSite
	}
	ingestedCount, err := apiHandler.agentRepo.IngestReports(
		ginCtx.Request.Context(),
		ingestPayload.ReportIDs,
		targetSite,
		currentUser.DisplayOperator(),
	)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"ingested": ingestedCount, "message": fmt.Sprintf("已成功入库 %d 台终端", ingestedCount)})
}

// ==================== 系统用户管理（仅管理员） ====================

func (apiHandler *APIHandler) ListUsers(ginCtx *gin.Context) {
	userList, err := apiHandler.userRepo.List(ginCtx.Request.Context())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"items": userList})
}

// isAllowedUserRole 校验角色名称是否在系统白名单（SuperAdmin/Admin/SiteAdmin/Helpdesk/Auditor/User）内。
func isAllowedUserRole(roleName string) bool {
	trimmedRole := strings.TrimSpace(roleName)
	for _, allowedRole := range model.AllUserRoles {
		if strings.EqualFold(trimmedRole, allowedRole) {
			return true
		}
	}
	return false
}

func (apiHandler *APIHandler) CreateUser(ginCtx *gin.Context) {
	var createPayload struct {
		Username     string `json:"username" binding:"required"`
		Password     string `json:"password" binding:"required,min=6"`
		RealName     string `json:"realName" binding:"required"`
		Role         string `json:"role" binding:"required"`
		AssignedSite string `json:"assignedSite"`
	}
	if bindErr := ginCtx.ShouldBindJSON(&createPayload); bindErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请完整填写账号、不少于6位密码、姓名与角色"})
		return
	}
	if !isAllowedUserRole(createPayload.Role) {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "无效的角色类型"})
		return
	}
	passwordHash, hashErr := auth.HashPassword(createPayload.Password)
	if hashErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": "密码加密失败"})
		return
	}
	if createErr := apiHandler.userRepo.Create(
		ginCtx.Request.Context(),
		createPayload.Username,
		passwordHash,
		createPayload.RealName,
		createPayload.Role,
		createPayload.AssignedSite,
	); createErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "创建用户失败（账号可能已存在）: " + createErr.Error()})
		return
	}
	ginCtx.JSON(http.StatusCreated, gin.H{"message": "用户创建成功"})
}

func (apiHandler *APIHandler) UpdateUser(ginCtx *gin.Context) {
	targetUsername := ginCtx.Param("username")
	var updatePayload struct {
		RealName     string `json:"realName" binding:"required"`
		Role         string `json:"role" binding:"required"`
		AssignedSite string `json:"assignedSite"`
	}
	if bindErr := ginCtx.ShouldBindJSON(&updatePayload); bindErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "参数不完整"})
		return
	}
	if !isAllowedUserRole(updatePayload.Role) {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "无效的角色类型"})
		return
	}
	if updateErr := apiHandler.userRepo.UpdateRoleAndSite(
		ginCtx.Request.Context(),
		targetUsername,
		updatePayload.RealName,
		updatePayload.Role,
		updatePayload.AssignedSite,
	); updateErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": updateErr.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "用户信息已更新"})
}

func (apiHandler *APIHandler) ResetUserPassword(ginCtx *gin.Context) {
	targetUsername := ginCtx.Param("username")
	temporaryPassword := auth.GenerateTemporaryPassword()
	passwordHash, hashErr := auth.HashPassword(temporaryPassword)
	if hashErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": "密码生成失败"})
		return
	}
	if updateErr := apiHandler.userRepo.UpdatePassword(ginCtx.Request.Context(), targetUsername, passwordHash); updateErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": updateErr.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"temporaryPassword": temporaryPassword, "message": "密码已重置"})
}

func (apiHandler *APIHandler) DeleteUser(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	targetUsername := ginCtx.Param("username")
	if strings.EqualFold(currentUser.Username, targetUsername) {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "禁止删除当前登录账号"})
		return
	}
	if deleteErr := apiHandler.userRepo.Delete(ginCtx.Request.Context(), targetUsername); deleteErr != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": deleteErr.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "用户已删除"})
}
