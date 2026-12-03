import { httpClient } from './client';
import type {
  AnomalyListResponse,
  AuthorizedUsbDevice,
  ClassificationDryRunDiff,
  ClassificationOverviewResponse,
  ClassificationRule,
  DiscoveredHostResult,
  OsMigrationResponse,
  ReutilizationMatchResult,
  ReutilizationPoolResponse,
  SoftwareOverviewResponse,
  SoftwarePolicy,
  SubnetScanResponse,
  SubnetZoneRule,
  UsbOverviewResponse,
} from '@/types/phase3';

// ==================== 1. 局域网主动扫描 ====================

export async function runSubnetScan(targetRange: string, concurrency = 32): Promise<SubnetScanResponse> {
  const response = await httpClient.post<SubnetScanResponse>(
    '/discovery/scan',
    {
      targetRange,
      concurrency,
    },
    { timeout: 120000 },
  );
  return response.data;
}

export async function ingestDiscoveredHosts(
  hosts: DiscoveredHostResult[],
  site: string,
): Promise<{ ingested: number; message: string }> {
  const response = await httpClient.post<{ ingested: number; message: string }>('/discovery/ingest', {
    hosts,
    site,
  });
  return response.data;
}

// ==================== 2. 软件与商业授权 ====================

export async function fetchSoftwareOverview(search?: string): Promise<SoftwareOverviewResponse> {
  const response = await httpClient.get<SoftwareOverviewResponse>('/software/overview', {
    params: { search },
  });
  return response.data;
}

export async function createSoftwarePolicy(payload: Partial<SoftwarePolicy>): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>('/software/policies', payload);
  return response.data;
}

export async function deleteSoftwarePolicy(policyId: number): Promise<{ message: string }> {
  const response = await httpClient.delete<{ message: string }>(`/software/policies/${policyId}`);
  return response.data;
}

// ==================== 3. USB 移动介质防泄密取证 ====================

export async function fetchUsbOverview(params: {
  onlyUnauthorized?: boolean;
  search?: string;
}): Promise<UsbOverviewResponse> {
  const response = await httpClient.get<UsbOverviewResponse>('/usb/overview', { params });
  return response.data;
}

export async function addUsbWhitelist(payload: Partial<AuthorizedUsbDevice>): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>('/usb/whitelist', payload);
  return response.data;
}

export async function deleteUsbWhitelist(whitelistId: number): Promise<{ message: string }> {
  const response = await httpClient.delete<{ message: string }>(`/usb/whitelist/${whitelistId}`);
  return response.data;
}

// ==================== 4. 风险与异常预警 ====================

export async function fetchAnomalies(): Promise<AnomalyListResponse> {
  const response = await httpClient.get<AnomalyListResponse>('/anomalies');
  return response.data;
}

// ==================== 5. Win11 OS 迁移评估 ====================

export async function fetchOsMigrationReport(): Promise<OsMigrationResponse> {
  const response = await httpClient.get<OsMigrationResponse>('/os-migration');
  return response.data;
}

// ==================== 6. 闲置资产盘活 ====================

export async function fetchReutilizationPool(): Promise<ReutilizationPoolResponse> {
  const response = await httpClient.get<ReutilizationPoolResponse>('/reutilization/pool');
  return response.data;
}

export async function matchReutilizationDemand(payload: {
  applicantName: string;
  department: string;
  deviceType: string;
  minRamGb: number;
}): Promise<ReutilizationMatchResult> {
  const response = await httpClient.post<ReutilizationMatchResult>('/reutilization/match', payload);
  return response.data;
}

// ==================== 7. CMDB 自动分类与网段规划 ====================

export async function fetchClassificationOverview(): Promise<ClassificationOverviewResponse> {
  const response = await httpClient.get<ClassificationOverviewResponse>('/classification/overview');
  return response.data;
}

export async function createClassificationRule(payload: Partial<ClassificationRule>): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>('/classification/rules', payload);
  return response.data;
}

export async function deleteClassificationRule(ruleId: number): Promise<{ message: string }> {
  const response = await httpClient.delete<{ message: string }>(`/classification/rules/${ruleId}`);
  return response.data;
}

export async function createSubnetZone(payload: Partial<SubnetZoneRule>): Promise<{ message: string }> {
  const response = await httpClient.post<{ message: string }>('/classification/subnets', payload);
  return response.data;
}

export async function deleteSubnetZone(subnetId: number): Promise<{ message: string }> {
  const response = await httpClient.delete<{ message: string }>(`/classification/subnets/${subnetId}`);
  return response.data;
}

export async function dryRunClassification(): Promise<{
  evaluatedCount: number;
  changedCount: number;
  diffs: ClassificationDryRunDiff[];
}> {
  const response = await httpClient.post<{
    evaluatedCount: number;
    changedCount: number;
    diffs: ClassificationDryRunDiff[];
  }>('/classification/dry-run');
  return response.data;
}

export async function applyClassificationBatch(
  diffs: ClassificationDryRunDiff[],
): Promise<{ applied: number; message: string }> {
  const response = await httpClient.post<{ applied: number; message: string }>('/classification/apply', {
    diffs,
  });
  return response.data;
}
