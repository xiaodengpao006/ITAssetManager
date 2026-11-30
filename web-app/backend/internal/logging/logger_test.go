package logging

import (
	"os"
	"path/filepath"
	"strings"
	"testing"
	"time"
)

func TestDailyRotatingWriterCreatesLogFile(t *testing.T) {
	tempDir := t.TempDir()
	writer, err := NewDailyRotatingWriter(tempDir, "itasset-web", 14)
	if err != nil {
		t.Fatalf("NewDailyRotatingWriter failed: %v", err)
	}
	defer func() { _ = writer.Close() }()

	if _, writeErr := writer.Write([]byte("hello service log\n")); writeErr != nil {
		t.Fatalf("Write failed: %v", writeErr)
	}

	expectedFile := filepath.Join(tempDir, "itasset-web-"+time.Now().Format("2006-01-02")+".log")
	content, readErr := os.ReadFile(expectedFile)
	if readErr != nil {
		t.Fatalf("expected log file %s to exist: %v", expectedFile, readErr)
	}
	if !strings.Contains(string(content), "hello service log") {
		t.Fatalf("unexpected log content: %s", string(content))
	}
}
