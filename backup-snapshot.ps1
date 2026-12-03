# ITAssetManager 一键全量 Git Bundle 快照备份脚本
$ErrorActionPreference = 'Stop'

$RepoDir = "d:\Antigravity\ITAssetManager"
$BackupBaseDir = "d:\Antigravity_Backup"
$Timestamp = Get-Date -Format "yyyyMMdd_HHmmss"

if (-not (Test-Path $BackupBaseDir)) {
    New-Item -ItemType Directory -Path $BackupBaseDir -Force | Out-Null
    Write-Host "[OK] 独立防灾备份目录已就绪: $BackupBaseDir" -ForegroundColor Green
}

Set-Location $RepoDir

$CurrentBranch = (git branch --show-current).Trim()
$SafeBranch = ($CurrentBranch -replace '[\\/:*?"<>|]', '_')
$CurrentCommit = (git rev-parse --short HEAD).Trim()
$BundleFileName = "ITAssetManager_${Timestamp}_${SafeBranch}_${CurrentCommit}.bundle"
$BundlePath = Join-Path $BackupBaseDir $BundleFileName

Write-Host "======================================================" -ForegroundColor Cyan
Write-Host "正在创建全量 Git 历史快照（包含全部分支、提交与标签）..." -ForegroundColor Cyan
Write-Host "当前分支: $CurrentBranch" -ForegroundColor Gray
Write-Host "当前提交: $CurrentCommit" -ForegroundColor Gray
Write-Host "======================================================" -ForegroundColor Cyan

# 执行全量打包
git bundle create $BundlePath --all

if (Test-Path $BundlePath) {
    git bundle verify $BundlePath | Out-Null
    $item = Get-Item $BundlePath
    $SizeMB = [math]::Round($item.Length / 1MB, 2)
    Write-Host ""
    Write-Host "[SUCCESS] 快照备份已生成并通过校验！" -ForegroundColor Green
    Write-Host "备份文件路径: $BundlePath ($SizeMB MB)" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "【灾难恢复说明】" -ForegroundColor Magenta
    Write-Host "如日后发生任何误删或目录丢失，仅需一行命令即可 100% 完整复活整个项目：" -ForegroundColor Magenta
    Write-Host "  git clone `"$BundlePath`" d:\Antigravity\ITAssetManager" -ForegroundColor White
} else {
    Write-Host "[ERROR] 快照生成失败！" -ForegroundColor Red
}
