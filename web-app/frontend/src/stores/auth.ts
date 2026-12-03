import { computed, ref } from 'vue';
import { defineStore } from 'pinia';
import { AUTH_TOKEN_STORAGE_KEY } from '@/api/client';
import { fetchCurrentUser, loginWithPassword } from '@/api/services';
import type { AuthUser } from '@/types/api';

/**
 * 认证状态 Store：管理 JWT 令牌、当前登录用户信息与权限标志。
 */
export const useAuthStore = defineStore('auth', () => {
  const token = ref<string>(localStorage.getItem(AUTH_TOKEN_STORAGE_KEY) || '');
  const currentUser = ref<AuthUser | null>(null);
  const initialized = ref<boolean>(false);

  const isAuthenticated = computed<boolean>(() => Boolean(token.value));
  const isAdmin = computed<boolean>(() => Boolean(currentUser.value?.isAdmin));
  const canEditAssets = computed<boolean>(() => Boolean(currentUser.value?.canEditAssets));

  async function login(username: string, password: string): Promise<void> {
    const loginResult = await loginWithPassword(username, password);
    token.value = loginResult.token;
    currentUser.value = loginResult.user;
    initialized.value = true;
    localStorage.setItem(AUTH_TOKEN_STORAGE_KEY, loginResult.token);
  }

  async function hydrateSession(): Promise<boolean> {
    if (!token.value) {
      initialized.value = true;
      return false;
    }
    try {
      currentUser.value = await fetchCurrentUser();
      initialized.value = true;
      return true;
    } catch {
      logout();
      return false;
    }
  }

  function logout(): void {
    token.value = '';
    currentUser.value = null;
    initialized.value = true;
    localStorage.removeItem(AUTH_TOKEN_STORAGE_KEY);
  }

  return {
    token,
    currentUser,
    initialized,
    isAuthenticated,
    isAdmin,
    canEditAssets,
    login,
    hydrateSession,
    logout,
  };
});
