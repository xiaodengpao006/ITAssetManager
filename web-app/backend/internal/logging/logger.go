// package logging 提供线程安全的按天滚动文件日志器。
// 专为 Windows 系统服务后台运行设计：即使没有控制台窗口，也能把服务运行日志、Gin 访问日志和 Panic 堆栈持久化到磁盘。
package logging

import (
	"fmt"
	"io"
	"log"
	"os"
	"path/filepath"
	"strings"
	"sync"
	"time"
)

// DailyRotatingWriter 实现 io.WriteCloser 接口，自动按自然日切分日志文件并清理过期日志。
type DailyRotatingWriter struct {
	mutex          sync.Mutex
	logDir         string
	filePrefix     string
	retainDays     int
	currentDateTag string
	activeFile     *os.File
}

// NewDailyRotatingWriter 创建按天切分的日志文件写入器，并立即确保日志目录存在。
func NewDailyRotatingWriter(logDir, filePrefix string, retainDays int) (*DailyRotatingWriter, error) {
	if retainDays <= 0 {
		retainDays = 14
	}
	if err := os.MkdirAll(logDir, 0o755); err != nil {
		return nil, fmt.Errorf("创建日志目录 %s 失败: %w", logDir, err)
	}
	writer := &DailyRotatingWriter{
		logDir:     logDir,
		filePrefix: filePrefix,
		retainDays: retainDays,
	}
	if err := writer.rotateIfNeeded(time.Now()); err != nil {
		return nil, err
	}
	return writer, nil
}

// Write 写入字节切片；若跨自然日则自动关闭旧文件并切换到新日期文件。
func (writer *DailyRotatingWriter) Write(payload []byte) (int, error) {
	writer.mutex.Lock()
	defer writer.mutex.Unlock()

	if err := writer.rotateIfNeeded(time.Now()); err != nil {
		return 0, err
	}
	return writer.activeFile.Write(payload)
}

// Close 关闭当前打开的日志文件句柄。
func (writer *DailyRotatingWriter) Close() error {
	writer.mutex.Lock()
	defer writer.mutex.Unlock()

	if writer.activeFile != nil {
		closeErr := writer.activeFile.Close()
		writer.activeFile = nil
		return closeErr
	}
	return nil
}

func (writer *DailyRotatingWriter) rotateIfNeeded(now time.Time) error {
	todayTag := now.Format("2006-01-02")
	if writer.activeFile != nil && writer.currentDateTag == todayTag {
		return nil
	}

	if writer.activeFile != nil {
		_ = writer.activeFile.Close()
		writer.activeFile = nil
	}

	filePath := filepath.Join(writer.logDir, fmt.Sprintf("%s-%s.log", writer.filePrefix, todayTag))
	openedFile, openErr := os.OpenFile(filePath, os.O_CREATE|os.O_WRONLY|os.O_APPEND, 0o644)
	if openErr != nil {
		return fmt.Errorf("打开日志文件 %s 失败: %w", filePath, openErr)
	}
	writer.activeFile = openedFile
	writer.currentDateTag = todayTag

	// 异步清理超过保留天数的历史日志文件
	go writer.cleanupExpiredLogs(now)
	return nil
}

func (writer *DailyRotatingWriter) cleanupExpiredLogs(now time.Time) {
	entries, readErr := os.ReadDir(writer.logDir)
	if readErr != nil {
		return
	}
	cutoffTime := now.AddDate(0, 0, -writer.retainDays)
	prefix := writer.filePrefix + "-"
	for _, entry := range entries {
		if entry.IsDir() {
			continue
		}
		name := entry.Name()
		if !strings.HasPrefix(name, prefix) || !strings.HasSuffix(name, ".log") {
			continue
		}
		dateText := strings.TrimSuffix(strings.TrimPrefix(name, prefix), ".log")
		parsedDate, parseErr := time.Parse("2006-01-02", dateText)
		if parseErr == nil && parsedDate.Before(cutoffTime) {
			_ = os.Remove(filepath.Join(writer.logDir, name))
		}
	}
}

// SetupGlobalLogging 配置 Go 标准日志输出目标，并返回可用于 Gin 日志与程序退出清理的对象。
// 当 mirrorToConsole 为 true（控制台模式）时同时写入屏幕与日志文件；Windows 服务模式仅写入文件避免丢失。
func SetupGlobalLogging(logDir string, retainDays int, mirrorToConsole bool) (io.Writer, func(), error) {
	rotatingWriter, err := NewDailyRotatingWriter(logDir, "itasset-web", retainDays)
	if err != nil {
		return os.Stdout, func() {}, err
	}

	var combinedOutput io.Writer = rotatingWriter
	if mirrorToConsole {
		combinedOutput = io.MultiWriter(os.Stdout, rotatingWriter)
	}
	log.SetOutput(combinedOutput)
	log.SetFlags(log.LstdFlags | log.Lshortfile)

	cleanupFunc := func() {
		_ = rotatingWriter.Close()
	}
	return combinedOutput, cleanupFunc, nil
}
