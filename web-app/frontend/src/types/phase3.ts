/** Phase 3 七大高级工作台类型契约（扫描、授权、取证、预警、迁移、盘活、分类） */
import type { Asset } from './api';

export interface DiscoveredHostResult {
  ipAddress: string;
  hostName: string;
  latencyMs: number;
  openPorts: string;
  guessedDeviceType: string;
  matchedSwNo: string;
  isKnownAsset: boolean;
}

export interface SubnetScanResponse {
  scannedCount: number;
  onlineCount: number;
  newCount: number;
  items: DiscoveredHostResult[];
}

export interface SoftwareAggregateItem {
  displayName: string;
  publisher: string;
  installCount: number;
  matchedPolicy: string;
  policyType: 'Blacklist' | 'License' | 'Normal';
  riskLevel: string;
  maxSeats: number;
  isOverSeated: boolean;
}

export interface SoftwarePolicy {
  policyId: number;
  softwarePattern: string;
  policyType: 'Blacklist' | 'License';
  maxSeats: number;
  riskLevel: string;
  remark: string;
  updatedAt: string | null;
}

export interface SoftwareLicenseRecord {
  licenseId: number;
  softwareName: string;
  publisher: string;
  licenseType: string;
  totalSeats: number;
  purchaseCost: number;
}

export interface SoftwareOverviewResponse {
  software: SoftwareAggregateItem[];
  policies: SoftwarePolicy[];
  licenses: SoftwareLicenseRecord[];
  kpi: {
    distinctSoftware: number;
    blacklistHits: number;
    overSeatCount: number;
    policyCount: number;
  };
}

export interface UsbAuditLog {
  logId: number;
  swNo: string;
  hostName: string;
  deviceName: string;
  deviceSerial: string;
  vendorId: string;
  driveLetter: string;
  volumeLabel: string;
  firstConnected: string | null;
  lastConnected: string | null;
  lastUser: string;
  isAuthorized: boolean;
}

export interface AuthorizedUsbDevice {
  id: number;
  deviceSerial: string;
  deviceName: string;
  capacity: string;
  assignedTo: string;
  department: string;
  securityLevel: string;
  operator: string;
  remark: string;
  createdAt: string | null;
}

export interface UsbOverviewResponse {
  logs: UsbAuditLog[];
  whitelist: AuthorizedUsbDevice[];
  kpi: {
    totalLogs: number;
    unauthorizedCount: number;
    whitelistCount: number;
  };
}

export interface AssetAnomalyRecord {
  swNo: string;
  ownerName: string;
  department: string;
  site: string;
  deviceType: string;
  severity: '高危' | '中危' | '提示';
  category: string;
  description: string;
  suggestion: string;
}

export interface AnomalyListResponse {
  items: AssetAnomalyRecord[];
  kpi: {
    total: number;
    high: number;
    medium: number;
    tip: number;
  };
}

export interface OsMigrationItem {
  swNo: string;
  ownerName: string;
  department: string;
  site: string;
  hostName: string;
  os: string;
  processor: string;
  ram: string;
  ageYears: number;
  readiness: string;
  advice: string;
  needReplace: boolean;
  estimatedCost: number;
}

export interface OsMigrationResponse {
  items: OsMigrationItem[];
  kpi: {
    total: number;
    win11Compliant: number;
    win10Upgradable: number;
    win10Replace: number;
    legacyEol: number;
    estimatedBudget: number;
  };
}

export interface ReutilizationPoolResponse {
  items: Asset[];
  kpi: {
    idleCount: number;
    totalOriginalValue: number;
    estimatedNetValue: number;
    highSpecCount: number;
  };
}

export interface ReutilizationMatchResult {
  found: boolean;
  recommendedAsset: Asset | null;
  matchScore: number;
  estimatedSavings: number;
  headline: string;
}

export interface ClassificationRule {
  ruleId: number;
  ruleName: string;
  priority: number;
  isEnabled: boolean;
  description: string;
  manufacturerPattern: string;
  modelPattern: string;
  hostnamePattern: string;
  targetDeviceType: string;
  targetNetworkMode: string;
  confidence: number;
}

export interface SubnetZoneRule {
  subnetId: number;
  subnetCidr: string;
  zoneName: string;
  site: string;
  department: string;
  networkMode: string;
  defaultDeviceType: string;
  securityLevel: string;
  remark: string;
  isEnabled: boolean;
}

export interface ClassificationDryRunDiff {
  swNo: string;
  hostName: string;
  ipAddress: string;
  oldDeviceType: string;
  newDeviceType: string;
  oldNetworkMode: string;
  newNetworkMode: string;
  matchedRuleName: string;
  confidence: number;
  changeSummary: string;
}

export interface ClassificationOverviewResponse {
  rules: ClassificationRule[];
  subnets: SubnetZoneRule[];
}
