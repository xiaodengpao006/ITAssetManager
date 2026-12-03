<script setup lang="ts">
import { computed, type Component } from 'vue';
import {
  Activity,
  AlertTriangle,
  AppWindow,
  ArrowUpCircle,
  BookOpen,
  GitBranch,
  LayoutDashboard,
  Monitor,
  Network,
  Package,
  QrCode,
  Radar,
  Radio,
  Recycle,
  ShieldAlert,
  Sliders,
  Table2,
  Trash2,
  TrendingUp,
  UserMinus,
  Users,
  Wrench,
} from 'lucide-vue-next';

interface NavIconProps {
  name: string;
  size?: number;
}

const props = withDefaults(defineProps<NavIconProps>(), {
  size: 16,
});

const ICON_MAP: Record<string, Component> = {
  Activity,
  AlertTriangle,
  AppWindow,
  ArrowUpCircle,
  BookOpen,
  GitBranch,
  LayoutDashboard,
  Monitor,
  Network,
  Package,
  QrCode,
  Radar,
  Radio,
  Recycle,
  ShieldAlert,
  Sliders,
  Table2,
  Trash2,
  TrendingUp,
  UserMinus,
  Users,
  Wrench,
};

const resolvedIcon = computed<Component>(() => ICON_MAP[props.name] || Monitor);
</script>

<template>
  <component :is="resolvedIcon" :size="props.size" :stroke-width="1.85" />
</template>
