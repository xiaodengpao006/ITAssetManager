$connStr = "Data Source=127.0.0.1;Initial Catalog=ITAssetDb;Integrated Security=False;User ID=sa;Password=shangxiN3043;Connect Timeout=8;TrustServerCertificate=True"
$conn = New-Object System.Data.SqlClient.SqlConnection($connStr)
$conn.Open()
$cmd = $conn.CreateCommand()

# Test wrong syntax: WHERE before INCLUDE
$cmd.CommandText = "CREATE NONCLUSTERED INDEX IX_Test ON dbo.Assets_Master(Site) WHERE (IsDeleted = 0) INCLUDE (SW_No)"
try {
    $cmd.ExecuteNonQuery()
} catch {
    Write-Host "Wrong syntax failed as expected:" $_.Exception.Message
}

# Test correct syntax: INCLUDE before WHERE
$cmd.CommandText = "CREATE NONCLUSTERED INDEX IX_Test ON dbo.Assets_Master(Site) INCLUDE (SW_No) WHERE (IsDeleted = 0)"
try {
    $cmd.ExecuteNonQuery()
    Write-Host "Correct syntax SUCCEEDED!"
    $cmd.CommandText = "DROP INDEX IX_Test ON dbo.Assets_Master"
    $cmd.ExecuteNonQuery()
} catch {
    Write-Host "Correct syntax failed:" $_.Exception.Message
}

$conn.Close()
