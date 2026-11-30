export interface AuthUser {
  userId: number;
  username: string;
  realName: string;
  role: string;
  assignedSite: string;
  isAdmin: boolean;
  canEditAssets: boolean;
  canDeleteAssets: boolean;
  canManageSystem: boolean;
}

export interface LoginResponse {
  token: string;
  expiresAt: string;
  user: AuthUser;
}

export interface Asset {
  swNo: string;
  site: string;
  department: string;
  deviceType: string;
  status: string;
  ownerName: string;
  hostName: string;
  hostSN: string;
  brand: string;
  model: string;
  processor: string;
  ram: string;
  memoryType: string;
  memoryDetail: string;
  memorySlots: string;
  hardDisk: string;
  diskType: string;
  diskModel: string;
  diskSerials: string;
  videoController: string;
  monitor: string;
  battery: string;
  lastBoot: string;
  os: string;
  antivirus: string;
  buyDate: string;
  buyPrice: number | null;
  warranty: string;
  warrantyLevel: string;
  vendor: string;
  poNumber: string;
  invoiceNo: string;
  remark: string;
  assetName: string;
  ipAddress: string;
  macAddress: string;
  floor: string;
  cabinet: string;
  vlan: string;
  gateway: string;
  netStatus: string;
  pingLatency: number | null;
  lastCheckTime: string | null;
  networkMode: string;
  inTune: string;
  automox: string;
  canUpgradeToWin11: string;
  hardwareIntegrityRate: number;
  ssdRemainingLifePercent: number | null;
  bsodCount30d: number | null;
  primaryUser14d: string;
  lastNetworkSeen: string | null;
  agentLastSeen: string | null;
  updatedAt: string | null;
  deletedAt: string | null;
}

export interface AssetLog {
  logId: number;
  swNo: string;
  actionType: string;
  changeDetails: string;
  operator: string;
  logTime: string | null;
}

export interface AssetSoftwareItem {
  softwareId: number;
  swNo: string;
  displayName: string;
  displayVersion: string;
  publisher: string;
}

export interface AssetImportResult {
  dryRun: boolean;
  totalRows: number;
  created: number;
  updated: number;
  skipped: number;
  warnings: string[];
  previewRows?: Asset[];
  message: string;
}

export interface HandoverDocument {
  docTitle: string;
  docType: 'transfer' | 'offboarding';
  fromOwner: string;
  fromDept: string;
  toOwner: string;
  toDept: string;
  targetSite: string;
  targetStatus: string;
  operator: string;
  handoverDate: string;
  remark: string;
  assets: Asset[];
}

export interface TransferCompletedDetail {
  asset: Asset;
  toOwner: string;
  toDept: string;
  toSite: string;
  toStatus: string;
  remark: string;
}

export interface PagedAssets {
  items: Asset[];
  total: number;
  page: number;
  pageSize: number;
}

export interface AssetKpiSummary {
  total: number;
  inUse: number;
  idle: number;
  spare: number;
  inRepair: number;
  borrowed: number;
  retired: number;
  onlineAgent: number;
  riskHealth: number;
}

export interface NetworkKpiSummary {
  total: number;
  online: number;
  offline: number;
  abnormal: number;
  onlineRate: number;
}

export interface TransferPayload {
  toOwner: string;
  toEmpNo?: string;
  toTitle?: string;
  toDept?: string;
  toSite?: string;
  toStatus?: string;
  remark?: string;
}

export interface ProbeResult {
  target: string;
  online: boolean;
  netStatus: string;
  latencyMs: number | null;
  openPorts: string;
}

export interface AgentReport {
  reportId: number;
  hostName: string;
  hostSN: string;
  ipAddress: string;
  sourceIp: string;
  receivedAt: string;
  ingested: boolean;
  ingestedAt: string | null;
  ingestedBy: string;
  matchedSwNo: string;
  statusText: string;
  canIngest: boolean;
}

export interface AgentKpiSummary {
  totalReports: number;
  pendingCount: number;
  ingestedCount: number;
  distinctHosts: number;
}

export interface AgentListResponse {
  items: AgentReport[];
  kpi: AgentKpiSummary;
  agentPort: string;
  tokenReady: boolean;
}

export interface NameCount {
  name: string;
  count: number;
}

export interface DashboardData {
  kpi: AssetKpiSummary;
  totalBuyValue: number;
  networkKpi: NetworkKpiSummary;
  bySite: NameCount[];
  byDepartment: NameCount[];
  byDeviceType: NameCount[];
  byStatus: NameCount[];
  recentLogs: AssetLog[];
}

export interface UserItem {
  userId: number;
  username: string;
  realName: string;
  role: string;
  assignedSite: string;
}

export interface MetaOptions {
  sites: string[];
  departments: string[];
  deviceTypes: string[];
  statuses: string[];
  brands: string[];
  roles: string[];
}
