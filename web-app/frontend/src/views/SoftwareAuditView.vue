<script setup lang="ts">
import { h, onMounted, ref } from 'vue';
import {
  NButton,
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
import { createSoftwarePolicy, deleteSoftwarePolicy, fetchSoftwareOverview } from '@/api/phase3Services';
import type { SoftwareAggregateItem, SoftwareLicenseRecord, SoftwarePolicy } from '@/types/phase3';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const searchKeyword = ref<string>('');
const softwareList = ref<SoftwareAggregateItem[]>([]);
const policyList = ref<SoftwarePolicy[]>([]);
const licenseList = ref<SoftwareLicenseRecord[]>([]);
const kpiData = ref({ distinctSoftware: 0, blacklistHits: 0, overSeatCount: 0, policyCount: 0 });

const showPolicyModal = ref<boolean>(false);
const newPolicy = ref<Partial<SoftwarePolicy>>({
  softwarePattern: '',
  policyType: 'Blacklist',
  maxSeats: 0,
  riskLevel: '高危',
  remark: '',
});

const policyTypeOptions = [
  { label: '违规黑名单 (Blacklist)', value: 'Blacklist' },
  { label: '商业正版授权 (License)', value: 'License' },
];
const riskLevelOptions = ['高危', '中危', '提示'].map((v) => ({ label: v, value: v }));

const softwareColumns: DataTableColumns<SoftwareAggregateItem> = [
  { title: '软件名称', key: 'displayName', width: 260, ellipsis: { tooltip: true } },
  { title: '发布商', key: 'publisher', width: 180, ellipsis: { tooltip: true }, render: (row) => row.publisher || '-' },
  {
    title: '装机台数',
    key: 'installCount',
    width: 100,
    render: (row) => h('span', { class: 'tabular-nums-mono font-bold' }, row.installCount),
  },
  {
    title: '合规状态',
    key: 'policyType',
    width: 145,
    render: (row) => {
      if (row.policyType === 'Blacklist') {
        return h(NTag, { size: 'small', bordered: false, type: 'error' }, { default: () => `违规黑名单 (${row.riskLevel})` });
      }
      if (row.policyType === 'License') {
        return h(
          NTag,
          { size: 'small', bordered: false, type: row.isOverSeated ? 'warning' : 'success' },
          { default: () => (row.isOverSeated ? `超席位 (${row.installCount}/${row.maxSeats})` : `正版受控 (${row.maxSeats}席)`) },
        );
      }
      return h(NTag, { size: 'small', bordered: false }, { default: () => '普通软件' });
    },
  },
  { title: '命中策略关键字', key: 'matchedPolicy', render: (row) => row.matchedPolicy || '-' },
];

const policyColumns: DataTableColumns<SoftwarePolicy> = [
  { title: '匹配关键字', key: 'softwarePattern', width: 180 },
  {
    title: '策略类型',
    key: 'policyType',
    width: 120,
    render: (row) =>
      h(
        NTag,
        { size: 'small', bordered: false, type: row.policyType === 'Blacklist' ? 'error' : 'info' },
        { default: () => (row.policyType === 'Blacklist' ? '违规黑名单' : '商业授权') },
      ),
  },
  { title: '最大席位', key: 'maxSeats', width: 95, render: (row) => (row.policyType === 'License' ? row.maxSeats : '-') },
  { title: '风险级别', key: 'riskLevel', width: 90 },
  { title: '合规说明', key: 'remark', ellipsis: { tooltip: true } },
  {
    title: '操作',
    key: 'actions',
    width: 90,
    render: (row) =>
      authStore.canEditAssets
        ? h(
            NButton,
            { size: 'tiny', type: 'error', quaternary: true, onClick: () => handleDeletePolicy(row.policyId) },
            { default: () => '删除策略' },
          )
        : null,
  },
];

const licenseColumns: DataTableColumns<SoftwareLicenseRecord> = [
  { title: '商业软件名称', key: 'softwareName', width: 220 },
  { title: '厂商', key: 'publisher', width: 160 },
  { title: '授权模式', key: 'licenseType', width: 160 },
  { title: '采购席位', key: 'totalSeats', width: 100 },
  { title: '采购费用', key: 'purchaseCost', render: (row) => `¥ ${Math.round(row.purchaseCost).toLocaleString()}` },
];

async function loadData(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchSoftwareOverview(searchKeyword.value.trim() || undefined);
    softwareList.value = res.software;
    policyList.value = res.policies;
    licenseList.value = res.licenses;
    kpiData.value = res.kpi;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

async function handleCreatePolicy(): Promise<void> {
  if (!newPolicy.value.softwarePattern?.trim()) {
    message.warning('请填写软件关键字');
    return;
  }
  try {
    await createSoftwarePolicy(newPolicy.value);
    message.success('软件策略已保存');
    showPolicyModal.value = false;
    newPolicy.value = { softwarePattern: '', policyType: 'Blacklist', maxSeats: 0, riskLevel: '高危', remark: '' };
    await loadData();
  } catch (error) {
    message.error((error as Error).message);
  }
}

async function handleDeletePolicy(policyId: number): Promise<void> {
  try {
    await deleteSoftwarePolicy(policyId);
    message.success('策略已删除');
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
          <div class="text-[11px] text-[var(--text-muted)]">全网软件种类</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ kpiData.distinctSoftware }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">命中黑名单软件</div>
          <div class="text-xl font-bold mt-1 text-rose-500 tabular-nums-mono">{{ kpiData.blacklistHits }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">商业授权超席预警</div>
          <div class="text-xl font-bold mt-1 text-amber-500 tabular-nums-mono">{{ kpiData.overSeatCount }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">生效合规策略</div>
          <div class="text-xl font-bold mt-1 text-sky-500 tabular-nums-mono">{{ kpiData.policyCount }}</div>
        </div>
      </div>
    </template>

    <template #filter>
      <NInput
        v-model:value="searchKeyword"
        size="small"
        clearable
        placeholder="搜索软件名称或发布商..."
        class="w-[240px]"
        @keyup.enter="loadData"
        @clear="loadData"
      >
        <template #prefix><Search :size="14" class="text-[var(--text-muted)]" /></template>
      </NInput>
    </template>

    <template #actions>
      <NButton v-if="authStore.canEditAssets" size="small" type="primary" @click="showPolicyModal = true">
        <template #icon><Plus :size="14" /></template>
        新增策略
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadData">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NTabs type="line" class="flex-1 min-h-0 flex flex-col px-3 pt-1" pane-class="flex-1 min-h-0 flex flex-col">
      <NTabPane name="software" :tab="`全网软件聚合 (${softwareList.length})`" class="h-full">
        <NDataTable :columns="softwareColumns" :data="softwareList" :loading="loading" :bordered="false" size="small" flex-height class="h-full" />
      </NTabPane>
      <NTabPane name="policies" :tab="`合规与黑名单策略 (${policyList.length})`" class="h-full">
        <NDataTable :columns="policyColumns" :data="policyList" :bordered="false" size="small" flex-height class="h-full" />
      </NTabPane>
      <NTabPane name="licenses" :tab="`商业许可证台账 (${licenseList.length})`" class="h-full">
        <NDataTable :columns="licenseColumns" :data="licenseList" :bordered="false" size="small" flex-height class="h-full" />
      </NTabPane>
    </NTabs>
  </WorkbenchLayout>

  <NModal v-model:show="showPolicyModal" preset="card" title="新增软件合规策略" class="w-[460px] max-w-[92vw]">
    <NForm label-placement="top" size="small">
      <NFormItem label="软件名称匹配关键字" required><NInput v-model:value="newPolicy.softwarePattern" placeholder="如 向日葵 / AutoCAD" /></NFormItem>
      <NFormItem label="策略类型"><NSelect v-model:value="newPolicy.policyType" :options="policyTypeOptions" /></NFormItem>
      <NFormItem v-if="newPolicy.policyType === 'License'" label="最大正版席位数">
        <NInputNumber v-model:value="newPolicy.maxSeats" :min="0" class="w-full" />
      </NFormItem>
      <NFormItem label="风险等级"><NSelect v-model:value="newPolicy.riskLevel" :options="riskLevelOptions" /></NFormItem>
      <NFormItem label="策略说明"><NInput v-model:value="newPolicy.remark" type="textarea" :rows="2" /></NFormItem>
    </NForm>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showPolicyModal = false">取消操作</NButton>
        <NButton type="primary" @click="handleCreatePolicy">确认保存</NButton>
      </div>
    </template>
  </NModal>
</template>
