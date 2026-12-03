<script setup lang="ts">
import { h, onMounted, ref } from 'vue';
import {
  NButton,
  NDataTable,
  NInput,
  NPagination,
  NSelect,
  NTag,
  useMessage,
  type DataTableColumns,
} from 'naive-ui';
import { Activity, Download, Plus, RefreshCw, Search } from 'lucide-vue-next';
import {
  downloadAssetsExcel,
  fetchMetaOptions,
  fetchNetworkDeviceKpi,
  fetchNetworkDeviceList,
  probeSingleAssetNetwork,
  runNetworkDevicesBatchCheck,
} from '@/api/services';
import type { Asset, HandoverDocument, MetaOptions, NetworkKpiSummary, TransferCompletedDetail } from '@/types/api';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';
import AssetDetailDrawer from '@/components/AssetDetailDrawer.vue';
import AssetFormModal from '@/components/AssetFormModal.vue';
import TransferModal from '@/components/TransferModal.vue';
import QrLabelModal from '@/components/QrLabelModal.vue';
import HandoverSheetModal from '@/components/HandoverSheetModal.vue';

const message = useMessage();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const checkingAll = ref<boolean>(false);
const deviceList = ref<Asset[]>([]);
const totalCount = ref<number>(0);
const netKpi = ref<NetworkKpiSummary | null>(null);
const metaOptions = ref<MetaOptions | null>(null);

const filterDeviceType = ref<string | null>(null);
const filterNetStatus = ref<string | null>(null);
const searchKeyword = ref<string>('');
const currentPage = ref<number>(1);
const pageSize = ref<number>(50);

const showDetailDrawer = ref<boolean>(false);
const activeSwNo = ref<string>('');
const showFormModal = ref<boolean>(false);
const editingAsset = ref<Asset | null>(null);
const showTransferModal = ref<boolean>(false);
const transferAsset = ref<Asset | null>(null);
const showQrModal = ref<boolean>(false);
const qrAsset = ref<Asset | null>(null);
const showHandoverModal = ref<boolean>(false);
const handoverDoc = ref<HandoverDocument | null>(null);

function handleTransferred(detail: TransferCompletedDetail): void {
  void loadData();
  handoverDoc.value = {
    docTitle: 'IT 网络设施转移交接确认单',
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

function openDeviceAdminPage(rawIpAddress: string): void {
  const firstHost = rawIpAddress.split(/[;,/\s]+/)[0]?.trim() || '';
  if (!firstHost) {
    message.warning('该设备未记录可访问的 IP 地址');
    return;
  }
  const targetUrl = /^https?:\/\//i.test(firstHost) ? firstHost : `http://${firstHost}`;
  window.open(targetUrl, '_blank', 'noopener,noreferrer');
}

const networkTypeOptions = ['路由器', '交换机', '打印机', '防火墙', '无线AP', '网络存储'].map((v) => ({
  label: v,
  value: v,
}));

const netStatusOptions = ['在线', '离线', '异常', '未知'].map((v) => ({ label: v, value: v }));

const columns: DataTableColumns<Asset> = [
  {
    title: '资产编号',
    key: 'swNo',
    width: 118,
    render: (row) => h('span', { class: 'tabular-nums-mono font-semibold text-[var(--accent-primary)]' }, row.swNo),
  },
  {
    title: '网络状态',
    key: 'netStatus',
    width: 90,
    render: (row) => {
      const type =
        row.netStatus === '在线'
          ? 'success'
          : row.netStatus === '离线'
            ? 'error'
            : row.netStatus === '异常'
              ? 'warning'
              : 'default';
      return h(NTag, { size: 'small', bordered: false, type }, { default: () => row.netStatus || '未知' });
    },
  },
  { title: '设备类型', key: 'deviceType', width: 92 },
  {
    title: '设备名称',
    key: 'assetName',
    width: 150,
    ellipsis: { tooltip: true },
    render: (row) => row.assetName || row.hostName || '-',
  },
  {
    title: 'IP 地址',
    key: 'ipAddress',
    width: 135,
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.ipAddress || '-'),
  },
  {
    title: '延迟',
    key: 'pingLatency',
    width: 82,
    render: (row) =>
      h('span', { class: 'tabular-nums-mono text-xs' }, row.pingLatency !== null ? `${row.pingLatency} ms` : '-'),
  },
  { title: '厂区 / 楼层', key: 'location', width: 115, render: (row) => `${row.site || '-'} ${row.floor || ''}` },
  { title: '品牌型号', key: 'model', width: 150, ellipsis: { tooltip: true }, render: (row) => `${row.brand} ${row.model}` },
  {
    title: '操作',
    key: 'actions',
    width: 210,
    fixed: 'right',
    render: (row) =>
      h('div', { class: 'flex items-center gap-1.5' }, [
        h(
          NButton,
          { size: 'tiny', secondary: true, onClick: () => handleProbeOne(row) },
          { default: () => '网络探测' },
        ),
        row.ipAddress
          ? h(
              NButton,
              {
                size: 'tiny',
                quaternary: true,
                onClick: () => openDeviceAdminPage(row.ipAddress),
              },
              { default: () => '管理页面' },
            )
          : null,
        h(
          NButton,
          {
            size: 'tiny',
            quaternary: true,
            onClick: () => {
              activeSwNo.value = row.swNo;
              showDetailDrawer.value = true;
            },
          },
          { default: () => '查看详情' },
        ),
      ]),
  },
];

function buildQuery() {
  return {
    deviceType: filterDeviceType.value || undefined,
    netStatus: filterNetStatus.value || undefined,
    search: searchKeyword.value.trim() || undefined,
    page: currentPage.value,
    pageSize: pageSize.value,
  };
}

async function loadData(): Promise<void> {
  loading.value = true;
  try {
    const [listRes, kpiRes] = await Promise.all([
      fetchNetworkDeviceList(buildQuery()),
      fetchNetworkDeviceKpi(),
    ]);
    deviceList.value = listRes.items;
    totalCount.value = listRes.total;
    netKpi.value = kpiRes;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

async function handleProbeOne(asset: Asset): Promise<void> {
  try {
    const result = await probeSingleAssetNetwork(asset.swNo);
    message.info(
      result.online
        ? `${asset.swNo} 在线 (${result.latencyMs ?? 1} ms)`
        : `${asset.swNo} 当前离线`,
    );
    await loadData();
  } catch (error) {
    message.error((error as Error).message);
  }
}

async function handleCheckAll(): Promise<void> {
  checkingAll.value = true;
  try {
    const res = await runNetworkDevicesBatchCheck(buildQuery());
    message.success(res.message);
    await loadData();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    checkingAll.value = false;
  }
}

async function handleExport(): Promise<void> {
  try {
    await downloadAssetsExcel(buildQuery(), true);
  } catch (error) {
    message.error((error as Error).message);
  }
}

onMounted(async () => {
  try {
    metaOptions.value = await fetchMetaOptions();
  } catch {
    // 忽略
  }
  await loadData();
});
</script>

<template>
  <WorkbenchLayout>
    <template #kpi>
      <div class="grid grid-cols-2 md:grid-cols-5 gap-2.5">
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterNetStatus = null; loadData()">
          <div class="text-[11px] text-[var(--text-muted)]">网络设备总数</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ netKpi?.total ?? '-' }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterNetStatus = '在线'; loadData()">
          <div class="text-[11px] text-[var(--text-muted)]">在线正常</div>
          <div class="text-xl font-bold mt-1 text-emerald-500 tabular-nums-mono">{{ netKpi?.online ?? '-' }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterNetStatus = '离线'; loadData()">
          <div class="text-[11px] text-[var(--text-muted)]">离线失联</div>
          <div class="text-xl font-bold mt-1 text-rose-500 tabular-nums-mono">{{ netKpi?.offline ?? '-' }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterNetStatus = '异常'; loadData()">
          <div class="text-[11px] text-[var(--text-muted)]">端口异常</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">{{ netKpi?.abnormal ?? '-' }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">综合可用率</div>
          <div class="text-xl font-bold mt-1 text-indigo-500 tabular-nums-mono">
            {{ netKpi ? `${netKpi.onlineRate.toFixed(1)}%` : '-' }}
          </div>
        </div>
      </div>
    </template>

    <template #filter>
      <NInput
        v-model:value="searchKeyword"
        size="small"
        clearable
        placeholder="搜索设备名/IP/型号..."
        class="w-[220px]"
        @keyup.enter="currentPage = 1; loadData()"
        @clear="currentPage = 1; loadData()"
      >
        <template #prefix><Search :size="14" class="text-[var(--text-muted)]" /></template>
      </NInput>
      <NSelect
        v-model:value="filterDeviceType"
        size="small"
        clearable
        placeholder="设备分类"
        :options="networkTypeOptions"
        class="w-[125px]"
        @update:value="currentPage = 1; loadData()"
      />
      <NSelect
        v-model:value="filterNetStatus"
        size="small"
        clearable
        placeholder="网络状态"
        :options="netStatusOptions"
        class="w-[110px]"
        @update:value="currentPage = 1; loadData()"
      />
      <NButton size="small" quaternary @click="filterDeviceType = null; filterNetStatus = null; searchKeyword = ''; loadData()">
        重置筛选
      </NButton>
    </template>

    <template #actions>
      <NButton v-if="authStore.canEditAssets" size="small" type="primary" :loading="checkingAll" @click="handleCheckAll">
        <template #icon><Activity :size="14" /></template>
        全网检测
      </NButton>
      <NButton
        v-if="authStore.canEditAssets"
        size="small"
        secondary
        @click="editingAsset = null; showFormModal = true"
      >
        <template #icon><Plus :size="14" /></template>
        新增设备
      </NButton>
      <NButton size="small" secondary @click="handleExport">
        <template #icon><Download :size="14" /></template>
        导出台账
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadData">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NDataTable
      :columns="columns"
      :data="deviceList"
      :loading="loading"
      :row-key="(row: Asset) => row.swNo"
      :bordered="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
      :scroll-x="1180"
    />

    <template #footer>
      <span class="tabular-nums-mono">共 {{ totalCount }} 台网络设施</span>
      <NPagination
        v-model:page="currentPage"
        v-model:page-size="pageSize"
        :item-count="totalCount"
        size="small"
        @update:page="loadData"
      />
    </template>
  </WorkbenchLayout>

  <AssetDetailDrawer
    v-model:show="showDetailDrawer"
    :sw-no="activeSwNo"
    @edit="(a) => { editingAsset = a; showFormModal = true; }"
    @transfer="(a) => { transferAsset = a; showTransferModal = true; }"
    @print-label="(a) => { qrAsset = a; showQrModal = true; }"
    @probed="loadData"
  />
  <AssetFormModal
    v-model:show="showFormModal"
    :editing-asset="editingAsset"
    :meta-options="metaOptions"
    default-network-mode
    @saved="loadData"
  />
  <TransferModal
    v-model:show="showTransferModal"
    :asset="transferAsset"
    @transferred="handleTransferred"
  />
  <QrLabelModal v-model:show="showQrModal" :asset="qrAsset" />
  <HandoverSheetModal v-model:show="showHandoverModal" :document-data="handoverDoc" />
</template>
