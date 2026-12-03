// 本文件包含 Phase 2 日常运维流转仓储：盘点（Inventory）、离职退库（Offboarding）、耗材（Consumables）、工单（WorkOrders）。
package repository

import (
	"context"
	"database/sql"
	"errors"
	"fmt"
	"strings"

	"github.com/jmoiron/sqlx"

	"itassetmanager-web/internal/model"
)

// ==================== 1. 实物盘点仓储 ====================

type InventoryRepository struct {
	database  *sqlx.DB
	assetRepo *AssetRepository
}

func NewInventoryRepository(database *sqlx.DB, assetRepo *AssetRepository) *InventoryRepository {
	return &InventoryRepository{database: database, assetRepo: assetRepo}
}

// EnsureSchema 幂等确保盘点任务表和明细表存在（兼容 ITAssetDb_init.sql 的 Scan_Status 列定义）。
func (repo *InventoryRepository) EnsureSchema(ctx context.Context) error {
	const ddl = `
IF OBJECT_ID(N'dbo.Inventory_Tasks') IS NULL
BEGIN
    CREATE TABLE dbo.Inventory_Tasks (
        Task_ID      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Inventory_Tasks PRIMARY KEY,
        Task_Name    NVARCHAR(100) NOT NULL,
        Created_Date DATETIME      NULL CONSTRAINT DF_InvTasks_CreatedDate DEFAULT(GETDATE()),
        STATUS       NVARCHAR(20)  NULL CONSTRAINT DF_InvTasks_Status DEFAULT(N'进行中'),
        Created_By   NVARCHAR(50)  NULL
    );
END;
IF OBJECT_ID(N'dbo.Inventory_Details') IS NULL
BEGIN
    CREATE TABLE dbo.Inventory_Details (
        Detail_ID   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Inventory_Details PRIMARY KEY,
        Task_ID     INT           NOT NULL,
        SW_No       NVARCHAR(100) NOT NULL,
        Scan_Status NVARCHAR(20)  NULL CONSTRAINT DF_InvDetails_ScanStatus DEFAULT(N'待盘点'),
        Scan_Time   DATETIME      NULL,
        Operator    NVARCHAR(50)  NULL
    );
    CREATE INDEX IX_InvDetails_TaskID ON dbo.Inventory_Details(Task_ID);
END;`
	_, err := repo.database.ExecContext(ctx, ddl)
	return err
}

func (repo *InventoryRepository) ListTasks(ctx context.Context) ([]model.InventoryTask, error) {
	_ = repo.EnsureSchema(ctx)
	const querySQL = `
SELECT
    t.Task_ID,
    ISNULL(t.Task_Name, N'') AS Task_Name,
    ISNULL(t.STATUS, N'进行中') AS STATUS,
    ISNULL(t.Created_By, N'') AS Created_By,
    t.Created_Date AS Created_At,
    (SELECT COUNT(1) FROM dbo.Inventory_Details d WHERE d.Task_ID = t.Task_ID) AS Total_Assets,
    (SELECT COUNT(1) FROM dbo.Inventory_Details d WHERE d.Task_ID = t.Task_ID AND d.Scan_Status = N'已盘点') AS Checked_Assets,
    (SELECT COUNT(1) FROM dbo.Inventory_Details d WHERE d.Task_ID = t.Task_ID AND ISNULL(d.Scan_Status, N'待盘点') <> N'已盘点') AS Pending_Assets
FROM dbo.Inventory_Tasks t
ORDER BY t.Task_ID DESC`
	var tasks []model.InventoryTask
	if err := repo.database.SelectContext(ctx, &tasks, querySQL); err != nil {
		return nil, err
	}
	if tasks == nil {
		tasks = []model.InventoryTask{}
	}
	return tasks, nil
}

// CreateTask 在事务中创建盘点任务并按当前未报废资产快照生成待盘点明细。
func (repo *InventoryRepository) CreateTask(ctx context.Context, taskName, scopedSite, operatorName string) (int, error) {
	_ = repo.EnsureSchema(ctx)
	dbTx, txErr := repo.database.BeginTxx(ctx, nil)
	if txErr != nil {
		return 0, txErr
	}
	defer func() { _ = dbTx.Rollback() }()

	var newTaskID int
	const insertTaskSQL = `
INSERT INTO dbo.Inventory_Tasks (Task_Name, STATUS, Created_By)
VALUES (@taskName, N'进行中', @operator);
SELECT CAST(SCOPE_IDENTITY() AS INT);`
	if err := dbTx.GetContext(ctx, &newTaskID, insertTaskSQL,
		sql.Named("taskName", strings.TrimSpace(taskName)),
		sql.Named("operator", operatorName),
	); err != nil {
		return 0, err
	}

	siteFilterSQL := ""
	detailArgs := []any{sql.Named("taskId", newTaskID)}
	if strings.TrimSpace(scopedSite) != "" {
		siteFilterSQL = " AND Site = @site"
		detailArgs = append(detailArgs, sql.Named("site", strings.TrimSpace(scopedSite)))
	}

	insertDetailsSQL := fmt.Sprintf(`
INSERT INTO dbo.Inventory_Details (Task_ID, SW_No, Scan_Status)
SELECT @taskId, SW_No, N'待盘点'
FROM dbo.Assets_Master
WHERE (IsDeleted IS NULL OR IsDeleted = 0)
  AND ISNULL(Status, N'') NOT IN (N'报废', N'Retired') %s`, siteFilterSQL)
	if _, err := dbTx.ExecContext(ctx, insertDetailsSQL, detailArgs...); err != nil {
		return 0, err
	}

	if commitErr := dbTx.Commit(); commitErr != nil {
		return 0, commitErr
	}
	return newTaskID, nil
}

func (repo *InventoryRepository) ListDetails(ctx context.Context, taskID int, scanStatus, search string) ([]model.InventoryDetail, error) {
	whereClauses := []string{"d.Task_ID = @taskId"}
	queryArgs := []any{sql.Named("taskId", taskID)}

	if trimmedStatus := strings.TrimSpace(scanStatus); trimmedStatus != "" && trimmedStatus != "全部" {
		whereClauses = append(whereClauses, "ISNULL(d.Scan_Status, N'待盘点') = @scanStatus")
		queryArgs = append(queryArgs, sql.Named("scanStatus", trimmedStatus))
	}
	if keyword := strings.TrimSpace(search); keyword != "" {
		whereClauses = append(whereClauses, "(d.SW_No LIKE @kw OR ISNULL(a.Owner_Chinese_Name, N'') LIKE @kw OR ISNULL(a.Department, N'') LIKE @kw)")
		queryArgs = append(queryArgs, sql.Named("kw", "%"+keyword+"%"))
	}

	querySQL := fmt.Sprintf(`
SELECT
    d.Detail_ID,
    d.Task_ID,
    ISNULL(d.SW_No, N'') AS SW_No,
    ISNULL(a.Owner_Chinese_Name, N'未登记') AS Owner_Name,
    ISNULL(a.Department, N'-') AS Department,
    ISNULL(a.Site, N'-') AS Site,
    ISNULL(a.Device_Type, N'-') AS Device_Type,
    ISNULL(a.Model, N'-') AS Model,
    ISNULL(d.Scan_Status, N'待盘点') AS Scan_Status,
    d.Scan_Time,
    ISNULL(d.Operator, N'') AS Operator
FROM dbo.Inventory_Details d
LEFT JOIN dbo.Assets_Master a ON d.SW_No = a.SW_No
WHERE %s
ORDER BY CASE WHEN d.Scan_Status = N'已盘点' THEN 0 WHEN d.Scan_Status = N'疑丢失' THEN 1 ELSE 2 END, d.Scan_Time DESC, d.Detail_ID ASC`,
		strings.Join(whereClauses, " AND "))

	var details []model.InventoryDetail
	if err := repo.database.SelectContext(ctx, &details, querySQL, queryArgs...); err != nil {
		return nil, err
	}
	if details == nil {
		details = []model.InventoryDetail{}
	}
	return details, nil
}

// RecordScan 处理一次扫码打卡（正常盘点或盘盈登记），并可选同步修正现场实际责任人和部门。
func (repo *InventoryRepository) RecordScan(ctx context.Context, scanReq *model.InventoryScanRequest, operatorName string) (isProfitAdded bool, resultMsg string, err error) {
	trimmedSwNo := strings.TrimSpace(scanReq.SwNo)
	var existsCount int
	if err = repo.database.GetContext(ctx, &existsCount,
		`SELECT COUNT(1) FROM dbo.Inventory_Details WHERE Task_ID = @taskId AND SW_No = @swNo`,
		sql.Named("taskId", scanReq.TaskID),
		sql.Named("swNo", trimmedSwNo),
	); err != nil {
		return false, "", err
	}

	// 仅当该资产不在当前盘点任务清单中时才新增【盘盈】行；清单内已有记录一律更新，杜绝重复插入污染统计
	if existsCount == 0 {
		if _, err = repo.database.ExecContext(ctx, `
INSERT INTO dbo.Inventory_Details (Task_ID, SW_No, Scan_Status, Scan_Time, Operator)
VALUES (@taskId, @swNo, N'已盘点', GETDATE(), @operator)`,
			sql.Named("taskId", scanReq.TaskID),
			sql.Named("swNo", trimmedSwNo),
			sql.Named("operator", operatorName),
		); err != nil {
			return false, "", err
		}
		isProfitAdded = true
		resultMsg = fmt.Sprintf("资产 %s 不在任务清单中，已自动登记为【盘盈】", trimmedSwNo)
	} else {
		if _, err = repo.database.ExecContext(ctx, `
UPDATE dbo.Inventory_Details
SET Scan_Status = N'已盘点', Scan_Time = GETDATE(), Operator = @operator
WHERE Task_ID = @taskId AND SW_No = @swNo`,
			sql.Named("operator", operatorName),
			sql.Named("taskId", scanReq.TaskID),
			sql.Named("swNo", trimmedSwNo),
		); err != nil {
			return false, "", err
		}
		resultMsg = fmt.Sprintf("资产 %s 盘点打卡成功", trimmedSwNo)
	}

	// 同步刷新资产主表的最近现场核验日期，并按需修正现场使用人与部门
	_, _ = repo.database.ExecContext(ctx, `
UPDATE dbo.Assets_Master
SET Last_Audit_Date = GETDATE(),
    Audit_Operator = @operator,
    Owner_Chinese_Name = CASE WHEN @newOwner <> N'' THEN @newOwner ELSE Owner_Chinese_Name END,
    Department = CASE WHEN @newDept <> N'' THEN @newDept ELSE Department END,
    UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)`,
		sql.Named("operator", operatorName),
		sql.Named("newOwner", strings.TrimSpace(scanReq.NewOwner)),
		sql.Named("newDept", strings.TrimSpace(scanReq.NewDept)),
		sql.Named("swNo", trimmedSwNo),
	)

	if strings.TrimSpace(scanReq.NewOwner) != "" || strings.TrimSpace(scanReq.NewDept) != "" {
		_ = repo.assetRepo.WriteLog(ctx, trimmedSwNo, "盘点修正",
			fmt.Sprintf("现场盘点同步更新：责任人=%s, 部门=%s", scanReq.NewOwner, scanReq.NewDept), operatorName)
	}
	return isProfitAdded, resultMsg, nil
}

func (repo *InventoryRepository) UpdateDetailStatus(ctx context.Context, taskID int, swNo, scanStatus string) error {
	trimmedStatus := strings.TrimSpace(scanStatus)
	if trimmedStatus != "待盘点" && trimmedStatus != "已盘点" && trimmedStatus != "疑丢失" {
		return errors.New("盘点状态无效，仅支持：待盘点 / 已盘点 / 疑丢失")
	}
	var scanTimeExpr = "GETDATE()"
	if trimmedStatus == "待盘点" {
		scanTimeExpr = "NULL"
	}
	querySQL := fmt.Sprintf(`
UPDATE dbo.Inventory_Details
SET Scan_Status = @status, Scan_Time = %s
WHERE Task_ID = @taskId AND SW_No = @swNo`, scanTimeExpr)
	execResult, err := repo.database.ExecContext(ctx, querySQL,
		sql.Named("status", trimmedStatus),
		sql.Named("taskId", taskID),
		sql.Named("swNo", strings.TrimSpace(swNo)),
	)
	if err != nil {
		return err
	}
	if affectedRows, _ := execResult.RowsAffected(); affectedRows == 0 {
		return errors.New("未找到对应的盘点明细记录")
	}
	return nil
}

func (repo *InventoryRepository) CompleteTask(ctx context.Context, taskID int) error {
	_, err := repo.database.ExecContext(ctx, `UPDATE dbo.Inventory_Tasks SET STATUS = N'已完成' WHERE Task_ID = @taskId`, sql.Named("taskId", taskID))
	return err
}

func (repo *InventoryRepository) DeleteTask(ctx context.Context, taskID int) error {
	dbTx, txErr := repo.database.BeginTxx(ctx, nil)
	if txErr != nil {
		return txErr
	}
	defer func() { _ = dbTx.Rollback() }()
	if _, err := dbTx.ExecContext(ctx, `DELETE FROM dbo.Inventory_Details WHERE Task_ID = @taskId`, sql.Named("taskId", taskID)); err != nil {
		return err
	}
	if _, err := dbTx.ExecContext(ctx, `DELETE FROM dbo.Inventory_Tasks WHERE Task_ID = @taskId`, sql.Named("taskId", taskID)); err != nil {
		return err
	}
	return dbTx.Commit()
}

// ==================== 2. 员工离职退库仓储 ====================

type OffboardingRepository struct {
	database *sqlx.DB
}

func NewOffboardingRepository(database *sqlx.DB) *OffboardingRepository {
	return &OffboardingRepository{database: database}
}

// FindAssetsByEmployee 检索指定员工名下当前未报废的在管资产列表。
func (repo *OffboardingRepository) FindAssetsByEmployee(ctx context.Context, employeeName, scopedSite string) ([]model.Asset, error) {
	trimmedName := strings.TrimSpace(employeeName)
	if trimmedName == "" {
		return []model.Asset{}, nil
	}
	whereClause := `WHERE (IsDeleted IS NULL OR IsDeleted = 0)
  AND ISNULL(Status, N'') NOT IN (N'报废', N'Retired')
  AND ISNULL(Owner_Chinese_Name, N'') LIKE @ownerLike`
	queryArgs := []any{sql.Named("ownerLike", "%"+trimmedName+"%")}
	if scopedSite != "" {
		whereClause += " AND Site = @site"
		queryArgs = append(queryArgs, sql.Named("site", scopedSite))
	}

	querySQL := fmt.Sprintf(`SELECT %s FROM dbo.Assets_Master %s ORDER BY SW_No ASC`, assetSelectColumns, whereClause)
	var matchedAssets []model.Asset
	if err := repo.database.SelectContext(ctx, &matchedAssets, querySQL, queryArgs...); err != nil {
		return nil, err
	}
	if matchedAssets == nil {
		matchedAssets = []model.Asset{}
	}
	return matchedAssets, nil
}

// ExecuteOffboardingReturn 在事务中批量执行离职资产退库：置为「闲置/备用」、清空原领用人、写转移流水与审计日志。
// 若调用方为单厂区管理员（scopedSite 非空），强制限定仅可退库本厂区资产。
func (repo *OffboardingRepository) ExecuteOffboardingReturn(ctx context.Context, req *model.OffboardingReturnRequest, scopedSite, operatorName string) (int, error) {
	targetStatus := defaultString(req.TargetStatus, "闲置")
	trimmedSite := strings.TrimSpace(scopedSite)

	dbTx, txErr := repo.database.BeginTxx(ctx, nil)
	if txErr != nil {
		return 0, txErr
	}
	defer func() { _ = dbTx.Rollback() }()

	returnedCount := 0
	for _, rawSwNo := range req.SwNos {
		assetSwNo := strings.TrimSpace(rawSwNo)
		if assetSwNo == "" {
			continue
		}

		selectSQL := `
SELECT ISNULL(Host_Name, N'') AS Host_Name, ISNULL(Owner_Chinese_Name, N'') AS Owner_Chinese_Name, ISNULL(Department, N'') AS Department
FROM dbo.Assets_Master WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)`
		selectArgs := []any{sql.Named("swNo", assetSwNo)}
		if trimmedSite != "" {
			selectSQL += " AND Site = @scopedSite"
			selectArgs = append(selectArgs, sql.Named("scopedSite", trimmedSite))
		}

		var prevInfo struct {
			HostName   string `db:"Host_Name"`
			OwnerName  string `db:"Owner_Chinese_Name"`
			Department string `db:"Department"`
		}
		if err := dbTx.GetContext(ctx, &prevInfo, selectSQL, selectArgs...); err != nil {
			continue
		}

		updateSQL := `
UPDATE dbo.Assets_Master
SET Status = @targetStatus,
    Owner_Chinese_Name = N'',
    UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND (IsDeleted IS NULL OR IsDeleted = 0)`
		updateArgs := []any{
			sql.Named("targetStatus", targetStatus),
			sql.Named("swNo", assetSwNo),
		}
		if trimmedSite != "" {
			updateSQL += " AND Site = @scopedSite"
			updateArgs = append(updateArgs, sql.Named("scopedSite", trimmedSite))
		}
		updateRes, err := dbTx.ExecContext(ctx, updateSQL, updateArgs...)
		if err != nil {
			return 0, err
		}
		if affectedRows, _ := updateRes.RowsAffected(); affectedRows == 0 {
			continue
		}

		_, _ = dbTx.ExecContext(ctx, `
INSERT INTO dbo.Assets_Transfer_Logs (SW_No, Host_Name, From_Owner, From_Dept, From_Date, To_Owner, To_Dept, To_Date, Remark)
VALUES (@swNo, @hostName, @fromOwner, @fromDept, GETDATE(), N'IT库房', N'信息部', GETDATE(), @remark)`,
			sql.Named("swNo", assetSwNo),
			sql.Named("hostName", prevInfo.HostName),
			sql.Named("fromOwner", defaultString(prevInfo.OwnerName, req.EmployeeName)),
			sql.Named("fromDept", prevInfo.Department),
			sql.Named("remark", fmt.Sprintf("员工离职退库（原持有人：%s）%s", req.EmployeeName, req.Remark)),
		)

		_, _ = dbTx.ExecContext(ctx, `
INSERT INTO dbo.Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
VALUES (@swNo, N'离职退库', @details, @operator, GETDATE())`,
			sql.Named("swNo", assetSwNo),
			sql.Named("details", fmt.Sprintf("员工【%s】办理离职退库，状态变更为【%s】，备注：%s", req.EmployeeName, targetStatus, req.Remark)),
			sql.Named("operator", operatorName),
		)
		returnedCount++
	}

	if commitErr := dbTx.Commit(); commitErr != nil {
		return 0, commitErr
	}
	return returnedCount, nil
}

// ==================== 3. 耗材库存仓储 ====================

type ConsumableRepository struct {
	database *sqlx.DB
}

func NewConsumableRepository(database *sqlx.DB) *ConsumableRepository {
	return &ConsumableRepository{database: database}
}

// EnsureSchema 幂等确保耗材主表与出入库流水表存在。
func (repo *ConsumableRepository) EnsureSchema(ctx context.Context) error {
	const ddl = `
IF OBJECT_ID(N'dbo.Consumables') IS NULL
BEGIN
    CREATE TABLE dbo.Consumables (
        Consumable_ID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Consumables PRIMARY KEY,
        Category      NVARCHAR(50)  NOT NULL,
        Name          NVARCHAR(100) NOT NULL,
        Model         NVARCHAR(100) NULL,
        Unit          NVARCHAR(20)  NOT NULL CONSTRAINT DF_Consumables_Unit DEFAULT(N'个'),
        Current_Stock INT           NOT NULL CONSTRAINT DF_Consumables_Current_Stock DEFAULT(0),
        Safe_Stock    INT           NOT NULL CONSTRAINT DF_Consumables_Safe_Stock DEFAULT(5),
        Location      NVARCHAR(100) NULL,
        Unit_Price    DECIMAL(18,2) NULL,
        Supplier      NVARCHAR(100) NULL,
        Remark        NVARCHAR(200) NULL,
        Created_At    DATETIME2     NOT NULL CONSTRAINT DF_Consumables_Created_At DEFAULT(GETDATE()),
        Updated_At    DATETIME2     NOT NULL CONSTRAINT DF_Consumables_Updated_At DEFAULT(GETDATE())
    );
END;
IF OBJECT_ID(N'dbo.Consumables_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.Consumables_Logs (
        Log_ID          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Consumables_Logs PRIMARY KEY,
        Consumable_ID   INT NOT NULL,
        Action_Type     NVARCHAR(20) NOT NULL,
        Quantity        INT NOT NULL,
        Balance_After   INT NOT NULL,
        Recipient_Name  NVARCHAR(50) NULL,
        Department      NVARCHAR(100) NULL,
        Related_SW_No   NVARCHAR(50) NULL,
        Operator        NVARCHAR(50) NOT NULL,
        Log_Time        DATETIME2 NOT NULL CONSTRAINT DF_Consumables_Logs_Log_Time DEFAULT(GETDATE()),
        Remark          NVARCHAR(200) NULL
    );
END;`
	_, err := repo.database.ExecContext(ctx, ddl)
	return err
}

func (repo *ConsumableRepository) List(ctx context.Context, category, search string, lowStockOnly bool) ([]model.ConsumableItem, error) {
	whereClauses := []string{"1=1"}
	queryArgs := []any{}
	if trimmedCat := strings.TrimSpace(category); trimmedCat != "" && trimmedCat != "全部" {
		whereClauses = append(whereClauses, "Category = @cat")
		queryArgs = append(queryArgs, sql.Named("cat", trimmedCat))
	}
	if keyword := strings.TrimSpace(search); keyword != "" {
		whereClauses = append(whereClauses, "(Name LIKE @kw OR ISNULL(Model, N'') LIKE @kw OR ISNULL(Location, N'') LIKE @kw)")
		queryArgs = append(queryArgs, sql.Named("kw", "%"+keyword+"%"))
	}
	if lowStockOnly {
		whereClauses = append(whereClauses, "Current_Stock <= Safe_Stock")
	}

	querySQL := fmt.Sprintf(`
SELECT
    Consumable_ID,
    ISNULL(Category, N'') AS Category,
    ISNULL(Name, N'') AS Name,
    ISNULL(Model, N'') AS Model,
    ISNULL(Unit, N'个') AS Unit,
    Current_Stock,
    Safe_Stock,
    ISNULL(Location, N'') AS Location,
    Unit_Price,
    ISNULL(Supplier, N'') AS Supplier,
    ISNULL(Remark, N'') AS Remark,
    Updated_At
FROM dbo.Consumables
WHERE %s
ORDER BY CASE WHEN Current_Stock <= Safe_Stock THEN 0 ELSE 1 END, Consumable_ID DESC`, strings.Join(whereClauses, " AND "))

	var items []model.ConsumableItem
	if err := repo.database.SelectContext(ctx, &items, querySQL, queryArgs...); err != nil {
		return nil, err
	}
	if items == nil {
		items = []model.ConsumableItem{}
	}
	return items, nil
}

func (repo *ConsumableRepository) Create(ctx context.Context, item *model.ConsumableItem) error {
	const insertSQL = `
INSERT INTO dbo.Consumables (Category, Name, Model, Unit, Current_Stock, Safe_Stock, Location, Unit_Price, Supplier, Remark, Created_At, Updated_At)
VALUES (@cat, @name, @model, @unit, @stock, @safeStock, @loc, @price, @supplier, @remark, GETDATE(), GETDATE())`
	_, err := repo.database.ExecContext(ctx, insertSQL,
		sql.Named("cat", defaultString(item.Category, "办公备件")),
		sql.Named("name", strings.TrimSpace(item.Name)),
		sql.Named("model", item.Model),
		sql.Named("unit", defaultString(item.Unit, "个")),
		sql.Named("stock", item.CurrentStock),
		sql.Named("safeStock", item.SafeStock),
		sql.Named("loc", item.Location),
		sql.Named("price", item.UnitPrice),
		sql.Named("supplier", item.Supplier),
		sql.Named("remark", item.Remark),
	)
	return err
}

// AdjustStock 在事务中扣减或增加库存余额并写入 Consumables_Logs 出入库流水。
func (repo *ConsumableRepository) AdjustStock(ctx context.Context, consumableID int, req *model.ConsumableStockAdjustRequest, operatorName string) (int, error) {
	dbTx, txErr := repo.database.BeginTxx(ctx, nil)
	if txErr != nil {
		return 0, txErr
	}
	defer func() { _ = dbTx.Rollback() }()

	var currentBalance int
	if err := dbTx.GetContext(ctx, &currentBalance,
		`SELECT Current_Stock FROM dbo.Consumables WITH (UPDLOCK, ROWLOCK) WHERE Consumable_ID = @id`,
		sql.Named("id", consumableID),
	); err != nil {
		return 0, errors.New("未找到该耗材品类")
	}

	// 出库/领用/损耗/报废均视为库存扣减；与原 C# ConsumableRepository 保持一致，流水表 Quantity 统一存正数绝对值
	isOutbound := strings.Contains(req.ActionType, "出库") ||
		strings.Contains(req.ActionType, "领用") ||
		strings.Contains(req.ActionType, "损耗") ||
		strings.Contains(req.ActionType, "报废")
	newBalance := currentBalance + req.Quantity
	if isOutbound {
		if currentBalance < req.Quantity {
			return 0, fmt.Errorf("库存不足：当前库存 %d，申请扣减 %d", currentBalance, req.Quantity)
		}
		newBalance = currentBalance - req.Quantity
	}

	if _, err := dbTx.ExecContext(ctx, `
UPDATE dbo.Consumables SET Current_Stock = @balance, Updated_At = GETDATE() WHERE Consumable_ID = @id`,
		sql.Named("balance", newBalance),
		sql.Named("id", consumableID),
	); err != nil {
		return 0, err
	}

	if _, err := dbTx.ExecContext(ctx, `
INSERT INTO dbo.Consumables_Logs (Consumable_ID, Action_Type, Quantity, Balance_After, Recipient_Name, Department, Related_SW_No, Operator, Log_Time, Remark)
VALUES (@id, @action, @qty, @balance, @recipient, @dept, @swNo, @operator, GETDATE(), @remark)`,
		sql.Named("id", consumableID),
		sql.Named("action", req.ActionType),
		sql.Named("qty", req.Quantity),
		sql.Named("balance", newBalance),
		sql.Named("recipient", req.RecipientName),
		sql.Named("dept", req.Department),
		sql.Named("swNo", req.RelatedSwNo),
		sql.Named("operator", operatorName),
		sql.Named("remark", req.Remark),
	); err != nil {
		return 0, err
	}

	if commitErr := dbTx.Commit(); commitErr != nil {
		return 0, commitErr
	}
	return newBalance, nil
}

func (repo *ConsumableRepository) ListLogs(ctx context.Context, limit int) ([]model.ConsumableLog, error) {
	if limit <= 0 || limit > 300 {
		limit = 100
	}
	querySQL := fmt.Sprintf(`
SELECT TOP %d
    l.Log_ID,
    l.Consumable_ID,
    ISNULL(c.Name, N'') AS Consumable_Name,
    ISNULL(l.Action_Type, N'') AS Action_Type,
    l.Quantity,
    l.Balance_After,
    ISNULL(l.Recipient_Name, N'') AS Recipient_Name,
    ISNULL(l.Department, N'') AS Department,
    ISNULL(l.Related_SW_No, N'') AS Related_SW_No,
    ISNULL(l.Operator, N'') AS Operator,
    l.Log_Time,
    ISNULL(l.Remark, N'') AS Remark
FROM dbo.Consumables_Logs l
LEFT JOIN dbo.Consumables c ON l.Consumable_ID = c.Consumable_ID
ORDER BY l.Log_Time DESC, l.Log_ID DESC`, limit)
	var logs []model.ConsumableLog
	if err := repo.database.SelectContext(ctx, &logs, querySQL); err != nil {
		return nil, err
	}
	if logs == nil {
		logs = []model.ConsumableLog{}
	}
	return logs, nil
}

// ==================== 4. ITSM 报修工单仓储 ====================

type WorkOrderRepository struct {
	database *sqlx.DB
}

func NewWorkOrderRepository(database *sqlx.DB) *WorkOrderRepository {
	return &WorkOrderRepository{database: database}
}

// EnsureSchema 幂等确保 ITSM 报修工单表存在。
func (repo *WorkOrderRepository) EnsureSchema(ctx context.Context) error {
	const ddl = `
IF OBJECT_ID(N'dbo.IT_Troubleshooting_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.IT_Troubleshooting_Logs (
        Ticket_ID      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_IT_Troubleshooting_Logs PRIMARY KEY,
        SW_No          NVARCHAR(100) NULL,
        Repair_Date    DATETIME2     NOT NULL CONSTRAINT DF_IT_Trouble_RepairDate DEFAULT(GETDATE()),
        Requester      NVARCHAR(100) NOT NULL,
        Issue_Category NVARCHAR(50)  NOT NULL,
        Symptom        NVARCHAR(MAX) NOT NULL,
        Is_Resolved    BIT           NOT NULL CONSTRAINT DF_IT_Trouble_IsResolved DEFAULT(0),
        Solution       NVARCHAR(MAX) NULL,
        Keywords       NVARCHAR(200) NULL,
        Handler        NVARCHAR(100) NULL
    );
END;`
	_, err := repo.database.ExecContext(ctx, ddl)
	return err
}

func (repo *WorkOrderRepository) List(ctx context.Context, statusFilter, category, search string) ([]model.WorkOrderTicket, error) {
	whereClauses := []string{"1=1"}
	queryArgs := []any{}

	if statusFilter == "open" {
		whereClauses = append(whereClauses, "ISNULL(Is_Resolved, 0) = 0")
	} else if statusFilter == "resolved" {
		whereClauses = append(whereClauses, "Is_Resolved = 1")
	}
	if trimmedCat := strings.TrimSpace(category); trimmedCat != "" && trimmedCat != "全部" {
		whereClauses = append(whereClauses, "Issue_Category = @cat")
		queryArgs = append(queryArgs, sql.Named("cat", trimmedCat))
	}
	if keyword := strings.TrimSpace(search); keyword != "" {
		whereClauses = append(whereClauses, "(ISNULL(SW_No, N'') LIKE @kw OR Requester LIKE @kw OR Symptom LIKE @kw OR ISNULL(Solution, N'') LIKE @kw OR ISNULL(Keywords, N'') LIKE @kw)")
		queryArgs = append(queryArgs, sql.Named("kw", "%"+keyword+"%"))
	}

	querySQL := fmt.Sprintf(`
SELECT TOP 300
    Ticket_ID,
    ISNULL(SW_No, N'') AS SW_No,
    Repair_Date,
    ISNULL(Requester, N'') AS Requester,
    ISNULL(Issue_Category, N'其他') AS Issue_Category,
    ISNULL(Symptom, N'') AS Symptom,
    ISNULL(Is_Resolved, 0) AS Is_Resolved,
    ISNULL(Solution, N'') AS Solution,
    ISNULL(Keywords, N'') AS Keywords,
    ISNULL(Handler, N'') AS Handler
FROM dbo.IT_Troubleshooting_Logs
WHERE %s
ORDER BY ISNULL(Is_Resolved, 0) ASC, Repair_Date DESC, Ticket_ID DESC`, strings.Join(whereClauses, " AND "))

	var tickets []model.WorkOrderTicket
	if err := repo.database.SelectContext(ctx, &tickets, querySQL, queryArgs...); err != nil {
		return nil, err
	}
	if tickets == nil {
		tickets = []model.WorkOrderTicket{}
	}
	return tickets, nil
}

// Create 在事务中登记报修工单；若关联了资产编号且工单未解决，自动将资产状态联动置为「维修中」。
func (repo *WorkOrderRepository) Create(ctx context.Context, req *model.WorkOrderCreateRequest, handlerName string) error {
	dbTx, txErr := repo.database.BeginTxx(ctx, nil)
	if txErr != nil {
		return txErr
	}
	defer func() { _ = dbTx.Rollback() }()

	trimmedSwNo := strings.TrimSpace(req.SwNo)
	var swNoParam any = nil
	if trimmedSwNo != "" {
		swNoParam = trimmedSwNo
	}

	resolvedBit := 0
	if req.IsResolved {
		resolvedBit = 1
	}

	if _, err := dbTx.ExecContext(ctx, `
INSERT INTO dbo.IT_Troubleshooting_Logs
    (SW_No, Repair_Date, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords, Handler)
VALUES
    (@swNo, GETDATE(), @requester, @category, @symptom, @resolved, @solution, @keywords, @handler)`,
		sql.Named("swNo", swNoParam),
		sql.Named("requester", strings.TrimSpace(req.Requester)),
		sql.Named("category", strings.TrimSpace(req.IssueCategory)),
		sql.Named("symptom", strings.TrimSpace(req.Symptom)),
		sql.Named("resolved", resolvedBit),
		sql.Named("solution", req.Solution),
		sql.Named("keywords", req.Keywords),
		sql.Named("handler", handlerName),
	); err != nil {
		return err
	}

	// 未解决工单联动资产状态为「维修中」
	if trimmedSwNo != "" && !req.IsResolved {
		_, _ = dbTx.ExecContext(ctx, `
UPDATE dbo.Assets_Master
SET Status = N'维修中', UpdatedAt = GETDATE()
WHERE SW_No = @swNo
  AND (IsDeleted IS NULL OR IsDeleted = 0)
  AND Status IN (N'在用', N'闲置', N'备用', N'借出')`, sql.Named("swNo", trimmedSwNo))

		_, _ = dbTx.ExecContext(ctx, `
INSERT INTO dbo.Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
VALUES (@swNo, N'设备维修', @details, @operator, GETDATE())`,
			sql.Named("swNo", trimmedSwNo),
			sql.Named("details", fmt.Sprintf("登记报修工单（%s）：%s", req.IssueCategory, req.Symptom)),
			sql.Named("operator", handlerName),
		)
	}

	return dbTx.Commit()
}

// Resolve 办结工单并可选将关联资产状态恢复为「在用/备用」。
func (repo *WorkOrderRepository) Resolve(ctx context.Context, ticketID int, req *model.WorkOrderResolveRequest, handlerName string) error {
	dbTx, txErr := repo.database.BeginTxx(ctx, nil)
	if txErr != nil {
		return txErr
	}
	defer func() { _ = dbTx.Rollback() }()

	var linkedSwNo string
	_ = dbTx.GetContext(ctx, &linkedSwNo, `SELECT ISNULL(SW_No, N'') FROM dbo.IT_Troubleshooting_Logs WHERE Ticket_ID = @id`, sql.Named("id", ticketID))

	if _, err := dbTx.ExecContext(ctx, `
UPDATE dbo.IT_Troubleshooting_Logs
SET Is_Resolved = 1, Solution = @solution, Handler = @handler
WHERE Ticket_ID = @id`,
		sql.Named("solution", strings.TrimSpace(req.Solution)),
		sql.Named("handler", handlerName),
		sql.Named("id", ticketID),
	); err != nil {
		return err
	}

	restoreStatus := strings.TrimSpace(req.RestoreAssetStatus)
	if linkedSwNo != "" && (restoreStatus == "在用" || restoreStatus == "备用" || restoreStatus == "闲置") {
		_, _ = dbTx.ExecContext(ctx, `
UPDATE dbo.Assets_Master
SET Status = @restoreStatus, UpdatedAt = GETDATE()
WHERE SW_No = @swNo AND Status = N'维修中' AND (IsDeleted IS NULL OR IsDeleted = 0)`,
			sql.Named("restoreStatus", restoreStatus),
			sql.Named("swNo", linkedSwNo),
		)
		_, _ = dbTx.ExecContext(ctx, `
INSERT INTO dbo.Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
VALUES (@swNo, N'维修办结', @details, @operator, GETDATE())`,
			sql.Named("swNo", linkedSwNo),
			sql.Named("details", fmt.Sprintf("工单 #%d 已解决（%s），资产状态恢复为【%s】", ticketID, req.Solution, restoreStatus)),
			sql.Named("operator", handlerName),
		)
	}

	return dbTx.Commit()
}
