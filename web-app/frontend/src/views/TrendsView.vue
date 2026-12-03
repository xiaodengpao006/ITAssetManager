<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { echarts, type ECharts } from '@/utils/echarts';
import { NButton, NDataTable, NSpin, useMessage, type DataTableColumns } from 'naive-ui';
import { Camera, RefreshCw } from 'lucide-vue-next';
import { captureMonthlySnapshot, fetchMonthlyTrends } from '@/api/phase2Services';
import type { MonthlySnapshot } from '@/types/phase2';
import { useAuthStore } from '@/stores/auth';
import { useThemeStore } from '@/stores/theme';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const authStore = useAuthStore();
const themeStore = useThemeStore();

const loading = ref<boolean>(false);
const capturing = ref<boolean>(false);
const snapshotList = ref<MonthlySnapshot[]>([]);

const trendChartRef = ref<HTMLElement | null>(null);
const osChartRef = ref<HTMLElement | null>(null);
let trendChartInstance: ECharts | null = null;
let osChartInstance: ECharts | null = null;

const columns: DataTableColumns<MonthlySnapshot> = [
  { title: '快照月份', key: 'snapshotMonth', width: 105 },
  { title: '资产总量', key: 'totalCount', width: 95 },
  { title: '在用数', key: 'inUseCount', width: 90 },
  { title: '闲置/备用', key: 'idleCount', width: 95 },
  { title: '报废数', key: 'retiredCount', width: 90 },
  { title: 'Win11', key: 'win11Count', width: 85 },
  { title: 'Win10', key: 'win10Count', width: 85 },
  {
    title: '采购原值',
    key: 'totalBuyPrice',
    width: 130,
    render: (row) => `¥ ${Math.round(row.totalBuyPrice).toLocaleString()}`,
  },
  { title: '归档操作人', key: 'operator', width: 110 },
];

function renderCharts(): void {
  const isDark = themeStore.themeMode === 'dark';
  const textColor = isDark ? '#cbd5e1' : '#334155';
  const months = snapshotList.value.map((s) => s.snapshotMonth);

  if (trendChartRef.value) {
    if (!trendChartInstance) trendChartInstance = echarts.init(trendChartRef.value);
    trendChartInstance.setOption({
      tooltip: { trigger: 'axis' },
      legend: { top: 0, textStyle: { color: textColor } },
      grid: { left: 48, right: 20, top: 36, bottom: 28 },
      xAxis: { type: 'category', data: months, axisLabel: { color: textColor } },
      yAxis: { type: 'value', axisLabel: { color: textColor } },
      series: [
        { name: '总资产', type: 'line', smooth: true, data: snapshotList.value.map((s) => s.totalCount) },
        { name: '在用资产', type: 'line', smooth: true, data: snapshotList.value.map((s) => s.inUseCount) },
        { name: '闲置/备用', type: 'line', smooth: true, data: snapshotList.value.map((s) => s.idleCount) },
      ],
    });
  }

  if (osChartRef.value) {
    if (!osChartInstance) osChartInstance = echarts.init(osChartRef.value);
    osChartInstance.setOption({
      tooltip: { trigger: 'axis' },
      legend: { top: 0, textStyle: { color: textColor } },
      grid: { left: 48, right: 20, top: 36, bottom: 28 },
      xAxis: { type: 'category', data: months, axisLabel: { color: textColor } },
      yAxis: { type: 'value', axisLabel: { color: textColor } },
      series: [
        { name: 'Windows 11', type: 'bar', stack: 'os', data: snapshotList.value.map((s) => s.win11Count) },
        { name: 'Windows 10', type: 'bar', stack: 'os', data: snapshotList.value.map((s) => s.win10Count) },
        { name: '旧版/其他 OS', type: 'bar', stack: 'os', data: snapshotList.value.map((s) => s.legacyOsCount) },
      ],
    });
  }
}

async function loadTrends(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchMonthlyTrends();
    snapshotList.value = res.items;
    await nextTick();
    renderCharts();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

async function handleCapture(): Promise<void> {
  capturing.value = true;
  try {
    const res = await captureMonthlySnapshot();
    message.success(res.message);
    await loadTrends();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    capturing.value = false;
  }
}

function handleResize(): void {
  trendChartInstance?.resize();
  osChartInstance?.resize();
}

watch(() => themeStore.themeMode, renderCharts);

onMounted(() => {
  void loadTrends();
  window.addEventListener('resize', handleResize);
});
onBeforeUnmount(() => {
  window.removeEventListener('resize', handleResize);
  trendChartInstance?.dispose();
  osChartInstance?.dispose();
});
</script>

<template>
  <WorkbenchLayout :show-main-card-border="false">
    <template #filter>
      <span class="text-xs text-[var(--text-muted)]">记录每月资产总量、在用/闲置结构与 OS 迁移走势</span>
    </template>

    <template #actions>
      <NButton v-if="authStore.canEditAssets" size="small" type="primary" :loading="capturing" @click="handleCapture">
        <template #icon><Camera :size="14" /></template>
        生成快照
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadTrends">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NSpin :show="loading" class="space-y-3">
      <div class="grid grid-cols-1 lg:grid-cols-2 gap-3">
        <div class="surface-card p-4">
          <div class="text-sm font-semibold mb-2">月度资产规模与在用趋势</div>
          <div ref="trendChartRef" class="h-[250px] w-full" />
        </div>
        <div class="surface-card p-4">
          <div class="text-sm font-semibold mb-2">操作系统代际演进（Win11 / Win10）</div>
          <div ref="osChartRef" class="h-[250px] w-full" />
        </div>
      </div>

      <div class="surface-card overflow-hidden">
        <NDataTable
          :columns="columns"
          :data="snapshotList"
          :row-key="(row: MonthlySnapshot) => row.snapshotMonth"
          :bordered="false"
          size="small"
          :max-height="300"
        />
      </div>
    </NSpin>
  </WorkbenchLayout>
</template>
