<script setup lang="ts">
import { computed, h, onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import {
  NButton,
  NDataTable,
  NInput,
  NModal,
  NProgress,
  NSelect,
  NTag,
  useDialog,
  useMessage,
  type DataTableColumns,
} from 'naive-ui';
import { CheckCircle2, Plus, QrCode, RefreshCw, Search, Smartphone, Trash2 } from 'lucide-vue-next';
import {
  completeInventoryTask,
  createInventoryTask,
  deleteInventoryTask,
  fetchInventoryDetails,
  fetchInventoryTasks,
  submitInventoryScan,
  updateInventoryDetailStatus,
} from '@/api/phase2Services';
import type { InventoryDetail, InventoryTask } from '@/types/phase2';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const router = useRouter();
const message = useMessage();
const dialog = useDialog();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const taskList = ref<InventoryTask[]>([]);
const activeTaskId = ref<number | null>(null);
const detailList = ref<InventoryDetail[]>([]);

const filterStatus = ref<string>('全部');
const searchKeyword = ref<string>('');
const scanInputSwNo = ref<string>('');
const scanning = ref<boolean>(false);

const showCreateModal = ref<boolean>(false);
const newTaskName = ref<string>('');
const creatingTask = ref<boolean>(false);

const activeTask = computed<InventoryTask | null>(
  () => taskList.value.find((task) => task.taskId === activeTaskId.value) || null,
);

const progressPercent = computed<number>(() => {
  if (!activeTask.value || activeTask.value.totalAssets <= 0) return 0;
  return Math.round((activeTask.value.checkedAssets * 100) / activeTask.value.totalAssets);
});

const taskSelectOptions = computed(() =>
  taskList.value.map((task) => ({
    label: `${task.taskName} (${task.checkedAssets}/${task.totalAssets}) [${task.status}]`,
    value: task.taskId,
  })),
);

const statusFilterOptions = ['全部', '待盘点', '已盘点', '疑丢失'].map((val) => ({ label: val, value: val }));

const detailColumns: DataTableColumns<InventoryDetail> = [
  {
    title: '资产编号',
    key: 'swNo',
    width: 125,
    render: (row) => h('span', { class: 'tabular-nums-mono font-semibold text-[var(--accent-primary)]' }, row.swNo),
  },
  {
    title: '盘点状态',
    key: 'scanStatus',
    width: 96,
    render: (row) => {
      const tagType =
        row.scanStatus === '已盘点' ? 'success' : row.scanStatus === '疑丢失' ? 'error' : 'warning';
      return h(NTag, { size: 'small', bordered: false, type: tagType }, { default: () => row.scanStatus });
    },
  },
  { title: '厂区', key: 'site', width: 80 },
  { title: '使用部门', key: 'department', width: 120, ellipsis: { tooltip: true } },
  { title: '责任人', key: 'ownerName', width: 95 },
  { title: '设备类型', key: 'deviceType', width: 95 },
  { title: '型号', key: 'model', width: 160, ellipsis: { tooltip: true } },
  {
    title: '打卡时间',
    key: 'scanTime',
    width: 165,
    render: (row) =>
      h('span', { class: 'tabular-nums-mono text-xs text-[var(--text-muted)]' }, row.scanTime ? row.scanTime.replace('T', ' ').slice(0, 19) : '-'),
  },
  { title: '盘点人', key: 'operator', width: 88 },
  {
    title: '操作',
    key: 'actions',
    width: 210,
    fixed: 'right',
    render: (row) =>
      authStore.canEditAssets
        ? h('div', { class: 'flex items-center gap-1.5' }, [
            row.scanStatus !== '已盘点'
              ? h(
                  NButton,
                  { size: 'tiny', type: 'primary', secondary: true, onClick: () => handleRowStatus(row.swNo, '已盘点') },
                  { default: () => '确认已盘' },
                )
              : h(
                  NButton,
                  { size: 'tiny', quaternary: true, onClick: () => handleRowStatus(row.swNo, '待盘点') },
                  { default: () => '重置待盘' },
                ),
            row.scanStatus !== '疑丢失'
              ? h(
                  NButton,
                  { size: 'tiny', type: 'error', quaternary: true, onClick: () => handleRowStatus(row.swNo, '疑丢失') },
                  { default: () => '标记疑失' },
                )
              : null,
          ])
        : null,
  },
];

async function loadTasksAndDetails(): Promise<void> {
  loading.value = true;
  try {
    const taskResp = await fetchInventoryTasks();
    taskList.value = taskResp.items;
    if (!activeTaskId.value && taskList.value.length > 0) {
      activeTaskId.value = taskList.value[0].taskId;
    }
    if (activeTaskId.value) {
      const detailResp = await fetchInventoryDetails(activeTaskId.value, {
        status: filterStatus.value === '全部' ? undefined : filterStatus.value,
        search: searchKeyword.value.trim() || undefined,
      });
      detailList.value = detailResp.items;
    } else {
      detailList.value = [];
    }
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

async function handleCreateTask(): Promise<void> {
  if (!newTaskName.value.trim()) {
    message.warning('请输入盘点任务名称');
    return;
  }
  creatingTask.value = true;
  try {
    const res = await createInventoryTask(newTaskName.value.trim());
    message.success(res.message);
    activeTaskId.value = res.taskId;
    newTaskName.value = '';
    showCreateModal.value = false;
    await loadTasksAndDetails();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    creatingTask.value = false;
  }
}

async function handleQuickScan(): Promise<void> {
  if (!activeTaskId.value) {
    message.warning('请先创建或选择盘点任务');
    return;
  }
  const code = scanInputSwNo.value.trim();
  if (!code) return;
  scanning.value = true;
  try {
    const res = await submitInventoryScan({ taskId: activeTaskId.value, swNo: code });
    message.success(res.message);
    scanInputSwNo.value = '';
    await loadTasksAndDetails();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    scanning.value = false;
  }
}

async function handleRowStatus(swNo: string, scanStatus: string): Promise<void> {
  if (!activeTaskId.value) return;
  try {
    await updateInventoryDetailStatus(activeTaskId.value, swNo, scanStatus);
    await loadTasksAndDetails();
  } catch (error) {
    message.error((error as Error).message);
  }
}

async function handleCompleteTask(): Promise<void> {
  if (!activeTaskId.value) return;
  try {
    const res = await completeInventoryTask(activeTaskId.value);
    message.success(res.message);
    await loadTasksAndDetails();
  } catch (error) {
    message.error((error as Error).message);
  }
}

function handleDeleteTask(): void {
  if (!activeTaskId.value || !activeTask.value) return;
  dialog.error({
    title: '删除盘点任务',
    content: `确定删除盘点任务【${activeTask.value.taskName}】及全部明细吗？`,
    positiveText: '删除任务',
    negativeText: '取消操作',
    onPositiveClick: async () => {
      if (!activeTaskId.value) return;
      try {
        await deleteInventoryTask(activeTaskId.value);
        message.success('盘点任务已删除');
        activeTaskId.value = null;
        await loadTasksAndDetails();
      } catch (error) {
        message.error((error as Error).message);
      }
    },
  });
}

onMounted(loadTasksAndDetails);
</script>

<template>
  <WorkbenchLayout>
    <template #kpi>
      <div class="grid grid-cols-2 md:grid-cols-4 gap-2.5">
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">任务应盘总数</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ activeTask?.totalAssets ?? 0 }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterStatus = '已盘点'; loadTasksAndDetails()">
          <div class="text-[11px] text-[var(--text-muted)]">已盘点核验</div>
          <div class="text-xl font-bold mt-1 text-emerald-500 tabular-nums-mono">{{ activeTask?.checkedAssets ?? 0 }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="filterStatus = '待盘点'; loadTasksAndDetails()">
          <div class="text-[11px] text-[var(--text-muted)]">待盘点剩余</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">{{ activeTask?.pendingAssets ?? 0 }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="flex items-center justify-between text-[11px] text-[var(--text-muted)]">
            <span>盘点完成率</span>
            <span class="tabular-nums-mono font-bold text-[var(--accent-primary)]">{{ progressPercent }}%</span>
          </div>
          <div class="mt-2.5">
            <NProgress type="line" :percentage="progressPercent" :show-indicator="false" />
          </div>
        </div>
      </div>
    </template>

    <template #filter>
      <NSelect
        v-model:value="activeTaskId"
        size="small"
        placeholder="选择盘点任务"
        :options="taskSelectOptions"
        class="w-[260px]"
        @update:value="loadTasksAndDetails"
      />
      <NSelect
        v-model:value="filterStatus"
        size="small"
        :options="statusFilterOptions"
        class="w-[105px]"
        @update:value="loadTasksAndDetails"
      />
      <NInput
        v-model:value="searchKeyword"
        size="small"
        clearable
        placeholder="搜索资产编号/责任人/部门..."
        class="w-[200px]"
        @keyup.enter="loadTasksAndDetails"
        @clear="loadTasksAndDetails"
      >
        <template #prefix><Search :size="14" class="text-[var(--text-muted)]" /></template>
      </NInput>
    </template>

    <template #actions>
      <NButton v-if="authStore.canEditAssets" size="small" type="primary" @click="showCreateModal = true">
        <template #icon><Plus :size="14" /></template>
        新建任务
      </NButton>
      <NButton size="small" secondary @click="router.push('/inventory/mobile')">
        <template #icon><Smartphone :size="14" /></template>
        手机扫码
      </NButton>
      <NButton
        v-if="authStore.canEditAssets && activeTask && activeTask.status !== '已完成'"
        size="small"
        secondary
        @click="handleCompleteTask"
      >
        <template #icon><CheckCircle2 :size="14" /></template>
        结案归档
      </NButton>
      <NButton
        v-if="authStore.isAdmin && activeTask"
        size="small"
        type="error"
        quaternary
        @click="handleDeleteTask"
      >
        <template #icon><Trash2 :size="14" /></template>
        删除任务
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadTasksAndDetails">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <!-- 快捷扫码枪输入栏 -->
    <template v-if="authStore.canEditAssets && activeTask" #toolbarExtra>
      <div class="flex items-center gap-2">
        <QrCode :size="16" class="text-[var(--accent-primary)] shrink-0" />
        <NInput
          v-model:value="scanInputSwNo"
          size="small"
          placeholder="使用 USB/蓝牙扫码枪扫描资产标签，或手动输入 SW_No 后按回车直接打卡..."
          class="max-w-[440px]"
          @keyup.enter="handleQuickScan"
        />
        <NButton size="small" type="primary" secondary :loading="scanning" @click="handleQuickScan">
          扫码打卡
        </NButton>
      </div>
    </template>

    <NDataTable
      :columns="detailColumns"
      :data="detailList"
      :loading="loading"
      :row-key="(row: InventoryDetail) => row.detailId"
      :bordered="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
      :scroll-x="1180"
    />

    <template #footer>
      <span>支持扫码枪回车连续打卡与移动端摄像头扫码核验</span>
      <span class="tabular-nums-mono">当前列表 {{ detailList.length }} 条</span>
    </template>
  </WorkbenchLayout>

  <NModal v-model:show="showCreateModal" preset="card" title="新建实物盘点任务" class="w-[420px] max-w-[92vw]">
    <NInput
      v-model:value="newTaskName"
      placeholder="例如：2026年Q4全厂区固定资产盘点"
      autofocus
      @keyup.enter="handleCreateTask"
    />
    <p class="text-xs text-[var(--text-muted)] mt-2">
      系统将自动按当前有效（未报废）台账生成待盘点明细快照。
    </p>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showCreateModal = false">取消操作</NButton>
        <NButton type="primary" :loading="creatingTask" @click="handleCreateTask">确认创建</NButton>
      </div>
    </template>
  </NModal>
</template>
