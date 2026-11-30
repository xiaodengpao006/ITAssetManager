<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue';
import { useRouter } from 'vue-router';
import { NModal, NInput, NTag } from 'naive-ui';
import { Search } from 'lucide-vue-next';
import { ALL_NAV_ITEMS, type NavItemConfig } from '@/config/navigation';
import { useAuthStore } from '@/stores/auth';
import NavIcon from './NavIcon.vue';

interface CommandPaletteProps {
  show: boolean;
}

const props = defineProps<CommandPaletteProps>();
const emit = defineEmits<{
  (event: 'update:show', value: boolean): void;
}>();

const router = useRouter();
const authStore = useAuthStore();
const searchKeyword = ref<string>('');
const activeIndex = ref<number>(0);

const filteredCommands = computed<NavItemConfig[]>(() => {
  const keyword = searchKeyword.value.trim().toLowerCase();
  return ALL_NAV_ITEMS.filter((item) => {
    if (item.adminOnly && !authStore.isAdmin) {
      return false;
    }
    if (!keyword) {
      return true;
    }
    return (
      item.label.toLowerCase().includes(keyword) ||
      item.commandTitle.toLowerCase().includes(keyword) ||
      item.tooltip.toLowerCase().includes(keyword) ||
      item.group.toLowerCase().includes(keyword) ||
      item.synonyms.some((syn) => syn.toLowerCase().includes(keyword))
    );
  });
});

watch(
  () => props.show,
  async (visible) => {
    if (visible) {
      searchKeyword.value = '';
      activeIndex.value = 0;
      await nextTick();
    }
  },
);

watch(searchKeyword, () => {
  activeIndex.value = 0;
});

function closePalette(): void {
  emit('update:show', false);
}

function selectCommand(item: NavItemConfig): void {
  closePalette();
  router.push(item.route);
}

function handleKeyDown(event: KeyboardEvent): void {
  const totalCount = filteredCommands.value.length;
  if (totalCount === 0) return;

  if (event.key === 'ArrowDown') {
    event.preventDefault();
    activeIndex.value = (activeIndex.value + 1) % totalCount;
  } else if (event.key === 'ArrowUp') {
    event.preventDefault();
    activeIndex.value = (activeIndex.value - 1 + totalCount) % totalCount;
  } else if (event.key === 'Enter') {
    event.preventDefault();
    const target = filteredCommands.value[activeIndex.value];
    if (target) {
      selectCommand(target);
    }
  }
}
</script>

<template>
  <NModal
    :show="props.show"
    :mask-closable="true"
    @update:show="emit('update:show', $event)"
  >
    <div
      class="surface-card w-[580px] max-w-[92vw] overflow-hidden"
      @keydown="handleKeyDown"
    >
      <div class="flex items-center gap-2.5 px-4 py-3 border-b border-[var(--border-modern)]">
        <Search :size="16" class="text-[var(--text-muted)] shrink-0" />
        <NInput
          v-model:value="searchKeyword"
          placeholder="输入工作台名称或英文关键词（如：终端 / network / agent / 回收站）..."
          :bordered="false"
          autofocus
          clearable
        />
        <span class="text-[11px] px-1.5 py-0.5 rounded bg-[var(--bg-subtle)] text-[var(--text-muted)] tabular-nums-mono">
          ESC
        </span>
      </div>

      <div class="max-h-[380px] overflow-y-auto p-2">
        <div
          v-for="(item, index) in filteredCommands"
          :key="item.key"
          class="flex items-center justify-between gap-3 px-3 py-2.5 rounded-lg cursor-pointer transition-colors"
          :class="
            index === activeIndex
              ? 'bg-[var(--bg-primary-dim)] text-[var(--accent-primary)]'
              : 'hover:bg-[var(--bg-subtle)] text-[var(--text-high)]'
          "
          @mouseenter="activeIndex = index"
          @click="selectCommand(item)"
        >
          <div class="flex items-center gap-3 min-w-0">
            <NavIcon :name="item.icon" :size="16" />
            <div class="min-w-0">
              <div class="text-sm font-medium truncate">{{ item.commandTitle }}</div>
              <div class="text-xs text-[var(--text-muted)] truncate">{{ item.tooltip }}</div>
            </div>
          </div>
          <div class="flex items-center gap-1.5 shrink-0">
            <NTag size="tiny" :bordered="false">{{ item.group }}</NTag>
            <NTag
              size="tiny"
              :bordered="false"
              :type="item.phase <= 2 ? 'success' : 'default'"
            >
              {{ item.phase <= 2 ? '已就绪' : `Phase ${item.phase}` }}
            </NTag>
          </div>
        </div>

        <div v-if="filteredCommands.length === 0" class="py-10 text-center text-sm text-[var(--text-muted)]">
          未找到匹配的工作台入口
        </div>
      </div>
    </div>
  </NModal>
</template>
