$connStr = "Data Source=127.0.0.1;Initial Catalog=ITAssetDb;Integrated Security=False;User ID=sa;Password=shangxiN3043;Connect Timeout=8;TrustServerCertificate=True"
$conn = New-Object System.Data.SqlClient.SqlConnection($connStr)
$conn.Open()
$cmd = $conn.CreateCommand()
$cmd.CommandText = "SELECT name, is_disabled FROM sys.triggers WHERE parent_id = OBJECT_ID('Assets_Master')"
$reader = $cmd.ExecuteReader()
while ($reader.Read()) {
    Write-Host "$($reader['name']) : Disabled=$($reader['is_disabled'])"
}
$reader.Close()
$conn.Close()
