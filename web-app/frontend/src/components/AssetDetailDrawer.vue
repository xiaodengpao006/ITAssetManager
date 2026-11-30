<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import {
  NButton,
  NDescriptions,
  NDescriptionsItem,
  NDrawer,
  NDrawerContent,
  NInput,
  NSpin,
  NTabs,
  NTabPane,
  NTag,
  NTimeline,
  NTimelineItem,
  useMessage,
} from 'naive-ui';
import { fetchAssetDetail, probeSingleAssetNetwork } from '@/api/services';
import type { Asset, AssetLog, AssetSoftwareItem } from '@/types/api';
import type { WorkOrderTicket } from '@/types/phase2';
import { useAuthStore } from '@/stores/auth';

interface AssetDetailDrawerProps {
  show: boolean;
  swNo: string;
}

const props = defineProps<AssetDetailDrawerProps>();
const emit = defineEmits<{
  (event: 'update:show', value: boolean): void;
  (event: 'edit', asset: Asset): void;
  (event: 'transfer', asset: Asset): void;
  (event: 'printLabel', asset: Asset): void;
  (event: 'probed'): void;
}>();

const message = useMessage();
const authStore = useAuthStore();
const loading = ref<boolean>(false);
const probing = ref<boolean>(false);
const assetDetail = ref<Asset | null>(null);
const auditLogs = ref<AssetLog[]>([]);
const softwareList = ref<AssetSoftwareItem[]>([]);
const workOrderList = ref<WorkOrderTicket[]>([]);
const softwareFilter = ref<string>('');

const filteredSoftwareList = computed<AssetSoftwareItem[]>(() => {
  const keyword = softwareFilter.value.trim().toLowerCase();
  if (!keyword) return softwareList.value;
  return softwareList.value.filter(
    (item) =>
      item.displayName.toLowerCase().includes(keyword) ||
      item.publisher.toLowerCase().includes(keyword) ||
      item.displayVersion.toLowerCase().includes(keyword),
  );
});

async function loadAssetDetail(): Promise<void> {
  if (!props.swNo) return;
  loading.value = true;
  try {
    const result = await fetchAssetDetail(props.swNo);
    assetDetail.value = result.asset;
    auditLogs.value = result.logs || [];
    softwareList.value = result.software || [];
    workOrderList.value = result.workOrders || [];
    softwareFilter.value = '';
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

async function handleProbeNetwork(): Promise<void> {
  if (!assetDetail.value) return;
  probing.value = true;
  try {
    const probeResult = await probeSingleAssetNetwork(assetDetail.value.swNo);
    message.info(
      probeResult.online
        ? `探测在线 (${probeResult.latencyMs ?? 1} ms · ${probeResult.openPorts})`
        : `设备离线 (${probeResult.target || '无 IP'})`,
    );
    await loadAssetDetail();
    emit('probed');
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    probing.value = false;
  }
}

watch(
  () => [props.show, props.swNo],
  ([visible]) => {
    if (visible && props.swNo) {
      void loadAssetDetail();
    }
  },
);
</script>

<template>
  <NDrawer
    :show="props.show"
    :width="600"
    placement="right"
    @update:show="emit('update:show', $event)"
  >
    <NDrawerContent :title="assetDetail ? `${assetDetail.swNo} · 资产详情` : '资产详情'" closable>
      <NSpin :show="loading">
        <div v-if="assetDetail" class="space-y-4">
          <!-- 顶部快捷四字动作条 -->
          <div class="flex flex-wrap items-center gap-2">
            <NButton
              v-if="authStore.canEditAssets"
              size="small"
              type="primary"
              @click="emit('edit', assetDetail)"
            >
              编辑设备
            </NButton>
            <NButton
              v-if="authStore.canEditAssets"
              size="small"
              secondary
              @click="emit('transfer', assetDetail)"
            >
              办理转移
            </NButton>
            <NButton size="small" secondary :loading="probing" @click="handleProbeNetwork">
              网络探测
            </NButton>
            <NButton size="small" secondary @click="emit('printLabel', assetDetail)">
              打印标签
            </NButton>
          </div>

          <!-- 实机遥测健康摘要卡（Agent SMART / 30天蓝屏 / 14天主使用人） -->
          <div class="grid grid-cols-3 gap-2.5">
            <div class="kpi-capsule">
              <div class="text-[11px] text-[var(--text-muted)]">SSD 剩余寿命</div>
              <div
                class="text-lg font-bold mt-1 tabular-nums-mono"
                :class="
                  assetDetail.ssdRemainingLifePercent !== null && assetDetail.ssdRemainingLifePercent <= 30
                    ? 'text-red-500'
                    : 'text-emerald-500'
                "
              >
                {{ assetDetail.ssdRemainingLifePercent !== null ? `${assetDetail.ssdRemainingLifePercent}%` : '未上报' }}
              </div>
            </div>
            <div class="kpi-capsule">
              <div class="text-[11px] text-[var(--text-muted)]">近 30 天蓝屏</div>
              <div
                class="text-lg font-bold mt-1 tabular-nums-mono"
                :class="
                  assetDetail.bsodCount30d !== null && assetDetail.bsodCount30d > 0
                    ? 'text-red-500'
                    : 'text-emerald-500'
                "
              >
                {{ assetDetail.bsodCount30d !== null ? `${assetDetail.bsodCount30d} 次` : '未上报' }}
              </div>
            </div>
            <div class="kpi-capsule">
              <div class="text-[11px] text-[var(--text-muted)]">14 天主使用人</div>
              <div class="text-sm font-semibold mt-1.5 truncate">
                {{ assetDetail.primaryUser14d || '未上报' }}
              </div>
            </div>
          </div>

          <NTabs type="line" animated size="small">
            <NTabPane name="base" tab="核心档案">
              <NDescriptions :column="2" label-placement="left" bordered size="small">
                <NDescriptionsItem label="资产编号">
                  <span class="tabular-nums-mono font-semibold">{{ assetDetail.swNo }}</span>
                </NDescriptionsItem>
                <NDescriptionsItem label="资产状态">
                  <NTag size="small" :bordered="false" type="info">{{ assetDetail.status || '-' }}</NTag>
                </NDescriptionsItem>
                <NDescriptionsItem label="责任人">{{ assetDetail.ownerName || '-' }}</NDescriptionsItem>
                <NDescriptionsItem label="使用部门">{{ assetDetail.department || '-' }}</NDescriptionsItem>
                <NDescriptionsItem label="厂区 / 楼层">{{ assetDetail.site || '-' }} {{ assetDetail.floor }}</NDescriptionsItem>
                <NDescriptionsItem label="设备类型">{{ assetDetail.deviceType || '-' }}</NDescriptionsItem>
                <NDescriptionsItem label="品牌型号" :span="2">
                  {{ assetDetail.brand }} {{ assetDetail.model }}
                </NDescriptionsItem>
                <NDescriptionsItem label="主机名">
                  <span class="tabular-nums-mono">{{ assetDetail.hostName || '-' }}</span>
                </NDescriptionsItem>
                <NDescriptionsItem label="序列号">
                  <span class="tabular-nums-mono">{{ assetDetail.hostSN || '-' }}</span>
                </NDescriptionsItem>
                <NDescriptionsItem label="IP 地址">
                  <span class="tabular-nums-mono">{{ assetDetail.ipAddress || '-' }}</span>
                </NDescriptionsItem>
                <NDescriptionsItem label="MAC 地址">
                  <span class="tabular-nums-mono">{{ assetDetail.macAddress || '-' }}</span>
                </NDescriptionsItem>
                <NDescriptionsItem label="网络模式">{{ assetDetail.networkMode || '-' }}</NDescriptionsItem>
                <NDescriptionsItem label="网络状态">{{ assetDetail.netStatus || '-' }}</NDescriptionsItem>
              </NDescriptions>
            </NTabPane>

            <NTabPane name="hardware" tab="硬件与财务">
              <NDescriptions :column="1" label-placement="left" bordered size="small">
                <NDescriptionsItem label="处理器">{{ assetDetail.processor || '-' }}</NDescriptionsItem>
                <NDescriptionsItem label="内存规格">
                  {{ assetDetail.ram || '-' }} {{ assetDetail.memoryType }} {{ assetDetail.memorySlots }}
                </NDescriptionsItem>
                <NDescriptionsItem label="硬盘配置">
                  {{ assetDetail.hardDisk || '-' }} {{ assetDetail.diskType }} {{ assetDetail.diskModel }}
                </NDescriptionsItem>
                <NDescriptionsItem label="显卡">{{ assetDetail.videoController || '-' }}</NDescriptionsItem>
                <NDescriptionsItem label="操作系统">{{ assetDetail.os || '-' }}</NDescriptionsItem>
                <NDescriptionsItem label="防毒软件">{{ assetDetail.antivirus || '-' }}</NDescriptionsItem>
                <NDescriptionsItem label="购买日期 / 原值">
                  <span class="tabular-nums-mono">
                    {{ assetDetail.buyDate || '-' }} /
                    {{ assetDetail.buyPrice !== null ? `¥ ${assetDetail.buyPrice.toLocaleString()}` : '-' }}
                  </span>
                </NDescriptionsItem>
                <NDescriptionsItem label="维保 / 供应商">
                  {{ assetDetail.warranty || '-' }} {{ assetDetail.vendor }}
                </NDescriptionsItem>
                <NDescriptionsItem label="备注">{{ assetDetail.remark || '-' }}</NDescriptionsItem>
              </NDescriptions>
            </NTabPane>

            <NTabPane name="software" :tab="`已装软件 (${softwareList.length})`">
              <div v-if="softwareList.length > 0" class="space-y-2.5">
                <NInput
                  v-model:value="softwareFilter"
                  size="small"
                  clearable
                  placeholder="快速筛选软件名称、发布商或版本号..."
                />
                <div class="divide-y divide-[var(--border-modern)] border border-[var(--border-modern)] rounded-lg max-h-[420px] overflow-y-auto">
                  <div
                    v-for="sw in filteredSoftwareList"
                    :key="sw.softwareId"
                    class="px-3 py-2 flex items-center justify-between gap-2 text-xs"
                  >
                    <div class="min-w-0">
                      <div class="font-medium truncate">{{ sw.displayName }}</div>
                      <div class="text-[11px] text-[var(--text-muted)] truncate">{{ sw.publisher || '未知发布商' }}</div>
                    </div>
                    <NTag size="tiny" :bordered="false" class="shrink-0 tabular-nums-mono">
                      {{ sw.displayVersion || '-' }}
                    </NTag>
                  </div>
                  <div
                    v-if="filteredSoftwareList.length === 0"
                    class="py-6 text-center text-xs text-[var(--text-muted)]"
                  >
                    无匹配的软件记录
                  </div>
                </div>
              </div>
              <div v-else class="py-8 text-center text-xs text-[var(--text-muted)]">
                该终端暂无 Agent 上报的已装软件记录
              </div>
            </NTabPane>

            <NTabPane name="workOrders" :tab="`关联工单 (${workOrderList.length})`">
              <div v-if="workOrderList.length > 0" class="space-y-2.5">
                <div
                  v-for="ticket in workOrderList"
                  :key="ticket.ticketId"
                  class="p-3 rounded-lg border border-[var(--border-modern)] bg-[var(--bg-subtle)] space-y-1.5 text-xs"
                >
                  <div class="flex items-center justify-between gap-2">
                    <div class="flex items-center gap-2 min-w-0">
                      <NTag size="tiny" :bordered="false" :type="ticket.isResolved ? 'success' : 'warning'">
                        {{ ticket.isResolved ? '已解决' : '待处理' }}
                      </NTag>
                      <span class="font-semibold truncate">{{ ticket.issueCategory || '常规报修' }}</span>
                    </div>
                    <span class="text-[11px] text-[var(--text-muted)] tabular-nums-mono shrink-0">
                      {{ ticket.repairDate ? ticket.repairDate.replace('T', ' ').slice(0, 16) : '-' }}
                    </span>
                  </div>
                  <div class="text-[var(--text-medium)]">故障现象：{{ ticket.symptom || '-' }}</div>
                  <div v-if="ticket.solution" class="text-[var(--text-muted)]">处理方案：{{ ticket.solution }}</div>
                  <div class="text-[11px] text-[var(--text-muted)] flex justify-between pt-1">
                    <span>报修人：{{ ticket.requester || '-' }}</span>
                    <span>处理人：{{ ticket.handler || '待分配' }}</span>
                  </div>
                </div>
              </div>
              <div v-else class="py-8 text-center text-xs text-[var(--text-muted)]">暂无关联报修工单</div>
            </NTabPane>

            <NTabPane name="logs" :tab="`变更履历 (${auditLogs.length})`">
              <NTimeline v-if="auditLogs.length > 0">
                <NTimelineItem
                  v-for="log in auditLogs"
                  :key="log.logId"
                  type="info"
                  :title="`${log.actionType} · ${log.operator || '系统'}`"
                  :content="log.changeDetails"
                  :time="log.logTime ? log.logTime.replace('T', ' ').slice(0, 19) : ''"
                />
              </NTimeline>
              <div v-else class="py-8 text-center text-xs text-[var(--text-muted)]">暂无变更履历</div>
            </NTabPane>
          </NTabs>
        </div>
      </NSpin>
    </NDrawerContent>
  </NDrawer>
</template>
