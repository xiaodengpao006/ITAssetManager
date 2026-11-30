<script setup lang="ts">
import { computed, h, onMounted, ref } from 'vue';
import { NButton, NDataTable, NInput, NSelect, NTag, useMessage, type DataTableColumns } from 'naive-ui';
import { RefreshCw, Search } from 'lucide-vue-next';
import { fetchOsMigrationReport } from '@/api/phase3Services';
import type { OsMigrationItem } from '@/types/phase3';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();

const loading = ref<boolean>(false);
const allItems = ref<OsMigrationItem[]>([]);
const kpiData = ref({
  total: 0,
  win11Compliant: 0,
  win10Upgradable: 0,
  win10Replace: 0,
  legacyEol: 0,
  estimatedBudget: 0,
});

const filterReadiness = ref<string>('全部');
const searchKeyword = ref<string>('');

const readinessOptions = [
  '全部',
  'Win10 (硬件不满足，建议置换)',
  'Win10 (满足要求，可就地升级)',
  '旧版系统 (已停更超期)',
  'Windows 11 已合规',
].map((v) => ({ label: v, value: v }));

const filteredItems = computed<OsMigrationItem[]>(() => {
  const kw = searchKeyword.value.trim().toLowerCase();
  return allItems.value.filter((item) => {
    if (filterReadiness.value !== '全部' && item.readiness !== filterReadiness.value) {
      return false;
    }
    if (!kw) return true;
    return (
      item.swNo.toLowerCase().includes(kw) ||
      item.ownerName.toLowerCase().includes(kw) ||
      item.hostName.toLowerCase().includes(kw) ||
      item.processor.toLowerCase().includes(kw)
    );
  });
});

const columns: DataTableColumns<OsMigrationItem> = [
  { title: '资产编号', key: 'swNo', width: 112, render: (row) => h('span', { class: 'tabular-nums-mono font-semibold text-[var(--accent-primary)]' }, row.swNo) },
  { title: '责任人', key: 'ownerName', width: 88 },
  { title: '部门', key: 'department', width: 105, ellipsis: { tooltip: true } },
  { title: '主机名', key: 'hostName', width: 120, render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.hostName || '-') },
  { title: '当前操作系统', key: 'os', width: 155, ellipsis: { tooltip: true } },
  { title: '处理器', key: 'processor', width: 175, ellipsis: { tooltip: true } },
  { title: '内存', key: 'ram', width: 82 },
  { title: '役龄', key: 'ageYears', width: 70, render: (row) => `${row.ageYears.toFixed(1)}年` },
  {
    title: '评估结论',
    key: 'readiness',
    width: 195,
    render: (row) => {
      const type = row.readiness.includes('已合规')
        ? 'success'
        : row.readiness.includes('就地升级')
          ? 'info'
          : row.readiness.includes('旧版')
            ? 'error'
            : 'warning';
      return h(NTag, { size: 'small', bordered: false, type }, { default: () => row.readiness });
    },
  },
  { title: '处置建议', key: 'advice', ellipsis: { tooltip: true } },
];

async function loadData(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchOsMigrationReport();
    allItems.value = res.items;
    kpiData.value = res.kpi;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

onMounted(loadData);
</script>

<template>
  <WorkbenchLayout>
    <template #kpi>
      <div class="grid grid-cols-2 md:grid-cols-6 gap-2.5">
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterReadiness = '全部'">
          <div class="text-[11px] text-[var(--text-muted)]">评估终端总数</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ kpiData.total }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterReadiness = 'Windows 11 已合规'">
          <div class="text-[11px] text-[var(--text-muted)]">Win11 已合规</div>
          <div class="text-xl font-bold mt-1 text-emerald-500 tabular-nums-mono">{{ kpiData.win11Compliant }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterReadiness = 'Win10 (满足要求，可就地升级)'">
          <div class="text-[11px] text-[var(--text-muted)]">可就地升级</div>
          <div class="text-xl font-bold mt-1 text-sky-500 tabular-nums-mono">{{ kpiData.win10Upgradable }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterReadiness = 'Win10 (硬件不满足，建议置换)'">
          <div class="text-[11px] text-[var(--text-muted)]">需硬件置换</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">{{ kpiData.win10Replace }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterReadiness = '旧版系统 (已停更超期)'">
          <div class="text-[11px] text-[var(--text-muted)]">旧版停更</div>
          <div class="text-xl font-bold mt-1 text-rose-500 tabular-nums-mono">{{ kpiData.legacyEol }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">置换测算预算</div>
          <div class="text-lg font-bold mt-1.5 text-cyan-500 tabular-nums-mono">
            ¥ {{ Math.round(kpiData.estimatedBudget).toLocaleString() }}
          </div>
        </div>
      </div>
    </template>

    <template #filter>
      <NInput v-model:value="searchKeyword" size="small" clearable placeholder="搜索责任人/主机名/CPU..." class="w-[230px]">
        <template #prefix><Search :size="14" class="text-[var(--text-muted)]" /></template>
      </NInput>
      <NSelect v-model:value="filterReadiness" size="small" :options="readinessOptions" class="w-[235px]" />
    </template>

    <template #actions>
      <NButton size="small" secondary :loading="loading" @click="loadData">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NDataTable
      :columns="columns"
      :data="filteredItems"
      :loading="loading"
      :bordered="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
      :scroll-x="1280"
    />

    <template #footer>
      <span>按 ¥4,500 / 台标准商用机价格动态测算置换 CapEx 预算</span>
      <span class="tabular-nums-mono">当前筛选 {{ filteredItems.length }} 台</span>
    </template>
  </WorkbenchLayout>
</template>
