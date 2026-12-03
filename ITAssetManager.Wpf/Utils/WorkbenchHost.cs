using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// SPA 嵌入式工作台统一生命周期契约：
    /// 解决 Window.Content 被剥离挂载至主工作区后 Closing/Closed 永不触发导致的定时器/CTS/配置泄漏。
    /// </summary>
    public interface IWorkbenchLifecycle
    {
        void OnActivated();
        void OnDeactivated();
        void DisposeWorkbench();
    }

    /// <summary>
    /// 现代化工作台视图调度与缓存管理器（SPA 视图路由器）：
    /// 将各独立业务工作台平滑挂载到 MainWindow 主工作区容器中，
    /// 统一管理资源合并、GridLayoutStore 视觉树根绑定、视图激活/失活与注销清理。
    /// </summary>
    public static class WorkbenchHost
    {
        private static readonly Dictionary<string, FrameworkElement> _cache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Window> _windowCache = new(StringComparer.OrdinalIgnoreCase);
        private static string? _activeTag;

        /// <summary>规范化同义工作台路由 Tag（收敛单实例，杜绝双实例后台定时器泄漏）</summary>
        public static string NormalizeTag(string tag)
        {
            if (string.Equals(tag, "statusFsm", StringComparison.OrdinalIgnoreCase))
                return "statusGovernance";
            return tag;
        }

        /// <summary>检查指定模块是否为嵌入式工作台视图</summary>
        public static bool IsWorkbench(string? tag)
        {
            return tag is "globalSoftware"
                or "dashboard"
                or "networkDevices"
                or "opsNavigation"
                or "serviceMonitor"
                or "inventory"
                or "knowledgeBase"
                or "recycleBin"
                or "userManagement"
                or "discovery"
                or "consumables"
                or "osMigration"
                or "assetReutilization"
                or "agentConsole"
                or "anomalies"
                or "pivot"
                or "trends"
                or "workOrders"
                or "offboarding"
                or "classification"
                or "usbAudit"
                or "statusGovernance"
                or "statusFsm";
        }

        /// <summary>检查某个 Window 当前是否正以 SPA 嵌入模式托管于 WorkbenchHost</summary>
        public static bool IsEmbeddedWindow(Window window)
        {
            foreach (var win in _windowCache.Values)
            {
                if (ReferenceEquals(win, window)) return true;
            }
            return false;
        }

        /// <summary>获取指定工作台托管后的实际根视图元素（供 IsEnabled/Cursor/VisualTree 操作）</summary>
        public static FrameworkElement? GetHostedRoot(Window window)
        {
            foreach (var kv in _windowCache)
            {
                if (ReferenceEquals(kv.Value, window) && _cache.TryGetValue(kv.Key, out var root))
                {
                    return root;
                }
            }
            return window.Content as FrameworkElement;
        }

        /// <summary>通知当前活跃工作台变化，自动触发旧视图 OnDeactivated 与新视图 OnActivated</summary>
        public static void NotifyActiveTagChanged(string? newTag)
        {
            string? canonicalNew = string.IsNullOrWhiteSpace(newTag) || string.Equals(newTag, "ledger", StringComparison.OrdinalIgnoreCase)
                ? null
                : (string.Equals(newTag, "serviceMonitor", StringComparison.OrdinalIgnoreCase) ? "opsNavigation" : NormalizeTag(newTag));

            if (string.Equals(_activeTag, canonicalNew, StringComparison.OrdinalIgnoreCase))
                return;

            if (!string.IsNullOrEmpty(_activeTag) &&
                _windowCache.TryGetValue(_activeTag, out var prevWin) &&
                prevWin is IWorkbenchLifecycle prevLifecycle)
            {
                try { prevLifecycle.OnDeactivated(); }
                catch (Exception ex) { AppLogger.Warn($"WorkbenchHost.OnDeactivated [{_activeTag}]", ex); }
            }

            _activeTag = canonicalNew;

            if (!string.IsNullOrEmpty(_activeTag) &&
                _windowCache.TryGetValue(_activeTag, out var nextWin) &&
                nextWin is IWorkbenchLifecycle nextLifecycle)
            {
                try { nextLifecycle.OnActivated(); }
                catch (Exception ex) { AppLogger.Warn($"WorkbenchHost.OnActivated [{_activeTag}]", ex); }
            }
        }

        /// <summary>获取或创建指定工作台视图（内存缓存）</summary>
        public static FrameworkElement GetOrCreateWorkbench(string tag)
        {
            if (string.Equals(tag, "serviceMonitor", StringComparison.OrdinalIgnoreCase))
            {
                // 路由单例收敛：复用 opsNavigation 视图实例并切至脉冲心跳监控大厅，避免重复后台定时器与双重网络探测
                var opsElement = GetOrCreateWorkbench("opsNavigation");
                if (_windowCache.TryGetValue("opsNavigation", out var cachedWin) && cachedWin is OpsNavigationWindow opsWin)
                {
                    opsWin.SwitchToView("pulse");
                }
                return opsElement;
            }

            tag = NormalizeTag(tag);

            if (_cache.TryGetValue(tag, out var cached))
            {
                return cached;
            }

            Window win = tag switch
            {
                "globalSoftware" => new GlobalSoftwareWindow(),
                "dashboard" => new DashboardWindow(),
                "networkDevices" => new NetworkDevicesWindow(),
                "opsNavigation" => new OpsNavigationWindow(),
                "inventory" => new InventoryWindow(),
                "knowledgeBase" => new KnowledgeBaseWindow(),
                "recycleBin" => new RecycleBinWindow(),
                "userManagement" => new UserManagementWindow(),
                "discovery" => new AssetDiscoveryWindow(),
                "consumables" => new ConsumablesWindow(),
                "osMigration" => new OsMigrationWindow(),
                "assetReutilization" => new AssetReutilizationWindow(),
                "agentConsole" => new AgentConsoleWindow(),
                "anomalies" => new AssetAnomalyReportWindow(),
                "pivot" => new AssetPivotReportWindow(),
                "trends" => new AssetTrendAnalysisWindow(),
                "workOrders" => new WorkOrderWorkbenchWindow(),
                "offboarding" => new EmployeeOffboardingWindow(),
                "classification" => new AssetClassificationWorkbenchWindow(),
                "usbAudit" => new UsbAuditWorkbenchWindow(),
                "statusGovernance" => new AssetStatusGovernanceWorkbenchWindow(),
                _ => throw new ArgumentException($"Unknown workbench tag: {tag}")
            };

            var content = win.Content as FrameworkElement ?? new Grid();
            win.Content = null;

            // 关联剥离后的真实根视图给 GridLayoutStore，修复 17 个 SPA 工作台的表格列宽自动恢复与保存
            GridLayoutStore.AttachDetachedRoot(win, content);

            // 完整迁移 Window.Resources（包含 MergedDictionaries 与直接键），避免样式/模板丢失
            if (win.Resources != null)
            {
                foreach (var merged in win.Resources.MergedDictionaries)
                {
                    content.Resources.MergedDictionaries.Add(merged);
                }
                foreach (var key in win.Resources.Keys)
                {
                    if (!content.Resources.Contains(key))
                    {
                        content.Resources[key] = win.Resources[key];
                    }
                }
            }

            // 继承 Window 的 DataContext（若有）
            if (content.DataContext == null && win.DataContext != null)
            {
                content.DataContext = win.DataContext;
            }

            // 首次加载到主工作区视觉树时，触发 Window 的 Loaded 逻辑与列布局恢复
            bool loadedInvoked = false;
            content.Loaded += (_, _) =>
            {
                if (!loadedInvoked)
                {
                    loadedInvoked = true;
                    try
                    {
                        GridLayoutStore.ApplyForDetachedRoot(win, content);
                        win.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Error($"WorkbenchHost.Loaded [{tag}]", ex);
                    }
                }
            };

            _cache[tag] = content;
            _windowCache[tag] = win;
            return content;
        }

        /// <summary>获取已创建的工作台原始窗口实例（用于直接访问窗口公共方法）</summary>
        public static T? GetWorkbenchWindow<T>(string tag) where T : Window
        {
            tag = NormalizeTag(tag);
            GetOrCreateWorkbench(tag);
            if (_windowCache.TryGetValue(tag, out var win) && win is T typed)
            {
                return typed;
            }
            return null;
        }

        /// <summary>尝试获取已缓存的窗口实例（不自动触发创建）</summary>
        public static bool TryGetCachedWindow(string tag, out Window? win)
        {
            tag = NormalizeTag(tag);
            return _windowCache.TryGetValue(tag, out win);
        }

        /// <summary>清空工作台缓存：先保存全部 SPA 表格列布局并释放定时器/CTS/订阅，避免内存与句柄泄漏</summary>
        public static void ClearCache()
        {
            foreach (var kv in _windowCache)
            {
                try
                {
                    if (_cache.TryGetValue(kv.Key, out var root))
                    {
                        GridLayoutStore.SaveForDetachedRoot(kv.Value, root);
                    }
                    if (kv.Value is IWorkbenchLifecycle lifecycle)
                    {
                        lifecycle.OnDeactivated();
                        lifecycle.DisposeWorkbench();
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Warn($"WorkbenchHost.ClearCache [{kv.Key}]", ex);
                }
            }
            _activeTag = null;
            _cache.Clear();
            _windowCache.Clear();
        }
    }
}
