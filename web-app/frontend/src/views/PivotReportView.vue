<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { echarts, type ECharts } from '@/utils/echarts';
import { NButton, NDataTable, NSelect, NSpin, useMessage, type DataTableColumns } from 'naive-ui';
import { RefreshCw } from 'lucide-vue-next';
import { fetchPivotTable } from '@/api/phase2Services';
import type { PivotTableResult } from '@/types/phase2';
import { useThemeStore } from '@/stores/theme';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const themeStore = useThemeStore();

const loading = ref<boolean>(false);
const rowDimension = ref<string>('department');
const colDimension = ref<string>('deviceType');
const metricType = ref<'count' | 'buyPrice'>('count');
const pivotData = ref<PivotTableResult | null>(null);

const chartRef = ref<HTMLElement | null>(null);
let chartInstance: ECharts | null = null;

const dimensionOptions = [
  { label: '厂区 (Site)', value: 'site' },
  { label: '使用部门 (Department)', value: 'department' },
  { label: '设备类型 (DeviceType)', value: 'deviceType' },
  { label: '资产状态 (Status)', value: 'status' },
  { label: '品牌 (Brand)', value: 'brand' },
  { label: '网络模式 (NetworkMode)', value: 'networkMode' },
];

const metricOptions = [
  { label: '资产数量 (台)', value: 'count' },
  { label: '采购原值 (元)', value: 'buyPrice' },
];

const tableRows = computed(() => {
  if (!pivotData.value) return [];
  return pivotData.value.rows.map((row) => ({
    rowKey: row.rowKey,
    total: row.total,
    ...row.values,
  }));
});

const tableColumns = computed<DataTableColumns<Record<string, number | string>>>(() => {
  if (!pivotData.value) return [];
  const formatVal = (val: number | undefined): string => {
    const num = Number(val || 0);
    if (num === 0) return '-';
    return metricType.value === 'buyPrice' ? `¥ ${Math.round(num).toLocaleString()}` : String(num);
  };

  return [
    { title: '行维度', key: 'rowKey', width: 150, fixed: 'left' },
    ...pivotData.value.columns.map((colKey) => ({
      title: colKey,
      key: colKey,
      width: 110,
      render: (row: Record<string, number | string>) => formatVal(row[colKey] as number | undefined),
    })),
    {
      title: '行合计',
      key: 'total',
      width: 120,
      fixed: 'right',
      render: (row: Record<string, number | string>) => formatVal(row.total as number),
    },
  ];
});

function renderChart(): void {
  if (!chartRef.value || !pivotData.value) return;
  if (!chartInstance) chartInstance = echarts.init(chartRef.value);
  const isDark = themeStore.themeMode === 'dark';
  const textColor = isDark ? '#cbd5e1' : '#334155';
  const topRows = pivotData.value.rows.slice(0, 12);

  chartInstance.setOption(
    {
      tooltip: { trigger: 'axis', axisPointer: { type: 'shadow' } },
      legend: { top: 0, textStyle: { color: textColor, fontSize: 11 } },
      grid: { left: 48, right: 16, top: 36, bottom: 40 },
      xAxis: {
        type: 'category',
        data: topRows.map((r) => r.rowKey),
        axisLabel: { color: textColor, fontSize: 11, rotate: 18 },
      },
      yAxis: { type: 'value', axisLabel: { color: textColor } },
      series: pivotData.value.columns.map((colKey) => ({
        name: colKey,
        type: 'bar',
        stack: 'total',
        barMaxWidth: 30,
        data: topRows.map((r) => r.values[colKey] || 0),
      })),
    },
    true,
  );
}

async function loadPivot(): Promise<void> {
  loading.value = true;
  try {
    pivotData.value = await fetchPivotTable({
      rowDim: rowDimension.value,
      colDim: colDimension.value,
      metric: metricType.value,
    });
    await nextTick();
    renderChart();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

function handleResize(): void {
  chartInstance?.resize();
}

watch(() => themeStore.themeMode, renderChart);

onMounted(() => {
  void loadPivot();
  window.addEventListener('resize', handleResize);
});
onBeforeUnmount(() => {
  window.removeEventListener('resize', handleResize);
  chartInstance?.dispose();
});
</script>

<template>
  <WorkbenchLayout :show-main-card-border="false">
    <template #filter>
      <span class="text-xs text-[var(--text-muted)]">行维度:</span>
      <NSelect v-model:value="rowDimension" size="small" :options="dimensionOptions" class="w-[155px]" @update:value="loadPivot" />
      <span class="text-xs text-[var(--text-muted)]">列维度:</span>
      <NSelect v-model:value="colDimension" size="small" :options="dimensionOptions" class="w-[155px]" @update:value="loadPivot" />
      <span class="text-xs text-[var(--text-muted)]">度量值:</span>
      <NSelect v-model:value="metricType" size="small" :options="metricOptions" class="w-[140px]" @update:value="loadPivot" />
    </template>

    <template #actions>
      <NButton size="small" secondary :loading="loading" @click="loadPivot">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NSpin :show="loading" class="space-y-3">
      <div class="surface-card p-4">
        <div class="flex items-center justify-between mb-2">
          <span class="text-sm font-semibold">Top 12 堆叠交叉透视图</span>
          <span class="text-xs text-[var(--text-muted)] tabular-nums-mono">
            总计：{{
              pivotData
                ? metricType === 'buyPrice'
                  ? `¥ ${Math.round(pivotData.grandTotal).toLocaleString()}`
                  : `${pivotData.grandTotal} 台`
                : '-'
            }}
          </span>
        </div>
        <div ref="chartRef" class="h-[250px] w-full" />
      </div>

      <div class="surface-card overflow-hidden">
        <NDataTable
          :columns="tableColumns"
          :data="tableRows"
          :row-key="(row: Record<string, number | string>) => String(row.rowKey)"
          :bordered="false"
          size="small"
          :max-height="360"
          :scroll-x="960"
        />
      </div>
    </NSpin>
  </WorkbenchLayout>
</template>
