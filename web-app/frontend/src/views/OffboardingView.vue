<script setup lang="ts">
import { h, ref } from 'vue';
import {
  NButton,
  NDataTable,
  NInput,
  NSelect,
  NTag,
  useDialog,
  useMessage,
  type DataTableColumns,
  type DataTableRowKey,
} from 'naive-ui';
import { CheckCircle2, Printer, Search, UserMinus } from 'lucide-vue-next';
import { executeOffboardingReturn, searchOffboardingAssets } from '@/api/phase2Services';
import type { Asset, HandoverDocument } from '@/types/api';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';
import HandoverSheetModal from '@/components/HandoverSheetModal.vue';

const message = useMessage();
const dialog = useDialog();
const authStore = useAuthStore();

const employeeKeyword = ref<string>('');
const loading = ref<boolean>(false);
const executing = ref<boolean>(false);
const matchedAssets = ref<Asset[]>([]);
const checkedRowKeys = ref<DataTableRowKey[]>([]);
const targetStatus = ref<string>('闲置');
const returnRemark = ref<string>('');
const showHandoverModal = ref<boolean>(false);
const lastHandoverDoc = ref<HandoverDocument | null>(null);

const targetStatusOptions = [
  { label: '转入闲置', value: '闲置' },
  { label: '转入备用', value: '备用' },
];

const columns: DataTableColumns<Asset> = [
  { type: 'selection' },
  {
    title: '资产编号',
    key: 'swNo',
    width: 120,
    render: (row) => h('span', { class: 'tabular-nums-mono font-semibold text-[var(--accent-primary)]' }, row.swNo),
  },
  { title: '当前领用人', key: 'ownerName', width: 100 },
  { title: '使用部门', key: 'department', width: 120 },
  { title: '设备类型', key: 'deviceType', width: 100 },
  { title: '品牌型号', key: 'model', width: 180, render: (row) => `${row.brand} ${row.model}` },
  {
    title: '序列号',
    key: 'hostSN',
    width: 150,
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.hostSN || '-'),
  },
  {
    title: '当前状态',
    key: 'status',
    width: 86,
    render: (row) => h(NTag, { size: 'small', bordered: false, type: 'info' }, { default: () => row.status }),
  },
];

async function handleSearchEmployee(): Promise<void> {
  if (!employeeKeyword.value.trim()) {
    message.warning('请输入离职员工姓名');
    return;
  }
  loading.value = true;
  try {
    const res = await searchOffboardingAssets(employeeKeyword.value.trim());
    matchedAssets.value = res.items;
    checkedRowKeys.value = res.items.map((item) => item.swNo);
    if (res.items.length === 0) {
      message.success(`员工【${employeeKeyword.value.trim()}】名下无未归还固定资产，可直接放行离职！`);
    }
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

function handleConfirmReturn(): void {
  const swNos = checkedRowKeys.value.map(String);
  if (swNos.length === 0) {
    message.warning('请先勾选要退库的资产');
    return;
  }
  const employeeName = employeeKeyword.value.trim();
  const checkedSet = new Set(swNos);
  const assetsSnapshot = matchedAssets.value.filter((item) => checkedSet.has(item.swNo));
  const statusSnapshot = targetStatus.value;
  const remarkSnapshot = returnRemark.value.trim();

  dialog.warning({
    title: '确认办理离职退库',
    content: `确定将员工【${employeeName}】名下选中的 ${swNos.length} 台设备退库并置为【${statusSnapshot}】吗？`,
    positiveText: '办理退库',
    negativeText: '取消操作',
    onPositiveClick: async () => {
      executing.value = true;
      try {
        const res = await executeOffboardingReturn({
          employeeName,
          swNos,
          targetStatus: statusSnapshot,
          remark: remarkSnapshot,
        });
        message.success(res.message);
        lastHandoverDoc.value = {
          docTitle: '员工离职固定资产退库确认单',
          docType: 'offboarding',
          fromOwner: employeeName,
          fromDept: assetsSnapshot[0]?.department || '',
          toOwner: 'IT 资产库房',
          toDept: 'IT 运维部',
          targetSite: assetsSnapshot[0]?.site || '',
          targetStatus: statusSnapshot,
          operator: authStore.currentUser?.realName || authStore.currentUser?.username || 'IT',
          handoverDate: new Date().toISOString().slice(0, 10),
          remark: remarkSnapshot,
          assets: assetsSnapshot,
        };
        showHandoverModal.value = true;
        await handleSearchEmployee();
      } catch (error) {
        message.error((error as Error).message);
      } finally {
        executing.value = false;
      }
    },
  });
}
</script>

<template>
  <WorkbenchLayout>
    <template #kpi>
      <div class="grid grid-cols-1 md:grid-cols-3 gap-2.5">
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">当前核查员工</div>
          <div class="text-lg font-bold mt-1">{{ employeeKeyword || '未输入' }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">名下在管设备</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">{{ matchedAssets.length }} 台</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">离职放行判定</div>
          <div
            class="text-lg font-bold mt-1"
            :class="matchedAssets.length === 0 ? 'text-emerald-500' : 'text-rose-500'"
          >
            {{ employeeKeyword ? (matchedAssets.length === 0 ? '已结清 · 可放行' : '存在未归还设备') : '请输入姓名核查' }}
          </div>
        </div>
      </div>
    </template>

    <template #filter>
      <NInput
        v-model:value="employeeKeyword"
        size="small"
        clearable
        placeholder="输入离职员工姓名核查名下全部设备..."
        class="w-[260px]"
        @keyup.enter="handleSearchEmployee"
      >
        <template #prefix><Search :size="14" class="text-[var(--text-muted)]" /></template>
      </NInput>
      <NButton size="small" type="primary" secondary :loading="loading" @click="handleSearchEmployee">
        核查名下
      </NButton>
      <NSelect v-model:value="targetStatus" size="small" :options="targetStatusOptions" class="w-[110px]" />
      <NInput v-model:value="returnRemark" size="small" placeholder="退库交接备注（如电源齐备）" class="w-[210px]" />
    </template>

    <template #actions>
      <NButton
        v-if="lastHandoverDoc"
        size="small"
        secondary
        @click="showHandoverModal = true"
      >
        <template #icon><Printer :size="14" /></template>
        打印交接
      </NButton>
      <NButton
        v-if="authStore.canEditAssets"
        size="small"
        type="primary"
        :loading="executing"
        :disabled="checkedRowKeys.length === 0"
        @click="handleConfirmReturn"
      >
        <template #icon><UserMinus :size="14" /></template>
        办理退库
      </NButton>
    </template>

    <NDataTable
      v-model:checked-row-keys="checkedRowKeys"
      :columns="columns"
      :data="matchedAssets"
      :loading="loading"
      :row-key="(row: Asset) => row.swNo"
      :bordered="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
    />

    <template #footer>
      <span class="flex items-center gap-1.5">
        <CheckCircle2 :size="13" class="text-emerald-500" />
        批量退库将自动清空原领用人、生成退库交接单并写入审计日志
      </span>
      <span class="tabular-nums-mono">已勾选 {{ checkedRowKeys.length }} / {{ matchedAssets.length }} 台</span>
    </template>
  </WorkbenchLayout>

  <HandoverSheetModal v-model:show="showHandoverModal" :document-data="lastHandoverDoc" />
</template>
