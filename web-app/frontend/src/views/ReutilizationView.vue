<script setup lang="ts">
import { h, onMounted, ref } from 'vue';
import { NButton, NDataTable, NInput, NSelect, NTag, useMessage, type DataTableColumns } from 'naive-ui';
import { RefreshCw, Sparkles } from 'lucide-vue-next';
import { fetchReutilizationPool, matchReutilizationDemand } from '@/api/phase3Services';
import type { Asset } from '@/types/api';
import type { ReutilizationMatchResult } from '@/types/phase3';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';
import TransferModal from '@/components/TransferModal.vue';

const message = useMessage();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const matching = ref<boolean>(false);
const idleAssets = ref<Asset[]>([]);
const kpiData = ref({ idleCount: 0, totalOriginalValue: 0, estimatedNetValue: 0, highSpecCount: 0 });

const reqApplicant = ref<string>('');
const reqDept = ref<string>('');
const reqDeviceType = ref<string>('不限类型');
const reqMinRam = ref<number>(8);
const matchResult = ref<ReutilizationMatchResult | null>(null);

const showTransferModal = ref<boolean>(false);
const transferAsset = ref<Asset | null>(null);

const typeOptions = ['不限类型', '笔记本', '台式', '显示器'].map((v) => ({ label: v, value: v }));
const ramOptions = [
  { label: '不限内存', value: 0 },
  { label: '≥ 8 GB', value: 8 },
  { label: '≥ 16 GB', value: 16 },
  { label: '≥ 32 GB', value: 32 },
];

const columns: DataTableColumns<Asset> = [
  { title: '资产编号', key: 'swNo', width: 115, render: (row) => h('span', { class: 'tabular-nums-mono font-semibold text-[var(--accent-primary)]' }, row.swNo) },
  {
    title: '状态',
    key: 'status',
    width: 82,
    render: (row) => h(NTag, { size: 'small', bordered: false, type: 'info' }, { default: () => row.status }),
  },
  { title: '设备类型', key: 'deviceType', width: 95 },
  { title: '品牌型号', key: 'model', width: 160, render: (row) => `${row.brand} ${row.model}` },
  { title: '处理器', key: 'processor', width: 170, ellipsis: { tooltip: true } },
  { title: '内存', key: 'ram', width: 85 },
  { title: '硬盘', key: 'hardDisk', width: 110, ellipsis: { tooltip: true } },
  { title: '采购原值', key: 'buyPrice', width: 100, render: (row) => (row.buyPrice !== null ? `¥ ${Math.round(row.buyPrice).toLocaleString()}` : '-') },
  { title: '存放厂区', key: 'site', width: 90 },
  {
    title: '操作',
    key: 'actions',
    width: 105,
    fixed: 'right',
    render: (row) =>
      authStore.canEditAssets
        ? h(
            NButton,
            {
              size: 'tiny',
              type: 'primary',
              secondary: true,
              onClick: () => {
                transferAsset.value = row;
                showTransferModal.value = true;
              },
            },
            { default: () => '办理调拨' },
          )
        : null,
  },
];

async function loadPool(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchReutilizationPool();
    idleAssets.value = res.items;
    kpiData.value = res.kpi;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

async function handleSmartMatch(): Promise<void> {
  matching.value = true;
  try {
    matchResult.value = await matchReutilizationDemand({
      applicantName: reqApplicant.value.trim(),
      department: reqDept.value.trim(),
      deviceType: reqDeviceType.value,
      minRamGb: reqMinRam.value,
    });
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    matching.value = false;
  }
}

function handleTransferRecommended(): void {
  if (!matchResult.value?.recommendedAsset) return;
  transferAsset.value = matchResult.value.recommendedAsset;
  showTransferModal.value = true;
}

onMounted(loadPool);
</script>

<template>
  <WorkbenchLayout>
    <template #kpi>
      <div class="grid grid-cols-2 md:grid-cols-4 gap-2.5">
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">闲置/备用池总量</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ kpiData.idleCount }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">沉淀采购原值</div>
          <div class="text-xl font-bold mt-1 text-sky-500 tabular-nums-mono">¥ {{ Math.round(kpiData.totalOriginalValue).toLocaleString() }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">估算账面净值</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">¥ {{ Math.round(kpiData.estimatedNetValue).toLocaleString() }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">高配优选 (≥16GB)</div>
          <div class="text-xl font-bold mt-1 text-emerald-500 tabular-nums-mono">{{ kpiData.highSpecCount }}</div>
        </div>
      </div>
    </template>

    <template #filter>
      <NInput v-model:value="reqApplicant" size="small" placeholder="申请人姓名" class="w-[115px]" />
      <NInput v-model:value="reqDept" size="small" placeholder="申请部门" class="w-[115px]" />
      <NSelect v-model:value="reqDeviceType" size="small" :options="typeOptions" class="w-[110px]" />
      <NSelect v-model:value="reqMinRam" size="small" :options="ramOptions" class="w-[115px]" />
      <NButton size="small" type="primary" :loading="matching" @click="handleSmartMatch">
        <template #icon><Sparkles :size="14" /></template>
        智能匹配
      </NButton>
    </template>

    <template #actions>
      <NButton size="small" secondary :loading="loading" @click="loadPool">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <template v-if="matchResult" #toolbarExtra>
      <div
        class="p-2.5 rounded-lg flex items-center justify-between gap-3 border"
        :class="matchResult.found ? 'bg-emerald-500/10 border-emerald-500/30' : 'bg-amber-500/10 border-amber-500/30'"
      >
        <div class="text-xs font-medium" :class="matchResult.found ? 'text-emerald-600 dark:text-emerald-400' : 'text-amber-600'">
          {{ matchResult.headline }}
        </div>
        <NButton
          v-if="matchResult.found && authStore.canEditAssets"
          size="small"
          type="primary"
          @click="handleTransferRecommended"
        >
          一键调拨
        </NButton>
      </div>
    </template>

    <NDataTable
      :columns="columns"
      :data="idleAssets"
      :loading="loading"
      :bordered="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
      :scroll-x="1140"
    />
  </WorkbenchLayout>

  <TransferModal
    v-model:show="showTransferModal"
    :asset="transferAsset"
    @transferred="matchResult = null; loadPool()"
  />
</template>
