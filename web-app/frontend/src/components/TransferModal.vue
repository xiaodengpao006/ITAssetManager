<script setup lang="ts">
import { ref, watch } from 'vue';
import { NButton, NForm, NFormItem, NInput, NModal, NSelect, useMessage } from 'naive-ui';
import { transferAssetRecord } from '@/api/services';
import type { Asset, TransferCompletedDetail } from '@/types/api';

interface TransferModalProps {
  show: boolean;
  asset: Asset | null;
}

const props = defineProps<TransferModalProps>();
const emit = defineEmits<{
  (event: 'update:show', value: boolean): void;
  (event: 'transferred', detail: TransferCompletedDetail): void;
}>();

const message = useMessage();
const submitting = ref<boolean>(false);
const toOwner = ref<string>('');
const toDept = ref<string>('');
const toSite = ref<string>('');
const toStatus = ref<string>('在用');
const remark = ref<string>('');

const statusOptions = ['在用', '借出', '闲置', '备用'].map((v) => ({ label: v, value: v }));

watch(
  () => [props.show, props.asset],
  ([visible]) => {
    if (visible && props.asset) {
      toOwner.value = '';
      toDept.value = props.asset.department || '';
      toSite.value = props.asset.site || '';
      toStatus.value = '在用';
      remark.value = '';
    }
  },
);

async function handleSubmit(): Promise<void> {
  if (!props.asset) return;
  if (!toOwner.value.trim()) {
    message.warning('请输入新责任人姓名');
    return;
  }
  submitting.value = true;
  try {
    const completedDetail: TransferCompletedDetail = {
      asset: props.asset,
      toOwner: toOwner.value.trim(),
      toDept: toDept.value.trim(),
      toSite: toSite.value.trim(),
      toStatus: toStatus.value,
      remark: remark.value.trim(),
    };
    await transferAssetRecord(props.asset.swNo, {
      toOwner: completedDetail.toOwner,
      toDept: completedDetail.toDept,
      toSite: completedDetail.toSite,
      toStatus: completedDetail.toStatus,
      remark: completedDetail.remark,
    });
    message.success('设备转移手续已登记并写入审计日志');
    emit('update:show', false);
    emit('transferred', completedDetail);
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    submitting.value = false;
  }
}
</script>

<template>
  <NModal
    :show="props.show"
    preset="card"
    :title="props.asset ? `办理转移 · ${props.asset.swNo}` : '办理转移'"
    class="w-[460px] max-w-[92vw]"
    @update:show="emit('update:show', $event)"
  >
    <div v-if="props.asset" class="mb-4 p-3 rounded-lg bg-[var(--bg-subtle)] text-xs space-y-1">
      <div>原责任人：<strong>{{ props.asset.ownerName || '未分配' }}</strong>（{{ props.asset.department || '-' }}）</div>
      <div>设备型号：{{ props.asset.brand }} {{ props.asset.model }} · SN: {{ props.asset.hostSN || '-' }}</div>
    </div>

    <NForm label-placement="top" size="small">
      <NFormItem label="新责任人" required>
        <NInput v-model:value="toOwner" placeholder="请输入接收员工姓名" />
      </NFormItem>
      <NFormItem label="新使用部门">
        <NInput v-model:value="toDept" placeholder="请输入接收部门" />
      </NFormItem>
      <NFormItem label="存放厂区">
        <NInput v-model:value="toSite" placeholder="请输入厂区" />
      </NFormItem>
      <NFormItem label="流转后状态">
        <NSelect v-model:value="toStatus" :options="statusOptions" />
      </NFormItem>
      <NFormItem label="转移说明">
        <NInput v-model:value="remark" type="textarea" :rows="2" placeholder="可选填写交接原因或工单号" />
      </NFormItem>
    </NForm>

    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="emit('update:show', false)">取消操作</NButton>
        <NButton type="primary" :loading="submitting" @click="handleSubmit">确认转移</NButton>
      </div>
    </template>
  </NModal>
</template>
