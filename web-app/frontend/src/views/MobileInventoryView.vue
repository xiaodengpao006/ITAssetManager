<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import { NButton, NInput, NSelect, NTag, useMessage } from 'naive-ui';
import { ArrowLeft, Camera, CheckCircle2, Search, X } from 'lucide-vue-next';
import { fetchAssetDetail } from '@/api/services';
import { fetchInventoryTasks, submitInventoryScan } from '@/api/phase2Services';
import { useAuthStore } from '@/stores/auth';
import type { Asset } from '@/types/api';
import type { InventoryTask } from '@/types/phase2';

/**
 * 移动端扫码盘点专属页 (/inventory/mobile)：
 * - 支持 HTTPS 下调用手机后置摄像头 + 浏览器原生 BarcodeDetector 实时解码。
 * - 支持非 HTTPS 内网 HTTP 环境下使用蓝牙扫码枪或手动输入无缝兜底。
 */
const router = useRouter();
const message = useMessage();
const authStore = useAuthStore();

const taskList = ref<InventoryTask[]>([]);
const selectedTaskId = ref<number | null>(null);
const swNoInput = ref<string>('');
const queriedAsset = ref<Asset | null>(null);
const assetNotFound = ref<boolean>(false);
const actualOwner = ref<string>('');
const actualDept = ref<string>('');
const submitting = ref<boolean>(false);

// 摄像头状态
const cameraActive = ref<boolean>(false);
const videoRef = ref<HTMLVideoElement | null>(null);
let mediaStream: MediaStream | null = null;
let scanTimer: number | null = null;

const taskOptions = computed(() =>
  taskList.value.map((task) => ({
    label: `${task.taskName} (${task.checkedAssets}/${task.totalAssets})`,
    value: task.taskId,
  })),
);

async function loadTasks(): Promise<void> {
  try {
    const res = await fetchInventoryTasks();
    taskList.value = res.items;
    if (!selectedTaskId.value && taskList.value.length > 0) {
      selectedTaskId.value = taskList.value[0].taskId;
    }
  } catch (error) {
    message.error((error as Error).message);
  }
}

async function handleLookupAsset(): Promise<void> {
  const code = swNoInput.value.trim();
  if (!code) {
    message.warning('请输入或扫描资产编号');
    return;
  }
  queriedAsset.value = null;
  assetNotFound.value = false;
  try {
    const res = await fetchAssetDetail(code);
    queriedAsset.value = res.asset;
    actualOwner.value = res.asset.ownerName || '';
    actualDept.value = res.asset.department || '';
  } catch {
    assetNotFound.value = true;
    actualOwner.value = '';
    actualDept.value = '';
  }
}

async function handleSubmitScan(isProfit: boolean): Promise<void> {
  if (!selectedTaskId.value) {
    message.warning('请先选择盘点任务');
    return;
  }
  const code = swNoInput.value.trim();
  if (!code) return;

  submitting.value = true;
  try {
    const res = await submitInventoryScan({
      taskId: selectedTaskId.value,
      swNo: code,
      isProfit,
      newOwner: actualOwner.value.trim(),
      newDept: actualDept.value.trim(),
    });
    message.success(res.message);
    if (navigator.vibrate) navigator.vibrate(100);
    swNoInput.value = '';
    queriedAsset.value = null;
    assetNotFound.value = false;
    await loadTasks();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    submitting.value = false;
  }
}

async function startCameraScanner(): Promise<void> {
  if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
    message.warning('当前浏览器非 HTTPS 环境，无法调用实时摄像头；请使用 HTTPS 或直接用扫码枪输入');
    return;
  }
  cameraActive.value = true;
  try {
    mediaStream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' } });
    if (videoRef.value) {
      videoRef.value.srcObject = mediaStream;
      await videoRef.value.play();
    }
    const detectorCtor = (window as unknown as { BarcodeDetector?: new (opts: { formats: string[] }) => { detect: (el: HTMLVideoElement) => Promise<Array<{ rawValue: string }>> } }).BarcodeDetector;
    if (detectorCtor) {
      const detector = new detectorCtor({ formats: ['qr_code', 'code_128', 'ean_13'] });
      scanTimer = window.setInterval(async () => {
        if (!videoRef.value || !cameraActive.value) return;
        try {
          const detected = await detector.detect(videoRef.value);
          if (detected.length > 0 && detected[0].rawValue) {
            stopCameraScanner();
            swNoInput.value = detected[0].rawValue;
            await handleLookupAsset();
          }
        } catch {
          // 忽略单帧识别异常
        }
      }, 350);
    } else {
      message.info('当前浏览器不支持原生 BarcodeDetector，请手动输入或使用 Chrome/Edge');
    }
  } catch (error) {
    message.error('打开摄像头失败：' + (error as Error).message);
    stopCameraScanner();
  }
}

function stopCameraScanner(): void {
  if (scanTimer !== null) {
    window.clearInterval(scanTimer);
    scanTimer = null;
  }
  if (mediaStream) {
    mediaStream.getTracks().forEach((track) => track.stop());
    mediaStream = null;
  }
  cameraActive.value = false;
}

onMounted(loadTasks);
onBeforeUnmount(stopCameraScanner);
</script>

<template>
  <div class="min-h-screen bg-[var(--bg-window)] text-[var(--text-high)] p-4 max-w-[540px] mx-auto space-y-4">
    <div class="flex items-center justify-between">
      <div class="flex items-center gap-2">
        <NButton size="small" quaternary @click="router.push('/inventory')">
          <template #icon><ArrowLeft :size="16" /></template>
        </NButton>
        <h1 class="text-base font-bold m-0">移动扫码盘点</h1>
      </div>
      <NTag size="small" type="success" :bordered="false">联机模式</NTag>
    </div>

    <div class="surface-card p-4 space-y-3">
      <div>
        <div class="text-xs text-[var(--text-muted)] mb-1">当前盘点任务</div>
        <NSelect v-model:value="selectedTaskId" :options="taskOptions" placeholder="选择进行中的盘点任务" />
      </div>

      <div>
        <div class="text-xs text-[var(--text-muted)] mb-1">资产编号 / 条码扫描</div>
        <div class="flex gap-2">
          <NInput
            v-model:value="swNoInput"
            placeholder="输入或扫码 SW_No"
            autofocus
            @keyup.enter="handleLookupAsset"
          />
          <NButton type="info" secondary @click="startCameraScanner">
            <template #icon><Camera :size="16" /></template>
            扫码识别
          </NButton>
        </div>
      </div>

      <div v-if="cameraActive" class="relative rounded-lg overflow-hidden bg-black">
        <video ref="videoRef" playsinline class="w-full h-[220px] object-cover" />
        <button
          type="button"
          class="absolute top-2 right-2 w-8 h-8 rounded-full bg-black/60 text-white flex items-center justify-center"
          @click="stopCameraScanner"
        >
          <X :size="16" />
        </button>
      </div>

      <NButton type="primary" block @click="handleLookupAsset">
        <template #icon><Search :size="15" /></template>
        检索资产
      </NButton>
    </div>

    <div v-if="queriedAsset || assetNotFound" class="surface-card p-4 space-y-3">
      <div v-if="queriedAsset" class="space-y-1.5 text-sm">
        <div class="flex justify-between">
          <span class="text-[var(--text-muted)]">资产编号</span>
          <span class="font-bold tabular-nums-mono text-[var(--accent-primary)]">{{ queriedAsset.swNo }}</span>
        </div>
        <div class="flex justify-between">
          <span class="text-[var(--text-muted)]">品牌型号</span>
          <span>{{ queriedAsset.brand }} {{ queriedAsset.model }}</span>
        </div>
        <div class="flex justify-between">
          <span class="text-[var(--text-muted)]">原责任人 / 部门</span>
          <span>{{ queriedAsset.ownerName || '未分配' }} · {{ queriedAsset.department || '-' }}</span>
        </div>
        <div class="flex justify-between">
          <span class="text-[var(--text-muted)]">厂区状态</span>
          <span>{{ queriedAsset.site || '-' }} · {{ queriedAsset.status }}</span>
        </div>
      </div>

      <div v-else class="text-sm text-amber-500 font-medium">
        台账未找到编号【{{ swNoInput }}】，可直接登记为现场盘盈资产。
      </div>

      <div v-if="authStore.canEditAssets" class="pt-2 border-t border-[var(--border-modern)] space-y-2">
        <NInput v-model:value="actualOwner" size="small" placeholder="现场实际使用人（留空保持不变）" />
        <NInput v-model:value="actualDept" size="small" placeholder="现场实际部门（留空保持不变）" />
      </div>

      <div v-if="authStore.canEditAssets" class="grid grid-cols-1 gap-2 pt-1">
        <NButton v-if="queriedAsset" type="primary" :loading="submitting" @click="handleSubmitScan(false)">
          <template #icon><CheckCircle2 :size="15" /></template>
          确认已盘
        </NButton>
        <NButton v-else type="warning" secondary :loading="submitting" @click="handleSubmitScan(true)">
          登记盘盈
        </NButton>
      </div>
      <div v-else class="text-xs text-[var(--text-muted)] pt-1">
        当前账号仅具只读权限，无法提交盘点打卡。
      </div>
    </div>
  </div>
</template>
