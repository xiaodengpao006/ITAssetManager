$connStr = "Data Source=127.0.0.1;Initial Catalog=ITAssetDb;Integrated Security=False;User ID=sa;Password=shangxiN3043;Connect Timeout=8;TrustServerCertificate=True"
$conn = New-Object System.Data.SqlClient.SqlConnection($connStr)
$conn.Open()
$cmd = $conn.CreateCommand()
$cmd.CommandText = "SELECT COLUMN_NAME, DATA_TYPE, COLUMNPROPERTY(OBJECT_ID(TABLE_NAME), COLUMN_NAME, 'IsIdentity') as IsIdentity FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Asset_Relations'"
$reader = $cmd.ExecuteReader()
while ($reader.Read()) {
    Write-Host "$($reader['COLUMN_NAME']) : $($reader['DATA_TYPE']) : IsIdentity=$($reader['IsIdentity'])"
}
$reader.Close()
$conn.Close()
