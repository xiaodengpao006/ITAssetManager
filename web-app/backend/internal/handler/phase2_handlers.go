// 本文件实现 Phase 2 九大业务模块的 HTTP 处理器（盘点、退库、耗材、工单、知识、监控、透视、趋势、状态治理）。
package handler

import (
	"crypto/tls"
	"fmt"
	"net/http"
	"net/url"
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

// Phase2Handler 聚合 Phase 2 全部业务仓储，保持与 Phase 1 处理器职责分离。
type Phase2Handler struct {
	inventoryRepo   *repository.InventoryRepository
	offboardingRepo *repository.OffboardingRepository
	consumableRepo  *repository.ConsumableRepository
	workOrderRepo   *repository.WorkOrderRepository
	knowledgeRepo   *repository.KnowledgeRepository
	opsMonitorRepo  *repository.OpsMonitorRepository
	analyticsRepo   *repository.AnalyticsRepository
	statusGovRepo   *repository.StatusGovernanceRepository
}

func NewPhase2Handler(
	inventoryRepo *repository.InventoryRepository,
	offboardingRepo *repository.OffboardingRepository,
	consumableRepo *repository.ConsumableRepository,
	workOrderRepo *repository.WorkOrderRepository,
	knowledgeRepo *repository.KnowledgeRepository,
	opsMonitorRepo *repository.OpsMonitorRepository,
	analyticsRepo *repository.AnalyticsRepository,
	statusGovRepo *repository.StatusGovernanceRepository,
) *Phase2Handler {
	return &Phase2Handler{
		inventoryRepo:   inventoryRepo,
		offboardingRepo: offboardingRepo,
		consumableRepo:  consumableRepo,
		workOrderRepo:   workOrderRepo,
		knowledgeRepo:   knowledgeRepo,
		opsMonitorRepo:  opsMonitorRepo,
		analyticsRepo:   analyticsRepo,
		statusGovRepo:   statusGovRepo,
	}
}

// ==================== 1. 实物盘点 ====================

func (phase2 *Phase2Handler) ListInventoryTasks(ginCtx *gin.Context) {
	tasks, err := phase2.inventoryRepo.ListTasks(ginCtx.Request.Context())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"items": tasks})
}

func (phase2 *Phase2Handler) CreateInventoryTask(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var payload struct {
		TaskName string `json:"taskName" binding:"required"`
	}
	if err := ginCtx.ShouldBindJSON(&payload); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请输入盘点任务名称"})
		return
	}
	newTaskID, err := phase2.inventoryRepo.CreateTask(
		ginCtx.Request.Context(),
		payload.TaskName,
		currentUser.ScopedSite(),
		currentUser.DisplayOperator(),
	)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusCreated, gin.H{"taskId": newTaskID, "message": "盘点任务已创建并生成资产快照"})
}

func (phase2 *Phase2Handler) ListInventoryDetails(ginCtx *gin.Context) {
	taskID, _ := strconv.Atoi(ginCtx.Param("taskId"))
	if taskID <= 0 {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "任务编号无效"})
		return
	}
	details, err := phase2.inventoryRepo.ListDetails(
		ginCtx.Request.Context(),
		taskID,
		ginCtx.Query("status"),
		ginCtx.Query("search"),
	)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"items": details})
}

func (phase2 *Phase2Handler) ScanInventoryAsset(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var scanReq model.InventoryScanRequest
	if err := ginCtx.ShouldBindJSON(&scanReq); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请选择任务并输入资产编号"})
		return
	}
	isProfit, resultMsg, err := phase2.inventoryRepo.RecordScan(ginCtx.Request.Context(), &scanReq, currentUser.DisplayOperator())
	if err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"isProfit": isProfit, "message": resultMsg})
}

func (phase2 *Phase2Handler) UpdateInventoryDetailStatus(ginCtx *gin.Context) {
	taskID, _ := strconv.Atoi(ginCtx.Param("taskId"))
	var payload struct {
		SwNo       string `json:"swNo" binding:"required"`
		ScanStatus string `json:"scanStatus" binding:"required"`
	}
	if err := ginCtx.ShouldBindJSON(&payload); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "参数不完整"})
		return
	}
	if err := phase2.inventoryRepo.UpdateDetailStatus(ginCtx.Request.Context(), taskID, payload.SwNo, payload.ScanStatus); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "盘点状态已更新"})
}

func (phase2 *Phase2Handler) CompleteInventoryTask(ginCtx *gin.Context) {
	taskID, _ := strconv.Atoi(ginCtx.Param("taskId"))
	if err := phase2.inventoryRepo.CompleteTask(ginCtx.Request.Context(), taskID); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "盘点任务已结案"})
}

func (phase2 *Phase2Handler) DeleteInventoryTask(ginCtx *gin.Context) {
	taskID, _ := strconv.Atoi(ginCtx.Param("taskId"))
	if err := phase2.inventoryRepo.DeleteTask(ginCtx.Request.Context(), taskID); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "盘点任务已删除"})
}

// ==================== 2. 员工离职退库 ====================

func (phase2 *Phase2Handler) SearchOffboardingAssets(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	employeeName := ginCtx.Query("employee")
	items, err := phase2.offboardingRepo.FindAssetsByEmployee(ginCtx.Request.Context(), employeeName, currentUser.ScopedSite())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"items": items})
}

func (phase2 *Phase2Handler) ExecuteOffboardingReturn(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var req model.OffboardingReturnRequest
	if err := ginCtx.ShouldBindJSON(&req); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请填写离职员工姓名并勾选待退库设备"})
		return
	}
	returnedCount, err := phase2.offboardingRepo.ExecuteOffboardingReturn(
		ginCtx.Request.Context(),
		&req,
		currentUser.ScopedSite(),
		currentUser.DisplayOperator(),
	)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{
		"returned": returnedCount,
		"message":  fmt.Sprintf("已为员工【%s】办理 %d 台设备离职退库", req.EmployeeName, returnedCount),
	})
}

// ==================== 3. 耗材库存 ====================

func (phase2 *Phase2Handler) ListConsumables(ginCtx *gin.Context) {
	lowOnly := ginCtx.Query("lowStockOnly") == "true"
	items, err := phase2.consumableRepo.List(ginCtx.Request.Context(), ginCtx.Query("category"), ginCtx.Query("search"), lowOnly)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	logs, _ := phase2.consumableRepo.ListLogs(ginCtx.Request.Context(), 80)

	totalStock, lowStockCount := 0, 0
	totalValue := 0.0
	for _, item := range items {
		totalStock += item.CurrentStock
		if item.CurrentStock <= item.SafeStock {
			lowStockCount++
		}
		if item.UnitPrice != nil {
			totalValue += float64(item.CurrentStock) * (*item.UnitPrice)
		}
	}

	ginCtx.JSON(http.StatusOK, gin.H{
		"items": items,
		"logs":  logs,
		"kpi": gin.H{
			"skuCount":      len(items),
			"totalStock":    totalStock,
			"lowStockCount": lowStockCount,
			"totalValue":    totalValue,
		},
	})
}

func (phase2 *Phase2Handler) CreateConsumable(ginCtx *gin.Context) {
	var item model.ConsumableItem
	if err := ginCtx.ShouldBindJSON(&item); err != nil || strings.TrimSpace(item.Name) == "" {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请填写耗材名称"})
		return
	}
	if err := phase2.consumableRepo.Create(ginCtx.Request.Context(), &item); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusCreated, gin.H{"message": "耗材品类已新增"})
}

func (phase2 *Phase2Handler) AdjustConsumableStock(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	consumableID, _ := strconv.Atoi(ginCtx.Param("id"))
	var req model.ConsumableStockAdjustRequest
	if err := ginCtx.ShouldBindJSON(&req); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请选择操作类型并填写大于 0 的数量"})
		return
	}
	newBalance, err := phase2.consumableRepo.AdjustStock(ginCtx.Request.Context(), consumableID, &req, currentUser.DisplayOperator())
	if err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{
		"balanceAfter": newBalance,
		"message":      fmt.Sprintf("%s 成功，当前结余库存：%d", req.ActionType, newBalance),
	})
}

// ==================== 4. ITSM 工单 ====================

func (phase2 *Phase2Handler) ListWorkOrders(ginCtx *gin.Context) {
	tickets, err := phase2.workOrderRepo.List(
		ginCtx.Request.Context(),
		ginCtx.Query("status"),
		ginCtx.Query("category"),
		ginCtx.Query("search"),
	)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	openCount, resolvedCount := 0, 0
	for _, ticket := range tickets {
		if ticket.IsResolved {
			resolvedCount++
		} else {
			openCount++
		}
	}
	ginCtx.JSON(http.StatusOK, gin.H{
		"items": tickets,
		"kpi": gin.H{
			"total":    len(tickets),
			"open":     openCount,
			"resolved": resolvedCount,
		},
	})
}

func (phase2 *Phase2Handler) CreateWorkOrder(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var req model.WorkOrderCreateRequest
	if err := ginCtx.ShouldBindJSON(&req); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请完整填写报修人、问题分类与故障现象"})
		return
	}
	if err := phase2.workOrderRepo.Create(ginCtx.Request.Context(), &req, currentUser.DisplayOperator()); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusCreated, gin.H{"message": "报修工单已登记"})
}

func (phase2 *Phase2Handler) ResolveWorkOrder(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	ticketID, _ := strconv.Atoi(ginCtx.Param("ticketId"))
	var req model.WorkOrderResolveRequest
	if err := ginCtx.ShouldBindJSON(&req); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请填写最终排障方案"})
		return
	}
	if err := phase2.workOrderRepo.Resolve(ginCtx.Request.Context(), ticketID, &req, currentUser.DisplayOperator()); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "工单已办结归档"})
}

// ==================== 5. 运维知识库 ====================

func (phase2 *Phase2Handler) ListKnowledgeArticles(ginCtx *gin.Context) {
	items, err := phase2.knowledgeRepo.List(ginCtx.Request.Context(), ginCtx.Query("category"), ginCtx.Query("search"))
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"items": items})
}

func (phase2 *Phase2Handler) ViewKnowledgeArticle(ginCtx *gin.Context) {
	articleID, _ := strconv.Atoi(ginCtx.Param("id"))
	if articleID > 0 {
		phase2.knowledgeRepo.IncrementViewCount(ginCtx.Request.Context(), articleID)
	}
	ginCtx.JSON(http.StatusOK, gin.H{"ok": true})
}

func (phase2 *Phase2Handler) SaveKnowledgeArticle(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var article model.KnowledgeArticle
	if err := ginCtx.ShouldBindJSON(&article); err != nil || strings.TrimSpace(article.Title) == "" {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请填写手册标题"})
		return
	}
	if err := phase2.knowledgeRepo.Save(ginCtx.Request.Context(), &article, currentUser.DisplayOperator()); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "知识手册已保存"})
}

func (phase2 *Phase2Handler) DeleteKnowledgeArticle(ginCtx *gin.Context) {
	articleID, _ := strconv.Atoi(ginCtx.Param("id"))
	if err := phase2.knowledgeRepo.Delete(ginCtx.Request.Context(), articleID); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "知识手册已删除"})
}

// ==================== 6. 运维监控与导航 ====================

func (phase2 *Phase2Handler) ListOpsMonitorItems(ginCtx *gin.Context) {
	items, err := phase2.opsMonitorRepo.List(ginCtx.Request.Context())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	onlineCount, offlineCount := 0, 0
	for _, item := range items {
		if item.NetStatus == "在线" {
			onlineCount++
		} else if item.NetStatus == "离线" {
			offlineCount++
		}
	}
	ginCtx.JSON(http.StatusOK, gin.H{
		"items": items,
		"kpi": gin.H{
			"total":   len(items),
			"online":  onlineCount,
			"offline": offlineCount,
		},
	})
}

func (phase2 *Phase2Handler) SaveOpsMonitorItem(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	var item model.OpsNavItem
	if err := ginCtx.ShouldBindJSON(&item); err != nil || strings.TrimSpace(item.Title) == "" {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请填写服务名称"})
		return
	}
	if err := phase2.opsMonitorRepo.Save(ginCtx.Request.Context(), &item, currentUser.DisplayOperator()); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "监控项已保存"})
}

func (phase2 *Phase2Handler) DeleteOpsMonitorItem(ginCtx *gin.Context) {
	navID, _ := strconv.Atoi(ginCtx.Param("id"))
	if err := phase2.opsMonitorRepo.Delete(ginCtx.Request.Context(), navID); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "监控项已移除"})
}

// CheckAllOpsMonitorItems 并发探测全部监控导航项（优先 HTTP 探测 URL，其次 TCP/ICMP 探测 IP）。
// 内网管理台（如 vCenter、交换机、防火墙）普遍使用自签名证书，因此拨测专用 Transport 允许跳过自签证书校验；
// 同时将 HTTP 5xx 服务端异常判定为离线，避免业务崩溃被误报在线。
func (phase2 *Phase2Handler) CheckAllOpsMonitorItems(ginCtx *gin.Context) {
	requestCtx := ginCtx.Request.Context()
	items, err := phase2.opsMonitorRepo.List(requestCtx)
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}

	probeTransport := &http.Transport{
		TLSClientConfig: &tls.Config{InsecureSkipVerify: true},
	}
	defer probeTransport.CloseIdleConnections()

	httpProbeClient := &http.Client{
		Timeout:   2500 * time.Millisecond,
		Transport: probeTransport,
	}
	concurrencySem := make(chan struct{}, 12)
	var probeWaitGroup sync.WaitGroup
	var counterMutex sync.Mutex
	onlineCount, offlineCount := 0, 0

monitorLoop:
	for _, navItem := range items {
		select {
		case <-requestCtx.Done():
			break monitorLoop
		case concurrencySem <- struct{}{}:
		}
		probeWaitGroup.Add(1)
		go func(target model.OpsNavItem) {
			defer probeWaitGroup.Done()
			defer func() { <-concurrencySem }()

			isOnline := false
			var latencyMs *int
			errorReason := ""
			httpReturnedServerError := false

			// 若配置了 http/https 地址，使用带 Context 的轻量 HTTP 探测
			lowerURL := strings.ToLower(strings.TrimSpace(target.URL))
			if strings.HasPrefix(lowerURL, "http://") || strings.HasPrefix(lowerURL, "https://") {
				startTime := time.Now()
				probeReq, buildErr := http.NewRequestWithContext(requestCtx, http.MethodGet, strings.TrimSpace(target.URL), nil)
				if buildErr != nil {
					errorReason = buildErr.Error()
				} else if resp, reqErr := httpProbeClient.Do(probeReq); reqErr == nil {
					_ = resp.Body.Close()
					ms := int(time.Since(startTime).Milliseconds())
					if ms < 1 {
						ms = 1
					}
					latencyMs = &ms
					if resp.StatusCode >= http.StatusInternalServerError {
						httpReturnedServerError = true
						errorReason = fmt.Sprintf("HTTP %d 服务端异常", resp.StatusCode)
					} else {
						isOnline = true
					}
				} else {
					errorReason = reqErr.Error()
				}
			}

			// 若 HTTP 未收到响应（非 5xx 明确故障）且存在 IP 或主机名，回退到 TCP/ICMP 探测
			if !isOnline && !httpReturnedServerError {
				probeHost := strings.TrimSpace(target.IPAddress)
				if probeHost == "" && target.URL != "" {
					if parsedURL, parseErr := url.Parse(target.URL); parseErr == nil {
						probeHost = parsedURL.Hostname()
					}
				}
				if probeHost != "" {
					probeRes := service.ProbeHost(requestCtx, probeHost)
					isOnline = probeRes.Online
					latencyMs = probeRes.LatencyMs
					if !isOnline && errorReason == "" {
						errorReason = "目标不可达"
					}
				}
			}

			_ = phase2.opsMonitorRepo.RecordProbeResult(requestCtx, target.NavID, isOnline, latencyMs, errorReason)

			counterMutex.Lock()
			if isOnline {
				onlineCount++
			} else {
				offlineCount++
			}
			counterMutex.Unlock()
		}(navItem)
	}
	probeWaitGroup.Wait()

	ginCtx.JSON(http.StatusOK, gin.H{
		"online":  onlineCount,
		"offline": offlineCount,
		"message": fmt.Sprintf("全网服务探测完成：在线 %d 项，离线 %d 项", onlineCount, offlineCount),
	})
}

// ==================== 7. 交叉透视与月度趋势 ====================

func (phase2 *Phase2Handler) QueryPivot(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	rowDim := ginCtx.DefaultQuery("rowDim", "department")
	colDim := ginCtx.DefaultQuery("colDim", "deviceType")
	metric := ginCtx.DefaultQuery("metric", "count")

	pivotResult, err := phase2.analyticsRepo.QueryPivot(ginCtx.Request.Context(), rowDim, colDim, metric, currentUser.ScopedSite())
	if err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, pivotResult)
}

func (phase2 *Phase2Handler) ListMonthlyTrends(ginCtx *gin.Context) {
	snapshots, err := phase2.analyticsRepo.ListMonthlySnapshots(ginCtx.Request.Context())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"items": snapshots})
}

func (phase2 *Phase2Handler) CaptureMonthlySnapshot(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	monthKey, err := phase2.analyticsRepo.CaptureCurrentMonthSnapshot(ginCtx.Request.Context(), currentUser.DisplayOperator())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"month": monthKey, "message": fmt.Sprintf("已归档 %s 月度资产快照", monthKey)})
}

// ==================== 8. 状态治理 (FSM) ====================

func (phase2 *Phase2Handler) GetStatusGovernanceOverview(ginCtx *gin.Context) {
	requestCtx := ginCtx.Request.Context()
	reviewStatus := ginCtx.DefaultQuery("reviewStatus", "待审核")

	policies, polErr := phase2.statusGovRepo.ListPolicies(requestCtx)
	if polErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": "查询治理策略失败: " + polErr.Error()})
		return
	}
	recommendations, recErr := phase2.statusGovRepo.ListRecommendations(requestCtx, reviewStatus)
	if recErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": "查询待审建议失败: " + recErr.Error()})
		return
	}
	auditLogs, logErr := phase2.statusGovRepo.ListAuditLogs(requestCtx)
	if logErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": "查询跃迁日志失败: " + logErr.Error()})
		return
	}
	// 独立统计全库待审核总数，避免切换「已采纳/已驳回」筛选时 KPI 被错误归零
	pendingCount, countErr := phase2.statusGovRepo.CountPendingRecommendations(requestCtx)
	if countErr != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": "统计待审核数量失败: " + countErr.Error()})
		return
	}

	ginCtx.JSON(http.StatusOK, gin.H{
		"policies":        policies,
		"recommendations": recommendations,
		"auditLogs":       auditLogs,
		"pendingCount":    pendingCount,
	})
}

func (phase2 *Phase2Handler) RunStatusGovernanceScan(ginCtx *gin.Context) {
	createdCount, err := phase2.statusGovRepo.RunEvaluationScan(ginCtx.Request.Context())
	if err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{
		"created": createdCount,
		"message": fmt.Sprintf("FSM 策略引擎巡检完成，新生成 %d 条待审核治理建议", createdCount),
	})
}

func (phase2 *Phase2Handler) ProcessStatusRecommendation(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	recID, _ := strconv.Atoi(ginCtx.Param("id"))
	var payload struct {
		Approve bool `json:"approve"`
	}
	if err := ginCtx.ShouldBindJSON(&payload); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "参数无效"})
		return
	}
	if err := phase2.statusGovRepo.ProcessRecommendation(ginCtx.Request.Context(), recID, payload.Approve, currentUser.DisplayOperator()); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": err.Error()})
		return
	}
	actionText := "驳回"
	if payload.Approve {
		actionText = "采纳并执行状态变更"
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "建议已" + actionText})
}

func (phase2 *Phase2Handler) UpdateStatusPolicy(ginCtx *gin.Context) {
	currentUser := auth.CurrentUser(ginCtx)
	policyKey := ginCtx.Param("key")
	var payload struct {
		PolicyValue string `json:"policyValue" binding:"required"`
	}
	if err := ginCtx.ShouldBindJSON(&payload); err != nil {
		ginCtx.JSON(http.StatusBadRequest, gin.H{"error": "请填写策略值"})
		return
	}
	if err := phase2.statusGovRepo.UpdatePolicy(ginCtx.Request.Context(), policyKey, payload.PolicyValue, currentUser.DisplayOperator()); err != nil {
		ginCtx.JSON(http.StatusInternalServerError, gin.H{"error": err.Error()})
		return
	}
	ginCtx.JSON(http.StatusOK, gin.H{"message": "治理策略已保存"})
}
