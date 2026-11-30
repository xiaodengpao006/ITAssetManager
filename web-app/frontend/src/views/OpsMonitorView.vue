<script setup lang="ts">
import { h, onMounted, ref } from 'vue';
import {
  NButton,
  NCheckbox,
  NDataTable,
  NForm,
  NFormItem,
  NInput,
  NModal,
  NTag,
  useDialog,
  useMessage,
  type DataTableColumns,
} from 'naive-ui';
import { Activity, ExternalLink, Plus, RefreshCw } from 'lucide-vue-next';
import {
  checkAllOpsMonitorItems,
  deleteOpsMonitorItem,
  fetchOpsMonitorItems,
  saveOpsMonitorItem,
} from '@/api/phase2Services';
import type { OpsNavItem } from '@/types/phase2';
import { useAuthStore } from '@/stores/auth';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const dialog = useDialog();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const probing = ref<boolean>(false);
const monitorItems = ref<OpsNavItem[]>([]);
const kpiData = ref({ total: 0, online: 0, offline: 0 });

const showModal = ref<boolean>(false);
const editingItem = ref<Partial<OpsNavItem>>({
  category: '业务系统',
  title: '',
  url: '',
  ipAddress: '',
  username: '',
  description: '',
  isPinned: false,
});

/** 仅放行 http/https 协议外链，防止非安全协议跳转并附带 noopener 隔离 */
function openSafeExternalUrl(rawUrl: string): void {
  const trimmed = rawUrl.trim();
  if (!/^https?:\/\//i.test(trimmed)) {
    message.warning('仅支持打开 http:// 或 https:// 开头的服务地址');
    return;
  }
  window.open(trimmed, '_blank', 'noopener,noreferrer');
}

const columns: DataTableColumns<OpsNavItem> = [
  {
    title: '状态',
    key: 'netStatus',
    width: 84,
    render: (row) => {
      const type = row.netStatus === '在线' ? 'success' : row.netStatus === '离线' ? 'error' : 'default';
      return h(NTag, { size: 'small', bordered: false, type }, { default: () => row.netStatus || '未知' });
    },
  },
  { title: '分类', key: 'category', width: 100 },
  { title: '服务名称', key: 'title', width: 180, ellipsis: { tooltip: true } },
  {
    title: '访问地址 / IP',
    key: 'url',
    width: 220,
    ellipsis: { tooltip: true },
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.url || row.ipAddress || '-'),
  },
  {
    title: '响应延迟',
    key: 'pingLatency',
    width: 90,
    render: (row) => h('span', { class: 'tabular-nums-mono text-xs' }, row.pingLatency !== null ? `${row.pingLatency} ms` : '-'),
  },
  {
    title: 'SLA 可用率',
    key: 'availabilityPercent',
    width: 100,
    render: (row) => h('span', { class: 'tabular-nums-mono font-semibold text-emerald-500' }, `${row.availabilityPercent.toFixed(1)}%`),
  },
  { title: '用途说明', key: 'description', ellipsis: { tooltip: true } },
  {
    title: '操作',
    key: 'actions',
    width: 245,
    fixed: 'right',
    render: (row) =>
      h('div', { class: 'flex items-center gap-1.5' }, [
        row.url
          ? h(
              NButton,
              {
                size: 'tiny',
                type: 'primary',
                secondary: true,
                onClick: () => openSafeExternalUrl(row.url),
              },
              { icon: () => h(ExternalLink, { size: 12 }), default: () => '打开后台' },
            )
          : null,
        authStore.canEditAssets
          ? h(NButton, { size: 'tiny', secondary: true, onClick: () => openEdit(row) }, { default: () => '编辑服务' })
          : null,
        authStore.canEditAssets
          ? h(NButton, { size: 'tiny', type: 'error', quaternary: true, onClick: () => handleDelete(row) }, { default: () => '删除服务' })
          : null,
      ]),
  },
];

async function loadItems(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchOpsMonitorItems();
    monitorItems.value = res.items;
    kpiData.value = res.kpi;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

async function handleCheckAll(): Promise<void> {
  probing.value = true;
  try {
    const res = await checkAllOpsMonitorItems();
    message.success(res.message);
    await loadItems();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    probing.value = false;
  }
}

function openCreate(): void {
  editingItem.value = { category: '业务系统', title: '', url: '', ipAddress: '', username: '', description: '', isPinned: false };
  showModal.value = true;
}

function openEdit(item: OpsNavItem): void {
  editingItem.value = { ...item };
  showModal.value = true;
}

async function handleSave(): Promise<void> {
  if (!editingItem.value.title?.trim()) {
    message.warning('请填写服务名称');
    return;
  }
  try {
    await saveOpsMonitorItem(editingItem.value);
    message.success('监控项已保存');
    showModal.value = false;
    await loadItems();
  } catch (error) {
    message.error((error as Error).message);
  }
}

function handleDelete(item: OpsNavItem): void {
  dialog.warning({
    title: '移除监控项',
    content: `确定移除【${item.title}】吗？`,
    positiveText: '确认删除',
    negativeText: '取消操作',
    onPositiveClick: async () => {
      try {
        await deleteOpsMonitorItem(item.navId);
        message.success('监控项已移除');
        await loadItems();
      } catch (error) {
        message.error((error as Error).message);
      }
    },
  });
}

onMounted(loadItems);
</script>

<template>
  <WorkbenchLayout>
    <template #kpi>
      <div class="grid grid-cols-3 gap-2.5">
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">纳管服务总数</div>
          <div class="text-xl font-bold mt-1 tabular-nums-mono">{{ kpiData.total }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">服务在线正常</div>
          <div class="text-xl font-bold mt-1 text-emerald-500 tabular-nums-mono">{{ kpiData.online }}</div>
        </div>
        <div class="kpi-capsule">
          <div class="text-[11px] text-[var(--text-muted)]">告警离线服务</div>
          <div class="text-xl font-bold mt-1 text-rose-500 tabular-nums-mono">{{ kpiData.offline }}</div>
        </div>
      </div>
    </template>

    <template #filter>
      <span class="text-xs text-[var(--text-muted)]">由 Go 服务端并发执行 HTTP / TCP / ICMP 实时拨测与 SLA 统计</span>
    </template>

    <template #actions>
      <NButton v-if="authStore.canEditAssets" size="small" type="primary" :loading="probing" @click="handleCheckAll">
        <template #icon><Activity :size="14" /></template>
        全网拨测
      </NButton>
      <NButton v-if="authStore.canEditAssets" size="small" secondary @click="openCreate">
        <template #icon><Plus :size="14" /></template>
        新增服务
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadItems">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NDataTable
      :columns="columns"
      :data="monitorItems"
      :loading="loading"
      :row-key="(row: OpsNavItem) => row.navId"
      :bordered="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
      :scroll-x="1140"
    />
  </WorkbenchLayout>

  <NModal v-model:show="showModal" preset="card" :title="editingItem.navId ? '编辑监控项' : '新增监控与导航'" class="w-[480px] max-w-[92vw]">
    <NForm label-placement="top" size="small">
      <div class="grid grid-cols-2 gap-3">
        <NFormItem label="分类"><NInput v-model:value="editingItem.category" placeholder="网络设备 / 业务系统" /></NFormItem>
        <NFormItem label="服务名称" required><NInput v-model:value="editingItem.title" placeholder="例如：核心交换机后台" /></NFormItem>
      </div>
      <NFormItem label="访问 URL"><NInput v-model:value="editingItem.url" placeholder="http://10.190.48.1" /></NFormItem>
      <div class="grid grid-cols-2 gap-3">
        <NFormItem label="探测 IP（可选）"><NInput v-model:value="editingItem.ipAddress" placeholder="10.190.48.1" /></NFormItem>
        <NFormItem label="常用管理账号（仅备注）"><NInput v-model:value="editingItem.username" placeholder="admin" /></NFormItem>
      </div>
      <NFormItem label="用途描述"><NInput v-model:value="editingItem.description" /></NFormItem>
      <NCheckbox v-model:checked="editingItem.isPinned">置顶显示</NCheckbox>
    </NForm>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showModal = false">取消操作</NButton>
        <NButton type="primary" @click="handleSave">确认保存</NButton>
      </div>
    </template>
  </NModal>
</template>
