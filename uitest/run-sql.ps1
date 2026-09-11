param(
    [Parameter(Mandatory=$true)][string]$SqlFile
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data

$cs = 'Server=127.0.0.1\MSSQLSERVER1;Database=ITAssetDb;User Id=sa;Password=shangxiN3043;TrustServerCertificate=True;'

$sql = [System.IO.File]::ReadAllText($SqlFile, [System.Text.Encoding]::UTF8)
Write-Output ("SQL_LEN: " + $sql.Length)

# split batches on GO lines
$lines = $sql -split "`r?`n"
Write-Output ("LINE_COUNT: " + $lines.Count)
$batches = New-Object System.Collections.Generic.List[string]
$current = New-Object System.Text.StringBuilder
foreach ($line in $lines) {
    if ($line.Trim() -match '^GO\s*$') {
        if ($current.Length -gt 0) {
            $batches.Add($current.ToString())
            [void]$current.Clear()
        }
    } else {
        [void]$current.AppendLine($line)
    }
}
if ($current.Length -gt 0) { $batches.Add($current.ToString()) }

$conn = [System.Data.SqlClient.SqlConnection]::new($cs)
$conn.Open()
Write-Output ("BATCH_COUNT: " + $batches.Count)
$i = 0
foreach ($batch in $batches) {
    $i++
    $cmd = $conn.CreateCommand()
    $cmd.CommandTimeout = 120
    $cmd.CommandText = $batch
    try {
        $cmd.ExecuteNonQuery() | Out-Null
        Write-Output ("BATCH_OK: " + $i)
    } catch {
        Write-Output ("BATCH_ERR " + $i + ": " + $_.Exception.Message)
    }
}
$conn.Close()
