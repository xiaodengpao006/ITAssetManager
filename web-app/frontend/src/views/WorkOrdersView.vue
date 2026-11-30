<script setup lang="ts">
import { h, onMounted, ref } from 'vue';
import {
  NButton,
  NDataTable,
  NForm,
  NFormItem,
  NInput,
  NModal,
  NSelect,
  NTag,
  useMessage,
  type DataTableColumns,
} from 'naive-ui';
import { Plus, RefreshCw, Search } from 'lucide-vue-next';
import { createWorkOrder, fetchWorkOrders, resolveWorkOrder } from '@/api/phase2Services';
import type { WorkOrderTicket } from '@/types/phase2';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const ticketList = ref<WorkOrderTicket[]>([]);
const kpiData = ref({ total: 0, open: 0, resolved: 0 });

const filterStatus = ref<string>('all');
const searchKeyword = ref<string>('');

// 新建工单弹窗
const showCreateModal = ref<boolean>(false);
const newTicket = ref({
  swNo: '',
  requester: '',
  issueCategory: '硬件故障',
  symptom: '',
  keywords: '',
});

// 办结工单弹窗
const showResolveModal = ref<boolean>(false);
const resolvingTicket = ref<WorkOrderTicket | null>(null);
const resolveSolution = ref<string>('');
const restoreAssetStatus = ref<string>('在用');

const statusFilterOptions = [
  { label: '全部工单', value: 'all' },
  { label: '待跟进处理', value: 'open' },
  { label: '已解决归档', value: 'resolved' },
];
const categoryOptions = ['硬件故障', '系统蓝屏', '网络异常', '打印外设', '软件授权', '其他'].map((v) => ({ label: v, value: v }));
const restoreStatusOptions = [
  { label: '恢复资产为「在用」', value: '在用' },
  { label: '恢复资产为「备用」', value: '备用' },
  { label: '暂不变更资产状态', value: '' },
];

const columns: DataTableColumns<WorkOrderTicket> = [
  { title: '工单号', key: 'ticketId', width: 80, render: (row) => h('span', { class: 'tabular-nums-mono font-semibold' }, `#${row.ticketId}`) },
  {
    title: '状态',
    key: 'isResolved',
    width: 88,
    render: (row) =>
      h(
        NTag,
        { size: 'small', bordered: false, type: row.isResolved ? 'success' : 'warning' },
        { default: () => (row.isResolved ? '已解决' : '待处理') },
      ),
  },
  { title: '资产编号', key: 'swNo', width: 115, render: (row) => h('span', { class: 'tabular-nums-mono' }, row.swNo || '-') },
  { title: '报修人', key: 'requester', width: 92 },
  { title: '故障分类', key: 'issueCategory', width: 98 },
  { title: '故障现象', key: 'symptom', width: 240, ellipsis: { tooltip: true } },
  { title: '排障方案', key: 'solution', width: 220, ellipsis: { tooltip: true }, render: (row) => row.solution || '-' },
  { title: '处理人', key: 'handler', width: 88 },
  {
    title: '登记时间',
    key: 'repairDate',
    width: 155,
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs text-[var(--text-muted)]' }, row.repairDate ? row.repairDate.replace('T', ' ').slice(0, 16) : '-'),
  },
  {
    title: '操作',
    key: 'actions',
    width: 105,
    fixed: 'right',
    render: (row) =>
      !row.isResolved && authStore.canEditAssets
        ? h(
            NButton,
            { size: 'tiny', type: 'primary', secondary: true, onClick: () => openResolve(row) },
            { default: () => '办结工单' },
          )
        : null,
  },
];

async function loadData(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchWorkOrders({
      status: filterStatus.value === 'all' ? undefined : filterStatus.value,
      search: searchKeyword.value.trim() || undefined,
    });
    ticketList.value = res.items;
    kpiData.value = res.kpi;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

async function handleCreate(): Promise<void> {
  if (!newTicket.value.requester.trim() || !newTicket.value.symptom.trim()) {
    message.warning('请填写报修人与故障现象');
    return;
  }
  try {
    await createWorkOrder(newTicket.value);
    message.success('维修工单已登记');
    showCreateModal.value = false;
    newTicket.value = { swNo: '', requester: '', issueCategory: '硬件故障', symptom: '', keywords: '' };
    await loadData();
  } catch (error) {
    message.error((error as Error).message);
  }
}

function openResolve(ticket: WorkOrderTicket): void {
  resolvingTicket.value = ticket;
  resolveSolution.value = ticket.solution || '';
  restoreAssetStatus.value = '在用';
  showResolveModal.value = true;
}

async function handleResolve(): Promise<void> {
  if (!resolvingTicket.value || !resolveSolution.value.trim()) {
    message.warning('请填写最终排障方案');
    return;
  }
  try {
    await resolveWorkOrder(resolvingTicket.value.ticketId, {
      solution: resolveSolution.value.trim(),
      restoreAssetStatus: restoreAssetStatus.value,
    });
    message.success('工单已办结');
    showResolveModal.value = false;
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
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterStatus = 'all'; loadData()">
          <div class="text-[11px] text-[var(--text-muted)]">全部工单</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ kpiData.total }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterStatus = 'open'; loadData()">
          <div class="text-[11px] text-[var(--text-muted)]">待处理工单</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">{{ kpiData.open }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterStatus = 'resolved'; loadData()">
          <div class="text-[11px] text-[var(--text-muted)]">已解决归档</div>
          <div class="text-xl font-bold mt-1 text-emerald-500 tabular-nums-mono">{{ kpiData.resolved }}</div>
        </div>
      </div>
    </template>

    <template #filter>
      <NInput
        v-model:value="searchKeyword"
        size="small"
        clearable
        placeholder="搜索资产编号/报修人/故障现象..."
        class="w-[240px]"
        @keyup.enter="loadData"
        @clear="loadData"
      >
        <template #prefix><Search :size="14" class="text-[var(--text-muted)]" /></template>
      </NInput>
      <NSelect v-model:value="filterStatus" size="small" :options="statusFilterOptions" class="w-[130px]" @update:value="loadData" />
    </template>

    <template #actions>
      <NButton v-if="authStore.canEditAssets" size="small" type="primary" @click="showCreateModal = true">
        <template #icon><Plus :size="14" /></template>
        登记报修
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadData">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NDataTable
      :columns="columns"
      :data="ticketList"
      :loading="loading"
      :row-key="(row: WorkOrderTicket) => row.ticketId"
      :bordered="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
      :scroll-x="1260"
    />
  </WorkbenchLayout>

  <NModal v-model:show="showCreateModal" preset="card" title="登记维修工单" class="w-[500px] max-w-[92vw]">
    <NForm label-placement="top" size="small">
      <div class="grid grid-cols-2 gap-3">
        <NFormItem label="关联资产编号（可选）"><NInput v-model:value="newTicket.swNo" placeholder="填后自动联动置为维修中" /></NFormItem>
        <NFormItem label="报修人" required><NInput v-model:value="newTicket.requester" placeholder="提交员工姓名" /></NFormItem>
      </div>
      <NFormItem label="故障分类"><NSelect v-model:value="newTicket.issueCategory" :options="categoryOptions" /></NFormItem>
      <NFormItem label="故障现象描述" required>
        <NInput v-model:value="newTicket.symptom" type="textarea" :rows="3" placeholder="详细描述设备故障现象" />
      </NFormItem>
      <NFormItem label="检索关键字（可选）"><NInput v-model:value="newTicket.keywords" placeholder="例如：蓝屏、无法打印" /></NFormItem>
    </NForm>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showCreateModal = false">取消操作</NButton>
        <NButton type="primary" @click="handleCreate">确认登记</NButton>
      </div>
    </template>
  </NModal>

  <NModal
    v-model:show="showResolveModal"
    preset="card"
    :title="resolvingTicket ? `办结工单 #${resolvingTicket.ticketId}` : '办结工单'"
    class="w-[460px] max-w-[92vw]"
  >
    <NForm label-placement="top" size="small">
      <NFormItem label="最终排障方案" required>
        <NInput v-model:value="resolveSolution" type="textarea" :rows="3" placeholder="填写处理过程与更换备件说明" />
      </NFormItem>
      <NFormItem v-if="resolvingTicket?.swNo" label="关联资产状态联动">
        <NSelect v-model:value="restoreAssetStatus" :options="restoreStatusOptions" />
      </NFormItem>
    </NForm>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showResolveModal = false">取消操作</NButton>
        <NButton type="primary" @click="handleResolve">确认办结</NButton>
      </div>
    </template>
  </NModal>
</template>
