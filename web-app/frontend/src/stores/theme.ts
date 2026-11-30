import { computed, ref, watch } from 'vue';
import { defineStore } from 'pinia';
import { darkTheme, type GlobalThemeOverrides } from 'naive-ui';

export type AppThemeMode = 'light' | 'apple' | 'dark';

const THEME_STORAGE_KEY = 'assetos_theme_mode';
const SIDEBAR_STORAGE_KEY = 'assetos_sidebar_collapsed';

/**
 * 主题与布局状态 Store：
 * 同步 Naive UI 主题变量与 CSS Design Tokens，支持「晴空极简 / 苹果玻璃 / 赛博深空」三态切换。
 */
export const useThemeStore = defineStore('theme', () => {
  const savedTheme = (localStorage.getItem(THEME_STORAGE_KEY) as AppThemeMode | null) || 'light';
  const themeMode = ref<AppThemeMode>(savedTheme);
  const isSidebarCollapsed = ref<boolean>(localStorage.getItem(SIDEBAR_STORAGE_KEY) === 'true');

  const naiveTheme = computed(() => (themeMode.value === 'dark' ? darkTheme : null));

  const naiveThemeOverrides = computed<GlobalThemeOverrides>(() => {
    const primaryColor =
      themeMode.value === 'dark' ? '#38bdf8' : themeMode.value === 'apple' ? '#0071e3' : '#2563eb';
    const primaryHover =
      themeMode.value === 'dark' ? '#0ea5e9' : themeMode.value === 'apple' ? '#005bb5' : '#1d4ed8';

    return {
      common: {
        primaryColor,
        primaryColorHover: primaryHover,
        primaryColorPressed: primaryHover,
        primaryColorSuppl: primaryColor,
        borderRadius: '8px',
        fontFamily: '"Inter", "Microsoft YaHei UI", "PingFang SC", system-ui, sans-serif',
        fontFamilyMono: '"Cascadia Code", "Consolas", "Microsoft YaHei UI", monospace',
      },
      Card: {
        borderRadius: '12px',
      },
      DataTable: {
        borderRadius: '12px',
      },
    };
  });

  function setThemeMode(mode: AppThemeMode): void {
    themeMode.value = mode;
    localStorage.setItem(THEME_STORAGE_KEY, mode);
    document.documentElement.setAttribute('data-theme', mode);
  }

  function cycleTheme(): void {
    const order: AppThemeMode[] = ['light', 'apple', 'dark'];
    const nextIndex = (order.indexOf(themeMode.value) + 1) % order.length;
    setThemeMode(order[nextIndex]);
  }

  function toggleSidebar(): void {
    isSidebarCollapsed.value = !isSidebarCollapsed.value;
    localStorage.setItem(SIDEBAR_STORAGE_KEY, String(isSidebarCollapsed.value));
  }

  watch(
    themeMode,
    (mode) => {
      document.documentElement.setAttribute('data-theme', mode);
    },
    { immediate: true },
  );

  return {
    themeMode,
    isSidebarCollapsed,
    naiveTheme,
    naiveThemeOverrides,
    setThemeMode,
    cycleTheme,
    toggleSidebar,
  };
});
