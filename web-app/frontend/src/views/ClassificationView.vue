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
  NTabs,
  NTabPane,
  NTag,
  useMessage,
  type DataTableColumns,
} from 'naive-ui';
import { CheckCircle2, Play, Plus, RefreshCw } from 'lucide-vue-next';
import {
  applyClassificationBatch,
  createClassificationRule,
  createSubnetZone,
  deleteClassificationRule,
  deleteSubnetZone,
  dryRunClassification,
  fetchClassificationOverview,
} from '@/api/phase3Services';
import type { ClassificationDryRunDiff, ClassificationRule, SubnetZoneRule } from '@/types/phase3';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const dryRunning = ref<boolean>(false);
const applying = ref<boolean>(false);
const activeTab = ref<string>('rules');

const rules = ref<ClassificationRule[]>([]);
const subnets = ref<SubnetZoneRule[]>([]);
const dryRunDiffs = ref<ClassificationDryRunDiff[]>([]);

const showRuleModal = ref<boolean>(false);
const newRule = ref<Partial<ClassificationRule>>({
  ruleName: '',
  priority: 50,
  isEnabled: true,
  manufacturerPattern: '',
  modelPattern: '',
  hostnamePattern: '',
  targetDeviceType: '',
  targetNetworkMode: '',
  confidence: 95,
  description: '',
});

const showSubnetModal = ref<boolean>(false);
const newSubnet = ref<Partial<SubnetZoneRule>>({
  subnetCidr: '',
  zoneName: '',
  site: '',
  department: '',
  networkMode: '办公网在线',
  defaultDeviceType: '台式电脑',
  securityLevel: '普通办公业务',
  remark: '',
});

const ruleColumns: DataTableColumns<ClassificationRule> = [
  { title: '优先级', key: 'priority', width: 75 },
  { title: '规则名称', key: 'ruleName', width: 185 },
  { title: '厂商正则', key: 'manufacturerPattern', width: 130, ellipsis: { tooltip: true } },
  { title: '型号正则', key: 'modelPattern', width: 170, ellipsis: { tooltip: true } },
  { title: '目标类型', key: 'targetDeviceType', width: 115 },
  { title: '目标网络模式', key: 'targetNetworkMode', width: 115 },
  { title: '置信度', key: 'confidence', width: 80, render: (row) => `${row.confidence}%` },
  {
    title: '操作',
    key: 'actions',
    width: 90,
    render: (row) =>
      authStore.canEditAssets
        ? h(NButton, { size: 'tiny', type: 'error', quaternary: true, onClick: () => handleDeleteRule(row.ruleId) }, { default: () => '删除规则' })
        : null,
  },
];

const subnetColumns: DataTableColumns<SubnetZoneRule> = [
  { title: 'CIDR 网段', key: 'subnetCidr', width: 145, render: (row) => h('span', { class: 'tabular-nums-mono font-semibold text-[var(--accent-primary)]' }, row.subnetCidr) },
  { title: '安全区域', key: 'zoneName', width: 165 },
  { title: '厂区 / 部门', key: 'site', width: 165, render: (row) => `${row.site || '-'} · ${row.department || '-'}` },
  { title: '网络模式', key: 'networkMode', width: 115, render: (row) => h(NTag, { size: 'small', bordered: false, type: row.networkMode.includes('隔离') ? 'warning' : 'info' }, { default: () => row.networkMode }) },
  { title: '安全级别', key: 'securityLevel', width: 115 },
  { title: '说明', key: 'remark', ellipsis: { tooltip: true } },
  {
    title: '操作',
    key: 'actions',
    width: 90,
    render: (row) =>
      authStore.canEditAssets
        ? h(NButton, { size: 'tiny', type: 'error', quaternary: true, onClick: () => handleDeleteSubnet(row.subnetId) }, { default: () => '删除网段' })
        : null,
  },
];

const diffColumns: DataTableColumns<ClassificationDryRunDiff> = [
  { title: '资产编号', key: 'swNo', width: 115, render: (row) => h('span', { class: 'tabular-nums-mono font-semibold' }, row.swNo) },
  { title: '主机名', key: 'hostName', width: 130 },
  { title: 'IP 地址', key: 'ipAddress', width: 125 },
  { title: '命中规则', key: 'matchedRuleName', width: 180 },
  { title: '置信度', key: 'confidence', width: 80, render: (row) => `${row.confidence}%` },
  { title: '拟变更摘要', key: 'changeSummary' },
];

async function loadData(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchClassificationOverview();
    rules.value = res.rules;
    subnets.value = res.subnets;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

async function handleDryRun(): Promise<void> {
  dryRunning.value = true;
  try {
    const res = await dryRunClassification();
    dryRunDiffs.value = res.diffs;
    activeTab.value = 'diffs';
    message.success(`仿真试跑完成：共评估 ${res.evaluatedCount} 台资产，发现 ${res.changedCount} 项分类优化建议`);
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    dryRunning.value = false;
  }
}

async function handleApplyBatch(): Promise<void> {
  if (dryRunDiffs.value.length === 0) return;
  applying.value = true;
  try {
    const res = await applyClassificationBatch(dryRunDiffs.value);
    message.success(res.message);
    dryRunDiffs.value = [];
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    applying.value = false;
  }
}

async function handleSaveRule(): Promise<void> {
  if (!newRule.value.ruleName?.trim()) {
    message.warning('请填写规则名称');
    return;
  }
  try {
    await createClassificationRule(newRule.value);
    message.success('分类规则已新增');
    showRuleModal.value = false;
    await loadData();
  } catch (error) {
    message.error((error as Error).message);
  }
}

async function handleDeleteRule(id: number): Promise<void> {
  try {
    await deleteClassificationRule(id);
    message.success('规则已删除');
    await loadData();
  } catch (error) {
    message.error((error as Error).message);
  }
}

async function handleSaveSubnet(): Promise<void> {
  if (!newSubnet.value.subnetCidr?.trim() || !newSubnet.value.zoneName?.trim()) {
    message.warning('请填写 CIDR 网段和区域名称');
    return;
  }
  try {
    await createSubnetZone(newSubnet.value);
    message.success('网段策略已新增');
    showSubnetModal.value = false;
    await loadData();
  } catch (error) {
    message.error((error as Error).message);
  }
}

async function handleDeleteSubnet(id: number): Promise<void> {
  try {
    await deleteSubnetZone(id);
    message.success('网段策略已删除');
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
          <div class="text-[11px] text-[var(--text-muted)]">CMDB 分类规则数</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ rules.length }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">IPAM 网段区域数</div>
          <div class="text-xl font-bold mt-1 text-sky-500 tabular-nums-mono">{{ subnets.length }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">本次仿真待生效变更</div>
          <div class="text-xl font-bold mt-1 text-pink-500 tabular-nums-mono">{{ dryRunDiffs.length }}</div>
        </div>
      </div>
    </template>

    <template #filter>
      <NButton v-if="authStore.canEditAssets" size="small" secondary @click="showRuleModal = true">
        <template #icon><Plus :size="14" /></template>
        新增规则
      </NButton>
      <NButton v-if="authStore.canEditAssets" size="small" secondary @click="showSubnetModal = true">
        <template #icon><Plus :size="14" /></template>
        新增网段
      </NButton>
    </template>

    <template #actions>
      <NButton v-if="authStore.canEditAssets" size="small" type="primary" :loading="dryRunning" @click="handleDryRun">
        <template #icon><Play :size="14" /></template>
        仿真运行
      </NButton>
      <NButton
        v-if="authStore.canEditAssets"
        size="small"
        secondary
        :loading="applying"
        :disabled="dryRunDiffs.length === 0"
        @click="handleApplyBatch"
      >
        <template #icon><CheckCircle2 :size="14" /></template>
        批量生效
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadData">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NTabs v-model:value="activeTab" type="line" class="flex-1 min-h-0 flex flex-col px-3 pt-1" pane-class="flex-1 min-h-0 flex flex-col">
      <NTabPane name="rules" :tab="`分类规则库 (${rules.length})`" class="h-full">
        <NDataTable :columns="ruleColumns" :data="rules" :loading="loading" :bordered="false" size="small" flex-height class="h-full" :scroll-x="1020" />
      </NTabPane>
      <NTabPane name="subnets" :tab="`IPAM 网段安全策略 (${subnets.length})`" class="h-full">
        <NDataTable :columns="subnetColumns" :data="subnets" :bordered="false" size="small" flex-height class="h-full" :scroll-x="1050" />
      </NTabPane>
      <NTabPane name="diffs" :tab="`仿真变更预览 (${dryRunDiffs.length})`" class="h-full">
        <NDataTable :columns="diffColumns" :data="dryRunDiffs" :bordered="false" size="small" flex-height class="h-full" />
      </NTabPane>
    </NTabs>
  </WorkbenchLayout>

  <NModal v-model:show="showRuleModal" preset="card" title="新增 CMDB 分类规则" class="w-[500px] max-w-[92vw]">
    <NForm label-placement="top" size="small">
      <div class="grid grid-cols-2 gap-3">
        <NFormItem label="规则名称" required><NInput v-model:value="newRule.ruleName" /></NFormItem>
        <NFormItem label="优先级（越小越优先）"><NInputNumber v-model:value="newRule.priority" :min="1" class="w-full" /></NFormItem>
        <NFormItem label="厂商正则"><NInput v-model:value="newRule.manufacturerPattern" placeholder="如 Advantech|Siemens" /></NFormItem>
        <NFormItem label="型号正则"><NInput v-model:value="newRule.modelPattern" placeholder="如 IPC-|NUC" /></NFormItem>
        <NFormItem label="目标设备类型"><NInput v-model:value="newRule.targetDeviceType" placeholder="如 工业工控机" /></NFormItem>
        <NFormItem label="目标网络模式"><NInput v-model:value="newRule.targetNetworkMode" placeholder="如 生产网隔离" /></NFormItem>
      </div>
      <NFormItem label="说明"><NInput v-model:value="newRule.description" /></NFormItem>
    </NForm>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showRuleModal = false">取消操作</NButton>
        <NButton type="primary" @click="handleSaveRule">确认保存</NButton>
      </div>
    </template>
  </NModal>

  <NModal v-model:show="showSubnetModal" preset="card" title="新增 IPAM 网段安全策略" class="w-[480px] max-w-[92vw]">
    <NForm label-placement="top" size="small">
      <div class="grid grid-cols-2 gap-3">
        <NFormItem label="CIDR 网段" required><NInput v-model:value="newSubnet.subnetCidr" placeholder="如 10.190.60.0/24" /></NFormItem>
        <NFormItem label="安全区域名" required><NInput v-model:value="newSubnet.zoneName" placeholder="如 MES车间专网" /></NFormItem>
        <NFormItem label="厂区"><NInput v-model:value="newSubnet.site" /></NFormItem>
        <NFormItem label="网络模式"><NInput v-model:value="newSubnet.networkMode" placeholder="办公网在线 / 生产网隔离" /></NFormItem>
      </div>
      <NFormItem label="说明"><NInput v-model:value="newSubnet.remark" /></NFormItem>
    </NForm>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showSubnetModal = false">取消操作</NButton>
        <NButton type="primary" @click="handleSaveSubnet">确认保存</NButton>
      </div>
    </template>
  </NModal>
</template>
