// 本文件包含 Phase 2 知识库、运维监控、交叉透视、月度趋势与状态治理（FSM）仓储实现。
package repository

import (
	"context"
	"database/sql"
	"encoding/json"
	"errors"
	"fmt"
	"sort"
	"strconv"
	"strings"
	"time"

	"github.com/jmoiron/sqlx"

	"itassetmanager-web/internal/model"
)

// ==================== 5. IT 运维知识库仓储 ====================

type KnowledgeRepository struct {
	database *sqlx.DB
}

func NewKnowledgeRepository(database *sqlx.DB) *KnowledgeRepository {
	return &KnowledgeRepository{database: database}
}

func (repo *KnowledgeRepository) EnsureSchema(ctx context.Context) error {
	const ddl = `
IF OBJECT_ID(N'dbo.IT_Knowledge_Articles') IS NULL
BEGIN
    CREATE TABLE dbo.IT_Knowledge_Articles (
        Article_ID         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_IT_Knowledge_Articles PRIMARY KEY,
        Article_Code       NVARCHAR(50)  NOT NULL,
        Title              NVARCHAR(200) NOT NULL,
        Category           NVARCHAR(50)  NOT NULL,
        Target_Environment NVARCHAR(100) NULL,
        Keywords           NVARCHAR(300) NULL,
        Summary            NVARCHAR(500) NULL,
        Steps_Json         NVARCHAR(MAX) NOT NULL,
        View_Count         INT           NOT NULL CONSTRAINT DF_IT_KA_View DEFAULT(0),
        Author             NVARCHAR(50)  NOT NULL,
        Created_At         DATETIME2     NOT NULL CONSTRAINT DF_IT_KA_Created DEFAULT(GETDATE()),
        Updated_At         DATETIME2     NOT NULL CONSTRAINT DF_IT_KA_Updated DEFAULT(GETDATE())
    );
END;`
	_, err := repo.database.ExecContext(ctx, ddl)
	return err
}

func (repo *KnowledgeRepository) List(ctx context.Context, category, keyword string) ([]model.KnowledgeArticle, error) {
	_ = repo.EnsureSchema(ctx)
	whereClauses := []string{"1=1"}
	queryArgs := []any{}
	if trimmedCat := strings.TrimSpace(category); trimmedCat != "" && trimmedCat != "全部" {
		whereClauses = append(whereClauses, "Category = @cat")
		queryArgs = append(queryArgs, sql.Named("cat", trimmedCat))
	}
	if kw := strings.TrimSpace(keyword); kw != "" {
		whereClauses = append(whereClauses, "(Title LIKE @kw OR ISNULL(Keywords, N'') LIKE @kw OR ISNULL(Summary, N'') LIKE @kw)")
		queryArgs = append(queryArgs, sql.Named("kw", "%"+kw+"%"))
	}

	querySQL := fmt.Sprintf(`
SELECT
    Article_ID,
    ISNULL(Article_Code, N'') AS Article_Code,
    ISNULL(Title, N'') AS Title,
    ISNULL(Category, N'') AS Category,
    ISNULL(Target_Environment, N'') AS Target_Environment,
    ISNULL(Keywords, N'') AS Keywords,
    ISNULL(Summary, N'') AS Summary,
    ISNULL(Steps_Json, N'[]') AS Steps_Json,
    View_Count,
    ISNULL(Author, N'') AS Author,
    Created_At,
    Updated_At
FROM dbo.IT_Knowledge_Articles
WHERE %s
ORDER BY Updated_At DESC, Article_ID DESC`, strings.Join(whereClauses, " AND "))

	var articles []model.KnowledgeArticle
	if err := repo.database.SelectContext(ctx, &articles, querySQL, queryArgs...); err != nil {
		return nil, err
	}
	if articles == nil {
		articles = []model.KnowledgeArticle{}
	}
	for index := range articles {
		articles[index].Steps = parseKnowledgeSteps(articles[index].StepsJSON)
	}
	return articles, nil
}

func (repo *KnowledgeRepository) IncrementViewCount(ctx context.Context, articleID int) {
	_, _ = repo.database.ExecContext(ctx, `UPDATE dbo.IT_Knowledge_Articles SET View_Count = View_Count + 1 WHERE Article_ID = @id`, sql.Named("id", articleID))
}

func (repo *KnowledgeRepository) Save(ctx context.Context, article *model.KnowledgeArticle, authorName string) error {
	_ = repo.EnsureSchema(ctx)
	stepsBytes, _ := json.Marshal(article.Steps)
	if len(article.Steps) == 0 {
		stepsBytes = []byte("[]")
	}

	if article.ArticleID > 0 {
		_, err := repo.database.ExecContext(ctx, `
UPDATE dbo.IT_Knowledge_Articles
SET Title = @title, Category = @cat, Target_Environment = @env, Keywords = @kw,
    Summary = @summary, Steps_Json = @steps, Updated_At = GETDATE()
WHERE Article_ID = @id`,
			sql.Named("title", strings.TrimSpace(article.Title)),
			sql.Named("cat", defaultString(article.Category, "通用排障")),
			sql.Named("env", article.TargetEnvironment),
			sql.Named("kw", article.Keywords),
			sql.Named("summary", article.Summary),
			sql.Named("steps", string(stepsBytes)),
			sql.Named("id", article.ArticleID),
		)
		return err
	}

	articleCode := defaultString(article.ArticleCode, fmt.Sprintf("KB-%s", time.Now().Format("20060102-150405")))
	_, err := repo.database.ExecContext(ctx, `
INSERT INTO dbo.IT_Knowledge_Articles (Article_Code, Title, Category, Target_Environment, Keywords, Summary, Steps_Json, Author, Created_At, Updated_At)
VALUES (@code, @title, @cat, @env, @kw, @summary, @steps, @author, GETDATE(), GETDATE())`,
		sql.Named("code", articleCode),
		sql.Named("title", strings.TrimSpace(article.Title)),
		sql.Named("cat", defaultString(article.Category, "通用排障")),
		sql.Named("env", article.TargetEnvironment),
		sql.Named("kw", article.Keywords),
		sql.Named("summary", article.Summary),
		sql.Named("steps", string(stepsBytes)),
		sql.Named("author", authorName),
	)
	return err
}

func (repo *KnowledgeRepository) Delete(ctx context.Context, articleID int) error {
	_, err := repo.database.ExecContext(ctx, `DELETE FROM dbo.IT_Knowledge_Articles WHERE Article_ID = @id`, sql.Named("id", articleID))
	return err
}

func parseKnowledgeSteps(rawJSON string) []model.KnowledgeStep {
	var parsed []model.KnowledgeStep
	if err := json.Unmarshal([]byte(rawJSON), &parsed); err != nil || parsed == nil {
		return []model.KnowledgeStep{}
	}
	return parsed
}

// ==================== 6. 运维监控与导航仓储 ====================

type OpsMonitorRepository struct {
	database *sqlx.DB
}

func NewOpsMonitorRepository(database *sqlx.DB) *OpsMonitorRepository {
	return &OpsMonitorRepository{database: database}
}

func (repo *OpsMonitorRepository) EnsureSchema(ctx context.Context) error {
	const ddl = `
IF OBJECT_ID(N'dbo.Ops_Navigation_Items') IS NULL
BEGIN
    CREATE TABLE dbo.Ops_Navigation_Items (
        Nav_ID INT IDENTITY(1,1) PRIMARY KEY,
        Category NVARCHAR(50) NOT NULL DEFAULT N'网络设备',
        Title NVARCHAR(100) NOT NULL,
        Url NVARCHAR(500) NULL,
        Ip_Address NVARCHAR(100) NULL,
        Username NVARCHAR(100) NULL,
        Password NVARCHAR(200) NULL,
        Description NVARCHAR(500) NULL,
        Is_Pinned INT NOT NULL DEFAULT 0,
        Sort_Order INT NOT NULL DEFAULT 0,
        Net_Status NVARCHAR(20) NULL DEFAULT N'未知',
        Ping_Latency INT NULL,
        Last_Check_Time DATETIME NULL,
        Total_Checks INT NOT NULL DEFAULT 0,
        Success_Checks INT NOT NULL DEFAULT 0,
        Offline_Start_Time DATETIME NULL,
        Total_Downtime_Seconds BIGINT NOT NULL DEFAULT 0,
        Outage_Count INT NOT NULL DEFAULT 0,
        Last_Error_Reason NVARCHAR(500) NULL,
        Created_At DATETIME NOT NULL DEFAULT GETDATE(),
        Created_By NVARCHAR(50) NULL,
        UpdatedAt DATETIME NULL,
        IsDeleted INT NOT NULL DEFAULT 0
    );
END;`
	_, err := repo.database.ExecContext(ctx, ddl)
	return err
}

func (repo *OpsMonitorRepository) List(ctx context.Context) ([]model.OpsNavItem, error) {
	_ = repo.EnsureSchema(ctx)
	const querySQL = `
SELECT
    Nav_ID,
    ISNULL(Category, N'业务系统') AS Category,
    ISNULL(Title, N'') AS Title,
    ISNULL(Url, N'') AS Url,
    ISNULL(Ip_Address, N'') AS Ip_Address,
    ISNULL(Username, N'') AS Username,
    ISNULL(Description, N'') AS Description,
    CAST(ISNULL(Is_Pinned, 0) AS BIT) AS Is_Pinned,
    ISNULL(Net_Status, N'未知') AS Net_Status,
    Ping_Latency,
    Last_Check_Time,
    ISNULL(Total_Checks, 0) AS Total_Checks,
    ISNULL(Success_Checks, 0) AS Success_Checks,
    ISNULL(Outage_Count, 0) AS Outage_Count,
    ISNULL(Last_Error_Reason, N'') AS Last_Error_Reason
FROM dbo.Ops_Navigation_Items
WHERE ISNULL(IsDeleted, 0) = 0
ORDER BY Is_Pinned DESC, Sort_Order ASC, Nav_ID DESC`
	var items []model.OpsNavItem
	if err := repo.database.SelectContext(ctx, &items, querySQL); err != nil {
		return nil, err
	}
	if items == nil {
		items = []model.OpsNavItem{}
	}
	for index := range items {
		if items[index].TotalChecks > 0 {
			items[index].AvailabilityPercent = float64(items[index].SuccessChecks) * 100.0 / float64(items[index].TotalChecks)
		} else {
			items[index].AvailabilityPercent = 100.0
		}
	}
	return items, nil
}

func (repo *OpsMonitorRepository) Save(ctx context.Context, item *model.OpsNavItem, operatorName string) error {
	_ = repo.EnsureSchema(ctx)
	pinnedVal := 0
	if item.IsPinned {
		pinnedVal = 1
	}
	if item.NavID > 0 {
		_, err := repo.database.ExecContext(ctx, `
UPDATE dbo.Ops_Navigation_Items
SET Category = @cat, Title = @title, Url = @url, Ip_Address = @ip,
    Username = @user, Description = @desc, Is_Pinned = @pinned, UpdatedAt = GETDATE()
WHERE Nav_ID = @id`,
			sql.Named("cat", defaultString(item.Category, "业务系统")),
			sql.Named("title", strings.TrimSpace(item.Title)),
			sql.Named("url", item.URL),
			sql.Named("ip", item.IPAddress),
			sql.Named("user", item.Username),
			sql.Named("desc", item.Description),
			sql.Named("pinned", pinnedVal),
			sql.Named("id", item.NavID),
		)
		return err
	}
	_, err := repo.database.ExecContext(ctx, `
INSERT INTO dbo.Ops_Navigation_Items (Category, Title, Url, Ip_Address, Username, Description, Is_Pinned, Created_By, Created_At, IsDeleted)
VALUES (@cat, @title, @url, @ip, @user, @desc, @pinned, @op, GETDATE(), 0)`,
		sql.Named("cat", defaultString(item.Category, "业务系统")),
		sql.Named("title", strings.TrimSpace(item.Title)),
		sql.Named("url", item.URL),
		sql.Named("ip", item.IPAddress),
		sql.Named("user", item.Username),
		sql.Named("desc", item.Description),
		sql.Named("pinned", pinnedVal),
		sql.Named("op", operatorName),
	)
	return err
}

func (repo *OpsMonitorRepository) Delete(ctx context.Context, navID int) error {
	_, err := repo.database.ExecContext(ctx, `UPDATE dbo.Ops_Navigation_Items SET IsDeleted = 1, UpdatedAt = GETDATE() WHERE Nav_ID = @id`, sql.Named("id", navID))
	return err
}

func (repo *OpsMonitorRepository) RecordProbeResult(ctx context.Context, navID int, isOnline bool, latencyMs *int, errorReason string) error {
	netStatus := "离线"
	successInc := 0
	outageInc := 1
	if isOnline {
		netStatus = "在线"
		successInc = 1
		outageInc = 0
		errorReason = ""
	}
	_, err := repo.database.ExecContext(ctx, `
UPDATE dbo.Ops_Navigation_Items
SET Net_Status = @status,
    Ping_Latency = @latency,
    Last_Check_Time = GETDATE(),
    Total_Checks = ISNULL(Total_Checks, 0) + 1,
    Success_Checks = ISNULL(Success_Checks, 0) + @succInc,
    Outage_Count = ISNULL(Outage_Count, 0) + @outageInc,
    Last_Error_Reason = @errReason
WHERE Nav_ID = @id`,
		sql.Named("status", netStatus),
		sql.Named("latency", latencyMs),
		sql.Named("succInc", successInc),
		sql.Named("outageInc", outageInc),
		sql.Named("errReason", errorReason),
		sql.Named("id", navID),
	)
	return err
}

// ==================== 7. 交叉透视与月度趋势仓储 ====================

type AnalyticsRepository struct {
	database *sqlx.DB
}

func NewAnalyticsRepository(database *sqlx.DB) *AnalyticsRepository {
	return &AnalyticsRepository{database: database}
}

// EnsureSchema 幂等确保月度资产趋势归档表存在。
func (repo *AnalyticsRepository) EnsureSchema(ctx context.Context) error {
	const ddl = `
IF OBJECT_ID(N'dbo.Asset_Monthly_Snapshots') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Monthly_Snapshots (
        Snapshot_ID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Monthly_Snapshots PRIMARY KEY,
        Snapshot_Month  NVARCHAR(7) NOT NULL,
        Total_Count     INT NOT NULL,
        In_Use_Count    INT NOT NULL,
        Idle_Count      INT NOT NULL,
        Retired_Count   INT NOT NULL,
        Total_Buy_Price DECIMAL(18,2) NOT NULL,
        Total_Net_Value DECIMAL(18,2) NOT NULL,
        Win11_Count     INT NOT NULL DEFAULT(0),
        Win10_Count     INT NOT NULL DEFAULT(0),
        Legacy_OS_Count INT NOT NULL DEFAULT(0),
        Created_At      DATETIME2 NOT NULL CONSTRAINT DF_Snapshots_Time DEFAULT(GETDATE()),
        Operator        NVARCHAR(50) NOT NULL
    );
    CREATE UNIQUE INDEX IX_Snapshots_Month ON dbo.Asset_Monthly_Snapshots(Snapshot_Month);
END;`
	_, err := repo.database.ExecContext(ctx, ddl)
	return err
}

// AllowedPivotDimensions 定义透视表允许分组的白名单字段，防止非法列名拼接。
var AllowedPivotDimensions = map[string]string{
	"site":        "ISNULL(NULLIF(Site, N''), N'未分配')",
	"department":  "ISNULL(NULLIF(Department, N''), N'未分配')",
	"deviceType":  "ISNULL(NULLIF(Device_Type, N''), N'未分类')",
	"status":      "ISNULL(NULLIF(Status, N''), N'未知')",
	"brand":       "ISNULL(NULLIF(Brand, N''), N'未知品牌')",
	"networkMode": "ISNULL(NULLIF(Network_Mode, N''), N'办公网在线')",
}

// BuildPivotMatrix 将平铺的 (RowKey, ColKey, Value) 聚合行组装为标准二维透视矩阵（纯函数，便于单元测试）。
type PivotCell struct {
	RowKey string  `db:"RowKey"`
	ColKey string  `db:"ColKey"`
	Value  float64 `db:"MetricVal"`
}

func BuildPivotMatrix(rowDim, colDim, metric string, cells []PivotCell) *model.PivotTableResult {
	colSet := make(map[string]bool)
	rowMap := make(map[string]map[string]float64)
	rowTotals := make(map[string]float64)
	colTotals := make(map[string]float64)
	grandTotal := 0.0

	for _, cell := range cells {
		colSet[cell.ColKey] = true
		if _, exists := rowMap[cell.RowKey]; !exists {
			rowMap[cell.RowKey] = make(map[string]float64)
		}
		rowMap[cell.RowKey][cell.ColKey] += cell.Value
		rowTotals[cell.RowKey] += cell.Value
		colTotals[cell.ColKey] += cell.Value
		grandTotal += cell.Value
	}

	columns := make([]string, 0, len(colSet))
	for colKey := range colSet {
		columns = append(columns, colKey)
	}
	sort.Strings(columns)

	rows := make([]model.PivotRow, 0, len(rowMap))
	for rowKey, valMap := range rowMap {
		rows = append(rows, model.PivotRow{
			RowKey: rowKey,
			Values: valMap,
			Total:  rowTotals[rowKey],
		})
	}
	sort.Slice(rows, func(i, j int) bool {
		if rows[i].Total == rows[j].Total {
			return rows[i].RowKey < rows[j].RowKey
		}
		return rows[i].Total > rows[j].Total
	})

	return &model.PivotTableResult{
		RowDimension: rowDim,
		ColDimension: colDim,
		Metric:       metric,
		Columns:      columns,
		Rows:         rows,
		ColTotals:    colTotals,
		GrandTotal:   grandTotal,
	}
}

func (repo *AnalyticsRepository) QueryPivot(ctx context.Context, rowDim, colDim, metric, scopedSite string) (*model.PivotTableResult, error) {
	rowExpr, rowOk := AllowedPivotDimensions[rowDim]
	colExpr, colOk := AllowedPivotDimensions[colDim]
	if !rowOk || !colOk {
		return nil, errors.New("不支持的透视维度")
	}

	metricExpr := "CAST(COUNT(1) AS FLOAT)"
	if metric == "buyPrice" {
		metricExpr = "CAST(ISNULL(SUM(ISNULL(Buy_Price, 0)), 0) AS FLOAT)"
	} else {
		metric = "count"
	}

	whereClause := "WHERE (IsDeleted IS NULL OR IsDeleted = 0)"
	var queryArgs []any
	if scopedSite != "" {
		whereClause += " AND Site = @site"
		queryArgs = append(queryArgs, sql.Named("site", scopedSite))
	}

	querySQL := fmt.Sprintf(`
SELECT
    %s AS RowKey,
    %s AS ColKey,
    %s AS MetricVal
FROM dbo.Assets_Master
%s
GROUP BY %s, %s`, rowExpr, colExpr, metricExpr, whereClause, rowExpr, colExpr)

	var cells []PivotCell
	if err := repo.database.SelectContext(ctx, &cells, querySQL, queryArgs...); err != nil {
		return nil, err
	}
	return BuildPivotMatrix(rowDim, colDim, metric, cells), nil
}

func (repo *AnalyticsRepository) ListMonthlySnapshots(ctx context.Context) ([]model.MonthlySnapshot, error) {
	const querySQL = `
SELECT
    Snapshot_ID,
    ISNULL(Snapshot_Month, N'') AS Snapshot_Month,
    Total_Count,
    In_Use_Count,
    Idle_Count,
    Retired_Count,
    CAST(Total_Buy_Price AS FLOAT) AS Total_Buy_Price,
    CAST(Total_Net_Value AS FLOAT) AS Total_Net_Value,
    Win11_Count,
    Win10_Count,
    Legacy_OS_Count,
    Created_At,
    ISNULL(Operator, N'') AS Operator
FROM dbo.Asset_Monthly_Snapshots
ORDER BY Snapshot_Month ASC`
	var list []model.MonthlySnapshot
	if err := repo.database.SelectContext(ctx, &list, querySQL); err != nil {
		return nil, err
	}
	if list == nil {
		list = []model.MonthlySnapshot{}
	}
	return list, nil
}

// CaptureCurrentMonthSnapshot 实时聚合当前台账并幂等覆盖本月快照（同一月份重复点击不会报错）。
func (repo *AnalyticsRepository) CaptureCurrentMonthSnapshot(ctx context.Context, operatorName string) (string, error) {
	monthKey := time.Now().Format("2006-01")
	const statsSQL = `
SELECT
    COUNT(1) AS Total_Count,
    ISNULL(SUM(CASE WHEN Status IN (N'在用', N'In Use') THEN 1 ELSE 0 END), 0) AS In_Use_Count,
    ISNULL(SUM(CASE WHEN Status IN (N'闲置', N'备用', N'In Stock', N'Spare') THEN 1 ELSE 0 END), 0) AS Idle_Count,
    ISNULL(SUM(CASE WHEN Status IN (N'报废', N'Retired') THEN 1 ELSE 0 END), 0) AS Retired_Count,
    CAST(ISNULL(SUM(ISNULL(Buy_Price, 0)), 0) AS FLOAT) AS Total_Buy_Price,
    ISNULL(SUM(CASE WHEN ISNULL(OS, N'') LIKE N'%11%' THEN 1 ELSE 0 END), 0) AS Win11_Count,
    ISNULL(SUM(CASE WHEN ISNULL(OS, N'') LIKE N'%10%' THEN 1 ELSE 0 END), 0) AS Win10_Count,
    ISNULL(SUM(CASE WHEN ISNULL(OS, N'') <> N'' AND OS NOT LIKE N'%11%' AND OS NOT LIKE N'%10%' THEN 1 ELSE 0 END), 0) AS Legacy_OS_Count
FROM dbo.Assets_Master
WHERE (IsDeleted IS NULL OR IsDeleted = 0)`

	var stats struct {
		TotalCount    int     `db:"Total_Count"`
		InUseCount    int     `db:"In_Use_Count"`
		IdleCount     int     `db:"Idle_Count"`
		RetiredCount  int     `db:"Retired_Count"`
		TotalBuyPrice float64 `db:"Total_Buy_Price"`
		Win11Count    int     `db:"Win11_Count"`
		Win10Count    int     `db:"Win10_Count"`
		LegacyOSCount int     `db:"Legacy_OS_Count"`
	}
	if err := repo.database.GetContext(ctx, &stats, statsSQL); err != nil {
		return "", err
	}
	// 估算净值（简化按原值 60% 兜底，若有实际折旧计算可扩展）
	estimatedNetValue := stats.TotalBuyPrice * 0.6

	const upsertSQL = `
IF EXISTS (SELECT 1 FROM dbo.Asset_Monthly_Snapshots WHERE Snapshot_Month = @month)
BEGIN
    UPDATE dbo.Asset_Monthly_Snapshots
    SET Total_Count = @total, In_Use_Count = @inUse, Idle_Count = @idle, Retired_Count = @retired,
        Total_Buy_Price = @buyPrice, Total_Net_Value = @netVal,
        Win11_Count = @win11, Win10_Count = @win10, Legacy_OS_Count = @legacy,
        Created_At = GETDATE(), Operator = @op
    WHERE Snapshot_Month = @month
END
ELSE
BEGIN
    INSERT INTO dbo.Asset_Monthly_Snapshots
        (Snapshot_Month, Total_Count, In_Use_Count, Idle_Count, Retired_Count, Total_Buy_Price, Total_Net_Value, Win11_Count, Win10_Count, Legacy_OS_Count, Created_At, Operator)
    VALUES
        (@month, @total, @inUse, @idle, @retired, @buyPrice, @netVal, @win11, @win10, @legacy, GETDATE(), @op)
END`
	_, err := repo.database.ExecContext(ctx, upsertSQL,
		sql.Named("month", monthKey),
		sql.Named("total", stats.TotalCount),
		sql.Named("inUse", stats.InUseCount),
		sql.Named("idle", stats.IdleCount),
		sql.Named("retired", stats.RetiredCount),
		sql.Named("buyPrice", stats.TotalBuyPrice),
		sql.Named("netVal", estimatedNetValue),
		sql.Named("win11", stats.Win11Count),
		sql.Named("win10", stats.Win10Count),
		sql.Named("legacy", stats.LegacyOSCount),
		sql.Named("op", operatorName),
	)
	return monthKey, err
}

// ==================== 8. 状态治理（FSM）仓储 ====================

type StatusGovernanceRepository struct {
	database *sqlx.DB
}

func NewStatusGovernanceRepository(database *sqlx.DB) *StatusGovernanceRepository {
	return &StatusGovernanceRepository{database: database}
}

// EnsureSchema 幂等确保状态治理策略表、建议池、审计流水表及默认策略种子存在。
func (repo *StatusGovernanceRepository) EnsureSchema(ctx context.Context) error {
	const ddl = `
IF OBJECT_ID(N'dbo.Asset_Status_Policies') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Status_Policies (
        Policy_Key   NVARCHAR(50)  NOT NULL CONSTRAINT PK_Asset_Status_Policies PRIMARY KEY,
        Policy_Value NVARCHAR(200) NOT NULL,
        Description  NVARCHAR(200) NULL,
        Updated_At   DATETIME2     NOT NULL CONSTRAINT DF_Asset_Status_Policies_Updated_At DEFAULT(GETDATE())
    );
    INSERT INTO dbo.Asset_Status_Policies (Policy_Key, Policy_Value, Description) VALUES
        (N'ZombieDaysThreshold', N'90', N'办公网在线设备连续无心跳判定为僵尸/闲置天数阈值'),
        (N'OverdueLoanGraceDays', N'7', N'借出设备超出预计归还日的宽限预警天数'),
        (N'EnableZeroTouchActivation', N'1', N'是否开启闲置/备用机联网通电自愈激活为在用'),
        (N'AutoAssignLoggedInUser', N'1', N'通电自愈激活时是否自动将检测到的活动域账号设置为使用人'),
        (N'EnableZombieSuggestion', N'1', N'是否开启失联超期设备生成智能建议审核池'),
        (N'EnableRepairClosureSync', N'1', N'是否开启服务台工单办结时自动将维修中资产恢复为备用/在用'),
        (N'EnableRogueRetiredAlert', N'1', N'是否开启已报废资产非法复活连网最高级安全拦截与警报');
END;
IF OBJECT_ID(N'dbo.Asset_Status_Recommendations') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Status_Recommendations (
        Recommendation_Id  INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Status_Recommendations PRIMARY KEY,
        SW_No              NVARCHAR(50)  NOT NULL,
        Asset_Name         NVARCHAR(100) NULL,
        Device_Type        NVARCHAR(50)  NULL,
        Brand              NVARCHAR(50)  NULL,
        Model              NVARCHAR(100) NULL,
        Current_Status     NVARCHAR(50)  NOT NULL,
        Recommended_Status NVARCHAR(50)  NOT NULL,
        Trigger_Type       NVARCHAR(50)  NOT NULL,
        Reason             NVARCHAR(500) NOT NULL,
        Risk_Level         NVARCHAR(20)  NOT NULL CONSTRAINT DF_Asset_Status_Recs_Risk DEFAULT(N'中风险'),
        Confidence         INT           NOT NULL CONSTRAINT DF_Asset_Status_Recs_Confidence DEFAULT(90),
        Days_Inactive      INT           NOT NULL CONSTRAINT DF_Asset_Status_Recs_Days DEFAULT(0),
        Department         NVARCHAR(100) NULL,
        Owner_Name         NVARCHAR(100) NULL,
        IP_Address         NVARCHAR(50)  NULL,
        Last_Seen_Date     DATETIME2     NULL,
        Review_Status      NVARCHAR(20)  NOT NULL CONSTRAINT DF_Asset_Status_Recs_Status DEFAULT(N'待审核'),
        Created_At         DATETIME2     NOT NULL CONSTRAINT DF_Asset_Status_Recs_Created DEFAULT(GETDATE()),
        Processed_At       DATETIME2     NULL,
        Processed_By       NVARCHAR(50)  NULL
    );
END;
IF OBJECT_ID(N'dbo.Asset_Status_Audit_Logs') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Status_Audit_Logs (
        Log_Id       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Status_Audit_Logs PRIMARY KEY,
        SW_No        NVARCHAR(50)  NOT NULL,
        Old_Status   NVARCHAR(50)  NOT NULL,
        New_Status   NVARCHAR(50)  NOT NULL,
        Trigger_Type NVARCHAR(50)  NOT NULL,
        Reason       NVARCHAR(500) NOT NULL,
        Confidence   INT           NOT NULL CONSTRAINT DF_Asset_Status_Logs_Confidence DEFAULT(100),
        Operator     NVARCHAR(50)  NOT NULL CONSTRAINT DF_Asset_Status_Logs_Op DEFAULT(N'系统状态引擎'),
        Details      NVARCHAR(1000) NULL,
        Created_At   DATETIME2     NOT NULL CONSTRAINT DF_Asset_Status_Logs_Created DEFAULT(GETDATE())
    );
END;
IF OBJECT_ID(N'dbo.Asset_Status_Policy_Audit') IS NULL
BEGIN
    CREATE TABLE dbo.Asset_Status_Policy_Audit (
        Audit_Id   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Asset_Status_Policy_Audit PRIMARY KEY,
        Policy_Key NVARCHAR(50)  NOT NULL,
        Old_Value  NVARCHAR(200) NULL,
        New_Value  NVARCHAR(200) NOT NULL,
        Changed_By NVARCHAR(50)  NOT NULL CONSTRAINT DF_Status_Policy_Audit_By DEFAULT(N'系统'),
        Changed_At DATETIME2     NOT NULL CONSTRAINT DF_Status_Policy_Audit_At DEFAULT(GETDATE())
    );
END;`
	_, err := repo.database.ExecContext(ctx, ddl)
	return err
}

func (repo *StatusGovernanceRepository) ListPolicies(ctx context.Context) ([]model.StatusPolicy, error) {
	const querySQL = `
SELECT Policy_Key, Policy_Value, ISNULL(Description, N'') AS Description, Updated_At
FROM dbo.Asset_Status_Policies
ORDER BY Policy_Key ASC`
	var policies []model.StatusPolicy
	if err := repo.database.SelectContext(ctx, &policies, querySQL); err != nil {
		return nil, err
	}
	if policies == nil {
		policies = []model.StatusPolicy{}
	}
	return policies, nil
}

func (repo *StatusGovernanceRepository) UpdatePolicy(ctx context.Context, policyKey, policyValue, operatorName string) error {
	trimmedKey := strings.TrimSpace(policyKey)
	trimmedVal := strings.TrimSpace(policyValue)

	var oldValue string
	_ = repo.database.GetContext(ctx, &oldValue, `SELECT Policy_Value FROM dbo.Asset_Status_Policies WHERE Policy_Key = @k`, sql.Named("k", trimmedKey))

	execResult, err := repo.database.ExecContext(ctx, `
UPDATE dbo.Asset_Status_Policies SET Policy_Value = @v, Updated_At = GETDATE() WHERE Policy_Key = @k`,
		sql.Named("v", trimmedVal),
		sql.Named("k", trimmedKey),
	)
	if err != nil {
		return err
	}
	if affectedRows, _ := execResult.RowsAffected(); affectedRows == 0 {
		return errors.New("未找到指定的治理策略键")
	}
	_, _ = repo.database.ExecContext(ctx, `
INSERT INTO dbo.Asset_Status_Policy_Audit (Policy_Key, Old_Value, New_Value, Changed_By, Changed_At)
VALUES (@k, @oldV, @newV, @op, GETDATE())`,
		sql.Named("k", trimmedKey),
		sql.Named("oldV", oldValue),
		sql.Named("newV", trimmedVal),
		sql.Named("op", operatorName),
	)
	return nil
}

// CountPendingRecommendations 独立统计全库处于「待审核」状态的建议总数，避免受页面筛选下拉框影响。
func (repo *StatusGovernanceRepository) CountPendingRecommendations(ctx context.Context) (int, error) {
	var pendingTotal int
	err := repo.database.GetContext(ctx, &pendingTotal, `SELECT COUNT(1) FROM dbo.Asset_Status_Recommendations WHERE Review_Status = N'待审核'`)
	return pendingTotal, err
}

func (repo *StatusGovernanceRepository) ListRecommendations(ctx context.Context, reviewStatus string) ([]model.StatusRecommendation, error) {
	whereClause := "1=1"
	var queryArgs []any
	if trimmed := strings.TrimSpace(reviewStatus); trimmed != "" && trimmed != "全部" {
		whereClause = "Review_Status = @st"
		queryArgs = append(queryArgs, sql.Named("st", trimmed))
	}
	querySQL := fmt.Sprintf(`
SELECT TOP 200
    Recommendation_Id, SW_No, ISNULL(Asset_Name, N'') AS Asset_Name,
    ISNULL(Device_Type, N'') AS Device_Type, Current_Status, Recommended_Status,
    Trigger_Type, Reason, Risk_Level, Confidence, Days_Inactive,
    ISNULL(Department, N'') AS Department, ISNULL(Owner_Name, N'') AS Owner_Name,
    Review_Status, Created_At, ISNULL(Processed_By, N'') AS Processed_By, Processed_At
FROM dbo.Asset_Status_Recommendations
WHERE %s
ORDER BY Created_At DESC, Recommendation_Id DESC`, whereClause)
	var list []model.StatusRecommendation
	if err := repo.database.SelectContext(ctx, &list, querySQL, queryArgs...); err != nil {
		return nil, err
	}
	if list == nil {
		list = []model.StatusRecommendation{}
	}
	return list, nil
}

func (repo *StatusGovernanceRepository) ListAuditLogs(ctx context.Context) ([]model.StatusAuditLog, error) {
	const querySQL = `
SELECT TOP 200
    Log_Id, SW_No, Old_Status, New_Status, Trigger_Type, Reason, Confidence, Operator, Created_At
FROM dbo.Asset_Status_Audit_Logs
ORDER BY Created_At DESC, Log_Id DESC`
	var list []model.StatusAuditLog
	if err := repo.database.SelectContext(ctx, &list, querySQL); err != nil {
		return nil, err
	}
	if list == nil {
		list = []model.StatusAuditLog{}
	}
	return list, nil
}

// RunEvaluationScan 按配置策略扫描长期无心跳的办公网在用设备，生成待审核「闲置」建议。
func (repo *StatusGovernanceRepository) RunEvaluationScan(ctx context.Context) (int, error) {
	zombieDays := 90
	var rawThreshold string
	if err := repo.database.GetContext(ctx, &rawThreshold, `SELECT Policy_Value FROM dbo.Asset_Status_Policies WHERE Policy_Key = N'ZombieDaysThreshold'`); err == nil {
		if parsed, perr := strconv.Atoi(strings.TrimSpace(rawThreshold)); perr == nil && parsed > 0 {
			zombieDays = parsed
		}
	}

	const insertRecSQL = `
INSERT INTO dbo.Asset_Status_Recommendations
    (SW_No, Asset_Name, Device_Type, Brand, Model, Current_Status, Recommended_Status, Trigger_Type, Reason, Risk_Level, Confidence, Days_Inactive, Department, Owner_Name, IP_Address, Last_Seen_Date, Review_Status, Created_At)
SELECT TOP 100
    a.SW_No, ISNULL(a.Asset_Name, a.Host_Name), a.Device_Type, a.Brand, a.Model,
    a.Status, N'闲置', N'ZombieOffline',
    CONCAT(N'办公网在用设备连续 ', DATEDIFF(DAY, COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, a.UpdatedAt), GETDATE()), N' 天无活跃心跳，建议核实并转入闲置池'),
    N'高风险', 88,
    DATEDIFF(DAY, COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, a.UpdatedAt), GETDATE()),
    a.Department, a.Owner_Chinese_Name, a.IP_Address,
    COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, a.UpdatedAt),
    N'待审核', GETDATE()
FROM dbo.Assets_Master a
WHERE (a.IsDeleted IS NULL OR a.IsDeleted = 0)
  AND a.Status = N'在用'
  AND ISNULL(NULLIF(a.Network_Mode, N''), N'办公网在线') = N'办公网在线'
  AND COALESCE(a.Agent_LastSeen, a.Last_Network_Seen, a.UpdatedAt) < DATEADD(DAY, -@days, GETDATE())
  AND NOT EXISTS (
      SELECT 1 FROM dbo.Asset_Status_Recommendations r
      WHERE r.SW_No = a.SW_No AND r.Review_Status = N'待审核'
  )`
	res, err := repo.database.ExecContext(ctx, insertRecSQL, sql.Named("days", zombieDays))
	if err != nil {
		return 0, err
	}
	affected, _ := res.RowsAffected()
	return int(affected), nil
}

// ProcessRecommendation 审批通过或驳回一条状态治理建议；
// 使用行锁防止重复审批，通过时保护「报废」终态并同步写入 FSM 审计流水与资产操作履历。
func (repo *StatusGovernanceRepository) ProcessRecommendation(ctx context.Context, recID int, approve bool, operatorName string) error {
	dbTx, txErr := repo.database.BeginTxx(ctx, nil)
	if txErr != nil {
		return txErr
	}
	defer func() { _ = dbTx.Rollback() }()

	var rec model.StatusRecommendation
	if err := dbTx.GetContext(ctx, &rec, `
SELECT Recommendation_Id, SW_No, Current_Status, Recommended_Status, Trigger_Type, Reason, Confidence, Review_Status
FROM dbo.Asset_Status_Recommendations WITH (UPDLOCK, ROWLOCK)
WHERE Recommendation_Id = @id`, sql.Named("id", recID)); err != nil {
		return errors.New("未找到该状态治理建议")
	}
	if rec.ReviewStatus != "待审核" {
		return errors.New("该状态治理建议已处理，禁止重复审批")
	}

	newReviewStatus := "已驳回"
	if approve {
		newReviewStatus = "已采纳"
		updateAssetRes, err := dbTx.ExecContext(ctx, `
UPDATE dbo.Assets_Master SET Status = @newStatus, UpdatedAt = GETDATE()
WHERE SW_No = @swNo
  AND (IsDeleted IS NULL OR IsDeleted = 0)
  AND ISNULL(Status, N'') NOT IN (N'报废', N'Retired')`,
			sql.Named("newStatus", rec.RecommendedStatus),
			sql.Named("swNo", rec.SwNo),
		)
		if err != nil {
			return err
		}
		if affectedRows, _ := updateAssetRes.RowsAffected(); affectedRows == 0 {
			return errors.New("关联资产不存在、已删除或处于【报废】终态，无法执行状态变更")
		}
		_, _ = dbTx.ExecContext(ctx, `
INSERT INTO dbo.Asset_Status_Audit_Logs (SW_No, Old_Status, New_Status, Trigger_Type, Reason, Confidence, Operator, Created_At)
VALUES (@swNo, @oldSt, @newSt, @trig, @reason, @conf, @op, GETDATE())`,
			sql.Named("swNo", rec.SwNo),
			sql.Named("oldSt", rec.CurrentStatus),
			sql.Named("newSt", rec.RecommendedStatus),
			sql.Named("trig", rec.TriggerType),
			sql.Named("reason", rec.Reason),
			sql.Named("conf", rec.Confidence),
			sql.Named("op", operatorName),
		)
		_, _ = dbTx.ExecContext(ctx, `
INSERT INTO dbo.Asset_Logs (SW_No, Action_Type, Change_Details, Operator, Log_Time)
VALUES (@swNo, N'状态治理', @details, @op, GETDATE())`,
			sql.Named("swNo", rec.SwNo),
			sql.Named("details", fmt.Sprintf("采纳 FSM 建议 #%d：%s → %s（%s）", recID, rec.CurrentStatus, rec.RecommendedStatus, rec.Reason)),
			sql.Named("op", operatorName),
		)
	}

	updateRecRes, err := dbTx.ExecContext(ctx, `
UPDATE dbo.Asset_Status_Recommendations
SET Review_Status = @st, Processed_By = @op, Processed_At = GETDATE()
WHERE Recommendation_Id = @id AND Review_Status = N'待审核'`,
		sql.Named("st", newReviewStatus),
		sql.Named("op", operatorName),
		sql.Named("id", recID),
	)
	if err != nil {
		return err
	}
	if affectedRows, _ := updateRecRes.RowsAffected(); affectedRows == 0 {
		return errors.New("该状态治理建议已被他人处理")
	}

	return dbTx.Commit()
}
