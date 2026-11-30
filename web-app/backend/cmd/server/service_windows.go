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
func handleServiceControlCommand(subCommand string, appConfig *config.Config) (bool, error) {
	switch subCommand {
	case "install":
		return true, installWindowsService(appConfig)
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
func installWindowsService(appConfig *config.Config) error {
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

	createdService, createErr := serviceManager.CreateService(appConfig.Service.Name, executablePath, mgr.Config{
		DisplayName: appConfig.Service.DisplayName,
		Description: appConfig.Service.Description,
		StartType:   mgr.StartAutomatic,
	})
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

// uninstallWindowsService 先尝试停止服务，再从 Windows 服务管理器中移除。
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

	_, _ = targetService.Control(svc.Stop)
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

// stopWindowsService 向已安装的 Windows 系统服务发送停止指令。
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

	if _, stopErr := targetService.Control(svc.Stop); stopErr != nil {
		return stopErr
	}
	fmt.Printf("Windows 服务 [%s] 已停止。\n", serviceName)
	return nil
}
