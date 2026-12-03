import { httpClient } from './client';
import type { Asset } from '@/types/api';
import type {
  ConsumableItem,
  ConsumableListResponse,
  InventoryDetail,
  InventoryTask,
  KnowledgeArticle,
  MonthlySnapshot,
  OpsMonitorListResponse,
  OpsNavItem,
  PivotTableResult,
  StatusGovernanceOverview,
  WorkOrderListResponse,
} from '@/types/phase2';

// ==================== 1. 实物盘点 ====================

export async function fetchInventoryTasks(): Promise<{ items: InventoryTask[] }> {
  const response = await httpClient.get<{ items: InventoryTask[] }>('/inventory/tasks');
  return response.data;
}

export async function createInventoryTask(taskName: string): Promise<{ taskId: number; message: string }> {
  const response = await httpClient.post<{ taskId: number; message: string }>('/inventory/tasks', { taskName });
  return response.data;
}

export async function fetchInventoryDetails(
  taskId: number,
  params: { status?: string; search?: string } = {},
): Promise<{ items: InventoryDetail[] }> {
  const response = await httpClient.get<{ items: InventoryDetail[] }>(`/inventory/tasks/${taskId}/details`, { params });
  return response.data;
}

export async function submitInventoryScan(payload: {
  taskId: number;
  swNo: string;
  isProfit?: boolean;
  newOwner?: string;
  newDept?: string;
}): Promise<{ isProfit: boolean; message: string }> {
  const response = await httpClient.post<{ isProfit: boolean; message: string }>('/inventory/scan', payload);
  return response.data;
}

export async function updateInventoryDetailStatus(
  taskId: number,
  swNo: string,
  scanStatus: string,
): Promise<{ message: string }> {
  const response = await httpClient.put<{ message: string }>(`/inventory/tasks/${taskId}/detail-status`, {
    swNo,
    scanStatus,
  });
  return response.data;
}

export async function completeInventoryTask(taskId: number): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>(`/inventory/tasks/${taskId}/complete`);
  return response.data;
}

export async function deleteInventoryTask(taskId: number): Promise<{ message: string }> {
  const response = await httpClient.delete<{ message: string }>(`/inventory/tasks/${taskId}`);
  return response.data;
}

// ==================== 2. 离职退库 ====================

export async function searchOffboardingAssets(employeeName: string): Promise<{ items: Asset[] }> {
  const response = await httpClient.get<{ items: Asset[] }>('/offboarding/assets', {
    params: { employee: employeeName },
  });
  return response.data;
}

export async function executeOffboardingReturn(payload: {
  employeeName: string;
  swNos: string[];
  targetStatus: string;
  remark: string;
}): Promise<{ returned: number; message: string }> {
  const response = await httpClient.post<{ returned: number; message: string }>('/offboarding/return', payload);
  return response.data;
}

// ==================== 3. 耗材库存 ====================

export async function fetchConsumables(params: {
  category?: string;
  search?: string;
  lowStockOnly?: boolean;
}): Promise<ConsumableListResponse> {
  const response = await httpClient.get<ConsumableListResponse>('/consumables', { params });
  return response.data;
}

export async function createConsumable(payload: Partial<ConsumableItem>): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>('/consumables', payload);
  return response.data;
}

export async function adjustConsumableStock(
  consumableId: number,
  payload: {
    actionType: string;
    quantity: number;
    recipientName?: string;
    department?: string;
    relatedSwNo?: string;
    remark?: string;
  },
): Promise<{ balanceAfter: number; message: string }> {
  const response = await httpClient.post<{ balanceAfter: number; message: string }>(
    `/consumables/${consumableId}/adjust`,
    payload,
  );
  return response.data;
}

// ==================== 4. ITSM 工单 ====================

export async function fetchWorkOrders(params: {
  status?: string;
  category?: string;
  search?: string;
}): Promise<WorkOrderListResponse> {
  const response = await httpClient.get<WorkOrderListResponse>('/work-orders', { params });
  return response.data;
}

export async function createWorkOrder(payload: {
  swNo?: string;
  requester: string;
  issueCategory: string;
  symptom: string;
  keywords?: string;
  solution?: string;
  isResolved?: boolean;
}): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>('/work-orders', payload);
  return response.data;
}

export async function resolveWorkOrder(
  ticketId: number,
  payload: { solution: string; restoreAssetStatus?: string },
): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>(`/work-orders/${ticketId}/resolve`, payload);
  return response.data;
}

// ==================== 5. 运维知识库 ====================

export async function fetchKnowledgeArticles(params: {
  category?: string;
  search?: string;
}): Promise<{ items: KnowledgeArticle[] }> {
  const response = await httpClient.get<{ items: KnowledgeArticle[] }>('/knowledge', { params });
  return response.data;
}

export async function markKnowledgeArticleViewed(articleId: number): Promise<void> {
  await httpClient.post(`/knowledge/${articleId}/view`);
}

export async function saveKnowledgeArticle(payload: Partial<KnowledgeArticle>): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>('/knowledge', payload);
  return response.data;
}

export async function deleteKnowledgeArticle(articleId: number): Promise<{ message: string }> {
  const response = await httpClient.delete<{ message: string }>(`/knowledge/${articleId}`);
  return response.data;
}

// ==================== 6. 运维监控 ====================

export async function fetchOpsMonitorItems(): Promise<OpsMonitorListResponse> {
  const response = await httpClient.get<OpsMonitorListResponse>('/monitor/items');
  return response.data;
}

export async function saveOpsMonitorItem(payload: Partial<OpsNavItem>): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>('/monitor/items', payload);
  return response.data;
}

export async function deleteOpsMonitorItem(navId: number): Promise<{ message: string }> {
  const response = await httpClient.delete<{ message: string }>(`/monitor/items/${navId}`);
  return response.data;
}

export async function checkAllOpsMonitorItems(): Promise<{ online: number; offline: number; message: string }> {
  const response = await httpClient.post<{ online: number; offline: number; message: string }>('/monitor/check-all', null, {
    timeout: 120000,
  });
  return response.data;
}

// ==================== 7. 交叉透视与月度趋势 ====================

export async function fetchPivotTable(params: {
  rowDim: string;
  colDim: string;
  metric: 'count' | 'buyPrice';
}): Promise<PivotTableResult> {
  const response = await httpClient.get<PivotTableResult>('/analytics/pivot', { params });
  return response.data;
}

export async function fetchMonthlyTrends(): Promise<{ items: MonthlySnapshot[] }> {
  const response = await httpClient.get<{ items: MonthlySnapshot[] }>('/analytics/trends');
  return response.data;
}

export async function captureMonthlySnapshot(): Promise<{ month: string; message: string }> {
  const response = await httpClient.post<{ month: string; message: string }>('/analytics/trends/capture');
  return response.data;
}

// ==================== 8. 状态治理 (FSM) ====================

export async function fetchStatusGovernanceOverview(reviewStatus: string): Promise<StatusGovernanceOverview> {
  const response = await httpClient.get<StatusGovernanceOverview>('/status-governance', {
    params: { reviewStatus },
  });
  return response.data;
}

export async function triggerStatusGovernanceScan(): Promise<{ created: number; message: string }> {
  const response = await httpClient.post<{ created: number; message: string }>('/status-governance/scan');
  return response.data;
}

export async function processStatusRecommendation(
  recommendationId: number,
  approve: boolean,
): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>(
    `/status-governance/recommendations/${recommendationId}/process`,
    { approve },
  );
  return response.data;
}

export async function updateStatusPolicy(policyKey: string, policyValue: string): Promise<{ message: string }> {
  const response = await httpClient.put<{ message: string }>(
    `/status-governance/policies/${encodeURIComponent(policyKey)}`,
    { policyValue },
  );
  return response.data;
}
