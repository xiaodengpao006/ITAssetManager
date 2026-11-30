<script setup lang="ts">
import { computed } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { NButton, NTag } from 'naive-ui';
import { ALL_NAV_ITEMS } from '@/config/navigation';
import NavIcon from '@/components/NavIcon.vue';

const route = useRoute();
const router = useRouter();

const currentNavItem = computed(() =>
  ALL_NAV_ITEMS.find((item) => item.route === route.path),
);
</script>

<template>
  <div class="h-full flex items-center justify-center">
    <div class="surface-card max-w-[520px] w-full p-8 text-center space-y-4">
      <div class="w-12 h-12 rounded-2xl mx-auto flex items-center justify-center bg-[var(--bg-primary-dim)] text-[var(--accent-primary)]">
        <NavIcon :name="currentNavItem?.icon || 'Monitor'" :size="24" />
      </div>

      <div class="space-y-1">
        <div class="flex items-center justify-center gap-2">
          <h2 class="text-lg font-bold m-0">{{ currentNavItem?.label || '模块' }}</h2>
          <NTag size="small" type="info" :bordered="false">
            Phase {{ currentNavItem?.phase || 2 }} 规划中
          </NTag>
        </div>
        <p class="text-sm text-[var(--text-muted)] m-0">
          {{ currentNavItem?.tooltip || '该工作台将在后续阶段迁移至 Go + Vue 3 Web 端' }}
        </p>
      </div>

      <p class="text-xs text-[var(--text-muted)] leading-relaxed">
        当前 Phase 1 + Phase 2 已交付 15 大核心工作台（大盘、终端、网络、回收站、探针、用户、盘点含手机扫码、退库、耗材、工单、知识、监控、透视、趋势、状态），与现有 SQL Server 及 ITAssetAgent.exe 实时互通。
      </p>

      <div class="flex justify-center gap-2 pt-2">
        <NButton type="primary" size="small" @click="router.push('/ledger')">返回终端</NButton>
        <NButton secondary size="small" @click="router.push('/dashboard')">查看大盘</NButton>
      </div>
    </div>
  </div>
</template>
