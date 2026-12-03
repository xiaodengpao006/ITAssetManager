package repository

import (
	"context"
	"database/sql"
	"fmt"

	"github.com/jmoiron/sqlx"

	"itassetmanager-web/internal/model"
)

// DashboardRepository 负责聚合大盘统计指标、分类分布图表数据与近期审计日志。
type DashboardRepository struct {
	database        *sqlx.DB
	assetRepository *AssetRepository
}

// NewDashboardRepository 创建大盘统计仓储实例。
func NewDashboardRepository(database *sqlx.DB, assetRepository *AssetRepository) *DashboardRepository {
	return &DashboardRepository{
		database:        database,
		assetRepository: assetRepository,
	}
}

// GetDashboard 按厂区隔离范围（scopedSite）查询大盘 KPI、多维分布与最近 12 条变更记录。
func (repo *DashboardRepository) GetDashboard(ctx context.Context, scopedSite string) (*model.DashboardData, error) {
	assetKpi, kpiErr := repo.assetRepository.GetKpiSummary(ctx, scopedSite)
	if kpiErr != nil {
		return nil, kpiErr
	}
	networkKpi, netKpiErr := repo.assetRepository.GetNetworkKpiSummary(ctx, scopedSite)
	if netKpiErr != nil {
		return nil, netKpiErr
	}

	whereClause := "WHERE (IsDeleted IS NULL OR IsDeleted = 0)"
	var queryArgs []any
	if scopedSite != "" {
		whereClause += " AND Site = @site"
		queryArgs = append(queryArgs, sql.Named("site", scopedSite))
	}

	var totalBuyValue float64
	_ = repo.database.GetContext(ctx, &totalBuyValue, "SELECT ISNULL(SUM(ISNULL(Buy_Price, 0)), 0) FROM dbo.Assets_Master "+whereClause, queryArgs...)

	siteDistribution := []model.NameCount{}
	_ = repo.database.SelectContext(ctx, &siteDistribution, fmt.Sprintf(`
SELECT ISNULL(NULLIF(Site, N''), N'未分配') AS Name, COUNT(1) AS Cnt
FROM dbo.Assets_Master %s
GROUP BY ISNULL(NULLIF(Site, N''), N'未分配')
ORDER BY Cnt DESC`, whereClause), queryArgs...)

	departmentTop10 := []model.NameCount{}
	_ = repo.database.SelectContext(ctx, &departmentTop10, fmt.Sprintf(`
SELECT TOP 10 ISNULL(NULLIF(Department, N''), N'未分配') AS Name, COUNT(1) AS Cnt
FROM dbo.Assets_Master %s
GROUP BY ISNULL(NULLIF(Department, N''), N'未分配')
ORDER BY Cnt DESC`, whereClause), queryArgs...)

	deviceTypeDistribution := []model.NameCount{}
	_ = repo.database.SelectContext(ctx, &deviceTypeDistribution, fmt.Sprintf(`
SELECT ISNULL(NULLIF(Device_Type, N''), N'未分类') AS Name, COUNT(1) AS Cnt
FROM dbo.Assets_Master %s
GROUP BY ISNULL(NULLIF(Device_Type, N''), N'未分类')
ORDER BY Cnt DESC`, whereClause), queryArgs...)

	statusDistribution := []model.NameCount{}
	_ = repo.database.SelectContext(ctx, &statusDistribution, fmt.Sprintf(`
SELECT ISNULL(NULLIF(Status, N''), N'未知') AS Name, COUNT(1) AS Cnt
FROM dbo.Assets_Master %s
GROUP BY ISNULL(NULLIF(Status, N''), N'未知')
ORDER BY Cnt DESC`, whereClause), queryArgs...)

	recentAuditLogs := []model.AssetLog{}
	if scopedSite != "" {
		// 单厂区管理员仅允许查看本厂区资产的操作变更流水，防止跨厂区信息泄露
		_ = repo.database.SelectContext(ctx, &recentAuditLogs, `
SELECT TOP 12
    l.Log_ID,
    ISNULL(l.SW_No, N'') AS SW_No,
    ISNULL(l.Action_Type, N'') AS Action_Type,
    ISNULL(l.Change_Details, N'') AS Change_Details,
    ISNULL(l.Operator, N'') AS Operator,
    l.Log_Time
FROM dbo.Asset_Logs l
INNER JOIN dbo.Assets_Master a ON l.SW_No = a.SW_No
WHERE a.Site = @site
ORDER BY l.Log_Time DESC, l.Log_ID DESC`, sql.Named("site", scopedSite))
	} else {
		_ = repo.database.SelectContext(ctx, &recentAuditLogs, `
SELECT TOP 12
    Log_ID,
    ISNULL(SW_No, N'') AS SW_No,
    ISNULL(Action_Type, N'') AS Action_Type,
    ISNULL(Change_Details, N'') AS Change_Details,
    ISNULL(Operator, N'') AS Operator,
    Log_Time
FROM dbo.Asset_Logs
ORDER BY Log_Time DESC, Log_ID DESC`)
	}

	return &model.DashboardData{
		KPI:           *assetKpi,
		TotalBuyValue: totalBuyValue,
		NetworkKPI:    *networkKpi,
		BySite:        siteDistribution,
		ByDepartment:  departmentTop10,
		ByDeviceType:  deviceTypeDistribution,
		ByStatus:      statusDistribution,
		RecentLogs:    recentAuditLogs,
	}, nil
}
