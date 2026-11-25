$connStr = "Data Source=127.0.0.1;Initial Catalog=ITAssetDb;Integrated Security=False;User ID=sa;Password=shangxiN3043;Connect Timeout=8;TrustServerCertificate=True"
$conn = New-Object System.Data.SqlClient.SqlConnection($connStr)
$conn.Open()
$cmd = $conn.CreateCommand()
$cmd.CommandText = "SELECT fk.name AS FK_Name, tp.name AS ParentTable, tr.name AS RefTable FROM sys.foreign_keys fk INNER JOIN sys.tables tp ON fk.parent_object_id = tp.object_id INNER JOIN sys.tables tr ON fk.referenced_object_id = tr.object_id WHERE tr.name = 'Assets_Master' OR tp.name = 'Assets_Master'"
$reader = $cmd.ExecuteReader()
while ($reader.Read()) {
    Write-Host "$($reader['FK_Name']) : $($reader['ParentTable']) -> $($reader['RefTable'])"
}
$reader.Close()
$conn.Close()
