<script setup lang="ts">
import { h, onMounted, ref } from 'vue';
import {
  NButton,
  NDataTable,
  NInput,
  NPagination,
  useDialog,
  useMessage,
  type DataTableColumns,
  type DataTableRowKey,
} from 'naive-ui';
import { RefreshCw, RotateCcw, Search, Trash2 } from 'lucide-vue-next';
import { fetchRecycleBinList, purgeRecycleBinAssets, restoreRecycleBinAssets } from '@/api/services';
import type { Asset } from '@/types/api';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const dialog = useDialog();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const deletedAssets = ref<Asset[]>([]);
const totalCount = ref<number>(0);
const searchKeyword = ref<string>('');
const currentPage = ref<number>(1);
const pageSize = ref<number>(50);
const checkedRowKeys = ref<DataTableRowKey[]>([]);

const columns: DataTableColumns<Asset> = [
  { type: 'selection' },
  {
    title: '资产编号',
    key: 'swNo',
    width: 120,
    render: (row) => h('span', { class: 'tabular-nums-mono font-semibold' }, row.swNo),
  },
  { title: '厂区', key: 'site', width: 85 },
  { title: '使用部门', key: 'department', width: 120 },
  { title: '责任人', key: 'ownerName', width: 95 },
  { title: '设备类型', key: 'deviceType', width: 100 },
  { title: '品牌型号', key: 'model', width: 180, render: (row) => `${row.brand} ${row.model}` },
  {
    title: '删除时间',
    key: 'deletedAt',
    width: 170,
    render: (row) =>
      h('span', { class: 'tabular-nums-mono text-xs text-[var(--text-muted)]' }, row.deletedAt ? row.deletedAt.replace('T', ' ').slice(0, 19) : '-'),
  },
];

async function loadData(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchRecycleBinList({
      search: searchKeyword.value.trim() || undefined,
      page: currentPage.value,
      pageSize: pageSize.value,
    });
    deletedAssets.value = res.items;
    totalCount.value = res.total;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

function handleSearchOrPageChange(resetToFirstPage: boolean): void {
  checkedRowKeys.value = [];
  if (resetToFirstPage) {
    currentPage.value = 1;
  }
  void loadData();
}

async function handleRestore(): Promise<void> {
  const swNos = checkedRowKeys.value.map(String);
  if (swNos.length === 0) {
    message.warning('请先勾选要恢复的资产');
    return;
  }
  try {
    const res = await restoreRecycleBinAssets(swNos);
    message.success(res.message);
    checkedRowKeys.value = [];
    await loadData();
  } catch (error) {
    message.error((error as Error).message);
  }
}

function handlePurge(): void {
  const swNos = checkedRowKeys.value.map(String);
  if (swNos.length === 0) {
    message.warning('请先勾选要永久清除的记录');
    return;
  }
  dialog.error({
    title: '不可逆删除确认',
    content: `确定永久清除选中的 ${swNos.length} 条资产记录吗？该操作不可恢复！`,
    positiveText: '彻底清除',
    negativeText: '取消操作',
    onPositiveClick: async () => {
      try {
        const res = await purgeRecycleBinAssets(swNos);
        message.success(res.message);
        checkedRowKeys.value = [];
        await loadData();
      } catch (error) {
        message.error((error as Error).message);
      }
    },
  });
}

onMounted(loadData);
</script>

<template>
  <WorkbenchLayout>
    <template #filter>
      <NInput
        v-model:value="searchKeyword"
        size="small"
        clearable
        placeholder="检索已删除资产编号/责任人/主机名..."
        class="w-[260px]"
        @keyup.enter="handleSearchOrPageChange(true)"
        @clear="handleSearchOrPageChange(true)"
      >
        <template #prefix><Search :size="14" class="text-[var(--text-muted)]" /></template>
      </NInput>
    </template>

    <template #actions>
      <NButton
        v-if="authStore.canEditAssets"
        size="small"
        type="primary"
        :disabled="checkedRowKeys.length === 0"
        @click="handleRestore"
      >
        <template #icon><RotateCcw :size="14" /></template>
        恢复资产
      </NButton>
      <NButton
        v-if="authStore.isAdmin"
        size="small"
        type="error"
        secondary
        :disabled="checkedRowKeys.length === 0"
        @click="handlePurge"
      >
        <template #icon><Trash2 :size="14" /></template>
        彻底清除
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadData">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NDataTable
      v-model:checked-row-keys="checkedRowKeys"
      :columns="columns"
      :data="deletedAssets"
      :loading="loading"
      :row-key="(row: Asset) => row.swNo"
      :bordered="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
    />

    <template #footer>
      <span class="tabular-nums-mono">回收站当前共 {{ totalCount }} 条记录</span>
      <NPagination
        v-model:page="currentPage"
        v-model:page-size="pageSize"
        :item-count="totalCount"
        size="small"
        @update:page="handleSearchOrPageChange(false)"
      />
    </template>
  </WorkbenchLayout>
</template>
