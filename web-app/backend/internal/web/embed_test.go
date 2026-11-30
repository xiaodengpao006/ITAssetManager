package web

import (
	"net/http"
	"net/http/httptest"
	"strings"
	"testing"

	"github.com/gin-gonic/gin"
)

// TestRegisterSPABlocksDirectoryListing 验证 BUG-11 修复：
// 1. 请求 /assets 目录不会输出文件目录清单，而是回退到 SPA index.html；
// 2. 请求未命中的 /api/* 返回 404 JSON。
func TestRegisterSPABlocksDirectoryListing(t *testing.T) {
	gin.SetMode(gin.TestMode)
	engine := gin.New()
	RegisterSPA(engine, "")

	// 测试 1：访问目录 /assets 不得返回目录列表 (<pre> / 文件链接)
	dirRecorder := httptest.NewRecorder()
	dirReq := httptest.NewRequest(http.MethodGet, "/assets", nil)
	engine.ServeHTTP(dirRecorder, dirReq)
	if dirRecorder.Code != http.StatusOK {
		t.Fatalf("expected 200 SPA fallback for /assets, got %d", dirRecorder.Code)
	}
	if strings.Contains(dirRecorder.Body.String(), "<pre>") {
		t.Fatalf("expected directory listing to be blocked, got: %s", dirRecorder.Body.String())
	}

	// 测试 2：访问未知 /api/nope 返回 404 JSON
	apiRecorder := httptest.NewRecorder()
	apiReq := httptest.NewRequest(http.MethodGet, "/api/nope", nil)
	engine.ServeHTTP(apiRecorder, apiReq)
	if apiRecorder.Code != http.StatusNotFound {
		t.Fatalf("expected 404 for unknown /api route, got %d", apiRecorder.Code)
	}
}
