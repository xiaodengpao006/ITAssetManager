import { httpClient } from './client';
import type {
  AgentListResponse,
  Asset,
  AssetImportResult,
  AssetKpiSummary,
  AssetLog,
  AssetSoftwareItem,
  AuthUser,
  DashboardData,
  LoginResponse,
  MetaOptions,
  NetworkKpiSummary,
  PagedAssets,
  ProbeResult,
  TransferPayload,
  UserItem,
} from '@/types/api';
import type { WorkOrderTicket } from '@/types/phase2';

/** 资产列表查询参数 */
export interface AssetQueryParams {
  site?: string;
  department?: string;
  deviceType?: string;
  status?: string;
  netStatus?: string;
  networkMode?: string;
  search?: string;
  showRetired?: boolean;
  page?: number;
  pageSize?: number;
  sortBy?: string;
  sortDesc?: boolean;
}

// ==================== 认证与元数据 ====================

export async function loginWithPassword(username: string, password: string): Promise<LoginResponse> {
  const response = await httpClient.post<LoginResponse>('/auth/login', { username, password });
  return response.data;
}

export async function fetchCurrentUser(): Promise<AuthUser> {
  const response = await httpClient.get<AuthUser>('/auth/me');
  return response.data;
}

export async function changeOwnPassword(oldPassword: string, newPassword: string): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>('/auth/change-password', {
    oldPassword,
    newPassword,
  });
  return response.data;
}

export async function fetchMetaOptions(): Promise<MetaOptions> {
  const response = await httpClient.get<MetaOptions>('/meta/options');
  return response.data;
}

// ==================== 大盘统计 ====================

export async function fetchDashboardData(): Promise<DashboardData> {
  const response = await httpClient.get<DashboardData>('/dashboard');
  return response.data;
}

// ==================== 终端主台账 ====================

export async function fetchAssetList(queryParams: AssetQueryParams): Promise<PagedAssets> {
  const response = await httpClient.get<PagedAssets>('/assets', { params: queryParams });
  return response.data;
}

export async function fetchAssetKpi(): Promise<AssetKpiSummary> {
  const response = await httpClient.get<AssetKpiSummary>('/assets/kpi');
  return response.data;
}

export async function fetchAssetDetail(swNo: string): Promise<{
  asset: Asset;
  logs: AssetLog[];
  software: AssetSoftwareItem[];
  workOrders: WorkOrderTicket[];
}> {
  const response = await httpClient.get<{
    asset: Asset;
    logs: AssetLog[];
    software: AssetSoftwareItem[];
    workOrders: WorkOrderTicket[];
  }>(`/assets/${encodeURIComponent(swNo)}`);
  return response.data;
}

export async function createAssetRecord(assetPayload: Partial<Asset>): Promise<{ message: string; swNo: string }> {
  const response = await httpClient.post<{ message: string; swNo: string }>('/assets', assetPayload);
  return response.data;
}

export async function updateAssetRecord(swNo: string, assetPayload: Partial<Asset>): Promise<{ message: string }> {
  const response = await httpClient.put<{ message: string }>(
    `/assets/${encodeURIComponent(swNo)}`,
    assetPayload,
  );
  return response.data;
}

export async function transferAssetRecord(swNo: string, transferPayload: TransferPayload): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>(
    `/assets/${encodeURIComponent(swNo)}/transfer`,
    transferPayload,
  );
  return response.data;
}

export async function batchSoftDeleteAssets(swNoList: string[]): Promise<{ deleted: number; message: string }> {
  const response = await httpClient.post<{ deleted: number; message: string }>('/assets/batch-delete', {
    swNos: swNoList,
  });
  return response.data;
}

export async function probeSingleAssetNetwork(swNo: string): Promise<ProbeResult> {
  const response = await httpClient.post<ProbeResult>(`/assets/${encodeURIComponent(swNo)}/probe`);
  return response.data;
}

export async function downloadAssetsExcel(queryParams: AssetQueryParams, onlyNetwork = false): Promise<void> {
  const response = await httpClient.get<Blob>('/assets/export', {
    params: { ...queryParams, onlyNetwork },
    responseType: 'blob',
  });
  const downloadUrl = window.URL.createObjectURL(new Blob([response.data]));
  const anchorElement = document.createElement('a');
  anchorElement.href = downloadUrl;
  anchorElement.download = `ITAsset_Ledger_${new Date().toISOString().slice(0, 10)}.xlsx`;
  document.body.appendChild(anchorElement);
  anchorElement.click();
  anchorElement.remove();
  window.URL.revokeObjectURL(downloadUrl);
}

export async function downloadAssetImportTemplate(): Promise<void> {
  const response = await httpClient.get<Blob>('/assets/import/template', {
    responseType: 'blob',
  });
  const downloadUrl = window.URL.createObjectURL(new Blob([response.data]));
  const anchorElement = document.createElement('a');
  anchorElement.href = downloadUrl;
  anchorElement.download = 'ITAsset_Import_Template.xlsx';
  document.body.appendChild(anchorElement);
  anchorElement.click();
  anchorElement.remove();
  window.URL.revokeObjectURL(downloadUrl);
}

export async function uploadAssetsExcelImport(file: File, dryRun: boolean): Promise<AssetImportResult> {
  const formData = new FormData();
  formData.append('file', file);
  const response = await httpClient.post<AssetImportResult>('/assets/import', formData, {
    params: { dryRun },
    timeout: 120000,
  });
  return response.data;
}

// ==================== 网络设备 ====================

export async function fetchNetworkDeviceList(queryParams: AssetQueryParams): Promise<PagedAssets> {
  const response = await httpClient.get<PagedAssets>('/network-devices', { params: queryParams });
  return response.data;
}

export async function fetchNetworkDeviceKpi(): Promise<NetworkKpiSummary> {
  const response = await httpClient.get<NetworkKpiSummary>('/network-devices/kpi');
  return response.data;
}

export async function runNetworkDevicesBatchCheck(
  queryParams: AssetQueryParams,
): Promise<{ checked: number; online: number; offline: number; message: string }> {
  const response = await httpClient.post<{ checked: number; online: number; offline: number; message: string }>(
    '/network-devices/check-all',
    null,
    { params: queryParams, timeout: 120000 },
  );
  return response.data;
}

// ==================== 回收站 ====================

export async function fetchRecycleBinList(queryParams: AssetQueryParams): Promise<PagedAssets> {
  const response = await httpClient.get<PagedAssets>('/recycle-bin', { params: queryParams });
  return response.data;
}

export async function restoreRecycleBinAssets(swNoList: string[]): Promise<{ restored: number; message: string }> {
  const response = await httpClient.post<{ restored: number; message: string }>('/recycle-bin/restore', {
    swNos: swNoList,
  });
  return response.data;
}

export async function purgeRecycleBinAssets(swNoList: string[]): Promise<{ purged: number; message: string }> {
  const response = await httpClient.post<{ purged: number; message: string }>('/recycle-bin/purge', {
    swNos: swNoList,
  });
  return response.data;
}

// ==================== Agent 探针控制台 ====================

export async function fetchAgentReports(pendingOnly: boolean): Promise<AgentListResponse> {
  const response = await httpClient.get<AgentListResponse>('/agent/reports', {
    params: { pendingOnly, limit: 200 },
  });
  return response.data;
}

export async function ingestAgentReports(
  reportIds: number[],
  defaultSite: string,
): Promise<{ ingested: number; message: string }> {
  const response = await httpClient.post<{ ingested: number; message: string }>('/agent/ingest', {
    reportIds,
    defaultSite,
  });
  return response.data;
}

// ==================== 系统用户管理 ====================

export async function fetchUserList(): Promise<{ items: UserItem[] }> {
  const response = await httpClient.get<{ items: UserItem[] }>('/users');
  return response.data;
}

export async function createUserAccount(payload: {
  username: string;
  password: string;
  realName: string;
  role: string;
  assignedSite: string;
}): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>('/users', payload);
  return response.data;
}

export async function updateUserAccount(
  username: string,
  payload: { realName: string; role: string; assignedSite: string },
): Promise<{ message: string }> {
  const response = await httpClient.put<{ message: string }>(`/users/${encodeURIComponent(username)}`, payload);
  return response.data;
}

export async function resetUserPassword(
  username: string,
): Promise<{ temporaryPassword: string; message: string }> {
  const response = await httpClient.post<{ temporaryPassword: string; message: string }>(
    `/users/${encodeURIComponent(username)}/reset-password`,
  );
  return response.data;
}

export async function deleteUserAccount(username: string): Promise<{ message: string }> {
  const response = await httpClient.delete<{ message: string }>(`/users/${encodeURIComponent(username)}`);
  return response.data;
}
