<script setup lang="ts">
import { ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { NButton, NForm, NFormItem, NInput, useMessage } from 'naive-ui';
import { Lock, ShieldCheck, User } from 'lucide-vue-next';
import { useAuthStore } from '@/stores/auth';

const route = useRoute();
const router = useRouter();
const message = useMessage();
const authStore = useAuthStore();

const username = ref<string>('');
const password = ref<string>('');
const submitting = ref<boolean>(false);

async function handleLogin(): Promise<void> {
  if (!username.value.trim() || !password.value) {
    message.warning('请输入账号与密码');
    return;
  }
  submitting.value = true;
  try {
    await authStore.login(username.value.trim(), password.value);
    message.success(`欢迎回来，${authStore.currentUser?.realName || authStore.currentUser?.username}`);
    const rawRedirect = typeof route.query.redirect === 'string' ? route.query.redirect.trim() : '';
    const safeRedirectPath =
      rawRedirect.startsWith('/') && !rawRedirect.startsWith('//') && !rawRedirect.includes('://')
        ? rawRedirect
        : '/ledger';
    await router.replace(safeRedirectPath);
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    submitting.value = false;
  }
}
</script>

<template>
  <div class="min-h-screen w-full flex items-center justify-center p-4 bg-[var(--bg-window)]">
    <div class="surface-card w-[420px] max-w-full p-8">
      <div class="flex items-center gap-3 mb-6">
        <div
          class="w-11 h-11 rounded-xl flex items-center justify-center text-white font-bold text-xl shadow-md"
          style="background: linear-gradient(135deg, #2563eb, #0ea5e9)"
        >
          A
        </div>
        <div>
          <h1 class="text-xl font-bold tracking-tight m-0">AssetOS Web</h1>
          <p class="text-xs text-[var(--text-muted)] m-0 mt-0.5">
            IT 资产全生命周期管理平台 · Windows 内网版
          </p>
        </div>
      </div>

      <NForm label-placement="top" @submit.prevent="handleLogin">
        <NFormItem label="登录账号">
          <NInput
            v-model:value="username"
            size="large"
            placeholder="请输入现有数据库账号"
            autofocus
            @keyup.enter="handleLogin"
          >
            <template #prefix>
              <User :size="15" class="text-[var(--text-muted)]" />
            </template>
          </NInput>
        </NFormItem>

        <NFormItem label="登录密码">
          <NInput
            v-model:value="password"
            size="large"
            type="password"
            show-password-on="click"
            placeholder="兼容原有 PBKDF2 密码"
            @keyup.enter="handleLogin"
          >
            <template #prefix>
              <Lock :size="15" class="text-[var(--text-muted)]" />
            </template>
          </NInput>
        </NFormItem>

        <NButton
          type="primary"
          size="large"
          block
          class="mt-2"
          :loading="submitting"
          @click="handleLogin"
        >
          登录系统
        </NButton>
      </NForm>

      <div class="mt-6 pt-4 border-t border-[var(--border-modern)] flex items-center gap-2 text-xs text-[var(--text-muted)]">
        <ShieldCheck :size="14" class="text-emerald-500 shrink-0" />
        <span>已启用 JWT 会话鉴权与 RBAC 厂区隔离，兼容现有 SQL Server 账号体系。</span>
      </div>
    </div>
  </div>
</template>
