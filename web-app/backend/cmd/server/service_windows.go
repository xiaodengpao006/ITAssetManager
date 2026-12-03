//go:build windows

// 本文件仅在 Windows 平台上参与编译（通过顶部 //go:build windows 构建标签控制）。
// 负责将 Go 程序注册为标准 Windows 系统服务，支持开机自启、崩溃自动拉起与优雅停机。
package main

import (
	"context"
	"fmt"
	"log"
	"os"
	"path/filepath"
	"time"

	"golang.org/x/sys/windows/svc"
	"golang.org/x/sys/windows/svc/mgr"

	"itassetmanager-web/internal/config"
)

// windowsServiceRunner 实现 golang.org/x/sys/windows/svc.Handler 接口。
type windowsServiceRunner struct {
	runServersFunc func(serviceCtx context.Context) error
}

// Execute 由 Windows 服务控制管理器（SCM）在启动服务时自动回调。
func (runner *windowsServiceRunner) Execute(
	serviceArgs []string,
	controlRequestChan <-chan svc.ChangeRequest,
	statusReportChan chan<- svc.Status,
) (bool, uint32) {
	const acceptedCommands = svc.AcceptStop | svc.AcceptShutdown
	statusReportChan <- svc.Status{State: svc.StartPending}

	serviceCtx, cancelService := context.WithCancel(context.Background())
	serverExitErrChan := make(chan error, 1)

	// 在后台协程启动 HTTP 服务，主协程继续响应 Windows SCM 控制指令
	go func() {
		serverExitErrChan <- runner.runServersFunc(serviceCtx)
	}()

	statusReportChan <- svc.Status{State: svc.Running, Accepts: acceptedCommands}

	for {
		select {
		case exitErr := <-serverExitErrChan:
			cancelService()
			if exitErr != nil {
				log.Printf("Windows 服务运行异常退出: %v", exitErr)
				statusReportChan <- svc.Status{State: svc.Stopped}
				return false, 1
			}
			statusReportChan <- svc.Status{State: svc.Stopped}
			return false, 0

		case controlReq := <-controlRequestChan:
			switch controlReq.Cmd {
			case svc.Interrogate:
				statusReportChan <- controlReq.CurrentStatus
			case svc.Stop, svc.Shutdown:
				statusReportChan <- svc.Status{State: svc.StopPending}
				cancelService()
				select {
				case <-serverExitErrChan:
				case <-time.After(10 * time.Second):
				}
				statusReportChan <- svc.Status{State: svc.Stopped}
				return false, 0
			}
		}
	}
}

// isWindowsService 检测当前进程是否在 Windows 服务会话中运行。
func isWindowsService() bool {
	inServiceSession, checkErr := svc.IsWindowsService()
	return checkErr == nil && inServiceSession
}

// runAsWindowsService 将 HTTP 服务托管到 Windows SCM 生命周期中。
func runAsWindowsService(serviceName string, runServersFunc func(serviceCtx context.Context) error) error {
	return svc.Run(serviceName, &windowsServiceRunner{runServersFunc: runServersFunc})
}

// handleServiceControlCommand 处理 install / uninstall / start / stop 命令行动作。
func handleServiceControlCommand(subCommand string, appConfig *config.Config, explicitConfigPath string) (bool, error) {
	switch subCommand {
	case "install":
		return true, installWindowsService(appConfig, explicitConfigPath)
	case "uninstall":
		return true, uninstallWindowsService(appConfig.Service.Name)
	case "start":
		return true, startWindowsService(appConfig.Service.Name)
	case "stop":
		return true, stopWindowsService(appConfig.Service.Name)
	default:
		return false, nil
	}
}

// installWindowsService 将当前 exe 注册为开机自动启动的 Windows 系统服务，并配置崩溃自动重启策略。
// 若安装时传入了 -config 参数，将其绝对路径持久化写入服务启动参数。
func installWindowsService(appConfig *config.Config, explicitConfigPath string) error {
	executablePath, pathErr := os.Executable()
	if pathErr != nil {
		return pathErr
	}
	executablePath, _ = filepath.Abs(executablePath)

	serviceManager, connectErr := mgr.Connect()
	if connectErr != nil {
		return fmt.Errorf("连接 Windows 服务管理器失败（请以管理员身份运行 PowerShell）: %w", connectErr)
	}
	defer func() { _ = serviceManager.Disconnect() }()

	if existingService, openErr := serviceManager.OpenService(appConfig.Service.Name); openErr == nil {
		_ = existingService.Close()
		return fmt.Errorf("服务 %s 已存在，如需重装请先执行 uninstall", appConfig.Service.Name)
	}

	var serviceStartArgs []string
	if explicitConfigPath != "" {
		if absConfigPath, absErr := filepath.Abs(explicitConfigPath); absErr == nil {
			serviceStartArgs = []string{"-config", absConfigPath}
		}
	}

	createdService, createErr := serviceManager.CreateService(appConfig.Service.Name, executablePath, mgr.Config{
		DisplayName: appConfig.Service.DisplayName,
		Description: appConfig.Service.Description,
		StartType:   mgr.StartAutomatic,
	}, serviceStartArgs...)
	if createErr != nil {
		return createErr
	}
	defer func() { _ = createdService.Close() }()

	// 配置服务异常退出自动重启（第1次5秒、第2次15秒、后续30秒）
	_ = createdService.SetRecoveryActions([]mgr.RecoveryAction{
		{Type: mgr.ServiceRestart, Delay: 5 * time.Second},
		{Type: mgr.ServiceRestart, Delay: 15 * time.Second},
		{Type: mgr.ServiceRestart, Delay: 30 * time.Second},
	}, 86400)

	fmt.Printf("Windows 服务 [%s] 安装成功（开机自启 + 崩溃自动重启）。\n可执行: %s start\n", appConfig.Service.Name, filepath.Base(executablePath))
	return nil
}

// waitForServiceStopped 轮询 Windows SCM 状态直到服务完全停止（最多等待 maxWait），
// 防止升级覆盖 ITAssetWeb.exe 时发生“文件正被使用”错误。
func waitForServiceStopped(targetService *mgr.Service, maxWait time.Duration) error {
	deadline := time.Now().Add(maxWait)
	for time.Now().Before(deadline) {
		currentStatus, queryErr := targetService.Query()
		if queryErr != nil {
			return queryErr
		}
		if currentStatus.State == svc.Stopped {
			return nil
		}
		time.Sleep(300 * time.Millisecond)
	}
	return fmt.Errorf("等待服务完全停止超时（超过 %v），请稍后检查服务状态", maxWait)
}

// uninstallWindowsService 先停止服务并等待进程完全退出，再从 Windows 服务管理器中移除。
func uninstallWindowsService(serviceName string) error {
	serviceManager, connectErr := mgr.Connect()
	if connectErr != nil {
		return fmt.Errorf("连接 Windows 服务管理器失败（请以管理员身份运行）: %w", connectErr)
	}
	defer func() { _ = serviceManager.Disconnect() }()

	targetService, openErr := serviceManager.OpenService(serviceName)
	if openErr != nil {
		return fmt.Errorf("服务 %s 不存在: %w", serviceName, openErr)
	}
	defer func() { _ = targetService.Close() }()

	if currentStatus, queryErr := targetService.Query(); queryErr == nil && currentStatus.State != svc.Stopped {
		_, _ = targetService.Control(svc.Stop)
		_ = waitForServiceStopped(targetService, 15*time.Second)
	}
	if deleteErr := targetService.Delete(); deleteErr != nil {
		return deleteErr
	}
	fmt.Printf("Windows 服务 [%s] 已卸载。\n", serviceName)
	return nil
}

// startWindowsService 启动已安装的 Windows 系统服务。
func startWindowsService(serviceName string) error {
	serviceManager, connectErr := mgr.Connect()
	if connectErr != nil {
		return connectErr
	}
	defer func() { _ = serviceManager.Disconnect() }()

	targetService, openErr := serviceManager.OpenService(serviceName)
	if openErr != nil {
		return openErr
	}
	defer func() { _ = targetService.Close() }()

	if startErr := targetService.Start(); startErr != nil {
		return startErr
	}
	fmt.Printf("Windows 服务 [%s] 已启动。\n", serviceName)
	return nil
}

// stopWindowsService 向已安装的 Windows 系统服务发送停止指令，并等待服务完全退出。
func stopWindowsService(serviceName string) error {
	serviceManager, connectErr := mgr.Connect()
	if connectErr != nil {
		return connectErr
	}
	defer func() { _ = serviceManager.Disconnect() }()

	targetService, openErr := serviceManager.OpenService(serviceName)
	if openErr != nil {
		return openErr
	}
	defer func() { _ = targetService.Close() }()

	currentStatus, queryErr := targetService.Query()
	if queryErr == nil && currentStatus.State == svc.Stopped {
		fmt.Printf("Windows 服务 [%s] 当前已处于停止状态。\n", serviceName)
		return nil
	}

	if _, stopErr := targetService.Control(svc.Stop); stopErr != nil {
		return stopErr
	}
	if waitErr := waitForServiceStopped(targetService, 15*time.Second); waitErr != nil {
		return waitErr
	}
	fmt.Printf("Windows 服务 [%s] 已完全停止。\n", serviceName)
	return nil
}
