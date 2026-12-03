<#
.SYNOPSIS
    Windows 内网服务器系统服务部署与升级脚本（需管理员权限运行）。
.EXAMPLE
    .\deploy-service.ps1 -Action install
    .\deploy-service.ps1 -Action start
    .\deploy-service.ps1 -Action stop
    .\deploy-service.ps1 -Action uninstall
#>

param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("install", "start", "stop", "uninstall")]
    [string]$Action,

    [string]$ExePath = ".\ITAssetWeb.exe"
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $ExePath)) {
    throw "未找到可执行文件: $ExePath"
}

$resolvedExe = (Resolve-Path $ExePath).Path
Write-Host "正在执行 Windows 服务动作 [$Action] -> $resolvedExe" -ForegroundColor Cyan
& $resolvedExe $Action
if ($LASTEXITCODE -ne 0) {
    throw "服务操作失败，退出码: $LASTEXITCODE"
}
