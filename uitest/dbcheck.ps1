$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName System.Data

# Real connection string (matches decrypted App.config: named instance MSSQLSERVER1)
$cs = 'Server=127.0.0.1\MSSQLSERVER1;Database=ITAssetDb;User Id=sa;Password=shangxiN3043;TrustServerCertificate=True;'
try {
    $conn = [System.Data.SqlClient.SqlConnection]::new($cs)
    $conn.Open()
    Write-Output 'DB_CONNECT_OK'

    # Verify all tables required by the app exist
    $cmd = $conn.CreateCommand()
    $cmd.CommandText = @"
SELECT name FROM sys.tables
WHERE name IN ('Users','Assets_Master','Asset_Logs','Assets_Transfer_Logs',
               'IT_Troubleshooting_Logs','Inventory_Tasks','Inventory_Details',
               'Assets_Software','Asset_Dict')
ORDER BY name
"@
    $rdr = $cmd.ExecuteReader()
    while ($rdr.Read()) {
        Write-Output ("TABLE_OK: " + $rdr[0])
    }
    $rdr.Close()

    $cmd2 = $conn.CreateCommand()
    $cmd2.CommandText = 'SELECT TOP 10 Username, Real_Name, Role FROM Users'
    $rdr2 = $cmd2.ExecuteReader()
    while ($rdr2.Read()) {
        Write-Output ("USER: " + $rdr2[0] + " | " + $rdr2[1] + " | " + $rdr2[2])
    }
    $rdr2.Close()

    $cmd3 = $conn.CreateCommand()
    $cmd3.CommandText = 'SELECT COUNT(*) FROM Assets_Master'
    Write-Output ("ASSETS_COUNT: " + $cmd3.ExecuteScalar())

    $conn.Close()
} catch {
    Write-Output ("DB_ERR: " + $_.Exception.Message)
}
