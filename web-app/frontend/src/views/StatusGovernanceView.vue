<script setup lang="ts">
import { h, onMounted, ref } from 'vue';
import {
  NButton,
  NDataTable,
  NInput,
  NSelect,
  NTabs,
  NTabPane,
  NTag,
  useMessage,
  type DataTableColumns,
} from 'naive-ui';
import { Play, RefreshCw } from 'lucide-vue-next';
import {
  fetchStatusGovernanceOverview,
  processStatusRecommendation,
  triggerStatusGovernanceScan,
  updateStatusPolicy,
} from '@/api/phase2Services';
import type { StatusAuditLog, StatusPolicy, StatusRecommendation } from '@/types/phase2';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const scanning = ref<boolean>(false);
const reviewFilter = ref<string>('待审核');
const policies = ref<StatusPolicy[]>([]);
const recommendations = ref<StatusRecommendation[]>([]);
const auditLogs = ref<StatusAuditLog[]>([]);
const pendingCount = ref<number>(0);

const reviewOptions = ['待审核', '已采纳', '已驳回', '全部'].map((v) => ({ label: v, value: v }));

const recColumns: DataTableColumns<StatusRecommendation> = [
  {
    title: '资产编号',
    key: 'swNo',
    width: 115,
    render: (row) => h('span', { class: 'tabular-nums-mono font-semibold text-[var(--accent-primary)]' }, row.swNo),
  },
  {
    title: '状态跃迁',
    key: 'transition',
    width: 145,
    render: (row) => `${row.currentStatus} → ${row.recommendedStatus}`,
  },
  {
    title: '风险等级',
    key: 'riskLevel',
    width: 88,
    render: (row) =>
      h(
        NTag,
        { size: 'small', bordered: false, type: row.riskLevel.includes('高') ? 'error' : 'warning' },
        { default: () => row.riskLevel },
      ),
  },
  { title: '失联天数', key: 'daysInactive', width: 90, render: (row) => `${row.daysInactive} 天` },
  { title: '责任人 / 部门', key: 'owner', width: 150, render: (row) => `${row.ownerName || '-'} · ${row.department || '-'}` },
  { title: '判定依据', key: 'reason', ellipsis: { tooltip: true } },
  {
    title: '审核状态',
    key: 'reviewStatus',
    width: 88,
    render: (row) =>
      h(
        NTag,
        { size: 'small', bordered: false, type: row.reviewStatus === '已采纳' ? 'success' : row.reviewStatus === '待审核' ? 'warning' : 'default' },
        { default: () => row.reviewStatus },
      ),
  },
  {
    title: '操作',
    key: 'actions',
    width: 165,
    fixed: 'right',
    render: (row) =>
      row.reviewStatus === '待审核' && authStore.canEditAssets
        ? h('div', { class: 'flex items-center gap-1.5' }, [
            h(
              NButton,
              { size: 'tiny', type: 'primary', secondary: true, onClick: () => handleProcessRec(row.recommendationId, true) },
              { default: () => '采纳变更' },
            ),
            h(
              NButton,
              { size: 'tiny', quaternary: true, onClick: () => handleProcessRec(row.recommendationId, false) },
              { default: () => '驳回建议' },
            ),
          ])
        : null,
  },
];

const auditColumns: DataTableColumns<StatusAuditLog> = [
  {
    title: '时间',
    key: 'createdAt',
    width: 165,
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.createdAt ? row.createdAt.replace('T', ' ').slice(0, 19) : '-'),
  },
  { title: '资产编号', key: 'swNo', width: 115 },
  { title: '状态变化', key: 'change', width: 140, render: (row) => `${row.oldStatus} → ${row.newStatus}` },
  { title: '触发规则', key: 'triggerType', width: 120 },
  { title: '原因', key: 'reason', ellipsis: { tooltip: true } },
  { title: '操作人', key: 'operator', width: 110 },
];

async function loadOverview(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchStatusGovernanceOverview(reviewFilter.value);
    policies.value = res.policies;
    recommendations.value = res.recommendations;
    auditLogs.value = res.auditLogs;
    pendingCount.value = res.pendingCount;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

async function handleRunScan(): Promise<void> {
  scanning.value = true;
  try {
    const res = await triggerStatusGovernanceScan();
    message.success(res.message);
    await loadOverview();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    scanning.value = false;
  }
}

async function handleProcessRec(recommendationId: number, approve: boolean): Promise<void> {
  try {
    const res = await processStatusRecommendation(recommendationId, approve);
    message.success(res.message);
    await loadOverview();
  } catch (error) {
    message.error((error as Error).message);
  }
}

async function handleSavePolicy(policy: StatusPolicy): Promise<void> {
  try {
    await updateStatusPolicy(policy.policyKey, policy.policyValue);
    message.success(`策略 ${policy.policyKey} 已生效`);
    await loadOverview();
  } catch (error) {
    message.error((error as Error).message);
  }
}

onMounted(loadOverview);
</script>

<template>
  <WorkbenchLayout>
    <template #kpi>
      <div class="grid grid-cols-3 gap-2.5">
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">待审核状态建议</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">{{ pendingCount }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">生效治理策略</div>
          <div class="text-xl font-bold mt-1 text-sky-500 tabular-nums-mono">{{ policies.length }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">状态跃迁审计记录</div>
          <div class="text-xl font-bold mt-1 text-emerald-500 tabular-nums-mono">{{ auditLogs.length }}</div>
        </div>
      </div>
    </template>

    <template #filter>
      <NSelect
        v-model:value="reviewFilter"
        size="small"
        :options="reviewOptions"
        class="w-[125px]"
        @update:value="loadOverview"
      />
      <span class="text-xs text-[var(--text-muted)]">基于有限状态机（FSM）自动巡检失联僵尸设备并生成人工审批建议</span>
    </template>

    <template #actions>
      <NButton v-if="authStore.canEditAssets" size="small" type="primary" :loading="scanning" @click="handleRunScan">
        <template #icon><Play :size="14" /></template>
        引擎巡检
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadOverview">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NTabs type="line" class="flex-1 min-h-0 flex flex-col px-3 pt-1" pane-class="flex-1 min-h-0 flex flex-col">
      <NTabPane name="recs" :tab="`待审建议池 (${recommendations.length})`" class="h-full">
        <NDataTable
          :columns="recColumns"
          :data="recommendations"
          :loading="loading"
          :row-key="(row: StatusRecommendation) => row.recommendationId"
          :bordered="false"
          size="small"
          flex-height
          class="h-full"
          :scroll-x="1150"
        />
      </NTabPane>

      <NTabPane name="policies" :tab="`FSM 治理策略 (${policies.length})`" class="h-full overflow-y-auto py-2">
        <div class="space-y-2.5 max-w-[780px]">
          <div
            v-for="policy in policies"
            :key="policy.policyKey"
            class="p-3 rounded-lg border border-[var(--border-modern)] bg-[var(--bg-subtle)] flex items-center justify-between gap-4"
          >
            <div class="min-w-0">
              <div class="text-sm font-semibold tabular-nums-mono">{{ policy.policyKey }}</div>
              <div class="text-xs text-[var(--text-muted)] mt-0.5">{{ policy.description }}</div>
            </div>
            <div class="flex items-center gap-2 shrink-0">
              <NInput
                v-model:value="policy.policyValue"
                size="small"
                class="w-[100px]"
                :disabled="!authStore.isAdmin"
              />
              <NButton
                v-if="authStore.isAdmin"
                size="small"
                secondary
                type="primary"
                @click="handleSavePolicy(policy)"
              >
                保存策略
              </NButton>
            </div>
          </div>
        </div>
      </NTabPane>

      <NTabPane name="audit" :tab="`跃迁审计流水 (${auditLogs.length})`" class="h-full">
        <NDataTable
          :columns="auditColumns"
          :data="auditLogs"
          :row-key="(row: StatusAuditLog) => row.logId"
          :bordered="false"
          size="small"
          flex-height
          class="h-full"
        />
      </NTabPane>
    </NTabs>
  </WorkbenchLayout>
</template>
