<script setup lang="ts">
import { computed, h, onMounted, ref } from 'vue';
import {
  NButton,
  NDataTable,
  NInput,
  NModal,
  NSelect,
  NTag,
  useMessage,
  type DataTableColumns,
  type DataTableRowKey,
} from 'naive-ui';
import { CheckCircle2, RefreshCw, Terminal } from 'lucide-vue-next';
import { fetchAgentReports, ingestAgentReports } from '@/api/services';
import type { AgentKpiSummary, AgentReport } from '@/types/api';
import { useAuthStore } from '@/stores/auth';
import { copyTextSafe } from '@/utils/clipboard';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const ingesting = ref<boolean>(false);
const reportList = ref<AgentReport[]>([]);
const kpiSummary = ref<AgentKpiSummary | null>(null);
const agentPort = ref<string>(':5188');

const reportFilterMode = ref<'all' | 'pending'>('all');
const defaultSite = ref<string>('');
const checkedRowKeys = ref<DataTableRowKey[]>([]);
const showDeployModal = ref<boolean>(false);

const filterOptions = [
  { label: '全部上报', value: 'all' },
  { label: '仅待入库', value: 'pending' },
];

const deployScriptText = computed<string>(() => {
  const host = window.location.hostname || '10.x.x.x';
  const portPart = agentPort.value ? agentPort.value : ':5188';
  return `@echo off
REM ITAssetManager Windows GPO 登录脚本（兼容 Go Web 服务端 5188 上报口）
set AGENT_EXE=\\\\YOUR-FILESERVER\\ITAssetAgent\\ITAssetAgent.exe
set API_URL=http://${host}${portPart}
set AGENT_TOKEN=请替换为config.yaml中的agent_token

if exist "%AGENT_EXE%" (
    start "" /B "%AGENT_EXE%" --api "%API_URL%" --token "%AGENT_TOKEN%" --mode 标准
)`;
});

const columns: DataTableColumns<AgentReport> = [
  { type: 'selection', disabled: (row) => !row.canIngest },
  {
    title: '状态',
    key: 'statusText',
    width: 145,
    render: (row) => {
      const type = row.ingested ? 'success' : row.canIngest ? 'warning' : 'info';
      return h(NTag, { size: 'small', bordered: false, type }, { default: () => row.statusText });
    },
  },
  {
    title: '主机名',
    key: 'hostName',
    width: 150,
    render: (row) => h('span', { class: 'tabular-nums-mono font-semibold' }, row.hostName || '-'),
  },
  {
    title: 'BIOS 序列号',
    key: 'hostSN',
    width: 165,
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.hostSN || '-'),
  },
  {
    title: '终端 IP',
    key: 'ipAddress',
    width: 165,
    ellipsis: { tooltip: true },
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.ipAddress || '-'),
  },
  {
    title: '上报来源 IP',
    key: 'sourceIp',
    width: 130,
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs text-[var(--text-muted)]' }, row.sourceIp || '-'),
  },
  {
    title: '接收时间',
    key: 'receivedAt',
    width: 170,
    render: (row) =>
      h('span', { class: 'tabular-nums-mono text-xs' }, row.receivedAt ? row.receivedAt.replace('T', ' ').slice(0, 19) : '-'),
  },
];

async function loadData(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchAgentReports(reportFilterMode.value === 'pending');
    reportList.value = res.items;
    kpiSummary.value = res.kpi;
    agentPort.value = res.agentPort || ':5188';
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

async function handleIngest(): Promise<void> {
  const reportIds = checkedRowKeys.value.map(Number);
  if (reportIds.length === 0) {
    message.warning('请先勾选状态为【待入库】的终端记录');
    return;
  }
  ingesting.value = true;
  try {
    const res = await ingestAgentReports(reportIds, defaultSite.value.trim());
    message.success(res.message);
    checkedRowKeys.value = [];
    await loadData();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    ingesting.value = false;
  }
}

async function copyDeployScript(): Promise<void> {
  const copied = await copyTextSafe(deployScriptText.value);
  if (copied) {
    message.success('GPO 登录脚本已复制到剪贴板');
  } else {
    message.warning('自动复制受限，请手动选中下方脚本后按 Ctrl+C 复制');
  }
}

onMounted(loadData);
</script>

<template>
  <WorkbenchLayout>
    <template #kpi>
      <div class="grid grid-cols-2 md:grid-cols-4 gap-2.5">
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">累计上报记录</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ kpiSummary?.totalReports ?? '-' }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="reportFilterMode = 'pending'; loadData()">
          <div class="text-[11px] text-[var(--text-muted)]">待审核入库新机</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">{{ kpiSummary?.pendingCount ?? '-' }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">已审核入库</div>
          <div class="text-xl font-bold mt-1 text-emerald-500 tabular-nums-mono">{{ kpiSummary?.ingestedCount ?? '-' }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">去重独立终端</div>
          <div class="text-xl font-bold mt-1 text-sky-500 tabular-nums-mono">{{ kpiSummary?.distinctHosts ?? '-' }}</div>
        </div>
      </div>
    </template>

    <template #filter>
      <NSelect
        v-model:value="reportFilterMode"
        size="small"
        :options="filterOptions"
        class="w-[130px]"
        @update:value="loadData"
      />
      <NInput
        v-model:value="defaultSite"
        size="small"
        placeholder="入库默认厂区（可选）"
        class="w-[165px]"
      />
    </template>

    <template #actions>
      <NButton
        v-if="authStore.canEditAssets"
        size="small"
        type="primary"
        :loading="ingesting"
        :disabled="checkedRowKeys.length === 0"
        @click="handleIngest"
      >
        <template #icon><CheckCircle2 :size="14" /></template>
        一键入库
      </NButton>
      <NButton size="small" secondary @click="showDeployModal = true">
        <template #icon><Terminal :size="14" /></template>
        部署配置
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadData">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NDataTable
      v-model:checked-row-keys="checkedRowKeys"
      :columns="columns"
      :data="reportList"
      :loading="loading"
      :row-key="(row: AgentReport) => row.reportId"
      :bordered="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
    />

    <template #footer>
      <span>兼容端口 {{ agentPort }} · 接收现有 ITAssetAgent.exe 硬件与 SSD/蓝屏/主使用人实机遥测</span>
      <span class="tabular-nums-mono">当前显示 {{ reportList.length }} 条</span>
    </template>
  </WorkbenchLayout>

  <NModal v-model:show="showDeployModal" preset="card" title="GPO 登录脚本部署指引" class="w-[620px] max-w-[92vw]">
    <p class="text-xs text-[var(--text-muted)] mb-3">
      现有 Windows 域内客户端继续运行 ITAssetAgent.exe，无需重新编译客户端。将以下脚本配置为域控 GPO 用户登录脚本即可自动上报：
    </p>
    <pre class="p-3 rounded-lg bg-[var(--bg-subtle)] text-xs tabular-nums-mono overflow-x-auto border border-[var(--border-modern)]">{{ deployScriptText }}</pre>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showDeployModal = false">关闭窗口</NButton>
        <NButton type="primary" @click="copyDeployScript">复制脚本</NButton>
      </div>
    </template>
  </NModal>
</template>
