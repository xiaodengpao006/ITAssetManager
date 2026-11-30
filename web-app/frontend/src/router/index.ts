import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router';
import { useAuthStore } from '@/stores/auth';

const routes: RouteRecordRaw[] = [
  {
    path: '/login',
    name: 'login',
    component: () => import('@/views/LoginView.vue'),
    meta: { title: '登录', public: true },
  },
  {
    path: '/',
    component: () => import('@/layouts/AppShell.vue'),
    redirect: '/ledger',
    children: [
      {
        path: 'dashboard',
        name: 'dashboard',
        component: () => import('@/views/DashboardView.vue'),
        meta: { title: '大盘', navKey: 'dashboard' },
      },
      {
        path: 'ledger',
        name: 'ledger',
        component: () => import('@/views/LedgerView.vue'),
        meta: { title: '终端', navKey: 'ledger' },
      },
      {
        path: 'network',
        name: 'network',
        component: () => import('@/views/NetworkDevicesView.vue'),
        meta: { title: '网络', navKey: 'network' },
      },
      {
        path: 'recycle-bin',
        name: 'recycleBin',
        component: () => import('@/views/RecycleBinView.vue'),
        meta: { title: '回收站', navKey: 'recycleBin' },
      },
      {
        path: 'agent',
        name: 'agent',
        component: () => import('@/views/AgentConsoleView.vue'),
        meta: { title: '探针', navKey: 'agent' },
      },
      {
        path: 'inventory',
        name: 'inventory',
        component: () => import('@/views/InventoryView.vue'),
        meta: { title: '盘点', navKey: 'inventory' },
      },
      {
        path: 'offboarding',
        name: 'offboarding',
        component: () => import('@/views/OffboardingView.vue'),
        meta: { title: '退库', navKey: 'offboarding' },
      },
      {
        path: 'consumables',
        name: 'consumables',
        component: () => import('@/views/ConsumablesView.vue'),
        meta: { title: '耗材', navKey: 'consumables' },
      },
      {
        path: 'work-orders',
        name: 'workOrders',
        component: () => import('@/views/WorkOrdersView.vue'),
        meta: { title: '工单', navKey: 'workOrders' },
      },
      {
        path: 'knowledge',
        name: 'knowledge',
        component: () => import('@/views/KnowledgeBaseView.vue'),
        meta: { title: '知识', navKey: 'knowledge' },
      },
      {
        path: 'monitor',
        name: 'monitor',
        component: () => import('@/views/OpsMonitorView.vue'),
        meta: { title: '监控', navKey: 'monitor' },
      },
      {
        path: 'pivot',
        name: 'pivot',
        component: () => import('@/views/PivotReportView.vue'),
        meta: { title: '透视', navKey: 'pivot' },
      },
      {
        path: 'trends',
        name: 'trends',
        component: () => import('@/views/TrendsView.vue'),
        meta: { title: '趋势', navKey: 'trends' },
      },
      {
        path: 'status-governance',
        name: 'statusGovernance',
        component: () => import('@/views/StatusGovernanceView.vue'),
        meta: { title: '状态', navKey: 'status' },
      },
      {
        path: 'users',
        name: 'users',
        component: () => import('@/views/UserManagementView.vue'),
        meta: { title: '用户', navKey: 'users', adminOnly: true },
      },
      {
        path: 'module/:moduleKey',
        name: 'moduleRoadmap',
        component: () => import('@/views/ModulePlaceholderView.vue'),
        meta: { title: '工作台' },
      },
    ],
  },
  {
    path: '/inventory/mobile',
    name: 'mobileInventory',
    component: () => import('@/views/MobileInventoryView.vue'),
    meta: { title: '移动盘点' },
  },
  {
    path: '/:pathMatch(.*)*',
    redirect: '/ledger',
  },
];

export const router = createRouter({
  history: createWebHistory(),
  routes,
});

router.beforeEach(async (to) => {
  const authStore = useAuthStore();

  if (!authStore.initialized) {
    await authStore.hydrateSession();
  }

  if (to.meta.public) {
    if (authStore.isAuthenticated) {
      return '/ledger';
    }
    return true;
  }

  if (!authStore.isAuthenticated) {
    return { path: '/login', query: { redirect: to.fullPath } };
  }

  if (to.meta.adminOnly && !authStore.isAdmin) {
    return '/ledger';
  }

  return true;
});
