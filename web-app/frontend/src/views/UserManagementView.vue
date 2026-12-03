<script setup lang="ts">
import { h, onMounted, ref } from 'vue';
import {
  NButton,
  NDataTable,
  NForm,
  NFormItem,
  NInput,
  NModal,
  NSelect,
  NTag,
  useDialog,
  useMessage,
  type DataTableColumns,
} from 'naive-ui';
import { Plus, RefreshCw } from 'lucide-vue-next';
import {
  createUserAccount,
  deleteUserAccount,
  fetchUserList,
  resetUserPassword,
  updateUserAccount,
} from '@/api/services';
import type { UserItem } from '@/types/api';
import { copyTextSafe } from '@/utils/clipboard';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const dialog = useDialog();

const loading = ref<boolean>(false);
const userList = ref<UserItem[]>([]);
const showModal = ref<boolean>(false);
const editingUsername = ref<string | null>(null);
const submitting = ref<boolean>(false);

const formUsername = ref<string>('');
const formPassword = ref<string>('');
const formRealName = ref<string>('');
const formRole = ref<string>('Helpdesk');
const formAssignedSite = ref<string>('全部');

const roleOptions = [
  { label: 'SuperAdmin（超级管理员）', value: 'SuperAdmin' },
  { label: 'Admin（系统管理员）', value: 'Admin' },
  { label: 'SiteAdmin（厂区管理员）', value: 'SiteAdmin' },
  { label: 'Helpdesk（服务台运维）', value: 'Helpdesk' },
  { label: 'Auditor（只读审计员）', value: 'Auditor' },
  { label: 'User（普通只读）', value: 'User' },
];

const columns: DataTableColumns<UserItem> = [
  { title: 'ID', key: 'userId', width: 70 },
  {
    title: '账号',
    key: 'username',
    width: 140,
    render: (row) => h('span', { class: 'tabular-nums-mono font-semibold' }, row.username),
  },
  { title: '真实姓名', key: 'realName', width: 130 },
  {
    title: '角色权限',
    key: 'role',
    width: 130,
    render: (row) =>
      h(
        NTag,
        { size: 'small', bordered: false, type: row.role.includes('Admin') ? 'info' : 'default' },
        { default: () => row.role },
      ),
  },
  { title: '管辖厂区', key: 'assignedSite', width: 120 },
  {
    title: '操作',
    key: 'actions',
    width: 240,
    render: (row) =>
      h('div', { class: 'flex items-center gap-1.5' }, [
        h(NButton, { size: 'tiny', secondary: true, onClick: () => openEdit(row) }, { default: () => '编辑权限' }),
        h(NButton, { size: 'tiny', secondary: true, onClick: () => handleResetPwd(row.username) }, { default: () => '重置密码' }),
        h(
          NButton,
          { size: 'tiny', type: 'error', quaternary: true, onClick: () => handleDelete(row.username) },
          { default: () => '删除账号' },
        ),
      ]),
  },
];

async function loadUsers(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchUserList();
    userList.value = res.items;
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

function openCreate(): void {
  editingUsername.value = null;
  formUsername.value = '';
  formPassword.value = '';
  formRealName.value = '';
  formRole.value = 'Helpdesk';
  formAssignedSite.value = '全部';
  showModal.value = true;
}

function openEdit(user: UserItem): void {
  editingUsername.value = user.username;
  formUsername.value = user.username;
  formRealName.value = user.realName;
  formRole.value = user.role;
  formAssignedSite.value = user.assignedSite || '全部';
  showModal.value = true;
}

async function handleSave(): Promise<void> {
  submitting.value = true;
  try {
    if (editingUsername.value) {
      await updateUserAccount(editingUsername.value, {
        realName: formRealName.value.trim(),
        role: formRole.value,
        assignedSite: formAssignedSite.value.trim() || '全部',
      });
      message.success('用户权限已更新');
    } else {
      await createUserAccount({
        username: formUsername.value.trim(),
        password: formPassword.value,
        realName: formRealName.value.trim(),
        role: formRole.value,
        assignedSite: formAssignedSite.value.trim() || '全部',
      });
      message.success('新用户已创建');
    }
    showModal.value = false;
    await loadUsers();
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    submitting.value = false;
  }
}

function handleResetPwd(username: string): void {
  dialog.warning({
    title: '重置用户密码',
    content: `确定为账号 ${username} 生成新的随机临时密码吗？`,
    positiveText: '确认重置',
    negativeText: '取消操作',
    onPositiveClick: async () => {
      try {
        const res = await resetUserPassword(username);
        dialog.success({
          title: '临时密码已生成',
          content: `账号 ${username} 的新临时密码：${res.temporaryPassword}（请妥善告知用户并尽快修改）`,
          positiveText: '复制密码',
          onPositiveClick: async () => {
            const copied = await copyTextSafe(res.temporaryPassword);
            if (copied) {
              message.success('临时密码已复制');
            } else {
              message.warning(`请手动记录临时密码：${res.temporaryPassword}`);
            }
          },
        });
      } catch (error) {
        message.error((error as Error).message);
      }
    },
  });
}

function handleDelete(username: string): void {
  dialog.error({
    title: '删除账号确认',
    content: `确定永久删除账号 ${username} 吗？`,
    positiveText: '删除账号',
    negativeText: '取消操作',
    onPositiveClick: async () => {
      try {
        await deleteUserAccount(username);
        message.success('账号已删除');
        await loadUsers();
      } catch (error) {
        message.error((error as Error).message);
      }
    },
  });
}

onMounted(loadUsers);
</script>

<template>
  <WorkbenchLayout>
    <template #filter>
      <span class="text-xs text-[var(--text-muted)]">
        支持 RBAC 角色控制与 SiteAdmin 厂区级数据隔离，密码采用 PBKDF2-SHA256 加盐存储。
      </span>
    </template>

    <template #actions>
      <NButton size="small" type="primary" @click="openCreate">
        <template #icon><Plus :size="14" /></template>
        新增用户
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadUsers">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <NDataTable
      :columns="columns"
      :data="userList"
      :loading="loading"
      :row-key="(row: UserItem) => row.username"
      :bordered="false"
      size="small"
      flex-height
      class="flex-1 min-h-0"
    />

    <template #footer>
      <span class="tabular-nums-mono">系统当前共 {{ userList.length }} 个管理账号</span>
    </template>
  </WorkbenchLayout>

  <NModal
    v-model:show="showModal"
    preset="card"
    :title="editingUsername ? `编辑用户 · ${editingUsername}` : '新增用户'"
    class="w-[440px] max-w-[92vw]"
  >
    <NForm label-placement="top" size="small">
      <NFormItem label="登录账号" required>
        <NInput v-model:value="formUsername" :disabled="Boolean(editingUsername)" placeholder="英文/数字账号" />
      </NFormItem>
      <NFormItem v-if="!editingUsername" label="初始密码" required>
        <NInput v-model:value="formPassword" type="password" show-password-on="click" placeholder="不少于 6 位" />
      </NFormItem>
      <NFormItem label="真实姓名" required>
        <NInput v-model:value="formRealName" placeholder="用于审计日志落款" />
      </NFormItem>
      <NFormItem label="角色权限" required>
        <NSelect v-model:value="formRole" :options="roleOptions" />
      </NFormItem>
      <NFormItem label="管辖厂区（SiteAdmin 生效）">
        <NInput v-model:value="formAssignedSite" placeholder="填 全部 或具体厂区名如 BGX" />
      </NFormItem>
    </NForm>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showModal = false">取消操作</NButton>
        <NButton type="primary" :loading="submitting" @click="handleSave">确认保存</NButton>
      </div>
    </template>
  </NModal>
</template>
