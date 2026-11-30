// 本文件定义 Phase 2 九大业务模块（盘点、退库、耗材、工单、知识、监控、透视、趋势、状态治理）的数据结构。
package model

import "time"

// ==================== 1. 盘点模块 ====================

// InventoryTask 对应 dbo.Inventory_Tasks 盘点任务主表及聚合统计。
type InventoryTask struct {
	TaskID        int        `db:"Task_ID" json:"taskId"`
	TaskName      string     `db:"Task_Name" json:"taskName"`
	Status        string     `db:"STATUS" json:"status"`
	CreatedBy     string     `db:"Created_By" json:"createdBy"`
	CreatedAt     *time.Time `db:"Created_At" json:"createdAt"`
	TotalAssets   int        `db:"Total_Assets" json:"totalAssets"`
	CheckedAssets int        `db:"Checked_Assets" json:"checkedAssets"`
	PendingAssets int        `db:"Pending_Assets" json:"pendingAssets"`
}

// InventoryDetail 对应 dbo.Inventory_Details 盘点明细表（联查 Assets_Master 资产信息）。
type InventoryDetail struct {
	DetailID   int        `db:"Detail_ID" json:"detailId"`
	TaskID     int        `db:"Task_ID" json:"taskId"`
	SwNo       string     `db:"SW_No" json:"swNo"`
	OwnerName  string     `db:"Owner_Name" json:"ownerName"`
	Department string     `db:"Department" json:"department"`
	Site       string     `db:"Site" json:"site"`
	DeviceType string     `db:"Device_Type" json:"deviceType"`
	Model      string     `db:"Model" json:"model"`
	ScanStatus string     `db:"Scan_Status" json:"scanStatus"`
	ScanTime   *time.Time `db:"Scan_Time" json:"scanTime"`
	Operator   string     `db:"Operator" json:"operator"`
}

// InventoryScanRequest 表示 PC 端或移动端扫码盘点提交请求。
type InventoryScanRequest struct {
	TaskID   int    `json:"taskId" binding:"required"`
	SwNo     string `json:"swNo" binding:"required"`
	IsProfit bool   `json:"isProfit"`
	NewOwner string `json:"newOwner"`
	NewDept  string `json:"newDept"`
}

// ==================== 2. 退库模块 ====================

// OffboardingReturnRequest 表示员工离职批量退库请求。
type OffboardingReturnRequest struct {
	EmployeeName string   `json:"employeeName" binding:"required"`
	SwNos        []string `json:"swNos" binding:"required,min=1"`
	TargetStatus string   `json:"targetStatus"`
	Remark       string   `json:"remark"`
}

// ==================== 3. 耗材模块 ====================

// ConsumableItem 对应 dbo.Consumables 耗材与配件库存表。
type ConsumableItem struct {
	ConsumableID int        `db:"Consumable_ID" json:"consumableId"`
	Category     string     `db:"Category" json:"category"`
	Name         string     `db:"Name" json:"name"`
	Model        string     `db:"Model" json:"model"`
	Unit         string     `db:"Unit" json:"unit"`
	CurrentStock int        `db:"Current_Stock" json:"currentStock"`
	SafeStock    int        `db:"Safe_Stock" json:"safeStock"`
	Location     string     `db:"Location" json:"location"`
	UnitPrice    *float64   `db:"Unit_Price" json:"unitPrice"`
	Supplier     string     `db:"Supplier" json:"supplier"`
	Remark       string     `db:"Remark" json:"remark"`
	UpdatedAt    *time.Time `db:"Updated_At" json:"updatedAt"`
}

// ConsumableLog 对应 dbo.Consumables_Logs 耗材出入库流水表。
type ConsumableLog struct {
	LogID          int        `db:"Log_ID" json:"logId"`
	ConsumableID   int        `db:"Consumable_ID" json:"consumableId"`
	ConsumableName string     `db:"Consumable_Name" json:"consumableName"`
	ActionType     string     `db:"Action_Type" json:"actionType"`
	Quantity       int        `db:"Quantity" json:"quantity"`
	BalanceAfter   int        `db:"Balance_After" json:"balanceAfter"`
	RecipientName  string     `db:"Recipient_Name" json:"recipientName"`
	Department     string     `db:"Department" json:"department"`
	RelatedSwNo    string     `db:"Related_SW_No" json:"relatedSwNo"`
	Operator       string     `db:"Operator" json:"operator"`
	LogTime        *time.Time `db:"Log_Time" json:"logTime"`
	Remark         string     `db:"Remark" json:"remark"`
}

// ConsumableStockAdjustRequest 表示耗材入库或领用出库请求。
type ConsumableStockAdjustRequest struct {
	ActionType    string `json:"actionType" binding:"required"` // 采购入库 / 领用出库 / 退还入库 / 盘点修正
	Quantity      int    `json:"quantity" binding:"required,min=1"`
	RecipientName string `json:"recipientName"`
	Department    string `json:"department"`
	RelatedSwNo   string `json:"relatedSwNo"`
	Remark        string `json:"remark"`
}

// ==================== 4. 工单模块 ====================

// WorkOrderTicket 对应 dbo.IT_Troubleshooting_Logs 报修工单表。
type WorkOrderTicket struct {
	TicketID      int        `db:"Ticket_ID" json:"ticketId"`
	SwNo          string     `db:"SW_No" json:"swNo"`
	RepairDate    *time.Time `db:"Repair_Date" json:"repairDate"`
	Requester     string     `db:"Requester" json:"requester"`
	IssueCategory string     `db:"Issue_Category" json:"issueCategory"`
	Symptom       string     `db:"Symptom" json:"symptom"`
	IsResolved    bool       `db:"Is_Resolved" json:"isResolved"`
	Solution      string     `db:"Solution" json:"solution"`
	Keywords      string     `db:"Keywords" json:"keywords"`
	Handler       string     `db:"Handler" json:"handler"`
}

// WorkOrderCreateRequest 表示新建报修工单载荷。
type WorkOrderCreateRequest struct {
	SwNo          string `json:"swNo"`
	Requester     string `json:"requester" binding:"required"`
	IssueCategory string `json:"issueCategory" binding:"required"`
	Symptom       string `json:"symptom" binding:"required"`
	Keywords      string `json:"keywords"`
	Solution      string `json:"solution"`
	IsResolved    bool   `json:"isResolved"`
}

// WorkOrderResolveRequest 表示办结工单载荷。
type WorkOrderResolveRequest struct {
	Solution           string `json:"solution" binding:"required"`
	RestoreAssetStatus string `json:"restoreAssetStatus"` // 可选：在用 / 备用 / 留空不改
}

// ==================== 5. 知识库模块 ====================

// KnowledgeStep 表示 SOP 排障手册中的单个执行步骤。
type KnowledgeStep struct {
	StepNo  int    `json:"StepNo"`
	Title   string `json:"Title"`
	Content string `json:"Content"`
	Command string `json:"Command"`
}

// KnowledgeArticle 对应 dbo.IT_Knowledge_Articles 知识库手册表。
type KnowledgeArticle struct {
	ArticleID         int             `db:"Article_ID" json:"articleId"`
	ArticleCode       string          `db:"Article_Code" json:"articleCode"`
	Title             string          `db:"Title" json:"title"`
	Category          string          `db:"Category" json:"category"`
	TargetEnvironment string          `db:"Target_Environment" json:"targetEnvironment"`
	Keywords          string          `db:"Keywords" json:"keywords"`
	Summary           string          `db:"Summary" json:"summary"`
	StepsJSON         string          `db:"Steps_Json" json:"-"`
	Steps             []KnowledgeStep `db:"-" json:"steps"`
	ViewCount         int             `db:"View_Count" json:"viewCount"`
	Author            string          `db:"Author" json:"author"`
	CreatedAt         *time.Time      `db:"Created_At" json:"createdAt"`
	UpdatedAt         *time.Time      `db:"Updated_At" json:"updatedAt"`
}

// ==================== 6. 监控导航模块 ====================

// OpsNavItem 对应 dbo.Ops_Navigation_Items 运维监控与快捷导航表。
type OpsNavItem struct {
	NavID               int        `db:"Nav_ID" json:"navId"`
	Category            string     `db:"Category" json:"category"`
	Title               string     `db:"Title" json:"title"`
	URL                 string     `db:"Url" json:"url"`
	IPAddress           string     `db:"Ip_Address" json:"ipAddress"`
	Username            string     `db:"Username" json:"username"`
	Description         string     `db:"Description" json:"description"`
	IsPinned            bool       `db:"Is_Pinned" json:"isPinned"`
	NetStatus           string     `db:"Net_Status" json:"netStatus"`
	PingLatency         *int       `db:"Ping_Latency" json:"pingLatency"`
	LastCheckTime       *time.Time `db:"Last_Check_Time" json:"lastCheckTime"`
	TotalChecks         int        `db:"Total_Checks" json:"totalChecks"`
	SuccessChecks       int        `db:"Success_Checks" json:"successChecks"`
	OutageCount         int        `db:"Outage_Count" json:"outageCount"`
	LastErrorReason     string     `db:"Last_Error_Reason" json:"lastErrorReason"`
	AvailabilityPercent float64    `db:"-" json:"availabilityPercent"`
}

// ==================== 7. 透视与趋势模块 ====================

// PivotRow 表示交叉透视表中的一行统计结果。
type PivotRow struct {
	RowKey string             `json:"rowKey"`
	Values map[string]float64 `json:"values"`
	Total  float64            `json:"total"`
}

// PivotTableResult 表示完整的二维交叉透视结果矩阵。
type PivotTableResult struct {
	RowDimension string             `json:"rowDimension"`
	ColDimension string             `json:"colDimension"`
	Metric       string             `json:"metric"` // count | buyPrice
	Columns      []string           `json:"columns"`
	Rows         []PivotRow         `json:"rows"`
	ColTotals    map[string]float64 `json:"colTotals"`
	GrandTotal   float64            `json:"grandTotal"`
}

// MonthlySnapshot 对应 dbo.Asset_Monthly_Snapshots 月度趋势归档表。
type MonthlySnapshot struct {
	SnapshotID    int        `db:"Snapshot_ID" json:"snapshotId"`
	SnapshotMonth string     `db:"Snapshot_Month" json:"snapshotMonth"`
	TotalCount    int        `db:"Total_Count" json:"totalCount"`
	InUseCount    int        `db:"In_Use_Count" json:"inUseCount"`
	IdleCount     int        `db:"Idle_Count" json:"idleCount"`
	RetiredCount  int        `db:"Retired_Count" json:"retiredCount"`
	TotalBuyPrice float64    `db:"Total_Buy_Price" json:"totalBuyPrice"`
	TotalNetValue float64    `db:"Total_Net_Value" json:"totalNetValue"`
	Win11Count    int        `db:"Win11_Count" json:"win11Count"`
	Win10Count    int        `db:"Win10_Count" json:"win10Count"`
	LegacyOSCount int        `db:"Legacy_OS_Count" json:"legacyOsCount"`
	CreatedAt     *time.Time `db:"Created_At" json:"createdAt"`
	Operator      string     `db:"Operator" json:"operator"`
}

// ==================== 8. 状态治理模块 ====================

// StatusPolicy 对应 dbo.Asset_Status_Policies 有限状态机策略表。
type StatusPolicy struct {
	PolicyKey   string     `db:"Policy_Key" json:"policyKey"`
	PolicyValue string     `db:"Policy_Value" json:"policyValue"`
	Description string     `db:"Description" json:"description"`
	UpdatedAt   *time.Time `db:"Updated_At" json:"updatedAt"`
}

// StatusRecommendation 对应 dbo.Asset_Status_Recommendations 待审核状态跃迁建议表。
type StatusRecommendation struct {
	RecommendationID  int        `db:"Recommendation_Id" json:"recommendationId"`
	SwNo              string     `db:"SW_No" json:"swNo"`
	AssetName         string     `db:"Asset_Name" json:"assetName"`
	DeviceType        string     `db:"Device_Type" json:"deviceType"`
	CurrentStatus     string     `db:"Current_Status" json:"currentStatus"`
	RecommendedStatus string     `db:"Recommended_Status" json:"recommendedStatus"`
	TriggerType       string     `db:"Trigger_Type" json:"triggerType"`
	Reason            string     `db:"Reason" json:"reason"`
	RiskLevel         string     `db:"Risk_Level" json:"riskLevel"`
	Confidence        int        `db:"Confidence" json:"confidence"`
	DaysInactive      int        `db:"Days_Inactive" json:"daysInactive"`
	Department        string     `db:"Department" json:"department"`
	OwnerName         string     `db:"Owner_Name" json:"ownerName"`
	ReviewStatus      string     `db:"Review_Status" json:"reviewStatus"`
	CreatedAt         *time.Time `db:"Created_At" json:"createdAt"`
	ProcessedBy       string     `db:"Processed_By" json:"processedBy"`
	ProcessedAt       *time.Time `db:"Processed_At" json:"processedAt"`
}

// StatusAuditLog 对应 dbo.Asset_Status_Audit_Logs 状态变更审计表。
type StatusAuditLog struct {
	LogID       int        `db:"Log_Id" json:"logId"`
	SwNo        string     `db:"SW_No" json:"swNo"`
	OldStatus   string     `db:"Old_Status" json:"oldStatus"`
	NewStatus   string     `db:"New_Status" json:"newStatus"`
	TriggerType string     `db:"Trigger_Type" json:"triggerType"`
	Reason      string     `db:"Reason" json:"reason"`
	Confidence  int        `db:"Confidence" json:"confidence"`
	Operator    string     `db:"Operator" json:"operator"`
	CreatedAt   *time.Time `db:"Created_At" json:"createdAt"`
}
