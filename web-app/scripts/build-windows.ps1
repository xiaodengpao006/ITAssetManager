<#
.SYNOPSIS
    一键构建 Go + Vue 3 单文件 Windows 发行包（ITAssetWeb.exe）。
.DESCRIPTION
    步骤：
    1. 构建 Vue 3 + Naive UI 前端静态产物（web-app/frontend/dist）。
    2. 将前端静态产物同步至 Go 嵌入目录（web-app/backend/internal/web/dist）。
    3. 运行 Go 单元测试并编译单文件可执行程序至 release/Web/ITAssetWeb.exe。
#>

$ErrorActionPreference = "Stop"

# 刷新当前会话 PATH，确保新安装的 Go 与 Node.js 可被找到
$env:Path = [System.Environment]::GetEnvironmentVariable("Path", "Machine") + ";" + [System.Environment]::GetEnvironmentVariable("Path", "User")

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$frontendDir = Join-Path $repoRoot "web-app\frontend"
$backendDir = Join-Path $repoRoot "web-app\backend"
$embedDistDir = Join-Path $backendDir "internal\web\dist"
$releaseWebDir = Join-Path $repoRoot "release\Web"

Write-Host "[1/4] 构建 Vue 3 + Naive UI 前端..." -ForegroundColor Cyan
Push-Location $frontendDir
try {
    npm run build
    if ($LASTEXITCODE -ne 0) { throw "前端构建失败" }
}
finally {
    Pop-Location
}

Write-Host "[2/4] 同步前端 dist 到 Go embed 目录..." -ForegroundColor Cyan
if (-not (Test-Path $embedDistDir)) {
    New-Item -ItemType Directory -Path $embedDistDir -Force | Out-Null
}
# 使用 robocopy /MIR 仅同步内部构建产物目录（严格限定在 embedDistDir）
robocopy (Join-Path $frontendDir "dist") $embedDistDir /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy 同步前端产物失败，退出码: $LASTEXITCODE" }

Write-Host "[3/4] 运行 Go 单元测试..." -ForegroundColor Cyan
Push-Location $backendDir
try {
    go test ./...
    if ($LASTEXITCODE -ne 0) { throw "Go 单元测试失败" }

    Write-Host "[4/4] 编译单文件 Windows 可执行程序 ITAssetWeb.exe..." -ForegroundColor Cyan
    if (-not (Test-Path $releaseWebDir)) {
        New-Item -ItemType Directory -Path $releaseWebDir -Force | Out-Null
    }
    $env:GOOS = "windows"
    $env:GOARCH = "amd64"
    $env:CGO_ENABLED = "0"
    go build -ldflags="-s -w" -o (Join-Path $releaseWebDir "ITAssetWeb.exe") ./cmd/server
    if ($LASTEXITCODE -ne 0) { throw "Go 编译失败" }
}
finally {
    Pop-Location
}

Copy-Item (Join-Path $backendDir "config.example.yaml") (Join-Path $releaseWebDir "config.example.yaml") -Force
Write-Host "构建完成！产物位置: $releaseWebDir\ITAssetWeb.exe" -ForegroundColor Green
