<script setup lang="ts">
import { computed } from 'vue';
import { NButton, NModal } from 'naive-ui';
import { Printer } from 'lucide-vue-next';
import type { HandoverDocument } from '@/types/api';

interface HandoverSheetModalProps {
  show: boolean;
  documentData: HandoverDocument | null;
}

const props = defineProps<HandoverSheetModalProps>();
const emit = defineEmits<{
  (event: 'update:show', value: boolean): void;
}>();

const documentCode = computed<string>(() => {
  const now = new Date();
  const stamp = `${now.getFullYear()}${String(now.getMonth() + 1).padStart(2, '0')}${String(now.getDate()).padStart(2, '0')}-${String(now.getHours()).padStart(2, '0')}${String(now.getMinutes()).padStart(2, '0')}`;
  return `${props.documentData?.docType === 'offboarding' ? 'OFF' : 'TRN'}-${stamp}`;
});

function handlePrintHandover(): void {
  window.print();
}
</script>

<template>
  <NModal
    :show="props.show"
    preset="card"
    :title="props.documentData?.docTitle || 'IT 固定资产交接单'"
    class="w-[840px] max-w-[95vw]"
    @update:show="emit('update:show', $event)"
  >
    <div class="print-scroll-wrap max-h-[68vh] overflow-y-auto pr-1">
      <div
        v-if="props.documentData"
        class="print-area bg-white text-slate-900 border border-slate-300 rounded-lg p-6 space-y-5"
      >
        <!-- 单据抬头 -->
        <div class="flex items-start justify-between border-b-2 border-slate-800 pb-3">
          <div>
            <h2 class="text-xl font-bold m-0 tracking-wide">{{ props.documentData.docTitle }}</h2>
            <div class="text-xs text-slate-500 mt-1">AssetOS · IT 固定资产全生命周期管理凭证</div>
          </div>
          <div class="text-right text-xs tabular-nums-mono space-y-0.5">
            <div>单据编号：<strong>{{ documentCode }}</strong></div>
            <div>交接日期：{{ props.documentData.handoverDate }}</div>
          </div>
        </div>

        <!-- 交接主体信息 -->
        <div class="grid grid-cols-2 sm:grid-cols-4 gap-3 text-xs bg-slate-50 p-3 rounded border border-slate-200">
          <div>
            <span class="text-slate-500">原责任人：</span>
            <strong>{{ props.documentData.fromOwner || '库房/未分配' }}</strong>
          </div>
          <div>
            <span class="text-slate-500">原部门：</span>
            <span>{{ props.documentData.fromDept || '-' }}</span>
          </div>
          <div>
            <span class="text-slate-500">接收方：</span>
            <strong>{{ props.documentData.toOwner || 'IT 库房' }}</strong>
          </div>
          <div>
            <span class="text-slate-500">接收部门：</span>
            <span>{{ props.documentData.toDept || '-' }}</span>
          </div>
          <div>
            <span class="text-slate-500">存放厂区：</span>
            <span>{{ props.documentData.targetSite || '-' }}</span>
          </div>
          <div>
            <span class="text-slate-500">流转状态：</span>
            <span>{{ props.documentData.targetStatus || '-' }}</span>
          </div>
          <div>
            <span class="text-slate-500">IT 经办人：</span>
            <span>{{ props.documentData.operator || '-' }}</span>
          </div>
          <div>
            <span class="text-slate-500">设备总数：</span>
            <strong class="tabular-nums-mono">{{ props.documentData.assets.length }} 台</strong>
          </div>
        </div>

        <!-- 资产清单明细表 -->
        <table class="w-full border-collapse text-xs">
          <thead>
            <tr class="bg-slate-100">
              <th class="border border-slate-300 px-2 py-1.5 text-center w-10">序号</th>
              <th class="border border-slate-300 px-2 py-1.5 text-left">资产编号</th>
              <th class="border border-slate-300 px-2 py-1.5 text-left">设备类型</th>
              <th class="border border-slate-300 px-2 py-1.5 text-left">品牌 / 型号</th>
              <th class="border border-slate-300 px-2 py-1.5 text-left">序列号 (SN)</th>
              <th class="border border-slate-300 px-2 py-1.5 text-left">主机名 / IP</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="(item, index) in props.documentData.assets" :key="item.swNo">
              <td class="border border-slate-300 px-2 py-1.5 text-center tabular-nums-mono">{{ index + 1 }}</td>
              <td class="border border-slate-300 px-2 py-1.5 font-semibold tabular-nums-mono">{{ item.swNo }}</td>
              <td class="border border-slate-300 px-2 py-1.5">{{ item.deviceType || '-' }}</td>
              <td class="border border-slate-300 px-2 py-1.5">{{ `${item.brand || ''} ${item.model || ''}`.trim() || '-' }}</td>
              <td class="border border-slate-300 px-2 py-1.5 tabular-nums-mono">{{ item.hostSN || '-' }}</td>
              <td class="border border-slate-300 px-2 py-1.5 tabular-nums-mono">
                {{ item.hostName || item.ipAddress || '-' }}
              </td>
            </tr>
          </tbody>
        </table>

        <!-- 交接备注与声明 -->
        <div class="text-xs space-y-1.5">
          <div>
            <span class="text-slate-500">交接备注 / 配件检查：</span>
            <span>{{ props.documentData.remark || '主机、电源适配器及外观核验完好。' }}</span>
          </div>
          <div class="text-[11px] text-slate-500 leading-relaxed">
            声明：双方已现场核对上述固定资产编号、序列号及随附配件无误。接收人签字后即承担该资产的日常保管、合规使用及离职归还责任。
          </div>
        </div>

        <!-- 三方签字栏 -->
        <div class="grid grid-cols-3 gap-6 pt-6 text-xs">
          <div class="space-y-6">
            <div>交出人签字：____________________</div>
            <div>日期：______ 年 ____ 月 ____ 日</div>
          </div>
          <div class="space-y-6">
            <div>接收人签字：____________________</div>
            <div>日期：______ 年 ____ 月 ____ 日</div>
          </div>
          <div class="space-y-6">
            <div>IT 经办人：_____________________</div>
            <div>日期：______ 年 ____ 月 ____ 日</div>
          </div>
        </div>
      </div>
    </div>

    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="emit('update:show', false)">关闭窗口</NButton>
        <NButton type="primary" :disabled="!props.documentData" @click="handlePrintHandover">
          <template #icon><Printer :size="14" /></template>
          打印交接
        </NButton>
      </div>
    </template>
  </NModal>
</template>
