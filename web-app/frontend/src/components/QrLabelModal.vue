<script setup lang="ts">
import { ref, watch } from 'vue';
import QRCode from 'qrcode';
import { NButton, NModal } from 'naive-ui';
import type { Asset } from '@/types/api';

interface QrLabelModalProps {
  show: boolean;
  asset: Asset | null;
}

const props = defineProps<QrLabelModalProps>();
const emit = defineEmits<{
  (event: 'update:show', value: boolean): void;
}>();

const qrDataUrl = ref<string>('');

watch(
  () => [props.show, props.asset],
  async ([visible]) => {
    if (visible && props.asset) {
      qrDataUrl.value = await QRCode.toDataURL(props.asset.swNo, {
        width: 148,
        margin: 1,
      });
    }
  },
);

function handlePrintLabel(): void {
  window.print();
}
</script>

<template>
  <NModal
    :show="props.show"
    preset="card"
    title="打印资产二维码标签"
    class="w-[460px] max-w-[92vw]"
    @update:show="emit('update:show', $event)"
  >
    <div v-if="props.asset" class="print-area border border-slate-300 rounded-lg p-4 bg-white text-slate-900">
      <div class="text-xs font-bold tracking-wider text-slate-600 border-b border-slate-200 pb-1.5 mb-3">
        IT FIXED ASSET TAG · 固定资产标识牌
      </div>
      <div class="flex items-center gap-4">
        <img v-if="qrDataUrl" :src="qrDataUrl" alt="资产二维码" class="w-[116px] h-[116px] shrink-0" />
        <div class="space-y-1.5 text-xs min-w-0">
          <div class="text-base font-bold tabular-nums-mono">{{ props.asset.swNo }}</div>
          <div>类型：{{ props.asset.deviceType || '-' }}</div>
          <div>型号：{{ props.asset.brand }} {{ props.asset.model }}</div>
          <div>责任人：{{ props.asset.ownerName || '库房备用' }} ({{ props.asset.department || '-' }})</div>
          <div class="tabular-nums-mono truncate">SN：{{ props.asset.hostSN || '-' }}</div>
          <div>厂区：{{ props.asset.site || '-' }}</div>
        </div>
      </div>
    </div>

    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="emit('update:show', false)">关闭窗口</NButton>
        <NButton type="primary" @click="handlePrintLabel">打印标签</NButton>
      </div>
    </template>
  </NModal>
</template>
