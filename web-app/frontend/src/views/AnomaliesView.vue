<script setup lang="ts">
import { computed, h, onMounted, ref } from 'vue';
import {
  NButton,
  NDataTable,
  NInput,
  NSelect,
  NTag,
  useMessage,
  type DataTableColumns,
} from 'naive-ui';
import { RefreshCw, Search } from 'lucide-vue-next';
import { fetchAnomalies } from '@/api/phase3Services';
import type { AssetAnomalyRecord } from '@/types/phase3';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';
import AssetDetailDrawer from '@/components/AssetDetailDrawer.vue';

const message = useMessage();

const loading = ref<boolean>(false);
const allAnomalies = ref<AssetAnomalyRecord[]>([]);
const kpiData = ref({ total: 0, high: 0, medium: 0, tip: 0 });

const filterSeverity = ref<string>('全部');
const searchKeyword = ref<string>('');
const showDetailDrawer = ref<boolean>(false);
const activeSwNo = ref<string>('');

const severityOptions = ['全部', '高危', '中危', '提示'].map((v) => ({ label: v, value: v }));

const filteredAnomalies = computed<AssetAnomalyRecord[]>(() => {
  const kw = searchKeyword.value.trim().toLowerCase();
  return allAnomalies.value.filter((item) => {
    if (filterSeverity.value !== '全部' && item.severity !== filterSeverity.value) {
      return false;
    }
    if (!kw) return true;
    return (
      item.swNo.toLowerCase().includes(kw) ||
      item.ownerName.toLowerCase().includes(kw) ||
      item.category.toLowerCase().includes(kw) ||
      item.description.toLowerCase().includes(kw)
    );
  });
});

const columns: DataTableColumns<AssetAnomalyRecord> = [
  {
    title: '风险级别',
    key: 'severity',
    width: 88,
    render: (row) => {
      const type = row.severity === '高危' ? 'error' : row.severity === '中危' ? 'warning' : 'info';
      return h(NTag, { size: 'small', bordered: false, type }, { default: () => row.severity });
    },
  },
  { title: '风险分类', key: 'category', width: 105 },
  {
    title: '资产编号',
    key: 'swNo',
    width: 118,
    render: (row) =>
      h(
        'button',
        {
          class: 'tabular-nums-mono font-semibold text-[var(--accent-primary)] hover:underline',
          onClick: () => {
            activeSwNo.value = row.swNo;
            showDetailDrawer.value = true;
          },
        },
        row.swNo,
      ),
  },
  { title: '责任人 / 部门', key: 'owner', width: 145, render: (row) => `${row.ownerName || '-'} · ${row.department || '-'}` },
  { title: '风险详情', key: 'description', width: 290, ellipsis: { tooltip: true } },
  { title: '处置建议', key: 'suggestion', ellipsis: { tooltip: true } },
];

async function loadAnomalies(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchAnomalies();
    allAnomalies.value = res.items;
    kpiData.value = res.kpi;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

onMounted(loadAnomalies);
</script>

<template>
  <WorkbenchLayout>
    <template #kpi>
      <div class="grid grid-cols-2 md:grid-cols-4 gap-2.5">
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterSeverity = '全部'">
          <div class="text-[11px] text-[var(--text-muted)]">全部排查预警</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ kpiData.total }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterSeverity = '高危'">
          <div class="text-[11px] text-[var(--text-muted)]">高危风险 (SSD/蓝屏/重号)</div>
          <div class="text-xl font-bold mt-1 text-rose-500 tabular-nums-mono">{{ kpiData.high }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterSeverity = '中危'">
          <div class="text-[11px] text-[var(--text-muted)]">中危异常 (责任人/借用不符)</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">{{ kpiData.medium }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterSeverity = '提示'">
          <div class="text-[11px] text-[var(--text-muted)]">服役超期提示 (&gt;5年)</div>
          <div class="text-xl font-bold mt-1 text-sky-500 tabular-nums-mono">{{ kpiData.tip }}</div>
        </div>
      </div>
    </template>

    <template #filter>
      <NInput v-model:value="searchKeyword" size="small" clearable placeholder="搜索编号/责任人/风险描述..." class="w-[240px]">
        <template #prefix><Search :size="14" class="text-[var(--text-muted)]" /></template>
      </NInput>
      <NSelect v-model:value="filterSeverity" size="small" :options="severityOptions" class="w-[110px]" />
    </template>

    <template #actions>
      <NButton size="small" secondary :loading="loading" @click="loadAnomalies">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NDataTable
      :columns="columns"
      :data="filteredAnomalies"
      :loading="loading"
      :bordered="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
      :scroll-x="1080"
    />

    <template #footer>
      <span>基于真实 Agent 实机遥测与台账规则引擎动态计算</span>
      <span class="tabular-nums-mono">当前显示 {{ filteredAnomalies.length }} 条</span>
    </template>
  </WorkbenchLayout>

  <AssetDetailDrawer v-model:show="showDetailDrawer" :sw-no="activeSwNo" @probed="loadAnomalies" />
</template>
