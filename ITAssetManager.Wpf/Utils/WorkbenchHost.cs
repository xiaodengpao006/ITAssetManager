using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// 现代化工作台视图调度与缓存管理器（SPA 视图路由器）：
    /// 将各独立业务工作台（软件全景合规、图表大盘、网络设备外设、服务监控、运维门户等）
    /// 平滑挂载到 MainWindow 主工作区容器中，消除子窗口弹窗遮挡与层叠混乱，
    /// 并提供内存驻留缓存机制，实现 0 毫秒极速切换与视图状态保持。
    /// </summary>
    public static class WorkbenchHost
    {
        private static readonly Dictionary<string, FrameworkElement> _cache = new();
        private static readonly Dictionary<string, Window> _windowCache = new();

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
                "serviceMonitor" => new OpsNavigationWindow("pulse"),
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
                "statusFsm" => new AssetStatusGovernanceWorkbenchWindow(),
                _ => throw new ArgumentException($"Unknown workbench tag: {tag}")
            };

            var content = win.Content as FrameworkElement ?? new Grid();
            win.Content = null;

            // 复制 Window.Resources 到 content.Resources，避免数据模板与样式丢失
            if (win.Resources != null && win.Resources.Count > 0)
            {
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

            // 首次加载到主工作区视觉树时，触发 Window 的 Loaded 逻辑
            bool loadedInvoked = false;
            content.Loaded += (s, e) =>
            {
                if (!loadedInvoked)
                {
                    loadedInvoked = true;
                    try
                    {
                        win.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                    }
                    catch { }
                }
            };

            _cache[tag] = content;
            _windowCache[tag] = win;
            return content;
        }

        /// <summary>获取已创建的工作台原始窗口实例（用于直接访问窗口公共方法）</summary>
        public static T? GetWorkbenchWindow<T>(string tag) where T : Window
        {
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
            return _windowCache.TryGetValue(tag, out win);
        }

        /// <summary>清空工作台缓存（通常在重新登录或注销时调用）</summary>
        public static void ClearCache()
        {
            _cache.Clear();
            _windowCache.Clear();
        }
    }
}
