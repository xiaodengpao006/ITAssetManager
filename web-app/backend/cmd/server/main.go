// package main 表示这是一个可编译为独立可执行程序（.exe）的入口包。
package main

import (
	"context"
	"errors"
	"flag"
	"fmt"
	"log"
	"net/http"
	"os"
	"os/signal"
	"path/filepath"
	"strings"
	"syscall"
	"time"

	"github.com/gin-gonic/gin"

	"itassetmanager-web/internal/auth"
	"itassetmanager-web/internal/config"
	"itassetmanager-web/internal/db"
	"itassetmanager-web/internal/handler"
	"itassetmanager-web/internal/logging"
	"itassetmanager-web/internal/repository"
	"itassetmanager-web/internal/router"
	"itassetmanager-web/internal/service"
)

// main 是整个 Go Web 服务的主入口函数。
// 支持 3 种运行模式：
// 1. 命令行服务管理：ITAssetWeb.exe install | uninstall | start | stop
// 2. Windows 系统服务后台运行（由 Windows SCM 自动拉起）
// 3. 控制台交互运行（开发调试阶段使用，按 Ctrl+C 优雅停机）
func main() {
	// 解析命令行参数，例如：ITAssetWeb.exe -config D:\AssetOS\config.yaml
	configFilePath := flag.String("config", "", "配置文件路径（默认读取当前目录或程序目录的 config.yaml）")
	flag.Parse()

	// 加载配置（优先级：环境变量 > config.yaml > 默认值；连接串为空时回退读取 DbConnStr.local.txt）
	appConfig, loadErr := config.Load(*configFilePath)
	if loadErr != nil {
		log.Fatalf("加载配置失败: %v", loadErr)
	}

	// 检查是否传入了 Windows 服务控制子命令（install / uninstall / start / stop）
	if flag.NArg() > 0 {
		subCommand := strings.ToLower(flag.Arg(0))
		isHandled, controlErr := handleServiceControlCommand(subCommand, appConfig, *configFilePath)
		if isHandled {
			if controlErr != nil {
				log.Fatalf("执行 Windows 服务命令失败: %v", controlErr)
			}
			return
		}
	}

	// 检测当前进程是否由 Windows 服务管理器启动
	if isWindowsService() {
		serviceErr := runAsWindowsService(appConfig.Service.Name, func(serviceCtx context.Context) error {
			return startHTTPServers(serviceCtx, appConfig)
		})
		if serviceErr != nil {
			log.Fatalf("Windows 服务运行失败: %v", serviceErr)
		}
		return
	}

	// 控制台模式：监听 Ctrl+C（SIGINT）和终止信号（SIGTERM），触发优雅停机
	shutdownCtx, stopSignalWatch := signal.NotifyContext(context.Background(), os.Interrupt, syscall.SIGTERM)
	defer stopSignalWatch()

	if startErr := startHTTPServers(shutdownCtx, appConfig); startErr != nil {
		log.Fatalf("服务启动失败: %v", startErr)
	}
}

// startHTTPServers 负责初始化持久化日志、装配依赖、启动后台定时巡检与双端口 HTTP 服务。
// 参数 shutdownCtx 在收到系统停机信号时取消，触发后台任务与所有 HTTP 服务平滑关闭。
func startHTTPServers(shutdownCtx context.Context, appConfig *config.Config) error {
	// 0. 初始化按天滚动的持久化文件日志（确保 Windows 服务后台运行时有完整故障与访问日志）
	logDir := strings.TrimSpace(appConfig.Logging.Dir)
	if logDir == "" {
		logDir = "logs"
	}
	if !filepath.IsAbs(logDir) {
		logDir = filepath.Join(appConfig.BaseDir, logDir)
	}
	logOutput, closeLogFile, logErr := logging.SetupGlobalLogging(logDir, appConfig.Logging.RetainDays, !isWindowsService())
	if logErr != nil {
		log.Printf("警告：初始化持久化文件日志失败，回退至标准输出: %v", logErr)
	} else {
		defer closeLogFile()
		gin.DefaultWriter = logOutput
		gin.DefaultErrorWriter = logOutput
	}

	// 使用 Gin 生产模式，减少无用的调试路由日志输出
	gin.SetMode(gin.ReleaseMode)

	// 安全提示：若仍使用示例默认 JWT 密钥，在启动日志中发出高危提醒
	if appConfig.Security.JWTSecret == config.DefaultJWTSecret {
		log.Println("【安全警告】当前仍在使用默认示例 jwt_secret，生产环境请立即在 config.yaml 或环境变量 ITASSET_JWT_SECRET 中替换为高强度随机密钥！")
	}

	// 1. 打开 SQL Server 数据库连接池（defer 确保函数退出时关闭连接池释放资源）
	sqlDatabase, dbErr := db.Open(
		appConfig.Database.DSN,
		appConfig.Database.MaxOpenConns,
		appConfig.Database.MaxIdleConns,
	)
	if dbErr != nil {
		return dbErr
	}
	defer func() { _ = sqlDatabase.Close() }()

	// 2. 初始化各业务仓储层（Repository 专门负责执行 SQL 语句）并在启动时幂等对齐全部扩展列与业务表
	userRepository := repository.NewUserRepository(sqlDatabase)
	assetRepository := repository.NewAssetRepository(sqlDatabase)
	agentRepository := repository.NewAgentRepository(sqlDatabase, assetRepository)
	dashboardRepository := repository.NewDashboardRepository(sqlDatabase, assetRepository)

	// Phase 2 业务仓储实例
	inventoryRepository := repository.NewInventoryRepository(sqlDatabase, assetRepository)
	offboardingRepository := repository.NewOffboardingRepository(sqlDatabase)
	consumableRepository := repository.NewConsumableRepository(sqlDatabase)
	workOrderRepository := repository.NewWorkOrderRepository(sqlDatabase)
	knowledgeRepository := repository.NewKnowledgeRepository(sqlDatabase)
	opsMonitorRepository := repository.NewOpsMonitorRepository(sqlDatabase)
	analyticsRepository := repository.NewAnalyticsRepository(sqlDatabase)
	statusGovernanceRepository := repository.NewStatusGovernanceRepository(sqlDatabase)

	// Phase 3 业务仓储实例
	softwareAuditRepository := repository.NewSoftwareAuditRepository(sqlDatabase)
	usbAuditRepository := repository.NewUsbAuditRepository(sqlDatabase)
	classificationRepository := repository.NewClassificationRepository(sqlDatabase)

	// 启动阶段一次性幂等补齐新库/历史库缺失的列与表（若数据库账号无 DDL 权限仅记告警，不影响对已有表的正常读写）
	schemaChecks := []struct {
		moduleName string
		ensureFunc func(context.Context) error
	}{
		{"Assets_Master 扩展列", assetRepository.EnsureExtendedColumns},
		{"盘点任务表", inventoryRepository.EnsureSchema},
		{"耗材库存表", consumableRepository.EnsureSchema},
		{"报修工单表", workOrderRepository.EnsureSchema},
		{"运维知识库表", knowledgeRepository.EnsureSchema},
		{"运维监控导航表", opsMonitorRepository.EnsureSchema},
		{"月度趋势快照表", analyticsRepository.EnsureSchema},
		{"状态治理 FSM 表", statusGovernanceRepository.EnsureSchema},
		{"软件授权合规表", softwareAuditRepository.EnsureSchema},
		{"USB 防泄密取证表", usbAuditRepository.EnsureSchema},
		{"CMDB 分类与网段表", classificationRepository.EnsureSchema},
	}
	for _, checkItem := range schemaChecks {
		if schemaErr := checkItem.ensureFunc(shutdownCtx); schemaErr != nil {
			log.Printf("警告：校验 %s 失败（服务继续启动）: %v", checkItem.moduleName, schemaErr)
		}
	}

	// 3. 初始化 JWT 令牌管理器与 HTTP 业务处理器（Handler）
	tokenManager := auth.NewTokenManager(appConfig.Security.JWTSecret, appConfig.Security.JWTExpireHours)
	apiHandler := handler.NewAPIHandler(
		userRepository,
		assetRepository,
		agentRepository,
		dashboardRepository,
		tokenManager,
		appConfig.Security.AgentToken,
		appConfig.Server.WebAddr,
		appConfig.Server.AgentAddr,
	)
	phase2Handler := handler.NewPhase2Handler(
		inventoryRepository,
		offboardingRepository,
		consumableRepository,
		workOrderRepository,
		knowledgeRepository,
		opsMonitorRepository,
		analyticsRepository,
		statusGovernanceRepository,
	)
	phase3Handler := handler.NewPhase3Handler(
		assetRepository,
		softwareAuditRepository,
		usbAuditRepository,
		classificationRepository,
	)

	// 4. 启动 Go 后台无人值守定时巡检协程（服务心跳拨测 / FSM 失联扫描 / 月度快照自动归档）
	service.StartBackgroundScheduler(
		shutdownCtx,
		appConfig.Scheduler,
		opsMonitorRepository,
		statusGovernanceRepository,
		analyticsRepository,
	)

	// 5. 构建主 Web 服务（托管 Vue 3 前端静态页面 + REST API），配置生产级连接超时与头部大小上限
	webRouter := router.NewWebRouter(appConfig, apiHandler, phase2Handler, phase3Handler, tokenManager)
	webHTTPServer := &http.Server{
		Addr:              appConfig.Server.WebAddr,
		Handler:           webRouter,
		ReadHeaderTimeout: 15 * time.Second,
		ReadTimeout:       60 * time.Second,
		WriteTimeout:      150 * time.Second,
		IdleTimeout:       90 * time.Second,
		MaxHeaderBytes:    1 << 20, // 1 MB
	}

	// 使用带缓冲的 channel 接收两个并发协程（goroutine）的监听错误
	listenErrorChan := make(chan error, 2)

	// 启动主 Web 服务监听协程
	go func() {
		if appConfig.Server.TLSEnabled && appConfig.Server.TLSCertFile != "" && appConfig.Server.TLSKeyFile != "" {
			log.Printf("AssetOS Web 门户 (HTTPS) 已启动: https://0.0.0.0%s", appConfig.Server.WebAddr)
			listenErrorChan <- webHTTPServer.ListenAndServeTLS(appConfig.Server.TLSCertFile, appConfig.Server.TLSKeyFile)
			return
		}
		log.Printf("AssetOS Web 门户 (HTTP) 已启动: http://0.0.0.0%s", appConfig.Server.WebAddr)
		listenErrorChan <- webHTTPServer.ListenAndServe()
	}()

	// 6. 若配置了独立的 Agent 兼容端口（默认 :5188），同时启动兼容接收端口，避免改动域内客户端 GPO 脚本
	var agentHTTPServer *http.Server
	trimmedAgentAddr := strings.TrimSpace(appConfig.Server.AgentAddr)
	if trimmedAgentAddr != "" && trimmedAgentAddr != appConfig.Server.WebAddr {
		agentCompatRouter := router.NewAgentCompatRouter(appConfig, apiHandler)
		agentHTTPServer = &http.Server{
			Addr:              trimmedAgentAddr,
			Handler:           agentCompatRouter,
			ReadHeaderTimeout: 15 * time.Second,
			ReadTimeout:       60 * time.Second,
			WriteTimeout:      60 * time.Second,
			IdleTimeout:       90 * time.Second,
			MaxHeaderBytes:    1 << 20,
		}
		go func() {
			log.Printf("Agent 兼容上报端口已启动: http://0.0.0.0%s/api/agent/report", trimmedAgentAddr)
			listenErrorChan <- agentHTTPServer.ListenAndServe()
		}()
	}

	// 6. select 阻塞等待停机信号或监听错误
	select {
	case <-shutdownCtx.Done():
		log.Println("收到关闭信号，正在执行优雅停机...")
		gracefulCtx, cancelTimeout := context.WithTimeout(context.Background(), 8*time.Second)
		defer cancelTimeout()
		_ = webHTTPServer.Shutdown(gracefulCtx)
		if agentHTTPServer != nil {
			_ = agentHTTPServer.Shutdown(gracefulCtx)
		}
		return nil
	case listenErr := <-listenErrorChan:
		if errors.Is(listenErr, http.ErrServerClosed) {
			return nil
		}
		return fmt.Errorf("HTTP 服务监听异常: %w", listenErr)
	}
}
