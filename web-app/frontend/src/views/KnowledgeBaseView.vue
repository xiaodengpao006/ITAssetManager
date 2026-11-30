<script setup lang="ts">
import { onMounted, ref } from 'vue';
import {
  NButton,
  NForm,
  NFormItem,
  NInput,
  NModal,
  NSelect,
  NTag,
  useDialog,
  useMessage,
} from 'naive-ui';
import { BookOpen, Copy, Plus, RefreshCw, Search, Trash2 } from 'lucide-vue-next';
import {
  deleteKnowledgeArticle,
  fetchKnowledgeArticles,
  markKnowledgeArticleViewed,
  saveKnowledgeArticle,
} from '@/api/phase2Services';
import type { KnowledgeArticle, KnowledgeStep } from '@/types/phase2';
import { useAuthStore } from '@/stores/auth';
import { copyTextSafe } from '@/utils/clipboard';
import WorkbenchLayout from '@/components/WorkbenchLayout.vue';

const message = useMessage();
const dialog = useDialog();
const authStore = useAuthStore();

const loading = ref<boolean>(false);
const articleList = ref<KnowledgeArticle[]>([]);
const selectedArticle = ref<KnowledgeArticle | null>(null);
const searchKeyword = ref<string>('');
const filterCategory = ref<string | null>(null);

const showEditModal = ref<boolean>(false);
const editingArticle = ref<Partial<KnowledgeArticle>>({
  title: '',
  category: '网络排障',
  targetEnvironment: 'Windows 10/11',
  keywords: '',
  summary: '',
  steps: [{ StepNo: 1, Title: '', Content: '', Command: '' }],
});

const categoryOptions = ['网络排障', '打印外设', '系统维护', '域控AD', '安全规范', '通用排障'].map((v) => ({
  label: v,
  value: v,
}));

async function loadArticles(): Promise<void> {
  loading.value = true;
  try {
    const res = await fetchKnowledgeArticles({
      category: filterCategory.value || undefined,
      search: searchKeyword.value.trim() || undefined,
    });
    articleList.value = res.items;
    if (res.items.length > 0) {
      const keepCurrent = selectedArticle.value
        ? res.items.find((item) => item.articleId === selectedArticle.value?.articleId)
        : null;
      selectedArticle.value = keepCurrent || res.items[0];
    } else {
      selectedArticle.value = null;
    }
  } catch (error) {
    message.error((error as Error).message);
  } finally {
    loading.value = false;
  }
}

async function selectArticle(article: KnowledgeArticle): Promise<void> {
  selectedArticle.value = article;
  try {
    await markKnowledgeArticleViewed(article.articleId);
  } catch {
    // 忽略浏览计数异常
  }
}

function openCreateModal(): void {
  editingArticle.value = {
    articleId: 0,
    title: '',
    category: '网络排障',
    targetEnvironment: 'Windows 10/11',
    keywords: '',
    summary: '',
    steps: [{ StepNo: 1, Title: '排查步骤 1', Content: '', Command: '' }],
  };
  showEditModal.value = true;
}

function openEditCurrent(): void {
  if (!selectedArticle.value) return;
  editingArticle.value = {
    ...selectedArticle.value,
    steps: selectedArticle.value.steps.length
      ? selectedArticle.value.steps.map((step) => ({ ...step }))
      : [{ StepNo: 1, Title: '', Content: '', Command: '' }],
  };
  showEditModal.value = true;
}

function addStep(): void {
  const list = editingArticle.value.steps || [];
  list.push({ StepNo: list.length + 1, Title: `步骤 ${list.length + 1}`, Content: '', Command: '' });
  editingArticle.value.steps = list;
}

function removeStep(idx: number): void {
  const list = editingArticle.value.steps || [];
  list.splice(idx, 1);
  editingArticle.value.steps = list.map((s: KnowledgeStep, i: number) => ({ ...s, StepNo: i + 1 }));
}

async function handleSaveArticle(): Promise<void> {
  if (!editingArticle.value.title?.trim()) {
    message.warning('请填写手册标题');
    return;
  }
  try {
    await saveKnowledgeArticle(editingArticle.value);
    message.success('SOP 知识手册已保存');
    showEditModal.value = false;
    await loadArticles();
  } catch (error) {
    message.error((error as Error).message);
  }
}

function handleDeleteCurrent(): void {
  if (!selectedArticle.value) return;
  const target = selectedArticle.value;
  dialog.error({
    title: '删除知识手册',
    content: `确定删除手册【${target.title}】吗？`,
    positiveText: '删除手册',
    negativeText: '取消操作',
    onPositiveClick: async () => {
      try {
        await deleteKnowledgeArticle(target.articleId);
        message.success('手册已删除');
        selectedArticle.value = null;
        await loadArticles();
      } catch (error) {
        message.error((error as Error).message);
      }
    },
  });
}

async function copyCommand(commandText: string): Promise<void> {
  const copied = await copyTextSafe(commandText);
  if (copied) {
    message.success('排障命令已复制到剪贴板');
  } else {
    message.warning('自动复制受限，请手动选中命令复制');
  }
}

onMounted(loadArticles);
</script>

<template>
  <WorkbenchLayout :show-main-card-border="false">
    <template #filter>
      <NInput
        v-model:value="searchKeyword"
        size="small"
        clearable
        placeholder="搜索排障手册标题/关键字/摘要..."
        class="w-[260px]"
        @keyup.enter="loadArticles"
        @clear="loadArticles"
      >
        <template #prefix><Search :size="14" class="text-[var(--text-muted)]" /></template>
      </NInput>
      <NSelect
        v-model:value="filterCategory"
        size="small"
        clearable
        placeholder="手册分类"
        :options="categoryOptions"
        class="w-[130px]"
        @update:value="loadArticles"
      />
    </template>

    <template #actions>
      <NButton v-if="authStore.canEditAssets" size="small" type="primary" @click="openCreateModal">
        <template #icon><Plus :size="14" /></template>
        新建手册
      </NButton>
      <NButton size="small" secondary :loading="loading" @click="loadArticles">
        <template #icon><RefreshCw :size="14" /></template>
        刷新数据
      </NButton>
    </template>

    <div class="grid grid-cols-1 lg:grid-cols-12 gap-3 h-full min-h-0">
      <!-- 左侧手册列表 -->
      <div class="lg:col-span-4 surface-card overflow-y-auto p-2 space-y-1.5">
        <div
          v-for="item in articleList"
          :key="item.articleId"
          class="p-3 rounded-lg cursor-pointer border transition-colors"
          :class="
            selectedArticle?.articleId === item.articleId
              ? 'border-[var(--accent-primary)] bg-[var(--bg-primary-dim)]'
              : 'border-transparent hover:bg-[var(--bg-subtle)]'
          "
          @click="selectArticle(item)"
        >
          <div class="flex items-center justify-between gap-2">
            <span class="text-sm font-semibold truncate">{{ item.title }}</span>
            <NTag size="tiny" :bordered="false">{{ item.category }}</NTag>
          </div>
          <div class="text-xs text-[var(--text-muted)] mt-1 line-clamp-2">{{ item.summary || '暂无摘要' }}</div>
          <div class="text-[11px] text-[var(--text-muted)] mt-1.5 flex justify-between tabular-nums-mono">
            <span>{{ item.articleCode }}</span>
            <span>阅读 {{ item.viewCount }}</span>
          </div>
        </div>
        <div v-if="articleList.length === 0" class="py-12 text-center text-xs text-[var(--text-muted)]">
          暂无匹配的 SOP 手册
        </div>
      </div>

      <!-- 右侧手册正文阅读区 -->
      <div class="lg:col-span-8 surface-card overflow-y-auto p-5">
        <div v-if="selectedArticle" class="space-y-4">
          <div class="flex items-start justify-between gap-3 border-b border-[var(--border-modern)] pb-3">
            <div>
              <div class="flex items-center gap-2">
                <BookOpen :size="18" class="text-[var(--accent-primary)]" />
                <h2 class="text-lg font-bold m-0">{{ selectedArticle.title }}</h2>
              </div>
              <div class="flex flex-wrap items-center gap-2 mt-2 text-xs text-[var(--text-muted)]">
                <NTag size="small" type="info" :bordered="false">{{ selectedArticle.category }}</NTag>
                <span v-if="selectedArticle.targetEnvironment">适用：{{ selectedArticle.targetEnvironment }}</span>
                <span>作者：{{ selectedArticle.author || 'IT' }}</span>
                <span class="tabular-nums-mono">编号：{{ selectedArticle.articleCode }}</span>
              </div>
            </div>
            <div v-if="authStore.canEditAssets" class="flex gap-1.5 shrink-0">
              <NButton size="small" secondary @click="openEditCurrent">编辑手册</NButton>
              <NButton size="small" type="error" quaternary @click="handleDeleteCurrent">
                <template #icon><Trash2 :size="14" /></template>
              </NButton>
            </div>
          </div>

          <p v-if="selectedArticle.summary" class="text-sm text-[var(--text-medium)] bg-[var(--bg-subtle)] p-3 rounded-lg m-0">
            {{ selectedArticle.summary }}
          </p>

          <div class="space-y-3">
            <div
              v-for="(step, idx) in selectedArticle.steps"
              :key="idx"
              class="p-3.5 rounded-lg border border-[var(--border-modern)] bg-[var(--bg-subtle)] space-y-2"
            >
              <div class="font-semibold text-sm">
                <span class="inline-flex items-center justify-center w-5 h-5 rounded-full bg-[var(--accent-primary)] text-white text-xs mr-2 tabular-nums-mono">
                  {{ step.StepNo || idx + 1 }}
                </span>
                {{ step.Title }}
              </div>
              <div class="text-xs text-[var(--text-medium)] whitespace-pre-wrap leading-relaxed">{{ step.Content }}</div>
              <div
                v-if="step.Command"
                class="flex items-center justify-between gap-2 p-2.5 rounded bg-slate-900 text-slate-100 text-xs tabular-nums-mono"
              >
                <code class="overflow-x-auto">{{ step.Command }}</code>
                <NButton size="tiny" quaternary class="text-slate-200 shrink-0" @click="copyCommand(step.Command)">
                  <template #icon><Copy :size="12" /></template>
                  复制
                </NButton>
              </div>
            </div>
          </div>
        </div>
        <div v-else class="h-full flex items-center justify-center text-sm text-[var(--text-muted)]">
          请从左侧选择一篇排障 SOP 手册查看详情
        </div>
      </div>
    </div>
  </WorkbenchLayout>

  <NModal
    v-model:show="showEditModal"
    preset="card"
    :title="editingArticle.articleId ? '编辑 SOP 手册' : '新建 SOP 排障手册'"
    class="w-[680px] max-w-[94vw]"
  >
    <NForm label-placement="top" size="small">
      <div class="grid grid-cols-2 gap-3">
        <NFormItem label="手册标题" required><NInput v-model:value="editingArticle.title" /></NFormItem>
        <NFormItem label="分类"><NSelect v-model:value="editingArticle.category" :options="categoryOptions" /></NFormItem>
        <NFormItem label="适用环境"><NInput v-model:value="editingArticle.targetEnvironment" /></NFormItem>
        <NFormItem label="关键字"><NInput v-model:value="editingArticle.keywords" placeholder="逗号分隔" /></NFormItem>
      </div>
      <NFormItem label="排障摘要"><NInput v-model:value="editingArticle.summary" type="textarea" :rows="2" /></NFormItem>

      <div class="space-y-2.5 max-h-[260px] overflow-y-auto pr-1">
        <div
          v-for="(step, idx) in editingArticle.steps || []"
          :key="idx"
          class="p-3 rounded-lg border border-[var(--border-modern)] space-y-2"
        >
          <div class="flex justify-between items-center">
            <span class="text-xs font-semibold">步骤 {{ idx + 1 }}</span>
            <NButton size="tiny" quaternary type="error" @click="removeStep(idx)">移除</NButton>
          </div>
          <NInput v-model:value="step.Title" size="small" placeholder="步骤标题" />
          <NInput v-model:value="step.Content" size="small" type="textarea" :rows="2" placeholder="操作说明" />
          <NInput v-model:value="step.Command" size="small" placeholder="可选排障命令（如 ipconfig /flushdns）" />
        </div>
      </div>
      <NButton size="small" dashed block class="mt-2" @click="addStep">+ 添加排查步骤</NButton>
    </NForm>
    <template #footer>
      <div class="flex justify-end gap-2">
        <NButton @click="showEditModal = false">取消操作</NButton>
        <NButton type="primary" @click="handleSaveArticle">保存手册</NButton>
      </div>
    </template>
  </NModal>
</template>
