<script setup lang="ts">
/**
 * WorkbenchLayout：2026 统一工作台母版（对应桌面端 WorkbenchShell）。
 * 提供标准 4 段式视觉韵律：
 * 1. kpi 插槽：顶部 74px 级 KPI 度量胶囊行
 * 2. filter + actions + toolbarExtra 插槽：统一指令控制台卡片
 * 3. default 插槽：主内容区（表格/图表 12px 圆角浮岛卡片）+ floatingDock 多选悬浮坞
 * 4. footer 插槽：底部状态与分页条
 */
interface WorkbenchLayoutProps {
  showMainCardBorder?: boolean;
}

const props = withDefaults(defineProps<WorkbenchLayoutProps>(), {
  showMainCardBorder: true,
});
</script>

<template>
  <div class="flex flex-col gap-3 h-full min-h-0">
    <!-- 1. KPI 脉冲胶囊区 -->
    <div v-if="$slots.kpi" class="shrink-0">
      <slot name="kpi" />
    </div>

    <!-- 2. 统一指令控制台 -->
    <div v-if="$slots.filter || $slots.actions || $slots.toolbarExtra" class="console-bar shrink-0">
      <div class="flex flex-wrap items-center justify-between gap-2.5">
        <div class="flex flex-wrap items-center gap-2 min-w-0">
          <slot name="filter" />
        </div>
        <div class="flex flex-wrap items-center gap-2 shrink-0">
          <slot name="actions" />
        </div>
      </div>
      <div v-if="$slots.toolbarExtra" class="mt-2.5 pt-2.5 border-t border-[var(--border-modern)]">
        <slot name="toolbarExtra" />
      </div>
    </div>

    <!-- 3. 主内容卡片区 + 底部多选悬浮操作坞 -->
    <div class="relative flex-1 min-h-0 flex flex-col">
      <div
        :class="
          props.showMainCardBorder
            ? 'surface-card flex-1 min-h-0 overflow-hidden flex flex-col'
            : 'flex-1 min-h-0 overflow-auto'
        "
      >
        <slot />
      </div>

      <!-- 悬浮多选 Dock -->
      <div
        v-if="$slots.floatingDock"
        class="pointer-events-none absolute bottom-4 left-1/2 -translate-x-1/2 z-30"
      >
        <div class="pointer-events-auto">
          <slot name="floatingDock" />
        </div>
      </div>
    </div>

    <!-- 4. 底部状态与分页槽 -->
    <div v-if="$slots.footer" class="shrink-0 flex items-center justify-between text-xs text-[var(--text-muted)] px-1">
      <slot name="footer" />
    </div>
  </div>
</template>
