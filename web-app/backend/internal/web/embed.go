// package web 负责将 Vue 3 构建产物（dist）嵌入 Go 二进制文件，并提供 SPA 路由回退。
package web

import (
	"embed"
	"io/fs"
	"net/http"
	"os"
	"path"
	"path/filepath"
	"strings"

	"github.com/gin-gonic/gin"
)

// go:embed 指令会在执行 go build 时把同目录下的 dist/ 文件夹整体打包进 ITAssetWeb.exe。
//
//go:embed all:dist
var embeddedFrontendDist embed.FS

// RegisterSPA 将前端静态资源挂载到 Gin 引擎的未匹配路由（NoRoute）上。
// 支持外置目录优先覆盖：若服务器程序目录存在 externalWebDir/index.html，则直接读取外部磁盘文件，实现前端热更新。
func RegisterSPA(webEngine *gin.Engine, externalWebDir string) {
	var staticRootFS fs.FS

	if externalWebDir != "" {
		if _, statErr := os.Stat(filepath.Join(externalWebDir, "index.html")); statErr == nil {
			staticRootFS = os.DirFS(externalWebDir)
		}
	}
	if staticRootFS == nil {
		subFS, subErr := fs.Sub(embeddedFrontendDist, "dist")
		if subErr != nil {
			return
		}
		staticRootFS = subFS
	}

	staticFileServer := http.FileServer(http.FS(staticRootFS))

	webEngine.NoRoute(func(ginCtx *gin.Context) {
		requestPath := ginCtx.Request.URL.Path
		// 未命中的 /api/* 路径明确返回 404 JSON，不回退到 HTML 页面
		if strings.HasPrefix(requestPath, "/api/") {
			ginCtx.JSON(http.StatusNotFound, gin.H{"error": "接口不存在: " + requestPath})
			return
		}

		// 使用标准 URL path.Clean 规范化路径，避免 Windows 反斜杠歧义
		cleanedURLPath := path.Clean("/" + requestPath)
		relativeAssetPath := strings.TrimPrefix(cleanedURLPath, "/")
		if relativeAssetPath != "" && relativeAssetPath != "." {
			if assetFile, openErr := staticRootFS.Open(relativeAssetPath); openErr == nil {
				fileInfo, statErr := assetFile.Stat()
				_ = assetFile.Close()
				// 仅放行真实静态文件，严禁对目录（例如 /assets）输出文件清单
				if statErr == nil && !fileInfo.IsDir() {
					staticFileServer.ServeHTTP(ginCtx.Writer, ginCtx.Request)
					return
				}
			}
		}

		// Vue Router History 模式回退：所有页面路径（如 /ledger、/dashboard）统一返回 index.html
		indexHTML, readErr := fs.ReadFile(staticRootFS, "index.html")
		if readErr != nil {
			ginCtx.String(http.StatusNotFound, "前端资源尚未构建，请运行 scripts/build-windows.ps1")
			return
		}
		ginCtx.Data(http.StatusOK, "text/html; charset=utf-8", indexHTML)
	})
}
