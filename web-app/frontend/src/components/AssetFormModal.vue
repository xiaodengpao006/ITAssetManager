<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import {
  NButton,
  NForm,
  NFormItem,
  NGrid,
  NGi,
  NInput,
  NInputNumber,
  NModal,
  NSelect,
  useMessage,
} from 'naive-ui';
import { createAssetRecord, updateAssetRecord } from '@/api/services';
import type { Asset, MetaOptions } from '@/types/api';

interface AssetFormModalProps {
  show: boolean;
  editingAsset: Asset | null;
  metaOptions: MetaOptions | null;
  defaultNetworkMode?: boolean;
}

const props = defineProps<AssetFormModalProps>();
const emit = defineEmits<{
  (event: 'update:show', value: boolean): void;
  (event: 'saved'): void;
}>();

const message = useMessage();
const submitting = ref<boolean>(false);

const createEmptyForm = (): Partial<Asset> => ({
  swNo: '',
  site: '',
  department: '',
  deviceType: props.defaultNetworkMode ? '交换机' : '笔记本电脑',
  status: '在用',
  ownerName: '',
  assetName: '',
  hostName: '',
  hostSN: '',
  brand: '',
  model: '',
  processor: '',
  ram: '',
  hardDisk: '',
  os: '',
  ipAddress: '',
  macAddress: '',
  floor: '',
  cabinet: '',
  vlan: '',
  buyDate: '',
  buyPrice: null,
  warranty: '',
  networkMode: '办公网在线',
  remark: '',
});

const formState = ref<Partial<Asset>>(createEmptyForm());

const isEditMode = computed<boolean>(() => Boolean(props.editingAsset));

const deviceTypeOptions = computed(() =>
  (props.metaOptions?.deviceTypes || ['台式电脑', '笔记本电脑', '服务器', '交换机', '打印机']).map((v) => ({
    label: v,
    value: v,
  })),
);

const statusOptions = computed(() =>
  (props.metaOptions?.statuses || ['在用', '闲置', '备用', '维修中', '借出', '报废']).map((v) => ({
    label: v,
    value: v,
  })),
);

const networkModeOptions = [
  { label: '办公网在线', value: '办公网在线' },
  { label: '生产网隔离', value: '生产网隔离' },
  { label: '移动备用', value: '移动备用' },
];

watch(
  () => [props.show, props.editingAsset],
  ([visible]) => {
    if (!visible) return;
    if (props.editingAsset) {
      formState.value = { ...props.editingAsset };
    } else {
      formState.value = createEmptyForm();
    }
  },
);

async function handleSave(): Promise<void> {
  if (!formState.value.swNo?.trim()) {
    message.warning('请填写资产编号 (SW_No)');
    return;
  }
  submitting.value = true;
  try {
    if (isEditMode.value && props.editingAsset) {
      await updateAssetRecord(props.editingAsset.swNo, formState.value);
      message.success('资产信息已保存');
    } else {
      await createAssetRecord(formState.value);
      message.success('新资产已入库');
    }
    emit('update:show', false);
    emit('saved');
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
    :title="isEditMode ? `编辑设备 · ${props.editingAsset?.swNo}` : '新增设备'"
    class="w-[740px] max-w-[94vw]"
    @update:show="emit('update:show', $event)"
  >
    <NForm label-placement="top" size="small">
      <NGrid :cols="3" :x-gap="12">
        <NGi>
          <NFormItem label="资产编号 (SW_No)" required>
            <NInput v-model:value="formState.swNo" :disabled="isEditMode" placeholder="如 SW-00102" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="设备类型">
            <NSelect v-model:value="formState.deviceType" :options="deviceTypeOptions" filterable tag />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="资产状态">
            <NSelect v-model:value="formState.status" :options="statusOptions" />
          </NFormItem>
        </NGi>

        <NGi>
          <NFormItem label="厂区">
            <NInput v-model:value="formState.site" placeholder="如 BGX / TRP" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="使用部门">
            <NInput v-model:value="formState.department" placeholder="如 信息部" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="责任人">
            <NInput v-model:value="formState.ownerName" placeholder="领用人姓名" />
          </NFormItem>
        </NGi>

        <NGi>
          <NFormItem label="品牌">
            <NInput v-model:value="formState.brand" placeholder="如 ThinkPad / Dell / Cisco" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="型号">
            <NInput v-model:value="formState.model" placeholder="设备具体型号" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="序列号 (SN)">
            <NInput v-model:value="formState.hostSN" placeholder="BIOS / 机身 SN" />
          </NFormItem>
        </NGi>

        <NGi>
          <NFormItem label="主机名 / 设备名">
            <NInput v-model:value="formState.hostName" placeholder="主机名" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="IP 地址">
            <NInput v-model:value="formState.ipAddress" placeholder="如 10.190.48.20" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="MAC 地址">
            <NInput v-model:value="formState.macAddress" placeholder="AA:BB:CC:DD:EE:FF" />
          </NFormItem>
        </NGi>

        <NGi>
          <NFormItem label="处理器">
            <NInput v-model:value="formState.processor" placeholder="CPU 规格" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="内存">
            <NInput v-model:value="formState.ram" placeholder="如 16 GB" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="硬盘">
            <NInput v-model:value="formState.hardDisk" placeholder="如 512 GB NVMe" />
          </NFormItem>
        </NGi>

        <NGi>
          <NFormItem label="操作系统">
            <NInput v-model:value="formState.os" placeholder="如 Windows 11 Pro" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="楼层 / 位置">
            <NInput v-model:value="formState.floor" placeholder="如 3F 机房" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="网络模式">
            <NSelect v-model:value="formState.networkMode" :options="networkModeOptions" />
          </NFormItem>
        </NGi>

        <NGi>
          <NFormItem label="购买日期">
            <NInput v-model:value="formState.buyDate" placeholder="YYYY-MM-DD" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="采购原值 (元)">
            <NInputNumber v-model:value="formState.buyPrice" :min="0" class="w-full" />
          </NFormItem>
        </NGi>
        <NGi>
          <NFormItem label="资产名称 (网络设备)">
            <NInput v-model:value="formState.assetName" placeholder="如 核心交换机-A1" />
          </NFormItem>
        </NGi>

        <NGi :span="3">
          <NFormItem label="备注">
            <NInput v-model:value="formState.remark" type="textarea" :rows="2" placeholder="可选补充说明" />
          </NFormItem>
        </NGi>
      </NGrid>
    </NForm>

    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="emit('update:show', false)">取消操作</NButton>
        <NButton type="primary" :loading="submitting" @click="handleSave">确认保存</NButton>
      </div>
    </template>
  </NModal>
</template>
