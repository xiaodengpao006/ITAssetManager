<script setup lang="ts">
import { computed, h, ref, watch } from 'vue';
import { NAlert, NButton, NDataTable, NModal, NTag, useMessage, type DataTableColumns } from 'naive-ui';
import { Download, FileSpreadsheet, Upload } from 'lucide-vue-next';
import { downloadAssetImportTemplate, uploadAssetsExcelImport } from '@/api/services';
import type { Asset, AssetImportResult } from '@/types/api';

interface AssetImportModalProps {
  show: boolean;
}

const props = defineProps<AssetImportModalProps>();
const emit = defineEmits<{
  (event: 'update:show', value: boolean): void;
  (event: 'imported'): void;
}>();

const message = useMessage();
const fileInputRef = ref<HTMLInputElement | null>(null);
const selectedFile = ref<File | null>(null);
const downloadingTemplate = ref<boolean>(false);
const checking = ref<boolean>(false);
const importing = ref<boolean>(false);
const previewResult = ref<AssetImportResult | null>(null);

const previewColumns: DataTableColumns<Asset> = [
  {
    title: '资产编号',
    key: 'swNo',
    width: 115,
    render: (row) => h('span', { class: 'tabular-nums-mono font-semibold text-[var(--accent-primary)]' }, row.swNo),
  },
  { title: '厂区', key: 'site', width: 75 },
  { title: '使用部门', key: 'department', width: 105, ellipsis: { tooltip: true } },
  { title: '设备类型', key: 'deviceType', width: 88 },
  {
    title: '状态',
    key: 'status',
    width: 72,
    render: (row) => h(NTag, { size: 'tiny', bordered: false, type: 'info' }, { default: () => row.status || '在用' }),
  },
  { title: '责任人', key: 'ownerName', width: 85 },
  {
    title: '品牌型号',
    key: 'model',
    width: 145,
    ellipsis: { tooltip: true },
    render: (row) => `${row.brand || ''} ${row.model || ''}`.trim() || '-',
  },
  {
    title: '序列号',
    key: 'hostSN',
    width: 125,
    ellipsis: { tooltip: true },
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.hostSN || '-'),
  },
  {
    title: 'IP 地址',
    key: 'ipAddress',
    width: 118,
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.ipAddress || '-'),
  },
];

const selectedFileSizeText = computed<string>(() => {
  if (!selectedFile.value) return '';
  const sizeKb = selectedFile.value.size / 1024;
  return sizeKb >= 1024 ? `${(sizeKb / 1024).toFixed(2)} MB` : `${sizeKb.toFixed(1)} KB`;
});

watch(
  () => props.show,
  (visible) => {
    if (visible) {
      selectedFile.value = null;
      previewResult.value = null;
      if (fileInputRef.value) {
        fileInputRef.value.value = '';
      }
    }
  },
);

function triggerFileSelect(): void {
  fileInputRef.value?.click();
}

function handleFileChange(event: Event): void {
  const input = event.target as HTMLInputElement;
  const picked = input.files?.[0] || null;
  if (!picked) return;
  if (!picked.name.toLowerCase().endsWith('.xlsx')) {
    message.warning('仅支持 .xlsx 格式的 Excel 工作簿');
    input.value = '';
    return;
  }
  selectedFile.value = picked;
  previewResult.value = null;
}

async function handleDownloadTemplate(): Promise<void> {
  downloadingTemplate.value = true;
  try {
    await downloadAssetImportTemplate();
    message.success('标准导入模板已开始下载');
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    downloadingTemplate.value = false;
  }
}

async function handleDryRunCheck(): Promise<void> {
  if (!selectedFile.value) {
    message.warning('请先选择待导入的 .xlsx 文件');
    return;
  }
  checking.value = true;
  try {
    previewResult.value = await uploadAssetsExcelImport(selectedFile.value, true);
    message.success(previewResult.value.message);
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    checking.value = false;
  }
}

async function handleCommitImport(): Promise<void> {
  if (!selectedFile.value) {
    message.warning('请先选择待导入的 .xlsx 文件');
    return;
  }
  importing.value = true;
  try {
    const result = await uploadAssetsExcelImport(selectedFile.value, false);
    previewResult.value = result;
    message.success(result.message);
    emit('imported');
    emit('update:show', false);
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    importing.value = false;
  }
}
</script>

<template>
  <NModal
    :show="props.show"
    preset="card"
    title="Excel 批量导入资产台账"
    class="w-[820px] max-w-[95vw]"
    @update:show="emit('update:show', $event)"
  >
    <div class="space-y-4">
      <div class="flex flex-wrap items-center justify-between gap-2 p-3 rounded-lg bg-[var(--bg-subtle)] border border-[var(--border-modern)]">
        <div class="text-xs text-[var(--text-medium)]">
          支持按 <strong>资产编号 (SW_No)</strong> 事务级增量新增或更新；SiteAdmin 账号自动受本厂区隔离保护。
        </div>
        <NButton size="small" secondary :loading="downloadingTemplate" @click="handleDownloadTemplate">
          <template #icon><Download :size="14" /></template>
          下载模板
        </NButton>
      </div>

      <!-- 文件选择区 -->
      <div
        class="border-2 border-dashed border-[var(--border-strong)] rounded-xl p-5 text-center cursor-pointer hover:border-[var(--accent-primary)] transition-colors"
        @click="triggerFileSelect"
      >
        <input
          ref="fileInputRef"
          type="file"
          accept=".xlsx"
          class="hidden"
          @change="handleFileChange"
        />
        <FileSpreadsheet :size="28" class="mx-auto text-[var(--accent-primary)] mb-2" />
        <div v-if="selectedFile" class="text-sm font-semibold">
          {{ selectedFile.name }}
          <span class="text-xs text-[var(--text-muted)] tabular-nums-mono ml-1.5">({{ selectedFileSizeText }})</span>
        </div>
        <div v-else class="text-sm font-medium text-[var(--text-medium)]">
          点击选择要导入的 Excel 文件（.xlsx，上限 15 MB）
        </div>
        <div class="text-xs text-[var(--text-muted)] mt-1">
          建议先点击「预检文件」核对解析结果与告警，再执行「确认导入」写入数据库。
        </div>
      </div>

      <!-- 预检结果摘要与表格预览 -->
      <div v-if="previewResult" class="space-y-3">
        <NAlert :type="previewResult.warnings.length > 0 ? 'warning' : 'success'" :title="previewResult.message">
          <div v-if="previewResult.warnings.length > 0" class="max-h-[110px] overflow-y-auto space-y-1 text-xs mt-1">
            <div v-for="(warnText, idx) in previewResult.warnings" :key="idx">• {{ warnText }}</div>
          </div>
        </NAlert>

        <div v-if="previewResult.previewRows && previewResult.previewRows.length > 0">
          <div class="text-xs text-[var(--text-muted)] mb-1.5">
            数据预览（展示前 {{ previewResult.previewRows.length }} 条，共解析 {{ previewResult.totalRows }} 条有效记录）：
          </div>
          <NDataTable
            :columns="previewColumns"
            :data="previewResult.previewRows"
            :row-key="(row: Asset) => row.swNo"
            size="small"
            :max-height="250"
            :scroll-x="960"
          />
        </div>
      </div>
    </div>

    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="emit('update:show', false)">关闭窗口</NButton>
        <NButton
          secondary
          :disabled="!selectedFile"
          :loading="checking"
          @click="handleDryRunCheck"
        >
          预检文件
        </NButton>
        <NButton
          type="primary"
          :disabled="!selectedFile"
          :loading="importing"
          @click="handleCommitImport"
        >
          <template #icon><Upload :size="14" /></template>
          确认导入
        </NButton>
      </div>
    </template>
  </NModal>
</template>
