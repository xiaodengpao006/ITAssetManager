<script setup lang="ts">
import { ref } from 'vue';
import { NButton, NForm, NFormItem, NInput, NModal, useMessage } from 'naive-ui';
import { changeOwnPassword } from '@/api/services';

interface ChangePasswordModalProps {
  show: boolean;
}

const props = defineProps<ChangePasswordModalProps>();
const emit = defineEmits<{
  (event: 'update:show', value: boolean): void;
}>();

const message = useMessage();
const oldPassword = ref<string>('');
const newPassword = ref<string>('');
const confirmPassword = ref<string>('');
const submitting = ref<boolean>(false);

async function handleSubmit(): Promise<void> {
  if (!oldPassword.value || !newPassword.value) {
    message.warning('请输入原密码和新密码');
    return;
  }
  if (newPassword.value.length < 6) {
    message.warning('新密码长度不能少于 6 位');
    return;
  }
  if (newPassword.value !== confirmPassword.value) {
    message.warning('两次输入的新密码不一致');
    return;
  }
  submitting.value = true;
  try {
    await changeOwnPassword(oldPassword.value, newPassword.value);
    message.success('密码已修改，下次登录请使用新密码');
    oldPassword.value = '';
    newPassword.value = '';
    confirmPassword.value = '';
    emit('update:show', false);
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
    title="修改个人登录密码"
    class="w-[420px] max-w-[92vw]"
    @update:show="emit('update:show', $event)"
  >
    <NForm label-placement="top">
      <NFormItem label="原密码">
        <NInput v-model:value="oldPassword" type="password" show-password-on="click" placeholder="请输入当前密码" />
      </NFormItem>
      <NFormItem label="新密码">
        <NInput v-model:value="newPassword" type="password" show-password-on="click" placeholder="不少于 6 位" />
      </NFormItem>
      <NFormItem label="确认新密码">
        <NInput v-model:value="confirmPassword" type="password" show-password-on="click" placeholder="再次输入新密码" />
      </NFormItem>
    </NForm>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="emit('update:show', false)">取消操作</NButton>
        <NButton type="primary" :loading="submitting" @click="handleSubmit">保存密码</NButton>
      </div>
    </template>
  </NModal>
</template>
