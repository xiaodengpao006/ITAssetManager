// package router 负责注册所有 REST API 路由、鉴权中间件与前端静态资源托管。
package router

import (
	"net/http"
	"path/filepath"
	"strings"

	"github.com/gin-gonic/gin"

	"itassetmanager-web/internal/auth"
	"itassetmanager-web/internal/config"
	"itassetmanager-web/internal/handler"
	"itassetmanager-web/internal/web"
)

// buildCORSMiddleware 返回跨域处理中间件（开发阶段放行 Vite 5173 端口；生产同源部署时自动静默）。
func buildCORSMiddleware(allowedOrigins []string) gin.HandlerFunc {
	allowedOriginSet := make(map[string]bool, len(allowedOrigins))
	for _, origin := range allowedOrigins {
		allowedOriginSet[strings.TrimRight(strings.TrimSpace(origin), "/")] = true
	}

	return func(ginCtx *gin.Context) {
		requestOrigin := strings.TrimRight(ginCtx.GetHeader("Origin"), "/")
		if requestOrigin != "" && (allowedOriginSet["*"] || allowedOriginSet[requestOrigin]) {
			ginCtx.Header("Access-Control-Allow-Origin", requestOrigin)
			ginCtx.Header("Access-Control-Allow-Credentials", "true")
			ginCtx.Header("Access-Control-Allow-Headers", "Authorization, Content-Type, X-Agent-Token")
			ginCtx.Header("Access-Control-Allow-Methods", "GET, POST, PUT, PATCH, DELETE, OPTIONS")
		}
		if ginCtx.Request.Method == http.MethodOptions {
			ginCtx.AbortWithStatus(http.StatusNoContent)
			return
		}
		ginCtx.Next()
	}
}

// NewWebRouter 创建主 Web 路由引擎（包含全部 Phase 1 + Phase 2 + Phase 3 业务 API 与内嵌 Vue 3 SPA 页面）。
func NewWebRouter(
	appConfig *config.Config,
	apiHandler *handler.APIHandler,
	phase2Handler *handler.Phase2Handler,
	phase3Handler *handler.Phase3Handler,
	tokenManager *auth.TokenManager,
) *gin.Engine {
	webEngine := gin.New()
	webEngine.Use(gin.Logger(), gin.Recovery(), buildCORSMiddleware(appConfig.Server.CORSAllowOrigins))

	apiGroup := webEngine.Group("/api")
	{
		// 公开接口：健康检查与用户登录
		apiGroup.GET("/health", apiHandler.Health)
		apiGroup.POST("/auth/login", apiHandler.Login)

		// 机器接口：供 GPO ITAssetAgent.exe 上报硬件和实机遥测（使用独立 X-Agent-Token 鉴权）
		apiGroup.POST("/agent/report", auth.RequireAgentToken(appConfig.Security.AgentToken), apiHandler.ReceiveAgentReport)

		// 登录后可访问接口（JWT 鉴权）
		authenticatedGroup := apiGroup.Group("")
		authenticatedGroup.Use(auth.RequireAuth(tokenManager))
		{
			authenticatedGroup.GET("/auth/me", apiHandler.Me)
			authenticatedGroup.POST("/auth/change-password", apiHandler.ChangePassword)
			authenticatedGroup.GET("/meta/options", apiHandler.MetaOptions)
			authenticatedGroup.GET("/dashboard", apiHandler.Dashboard)

			// 终端主台账查询、模板下载、导出与单机网络探测
			authenticatedGroup.GET("/assets", apiHandler.ListAssets)
			authenticatedGroup.GET("/assets/kpi", apiHandler.AssetKpi)
			authenticatedGroup.GET("/assets/export", apiHandler.ExportAssets)
			authenticatedGroup.GET("/assets/import/template", apiHandler.DownloadAssetImportTemplate)
			authenticatedGroup.GET("/assets/:swNo", apiHandler.GetAsset)
			authenticatedGroup.POST("/assets/:swNo/probe", apiHandler.ProbeSingleAsset)

			// 网络设备只读查询
			authenticatedGroup.GET("/network-devices", apiHandler.ListNetworkDevices)
			authenticatedGroup.GET("/network-devices/kpi", apiHandler.NetworkKpi)

			// 回收站与 Agent 上报只读列表
			authenticatedGroup.GET("/recycle-bin", apiHandler.ListRecycleBin)
			authenticatedGroup.GET("/agent/reports", apiHandler.ListAgentReports)

			// Phase 2 只读接口（盘点、退库检索、耗材、工单、知识、监控、透视、趋势、状态治理）
			authenticatedGroup.GET("/inventory/tasks", phase2Handler.ListInventoryTasks)
			authenticatedGroup.GET("/inventory/tasks/:taskId/details", phase2Handler.ListInventoryDetails)
			authenticatedGroup.GET("/offboarding/assets", phase2Handler.SearchOffboardingAssets)
			authenticatedGroup.GET("/consumables", phase2Handler.ListConsumables)
			authenticatedGroup.GET("/work-orders", phase2Handler.ListWorkOrders)
			authenticatedGroup.GET("/knowledge", phase2Handler.ListKnowledgeArticles)
			authenticatedGroup.POST("/knowledge/:id/view", phase2Handler.ViewKnowledgeArticle)
			authenticatedGroup.GET("/monitor/items", phase2Handler.ListOpsMonitorItems)
			authenticatedGroup.GET("/analytics/pivot", phase2Handler.QueryPivot)
			authenticatedGroup.GET("/analytics/trends", phase2Handler.ListMonthlyTrends)
			authenticatedGroup.GET("/status-governance", phase2Handler.GetStatusGovernanceOverview)

			// Phase 3 只读与评估接口（授权、取证、预警、迁移、盘活、分类）
			authenticatedGroup.GET("/software/overview", phase3Handler.GetSoftwareAuditOverview)
			authenticatedGroup.GET("/usb/overview", phase3Handler.GetUsbAuditOverview)
			authenticatedGroup.GET("/anomalies", phase3Handler.ListAnomalies)
			authenticatedGroup.GET("/os-migration", phase3Handler.GetOsMigrationReport)
			authenticatedGroup.GET("/reutilization/pool", phase3Handler.GetReutilizationPool)
			authenticatedGroup.POST("/reutilization/match", phase3Handler.MatchReutilizationDemand)
			authenticatedGroup.GET("/classification/overview", phase3Handler.GetClassificationOverview)

			// 资产写操作接口（要求 Admin / SiteAdmin / Helpdesk 角色）
			editableGroup := authenticatedGroup.Group("")
			editableGroup.Use(auth.RequireCanEdit())
			{
				editableGroup.POST("/assets", apiHandler.CreateAsset)
				editableGroup.POST("/assets/import", apiHandler.ImportAssetsExcel)
				editableGroup.PUT("/assets/:swNo", apiHandler.UpdateAsset)
				editableGroup.POST("/assets/:swNo/transfer", apiHandler.TransferAsset)
				editableGroup.POST("/assets/batch-delete", apiHandler.BatchSoftDelete)
				editableGroup.POST("/network-devices/check-all", apiHandler.CheckAllNetworkDevices)
				editableGroup.POST("/recycle-bin/restore", apiHandler.RestoreRecycleBin)
				editableGroup.POST("/agent/ingest", apiHandler.IngestAgentReports)

				// Phase 2 业务写操作接口
				editableGroup.POST("/inventory/tasks", phase2Handler.CreateInventoryTask)
				editableGroup.POST("/inventory/scan", phase2Handler.ScanInventoryAsset)
				editableGroup.PUT("/inventory/tasks/:taskId/detail-status", phase2Handler.UpdateInventoryDetailStatus)
				editableGroup.POST("/inventory/tasks/:taskId/complete", phase2Handler.CompleteInventoryTask)

				editableGroup.POST("/offboarding/return", phase2Handler.ExecuteOffboardingReturn)

				editableGroup.POST("/consumables", phase2Handler.CreateConsumable)
				editableGroup.POST("/consumables/:id/adjust", phase2Handler.AdjustConsumableStock)

				editableGroup.POST("/work-orders", phase2Handler.CreateWorkOrder)
				editableGroup.POST("/work-orders/:ticketId/resolve", phase2Handler.ResolveWorkOrder)

				editableGroup.POST("/knowledge", phase2Handler.SaveKnowledgeArticle)
				editableGroup.DELETE("/knowledge/:id", phase2Handler.DeleteKnowledgeArticle)

				editableGroup.POST("/monitor/items", phase2Handler.SaveOpsMonitorItem)
				editableGroup.DELETE("/monitor/items/:id", phase2Handler.DeleteOpsMonitorItem)
				editableGroup.POST("/monitor/check-all", phase2Handler.CheckAllOpsMonitorItems)

				editableGroup.POST("/analytics/trends/capture", phase2Handler.CaptureMonthlySnapshot)

				editableGroup.POST("/status-governance/scan", phase2Handler.RunStatusGovernanceScan)
				editableGroup.POST("/status-governance/recommendations/:id/process", phase2Handler.ProcessStatusRecommendation)

				// Phase 3 写操作接口（网段扫描入库、软件策略、USB白名单、分类仿真与生效）
				editableGroup.POST("/discovery/scan", phase3Handler.RunSubnetScan)
				editableGroup.POST("/discovery/ingest", phase3Handler.IngestDiscoveredHosts)
				editableGroup.POST("/software/policies", phase3Handler.CreateSoftwarePolicy)
				editableGroup.DELETE("/software/policies/:id", phase3Handler.DeleteSoftwarePolicy)
				editableGroup.POST("/usb/whitelist", phase3Handler.AddUsbWhitelist)
				editableGroup.DELETE("/usb/whitelist/:id", phase3Handler.DeleteUsbWhitelist)
				editableGroup.POST("/classification/rules", phase3Handler.CreateClassificationRule)
				editableGroup.DELETE("/classification/rules/:id", phase3Handler.DeleteClassificationRule)
				editableGroup.POST("/classification/subnets", phase3Handler.CreateSubnetZone)
				editableGroup.DELETE("/classification/subnets/:id", phase3Handler.DeleteSubnetZone)
				editableGroup.POST("/classification/dry-run", phase3Handler.DryRunClassification)
				editableGroup.POST("/classification/apply", phase3Handler.ApplyClassificationBatch)
			}

			// 系统管理员专属接口（要求 SuperAdmin / Admin / System 角色）
			adminGroup := authenticatedGroup.Group("")
			adminGroup.Use(auth.RequireAdmin())
			{
				adminGroup.POST("/recycle-bin/purge", apiHandler.PurgeRecycleBin)
				adminGroup.DELETE("/inventory/tasks/:taskId", phase2Handler.DeleteInventoryTask)
				adminGroup.PUT("/status-governance/policies/:key", phase2Handler.UpdateStatusPolicy)
				adminGroup.GET("/users", apiHandler.ListUsers)
				adminGroup.POST("/users", apiHandler.CreateUser)
				adminGroup.PUT("/users/:username", apiHandler.UpdateUser)
				adminGroup.POST("/users/:username/reset-password", apiHandler.ResetUserPassword)
				adminGroup.DELETE("/users/:username", apiHandler.DeleteUser)
			}
		}
	}

	// 挂载 Vue 3 单页应用（优先读取外置 web/ 目录，不存在则读取 exe 内嵌 dist/）
	externalWebPath := appConfig.Server.ExternalWebDir
	if externalWebPath != "" && !filepath.IsAbs(externalWebPath) {
		externalWebPath = filepath.Join(appConfig.BaseDir, externalWebPath)
	}
	web.RegisterSPA(webEngine, externalWebPath)
	return webEngine
}

// NewAgentCompatRouter 创建独立的 Agent 兼容端口路由（默认 :5188），仅暴露健康检查与上报接口。
func NewAgentCompatRouter(appConfig *config.Config, apiHandler *handler.APIHandler) *gin.Engine {
	compatEngine := gin.New()
	compatEngine.Use(gin.Logger(), gin.Recovery())
	compatEngine.GET("/api/health", apiHandler.Health)
	compatEngine.POST("/api/agent/report", auth.RequireAgentToken(appConfig.Security.AgentToken), apiHandler.ReceiveAgentReport)
	return compatEngine
}
