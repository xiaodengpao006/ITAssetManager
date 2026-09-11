# =============================================================================
# ITAssetDb automatic backup script
# Creates date-named .bak files and keeps the latest N copies.
# Can be run manually or registered as a Windows Scheduled Task.
#
# Usage examples:
#   powershell -ExecutionPolicy Bypass -File backup-itassetdb.ps1
#   powershell -ExecutionPolicy Bypass -File backup-itassetdb.ps1 -BackupDir D:\dbbackup -RetainCount 30
#   powershell -ExecutionPolicy Bypass -File backup-itassetdb.ps1 -Server 192.168.1.10 -Username sa -Password yourpass
#   powershell -ExecutionPolicy Bypass -File backup-itassetdb.ps1 -ConnectionString "Server=127.0.0.1,14330;Database=ITAssetDb;User Id=sa;Password=xxx;TrustServerCertificate=True;"
#   (If DbConnStr.local.txt exists next to this script, it is used automatically.)
#
# Exit code: 0 = success, 1 = failure
# =============================================================================

param(
    [string]$ConnectionString = '',   # full connection string (highest priority)
    [string]$Server     = '127.0.0.1',
    [string]$Database   = 'ITAssetDb',
    [string]$Username   = 'sa',
    [string]$Password   = 'shangxiN3043',
    [string]$BackupDir  = 'C:\ITAssetDb_Backups',
    [int]$RetainCount   = 14
)

# Resolve the connection string with the same priority as the app:
#   1) -ConnectionString param
#   2) DbConnStr.local.txt next to this script (plaintext override)
#   3) build from -Server / -Database / -Username / -Password
if ([string]::IsNullOrWhiteSpace($ConnectionString)) {
    $localFile = Join-Path $PSScriptRoot 'DbConnStr.local.txt'
    if (Test-Path $localFile) {
        $ConnectionString = [System.IO.File]::ReadAllText($localFile).Trim()
    }
}
if ([string]::IsNullOrWhiteSpace($ConnectionString)) {
    $ConnectionString = "Server={0};Database={1};User Id={2};Password={3};TrustServerCertificate=True;" -f $Server, $Database, $Username, $Password
}


$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data

try {
    # 1. Create backup directory if missing
    New-Item -ItemType Directory -Path $BackupDir -Force | Out-Null

    # 2. Date-named backup file: ITAssetDb_20260812_103000.bak
    $stamp   = Get-Date -Format 'yyyyMMdd_HHmmss'
    $backupFile = Join-Path $BackupDir ("{0}_{1}.bak" -f $Database, $stamp)

    # 3. Run BACKUP DATABASE
    $conn = [System.Data.SqlClient.SqlConnection]::new($ConnectionString)
    $conn.Open()
    $cmd = $conn.CreateCommand()
    $cmd.CommandTimeout = 600
    $cmd.CommandText = "BACKUP DATABASE [$Database] TO DISK = N'$backupFile' WITH INIT, STATS = 10"
    $cmd.ExecuteNonQuery() | Out-Null
    $conn.Close()

    Write-Output ("BACKUP_OK: " + $backupFile)

    # 4. Retention: keep the newest RetainCount files, delete the rest
    $pattern = ("{0}_*.bak" -f $Database)
    $all = @(Get-ChildItem -Path $BackupDir -Filter $pattern -ErrorAction SilentlyContinue |
             Sort-Object LastWriteTime -Descending)
    $keep = @($all | Select-Object -First $RetainCount)
    foreach ($f in $all) {
        if ($keep -notcontains $f) {
            Remove-Item -Path $f.FullName -Force
            Write-Output ("BACKUP_DELETED_OLD: " + $f.Name)
        }
    }

    Write-Output ("BACKUP_TOTAL_KEPT: " + $keep.Count)
    exit 0
}
catch {
    Write-Output ("BACKUP_ERR: " + $_.Exception.Message)
    exit 1
}
