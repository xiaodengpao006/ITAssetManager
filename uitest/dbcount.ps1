$ErrorActionPreference = 'Stop'
$connStr = 'Server=127.0.0.1;Database=ITAssetDb;User Id=sa;Password=shangxiN3043;TrustServerCertificate=True;'
$conn = New-Object System.Data.SqlClient.SqlConnection($connStr)
$conn.Open()
$sql = "SELECT (SELECT COUNT(*) FROM dbo.Assets_Master) AS Assets, (SELECT COUNT(*) FROM dbo.Users) AS Users, (SELECT COUNT(*) FROM dbo.Asset_Logs) AS Logs, (SELECT COUNT(*) FROM dbo.IT_Troubleshooting_Logs) AS Tickets"
$cmd = New-Object System.Data.SqlClient.SqlCommand($sql, $conn)
$r = $cmd.ExecuteReader()
$r.Read()
"Assets=" + $r['Assets'] + " Users=" + $r['Users'] + " Logs=" + $r['Logs'] + " Tickets=" + $r['Tickets']
$r.Close(); $conn.Close()
