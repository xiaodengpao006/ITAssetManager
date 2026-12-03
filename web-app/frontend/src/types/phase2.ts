/** Phase 2 业务类型契约（严格匹配 Go internal/model/phase2_models.go） */

export interface InventoryTask {
  taskId: number;
  taskName: string;
  status: string;
  createdBy: string;
  createdAt: string | null;
  totalAssets: number;
  checkedAssets: number;
  pendingAssets: number;
}

export interface InventoryDetail {
  detailId: number;
  taskId: number;
  swNo: string;
  ownerName: string;
  department: string;
  site: string;
  deviceType: string;
  model: string;
  scanStatus: string;
  scanTime: string | null;
  operator: string;
}

export interface ConsumableItem {
  consumableId: number;
  category: string;
  name: string;
  model: string;
  unit: string;
  currentStock: number;
  safeStock: number;
  location: string;
  unitPrice: number | null;
  supplier: string;
  remark: string;
  updatedAt: string | null;
}

export interface ConsumableLog {
  logId: number;
  consumableId: number;
  consumableName: string;
  actionType: string;
  quantity: number;
  balanceAfter: number;
  recipientName: string;
  department: string;
  relatedSwNo: string;
  operator: string;
  logTime: string | null;
  remark: string;
}

export interface ConsumableListResponse {
  items: ConsumableItem[];
  logs: ConsumableLog[];
  kpi: {
    skuCount: number;
    totalStock: number;
    lowStockCount: number;
    totalValue: number;
  };
}

export interface WorkOrderTicket {
  ticketId: number;
  swNo: string;
  repairDate: string | null;
  requester: string;
  issueCategory: string;
  symptom: string;
  isResolved: boolean;
  solution: string;
  keywords: string;
  handler: string;
}

export interface WorkOrderListResponse {
  items: WorkOrderTicket[];
  kpi: {
    total: number;
    open: number;
    resolved: number;
  };
}

export interface KnowledgeStep {
  StepNo: number;
  Title: string;
  Content: string;
  Command: string;
}

export interface KnowledgeArticle {
  articleId: number;
  articleCode: string;
  title: string;
  category: string;
  targetEnvironment: string;
  keywords: string;
  summary: string;
  steps: KnowledgeStep[];
  viewCount: number;
  author: string;
  createdAt: string | null;
  updatedAt: string | null;
}

export interface OpsNavItem {
  navId: number;
  category: string;
  title: string;
  url: string;
  ipAddress: string;
  username: string;
  description: string;
  isPinned: boolean;
  netStatus: string;
  pingLatency: number | null;
  lastCheckTime: string | null;
  totalChecks: number;
  successChecks: number;
  outageCount: number;
  lastErrorReason: string;
  availabilityPercent: number;
}

export interface OpsMonitorListResponse {
  items: OpsNavItem[];
  kpi: {
    total: number;
    online: number;
    offline: number;
  };
}

export interface PivotRow {
  rowKey: string;
  values: Record<string, number>;
  total: number;
}

export interface PivotTableResult {
  rowDimension: string;
  colDimension: string;
  metric: 'count' | 'buyPrice';
  columns: string[];
  rows: PivotRow[];
  colTotals: Record<string, number>;
  grandTotal: number;
}

export interface MonthlySnapshot {
  snapshotId: number;
  snapshotMonth: string;
  totalCount: number;
  inUseCount: number;
  idleCount: number;
  retiredCount: number;
  totalBuyPrice: number;
  totalNetValue: number;
  win11Count: number;
  win10Count: number;
  legacyOsCount: number;
  createdAt: string | null;
  operator: string;
}

export interface StatusPolicy {
  policyKey: string;
  policyValue: string;
  description: string;
  updatedAt: string | null;
}

export interface StatusRecommendation {
  recommendationId: number;
  swNo: string;
  assetName: string;
  deviceType: string;
  currentStatus: string;
  recommendedStatus: string;
  triggerType: string;
  reason: string;
  riskLevel: string;
  confidence: number;
  daysInactive: number;
  department: string;
  ownerName: string;
  reviewStatus: string;
  createdAt: string | null;
  processedBy: string;
  processedAt: string | null;
}

export interface StatusAuditLog {
  logId: number;
  swNo: string;
  oldStatus: string;
  newStatus: string;
  triggerType: string;
  reason: string;
  confidence: number;
  operator: string;
  createdAt: string | null;
}

export interface StatusGovernanceOverview {
  policies: StatusPolicy[];
  recommendations: StatusRecommendation[];
  auditLogs: StatusAuditLog[];
  pendingCount: number;
}
