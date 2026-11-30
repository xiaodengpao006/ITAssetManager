<script setup lang="ts">
import { computed, h, onMounted, ref } from 'vue';
import { useDebounceFn } from '@vueuse/core';
import {
  NButton,
  NCheckbox,
  NDataTable,
  NInput,
  NPagination,
  NSelect,
  NTag,
  useDialog,
  useMessage,
  type DataTableColumns,
  type DataTableRowKey,
  type DataTableSortState,
} from 'naive-ui';
import { Download, Plus, QrCode, RefreshCw, Search, Trash2, Upload } from 'lucide-vue-next';
import {
  batchSoftDeleteAssets,
  downloadAssetsExcel,
  fetchAssetKpi,
  fetchAssetList,
  fetchMetaOptions,
} from '@/api/services';
import type {
  Asset,
  AssetKpiSummary,
  HandoverDocument,
  MetaOptions,
  TransferCompletedDetail,
} from '@/types/api';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';
import AssetDetailDrawer from '@/components/AssetDetailDrawer.vue';
import AssetFormModal from '@/components/AssetFormModal.vue';
import AssetImportModal from '@/components/AssetImportModal.vue';
import TransferModal from '@/components/TransferModal.vue';
import QrLabelModal from '@/components/QrLabelModal.vue';
import HandoverSheetModal from '@/components/HandoverSheetModal.vue';

const message = useMessage();
const dialog = useDialog();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const exporting = ref<boolean>(false);
const assetList = ref<Asset[]>([]);
const totalCount = ref<number>(0);
const kpiSummary = ref<AssetKpiSummary | null>(null);
const metaOptions = ref<MetaOptions | null>(null);

// 筛选与服务端排序条件
const filterSite = ref<string | null>(null);
const filterDepartment = ref<string | null>(null);
const filterDeviceType = ref<string | null>(null);
const filterStatus = ref<string | null>(null);
const searchKeyword = ref<string>('');
const showRetired = ref<boolean>(false);
const currentPage = ref<number>(1);
const pageSize = ref<number>(50);
const sortBy = ref<string>('updatedAt');
const sortDesc = ref<boolean>(true);

// 单调递增请求序号，丢弃晚返回的过期异步响应，消除快速筛选竞态
let latestLoadSequence = 0;

// 多选与弹窗状态
const checkedRowKeys = ref<DataTableRowKey[]>([]);
const showDetailDrawer = ref<boolean>(false);
const activeSwNo = ref<string>('');
const showFormModal = ref<boolean>(false);
const editingAsset = ref<Asset | null>(null);
const showImportModal = ref<boolean>(false);
const showTransferModal = ref<boolean>(false);
const transferAsset = ref<Asset | null>(null);
const showQrModal = ref<boolean>(false);
const qrAsset = ref<Asset | null>(null);
const qrBatchAssets = ref<Asset[]>([]);
const showHandoverModal = ref<boolean>(false);
const handoverDoc = ref<HandoverDocument | null>(null);

const selectedAssets = computed<Asset[]>(() => {
  const checkedSet = new Set(checkedRowKeys.value.map(String));
  return assetList.value.filter((item) => checkedSet.has(item.swNo));
});

const siteSelectOptions = computed(() =>
  (metaOptions.value?.sites || []).map((v) => ({ label: v, value: v })),
);
const deptSelectOptions = computed(() =>
  (metaOptions.value?.departments || []).map((v) => ({ label: v, value: v })),
);
const typeSelectOptions = computed(() =>
  (metaOptions.value?.deviceTypes || []).map((v) => ({ label: v, value: v })),
);
const statusSelectOptions = computed(() =>
  (metaOptions.value?.statuses || []).map((v) => ({ label: v, value: v })),
);

function getStatusTagType(status: string): 'success' | 'warning' | 'error' | 'info' | 'default' {
  if (status === '在用') return 'success';
  if (status === '闲置' || status === '备用') return 'info';
  if (status === '维修中' || status === '借出') return 'warning';
  if (status === '报废') return 'error';
  return 'default';
}

const tableColumns: DataTableColumns<Asset> = [
  { type: 'selection', fixed: 'left' },
  {
    title: '资产编号',
    key: 'swNo',
    width: 125,
    fixed: 'left',
    sorter: true,
    render: (row) =>
      h(
        'button',
        {
          class: 'tabular-nums-mono font-semibold text-[var(--accent-primary)] hover:underline text-left',
          onClick: () => openDetail(row.swNo),
        },
        row.swNo,
      ),
  },
  {
    title: '状态',
    key: 'status',
    width: 86,
    sorter: true,
    render: (row) =>
      h(NTag, { size: 'small', bordered: false, type: getStatusTagType(row.status) }, { default: () => row.status || '-' }),
  },
  { title: '厂区', key: 'site', width: 82, sorter: true, ellipsis: { tooltip: true } },
  { title: '使用部门', key: 'department', width: 118, sorter: true, ellipsis: { tooltip: true } },
  { title: '责任人', key: 'ownerName', width: 96, sorter: true, ellipsis: { tooltip: true } },
  { title: '设备类型', key: 'deviceType', width: 100, sorter: true },
  {
    title: '品牌 / 型号',
    key: 'model',
    width: 170,
    ellipsis: { tooltip: true },
    render: (row) => `${row.brand || ''} ${row.model || ''}`.trim() || '-',
  },
  {
    title: '主机名',
    key: 'hostName',
    width: 132,
    sorter: true,
    ellipsis: { tooltip: true },
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.hostName || '-'),
  },
  {
    title: 'IP 地址',
    key: 'ipAddress',
    width: 130,
    sorter: true,
    ellipsis: { tooltip: true },
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.ipAddress || '-'),
  },
  {
    title: 'SSD / 蓝屏',
    key: 'telemetry',
    width: 112,
    render: (row) => {
      const ssdText = row.ssdRemainingLifePercent !== null ? `${row.ssdRemainingLifePercent}%` : '-';
      const bsodText = row.bsodCount30d !== null ? `${row.bsodCount30d}` : '-';
      const isRisk =
        (row.ssdRemainingLifePercent !== null && row.ssdRemainingLifePercent <= 30) ||
        (row.bsodCount30d !== null && row.bsodCount30d >= 3);
      return h(
        'span',
        { class: `tabular-nums-mono text-xs ${isRisk ? 'text-rose-500 font-semibold' : 'text-[var(--text-muted)]'}` },
        `${ssdText} / ${bsodText}`,
      );
    },
  },
  {
    title: '操作',
    key: 'actions',
    width: 210,
    fixed: 'right',
    render: (row) =>
      h('div', { class: 'flex items-center gap-1.5' }, [
        h(
          NButton,
          { size: 'tiny', secondary: true, onClick: () => openDetail(row.swNo) },
          { default: () => '查看详情' },
        ),
        authStore.canEditAssets
          ? h(
              NButton,
              { size: 'tiny', secondary: true, onClick: () => openEditModal(row) },
              { default: () => '编辑设备' },
            )
          : null,
        authStore.canEditAssets
          ? h(
              NButton,
              { size: 'tiny', quaternary: true, onClick: () => openTransferModal(row) },
              { default: () => '办理转移' },
            )
          : null,
      ]),
  },
];

function buildQueryParams() {
  return {
    site: filterSite.value || undefined,
    department: filterDepartment.value || undefined,
    deviceType: filterDeviceType.value || undefined,
    status: filterStatus.value || undefined,
    search: searchKeyword.value.trim() || undefined,
    showRetired: showRetired.value,
    page: currentPage.value,
    pageSize: pageSize.value,
    sortBy: sortBy.value,
    sortDesc: sortDesc.value,
  };
}

async function loadData(): Promise<void> {
  const requestSeq = ++latestLoadSequence;
  loading.value = true;
  try {
    const [pagedResult, kpiResult] = await Promise.all([
      fetchAssetList(buildQueryParams()),
      fetchAssetKpi(),
    ]);
    if (requestSeq !== latestLoadSequence) {
      return;
    }
    assetList.value = pagedResult.items;
    totalCount.value = pagedResult.total;
    kpiSummary.value = kpiResult;
  } catch (error) {
    if (requestSeq === latestLoadSequence) {
      message.error((error as Error).message);
    }
  } finally {
    if (requestSeq === latestLoadSequence) {
      loading.value = false;
    }
  }
}

function handleFilterChange(): void {
  checkedRowKeys.value = [];
  currentPage.value = 1;
  void loadData();
}

function handlePageChange(): void {
  checkedRowKeys.value = [];
  void loadData();
}

const debouncedSearchFilter = useDebounceFn(() => {
  handleFilterChange();
}, 300);

function handleSorterChange(sorter: DataTableSortState | DataTableSortState[] | null): void {
  checkedRowKeys.value = [];
  currentPage.value = 1;
  if (!sorter || Array.isArray(sorter) || !sorter.order) {
    sortBy.value = 'updatedAt';
    sortDesc.value = true;
  } else {
    sortBy.value = String(sorter.columnKey);
    sortDesc.value = sorter.order === 'descend';
  }
  void loadData();
}

function handleKpiClick(targetStatus: string | null): void {
  filterStatus.value = targetStatus;
  if (targetStatus === '报废') {
    showRetired.value = true;
  }
  handleFilterChange();
}

function resetFilters(): void {
  filterSite.value = null;
  filterDepartment.value = null;
  filterDeviceType.value = null;
  filterStatus.value = null;
  searchKeyword.value = '';
  showRetired.value = false;
  sortBy.value = 'updatedAt';
  sortDesc.value = true;
  checkedRowKeys.value = [];
  currentPage.value = 1;
  void loadData();
}

function openDetail(swNo: string): void {
  activeSwNo.value = swNo;
  showDetailDrawer.value = true;
}

function openCreateModal(): void {
  editingAsset.value = null;
  showFormModal.value = true;
}

function openEditModal(asset: Asset): void {
  editingAsset.value = asset;
  showFormModal.value = true;
}

function openTransferModal(asset: Asset): void {
  transferAsset.value = asset;
  showTransferModal.value = true;
}

function openQrModal(asset: Asset): void {
  qrBatchAssets.value = [];
  qrAsset.value = asset;
  showQrModal.value = true;
}

function openBatchQrModal(): void {
  if (selectedAssets.value.length === 0) {
    message.warning('请先勾选需要打印标签的资产');
    return;
  }
  qrAsset.value = null;
  qrBatchAssets.value = [...selectedAssets.value];
  showQrModal.value = true;
}

async function handleImported(): Promise<void> {
  try {
    metaOptions.value = await fetchMetaOptions();
  } catch {
    // 忽略字典刷新失败
  }
  await loadData();
}

function handleTransferred(detail: TransferCompletedDetail): void {
  void loadData();
  handoverDoc.value = {
    docTitle: 'IT 固定资产转移交接确认单',
    docType: 'transfer',
    fromOwner: detail.asset.ownerName,
    fromDept: detail.asset.department,
    toOwner: detail.toOwner,
    toDept: detail.toDept,
    targetSite: detail.toSite || detail.asset.site,
    targetStatus: detail.toStatus || '在用',
    operator: authStore.currentUser?.realName || authStore.currentUser?.username || 'IT',
    handoverDate: new Date().toISOString().slice(0, 10),
    remark: detail.remark,
    assets: [detail.asset],
  };
  showHandoverModal.value = true;
}

async function handleExportExcel(): Promise<void> {
  exporting.value = true;
  try {
    await downloadAssetsExcel(buildQueryParams(), false);
    message.success('台账 Excel 报表已开始下载');
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    exporting.value = false;
  }
}

function handleBatchDelete(): void {
  const swNoList = checkedRowKeys.value.map(String);
  if (swNoList.length === 0) return;
  dialog.warning({
    title: '确认移入回收站',
    content: `确定将选中的 ${swNoList.length} 台资产移入回收站吗？后续可随时在回收站恢复。`,
    positiveText: '移入回收',
    negativeText: '取消操作',
    onPositiveClick: async () => {
      try {
        const res = await batchSoftDeleteAssets(swNoList);
        message.success(res.message);
        checkedRowKeys.value = [];
        await loadData();
      } catch (error) {
        message.error((error as Error).message);
      }
    },
  });
}

onMounted(async () => {
  try {
    metaOptions.value = await fetchMetaOptions();
  } catch {
    // 忽略字典加载失败，不影响主表加载
  }
  await loadData();
});
</script>

<template>
  <WorkbenchLayout>
    <!-- 顶部 KPI 交互筛选胶囊 -->
    <template #kpi>
      <div class="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-6 gap-2.5">
        <div
          class="kpi-capsule kpi-capsule-clickable"
          :class="{ 'kpi-capsule-active': filterStatus === null }"
          @click="handleKpiClick(null)"
        >
          <div class="text-[11px] text-[var(--text-muted)]">全部资产</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ kpiSummary?.total ?? '-' }}</div>
        </div>
        <div
          class="kpi-capsule kpi-capsule-clickable"
          :class="{ 'kpi-capsule-active': filterStatus === '在用' }"
          @click="handleKpiClick('在用')"
        >
          <div class="text-[11px] text-[var(--text-muted)]">在用设备</div>
          <div class="text-xl font-bold mt-1 text-emerald-500 tabular-nums-mono">{{ kpiSummary?.inUse ?? '-' }}</div>
        </div>
        <div
          class="kpi-capsule kpi-capsule-clickable"
          :class="{ 'kpi-capsule-active': filterStatus === '闲置' }"
          @click="handleKpiClick('闲置')"
        >
          <div class="text-[11px] text-[var(--text-muted)]">闲置库存</div>
          <div class="text-xl font-bold mt-1 text-sky-500 tabular-nums-mono">{{ kpiSummary?.idle ?? '-' }}</div>
        </div>
        <div
          class="kpi-capsule kpi-capsule-clickable"
          :class="{ 'kpi-capsule-active': filterStatus === '备用' }"
          @click="handleKpiClick('备用')"
        >
          <div class="text-[11px] text-[var(--text-muted)]">备用机池</div>
          <div class="text-xl font-bold mt-1 text-indigo-500 tabular-nums-mono">{{ kpiSummary?.spare ?? '-' }}</div>
        </div>
        <div
          class="kpi-capsule kpi-capsule-clickable"
          :class="{ 'kpi-capsule-active': filterStatus === '维修中' }"
          @click="handleKpiClick('维修中')"
        >
          <div class="text-[11px] text-[var(--text-muted)]">维修保障</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">{{ kpiSummary?.inRepair ?? '-' }}</div>
        </div>
        <div
          class="kpi-capsule kpi-capsule-clickable"
          :class="{ 'kpi-capsule-active': filterStatus === '报废' }"
          @click="handleKpiClick('报废')"
        >
          <div class="text-[11px] text-[var(--text-muted)]">报废归档</div>
          <div class="text-xl font-bold mt-1 text-rose-500 tabular-nums-mono">{{ kpiSummary?.retired ?? '-' }}</div>
        </div>
      </div>
    </template>

    <!-- 左侧筛选条件 -->
    <template #filter>
      <NInput
        v-model:value="searchKeyword"
        size="small"
        clearable
        placeholder="搜索编号/责任人/主机名/SN/IP..."
        class="w-[230px]"
        @update:value="debouncedSearchFilter"
        @keyup.enter="handleFilterChange"
        @clear="handleFilterChange"
      >
        <template #prefix><Search :size="14" class="text-[var(--text-muted)]" /></template>
      </NInput>

      <NSelect
        v-model:value="filterSite"
        size="small"
        clearable
        placeholder="厂区"
        :options="siteSelectOptions"
        class="w-[110px]"
        @update:value="handleFilterChange"
      />
      <NSelect
        v-model:value="filterDepartment"
        size="small"
        clearable
        filterable
        placeholder="使用部门"
        :options="deptSelectOptions"
        class="w-[130px]"
        @update:value="handleFilterChange"
      />
      <NSelect
        v-model:value="filterDeviceType"
        size="small"
        clearable
        placeholder="设备类型"
        :options="typeSelectOptions"
        class="w-[120px]"
        @update:value="handleFilterChange"
      />
      <NSelect
        v-model:value="filterStatus"
        size="small"
        clearable
        placeholder="资产状态"
        :options="statusSelectOptions"
        class="w-[105px]"
        @update:value="handleFilterChange"
      />
      <NCheckbox v-model:checked="showRetired" size="small" @update:checked="handleFilterChange">
        含报废
      </NCheckbox>
      <NButton size="small" quaternary @click="resetFilters">重置筛选</NButton>
    </template>

    <!-- 右侧严格四字操作按钮 -->
    <template #actions>
      <NButton v-if="authStore.canEditAssets" size="small" type="primary" @click="openCreateModal">
        <template #icon><Plus :size="14" /></template>
        新增设备
      </NButton>
      <NButton v-if="authStore.canEditAssets" size="small" secondary @click="showImportModal = true">
        <template #icon><Upload :size="14" /></template>
        批量导入
      </NButton>
      <NButton size="small" secondary :loading="exporting" @click="handleExportExcel">
        <template #icon><Download :size="14" /></template>
        导出台账
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadData">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <!-- 主数据表（启用服务端排序） -->
    <NDataTable
      v-model:checked-row-keys="checkedRowKeys"
      remote
      :columns="tableColumns"
      :data="assetList"
      :loading="loading"
      :row-key="(row: Asset) => row.swNo"
      :bordered="false"
      :single-line="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
      :scroll-x="1510"
      @update:sorter="handleSorterChange"
    />

    <!-- 多选底部悬浮操作坞 -->
    <template v-if="checkedRowKeys.length > 0" #floatingDock>
      <div class="floating-dock px-4 py-2 flex items-center gap-2.5">
        <span class="text-xs font-semibold tabular-nums-mono">
          已选 {{ checkedRowKeys.length }} 台设备
        </span>
        <NButton size="tiny" type="primary" secondary @click="openBatchQrModal">
          <template #icon><QrCode :size="13" /></template>
          批量打标
        </NButton>
        <NButton
          v-if="authStore.canEditAssets"
          size="tiny"
          type="error"
          secondary
          @click="handleBatchDelete"
        >
          <template #icon><Trash2 :size="13" /></template>
          移入回收
        </NButton>
        <NButton size="tiny" quaternary @click="checkedRowKeys = []">取消选择</NButton>
      </div>
    </template>

    <!-- 底部分页 -->
    <template #footer>
      <span class="tabular-nums-mono">共匹配 {{ totalCount }} 台资产</span>
      <NPagination
        v-model:page="currentPage"
        v-model:page-size="pageSize"
        :item-count="totalCount"
        :page-sizes="[20, 50, 100, 200]"
        show-size-picker
        size="small"
        @update:page="handlePageChange"
        @update:page-size="handleFilterChange"
      />
    </template>
  </WorkbenchLayout>

  <AssetDetailDrawer
    v-model:show="showDetailDrawer"
    :sw-no="activeSwNo"
    @edit="openEditModal"
    @transfer="openTransferModal"
    @print-label="openQrModal"
    @probed="loadData"
  />
  <AssetFormModal
    v-model:show="showFormModal"
    :editing-asset="editingAsset"
    :meta-options="metaOptions"
    @saved="loadData"
  />
  <AssetImportModal v-model:show="showImportModal" @imported="handleImported" />
  <TransferModal
    v-model:show="showTransferModal"
    :asset="transferAsset"
    @transferred="handleTransferred"
  />
  <QrLabelModal v-model:show="showQrModal" :asset="qrAsset" :assets="qrBatchAssets" />
  <HandoverSheetModal v-model:show="showHandoverModal" :document-data="handoverDoc" />
</template>
