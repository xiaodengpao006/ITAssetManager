<script setup lang="ts">
import { h, onMounted, ref } from 'vue';
import {
  NButton,
  NCheckbox,
  NDataTable,
  NForm,
  NFormItem,
  NInput,
  NInputNumber,
  NModal,
  NSelect,
  NTabs,
  NTabPane,
  NTag,
  useMessage,
  type DataTableColumns,
} from 'naive-ui';
import { Plus, RefreshCw, Search } from 'lucide-vue-next';
import { adjustConsumableStock, createConsumable, fetchConsumables } from '@/api/phase2Services';
import type { ConsumableItem, ConsumableLog } from '@/types/phase2';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const itemList = ref<ConsumableItem[]>([]);
const logList = ref<ConsumableLog[]>([]);
const kpiData = ref({ skuCount: 0, totalStock: 0, lowStockCount: 0, totalValue: 0 });

const searchKeyword = ref<string>('');
const lowStockOnly = ref<boolean>(false);

// 新增品类弹窗
const showCreateModal = ref<boolean>(false);
const newItem = ref<Partial<ConsumableItem>>({
  category: '办公备件',
  name: '',
  model: '',
  unit: '个',
  currentStock: 0,
  safeStock: 5,
  location: '',
  unitPrice: null,
  supplier: '',
  remark: '',
});

// 出入库弹窗
const showAdjustModal = ref<boolean>(false);
const activeItem = ref<ConsumableItem | null>(null);
const adjustAction = ref<string>('领用出库');
const adjustQty = ref<number>(1);
const adjustRecipient = ref<string>('');
const adjustDept = ref<string>('');
const adjustSwNo = ref<string>('');
const adjustRemark = ref<string>('');

const actionOptions = ['领用出库', '采购入库', '退还入库', '损耗报废'].map((v) => ({ label: v, value: v }));

/** 兼容原 C# 正数出库流水与历史负数流水，统一识别出库/损耗方向 */
function isOutboundConsumableLog(row: ConsumableLog): boolean {
  return /出库|领用|损耗|报废/.test(row.actionType) || row.quantity < 0;
}

const stockColumns: DataTableColumns<ConsumableItem> = [
  { title: '品类', key: 'category', width: 100 },
  { title: '耗材名称', key: 'name', width: 180, ellipsis: { tooltip: true } },
  { title: '规格型号', key: 'model', width: 150, ellipsis: { tooltip: true } },
  {
    title: '当前库存',
    key: 'currentStock',
    width: 110,
    render: (row) => {
      const isLow = row.currentStock <= row.safeStock;
      return h(
        NTag,
        { size: 'small', bordered: false, type: isLow ? 'error' : 'success' },
        { default: () => `${row.currentStock} ${row.unit}` },
      );
    },
  },
  {
    title: '安全库存',
    key: 'safeStock',
    width: 90,
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, `${row.safeStock} ${row.unit}`),
  },
  { title: '存放货架', key: 'location', width: 130, ellipsis: { tooltip: true } },
  {
    title: '参考单价',
    key: 'unitPrice',
    width: 95,
    render: (row) =>
      h('span', { class: 'tabular-nums-mono text-xs' }, row.unitPrice !== null ? `¥ ${row.unitPrice.toFixed(2)}` : '-'),
  },
  {
    title: '操作',
    key: 'actions',
    width: 165,
    fixed: 'right',
    render: (row) =>
      authStore.canEditAssets
        ? h('div', { class: 'flex items-center gap-1.5' }, [
            h(
              NButton,
              { size: 'tiny', type: 'primary', secondary: true, onClick: () => openAdjust(row, '领用出库') },
              { default: () => '领用出库' },
            ),
            h(
              NButton,
              { size: 'tiny', secondary: true, onClick: () => openAdjust(row, '采购入库') },
              { default: () => '采购入库' },
            ),
          ])
        : null,
  },
];

const logColumns: DataTableColumns<ConsumableLog> = [
  {
    title: '时间',
    key: 'logTime',
    width: 165,
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.logTime ? row.logTime.replace('T', ' ').slice(0, 19) : '-'),
  },
  { title: '耗材名称', key: 'consumableName', width: 170 },
  {
    title: '操作',
    key: 'actionType',
    width: 96,
    render: (row) =>
      h(
        NTag,
        { size: 'small', bordered: false, type: isOutboundConsumableLog(row) ? 'warning' : 'success' },
        { default: () => row.actionType },
      ),
  },
  {
    title: '变动 / 结余',
    key: 'quantity',
    width: 115,
    render: (row) => {
      const sign = isOutboundConsumableLog(row) ? '-' : '+';
      return h('span', { class: 'tabular-nums-mono text-xs font-semibold' }, `${sign}${Math.abs(row.quantity)} → ${row.balanceAfter}`);
    },
  },
  { title: '领用人 / 部门', key: 'recipientName', width: 150, render: (row) => `${row.recipientName || '-'} ${row.department || ''}` },
  { title: '关联资产', key: 'relatedSwNo', width: 110 },
  { title: '经办人', key: 'operator', width: 90 },
  { title: '备注', key: 'remark', ellipsis: { tooltip: true } },
];

async function loadData(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchConsumables({
      search: searchKeyword.value.trim() || undefined,
      lowStockOnly: lowStockOnly.value,
    });
    itemList.value = res.items;
    logList.value = res.logs;
    kpiData.value = res.kpi;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

function openAdjust(item: ConsumableItem, action: string): void {
  activeItem.value = item;
  adjustAction.value = action;
  adjustQty.value = 1;
  adjustRecipient.value = '';
  adjustDept.value = '';
  adjustSwNo.value = '';
  adjustRemark.value = '';
  showAdjustModal.value = true;
}

async function handleCreateConsumable(): Promise<void> {
  if (!newItem.value.name?.trim()) {
    message.warning('请填写耗材名称');
    return;
  }
  try {
    await createConsumable(newItem.value);
    message.success('耗材品类已新增');
    showCreateModal.value = false;
    await loadData();
  } catch (error) {
    message.error((error as Error).message);
  }
}

async function handleSubmitAdjust(): Promise<void> {
  if (!activeItem.value) return;
  try {
    const res = await adjustConsumableStock(activeItem.value.consumableId, {
      actionType: adjustAction.value,
      quantity: adjustQty.value,
      recipientName: adjustRecipient.value.trim(),
      department: adjustDept.value.trim(),
      relatedSwNo: adjustSwNo.value.trim(),
      remark: adjustRemark.value.trim(),
    });
    message.success(res.message);
    showAdjustModal.value = false;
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
      <div class="grid grid-cols-2 md:grid-cols-4 gap-2.5">
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">在管品类 (SKU)</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ kpiData.skuCount }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">库存总件数</div>
          <div class="text-xl font-bold mt-1 text-sky-500 tabular-nums-mono">{{ kpiData.totalStock }}</div>
        </div>
        <div class="kpi-capsule kpi-capsule-clickable" @click="lowStockOnly = !lowStockOnly; loadData()">
          <div class="text-[11px] text-[var(--text-muted)]">低库存预警品类</div>
          <div class="text-xl font-bold mt-1 text-rose-500 tabular-nums-mono">{{ kpiData.lowStockCount }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">库存总估值</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">¥ {{ Math.round(kpiData.totalValue).toLocaleString() }}</div>
        </div>
      </div>
    </template>

    <template #filter>
      <NInput
        v-model:value="searchKeyword"
        size="small"
        clearable
        placeholder="搜索耗材名称/型号/货架..."
        class="w-[230px]"
        @keyup.enter="loadData"
        @clear="loadData"
      >
        <template #prefix><Search :size="14" class="text-[var(--text-muted)]" /></template>
      </NInput>
      <NCheckbox v-model:checked="lowStockOnly" size="small" @update:checked="loadData">仅看缺货预警</NCheckbox>
    </template>

    <template #actions>
      <NButton v-if="authStore.canEditAssets" size="small" type="primary" @click="showCreateModal = true">
        <template #icon><Plus :size="14" /></template>
        新增品类
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadData">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NTabs type="line" class="flex-1 min-h-0 flex flex-col px-3 pt-1" pane-class="flex-1 min-h-0 flex flex-col">
      <NTabPane name="stock" tab="库存台账" class="h-full">
        <NDataTable
          :columns="stockColumns"
          :data="itemList"
          :loading="loading"
          :row-key="(row: ConsumableItem) => row.consumableId"
          :bordered="false"
          size="small"
          flex-height
          class="h-full"
          :scroll-x="1080"
        />
      </NTabPane>
      <NTabPane name="logs" :tab="`出入库流水 (${logList.length})`" class="h-full">
        <NDataTable
          :columns="logColumns"
          :data="logList"
          :row-key="(row: ConsumableLog) => row.logId"
          :bordered="false"
          size="small"
          flex-height
          class="h-full"
          :scroll-x="1050"
        />
      </NTabPane>
    </NTabs>
  </WorkbenchLayout>

  <NModal v-model:show="showCreateModal" preset="card" title="新增耗材品类" class="w-[500px] max-w-[92vw]">
    <NForm label-placement="top" size="small">
      <div class="grid grid-cols-2 gap-3">
        <NFormItem label="分类"><NInput v-model:value="newItem.category" placeholder="如 键鼠外设 / 耗材硒鼓" /></NFormItem>
        <NFormItem label="耗材名称" required><NInput v-model:value="newItem.name" placeholder="如 罗技无线键鼠套装" /></NFormItem>
        <NFormItem label="规格型号"><NInput v-model:value="newItem.model" /></NFormItem>
        <NFormItem label="计量单位"><NInput v-model:value="newItem.unit" placeholder="个 / 盒 / 套" /></NFormItem>
        <NFormItem label="初始库存"><NInputNumber v-model:value="newItem.currentStock" :min="0" class="w-full" /></NFormItem>
        <NFormItem label="安全库存阈值"><NInputNumber v-model:value="newItem.safeStock" :min="0" class="w-full" /></NFormItem>
        <NFormItem label="参考单价 (元)"><NInputNumber v-model:value="newItem.unitPrice" :min="0" class="w-full" /></NFormItem>
        <NFormItem label="存放位置"><NInput v-model:value="newItem.location" placeholder="如 机房 A02 货架" /></NFormItem>
      </div>
    </NForm>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showCreateModal = false">取消操作</NButton>
        <NButton type="primary" @click="handleCreateConsumable">确认保存</NButton>
      </div>
    </template>
  </NModal>

  <NModal
    v-model:show="showAdjustModal"
    preset="card"
    :title="activeItem ? `${adjustAction} · ${activeItem.name}` : '库存调整'"
    class="w-[460px] max-w-[92vw]"
  >
    <NForm label-placement="top" size="small">
      <NFormItem label="操作类型"><NSelect v-model:value="adjustAction" :options="actionOptions" /></NFormItem>
      <NFormItem label="数量" required><NInputNumber v-model:value="adjustQty" :min="1" class="w-full" /></NFormItem>
      <NFormItem label="领用人 / 经手人"><NInput v-model:value="adjustRecipient" placeholder="员工姓名" /></NFormItem>
      <NFormItem label="领用部门"><NInput v-model:value="adjustDept" placeholder="所属部门" /></NFormItem>
      <NFormItem label="关联资产编号（可选）"><NInput v-model:value="adjustSwNo" placeholder="如 SW-00102" /></NFormItem>
      <NFormItem label="备注"><NInput v-model:value="adjustRemark" /></NFormItem>
    </NForm>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showAdjustModal = false">取消操作</NButton>
        <NButton type="primary" @click="handleSubmitAdjust">确认提交</NButton>
      </div>
    </template>
  </NModal>
</template>
