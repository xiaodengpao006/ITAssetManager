<script setup lang="ts">
import { h, ref } from 'vue';
import {
  NButton,
  NDataTable,
  NInput,
  NTag,
  useMessage,
  type DataTableColumns,
  type DataTableRowKey,
} from 'naive-ui';
import { CheckCircle2, Radar } from 'lucide-vue-next';
import { ingestDiscoveredHosts, runSubnetScan } from '@/api/phase3Services';
import type { DiscoveredHostResult } from '@/types/phase3';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const authStore = useAuthStore();

const targetRange = ref<string>('10.190.48.0/24');
const defaultSite = ref<string>('');
const scanning = ref<boolean>(false);
const ingesting = ref<boolean>(false);

const scannedCount = ref<number>(0);
const onlineCount = ref<number>(0);
const newCount = ref<number>(0);
const discoveredList = ref<DiscoveredHostResult[]>([]);
const checkedRowKeys = ref<DataTableRowKey[]>([]);

const quickSubnets = ['10.190.48.0/24', '10.190.51.0/24', '10.190.52.0/24', '10.190.58.0/24'];

const columns: DataTableColumns<DiscoveredHostResult> = [
  { type: 'selection', disabled: (row) => row.isKnownAsset },
  {
    title: '台账状态',
    key: 'isKnownAsset',
    width: 135,
    render: (row) =>
      h(
        NTag,
        { size: 'small', bordered: false, type: row.isKnownAsset ? 'info' : 'warning' },
        { default: () => (row.isKnownAsset ? `已知 · ${row.matchedSwNo}` : '新发现设备') },
      ),
  },
  {
    title: 'IP 地址',
    key: 'ipAddress',
    width: 135,
    render: (row) => h('span', { class: 'tabular-nums-mono font-semibold text-[var(--accent-primary)]' }, row.ipAddress),
  },
  {
    title: '反查主机名',
    key: 'hostName',
    width: 180,
    ellipsis: { tooltip: true },
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.hostName || '-'),
  },
  { title: '推断类别', key: 'guessedDeviceType', width: 105 },
  {
    title: '响应延迟',
    key: 'latencyMs',
    width: 90,
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, `${row.latencyMs} ms`),
  },
  {
    title: '开放端口指纹',
    key: 'openPorts',
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs text-[var(--text-muted)]' }, row.openPorts),
  },
];

async function handleRunScan(): Promise<void> {
  if (!targetRange.value.trim()) {
    message.warning('请输入要扫描的 CIDR 网段或 IP 区间');
    return;
  }
  scanning.value = true;
  try {
    const res = await runSubnetScan(targetRange.value.trim(), 32);
    scannedCount.value = res.scannedCount;
    onlineCount.value = res.onlineCount;
    newCount.value = res.newCount;
    discoveredList.value = res.items;
    checkedRowKeys.value = res.items.filter((item) => !item.isKnownAsset).map((item) => item.ipAddress);
    message.success(`扫描完成：共探测 ${res.scannedCount} 个地址，在线 ${res.onlineCount} 台（新发现 ${res.newCount} 台）`);
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    scanning.value = false;
  }
}

async function handleBatchIngest(): Promise<void> {
  const selectedIPSet = new Set(checkedRowKeys.value.map(String));
  const targetHosts = discoveredList.value.filter((item) => selectedIPSet.has(item.ipAddress) && !item.isKnownAsset);
  if (targetHosts.length === 0) {
    message.warning('请先勾选未入库的新发现设备');
    return;
  }
  ingesting.value = true;
  try {
    const res = await ingestDiscoveredHosts(targetHosts, defaultSite.value.trim());
    message.success(res.message);
    await handleRunScan();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    ingesting.value = false;
  }
}
</script>

<template>
  <WorkbenchLayout>
    <template #kpi>
      <div class="grid grid-cols-3 gap-2.5">
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">本次探测地址数</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ scannedCount }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">在线存活设备</div>
          <div class="text-xl font-bold mt-1 text-emerald-500 tabular-nums-mono">{{ onlineCount }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">未入账新发现</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">{{ newCount }}</div>
        </div>
      </div>
    </template>

    <template #filter>
      <NInput
        v-model:value="targetRange"
        size="small"
        placeholder="输入 CIDR（如 10.190.48.0/24）或区间（如 10.190.48.1-50）"
        class="w-[270px]"
        @keyup.enter="handleRunScan"
      />
      <NInput
        v-model:value="defaultSite"
        size="small"
        placeholder="入库默认厂区（可选）"
        class="w-[155px]"
      />
      <div class="flex items-center gap-1">
        <NButton
          v-for="subnet in quickSubnets"
          :key="subnet"
          size="tiny"
          quaternary
          @click="targetRange = subnet"
        >
          {{ subnet }}
        </NButton>
      </div>
    </template>

    <template #actions>
      <NButton v-if="authStore.canEditAssets" size="small" type="primary" :loading="scanning" @click="handleRunScan">
        <template #icon><Radar :size="14" /></template>
        开始扫描
      </NButton>
      <NButton
        v-if="authStore.canEditAssets"
        size="small"
        secondary
        :loading="ingesting"
        :disabled="checkedRowKeys.length === 0"
        @click="handleBatchIngest"
      >
        <template #icon><CheckCircle2 :size="14" /></template>
        一键入库
      </NButton>
    </template>

    <NDataTable
      v-model:checked-row-keys="checkedRowKeys"
      :columns="columns"
      :data="discoveredList"
      :loading="scanning"
      :row-key="(row: DiscoveredHostResult) => row.ipAddress"
      :bordered="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
    />

    <template #footer>
      <span>由 Go 32 并发协程池执行高速 TCP 端口指纹与 DNS 反查（单次上限 512 地址）</span>
      <span class="tabular-nums-mono">当前结果 {{ discoveredList.length }} 条</span>
    </template>
  </WorkbenchLayout>
</template>
