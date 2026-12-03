<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import QRCode from 'qrcode';
import { NButton, NModal, NSpin, useMessage } from 'naive-ui';
import type { Asset } from '@/types/api';

interface QrLabelModalProps {
  show: boolean;
  asset?: Asset | null;
  assets?: Asset[];
}

interface LabelRenderItem {
  asset: Asset;
  qrDataUrl: string;
}

const props = defineProps<QrLabelModalProps>();
const emit = defineEmits<{
  (event: 'update:show', value: boolean): void;
}>();

const message = useMessage();
const generating = ref<boolean>(false);
const labelItems = ref<LabelRenderItem[]>([]);

const targetAssets = computed<Asset[]>(() => {
  if (props.assets && props.assets.length > 0) {
    return props.assets;
  }
  return props.asset ? [props.asset] : [];
});

const modalTitle = computed<string>(() =>
  targetAssets.value.length > 1
    ? `批量打印资产二维码标签（共 ${targetAssets.value.length} 张）`
    : '打印资产二维码标签',
);

async function buildQrCodes(): Promise<void> {
  if (!props.show || targetAssets.value.length === 0) {
    labelItems.value = [];
    return;
  }
  generating.value = true;
  try {
    labelItems.value = await Promise.all(
      targetAssets.value.map(async (item) => ({
        asset: item,
        qrDataUrl: await QRCode.toDataURL(item.swNo, {
          width: 148,
          margin: 1,
        }),
      })),
    );
  } catch (error) {
    message.error(`生成二维码失败: ${(error as Error).message}`);
  } finally {
    generating.value = false;
  }
}

watch(
  () => [props.show, targetAssets.value],
  () => {
    void buildQrCodes();
  },
  { immediate: true },
);

function handlePrintLabel(): void {
  window.print();
}
</script>

<template>
  <NModal
    :show="props.show"
    preset="card"
    :title="modalTitle"
    :class="targetAssets.length > 1 ? 'w-[860px] max-w-[95vw]' : 'w-[460px] max-w-[92vw]'"
    @update:show="emit('update:show', $event)"
  >
    <NSpin :show="generating">
      <div class="print-scroll-wrap max-h-[65vh] overflow-y-auto pr-1">
        <div
          v-if="labelItems.length > 0"
          class="print-area"
          :class="labelItems.length > 1 ? 'grid grid-cols-1 sm:grid-cols-2 print:grid-cols-2 gap-3' : ''"
        >
          <div
            v-for="item in labelItems"
            :key="item.asset.swNo"
            class="print-label-card border border-slate-300 rounded-lg p-3.5 bg-white text-slate-900"
          >
            <div class="text-[11px] font-bold tracking-wider text-slate-600 border-b border-slate-200 pb-1 mb-2.5">
              IT FIXED ASSET TAG · 固定资产标识牌
            </div>
            <div class="flex items-center gap-3.5">
              <img :src="item.qrDataUrl" :alt="item.asset.swNo" class="w-[108px] h-[108px] shrink-0" />
              <div class="space-y-1 text-xs min-w-0">
                <div class="text-base font-bold tabular-nums-mono">{{ item.asset.swNo }}</div>
                <div>类型：{{ item.asset.deviceType || '-' }}</div>
                <div class="truncate">型号：{{ item.asset.brand }} {{ item.asset.model }}</div>
                <div class="truncate">
                  责任人：{{ item.asset.ownerName || '库房备用' }} ({{ item.asset.department || '-' }})
                </div>
                <div class="tabular-nums-mono truncate">SN：{{ item.asset.hostSN || '-' }}</div>
                <div>厂区：{{ item.asset.site || '-' }}</div>
              </div>
            </div>
          </div>
        </div>
      </div>
    </NSpin>

    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="emit('update:show', false)">关闭窗口</NButton>
        <NButton type="primary" :disabled="labelItems.length === 0" @click="handlePrintLabel">打印标签</NButton>
      </div>
    </template>
  </NModal>
</template>
