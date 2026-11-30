<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import * as echarts from 'echarts';
import { NButton, NSpin, NTag, useMessage } from 'naive-ui';
import { RefreshCw } from 'lucide-vue-next';
import { fetchDashboardData } from '@/api/services';
import type { DashboardData } from '@/types/api';
import { useThemeStore } from '@/stores/theme';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const themeStore = useThemeStore();

const loading = ref<boolean>(false);
const dashboardData = ref<DashboardData | null>(null);

const typeChartRef = ref<HTMLElement | null>(null);
const deptChartRef = ref<HTMLElement | null>(null);
const siteChartRef = ref<HTMLElement | null>(null);

let typeChartInstance: echarts.ECharts | null = null;
let deptChartInstance: echarts.ECharts | null = null;
let siteChartInstance: echarts.ECharts | null = null;

function renderCharts(): void {
  if (!dashboardData.value) return;
  const isDark = themeStore.themeMode === 'dark';
  const textColor = isDark ? '#cbd5e1' : '#334155';
  const splitLineColor = isDark ? '#1e293b' : '#e2e8f0';

  if (typeChartRef.value) {
    if (!typeChartInstance) typeChartInstance = echarts.init(typeChartRef.value);
    typeChartInstance.setOption({
      tooltip: { trigger: 'item' },
      legend: { bottom: 0, textStyle: { color: textColor, fontSize: 11 } },
      series: [
        {
          type: 'pie',
          radius: ['46%', '72%'],
          center: ['50%', '44%'],
          itemStyle: { borderRadius: 6 },
          label: { show: false },
          data: dashboardData.value.byDeviceType.map((item) => ({ name: item.name, value: item.count })),
        },
      ],
    });
  }

  if (deptChartRef.value) {
    if (!deptChartInstance) deptChartInstance = echarts.init(deptChartRef.value);
    const deptList = dashboardData.value.byDepartment;
    deptChartInstance.setOption({
      tooltip: { trigger: 'axis', axisPointer: { type: 'shadow' } },
      grid: { left: 96, right: 20, top: 14, bottom: 24 },
      xAxis: { type: 'value', axisLabel: { color: textColor }, splitLine: { lineStyle: { color: splitLineColor } } },
      yAxis: {
        type: 'category',
        inverse: true,
        data: deptList.map((item) => item.name),
        axisLabel: { color: textColor, fontSize: 11 },
      },
      series: [
        {
          type: 'bar',
          barMaxWidth: 16,
          itemStyle: { borderRadius: [0, 6, 6, 0], color: isDark ? '#38bdf8' : '#2563eb' },
          data: deptList.map((item) => item.count),
        },
      ],
    });
  }

  if (siteChartRef.value) {
    if (!siteChartInstance) siteChartInstance = echarts.init(siteChartRef.value);
    const siteList = dashboardData.value.bySite;
    siteChartInstance.setOption({
      tooltip: { trigger: 'axis' },
      grid: { left: 42, right: 16, top: 18, bottom: 32 },
      xAxis: {
        type: 'category',
        data: siteList.map((item) => item.name),
        axisLabel: { color: textColor, fontSize: 11 },
      },
      yAxis: { type: 'value', axisLabel: { color: textColor }, splitLine: { lineStyle: { color: splitLineColor } } },
      series: [
        {
          type: 'bar',
          barMaxWidth: 32,
          itemStyle: { borderRadius: [6, 6, 0, 0], color: '#10b981' },
          data: siteList.map((item) => item.count),
        },
      ],
    });
  }
}

async function loadDashboard(): Promise<void> {
  loading.value = true;
  try {
    dashboardData.value = await fetchDashboardData();
    await nextTick();
    renderCharts();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

function handleResize(): void {
  typeChartInstance?.resize();
  deptChartInstance?.resize();
  siteChartInstance?.resize();
}

watch(
  () => themeStore.themeMode,
  () => renderCharts(),
);

onMounted(() => {
  loadDashboard();
  window.addEventListener('resize', handleResize);
});

onBeforeUnmount(() => {
  window.removeEventListener('resize', handleResize);
  typeChartInstance?.dispose();
  deptChartInstance?.dispose();
  siteChartInstance?.dispose();
});
</script>

<template>
  <WorkbenchLayout :show-main-card-border="false">
    <template #kpi>
      <div class="grid grid-cols-2 md:grid-cols-5 gap-3">
        <div class="kpi-capsule">
          <div class="flex items-center justify-between text-xs text-[var(--text-muted)]">
            <span>全网在管资产</span>
            <NTag size="tiny" type="info" :bordered="false">TOTAL</NTag>
          </div>
          <div class="text-2xl font-bold mt-1 tabular-nums-mono">
            {{ dashboardData?.kpi.total ?? '-' }}
          </div>
          <div class="text-[11px] text-[var(--text-muted)] mt-0.5">
            在用 {{ dashboardData?.kpi.inUse ?? 0 }} · 闲置 {{ dashboardData?.kpi.idle ?? 0 }}
          </div>
        </div>

        <div class="kpi-capsule">
          <div class="flex items-center justify-between text-xs text-[var(--text-muted)]">
            <span>近 7 天探针活跃</span>
            <NTag size="tiny" type="success" :bordered="false">AGENT</NTag>
          </div>
          <div class="text-2xl font-bold mt-1 text-emerald-500 tabular-nums-mono">
            {{ dashboardData?.kpi.onlineAgent ?? '-' }}
          </div>
          <div class="text-[11px] text-[var(--text-muted)] mt-0.5">GPO 客户端自动心跳在线</div>
        </div>

        <div class="kpi-capsule">
          <div class="flex items-center justify-between text-xs text-[var(--text-muted)]">
            <span>网络设施可用率</span>
            <NTag size="tiny" type="info" :bordered="false">NET</NTag>
          </div>
          <div class="text-2xl font-bold mt-1 text-sky-500 tabular-nums-mono">
            {{ dashboardData ? `${dashboardData.networkKpi.onlineRate.toFixed(1)}%` : '-' }}
          </div>
          <div class="text-[11px] text-[var(--text-muted)] mt-0.5">
            在线 {{ dashboardData?.networkKpi.online ?? 0 }} / {{ dashboardData?.networkKpi.total ?? 0 }}
          </div>
        </div>

        <div class="kpi-capsule">
          <div class="flex items-center justify-between text-xs text-[var(--text-muted)]">
            <span>硬件高危预警</span>
            <NTag size="tiny" type="error" :bordered="false">RISK</NTag>
          </div>
          <div class="text-2xl font-bold mt-1 text-rose-500 tabular-nums-mono">
            {{ dashboardData?.kpi.riskHealth ?? '-' }}
          </div>
          <div class="text-[11px] text-[var(--text-muted)] mt-0.5">SSD 寿命 ≤30% 或近 30 天蓝屏 ≥3 次</div>
        </div>

        <div class="kpi-capsule">
          <div class="flex items-center justify-between text-xs text-[var(--text-muted)]">
            <span>资产采购原值</span>
            <NTag size="tiny" type="warning" :bordered="false">CAPEX</NTag>
          </div>
          <div class="text-xl font-bold mt-1.5 text-amber-500 tabular-nums-mono truncate">
            ¥ {{ dashboardData ? Math.round(dashboardData.totalBuyValue).toLocaleString() : '-' }}
          </div>
          <div class="text-[11px] text-[var(--text-muted)] mt-0.5">在管资产历史购置总额</div>
        </div>
      </div>
    </template>

    <template #filter>
      <span class="text-xs text-[var(--text-muted)]">实时聚合 SQL Server 资产主台账、Agent 遥测与变更履历</span>
    </template>

    <template #actions>
      <NButton size="small" secondary :loading="loading" @click="loadDashboard">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NSpin :show="loading">
      <div class="grid grid-cols-1 lg:grid-cols-3 gap-3">
        <div class="surface-card p-4">
          <div class="text-sm font-semibold mb-2">设备类型分布</div>
          <div ref="typeChartRef" class="h-[260px] w-full" />
        </div>

        <div class="surface-card p-4">
          <div class="text-sm font-semibold mb-2">部门资产 Top 10</div>
          <div ref="deptChartRef" class="h-[260px] w-full" />
        </div>

        <div class="surface-card p-4">
          <div class="text-sm font-semibold mb-2">厂区资产分布</div>
          <div ref="siteChartRef" class="h-[260px] w-full" />
        </div>
      </div>

      <!-- 最近变更审计流 -->
      <div class="surface-card p-4 mt-3">
        <div class="text-sm font-semibold mb-3">近期资产变更审计流</div>
        <div class="divide-y divide-[var(--border-modern)]">
          <div
            v-for="log in dashboardData?.recentLogs || []"
            :key="log.logId"
            class="py-2 flex items-center justify-between gap-3 text-xs"
          >
            <div class="flex items-center gap-2.5 min-w-0">
              <NTag size="small" :bordered="false" type="info">{{ log.actionType }}</NTag>
              <span class="font-semibold tabular-nums-mono shrink-0">{{ log.swNo }}</span>
              <span class="text-[var(--text-medium)] truncate">{{ log.changeDetails }}</span>
            </div>
            <div class="shrink-0 text-[var(--text-muted)] tabular-nums-mono">
              {{ log.operator || '系统' }} · {{ log.logTime ? log.logTime.replace('T', ' ').slice(0, 16) : '' }}
            </div>
          </div>
          <div
            v-if="!dashboardData || dashboardData.recentLogs.length === 0"
            class="py-6 text-center text-xs text-[var(--text-muted)]"
          >
            暂无变更日志
          </div>
        </div>
      </div>
    </NSpin>
  </WorkbenchLayout>
</template>
