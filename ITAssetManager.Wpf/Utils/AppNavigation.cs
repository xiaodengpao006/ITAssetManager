using System;
using System.Windows;
using System.Windows.Controls;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// 全局业务穿透与上下文导航总线 (Cross-Workbench Context Navigation Bus)：
    /// 消除系统 12 大工作台与主台账之间的信息孤岛，支持任意工作台右键或双击一键穿透直达。
    /// 遵循企业级“二字寻路，四字动作”规范。
    /// </summary>
    public static class AppNavigation
    {
        /// <summary>下钻请求事件：(维度, 维度取值) 例如 ("部门", "研发部"), ("状态", "在用")</summary>
        public static event Action<string, string>? RequestDrillDown;

        /// <summary>跨工作台穿透导航事件：(工作台 Tag, 检索/过滤关键词)</summary>
        public static event Action<string, string?>? RequestNavigateWorkbench;

        /// <summary>
        /// 图表维度下钻至主台账
        /// </summary>
        public static void DrillDown(string dimension, string value)
        {
            RequestDrillDown?.Invoke(dimension, value);
        }

        /// <summary>
        /// 穿透至目标工作台并带入过滤上下文
        /// </summary>
        public static void NavigateTo(string tag, string? searchKeyword = null)
        {
            RequestNavigateWorkbench?.Invoke(tag, searchKeyword);
        }

        /// <summary>穿透定位至终端主台账</summary>
        public static void LocateAssetInLedger(string swNo) => NavigateTo("ledger", swNo);

        /// <summary>穿透定位至工单工作台</summary>
        public static void NavigateToWorkOrders(string? swNo = null) => NavigateTo("workOrders", swNo);

        /// <summary>穿透定位至移动存储取证审计工作台</summary>
        public static void NavigateToUsbAudit(string? swNo = null) => NavigateTo("usbAudit", swNo);

        /// <summary>穿透定位至全局软件授权合规工作台</summary>
        public static void NavigateToSoftware(string? swNo = null) => NavigateTo("globalSoftware", swNo);

        /// <summary>
        /// 构建企业标准跨工作台穿透上下文菜单（严格遵循“四字动作”黄金律）
        /// </summary>
        public static ContextMenu CreateAssetContextMenu(string swNo, string? hostName = null, string? owner = null, Window? ownerWindow = null)
        {
            var menu = new ContextMenu();

            // 1. 穿透定位
            var miLedger = new MenuItem { Header = "定位台账", ToolTip = "在主台账中快速高亮定位此资产" };
            miLedger.Click += (_, _) => LocateAssetInLedger(swNo);
            menu.Items.Add(miLedger);

            var miWorkOrder = new MenuItem { Header = "查看工单", ToolTip = "跳转至服务台工单大盘查看该设备历史报修与排障记录" };
            miWorkOrder.Click += (_, _) => NavigateToWorkOrders(swNo);
            menu.Items.Add(miWorkOrder);

            var miForensics = new MenuItem { Header = "审计取证", ToolTip = "跳转至移动存储取证工作台审计该设备插拔记录与合规风险" };
            miForensics.Click += (_, _) => NavigateToUsbAudit(swNo);
            menu.Items.Add(miForensics);

            var miSoftware = new MenuItem { Header = "软件清单", ToolTip = "跳转至软件授权工作台查看该设备已装软件与许可证席位" };
            miSoftware.Click += (_, _) => NavigateToSoftware(swNo);
            menu.Items.Add(miSoftware);

            menu.Items.Add(new Separator());

            // 2. 剪贴板快速复制
            var miCopySw = new MenuItem { Header = "复制编号", ToolTip = $"复制资产编号: {swNo}" };
            miCopySw.Click += (_, _) => ClipboardSafeSet(swNo);
            menu.Items.Add(miCopySw);

            if (!string.IsNullOrWhiteSpace(hostName))
            {
                var miCopyHost = new MenuItem { Header = "复制主机", ToolTip = $"复制主机名: {hostName}" };
                miCopyHost.Click += (_, _) => ClipboardSafeSet(hostName);
                menu.Items.Add(miCopyHost);
            }

            if (!string.IsNullOrWhiteSpace(owner))
            {
                var miCopyOwner = new MenuItem { Header = "复制人员", ToolTip = $"复制使用人: {owner}" };
                miCopyOwner.Click += (_, _) => ClipboardSafeSet(owner);
                menu.Items.Add(miCopyOwner);
            }

            return menu;
        }

        private static void ClipboardSafeSet(string text)
        {
            try
            {
                Clipboard.SetText(text);
            }
            catch { }
        }
    }
}
