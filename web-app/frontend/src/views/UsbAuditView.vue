<script setup lang="ts">
import { h, onMounted, ref } from 'vue';
import {
  NButton,
  NCheckbox,
  NDataTable,
  NForm,
  NFormItem,
  NInput,
  NModal,
  NTabs,
  NTabPane,
  NTag,
  useMessage,
  type DataTableColumns,
} from 'naive-ui';
import { Plus, RefreshCw, Search } from 'lucide-vue-next';
import { addUsbWhitelist, deleteUsbWhitelist, fetchUsbOverview } from '@/api/phase3Services';
import type { AuthorizedUsbDevice, UsbAuditLog } from '@/types/phase3';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const onlyUnauthorized = ref<boolean>(false);
const searchKeyword = ref<string>('');

const usbLogs = ref<UsbAuditLog[]>([]);
const whitelist = ref<AuthorizedUsbDevice[]>([]);
const kpiData = ref({ totalLogs: 0, unauthorizedCount: 0, whitelistCount: 0 });

const showAddModal = ref<boolean>(false);
const newDevice = ref<Partial<AuthorizedUsbDevice>>({
  deviceSerial: '',
  deviceName: '',
  capacity: '',
  assignedTo: '',
  department: '',
  securityLevel: '受控读写',
  remark: '',
});

const logColumns: DataTableColumns<UsbAuditLog> = [
  {
    title: '合规判定',
    key: 'isAuthorized',
    width: 105,
    render: (row) =>
      h(
        NTag,
        { size: 'small', bordered: false, type: row.isAuthorized ? 'success' : 'error' },
        { default: () => (row.isAuthorized ? '白名单受信' : '未授权告警') },
      ),
  },
  { title: '终端编号', key: 'swNo', width: 115, render: (row) => h('span', { class: 'tabular-nums-mono font-semibold' }, row.swNo) },
  { title: '主机名', key: 'hostName', width: 125 },
  { title: 'U盘 / 移动硬盘名称', key: 'deviceName', width: 200, ellipsis: { tooltip: true } },
  {
    title: '硬件序列号',
    key: 'deviceSerial',
    width: 180,
    ellipsis: { tooltip: true },
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.deviceSerial),
  },
  { title: '登录用户', key: 'lastUser', width: 95 },
  {
    title: '最近接入时间',
    key: 'lastConnected',
    width: 165,
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs text-[var(--text-muted)]' }, row.lastConnected ? row.lastConnected.replace('T', ' ').slice(0, 19) : '-'),
  },
  {
    title: '操作',
    key: 'actions',
    width: 115,
    fixed: 'right',
    render: (row) =>
      !row.isAuthorized && authStore.canEditAssets
        ? h(
            NButton,
            { size: 'tiny', type: 'primary', secondary: true, onClick: () => openTrustFromLog(row) },
            { default: () => '加入白名单' },
          )
        : null,
  },
];

const whitelistColumns: DataTableColumns<AuthorizedUsbDevice> = [
  { title: '硬件序列号', key: 'deviceSerial', width: 190, render: (row) => h('span', { class: 'tabular-nums-mono font-semibold' }, row.deviceSerial) },
  { title: '设备名称', key: 'deviceName', width: 180 },
  { title: '容量', key: 'capacity', width: 85 },
  { title: '领用人 / 部门', key: 'assignedTo', width: 150, render: (row) => `${row.assignedTo || '-'} · ${row.department || '-'}` },
  { title: '安全级别', key: 'securityLevel', width: 105 },
  { title: '备注', key: 'remark', ellipsis: { tooltip: true } },
  {
    title: '操作',
    key: 'actions',
    width: 90,
    render: (row) =>
      authStore.canEditAssets
        ? h(
            NButton,
            { size: 'tiny', type: 'error', quaternary: true, onClick: () => handleRemoveWhitelist(row.id) },
            { default: () => '移除白名单' },
          )
        : null,
  },
];

async function loadData(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchUsbOverview({
      onlyUnauthorized: onlyUnauthorized.value,
      search: searchKeyword.value.trim() || undefined,
    });
    usbLogs.value = res.logs;
    whitelist.value = res.whitelist;
    kpiData.value = res.kpi;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

function openTrustFromLog(log: UsbAuditLog): void {
  newDevice.value = {
    deviceSerial: log.deviceSerial,
    deviceName: log.deviceName || '企业加密U盘',
    capacity: '',
    assignedTo: log.lastUser || '',
    department: '',
    securityLevel: '受控读写',
    remark: `由终端 ${log.swNo} 审计记录审批入库`,
  };
  showAddModal.value = true;
}

async function handleSaveWhitelist(): Promise<void> {
  if (!newDevice.value.deviceSerial?.trim()) {
    message.warning('请填写 USB 硬件序列号');
    return;
  }
  try {
    await addUsbWhitelist(newDevice.value);
    message.success('已登记至受信白名单');
    showAddModal.value = false;
    await loadData();
  } catch (error) {
    message.error((error as Error).message);
  }
}

async function handleRemoveWhitelist(id: number): Promise<void> {
  try {
    await deleteUsbWhitelist(id);
    message.success('已从白名单移除');
    await loadData();
  } catch (error) {
    message.error((error as Error).message);
  }
}

onMounted(loadData);
</script>

<template>
  <WorkbenchLayout>
    <template #kpi>
      <div class="grid grid-cols-3 gap-2.5">
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">累计 USB 接入痕迹</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ kpiData.totalLogs }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="onlyUnauthorized = !onlyUnauthorized; loadData()">
          <div class="text-[11px] text-[var(--text-muted)]">未授权外设告警</div>
          <div class="text-xl font-bold mt-1 text-rose-500 tabular-nums-mono">{{ kpiData.unauthorizedCount }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">企业受信白名单 U 盘</div>
          <div class="text-xl font-bold mt-1 text-emerald-500 tabular-nums-mono">{{ kpiData.whitelistCount }}</div>
        </div>
      </div>
    </template>

    <template #filter>
      <NInput
        v-model:value="searchKeyword"
        size="small"
        clearable
        placeholder="搜索资产编号/主机名/U盘序列号..."
        class="w-[240px]"
        @keyup.enter="loadData"
        @clear="loadData"
      >
        <template #prefix><Search :size="14" class="text-[var(--text-muted)]" /></template>
      </NInput>
      <NCheckbox v-model:checked="onlyUnauthorized" size="small" @update:checked="loadData">仅看未授权告警</NCheckbox>
    </template>

    <template #actions>
      <NButton
        v-if="authStore.canEditAssets"
        size="small"
        type="primary"
        @click="newDevice = { deviceSerial: '', deviceName: '', capacity: '', assignedTo: '', department: '', securityLevel: '受控读写', remark: '' }; showAddModal = true"
      >
        <template #icon><Plus :size="14" /></template>
        登记白名单
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadData">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NTabs type="line" class="flex-1 min-h-0 flex flex-col px-3 pt-1" pane-class="flex-1 min-h-0 flex flex-col">
      <NTabPane name="logs" :tab="`USB 接入取证记录 (${usbLogs.length})`" class="h-full">
        <NDataTable :columns="logColumns" :data="usbLogs" :loading="loading" :bordered="false" size="small" flex-height class="h-full" :scroll-x="1100" />
      </NTabPane>
      <NTabPane name="whitelist" :tab="`企业受信白名单 (${whitelist.length})`" class="h-full">
        <NDataTable :columns="whitelistColumns" :data="whitelist" :bordered="false" size="small" flex-height class="h-full" />
      </NTabPane>
    </NTabs>
  </WorkbenchLayout>

  <NModal v-model:show="showAddModal" preset="card" title="登记企业受信 USB 白名单" class="w-[460px] max-w-[92vw]">
    <NForm label-placement="top" size="small">
      <NFormItem label="USB 硬件序列号" required><NInput v-model:value="newDevice.deviceSerial" placeholder="必填，区分具体物理设备" /></NFormItem>
      <div class="grid grid-cols-2 gap-3">
        <NFormItem label="设备名称"><NInput v-model:value="newDevice.deviceName" placeholder="如 金士顿加密U盘" /></NFormItem>
        <NFormItem label="容量"><NInput v-model:value="newDevice.capacity" placeholder="如 64GB" /></NFormItem>
        <NFormItem label="保管人"><NInput v-model:value="newDevice.assignedTo" /></NFormItem>
        <NFormItem label="所属部门"><NInput v-model:value="newDevice.department" /></NFormItem>
      </div>
      <NFormItem label="备注"><NInput v-model:value="newDevice.remark" /></NFormItem>
    </NForm>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showAddModal = false">取消操作</NButton>
        <NButton type="primary" @click="handleSaveWhitelist">确认登记</NButton>
      </div>
    </template>
  </NModal>
</template>
