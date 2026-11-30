<script setup lang="ts">
import { computed, ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { useEventListener } from '@vueuse/core';
import { NButton, NDropdown, NTooltip, NTag, useMessage } from 'naive-ui';
import {
  ChevronLeft,
  ChevronRight,
  Command,
  KeyRound,
  LogOut,
  Moon,
  Sparkles,
  Sun,
} from 'lucide-vue-next';
import { ALL_NAV_ITEMS, NAV_GROUPS } from '@/config/navigation';
import { useAuthStore } from '@/stores/auth';
import { useThemeStore, type AppThemeMode } from '@/stores/theme';
import NavIcon from '@/components/NavIcon.vue';
import CommandPalette from '@/components/CommandPalette.vue';
import ChangePasswordModal from '@/components/ChangePasswordModal.vue';

const route = useRoute();
const router = useRouter();
const message = useMessage();
const authStore = useAuthStore();
const themeStore = useThemeStore();

const showCommandPalette = ref<boolean>(false);
const showPasswordModal = ref<boolean>(false);

/** 当前激活页面标题（与侧栏名称严格保持二字一致） */
const currentModuleTitle = computed<string>(() => {
  if (route.name === 'moduleRoadmap') {
    const matched = ALL_NAV_ITEMS.find((item) => item.route === route.path);
    return matched ? matched.label : '工作台';
  }
  return (route.meta.title as string) || '终端';
});

const visibleNavGroups = computed(() =>
  NAV_GROUPS.map((group) => ({
    ...group,
    items: group.items.filter((item) => !item.adminOnly || authStore.isAdmin),
  })).filter((group) => group.items.length > 0),
);

const themeLabel = computed<string>(() => {
  const labels: Record<AppThemeMode, string> = {
    light: '晴空极简',
    apple: '苹果玻璃',
    dark: '赛博深空',
  };
  return labels[themeStore.themeMode];
});

const userMenuOptions = [
  { label: '修改密码', key: 'password' },
  { label: '退出登录', key: 'logout' },
];

function handleUserMenuSelect(menuKey: string): void {
  if (menuKey === 'password') {
    showPasswordModal.value = true;
    return;
  }
  if (menuKey === 'logout') {
    authStore.logout();
    message.success('已安全退出登录');
    router.replace('/login');
  }
}

// 注册全局快捷键：Ctrl+K 命令面板，Ctrl+B 折叠侧栏
useEventListener(window, 'keydown', (event: KeyboardEvent) => {
  if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
    event.preventDefault();
    showCommandPalette.value = !showCommandPalette.value;
  } else if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'b') {
    event.preventDefault();
    themeStore.toggleSidebar();
  }
});
</script>

<template>
  <div class="h-screen w-screen flex overflow-hidden bg-[var(--bg-window)] text-[var(--text-high)]">
    <!-- 左侧 7 大分组极简导航栏 -->
    <aside
      class="shrink-0 h-full flex flex-col border-r border-[var(--border-modern)] bg-[var(--bg-sidebar)] transition-all duration-200 select-none"
      :class="themeStore.isSidebarCollapsed ? 'w-[66px]' : 'w-[188px]'"
    >
      <!-- 品牌标识头 -->
      <div class="h-14 px-3.5 flex items-center justify-between border-b border-[var(--border-modern)]">
        <div class="flex items-center gap-2.5 min-w-0">
          <div
            class="w-8 h-8 rounded-lg flex items-center justify-center text-white font-bold text-sm shrink-0"
            style="background: linear-gradient(135deg, #2563eb, #0ea5e9)"
          >
            A
          </div>
          <div v-if="!themeStore.isSidebarCollapsed" class="min-w-0">
            <div class="text-sm font-bold tracking-tight truncate">AssetOS</div>
            <div class="text-[10px] text-[var(--text-muted)] tabular-nums-mono">Web v3.0</div>
          </div>
        </div>
        <button
          type="button"
          class="w-6 h-6 rounded-md flex items-center justify-center text-[var(--text-muted)] hover:bg-[var(--bg-subtle)]"
          title="折叠或展开导航栏 (Ctrl+B)"
          @click="themeStore.toggleSidebar"
        >
          <ChevronRight v-if="themeStore.isSidebarCollapsed" :size="15" />
          <ChevronLeft v-else :size="15" />
        </button>
      </div>

      <!-- 导航分组列表 -->
      <nav class="flex-1 overflow-y-auto py-2.5 px-2 space-y-3">
        <div v-for="group in visibleNavGroups" :key="group.key">
          <div
            v-if="!themeStore.isSidebarCollapsed"
            class="px-2.5 mb-1 text-[11px] font-semibold tracking-wider text-[var(--text-muted)]"
          >
            {{ group.label }}
          </div>
          <div class="space-y-0.5">
            <NTooltip
              v-for="item in group.items"
              :key="item.key"
              placement="right"
              :delay="350"
            >
              <template #trigger>
                <button
                  type="button"
                  class="w-full flex items-center gap-2.5 px-2.5 py-2 rounded-lg text-[13px] font-medium transition-colors"
                  :class="[
                    route.path === item.route
                      ? 'bg-[var(--bg-primary-dim)] text-[var(--accent-primary)] font-semibold'
                      : 'text-[var(--text-medium)] hover:bg-[var(--bg-subtle)] hover:text-[var(--text-high)]',
                    themeStore.isSidebarCollapsed ? 'justify-center px-0' : 'justify-between',
                  ]"
                  @click="router.push(item.route)"
                >
                  <div class="flex items-center gap-2.5">
                    <NavIcon :name="item.icon" :size="16" />
                    <span v-if="!themeStore.isSidebarCollapsed">{{ item.label }}</span>
                  </div>
                  <span
                    v-if="!themeStore.isSidebarCollapsed && item.phase > 2"
                    class="text-[10px] px-1.5 py-0.5 rounded bg-[var(--bg-subtle)] text-[var(--text-muted)]"
                  >
                    P{{ item.phase }}
                  </span>
                </button>
              </template>
              {{ item.tooltip }}
            </NTooltip>
          </div>
        </div>
      </nav>
    </aside>

    <!-- 右侧工作区 -->
    <div class="flex-1 min-w-0 flex flex-col h-full">
      <!-- 顶部主标头 -->
      <header class="h-14 px-5 shrink-0 flex items-center justify-between border-b border-[var(--border-modern)] bg-[var(--bg-sidebar)]">
        <div class="flex items-center gap-3">
          <h1 class="text-base font-bold tracking-tight m-0">{{ currentModuleTitle }}</h1>
          <NTag
            v-if="authStore.currentUser?.assignedSite && authStore.currentUser.assignedSite !== '全部'"
            size="small"
            type="info"
            :bordered="false"
          >
            厂区范围: {{ authStore.currentUser.assignedSite }}
          </NTag>
        </div>

        <div class="flex items-center gap-2.5">
          <!-- Spotlight 命令面板触发胶囊 -->
          <button
            type="button"
            class="flex items-center gap-2 h-8 px-3 rounded-lg border border-[var(--border-modern)] bg-[var(--bg-subtle)] text-xs text-[var(--text-muted)] hover:border-[var(--accent-primary)] transition-colors"
            title="打开全局命令面板快速跳转模块"
            @click="showCommandPalette = true"
          >
            <Command :size="13" />
            <span>快速跳转...</span>
            <kbd class="px-1.5 py-0.5 rounded bg-[var(--bg-card)] border border-[var(--border-modern)] text-[10px] tabular-nums-mono">
              Ctrl+K
            </kbd>
          </button>

          <!-- 三主题一键切换胶囊 -->
          <NButton
            size="small"
            secondary
            title="在晴空极简、苹果玻璃、赛博深空之间切换主题"
            @click="themeStore.cycleTheme"
          >
            <template #icon>
              <Moon v-if="themeStore.themeMode === 'dark'" :size="14" />
              <Sparkles v-else-if="themeStore.themeMode === 'apple'" :size="14" />
              <Sun v-else :size="14" />
            </template>
            {{ themeLabel }}
          </NButton>

          <!-- 当前用户菜单 -->
          <NDropdown :options="userMenuOptions" @select="handleUserMenuSelect">
            <NButton size="small" quaternary>
              <div class="flex items-center gap-2">
                <div class="w-6 h-6 rounded-full bg-[var(--bg-primary-dim)] text-[var(--accent-primary)] text-xs font-bold flex items-center justify-center">
                  {{ (authStore.currentUser?.realName || authStore.currentUser?.username || 'U').slice(0, 1) }}
                </div>
                <span class="text-xs font-medium">
                  {{ authStore.currentUser?.realName || authStore.currentUser?.username }}
                </span>
                <NTag size="tiny" :bordered="false">{{ authStore.currentUser?.role }}</NTag>
              </div>
            </NButton>
          </NDropdown>
        </div>
      </header>

      <!-- 主工作台视图插槽 -->
      <main class="flex-1 min-h-0 p-4 overflow-hidden">
        <RouterView />
      </main>
    </div>

    <CommandPalette v-model:show="showCommandPalette" />
    <ChangePasswordModal v-model:show="showPasswordModal" />
  </div>
</template>
