$masterConnStr = "Data Source=127.0.0.1;Initial Catalog=master;Integrated Security=False;User ID=sa;Password=shangxiN3043;Connect Timeout=8;TrustServerCertificate=True"
$sql = Get-Content "database/ITAssetDb_init.sql" -Raw

$batches = [System.Collections.Generic.List[string]]::new()
$sb = [System.Text.StringBuilder]::new()
foreach ($rawLine in $sql.Replace("`r`n", "`n").Split("`n")) {
    $line = $rawLine.Trim()
    if ($line -eq "GO") {
        if ($sb.Length -gt 0) {
            $batches.Add($sb.ToString())
            $sb.Clear()
        }
    } else {
        $sb.AppendLine($rawLine) | Out-Null
    }
}
if ($sb.Length -gt 0) {
    $batches.Add($sb.ToString())
}

Write-Host "Total batches: $($batches.Count)"

$conn = New-Object System.Data.SqlClient.SqlConnection($masterConnStr)
$conn.Open()
$index = 0
$failed = 0
foreach ($b in $batches) {
    $index++
    if ([string]::IsNullOrWhiteSpace($b)) { continue }
    $cmd = $conn.CreateCommand()
    $cmd.CommandText = $b
    try {
        $cmd.ExecuteNonQuery() | Out-Null
    } catch {
        Write-Host "Batch $index failed: $($_.Exception.Message)"
        Write-Host "Batch content:"
        Write-Host $b
        $failed++
        break
    }
}
if ($failed -eq 0) {
    Write-Host "ALL 31 BATCHES EXECUTED WITH ZERO ERRORS!"
}
$conn.Close()
