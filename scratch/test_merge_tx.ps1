$connStr = "Data Source=127.0.0.1;Initial Catalog=ITAssetDb;Integrated Security=False;User ID=sa;Password=shangxiN3043;Connect Timeout=8;TrustServerCertificate=True"
$conn = New-Object System.Data.SqlClient.SqlConnection($connStr)
$conn.Open()
$tx = $conn.BeginTransaction()

try {
    # 1. Test update master
    $cmd1 = $conn.CreateCommand()
    $cmd1.Transaction = $tx
    $cmd1.CommandText = "UPDATE Assets_Master SET UpdatedAt = GETDATE() WHERE SW_No = 'TEST_MASTER'"
    $cmd1.ExecuteNonQuery() | Out-Null

    # 2. Test update duplicate (soft delete)
    $cmd2 = $conn.CreateCommand()
    $cmd2.Transaction = $tx
    $cmd2.CommandText = "UPDATE Assets_Master SET STATUS = N'已报废', IsDeleted = 1, DeletedAt = GETDATE(), UpdatedAt = GETDATE(), Remark = CONCAT(ISNULL(Remark, ''), ' ', @mergeRemark) WHERE SW_No = 'TEST_DUP'"
    $cmd2.Parameters.AddWithValue("@mergeRemark", "[重复合并测试]") | Out-Null
    $cmd2.ExecuteNonQuery() | Out-Null

    # 3. Test insert into Asset_Relations (WITHOUT Relation_ID)
    $cmd3 = $conn.CreateCommand()
    $cmd3.Transaction = $tx
    $cmd3.CommandText = @"
        IF OBJECT_ID('dbo.Asset_Relations') IS NOT NULL
        BEGIN
            INSERT INTO Asset_Relations (SW_No, Related_SW_No, Relation_Type, Remark, Operator, Created_At)
            VALUES (@mSw, @dSw, N'重复合并', @relRemark, @op, GETDATE())
        END
"@
    $cmd3.Parameters.AddWithValue("@mSw", "TEST_MASTER") | Out-Null
    $cmd3.Parameters.AddWithValue("@dSw", "TEST_DUP") | Out-Null
    $cmd3.Parameters.AddWithValue("@relRemark", "主设备已合并吸收测试") | Out-Null
    $cmd3.Parameters.AddWithValue("@op", "Admin") | Out-Null
    $cmd3.ExecuteNonQuery() | Out-Null

    # 4. Test insert into Asset_Logs
    $cmd4 = $conn.CreateCommand()
    $cmd4.Transaction = $tx
    $cmd4.CommandText = "INSERT INTO Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time) VALUES (@swNo, @actionType, @details, @operatorName, GETDATE())"
    $cmd4.Parameters.AddWithValue("@swNo", "TEST_MASTER") | Out-Null
    $cmd4.Parameters.AddWithValue("@actionType", "合并资产") | Out-Null
    $cmd4.Parameters.AddWithValue("@details", "合并吸收重复台账测试") | Out-Null
    $cmd4.Parameters.AddWithValue("@operatorName", "Admin") | Out-Null
    $cmd4.ExecuteNonQuery() | Out-Null

    Write-Host "All 4 commands in transaction EXECUTED SUCCESSFULLY!"
} catch {
    Write-Host "Transaction failed:" $_.Exception.Message
} finally {
    # Rollback so we don't leave test data in the DB
    $tx.Rollback()
    $conn.Close()
}
