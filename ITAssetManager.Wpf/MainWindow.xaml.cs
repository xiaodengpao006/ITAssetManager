using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;
using ITAssetManager.Wpf.ViewModels;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// WPF 版主界面（MVVM 化）：KPI / 筛选 / 上下文命令栏 / 表格 / 详情抽屉全部由
    /// MainViewModel 的绑定与命令驱动。本文件只保留 UI 专属的交互：
    /// - Ctrl+K 聚焦搜索框
    /// - 侧边栏折叠 / 抽屉开合：宽度动画（GridLength 无法平滑动画，直接动画元素 Width）
    /// - 双击行 = 打开详情抽屉
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel = new();

        /// <summary>侧边栏个人化设置（收藏 + 折叠分组，按登录用户持久化）</summary>
        private readonly SidebarSettings _sidebarSettings = SidebarSettingsStore.Load();

        /// <summary>详情抽屉宽度（从用户配置读取，支持拖拽调整与持久化）</summary>
        private double _drawerWidth = 420;

        /// <summary>导航目录：tag → (显示名, 提示, 是否仅管理员, 图标资源键)，侧边栏收藏面板重建时使用</summary>
        private static readonly Dictionary<string, (string Text, string ToolTip, bool AdminOnly, string IconKey)> NavCatalog = new()
        {
            // 硬件
            ["ledger"] = ("终端", "电脑终端与服务器计算资产台账", false, "IconLedger"),
            ["networkDevices"] = ("网络", "交换机、路由器与周边网络设施", false, "IconNetwork"),
            ["recycleBin"] = ("回收站", "已删除资产安全恢复与清理", true, "IconTrash"),

            // 软件
            ["globalSoftware"] = ("授权", "全网软件资产分布与授权合规清单", false, "IconSoftware"),

            // 发现
            ["discovery"] = ("扫描", "局域网资产发现、主动扫描与对账归并", true, "IconScan"),
            ["agentConsole"] = ("探针", "Agent 客户端数据自动回传与清点", true, "IconUpload"),
            ["inventory"] = ("盘点", "现场资产实物核对与周期盘点", false, "IconInventory"),

            // 流转
            ["offboarding"] = ("退库", "员工离职名下资产归集、交接清册与退库中心", false, "IconUsers"),
            ["consumables"] = ("耗材", "转接头、线缆、键鼠外设与硬件配件库存中心", false, "IconBox"),
            ["statusGovernance"] = ("状态", "资产状态自动化跃迁、智能建议审核池与FSM策略中心", false, "IconSettings"),

            // 运维
            ["dashboard"] = ("大盘", "多维度资产统计分析与度量看板", false, "IconChart"),
            ["workOrders"] = ("工单", "故障维修工单登记、排障对策与闭环大厅", false, "IconWorkOrder"),
            ["opsNavigation"] = ("监控", "IT 运维门户与服务可用性心跳监控", false, "IconPortal"),
            ["serviceMonitor"] = ("监控", "核心服务可用性与脉冲心跳监控", false, "IconPulse"),
            ["knowledgeBase"] = ("知识", "常见故障排查手册与技术文档", false, "IconBook"),

            // 审计
            ["usbAudit"] = ("取证", "全网移动存储、外来移动硬盘痕迹取证与数据防泄密大盘", false, "IconBox"),
            ["anomalies"] = ("预警", "资产运行风险与异常预警排查", false, "IconScan"),
            ["osMigration"] = ("迁移", "Windows 10/11 硬件兼容评估与就绪度", false, "IconSettings"),
            ["assetReutilization"] = ("盘活", "高价值闲置资产盘活与调拨建议", false, "IconTransfer"),
            ["pivot"] = ("透视", "资产二维交叉透视分析", false, "IconChart"),
            ["trends"] = ("趋势", "资产月度趋势与历史快照", false, "IconChart"),

            // 系统
            ["classification"] = ("分类", "CMDB 自动分类与网段安全区映射", true, "IconSettings"),
            ["userManagement"] = ("用户", "系统用户与权限分配配置", true, "IconUsers")
        };

        /// <summary>侧边栏展开 / 折叠宽度</summary>
        private double _sidebarExpandedWidth = 228;
        private const double SidebarCollapsedWidth = 64;

        public MainWindow()
        {
            InitializeComponent();
            DgvAssets.FrozenColumnCount = 2;
            DataContext = _viewModel;
            _drawerWidth = _sidebarSettings.DrawerWidth >= 320 && _sidebarSettings.DrawerWidth <= 900
                ? _sidebarSettings.DrawerWidth
                : 420;
            InitializeSidebar();
            InitializePaletteCommands();

            // 首次加载：恢复上次保存的表格列布局（列宽/列序/冻结列），再应用当前情境列显隐，最后自动补列、筛选项、KPI、台账
            Loaded += async (_, _) =>
            {
                GridLayoutStore.Apply(DgvAssets, CurrentUser.Username ?? "Default");
                ApplyColumnVisibilityForViewMode(_viewModel.CurrentViewMode);
                await _viewModel.InitializeAsync();
            };

            // 关闭主窗口即退出进程（App.xaml 为 OnExplicitShutdown，不会自动关闭）；退出前保存列布局、释放 VM 静态订阅与工作台缓存
            Closed += (_, _) =>
            {
                GridLayoutStore.Save(DgvAssets, CurrentUser.Username ?? "Default");
                _viewModel.RequestFocusSearch -= OnRequestFocusSearch;
                _viewModel.RequestNavigateView -= OnRequestNavigateView;
                _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
                _viewModel.Dispose();
                WorkbenchHost.ClearCache();
                if (!App.IsTestMode)
                {
                    Application.Current.Shutdown();
                }
            };

            // Ctrl+K 聚焦搜索框（聚焦是 UI 操作，View 订阅 VM 事件执行）
            _viewModel.RequestFocusSearch += OnRequestFocusSearch;

            // SPA 工作台视图无缝切换
            _viewModel.RequestNavigateView += OnRequestNavigateView;

            // 抽屉开合状态变化 → 宽度动画（侧滑效果）
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;

            // 主题胶囊开关同步当前全局主题
            if (rbThemeLight != null && rbThemeDark != null)
            {
                bool isDark = Themes.ThemeManager.CurrentTheme == Themes.AppTheme.CyberDark;
                rbThemeDark.IsChecked = isDark;
                rbThemeLight.IsChecked = !isDark;
            }

            // 鼠标侧键与快捷键导航指令支持 (后退 / 前进)
            CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseBack, (_, e) => { if (HandleNavigateBack()) e.Handled = true; }));
            CommandBindings.Add(new CommandBinding(NavigationCommands.BrowseForward, (_, e) => { if (HandleNavigateForward()) e.Handled = true; }));
        }

        /// <summary>
        /// 全局/鼠标侧键后退处理：关闭展开的下拉框 -> 收起极速命令面板 -> 收起资产详情抽屉 -> 工作台内部子视图返回 -> SPA工作台历史栈后退 -> 返回终端台账
        /// </summary>
        public bool HandleNavigateBack()
        {
            // 1. 若下拉框处于展开状态，优先收起下拉框
            if (Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true } cb)
            {
                cb.IsDropDownOpen = false;
                return true;
            }

            // 2. 若全局极速命令面板展开，收起命令面板
            if (IsCommandPaletteVisible)
            {
                HideCommandPalette();
                return true;
            }

            // 3. 若右侧资产详情抽屉展开，收起抽屉
            if (_viewModel.IsDrawerOpen)
            {
                _viewModel.IsDrawerOpen = false;
                return true;
            }

            // 4. 检查当前嵌入式工作台内部是否有子视图
            if (_viewModel.CurrentModuleTag == "opsNavigation" && WorkbenchHost.TryGetCachedWindow("opsNavigation", out var opsWin) && opsWin is OpsNavigationWindow ops)
            {
                if (ops.HandleInternalBack()) return true;
            }
            else if (_viewModel.CurrentModuleTag == "knowledgeBase" && WorkbenchHost.TryGetCachedWindow("knowledgeBase", out var kbWin) && kbWin is KnowledgeBaseWindow kb)
            {
                if (kb.HandleInternalBack()) return true;
            }

            // 5. 执行主工作台历史栈后退
            if (_viewModel.CanGoBack)
            {
                _viewModel.GoBack();
                return true;
            }

            // 6. 兜底返回主台账
            if (!_viewModel.IsLedgerActive)
            {
                _viewModel.NavigateCommand.Execute("ledger");
                return true;
            }

            return false;
        }

        /// <summary>
        /// 全局/鼠标侧键前进处理：SPA工作台历史栈前进
        /// </summary>
        public bool HandleNavigateForward()
        {
            if (_viewModel.CanGoForward)
            {
                _viewModel.GoForward();
                return true;
            }
            return false;
        }

        private void OnRequestNavigateView(string tag)
        {
            if (tag == "ledger")
            {
                workspaceHost.Content = null;
                WorkbenchHost.NotifyActiveTagChanged("ledger");
                UpdateActiveSidebarNav("ledger");
                return;
            }

            var view = WorkbenchHost.GetOrCreateWorkbench(tag);
            workspaceHost.Content = view;
            WorkbenchHost.NotifyActiveTagChanged(tag);
            UpdateActiveSidebarNav(tag);
        }

        private void ThemeToggle_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            if (sender is System.Windows.Controls.RadioButton rb && rb.Tag is string tag)
            {
                var theme = tag == "Dark" ? Themes.AppTheme.CyberDark : Themes.AppTheme.Apple;
                Themes.ThemeManager.ApplyTheme(theme);
            }
        }

        private void OnRequestFocusSearch()
        {
            txtSearch.Focus();
            txtSearch.SelectAll();
        }

        private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainViewModel.IsDrawerOpen))
            {
                if (_viewModel.IsDrawerOpen)
                {
                    ColDrawer.Width = GridLength.Auto;
                    DetailDrawer.Visibility = Visibility.Visible;
                    DrawerSplitter.Visibility = Visibility.Visible;
                    double maxW = Math.Max(500, ActualWidth * 0.65);
                    double targetWidth = Math.Clamp(_drawerWidth, 320, maxW);
                    AnimateWidth(DetailDrawer, targetWidth, 0.22);
                }
                else
                {
                    DrawerSplitter.Visibility = Visibility.Collapsed;
                    AnimateWidth(DetailDrawer, 0, 0.18, () =>
                    {
                        if (!_viewModel.IsDrawerOpen)
                        {
                            DetailDrawer.Visibility = Visibility.Collapsed;
                            ColDrawer.Width = new GridLength(0);
                        }
                    });
                    if (DetailDrawer.ActualWidth <= 0 || !IsLoaded)
                    {
                        DetailDrawer.Visibility = Visibility.Collapsed;
                        DetailDrawer.Width = 0;
                        ColDrawer.Width = new GridLength(0);
                    }
                }
            }
            else if (e.PropertyName == nameof(MainViewModel.CurrentViewMode))
            {
                ApplyColumnVisibilityForViewMode(_viewModel.CurrentViewMode);
            }
            else if (e.PropertyName == nameof(MainViewModel.CurrentModuleTag))
            {
                UpdateActiveSidebarNav(_viewModel.CurrentModuleTag);
            }
            else if (e.PropertyName == nameof(MainViewModel.IsSidebarCollapsed))
            {
                if (IsLoaded)
                {
                    ApplySidebarCollapseVisual(_viewModel.IsSidebarCollapsed);
                }
            }
            else if (e.PropertyName == nameof(MainViewModel.SelectedAsset))
            {
                if (dgvTroubleshooting != null) dgvTroubleshooting.ItemsSource = null;
                if (lblTroubleshootingStatus != null) lblTroubleshootingStatus.Text = "点击上方按钮检索";
            }
        }

        /// <summary>同步侧栏所有导航按钮与收藏项的激活态（驱动左侧 3px 主色条与柔光胶囊高亮）</summary>
        private void UpdateActiveSidebarNav(string? activeTag)
        {
            if (SidebarNavStack == null) return;
            string canonical = string.IsNullOrWhiteSpace(activeTag) ? "ledger" : WorkbenchHost.NormalizeTag(activeTag);
            if (string.Equals(canonical, "serviceMonitor", StringComparison.OrdinalIgnoreCase))
            {
                canonical = "opsNavigation";
            }

            void Visit(DependencyObject parent)
            {
                foreach (object child in LogicalTreeHelper.GetChildren(parent))
                {
                    if (child is Button btn && btn.CommandParameter is string param && !string.IsNullOrEmpty(param))
                    {
                        string normParam = WorkbenchHost.NormalizeTag(param);
                        UiIcon.SetIsActive(btn, string.Equals(normParam, canonical, StringComparison.OrdinalIgnoreCase));
                    }
                    else if (child is DependencyObject dep)
                    {
                        Visit(dep);
                    }
                }
            }

            Visit(SidebarNavStack);
        }

        /// <summary>
        /// 根据当前台账业务情境模式（在用、库存备用、报废归档、异常稽核、全生命周期）
        /// 自适应切换表格列显示、隐藏及语义列头文案。
        /// </summary>
        private void ApplyColumnVisibilityForViewMode(LedgerViewMode mode)
        {
            if (colOwner == null || colStatus == null || colDept == null || colIp == null ||
                colFloor == null || colAge == null || colHardware == null || colCompare == null || colUpdatedAt == null)
            {
                return;
            }

            switch (mode)
            {
                case LedgerViewMode.InUse:
                    colOwner.Visibility = Visibility.Visible;
                    colOwner.Header = "负责人";
                    colStatus.Visibility = Visibility.Collapsed; // 状态全是在用，隐藏避免冗余
                    colDept.Visibility = Visibility.Visible;
                    colDept.Header = "使用部门";
                    colIp.Visibility = Visibility.Visible;
                    colFloor.Visibility = Visibility.Visible;
                    colAge.Visibility = Visibility.Visible;
                    colHardware.Visibility = Visibility.Visible;
                    colCompare.Visibility = Visibility.Visible;
                    if (colVitality != null) colVitality.Visibility = Visibility.Visible;
                    colUpdatedAt.Visibility = Visibility.Collapsed;
                    break;

                case LedgerViewMode.InStockSpare:
                    colOwner.Visibility = Visibility.Collapsed; // 无人在用
                    colStatus.Visibility = Visibility.Visible; // 区分"闲置"与"备用"
                    colDept.Visibility = Visibility.Collapsed; // 入库无所属部门
                    colIp.Visibility = Visibility.Collapsed; // 离线入库无需看IP
                    colFloor.Visibility = Visibility.Visible; // 关键展示：库房货架位置
                    colAge.Visibility = Visibility.Visible; // 备品役龄排查
                    colHardware.Visibility = Visibility.Visible; // 关键展示：配置用于领用调拨
                    colCompare.Visibility = Visibility.Collapsed;
                    if (colVitality != null) colVitality.Visibility = Visibility.Visible;
                    colUpdatedAt.Visibility = Visibility.Collapsed;
                    break;

                case LedgerViewMode.Retired:
                    colOwner.Visibility = Visibility.Visible;
                    colOwner.Header = "原负责人";
                    colStatus.Visibility = Visibility.Collapsed; // 状态全为已报废
                    colDept.Visibility = Visibility.Visible;
                    colDept.Header = "原部门";
                    colIp.Visibility = Visibility.Collapsed; // 已下网
                    colFloor.Visibility = Visibility.Collapsed; // 已物理清退
                    colAge.Visibility = Visibility.Collapsed;
                    colHardware.Visibility = Visibility.Collapsed;
                    colCompare.Visibility = Visibility.Collapsed;
                    if (colVitality != null) colVitality.Visibility = Visibility.Collapsed;
                    colUpdatedAt.Visibility = Visibility.Visible;
                    colUpdatedAt.Header = "报废时间";
                    break;

                case LedgerViewMode.Suspicious:
                    colOwner.Visibility = Visibility.Visible;
                    colOwner.Header = "负责人";
                    colStatus.Visibility = Visibility.Visible;
                    colDept.Visibility = Visibility.Visible;
                    colDept.Header = "使用部门";
                    colIp.Visibility = Visibility.Visible;
                    colFloor.Visibility = Visibility.Visible;
                    colAge.Visibility = Visibility.Visible;
                    colHardware.Visibility = Visibility.Visible;
                    colCompare.Visibility = Visibility.Visible;
                    if (colVitality != null) colVitality.Visibility = Visibility.Visible;
                    colUpdatedAt.Visibility = Visibility.Visible;
                    colUpdatedAt.Header = "最近发现时间";
                    break;

                default: // LedgerViewMode.All
                    colOwner.Visibility = Visibility.Visible;
                    colOwner.Header = "负责人";
                    colStatus.Visibility = Visibility.Visible;
                    colDept.Visibility = Visibility.Visible;
                    colDept.Header = "使用部门";
                    colIp.Visibility = Visibility.Visible;
                    colFloor.Visibility = Visibility.Visible;
                    colAge.Visibility = Visibility.Visible;
                    colHardware.Visibility = Visibility.Visible;
                    colCompare.Visibility = Visibility.Visible;
                    if (colVitality != null) colVitality.Visibility = Visibility.Visible;
                    colUpdatedAt.Visibility = Visibility.Collapsed;
                    break;
            }
        }

        // ==================== 主工具栏「数据与工具 ▾」与表格列配置 ====================

        /// <summary>主工具栏「数据与工具 ▾」下拉菜单唤起</summary>
        private void BtnDataTools_Click(object sender, RoutedEventArgs e)
        {
            if (btnDataTools?.ContextMenu != null)
            {
                btnDataTools.ContextMenu.PlacementTarget = btnDataTools;
                btnDataTools.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                btnDataTools.ContextMenu.IsOpen = true;
            }
        }

        /// <summary>从「数据与工具 ▾」菜单唤起表格自定义列配置浮层</summary>
        private void MenuItemColumnConfig_Click(object sender, RoutedEventArgs e)
        {
            if (popupColumnConfig == null) return;
            SyncColumnCheckboxes();
            popupColumnConfig.PlacementTarget = btnDataTools;
            popupColumnConfig.IsOpen = true;
        }

        private void BtnColumnConfig_Click(object sender, RoutedEventArgs e)
        {
            if (popupColumnConfig == null) return;
            SyncColumnCheckboxes();
            popupColumnConfig.IsOpen = true;
        }

        private void BtnPasteBatchSearch_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    string clip = Clipboard.GetText();
                    if (!string.IsNullOrWhiteSpace(clip))
                    {
                        if (DataContext is MainViewModel vm)
                        {
                            vm.SearchText = clip.Trim();
                            vm.SearchCommand.Execute(null);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("剪贴板粘贴多值检索异常", ex);
            }
        }

        private void SyncColumnCheckboxes()
        {
            if (chkColName != null && colName != null) chkColName.IsChecked = colName.Visibility == Visibility.Visible;
            if (chkColType != null && colType != null) chkColType.IsChecked = colType.Visibility == Visibility.Visible;
            if (chkColOwner != null && colOwner != null) chkColOwner.IsChecked = colOwner.Visibility == Visibility.Visible;
            if (chkColStatus != null && colStatus != null) chkColStatus.IsChecked = colStatus.Visibility == Visibility.Visible;
            if (chkColVitality != null && colVitality != null) chkColVitality.IsChecked = colVitality.Visibility == Visibility.Visible;
            if (chkColDept != null && colDept != null) chkColDept.IsChecked = colDept.Visibility == Visibility.Visible;
            if (chkColIp != null && colIp != null) chkColIp.IsChecked = colIp.Visibility == Visibility.Visible;
            if (chkColFloor != null && colFloor != null) chkColFloor.IsChecked = colFloor.Visibility == Visibility.Visible;
            if (chkColAge != null && colAge != null) chkColAge.IsChecked = colAge.Visibility == Visibility.Visible;
            if (chkColHardware != null && colHardware != null) chkColHardware.IsChecked = colHardware.Visibility == Visibility.Visible;
            if (chkColCompare != null && colCompare != null) chkColCompare.IsChecked = colCompare.Visibility == Visibility.Visible;
            if (chkColUpdatedAt != null && colUpdatedAt != null) chkColUpdatedAt.IsChecked = colUpdatedAt.Visibility == Visibility.Visible;
            if (chkColHostSn != null && colHostSn != null) chkColHostSn.IsChecked = colHostSn.Visibility == Visibility.Visible;
            if (chkColMac != null && colMac != null) chkColMac.IsChecked = colMac.Visibility == Visibility.Visible;
            if (chkColBuyPrice != null && colBuyPrice != null) chkColBuyPrice.IsChecked = colBuyPrice.Visibility == Visibility.Visible;
            if (chkColNetBookValue != null && colNetBookValue != null) chkColNetBookValue.IsChecked = colNetBookValue.Visibility == Visibility.Visible;
            if (chkColPoNumber != null && colPoNumber != null) chkColPoNumber.IsChecked = colPoNumber.Visibility == Visibility.Visible;
            if (chkColVendor != null && colVendor != null) chkColVendor.IsChecked = colVendor.Visibility == Visibility.Visible;
            if (chkColWarranty != null && colWarranty != null) chkColWarranty.IsChecked = colWarranty.Visibility == Visibility.Visible;
            if (chkColIntune != null && colIntune != null) chkColIntune.IsChecked = colIntune.Visibility == Visibility.Visible;
            if (chkColGpu != null && colGpu != null) chkColGpu.IsChecked = colGpu.Visibility == Visibility.Visible;
            if (chkColSecurity != null && colSecurity != null) chkColSecurity.IsChecked = colSecurity.Visibility == Visibility.Visible;
        }

        private void ColumnToggle_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not CheckBox cb || cb.Tag is not string tag) return;
            var vis = cb.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

            switch (tag)
            {
                case "colName": if (colName != null) colName.Visibility = vis; break;
                case "colType": if (colType != null) colType.Visibility = vis; break;
                case "colOwner": if (colOwner != null) colOwner.Visibility = vis; break;
                case "colStatus": if (colStatus != null) colStatus.Visibility = vis; break;
                case "colVitality": if (colVitality != null) colVitality.Visibility = vis; break;
                case "colDept": if (colDept != null) colDept.Visibility = vis; break;
                case "colIp": if (colIp != null) colIp.Visibility = vis; break;
                case "colFloor": if (colFloor != null) colFloor.Visibility = vis; break;
                case "colAge": if (colAge != null) colAge.Visibility = vis; break;
                case "colHardware": if (colHardware != null) colHardware.Visibility = vis; break;
                case "colCompare": if (colCompare != null) colCompare.Visibility = vis; break;
                case "colUpdatedAt": if (colUpdatedAt != null) colUpdatedAt.Visibility = vis; break;
                case "colHostSn": if (colHostSn != null) colHostSn.Visibility = vis; break;
                case "colMac": if (colMac != null) colMac.Visibility = vis; break;
                case "colBuyPrice": if (colBuyPrice != null) colBuyPrice.Visibility = vis; break;
                case "colNetBookValue": if (colNetBookValue != null) colNetBookValue.Visibility = vis; break;
                case "colPoNumber": if (colPoNumber != null) colPoNumber.Visibility = vis; break;
                case "colVendor": if (colVendor != null) colVendor.Visibility = vis; break;
                case "colWarranty": if (colWarranty != null) colWarranty.Visibility = vis; break;
                case "colIntune": if (colIntune != null) colIntune.Visibility = vis; break;
                case "colGpu": if (colGpu != null) colGpu.Visibility = vis; break;
                case "colSecurity": if (colSecurity != null) colSecurity.Visibility = vis; break;
            }
        }

        private void BtnResetColumns_Click(object sender, RoutedEventArgs e)
        {
            ApplyColumnVisibilityForViewMode(_viewModel.CurrentViewMode);
            SyncColumnCheckboxes();
        }

        // ==================== 侧边栏：收藏 + 可折叠分组 + 自由拖拽 ====================

        /// <summary>应用保存的侧边栏状态：整体折叠 + 分组折叠 + 收藏星标 + 收藏面板 + 自定义宽度</summary>
        private void InitializeSidebar()
        {
            _sidebarExpandedWidth = _sidebarSettings.SidebarWidth >= 160 && _sidebarSettings.SidebarWidth <= 450
                ? _sidebarSettings.SidebarWidth
                : 220;

            if (_sidebarSettings.SidebarCollapsed)
            {
                // 恢复折叠态：不播动画，直接就位，同步 VM 与按钮图标
                _viewModel.IsSidebarCollapsed = true;
                ColSidebar.Width = new GridLength(SidebarCollapsedWidth);
                ColSidebar.MinWidth = SidebarCollapsedWidth;
                ColSidebar.MaxWidth = SidebarCollapsedWidth;
                SidebarSplitter.Visibility = Visibility.Collapsed;
                toggleSidebarIcon.Data = (Geometry)FindResource("IconExpand");
            }
            else
            {
                _viewModel.IsSidebarCollapsed = false;
                ColSidebar.Width = new GridLength(_sidebarExpandedWidth);
                ColSidebar.MinWidth = 160;
                ColSidebar.MaxWidth = 450;
                SidebarSplitter.Visibility = Visibility.Visible;
                toggleSidebarIcon.Data = (Geometry)FindResource("IconCollapse");
            }

            foreach (string tag in _sidebarSettings.CollapsedGroups)
            {
                if (tag == "Assets") continue;
                if (FindName("panel" + tag) is StackPanel panel && FindName("arrow" + tag) is TextBlock arrow)
                {
                    panel.Visibility = Visibility.Collapsed;
                    arrow.Text = "▸";
                }
            }
            RefreshFavoriteGlyphs();
            RefreshFavoritesPanel();
            UpdateActiveSidebarNav(_viewModel.CurrentModuleTag);
        }

        /// <summary>点击折叠按钮：通过 ViewModel 状态统一驱动（按钮点击与 Ctrl+B 快捷键完全一致）</summary>
        private void ToggleSidebar_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.IsSidebarCollapsed = !_viewModel.IsSidebarCollapsed;
        }

        private void ApplySidebarCollapseVisual(bool collapse)
        {
            if (collapse)
            {
                // 保存当前拖拽展开的宽度
                if (ColSidebar.ActualWidth >= 160 && ColSidebar.ActualWidth <= 450)
                {
                    _sidebarExpandedWidth = ColSidebar.ActualWidth;
                    _sidebarSettings.SidebarWidth = _sidebarExpandedWidth;
                }

                SidebarSplitter.Visibility = Visibility.Collapsed;
                ColSidebar.MinWidth = SidebarCollapsedWidth;
                ColSidebar.MaxWidth = 450;

                double startWidth = ColSidebar.ActualWidth > 0 ? ColSidebar.ActualWidth : _sidebarExpandedWidth;
                ColSidebar.Width = GridLength.Auto;
                SidebarBorder.Width = startWidth;

                var anim = new DoubleAnimation(startWidth, SidebarCollapsedWidth, TimeSpan.FromSeconds(0.2))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                anim.Completed += (_, _) =>
                {
                    SidebarBorder.BeginAnimation(FrameworkElement.WidthProperty, null);
                    SidebarBorder.Width = double.NaN;
                    ColSidebar.Width = new GridLength(SidebarCollapsedWidth);
                    ColSidebar.MinWidth = SidebarCollapsedWidth;
                    ColSidebar.MaxWidth = SidebarCollapsedWidth;
                };
                SidebarBorder.BeginAnimation(FrameworkElement.WidthProperty, anim);
                toggleSidebarIcon.Data = (Geometry)FindResource("IconExpand");
            }
            else
            {
                ColSidebar.MinWidth = SidebarCollapsedWidth;
                ColSidebar.MaxWidth = 450;

                ColSidebar.Width = GridLength.Auto;
                SidebarBorder.Width = SidebarCollapsedWidth;

                var anim = new DoubleAnimation(SidebarCollapsedWidth, _sidebarExpandedWidth, TimeSpan.FromSeconds(0.2))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                anim.Completed += (_, _) =>
                {
                    SidebarBorder.BeginAnimation(FrameworkElement.WidthProperty, null);
                    SidebarBorder.Width = double.NaN;
                    ColSidebar.Width = new GridLength(_sidebarExpandedWidth);
                    ColSidebar.MinWidth = 160;
                    ColSidebar.MaxWidth = 450;
                    SidebarSplitter.Visibility = Visibility.Visible;
                };
                SidebarBorder.BeginAnimation(FrameworkElement.WidthProperty, anim);
                toggleSidebarIcon.Data = (Geometry)FindResource("IconCollapse");
            }

            _sidebarSettings.SidebarCollapsed = collapse;
            SidebarSettingsStore.Save(_sidebarSettings);
        }

        /// <summary>拖拽侧边栏分割条完成时，持久化保存用户自定义的侧栏宽度</summary>
        private void SidebarSplitter_DragCompleted(object sender, DragCompletedEventArgs e)
        {
            if (!_viewModel.IsSidebarCollapsed && ColSidebar.ActualWidth >= 160 && ColSidebar.ActualWidth <= 450)
            {
                _sidebarExpandedWidth = ColSidebar.ActualWidth;
                _sidebarSettings.SidebarWidth = _sidebarExpandedWidth;
                SidebarSettingsStore.Save(_sidebarSettings);
            }
        }

        /// <summary>
        /// 详情抽屉分割条拖拽处理：
        /// 向左拖拽（e.HorizontalChange &lt; 0）时拉宽抽屉，向右拖拽时收窄抽屉。
        /// </summary>
        private void DrawerSplitter_DragDelta(object sender, DragDeltaEventArgs e)
        {
            if (!_viewModel.IsDrawerOpen) return;
            e.Handled = true;
            double newWidth = DetailDrawer.ActualWidth - e.HorizontalChange;
            double maxWidth = Math.Max(500, ActualWidth * 0.65);
            newWidth = Math.Clamp(newWidth, 320, maxWidth);
            DetailDrawer.BeginAnimation(FrameworkElement.WidthProperty, null);
            DetailDrawer.Width = newWidth;
            _drawerWidth = newWidth;
            ColDrawer.Width = GridLength.Auto;
        }

        /// <summary>详情抽屉分割条拖拽完成：持久化用户自定义的抽屉宽度到个人配置文件</summary>
        private void DrawerSplitter_DragCompleted(object sender, DragCompletedEventArgs e)
        {
            if (_viewModel.IsDrawerOpen)
            {
                ColDrawer.Width = GridLength.Auto;
                _sidebarSettings.DrawerWidth = _drawerWidth;
                SidebarSettingsStore.Save(_sidebarSettings);
            }
        }

        /// <summary>点击分组头：折叠/展开该分组（收藏/硬件资产/软件与授权/自动发现/运维服务/基础配置），状态按用户持久化</summary>
        private void ToggleGroup_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: string tag }) return;
            if (FindName("panel" + tag) is not StackPanel panel) return;

            bool collapsing = panel.Visibility == Visibility.Visible;
            panel.Visibility = collapsing ? Visibility.Collapsed : Visibility.Visible;
            if (FindName("arrow" + tag) is TextBlock arrow)
            {
                arrow.Text = collapsing ? "▸" : "▾";
            }
            if (collapsing)
            {
                if (!_sidebarSettings.CollapsedGroups.Contains(tag)) _sidebarSettings.CollapsedGroups.Add(tag);
            }
            else
            {
                _sidebarSettings.CollapsedGroups.Remove(tag);
            }
            SidebarSettingsStore.Save(_sidebarSettings);
        }

        /// <summary>抽屉推荐运维手册点击：一键跳转至知识库工作台</summary>
        private void BtnViewDrawerSop_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.NavigateCommand.Execute("knowledgeBase");
        }

        /// <summary>点击 ☆/★：收藏或取消收藏该功能，并同步收藏面板与星标</summary>
        private void ToggleFavorite_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: string tag } || !NavCatalog.ContainsKey(tag)) return;
            if (!_sidebarSettings.Favorites.Remove(tag))
            {
                _sidebarSettings.Favorites.Add(tag);
            }
            SidebarSettingsStore.Save(_sidebarSettings);
            RefreshFavoriteGlyphs();
            RefreshFavoritesPanel();
            UpdateActiveSidebarNav(_viewModel.CurrentModuleTag);
        }

        /// <summary>同步所有导航项右侧的 ☆/★ 状态</summary>
        private void RefreshFavoriteGlyphs()
        {
            foreach (string tag in NavCatalog.Keys)
            {
                string glyphName = "starGlyph" + char.ToUpper(tag[0]) + tag.Substring(1);
                var glyph = FindName(glyphName) as TextBlock ?? FindName("starGlyph" + tag) as TextBlock;
                if (glyph != null)
                {
                    bool isFav = _sidebarSettings.Favorites.Contains(tag);
                    glyph.Text = isFav ? "★" : "☆";
                    if (glyph.Parent is Button btn)
                    {
                        btn.Opacity = isFav ? 1.0 : 0.25;
                        btn.Foreground = isFav ? (Brush)FindResource("BrushSemanticWarning") : (Brush)FindResource("BrushTextLow");
                    }
                }
            }
        }

        /// <summary>重建「收藏」面板：只展示当前用户可见的收藏项（管理员功能对非管理员隐藏），支持按住拖动排序</summary>
        private void RefreshFavoritesPanel()
        {
            panelFav.Children.Clear();
            List<string> visible = new();
            foreach (string tag in _sidebarSettings.Favorites)
            {
                if (NavCatalog.TryGetValue(tag, out (string Text, string ToolTip, bool AdminOnly, string IconKey) entry) &&
                    (!entry.AdminOnly || CurrentUser.IsAdmin))
                {
                    visible.Add(tag);
                }
            }

            if (visible.Count == 0)
            {
                if (btnGroupFav != null) btnGroupFav.Visibility = Visibility.Collapsed;
                panelFav.Visibility = Visibility.Collapsed;
                return;
            }
            if (btnGroupFav != null) btnGroupFav.Visibility = Visibility.Visible;
            panelFav.Visibility = _sidebarSettings.CollapsedGroups.Contains("Fav") ? Visibility.Collapsed : Visibility.Visible;

            foreach (string tag in visible)
            {
                (string text, string toolTip, _, string iconKey) = NavCatalog[tag];
                Button nav = new Button
                {
                    Style = (Style)FindResource("SidebarButton"),
                    Margin = new Thickness(0),
                    Content = text,
                    Tag = FindResource(iconKey),
                    ContentTemplate = (DataTemplate)FindResource("SidebarNavTemplate"),
                    ToolTip = toolTip + "（按住拖动可排序）",
                    Command = _viewModel.NavigateCommand,
                    CommandParameter = tag
                };
                Button star = new Button
                {
                    Style = (Style)FindResource("SidebarStarButton"),
                    Uid = "favStar",
                    Tag = tag,
                    ToolTip = "取消收藏",
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Opacity = 1.0,
                    Foreground = (Brush)FindResource("BrushSemanticWarning"),
                    Content = new TextBlock { Text = "★" }
                };
                star.Click += ToggleFavorite_Click;

                Grid row = new Grid { Margin = new Thickness(8, 1, 8, 1), Tag = tag };
                row.Children.Add(nav);
                row.Children.Add(star);
                // 按住行拖动 = 调整收藏顺序（点星标/点导航仍正常）
                row.PreviewMouseLeftButtonDown += FavRow_PreviewMouseLeftButtonDown;
                row.PreviewMouseMove += FavRow_PreviewMouseMove;
                row.PreviewMouseLeftButtonUp += FavRow_PreviewMouseLeftButtonUp;
                panelFav.Children.Add(row);
            }
            UpdateActiveSidebarNav(_viewModel.CurrentModuleTag);
        }

        // ==================== 收藏拖拽排序 ====================

        private Grid? _dragRow;
        private Point _dragStart;
        private bool _draggingFav;

        /// <summary>拖拽落点指示条（插入位置高亮）</summary>
        private readonly Border _dropIndicator = new()
        {
            Height = 3,
            Margin = new Thickness(12, 0, 14, 0),
            CornerRadius = new CornerRadius(2),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed
        };

        private void FavRow_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Grid row) return;
            // 从星标按钮按下的点击（取消收藏）不进入拖拽
            if (IsInsideStar(e.OriginalSource as DependencyObject, row)) return;
            _dragRow = row;
            _dragStart = e.GetPosition(panelFav);
            _draggingFav = false;
        }

        private void FavRow_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragRow == null || e.LeftButton != MouseButtonState.Pressed) return;
            Point p = e.GetPosition(panelFav);
            if (!_draggingFav)
            {
                // 超过拖拽阈值才算拖动（区分点击）
                if (Math.Abs(p.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(p.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                _draggingFav = true;
                _dragRow.CaptureMouse();
                _dragRow.Opacity = 0.55;
                _dropIndicator.Background = (Brush)FindResource("BrushPrimary");
            }
            UpdateDropIndicator(p.Y);
            e.Handled = true;
        }

        private void FavRow_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_dragRow == null) return;
            if (_draggingFav)
            {
                e.Handled = true; // 拖拽而非点击，抑制按钮 Click
                string? tag = _dragRow.Tag as string;
                _dragRow.ReleaseMouseCapture();
                _dragRow.Opacity = 1.0;
                if (tag != null)
                {
                    int dropIndex = GetDropIndex(e.GetPosition(panelFav).Y);
                    _sidebarSettings.Favorites.Remove(tag);
                    _sidebarSettings.Favorites.Insert(Math.Clamp(dropIndex, 0, _sidebarSettings.Favorites.Count), tag);
                    SidebarSettingsStore.Save(_sidebarSettings);
                }
                ResetDrag();
                RefreshFavoritesPanel();
            }
            else
            {
                ResetDrag();
            }
        }

        /// <summary>判断鼠标按下位置是否位于星标按钮内（星标用于取消收藏，不作为拖拽手柄）</summary>
        private static bool IsInsideStar(DependencyObject? node, Grid row)
        {
            while (node != null)
            {
                if (ReferenceEquals(node, row)) return false;
                if (node is Button b && b.Uid == "favStar") return true;
                node = VisualTreeHelper.GetParent(node);
            }
            return false;
        }

        /// <summary>随鼠标位置移动落点指示条</summary>
        private void UpdateDropIndicator(double y)
        {
            int index = GetDropIndex(y);
            int current = panelFav.Children.IndexOf(_dropIndicator);
            if (current != index)
            {
                if (current >= 0) panelFav.Children.RemoveAt(current);
                panelFav.Children.Insert(Math.Clamp(index, 0, panelFav.Children.Count), _dropIndicator);
            }
            _dropIndicator.Visibility = Visibility.Visible;
        }

        /// <summary>计算鼠标 Y 对应的插入位置（跳过指示条自身）</summary>
        private int GetDropIndex(double y)
        {
            int index = 0;
            foreach (UIElement child in panelFav.Children)
            {
                if (ReferenceEquals(child, _dropIndicator)) continue;
                Point top = child.TranslatePoint(new Point(0, 0), panelFav);
                if (y < top.Y + child.RenderSize.Height / 2) return index;
                index++;
            }
            return index;
        }

        /// <summary>结束拖拽：清理拖拽状态并移除指示条</summary>
        private void ResetDrag()
        {
            _dragRow = null;
            _draggingFav = false;
            panelFav.Children.Remove(_dropIndicator);
        }

        /// <summary>双击行 = 打开详情抽屉；双击列头/分割线 = 自适应列宽</summary>
        private void DgvAssets_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            UiHelper.HandleDataGridDoubleClick<Asset>(DgvAssets, e, asset =>
            {
                _viewModel.SelectedAsset = asset;
                _viewModel.OpenDrawerCommand.Execute(null);
            });
        }

        /// <summary>
        /// 列头点击排序：拦截默认的客户端排序（分页场景下客户端只排当前页，是"假排序"），
        /// 改为交给 ViewModel 走服务端 ORDER BY（三态循环）后回首页重载。
        /// 表头箭头严格以 ViewModel 的单一排序状态为准进行同步，避免前后端状态不一致。
        /// </summary>
        private void DgvAssets_Sorting(object sender, DataGridSortingEventArgs e)
        {
            e.Handled = true; // 抑制 DataGrid 默认客户端排序（SortMemberPath 非 Asset 属性，也不能触发）
            string member = e.Column.SortMemberPath;
            if (string.IsNullOrEmpty(member)) return;

            // 方向/状态全部由 ViewModel 统一计算（三态循环），View 不再自行推断
            _viewModel.SetSort(member);

            // 以 ViewModel 状态同步所有列头箭头：当前排序列显示方向，其余清空
            if (DgvAssets?.Columns != null)
            {
                foreach (DataGridColumn col in DgvAssets.Columns)
                {
                    if (!string.IsNullOrEmpty(_viewModel.SortColumn)
                        && string.Equals(col.SortMemberPath, _viewModel.SortColumn, StringComparison.OrdinalIgnoreCase))
                    {
                        col.SortDirection = _viewModel.SortAscending ? ListSortDirection.Ascending : ListSortDirection.Descending;
                    }
                    else
                    {
                        col.SortDirection = null;
                    }
                }
            }
        }

        /// <summary>
        /// 拦截鼠标左键单选：普通点击（无 Ctrl/Shift）时，严格确保只选中当前点击的单一行，
        /// 并在单击完成时将 e.Handled 设为 true，彻底阻止 WPF 在首次焦点切换时将未聚焦状态误判为“范围框选/连选”而多选两行。
        /// </summary>
        private void DgvAssets_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.None)
            {
                DependencyObject? source = e.OriginalSource as DependencyObject;
                // 排除列头、滚动条等非数据行区域
                if (FindVisualParent<System.Windows.Controls.Primitives.DataGridColumnHeader>(source) != null) return;
                if (FindVisualParent<System.Windows.Controls.Primitives.ScrollBar>(source) != null) return;

                var row = FindVisualParent<DataGridRow>(source);
                if (row != null && !row.IsEditing)
                {
                    // 单击：精准单选该行并阻止 WPF 默认连选机制
                    if (e.ClickCount == 1)
                    {
                        if (!DgvAssets.IsKeyboardFocusWithin)
                        {
                            DgvAssets.Focus();
                        }

                        DgvAssets.UnselectAll();
                        row.IsSelected = true;
                        DgvAssets.SelectedItem = row.Item;
                        DgvAssets.CurrentItem = row.Item;

                        var cell = FindVisualParent<DataGridCell>(source);
                        cell?.Focus();

                        // 关键：拦截事件冒泡与下发，杜绝 WPF 重复触发二次范围选择
                        e.Handled = true;
                    }
                }
            }
        }

        /// <summary>右键菜单前置选中：右击未选中的行时自动切换选中该行</summary>
        private void DgvAssets_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            DependencyObject? source = e.OriginalSource as DependencyObject;
            if (FindVisualParent<System.Windows.Controls.Primitives.DataGridColumnHeader>(source) != null) return;
            if (FindVisualParent<System.Windows.Controls.Primitives.ScrollBar>(source) != null) return;

            var row = FindVisualParent<DataGridRow>(source);
            if (row != null && !row.IsSelected)
            {
                DgvAssets.UnselectAll();
                row.IsSelected = true;
                DgvAssets.SelectedItem = row.Item;
                DgvAssets.CurrentItem = row.Item;
            }
        }

        private static T? FindVisualParent<T>(DependencyObject? child) where T : DependencyObject
        {
            while (child != null)
            {
                if (child is T parent) return parent;
                child = VisualTreeHelper.GetParent(child);
            }
            return null;
        }

        /// <summary>多选同步：把 DataGrid 选中集合同步给 ViewModel，驱动批量操作栏显隐</summary>
        private void DgvAssets_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            _viewModel.SyncMultiSelection(DgvAssets.SelectedItems);
        }

        /// <summary>单选操作栏「更多 ▾」菜单开关</summary>
        private void BtnSelectionMore_Click(object sender, RoutedEventArgs e)
        {
            popSelectionMore.IsOpen = !popSelectionMore.IsOpen;
        }

        /// <summary>点击「更多 ▾」菜单项后自动收起菜单</summary>
        private void CloseSelectionMore_Click(object sender, RoutedEventArgs e)
        {
            popSelectionMore.IsOpen = false;
        }

        /// <summary>通用宽度动画（CubicEase 缓出，支持完成回调）</summary>
        private static void AnimateWidth(FrameworkElement target, double to, double seconds, System.Action? onCompleted = null)
        {
            double from = target.ActualWidth > 0 ? target.ActualWidth : to;
            var anim = new DoubleAnimation(from, to, System.TimeSpan.FromSeconds(seconds))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            if (onCompleted != null)
            {
                anim.Completed += (_, _) =>
                {
                    target.BeginAnimation(FrameworkElement.WidthProperty, null);
                    target.Width = to;
                    onCompleted();
                };
            }
            target.BeginAnimation(FrameworkElement.WidthProperty, anim);
        }

        private void DgvSoftware_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is DataGrid dg)
            {
                UiHelper.HandleDataGridDoubleClick<SoftwareInfo>(dg, e, _ => { });
            }
        }

        private void MenuItemOffboarding_Click(object sender, RoutedEventArgs e)
        {
            new EmployeeOffboardingWindow().ShowDialogCentered(this);
        }

        private void MenuItemConsumables_Click(object sender, RoutedEventArgs e)
        {
            new ConsumablesWindow().ShowDialogCentered(this);
        }

        private void MenuItemLabelPrint_Click(object sender, RoutedEventArgs e)
        {
            var assets = _viewModel?.MultiSelectedAssets?.ToList() ?? new List<Asset>();
            if (assets.Count == 0 && _viewModel?.SelectedAsset != null)
            {
                assets.Add(_viewModel.SelectedAsset);
            }
            new LabelPrintWindow(assets).ShowDialogCentered(this);
        }

        private async void BtnQueryTroubleshooting_Click(object sender, RoutedEventArgs e)
        {
            var asset = _viewModel?.SelectedAsset;
            if (asset == null)
            {
                lblTroubleshootingStatus.Text = "请先选中一台设备！";
                return;
            }

            string targetSwNo = asset.SwNo;
            lblTroubleshootingStatus.Text = $"正在检索 [{asset.Brand} {asset.Model}] 历史排障...";
            try
            {
                var dt = await new AssetRepository().GetTroubleshootingLogsForModelAsync(asset.Brand, asset.Model);
                // 竞态守卫：查询返回时用户若已切换其它资产，丢弃过时结果
                if (_viewModel?.SelectedAsset?.SwNo != targetSwNo) return;

                dgvTroubleshooting.ItemsSource = dt?.DefaultView;
                lblTroubleshootingStatus.Text = dt != null && dt.Rows.Count > 0
                    ? $"共匹配到 {dt.Rows.Count} 条处置 SOP / 报修记录"
                    : $"暂无 [{asset.Brand} {asset.Model}] 历史故障记录";
            }
            catch (Exception ex)
            {
                if (_viewModel?.SelectedAsset?.SwNo == targetSwNo)
                {
                    lblTroubleshootingStatus.Text = "检索失败：" + ex.Message;
                }
            }
        }

        private void MenuItemOsMigration_Click(object sender, RoutedEventArgs e)
        {
            new OsMigrationWindow().ShowDialogCentered(this);
        }

        private void MenuItemAssetReutilization_Click(object sender, RoutedEventArgs e)
        {
            new AssetReutilizationWindow().ShowDialogCentered(this);
        }

        private void MenuItemSoftwareAudit_Click(object sender, RoutedEventArgs e)
        {
            new GlobalSoftwareWindow().ShowDialogCentered(this);
        }

        private async void MenuItemAssetReport_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var repo = new AssetRepository();
                var list = await repo.GetAllAssetsForReportAsync();
                if (list == null || list.Count == 0)
                {
                    MessageBox.Show("当前台账暂无资产数据！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                string reportPath = await AssetReportGenerator.GenerateReportHtmlAsync(list);

                // 自动调用系统默认浏览器打开该 HTML 分析月报
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = reportPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show("生成 IT 资产综合分析月报失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void MenuItemAnomalyReport_Click(object sender, RoutedEventArgs e)
        {
            new AssetAnomalyReportWindow().ShowDialogCentered(this);
        }

        private void MenuItemPivotReport_Click(object sender, RoutedEventArgs e)
        {
            new AssetPivotReportWindow().ShowDialogCentered(this);
        }

        private void MenuItemTrendAnalysis_Click(object sender, RoutedEventArgs e)
        {
            new AssetTrendAnalysisWindow().ShowDialogCentered(this);
        }

        private void MenuItemPrintHandover_Click(object sender, RoutedEventArgs e)
        {
            var asset = DgvAssets.SelectedItem as Asset ?? _viewModel.SelectedAsset;
            if (asset == null)
            {
                MessageBox.Show("请先在列表中选中一台需要生成领用/交接单的资产！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                string htmlPath = Utils.AssetHandoverDocumentGenerator.GenerateHandoverDocument(
                    new List<Asset> { asset },
                    docType: string.Equals(asset.Status, "闲置", StringComparison.OrdinalIgnoreCase) ? "退库" : "领用",
                    recipientName: asset.OwnerName,
                    department: asset.Department,
                    operatorName: CurrentUser.RealName ?? "IT管理员");

                new AssetHandoverPrintWindow(htmlPath, $"资产【{asset.SwNo}】流转交接确认单").ShowDialogCentered(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show("生成资产流转交接单失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void MenuItemHardwareUpgrade_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("登记硬件扩容需要资产编辑权限，当前账号无权操作！", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var asset = DgvAssets.SelectedItem as Asset ?? _viewModel.SelectedAsset;
            if (asset == null)
            {
                MessageBox.Show("请先在列表中选中需要加装硬件配件的电脑资产！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var win = new AssetHardwareUpgradeWindow(asset);
                if (win.ShowDialogCentered(this) == true)
                {
                    // 加装成功后刷新台账与列表
                    await _viewModel.RefreshCommand.ExecuteAsync(null);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("硬件扩容操作失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSwitchDisplayMode_Click(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            if (sender is FrameworkElement fe && fe.Tag is string mode)
            {
                _viewModel.SwitchDisplayMode(mode);
            }
        }

        private void BtnFloatingMultiMore_Click(object sender, RoutedEventArgs e)
        {
            if (popFloatingMultiMore != null)
            {
                popFloatingMultiMore.IsOpen = !popFloatingMultiMore.IsOpen;
            }
        }

        private void CloseFloatingMultiMore_Click(object sender, RoutedEventArgs e)
        {
            if (popFloatingMultiMore != null)
            {
                popFloatingMultiMore.IsOpen = false;
            }
        }

        private void BoardCard_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is Asset asset)
            {
                _viewModel.SelectedAsset = asset;
                _viewModel.SyncMultiSelection(new[] { asset });
                if (e.ClickCount == 2)
                {
                    _viewModel.OpenDrawerCommand.Execute(null);
                }
            }
        }

        private void BoardCardDetail_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is Asset asset)
            {
                _viewModel.SelectedAsset = asset;
                _viewModel.OpenDrawerCommand.Execute(null);
            }
        }

        private void CardTransfer_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is Asset asset)
            {
                _viewModel.SelectedAsset = asset;
                _viewModel.TransferAssetCommand.Execute(asset);
            }
        }

        private void BtnSetUsbReadOnly_Click(object sender, RoutedEventArgs e)
        {
            var res = UsbPolicyService.SetPolicyMode(UsbPolicyMode.ReadOnly);
            MessageBox.Show(res.Message, res.Success ? "策略生效" : "策略设置失败", MessageBoxButton.OK,
                res.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }

        private void BtnSetUsbNormal_Click(object sender, RoutedEventArgs e)
        {
            var res = UsbPolicyService.SetPolicyMode(UsbPolicyMode.Normal);
            MessageBox.Show(res.Message, res.Success ? "策略生效" : "策略设置失败", MessageBoxButton.OK,
                res.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }

        private void BtnSetUsbBlocked_Click(object sender, RoutedEventArgs e)
        {
            var confirm = MessageBox.Show("确定要彻底禁用本机 USB 移动存储吗？\n开启后将阻断所有 U 盘与移动硬盘接入（键盘鼠标等外设不受影响）。",
                "确认禁用移动存储", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            var res = UsbPolicyService.SetPolicyMode(UsbPolicyMode.Blocked);
            MessageBox.Show(res.Message, res.Success ? "策略生效" : "策略设置失败", MessageBoxButton.OK,
                res.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }

        private void MenuItemClassificationWorkbench_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
            {
                _viewModel.NavigateCommand.Execute("classification");
            }
        }

        private void MenuItemStatusGovernance_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
            {
                _viewModel.NavigateCommand.Execute("statusGovernance");
            }
        }

        private void MenuItemOfflineCollector_Click(object sender, RoutedEventArgs e)
        {
            var win = new OfflineCollectionWindow { Owner = this };
            win.ShowDialog();
        }

        private void MenuItemCiTopology_Click(object sender, RoutedEventArgs e)
        {
            var win = new CiTopologyGraphWindow { Owner = this };
            win.ShowDialog();
        }

        private void MenuItemEdgeProbes_Click(object sender, RoutedEventArgs e)
        {
            var win = new EdgeProbeConsoleWindow { Owner = this };
            win.ShowDialog();
        }

        #region 全局极速命令面板 (Command Palette) 与键盘流交互

        private readonly List<PaletteCommandItem> _allPaletteCommands = new();

        private Geometry? ResolveIcon(string iconKey)
        {
            return TryFindResource(iconKey) as Geometry ?? TryFindResource("IconLedger") as Geometry;
        }

        private void AddPaletteCommand(string iconKey, string title, string desc, string category, Action action, string[] synonyms, bool adminOnly = false, bool editOnly = false)
        {
            if (adminOnly && !CurrentUser.IsAdmin) return;
            if (editOnly && !CurrentUser.CanEditAssets) return;
            _allPaletteCommands.Add(new PaletteCommandItem
            {
                Icon = iconKey,
                IconGeometry = ResolveIcon(iconKey),
                Title = title,
                Description = desc,
                Category = category,
                Action = action,
                Synonyms = synonyms
            });
        }

        private void InitializePaletteCommands()
        {
            _allPaletteCommands.Clear();

            // 1. 工作空间导航直达（按 RBAC 角色动态过滤管理员工作台）
            AddPaletteCommand("IconLedger", "跳转至：终端 (Endpoints)", "电脑终端与服务器计算资产台账", "工作台", () => _viewModel.NavigateCommand.Execute("ledger"), new[] { "pc", "电脑", "主机", "笔记本", "台式机", "工作站", "服务器", "资产", "台账", "终端" });
            AddPaletteCommand("IconNetwork", "跳转至：网络 (Infrastructure)", "交换机、路由器与网络设备", "工作台", () => _viewModel.NavigateCommand.Execute("networkDevices"), new[] { "交换机", "路由器", "防火墙", "打印机", "网络设备", "ip", "mac", "ap", "无线", "网络" });
            AddPaletteCommand("IconSoftware", "跳转至：授权 (Software)", "全网软件资产分布与授权合规清单", "工作台", () => _viewModel.NavigateCommand.Execute("globalSoftware"), new[] { "合规", "正版", "盗版", "破解", "许可证", "license", "office", "cad", "黑名单", "违规软件", "补丁", "软件", "授权" });
            AddPaletteCommand("IconWorkOrder", "跳转至：工单 (Service Desk)", "IT 运维服务台与维修工单", "工作台", () => _viewModel.NavigateCommand.Execute("workOrders"), new[] { "报修", "故障", "修电脑", "工单", "蓝屏", "死机", "开不了机", "维修", "服务台", "坏了" });
            AddPaletteCommand("IconScan", "跳转至：扫描 (Network Discovery)", "局域网资产发现、扫描与对账归并", "探测", () => _viewModel.NavigateCommand.Execute("discovery"), new[] { "扫描", "发现", "对账", "局域网", "wmi", "snmp", "影子资产", "未入库", "查网", "自动发现" }, adminOnly: true);
            AddPaletteCommand("IconUpload", "跳转至：探针 (Agent Telemetry)", "Agent 客户端自动采集与上报管理", "探测", () => _viewModel.NavigateCommand.Execute("agentConsole"), new[] { "探针", "agent", "客户端", "采集", "上报" }, adminOnly: true);
            AddPaletteCommand("IconInventory", "跳转至：盘点 (Stock Audit)", "现场资产账实核对与周期盘点", "探测", () => _viewModel.NavigateCommand.Execute("inventory"), new[] { "盘点", "账实相符", "扫码盘点", "周期盘点" });
            AddPaletteCommand("IconUpload", "跳转至：采集 (Offline Asset Collector)", "U盘免安装绿色离线采集包制作与生产隔离机台资产合流", "探测", () => new OfflineCollectionWindow { Owner = this }.ShowDialog(), new[] { "离线", "u盘", "采集", "mes", "车间", "隔离", "工控", "xp", "linux", "机台", "生产网" }, editOnly: true);
            AddPaletteCommand("IconBox", "跳转至：取证 (USB Forensics)", "全网移动存储、外来硬盘审计与防泄密", "合规", () => _viewModel.NavigateCommand.Execute("usbAudit"), new[] { "u盘", "移动硬盘", "优盘", "usb", "拷数据", "泄密", "插拔", "白名单", "只读", "封堵", "禁用", "取证" });
            AddPaletteCommand("IconScan", "跳转至：预警 (Asset Anomalies)", "资产运行风险、长久离线与隐患排查", "合规", () => _viewModel.NavigateCommand.Execute("anomalies"), new[] { "预警", "异常", "隐患", "风险", "离线", "僵尸", "保修临期", "无责任人" });
            AddPaletteCommand("IconBox", "跳转至：耗材 (Consumables)", "IT 耗材与配件库存中心", "工作台", () => _viewModel.NavigateCommand.Execute("consumables"), new[] { "耗材", "墨盒", "碳粉", "内存条", "固态", "转接线", "配件", "领用", "出库", "入库", "库存" });
            AddPaletteCommand("IconUsers", "跳转至：退库 (Offboarding)", "员工离职资产交接清册与退库中心", "工作台", () => _viewModel.NavigateCommand.Execute("offboarding"), new[] { "离职", "退还", "退库", "交接", "辞职", "走人", "退租", "清册", "离职交接" });
            AddPaletteCommand("IconPulse", "跳转至：监控 (Service Pulse)", "IT 运维门户与服务可用性心跳监控", "运维", () => _viewModel.NavigateCommand.Execute("opsNavigation"), new[] { "监控", "心跳", "服务", "门户", "可用性", "端口", "ping", "挂了" });
            AddPaletteCommand("IconChart", "跳转至：大盘 (Dashboard)", "多维度资产统计分析与度量看板", "分析", () => _viewModel.NavigateCommand.Execute("dashboard"), new[] { "报表", "大盘", "统计", "图表", "指标", "总览", "看板", "度量" });
            AddPaletteCommand("IconChart", "跳转至：透视 (Pivot Report)", "资产二维交叉透视分析", "分析", () => _viewModel.NavigateCommand.Execute("pivot"), new[] { "交叉表", "透视表", "多维分析", "透视" });
            AddPaletteCommand("IconChart", "跳转至：趋势 (Trends)", "资产月度趋势与历史快照", "分析", () => _viewModel.NavigateCommand.Execute("trends"), new[] { "趋势", "快照", "历史对比", "月度变化" });
            AddPaletteCommand("IconSettings", "跳转至：分类 (Classification)", "自动化分类引擎与网段安全区域映射", "治理", () => _viewModel.NavigateCommand.Execute("classification"), new[] { "分类", "规则库", "子网划分", "ipam", "自动识别" }, adminOnly: true);
            AddPaletteCommand("IconNetwork", "跳转至：图谱 (CMDB Topology Graph)", "CMDB 资产多跳拓扑关联与故障停机影响面推演", "治理", () => new CiTopologyGraphWindow { Owner = this }.ShowDialog(), new[] { "图谱", "拓扑", "影响面", "故障推演", "宿主", "关联", "依赖", "cmdb" });
            AddPaletteCommand("IconScan", "跳转至：边探 (Edge Probe Network)", "分布式轻量边缘探针网络与跨网段防火墙嗅探控制台", "探测", () => new EdgeProbeConsoleWindow { Owner = this }.ShowDialog(), new[] { "边缘探针", "边探", "探针网络", "跨网段", "防火墙", "分布式探针", "嗅探", "集群" }, adminOnly: true);
            AddPaletteCommand("IconSettings", "跳转至：状态 (Lifecycle FSM)", "有限状态机状态自愈与流转治理中心", "治理", () => _viewModel.NavigateCommand.Execute("statusGovernance"), new[] { "僵尸机", "失联", "沉睡", "自愈", "报废", "闲置", "状态机", "流转", "生命周期", "建议池", "状态" });
            AddPaletteCommand("IconSettings", "跳转至：迁移 (OS Migration)", "Windows 11 升级与硬件兼容评估", "分析", () => _viewModel.NavigateCommand.Execute("osMigration"), new[] { "win11", "升级", "操作系统", "兼容", "tpm", "换系统", "重装", "迁移" });
            AddPaletteCommand("IconTransfer", "跳转至：盘活 (Reutilization)", "高价值闲置资产盘活与调拨建议", "分析", () => _viewModel.NavigateCommand.Execute("assetReutilization"), new[] { "盘活", "利旧", "调拨", "闲置", "二次利用", "转交", "借用", "二手" });
            AddPaletteCommand("IconBook", "跳转至：知识 (Knowledge Base)", "常见排障手册与技术文档", "运维", () => _viewModel.NavigateCommand.Execute("knowledgeBase"), new[] { "知识库", "手册", "文档", "sop", "排障", "教程", "怎么修", "知识" });
            AddPaletteCommand("IconTrash", "跳转至：回收站 (Recycle Bin)", "已删除资产安全恢复与清理", "管理", () => _viewModel.NavigateCommand.Execute("recycleBin"), new[] { "回收站", "删了", "误删", "恢复", "彻底删除", "回收" }, adminOnly: true);
            AddPaletteCommand("IconUsers", "跳转至：用户 (User Management)", "系统登录账号与角色权限管理", "管理", () => _viewModel.NavigateCommand.Execute("userManagement"), new[] { "用户", "权限", "账号", "角色", "密码", "管理员" }, adminOnly: true);

            // 2. 常用操作与批处理
            AddPaletteCommand("IconPlus", "新增设备 (Ctrl+N)", "手动登记一台新计算终端或网络设备", "常用操作", () => _viewModel.AddAssetCommand.Execute(null), new[] { "新建", "登记", "录入", "买电脑", "加资产" }, editOnly: true);
            AddPaletteCommand("IconRefresh", "刷新数据 (F5)", "从数据库重新拉取最新台账与统计指标", "常用操作", () => _viewModel.RefreshCommand.Execute(null), new[] { "刷新", "重拉", "同步" });
            AddPaletteCommand("IconUpload", "批量导入台账 (Excel/CSV)...", "从外部 Excel 或 CSV 模板导入设备清单", "数据交换", () => _viewModel.ImportCommand.Execute(null), new[] { "导入", "excel", "表格导入", "批量导入" }, adminOnly: true);
            AddPaletteCommand("IconExport", "导出当前台账 (Excel/CSV)...", "将当前视图筛选出的资产导出为本地文件", "数据交换", () => _viewModel.ExportReportCommand.Execute(null), new[] { "导出", "excel", "报表导出", "下载" });
            AddPaletteCommand("IconChart", "生成综合分析月报 (A4/PDF)...", "生成企业级 IT 资产健康度与综合分析月报", "报表", () => MenuItemAssetReport_Click(this, new RoutedEventArgs()), new[] { "月报", "分析报告", "健康度报告", "汇报", "pdf" });
            AddPaletteCommand("IconBook", "打印领用交接协议单 (A4)...", "生成具有法律效力的 A4 资产领用与归还协议单", "单据", () => MenuItemPrintHandover_Click(this, new RoutedEventArgs()), new[] { "领用单", "交接单", "签字", "协议", "a4打印", "回执" });
            AddPaletteCommand("IconDict", "批量打印资产标签 (条码/二维码)...", "调用 Code128 / 二维码连续批量打印引擎", "单据", () => MenuItemLabelPrint_Click(this, new RoutedEventArgs()), new[] { "标签", "条码", "二维码", "贴纸", "打印标签" });
            AddPaletteCommand("IconSettings", "登记硬件扩容/配件加装...", "电脑内存、硬盘等配件扩容与基线联动更新", "维护", () => MenuItemHardwareUpgrade_Click(this, new RoutedEventArgs()), new[] { "慢", "卡顿", "电脑卡", "加内存", "扩容", "换固态", "加硬盘", "升级配置" }, editOnly: true);
            AddPaletteCommand("IconSearch", "全网主机序列号查重排查...", "检测全网是否存在重复登记或序列号冲突资产", "检测", () => _viewModel.ShowDuplicateSerialsCommand.Execute(null), new[] { "查重", "重复", "冲突", "序列号冲突", "相同sn" });
            AddPaletteCommand("IconTable", "自定义表格显示列...", "按业务需求定制显示列、列序与冻结列", "个性化", () => MenuItemColumnConfig_Click(this, new RoutedEventArgs()), new[] { "列设置", "冻结列", "隐藏列", "表头" });
            AddPaletteCommand("IconSettings", "切换应用外观 (深色 / 浅色模式)", "在浅色和深色高对比度主题之间快速切换", "个性化", () => ToggleThemeMode(), new[] { "深色", "暗色", "浅色", "黑色", "白色", "夜间", "护眼", "主题" });
            AddPaletteCommand("IconPulse", "导出自愈诊断包 (Ctrl+Shift+D)", "一键打包系统环境、日志与 SQL 连通健康指标以供排障", "维护", () => ExportDiagnosticReport(), new[] { "诊断", "日志", "排障", "故障分析", "自愈", "系统体检", "报错" });
        }

        private async void ExportDiagnosticReport()
        {
            try
            {
                var (dbOk, dbMsg) = await SqlHelper.TestConnectionAsync(SqlHelper.ConnectionString, timeoutSeconds: 3);
                string dbStatus = dbOk ? "SQL Server 正常响应" : $"SQL Server 不可达 ({dbMsg})";
                string? zip = await Task.Run(() => AppLogger.ExportDiagnosticPackage(null, dbStatus));
                if (!string.IsNullOrEmpty(zip))
                {
                    bool copied = false;
                    try
                    {
                        Clipboard.SetText(zip);
                        copied = true;
                    }
                    catch { /* 远程桌面或剪贴板占用时静默降级 */ }

                    string clipTip = copied ? "\n\n已自动将路径复制到剪贴板，可直接发送给技术支持或 DBA 排查。" : "";
                    MessageBox.Show($"运维自愈诊断包已成功生成：\n{zip}{clipTip}", "诊断包生成成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("MainWindow.ExportDiagnosticReport", ex);
                MessageBox.Show("生成诊断包失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ToggleThemeMode()
        {
            if (rbThemeLight == null || rbThemeDark == null) return;
            if (rbThemeDark.IsChecked == true)
            {
                rbThemeLight.IsChecked = true;
            }
            else
            {
                rbThemeDark.IsChecked = true;
            }
        }

        public bool IsCommandPaletteVisible => gridCommandPalette != null && gridCommandPalette.Visibility == Visibility.Visible;
        public int AssetGridFrozenColumnCount => DgvAssets?.FrozenColumnCount ?? 0;

        public void ShowCommandPalette()
        {
            if (gridCommandPalette == null) return;
            gridCommandPalette.Visibility = Visibility.Visible;
            txtPaletteSearch.Text = string.Empty;
            FilterPaletteCommands(string.Empty);
            txtPaletteSearch.Focus();
        }

        public void HideCommandPalette()
        {
            if (gridCommandPalette == null) return;
            gridCommandPalette.Visibility = Visibility.Collapsed;
        }

        private void FilterPaletteCommands(string query)
        {
            if (lstPaletteCommands == null) return;
            string q = (query ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(q))
            {
                foreach (var cmd in _allPaletteCommands)
                {
                    cmd.IsAiIntentMatch = false;
                    cmd.AiIntentReason = string.Empty;
                }
                lstPaletteCommands.ItemsSource = _allPaletteCommands;
            }
            else
            {
                var matches = new List<PaletteCommandItem>();
                foreach (var cmd in _allPaletteCommands)
                {
                    bool directMatch = cmd.Title.ToLowerInvariant().Contains(q) ||
                                       cmd.Description.ToLowerInvariant().Contains(q) ||
                                       cmd.Category.ToLowerInvariant().Contains(q);

                    bool intentMatch = false;
                    string intentReason = string.Empty;

                    if (!directMatch && cmd.Synonyms != null && cmd.Synonyms.Length > 0)
                    {
                        foreach (var syn in cmd.Synonyms)
                        {
                            if (q.Contains(syn) || syn.Contains(q))
                            {
                                intentMatch = true;
                                intentReason = $"关联关键词「{syn}」";
                                break;
                            }
                        }
                    }

                    if (directMatch || intentMatch)
                    {
                        cmd.IsAiIntentMatch = intentMatch;
                        cmd.AiIntentReason = intentReason;
                        matches.Add(cmd);
                    }
                }

                // AI 意图命中项或完全匹配项智能排序
                var sorted = matches.OrderByDescending(c => c.IsAiIntentMatch).ThenBy(c => c.Category).ToList();
                lstPaletteCommands.ItemsSource = sorted;
            }
            if (lstPaletteCommands.Items.Count > 0)
            {
                lstPaletteCommands.SelectedIndex = 0;
            }
        }

        private void ExecuteSelectedPaletteCommand()
        {
            if (lstPaletteCommands.SelectedItem is PaletteCommandItem item)
            {
                HideCommandPalette();
                item.Action?.Invoke();
            }
        }

        private void BtnOpenCommandPalette_Click(object sender, RoutedEventArgs e)
        {
            ShowCommandPalette();
        }

        private void GridCommandPalette_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource == gridCommandPalette)
            {
                HideCommandPalette();
            }
        }

        private void PaletteCard_MouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
        }

        private void TxtPaletteSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            FilterPaletteCommands(txtPaletteSearch.Text);
        }

        private void TxtPaletteSearch_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                HideCommandPalette();
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                if (lstPaletteCommands.SelectedIndex < lstPaletteCommands.Items.Count - 1)
                {
                    lstPaletteCommands.SelectedIndex++;
                    lstPaletteCommands.ScrollIntoView(lstPaletteCommands.SelectedItem);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                if (lstPaletteCommands.SelectedIndex > 0)
                {
                    lstPaletteCommands.SelectedIndex--;
                    lstPaletteCommands.ScrollIntoView(lstPaletteCommands.SelectedItem);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                ExecuteSelectedPaletteCommand();
                e.Handled = true;
            }
        }

        private void LstPaletteCommands_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            ExecuteSelectedPaletteCommand();
        }

        private void DgvAssets_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Space)
            {
                if (DgvAssets.SelectedItem is Asset)
                {
                    _viewModel.ToggleDrawerCommand.Execute(null);
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Enter)
            {
                if (DgvAssets.SelectedItem is Asset)
                {
                    _viewModel.OpenDrawerCommand.Execute(null);
                    e.Handled = true;
                }
            }
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);

            // 1. Ctrl+Shift+P / Ctrl+P: 命令面板 (当未选定资产时)
            if (e.Key == Key.P && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == (ModifierKeys.Control | ModifierKeys.Shift))
            {
                ShowCommandPalette();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.P && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && _viewModel.SelectedAsset == null)
            {
                // 当没有选中具体资产执行标签打印时，Ctrl+P 直接呼出命令面板（符合现代编辑器直觉）
                ShowCommandPalette();
                e.Handled = true;
                return;
            }

            // 2. F5 或 Ctrl+R: 全局快速刷新当前数据
            if (e.Key == Key.F5 || (e.Key == Key.R && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control))
            {
                if (_viewModel.RefreshCommand.CanExecute(null))
                {
                    _viewModel.RefreshCommand.Execute(null);
                    e.Handled = true;
                    return;
                }
            }

            // 3. Ctrl+F: 快速定位聚焦台账全局搜索栏（仅台账页生效，避免劫持嵌入式子工作台搜索）
            if (e.Key == Key.F && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && _viewModel.IsLedgerActive)
            {
                _viewModel.FocusSearchCommand.Execute(null);
                e.Handled = true;
                return;
            }

            // 4. Ctrl+E: 快速编辑当前选中资产（仅台账页生效）
            if (e.Key == Key.E && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && _viewModel.IsLedgerActive)
            {
                if (_viewModel.SelectedAsset != null && _viewModel.EditAssetCommand.CanExecute(_viewModel.SelectedAsset))
                {
                    _viewModel.EditAssetCommand.Execute(_viewModel.SelectedAsset);
                    e.Handled = true;
                    return;
                }
            }

            // 5. Esc 键全局智能层级回退：优先关闭命令面板 -> 抽屉 -> 清空搜索词
            if (e.Key == Key.Escape)
            {
                if (gridCommandPalette != null && gridCommandPalette.Visibility == Visibility.Visible)
                {
                    HideCommandPalette();
                    e.Handled = true;
                    return;
                }
                if (_viewModel.IsDrawerOpen)
                {
                    _viewModel.CloseDrawerCommand.Execute(null);
                    e.Handled = true;
                    return;
                }
                if (_viewModel.IsLedgerActive && !string.IsNullOrEmpty(_viewModel.SearchText))
                {
                    _viewModel.SearchText = string.Empty;
                    e.Handled = true;
                    return;
                }
            }

            // 6. 斜杠 "/" 键无障碍快速搜索（仅台账页、无修饰键且焦点不在任意输入控件时触发）
            if (e.Key == Key.Oem2 && Keyboard.Modifiers == ModifierKeys.None && _viewModel.IsLedgerActive &&
                Keyboard.FocusedElement is not (TextBox or PasswordBox or RichTextBox or ComboBox))
            {
                _viewModel.FocusSearchCommand.Execute(null);
                e.Handled = true;
                return;
            }

            // 7. Ctrl+Shift+D: 一键生成运维自愈诊断包并复制路径至剪贴板
            if (e.Key == Key.D && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == (ModifierKeys.Control | ModifierKeys.Shift))
            {
                ExportDiagnosticReport();
                e.Handled = true;
                return;
            }
        }

        #endregion
    }

    public class PaletteCommandItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Icon { get; set; } = string.Empty;
        public Geometry? IconGeometry { get; set; }
        public Action? Action { get; set; }
        public string[] Synonyms { get; set; } = Array.Empty<string>();

        private bool _isAiIntentMatch;
        public bool IsAiIntentMatch
        {
            get => _isAiIntentMatch;
            set
            {
                if (_isAiIntentMatch == value) return;
                _isAiIntentMatch = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsAiIntentMatch)));
            }
        }

        private string _aiIntentReason = string.Empty;
        public string AiIntentReason
        {
            get => _aiIntentReason;
            set
            {
                if (_aiIntentReason == value) return;
                _aiIntentReason = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AiIntentReason)));
            }
        }
    }
}
