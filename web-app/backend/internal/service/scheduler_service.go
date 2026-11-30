// 本文件实现基于 Go 轻量协程（goroutine + time.Ticker）的后台无人值守巡检调度器。
// 定时任务包括：
// 1. 运维监控服务心跳拨测（默认每 5 分钟）
// 2. 状态治理 FSM 失联僵尸设备巡检（默认每 24 小时）
// 3. 月度资产快照自动归档（每月 1 日或当月尚未归档时自动触发）
package service

import (
	"context"
	"crypto/tls"
	"fmt"
	"log"
	"net/http"
	"net/url"
	"strings"
	"sync"
	"time"

	"itassetmanager-web/internal/config"
	"itassetmanager-web/internal/model"
)

// OpsMonitorProbeStore 定义后台调度器与 HTTP 处理器共同依赖的运维监控仓储最小接口（Go 接口解耦惯例）。
type OpsMonitorProbeStore interface {
	List(ctx context.Context) ([]model.OpsNavItem, error)
	RecordProbeResult(ctx context.Context, navID int, isOnline bool, latencyMs *int, errorReason string) error
}

// StatusGovernanceScannerStore 定义 FSM 僵尸机巡检接口。
type StatusGovernanceScannerStore interface {
	RunEvaluationScan(ctx context.Context) (int, error)
}

// MonthlySnapshotStore 定义月度资产快照查询与归档接口。
type MonthlySnapshotStore interface {
	ListMonthlySnapshots(ctx context.Context) ([]model.MonthlySnapshot, error)
	CaptureCurrentMonthSnapshot(ctx context.Context, operatorName string) (string, error)
}

// RunOpsMonitorBatchProbe 并发拨测全部监控项（供手工「全网拨测」按钮与后台定时调度器复用，避免代码重复）。
// 内网管理台普遍使用自签名 HTTPS 证书，拨测专用 Transport 允许跳过证书链校验，并将 HTTP 5xx 判定为离线。
func RunOpsMonitorBatchProbe(parentCtx context.Context, store OpsMonitorProbeStore) (onlineCount, offlineCount int, err error) {
	items, listErr := store.List(parentCtx)
	if listErr != nil {
		return 0, 0, listErr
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

probeLoop:
	for _, navItem := range items {
		select {
		case <-parentCtx.Done():
			break probeLoop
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

			lowerURL := strings.ToLower(strings.TrimSpace(target.URL))
			if strings.HasPrefix(lowerURL, "http://") || strings.HasPrefix(lowerURL, "https://") {
				startTime := time.Now()
				probeReq, buildErr := http.NewRequestWithContext(parentCtx, http.MethodGet, strings.TrimSpace(target.URL), nil)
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

			if !isOnline && !httpReturnedServerError {
				probeHost := strings.TrimSpace(target.IPAddress)
				if probeHost == "" && target.URL != "" {
					if parsedURL, parseErr := url.Parse(target.URL); parseErr == nil {
						probeHost = parsedURL.Hostname()
					}
				}
				if probeHost != "" {
					probeRes := ProbeHost(parentCtx, probeHost)
					isOnline = probeRes.Online
					latencyMs = probeRes.LatencyMs
					if !isOnline && errorReason == "" {
						errorReason = "目标不可达"
					}
				}
			}

			_ = store.RecordProbeResult(parentCtx, target.NavID, isOnline, latencyMs, errorReason)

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

	return onlineCount, offlineCount, nil
}

// StartBackgroundScheduler 按 config.Scheduler 配置启动后台定时巡检协程，收到 shutdownCtx 取消信号时自动优雅退出。
func StartBackgroundScheduler(
	shutdownCtx context.Context,
	schedulerCfg config.SchedulerConfig,
	opsStore OpsMonitorProbeStore,
	fsmStore StatusGovernanceScannerStore,
	snapshotStore MonthlySnapshotStore,
) {
	if !schedulerCfg.Enabled {
		log.Println("后台自动巡检调度器已禁用（scheduler.enabled = false）")
		return
	}

	log.Printf("后台自动巡检调度器已启动：服务拨测间隔=%d分钟，FSM巡检间隔=%d小时，月度快照自动归档=%v",
		schedulerCfg.OpsProbeIntervalMinutes,
		schedulerCfg.FSMScanIntervalHours,
		schedulerCfg.AutoMonthlySnapshot,
	)

	// 1. 核心服务心跳定时拨测协程
	if schedulerCfg.OpsProbeIntervalMinutes > 0 && opsStore != nil {
		probeInterval := time.Duration(schedulerCfg.OpsProbeIntervalMinutes) * time.Minute
		go func() {
			ticker := time.NewTicker(probeInterval)
			defer ticker.Stop()
			for {
				select {
				case <-shutdownCtx.Done():
					return
				case <-ticker.C:
					runCtx, cancel := context.WithTimeout(shutdownCtx, 90*time.Second)
					online, offline, err := RunOpsMonitorBatchProbe(runCtx, opsStore)
					cancel()
					if err != nil {
						log.Printf("[定时任务] 运维服务心跳拨测失败: %v", err)
					} else if online+offline > 0 {
						log.Printf("[定时任务] 运维服务心跳拨测完成：在线 %d 项，离线 %d 项", online, offline)
					}
				}
			}
		}()
	}

	// 2. 状态治理 FSM 失联设备定时扫描协程
	if schedulerCfg.FSMScanIntervalHours > 0 && fsmStore != nil {
		fsmInterval := time.Duration(schedulerCfg.FSMScanIntervalHours) * time.Hour
		go func() {
			ticker := time.NewTicker(fsmInterval)
			defer ticker.Stop()
			for {
				select {
				case <-shutdownCtx.Done():
					return
				case <-ticker.C:
					runCtx, cancel := context.WithTimeout(shutdownCtx, 60*time.Second)
					createdCount, err := fsmStore.RunEvaluationScan(runCtx)
					cancel()
					if err != nil {
						log.Printf("[定时任务] FSM 状态治理巡检失败: %v", err)
					} else if createdCount > 0 {
						log.Printf("[定时任务] FSM 状态治理巡检完成：新生成 %d 条待审建议", createdCount)
					}
				}
			}
		}()
	}

	// 3. 月度资产快照自动归档协程（每 6 小时检查一次：若当月尚未存在快照则自动归档）
	if schedulerCfg.AutoMonthlySnapshot && snapshotStore != nil {
		go func() {
			ensureCurrentMonthSnapshot(shutdownCtx, snapshotStore)
			ticker := time.NewTicker(6 * time.Hour)
			defer ticker.Stop()
			for {
				select {
				case <-shutdownCtx.Done():
					return
				case <-ticker.C:
					ensureCurrentMonthSnapshot(shutdownCtx, snapshotStore)
				}
			}
		}()
	}
}

func ensureCurrentMonthSnapshot(parentCtx context.Context, snapshotStore MonthlySnapshotStore) {
	runCtx, cancel := context.WithTimeout(parentCtx, 30*time.Second)
	defer cancel()

	currentMonthKey := time.Now().Format("2006-01")
	existingList, err := snapshotStore.ListMonthlySnapshots(runCtx)
	if err != nil {
		return
	}
	for _, snap := range existingList {
		if snap.SnapshotMonth == currentMonthKey {
			return
		}
	}
	if _, captureErr := snapshotStore.CaptureCurrentMonthSnapshot(runCtx, "系统定时归档"); captureErr != nil {
		log.Printf("[定时任务] 自动归档 %s 月度快照失败: %v", currentMonthKey, captureErr)
	} else {
		log.Printf("[定时任务] 已自动归档 %s 月度资产快照", currentMonthKey)
	}
}
