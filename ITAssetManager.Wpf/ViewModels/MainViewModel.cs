using ITAssetManager.Wpf.Services;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf.ViewModels
{
    /// <summary>
    /// 主界面 ViewModel（MVVM 化）：
    /// - KPI 卡片：绑定 + INotifyPropertyChanged 自动刷新
    /// - 多维筛选/模糊搜索：SelectedItem / Text 双向绑定，变化即重载
    /// - 资产表格：ObservableCollection<Asset> + SelectedItem
    /// - 右键菜单/侧边导航/工具栏：全部 RelayCommand
    /// - 权限：IsAdmin 驱动管理功能的显隐
    /// </summary>
    public partial class MainViewModel : ObservableObject, IDisposable
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly SoftwareRepository _softwareRepository = new();
        private readonly UsbRepository _usbRepository = new();

        /// <summary>加载版本号：防止快速切换筛选时旧查询结果覆盖新结果</summary>
        private int _loadVersion;
        private CancellationTokenSource? _queryCts;

        /// <summary>筛选项初始化期间抑制重复加载</summary>
        private bool _suppressFilterLoad;

        // ==================== SPA 现代化工作台路由 ====================

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsLedgerActive))]
        private string _currentModuleTag = "ledger";

        [ObservableProperty]
        private string _currentModuleTitle = "终端";

        [ObservableProperty]
        private string _currentModuleSubtitle = string.Empty;

        [ObservableProperty]
        private string _currentModuleIcon = "IconLedger";

        public bool IsLedgerActive => CurrentModuleTag == "ledger";

        private readonly Stack<string> _navigationBackStack = new();
        private readonly Stack<string> _navigationForwardStack = new();
        private bool _isNavigatingHistory = false;

        [ObservableProperty]
        private bool _canGoBack;

        [ObservableProperty]
        private bool _canGoForward;

        /// <summary>请求切换 SPA 工作台视图事件（通知 MainWindow 挂载对应工作台）</summary>
        public event Action<string>? RequestNavigateView;

        private bool _disposed;
        private bool _isLoadingLogs;

        public MainViewModel()
        {
            AppNavigation.RequestNavigateWorkbench += OnAppRequestNavigateWorkbench;
            AppNavigation.RequestDrillDown += OnAppRequestDrillDown;

            var s = SidebarSettingsStore.Load();
            isCompactDensity = s.CompactGrid;

            // 全局后台长耗时任务中心事件订阅（使用具名委托，Dispose 时精确退订消除静态事件内存泄漏）
            GlobalTaskCenter.Instance.OnProgress += OnGlobalTaskProgress;
            GlobalTaskCenter.Instance.OnCompleted += OnGlobalTaskCompleted;

            InitTopicOptions();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            AppNavigation.RequestNavigateWorkbench -= OnAppRequestNavigateWorkbench;
            AppNavigation.RequestDrillDown -= OnAppRequestDrillDown;
            GlobalTaskCenter.Instance.OnProgress -= OnGlobalTaskProgress;
            GlobalTaskCenter.Instance.OnCompleted -= OnGlobalTaskCompleted;

            var q = System.Threading.Interlocked.Exchange(ref _queryCts, null);
            try { q?.Cancel(); } catch { }
            q?.Dispose();

            var d = System.Threading.Interlocked.Exchange(ref _drawerLoadCts, null);
            try { d?.Cancel(); } catch { }
            d?.Dispose();

            var s = System.Threading.Interlocked.Exchange(ref _searchDebounceCts, null);
            try { s?.Cancel(); } catch { }
            s?.Dispose();
        }

        private void OnAppRequestNavigateWorkbench(string tag, string? keyword)
        {
            if (_disposed) return;
            if (tag == "ledger")
            {
                CurrentModuleTag = "ledger";
                CurrentModuleTitle = "终端";
                RequestNavigateView?.Invoke("ledger");
                if (!string.IsNullOrWhiteSpace(keyword))
                {
                    SearchText = keyword.Trim();
                }
            }
            else
            {
                SwitchToWorkbench(tag);
                if (tag == "workOrders" && !string.IsNullOrWhiteSpace(keyword) &&
                    WorkbenchHost.TryGetCachedWindow("workOrders", out var woWin) &&
                    woWin is WorkOrderWorkbenchWindow woWorkbench)
                {
                    _ = woWorkbench.ApplyFilterKeywordAsync(keyword);
                }
            }
        }

        private void OnAppRequestDrillDown(string dimension, string value)
        {
            if (_disposed) return;
            // 若请求直接切换至其他工作台
            if (dimension == "workbench")
            {
                SwitchToWorkbench(value);
                return;
            }

            // 切回主台账视图
            CurrentModuleTag = "ledger";
            CurrentModuleTitle = "终端";
            RequestNavigateView?.Invoke("ledger");

            // 批量改筛选期间抑制联动，消除单次下钻触发 5~7 次并发 SQL 查询风暴
            _suppressFilterLoad = true;
            try
            {
                // 每次下钻先清空前次残留条件，避免跨维度叠加导致结果为空
                SelectedTopicFilter = "all";
                SelectedStatus = "全部状态";
                SelectedDept = "全部部门";
                SelectedType = "全部类型";
                SelectedSite = string.IsNullOrWhiteSpace(CurrentUser.ScopedSite) ? "全部厂区" : CurrentUser.ScopedSite!;
                SearchText = string.Empty;

                if (!string.IsNullOrEmpty(value) && value != "全部")
                {
                    switch (dimension)
                    {
                        case "topic":
                            SelectedTopicFilter = value;
                            break;
                        case "状态":
                            if (value != "未登记状态") SelectedStatus = value;
                            break;
                        case "部门":
                            if (value != "未分配") SelectedDept = value;
                            break;
                        case "类型":
                            if (value != "未分类") SelectedType = value;
                            break;
                        case "厂区":
                            if (value != "未分配" && string.IsNullOrWhiteSpace(CurrentUser.ScopedSite))
                                SelectedSite = value;
                            break;
                        case "役龄":
                            if (value.Contains(">5年") || value.Contains("超期"))
                                SelectedTopicFilter = "overdue_age";
                            break;
                        case "系统":
                            if (value.Contains("11")) SelectedTopicFilter = "win11";
                            else if (value.Contains("10")) SelectedTopicFilter = "win10";
                            else if (value.Contains("7") || value.Contains("停更")) SelectedTopicFilter = "legacy_os";
                            else if (!value.Contains("未登记") && !value.Contains("其他")) SearchText = value;
                            break;
                        case "保修":
                            if (value.Contains("临期")) SearchText = "临期";
                            else if (value.Contains("脱保") || value.Contains("过保")) SearchText = "过保";
                            break;
                        case "价值":
                            // 仅在点击明确专题时走 high_value_idle，避免把所有高净值在用设备误筛为空
                            if (string.Equals(value, "high_value_idle", StringComparison.OrdinalIgnoreCase))
                                SelectedTopicFilter = "high_value_idle";
                            break;
                        case "品牌":
                        case "内存":
                        case "硬盘":
                        case "纳管":
                        case "search":
                        case "搜索":
                            if (!value.Contains("未登记") && !value.Contains("其他"))
                            {
                                string kw = value;
                                int parenIdx = kw.IndexOf('(');
                                if (parenIdx > 0) kw = kw.Substring(0, parenIdx).Trim();
                                SearchText = kw;
                            }
                            break;
                    }
                }
                CurrentPage = 0;
            }
            finally
            {
                _suppressFilterLoad = false;
            }
            OnFilterChanged();
        }

        private void OnGlobalTaskProgress(GlobalTaskProgressInfo info)
        {
            if (_disposed) return;
            System.Windows.Application.Current?.Dispatcher.InvokeAsync(() =>
            {
                if (_disposed) return;
                HasActiveBackgroundTask = info.IsRunning && info.Current < info.Total;
                ActiveBackgroundTaskText = $"{info.TaskName}: {info.Current}/{info.Total} ({info.ProgressPercent}%)";
                ActiveBackgroundTaskProgress = info.ProgressPercent;
                if (!string.IsNullOrEmpty(info.TargetWorkbench))
                {
                    ActiveTaskWorkbench = info.TargetWorkbench;
                }
            });
        }

        private void OnGlobalTaskCompleted(GlobalTaskCompletedInfo info)
        {
            if (_disposed) return;
            System.Windows.Application.Current?.Dispatcher.InvokeAsync(() =>
            {
                if (_disposed) return;
                HasActiveBackgroundTask = false;
                ActiveBackgroundTaskProgress = 100;
                StatusText = $"[任务完成] {info.TaskName}: {info.Summary}";
            });
        }

        // ==================== 全局后台长耗时任务中心 ====================

        [ObservableProperty]
        private bool hasActiveBackgroundTask;

        [ObservableProperty]
        private string activeBackgroundTaskText = string.Empty;

        [ObservableProperty]
        private double activeBackgroundTaskProgress;

        [ObservableProperty]
        private string activeTaskWorkbench = "discovery";

        [RelayCommand]
        private void JumpToActiveTask()
        {
            if (!string.IsNullOrEmpty(ActiveTaskWorkbench))
            {
                SwitchToWorkbench(ActiveTaskWorkbench);
            }
        }

        // ==================== 表格数据密度切换 ====================

        /// <summary>表格数据密度：是否为紧凑模式（28px 行高）</summary>
        [ObservableProperty]
        private bool isCompactDensity;

        /// <summary>动态行高：紧凑模式 28px，标准模式 36px</summary>
        public double GridRowHeight => IsCompactDensity ? 28 : 36;

        /// <summary>表格密度显示文案</summary>
        public string DensityText => IsCompactDensity ? "紧凑 (28px)" : "标准 (36px)";

        partial void OnIsCompactDensityChanged(bool value)
        {
            OnPropertyChanged(nameof(GridRowHeight));
            OnPropertyChanged(nameof(DensityText));
            var settings = SidebarSettingsStore.Load();
            settings.CompactGrid = value;
            SidebarSettingsStore.Save(settings);
        }

        [RelayCommand]
        private void ToggleDensity()
        {
            IsCompactDensity = !IsCompactDensity;
        }

        // ==================== 动感加载状态 / 进度条 ====================

        [ObservableProperty]
        private bool isLoading;

        [ObservableProperty]
        private double loadingProgress;

        [ObservableProperty]
        private string loadingMessage = string.Empty;

        [ObservableProperty]
        private bool isDeterminateProgress;

        /// <summary>
        /// 便捷设置加载状态与动态提示信息
        /// </summary>
        public void SetLoading(bool loading, string message = "", double progress = 0, bool isDeterminate = false)
        {
            IsLoading = loading;
            LoadingMessage = message;
            LoadingProgress = progress;
            IsDeterminateProgress = isDeterminate;
        }

        // ==================== KPI ====================

        [ObservableProperty]
        private string total = "-";

        [ObservableProperty]
        private string inUseCount = "-";

        [ObservableProperty]
        private string inStockCount = "-";

        [ObservableProperty]
        private string spareCount = "-";

        [ObservableProperty]
        private string inStockSpareCount = "-";

        [ObservableProperty]
        private string retiredCount = "-";

        [ObservableProperty]
        private string suspiciousCount = "-";

        // ==================== 筛选 ====================

        [ObservableProperty]
        private string[] siteOptions = System.Array.Empty<string>();

        [ObservableProperty]
        private string[] deptOptions = System.Array.Empty<string>();

        [ObservableProperty]
        private string[] typeOptions = System.Array.Empty<string>();

        [ObservableProperty]
        private string[] statusOptions = System.Array.Empty<string>();

        [ObservableProperty]
        private string selectedSite = "全部厂区";

        [ObservableProperty]
        private string selectedDept = "全部部门";

        [ObservableProperty]
        private string selectedType = "全部类型";

        [ObservableProperty]
        private string selectedStatus = "全部状态";

        [ObservableProperty]
        private string searchText = "";

        [ObservableProperty]
        private bool onlySuspicious;

        /// <summary>是否包含已报废设备（默认不勾选，与 WinForms 版一致：默认隐藏报废资产）</summary>
        [ObservableProperty]
        private bool showRetired;

        /// <summary>当前台账情境化视图模式（控制表格列自适应显示）</summary>
        [ObservableProperty]
        private LedgerViewMode currentViewMode = LedgerViewMode.All;

        // ==================== 2026 多模态展现模式 (Table / Board / Card) ====================
        /// <summary>多模态视图模式：table (密集表格), board (状态流转看板), card (画册卡片网格)</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsTableDisplayMode))]
        [NotifyPropertyChangedFor(nameof(IsBoardDisplayMode))]
        [NotifyPropertyChangedFor(nameof(IsCardDisplayMode))]
        private string ledgerDisplayMode = "table";

        public bool IsTableDisplayMode => LedgerDisplayMode == "table";
        public bool IsBoardDisplayMode => LedgerDisplayMode == "board";
        public bool IsCardDisplayMode => LedgerDisplayMode == "card";

        public IEnumerable<Asset> BoardInUseAssets => Assets.Where(a => a.Status == "在用" || a.Status == "在使用" || a.Status == "In Use");
        public IEnumerable<Asset> BoardSpareAssets => Assets.Where(a => a.Status == "闲置" || a.Status == "备用" || a.Status == "In Stock" || a.Status == "Spare");
        public IEnumerable<Asset> BoardAlertAssets => Assets.Where(IsBoardAlertAsset);
        public IEnumerable<Asset> BoardRetiredAssets => Assets.Where(a => a.Status == "报废" || a.Status == "Retired");

        public int BoardInUseCount => BoardInUseAssets.Count();
        public int BoardSpareCount => BoardSpareAssets.Count();
        public int BoardAlertCount => BoardAlertAssets.Count();
        public int BoardRetiredCount => BoardRetiredAssets.Count();

        /// <summary>
        /// 看板「巡检异常」列判定：仅纳入维修中、借出、硬件基线完整性异常或真实采集比对异常资产，
        /// 严禁把正常的“与台账一致”或普通巡检备注误归入异常列。
        /// </summary>
        public static bool IsBoardAlertAsset(Asset? a)
        {
            if (a == null) return false;
            if (a.Status == "维修中" || a.Status == "借出" ||
                string.Equals(a.Status, "Repairing", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a.Status, "Borrowed", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (a.HasHardwareIntegrityIssue) return true;

            string cmp = (a.DiscoveryCompare ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(cmp)) return false;
            if (cmp.Contains("一致", StringComparison.OrdinalIgnoreCase) &&
                !cmp.Contains("不一致", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return cmp.Contains("疑似", StringComparison.OrdinalIgnoreCase) ||
                   cmp.Contains("换机", StringComparison.OrdinalIgnoreCase) ||
                   cmp.Contains("新机", StringComparison.OrdinalIgnoreCase) ||
                   cmp.Contains("新资产", StringComparison.OrdinalIgnoreCase) ||
                   cmp.Contains("配置变化", StringComparison.OrdinalIgnoreCase) ||
                   cmp.Contains("变更", StringComparison.OrdinalIgnoreCase) ||
                   cmp.Contains("不一致", StringComparison.OrdinalIgnoreCase) ||
                   cmp.Contains("失败", StringComparison.OrdinalIgnoreCase) ||
                   cmp.Contains("私拆", StringComparison.OrdinalIgnoreCase) ||
                   cmp.Contains("调包", StringComparison.OrdinalIgnoreCase) ||
                   cmp.Contains("异常", StringComparison.OrdinalIgnoreCase) ||
                   cmp.Contains("差异", StringComparison.OrdinalIgnoreCase);
        }

        private void NotifyBoardPropertiesChanged()
        {
            OnPropertyChanged(nameof(BoardInUseAssets));
            OnPropertyChanged(nameof(BoardSpareAssets));
            OnPropertyChanged(nameof(BoardAlertAssets));
            OnPropertyChanged(nameof(BoardRetiredAssets));
            OnPropertyChanged(nameof(BoardInUseCount));
            OnPropertyChanged(nameof(BoardSpareCount));
            OnPropertyChanged(nameof(BoardAlertCount));
            OnPropertyChanged(nameof(BoardRetiredCount));
        }

        [RelayCommand]
        public void SwitchDisplayMode(string? mode)
        {
            if (string.IsNullOrWhiteSpace(mode)) mode = "table";
            LedgerDisplayMode = mode.ToLowerInvariant();
            if (IsBoardDisplayMode)
            {
                NotifyBoardPropertiesChanged();
            }
        }

        // ==================== 专题快捷筛选 ====================
        /// <summary>终端台账专题切片选项列表（驱动下拉菜单）</summary>
        public ObservableCollection<TopicFilterItem> TopicOptions { get; } = new();

        [ObservableProperty]
        private TopicFilterItem? selectedTopicOption;

        partial void OnSelectedTopicOptionChanged(TopicFilterItem? value)
        {
            if (value != null && value.Key != SelectedTopicFilter)
            {
                SelectTopic(value.Key);
            }
        }

        /// <summary>当前选中的专题快捷筛选（all / win10 / win11 / incompatible / legacy_os / high_value_idle / overdue_age / depreciated）</summary>
        [ObservableProperty]
        private string selectedTopicFilter = "all";

        partial void OnSelectedTopicFilterChanged(string value)
        {
            var match = TopicOptions.FirstOrDefault(t => t.Key == value);
            if (match != null && SelectedTopicOption != match)
            {
                SelectedTopicOption = match;
            }
        }

        [ObservableProperty]
        private int topicCountAll;

        [ObservableProperty]
        private int topicCountWin10;

        [ObservableProperty]
        private int topicCountWin11;

        [ObservableProperty]
        private int topicCountIncompatible;

        [ObservableProperty]
        private int topicCountLegacyOs;

        [ObservableProperty]
        private int topicCountHighValueIdle;

        [ObservableProperty]
        private int topicCountOverdueAge;

        [ObservableProperty]
        private int topicCountDepreciated;

        [ObservableProperty]
        private int topicCountOfficeZombie;

        [ObservableProperty]
        private int topicCountAirGapped;

        public bool IsTopicAll => SelectedTopicFilter == "all";
        public bool IsTopicWin10 => SelectedTopicFilter == "win10";
        public bool IsTopicWin11 => SelectedTopicFilter == "win11";
        public bool IsTopicIncompatible => SelectedTopicFilter == "incompatible";
        public bool IsTopicLegacyOs => SelectedTopicFilter == "legacy_os";
        public bool IsTopicHighValueIdle => SelectedTopicFilter == "high_value_idle";
        public bool IsTopicOverdueAge => SelectedTopicFilter == "overdue_age";
        public bool IsTopicDepreciated => SelectedTopicFilter == "depreciated";
        public bool IsTopicOfficeZombie => SelectedTopicFilter == "office_zombie";
        public bool IsTopicAirGapped => SelectedTopicFilter == "air_gapped";

        // ==================== 表格 ====================

        public ObservableRangeCollection<Asset> Assets { get; } = new();

        /// <summary>
        /// 表格当前选中行；变化时刷新所有“需选中设备”入口的可用状态（工具栏/侧边栏/右键菜单置灰或点亮），
        /// 并驱动筛选栏 ↔ 选中项上下文命令栏的切换（HasSelection）。
        /// </summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasSelection))]
        [NotifyPropertyChangedFor(nameof(ShowSelectionBar))]
        [NotifyPropertyChangedFor(nameof(ShowBatchBar))]
        [NotifyCanExecuteChangedFor(nameof(NavigateCommand))]
        [NotifyCanExecuteChangedFor(nameof(EditAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(CopyAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(CopyIpCommand))]
        [NotifyCanExecuteChangedFor(nameof(PingAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(ShowLogHistoryCommand))]
        [NotifyCanExecuteChangedFor(nameof(TransferAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(ShowQrCodeCommand))]
        [NotifyCanExecuteChangedFor(nameof(RetireAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(ReportWorkOrderCommand))]
        [NotifyCanExecuteChangedFor(nameof(OpenRelationCommand))]
        [NotifyCanExecuteChangedFor(nameof(SyncDiscoveryCommand))]
        [NotifyPropertyChangedFor(nameof(HasSelectionOrMulti))]
        [NotifyCanExecuteChangedFor(nameof(BatchSetAirGappedCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchSetOfficeOnlineCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchMarkAuditedCommand))]
        [NotifyCanExecuteChangedFor(nameof(QuickDeprovisionCommand))]
        private Asset? selectedAsset;

        /// <summary>是否已选中资产：true 时筛选栏下方出现选中项操作栏</summary>
        public bool HasSelection => SelectedAsset != null;

        // ==================== 台账分页 ====================

        /// <summary>每页显示条数选项</summary>
        public int[] PageSizeOptions { get; } = new[] { 25, 50, 100, 200, 500 };

        /// <summary>当前选中的每页条数（支持 25/50/100/200/500 自由切换）</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPrevPage))]
        [NotifyPropertyChangedFor(nameof(HasNextPage))]
        [NotifyPropertyChangedFor(nameof(TotalPages))]
        [NotifyPropertyChangedFor(nameof(PageInfo))]
        [NotifyCanExecuteChangedFor(nameof(PrevPageCommand))]
        [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
        private int selectedPageSize = 200;

        partial void OnSelectedPageSizeChanged(int value)
        {
            CurrentPage = 0;
            _ = LoadAssetsAsync();
        }

        /// <summary>当前页码（0 起）</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPrevPage))]
        [NotifyPropertyChangedFor(nameof(HasNextPage))]
        [NotifyPropertyChangedFor(nameof(TotalPages))]
        [NotifyPropertyChangedFor(nameof(PageInfo))]
        [NotifyCanExecuteChangedFor(nameof(PrevPageCommand))]
        [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
        private int currentPage;

        /// <summary>当前筛选下的资产总条数（来自 COUNT 查询，供分页与状态栏）</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPrevPage))]
        [NotifyPropertyChangedFor(nameof(HasNextPage))]
        [NotifyPropertyChangedFor(nameof(TotalPages))]
        [NotifyPropertyChangedFor(nameof(PageInfo))]
        [NotifyCanExecuteChangedFor(nameof(PrevPageCommand))]
        [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
        private int totalCount;

        /// <summary>总页数</summary>
        public int TotalPages => TotalCount == 0 ? 1 : Math.Max(1, (TotalCount + SelectedPageSize - 1) / SelectedPageSize);

        public bool HasPrevPage => CurrentPage > 0;

        public bool HasNextPage => (CurrentPage + 1) * SelectedPageSize < TotalCount;

        public string PageInfo => TotalCount == 0 ? "0 条记录" : $"第 {CurrentPage + 1} / {TotalPages} 页 · 共 {TotalCount} 条";

        /// <summary>跳转目标页输入（1 起）</summary>
        [ObservableProperty]
        private string targetPageInput = "1";

        [RelayCommand]
        private void JumpPage()
        {
            if (int.TryParse(TargetPageInput.Trim(), out int target) && target >= 1)
            {
                int targetZeroBased = Math.Clamp(target - 1, 0, TotalPages - 1);
                if (targetZeroBased != CurrentPage)
                {
                    CurrentPage = targetZeroBased;
                    _ = LoadAssetsAsync();
                    return;
                }
            }
            TargetPageInput = (CurrentPage + 1).ToString();
        }

        // ==================== 台账排序（服务端排序，白名单列名见 AssetRepository.SortableColumns） ====================

        /// <summary>当前排序列（物理列名，空 = 默认按资产编号）</summary>
        [ObservableProperty]
        private string? sortColumn;

        /// <summary>当前排序方向（true = 升序）</summary>
        [ObservableProperty]
        private bool sortAscending = true;

        /// <summary>
        /// 表格列头排序入口：由 DataGrid.Sorting 事件调用（已拦截默认客户端排序）。
        /// 统一的三态状态机（单一事实来源，前端箭头由 View 依据此处状态同步）：
        ///   - 点击同一列：升序 -> 降序 -> 取消(默认排序) -> 升序 … 循环；
        ///   - 点击新列：清除前一列排序状态，新列默认升序。
        /// 切换排序会重置到第 1 页，但保留全部筛选/搜索/KPI 条件。
        /// </summary>
        public void SetSort(string sortColumn)
        {
            if (string.IsNullOrWhiteSpace(sortColumn)) return;

            if (string.Equals(SortColumn, sortColumn, StringComparison.OrdinalIgnoreCase))
            {
                // 同列循环：升序 -> 降序 -> 取消（回退默认主键排序）
                if (!SortAscending)
                    SortColumn = null;      // 降序后再点 -> None（默认排序兜底）
                else
                    SortAscending = false;  // 升序 -> 降序
            }
            else
            {
                // 新列：清除上一列状态，默认升序
                SortColumn = sortColumn;
                SortAscending = true;
            }

            CurrentPage = 0; // 排序后回到首页，避免停留在旧次序的页码
            _ = LoadAssetsAsync();
        }

        [RelayCommand(CanExecute = nameof(HasPrevPage))]
        private void PrevPage()
        {
            if (CurrentPage <= 0) return;
            CurrentPage--;
            TargetPageInput = (CurrentPage + 1).ToString();
            _ = LoadAssetsAsync();
        }

        [RelayCommand(CanExecute = nameof(HasNextPage))]
        private void NextPage()
        {
            CurrentPage++;
            TargetPageInput = (CurrentPage + 1).ToString();
            _ = LoadAssetsAsync();
        }

        // ==================== 布局 / 抽屉 ====================

        /// <summary>侧边栏是否折叠（220px ↔ 64px）</summary>
        [ObservableProperty]
        private bool isSidebarCollapsed;

        /// <summary>详情抽屉是否打开</summary>
        [ObservableProperty]
        private bool isDrawerOpen;

        partial void OnIsDrawerOpenChanged(bool value)
        {
            UpdateCanNavigateState();
            if (value && SelectedAsset != null)
            {
                TriggerDrawerDataLoad(SelectedAsset);
            }
        }

        /// <summary>抽屉字段分组：基本信息 / 硬件配置 / 网络与采购</summary>
        public ObservableCollection<FieldItem> DetailsBasic { get; } = new();
        public ObservableCollection<FieldItem> DetailsHardware { get; } = new();
        public ObservableCollection<FieldItem> DetailsNetwork { get; } = new();

        /// <summary>抽屉内变更履历（分页加载，每页 8 条）</summary>
        public ObservableCollection<LogEntryInfo> SelectedLogs { get; } = new();

        /// <summary>抽屉已装软件清单（完整集合）</summary>
        public List<SoftwareInfo> SelectedSoftwareRaw { get; } = new();

        /// <summary>抽屉过滤后的已装软件清单（绑定到抽屉列表）</summary>
        public ObservableCollection<SoftwareInfo> FilteredSoftware { get; } = new();

        /// <summary>软件抽屉过滤关键字（即时搜索）</summary>
        [ObservableProperty]
        private string softwareFilterText = string.Empty;

        /// <summary>抽屉软件 Tab 标题（包含计数，如“软件 (18)”）</summary>
        [ObservableProperty]
        private string softwareTabHeader = "软件";

        /// <summary>当前选中资产是否命中违规/黑名单软件</summary>
        [ObservableProperty]
        private bool hasRiskSoftware;

        /// <summary>违规软件告警提示摘要</summary>
        [ObservableProperty]
        private string riskSoftwareSummary = string.Empty;

        /// <summary>是否有硬件智能升级建议（如单通道、机械盘瓶颈等）</summary>
        [ObservableProperty]
        private bool hasHardwareUpgradeAdvice;

        /// <summary>硬件智能升级建议内容</summary>
        [ObservableProperty]
        private string hardwareUpgradeAdvice = string.Empty;

        /// <summary>AI 整机健康综合评分 (0~100)</summary>
        [ObservableProperty]
        private int aiHealthScore = 100;

        /// <summary>AI 健康评级称号 (如 极佳运行 / 亚健康需调优 / 高危预警)</summary>
        [ObservableProperty]
        private string aiHealthGrade = "健康运行";

        /// <summary>AI 评级主题色</summary>
        [ObservableProperty]
        private string aiHealthColor = "#10B981";

        /// <summary>AI 评级背景色（双主题自适应半透明浅底）</summary>
        [ObservableProperty]
        private string aiHealthBg = "#1810B981";

        /// <summary>AI 诊断与决策摘要</summary>
        [ObservableProperty]
        private string aiSummaryBrief = string.Empty;

        /// <summary>AI 智能诊断条目清单</summary>
        public ObservableCollection<AiAssetInsightItem> AiInsights { get; } = new();

        /// <summary>是否存在 AI 诊断洞察</summary>
        [ObservableProperty]
        private bool hasAiInsights;

        /// <summary>推荐实战运维手册条目清单</summary>
        public ObservableCollection<KnowledgeArticle> RecommendedSops { get; } = new();

        /// <summary>是否存在推荐实战手册</summary>
        [ObservableProperty]
        private bool hasRecommendedSops;

        /// <summary>履历分页大小</summary>
        private const int LogPageSize = 8;

        /// <summary>已加载的履历条数（用于 OFFSET 分页）</summary>
        private int _logOffset;

        /// <summary>是否还有更多履历可加载（“加载更多”按钮显隐）</summary>
        [ObservableProperty]
        private bool hasMoreLogs;

        /// <summary>状态分布条数据（在用/闲置/备用/报废，预置 4 项避免 XAML 绑定索引越界）</summary>
        public ObservableCollection<KpiSegment> Distribution { get; } = new()
        {
            new KpiSegment("在用", 0, 0),
            new KpiSegment("闲置", 0, 0),
            new KpiSegment("备用", 0, 0),
            new KpiSegment("报废", 0, 0)
        };

        // ==================== 多选 / 批量操作 ====================

        /// <summary>表格多选集合（由 MainWindow 的 DataGrid.SelectedItems 同步而来）</summary>
        public ObservableRangeCollection<Asset> MultiSelectedAssets { get; } = new();

        /// <summary>多选数量；>1 时切换为批量操作栏</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasMultiSelection))]
        [NotifyPropertyChangedFor(nameof(ShowSelectionBar))]
        [NotifyPropertyChangedFor(nameof(ShowBatchBar))]
        [NotifyCanExecuteChangedFor(nameof(BatchStatusCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchTransferCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchRetireCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchPrintLabelsCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchExportSelectedCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchDeleteCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchCopyIpsCommand))]
        [NotifyPropertyChangedFor(nameof(HasSelectionOrMulti))]
        [NotifyCanExecuteChangedFor(nameof(BatchSetAirGappedCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchSetOfficeOnlineCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchMarkAuditedCommand))]
        private int multiSelectedCount;

        /// <summary>是否处于多选状态（>1 台）</summary>
        public bool HasMultiSelection => MultiSelectedCount > 1;

        /// <summary>是否有单选或多选（用于批量治理操作）</summary>
        public bool HasSelectionOrMulti => HasSelection || MultiSelectedCount > 0;

        /// <summary>显示单选上下文命令栏（选中 1 台且非多选）</summary>
        public bool ShowSelectionBar => HasSelection && !HasMultiSelection;

        /// <summary>显示批量操作栏（多选 >1 台）</summary>
        public bool ShowBatchBar => HasMultiSelection;

        /// <summary>抽屉内关联资产（CMDB，随选中资产加载）</summary>
        public ObservableCollection<RelationBrief> SelectedRelations { get; } = new();

        /// <summary>
        /// 由 MainWindow 同步表格多选集合：批量更新并抑制大量 CollectionChanged 频繁触发重绘。
        /// </summary>
        public void SyncMultiSelection(System.Collections.IList items)
        {
            var list = new List<Asset>(items.Count);
            foreach (Asset a in items)
            {
                list.Add(a);
            }
            MultiSelectedAssets.ReplaceAll(list);
            MultiSelectedCount = MultiSelectedAssets.Count;
        }

        // ==================== 抽屉数据 ====================

        /// <summary>
        /// KPI 卡片点击筛选：在用 / 闲置备用 / 报废归档 / 疑似异常 / 全部。
        /// 直接改筛选状态（触发 OnFilterChanged 自动重载），并主动刷新一次兜底（重复点击同卡片时值未变也要重载）。
        /// </summary>
        [RelayCommand]
        private void KpiFilter(string? tag)
        {
            _suppressFilterLoad = true;
            try
            {
                switch (tag)
                {
                    case "inUse":
                        SelectedStatus = AssetStatus.InUse;
                        OnlySuspicious = false;
                        CurrentViewMode = LedgerViewMode.InUse;
                        break;
                    case "inStock":
                    case "inStockSpare":
                        SelectedStatus = StatusOptions.Contains("闲置 / 备用") ? "闲置 / 备用" : AssetStatus.InStock;
                        OnlySuspicious = false;
                        CurrentViewMode = LedgerViewMode.InStockSpare;
                        break;
                    case "retired":
                        ShowRetired = true;
                        SelectedStatus = AssetStatus.Retired;
                        OnlySuspicious = false;
                        CurrentViewMode = LedgerViewMode.Retired;
                        break;
                    case "suspicious":
                        SelectedStatus = "全部状态";
                        OnlySuspicious = true;
                        CurrentViewMode = LedgerViewMode.Suspicious;
                        break;
                    default: // "all"
                        SelectedStatus = "全部状态";
                        OnlySuspicious = false;
                        ShowRetired = false;
                        CurrentViewMode = LedgerViewMode.All;
                        break;
                }
            }
            finally
            {
                _suppressFilterLoad = false;
            }
            OnFilterChanged();
        }

        /// <summary>一键清空全部筛选条件（厂区/部门/类型/状态/关键字/业务专题/异常/报废）并重新加载全量台账</summary>
        [RelayCommand]
        private void ResetAllFilters()
        {
            _suppressFilterLoad = true;
            try
            {
                SelectedSite = !string.IsNullOrWhiteSpace(CurrentUser.ScopedSite) ? CurrentUser.ScopedSite! : "全部厂区";
                SelectedDept = "全部部门";
                SelectedType = "全部类型";
                SelectedStatus = "全部状态";
                SearchText = string.Empty;
                SelectedTopicFilter = "all";
                OnlySuspicious = false;
                ShowRetired = false;
                CurrentViewMode = LedgerViewMode.All;
                CurrentPage = 0;

                OnPropertyChanged(nameof(IsTopicAll));
                OnPropertyChanged(nameof(IsTopicWin10));
                OnPropertyChanged(nameof(IsTopicWin11));
                OnPropertyChanged(nameof(IsTopicIncompatible));
                OnPropertyChanged(nameof(IsTopicLegacyOs));
                OnPropertyChanged(nameof(IsTopicHighValueIdle));
                OnPropertyChanged(nameof(IsTopicOverdueAge));
                OnPropertyChanged(nameof(IsTopicDepreciated));
                OnPropertyChanged(nameof(IsTopicOfficeZombie));
                OnPropertyChanged(nameof(IsTopicAirGapped));
            }
            finally
            {
                _suppressFilterLoad = false;
            }
            OnFilterChanged();
            _ = RefreshTopicCountsAsync();
        }

                private void InitTopicOptions()
        {
            TopicOptions.Clear();
            TopicOptions.Add(new TopicFilterItem { Key = "all", Name = "全量资产", Icon = "", ToolTip = "查看全量资产台账，无任何附加切片" });
            TopicOptions.Add(new TopicFilterItem { Key = "win10", Name = "十代待迁", Icon = "", AccentColor = "#7C3AED", ToolTip = "查看运行 Windows 10 的终端（建议排查升级计划）" });
            TopicOptions.Add(new TopicFilterItem { Key = "win11", Name = "十一就绪", Icon = "", AccentColor = "#059669", ToolTip = "查看已完成升级至 Windows 11 的合规终端" });
            TopicOptions.Add(new TopicFilterItem { Key = "incompatible", Name = "硬件淘汰", Icon = "", AccentColor = "#D97706", ToolTip = "查看因硬件配置过旧无法直接运行 Win 11、建议列入换新预算的设备" });
            TopicOptions.Add(new TopicFilterItem { Key = "legacy_os", Name = "停更系统", Icon = "", AccentColor = "#DC2626", ToolTip = "查看运行 Win7 / Win8 / XP 等停更超期系统的设备（高危漏洞风险）" });
            TopicOptions.Add(new TopicFilterItem { Key = "high_value_idle", Name = "高值闲置", Icon = "", AccentColor = "#B45309", ToolTip = "查看处于闲置/备用状态且原值 >= 3000 元的高价值设备（优先盘活调拨）" });
            TopicOptions.Add(new TopicFilterItem { Key = "overdue_age", Name = "超期服役", Icon = "", ToolTip = "查看服役年限大于等于 5 年的超期设备（建议评估淘汰或置换）" });
            TopicOptions.Add(new TopicFilterItem { Key = "depreciated", Name = "提足折旧", Icon = "", ToolTip = "查看已提足折旧、账面净值已降至残值的设备" });
            TopicOptions.Add(new TopicFilterItem { Key = "office_zombie", Name = "失联僵尸", Icon = "", AccentColor = "#EF4444", ToolTip = "查看办公网失联超 90 天的在用电脑（已自动剔除生产网隔离设备，精准排查失联与僵尸资产）" });
            TopicOptions.Add(new TopicFilterItem { Key = "air_gapped", Name = "物理隔离", Icon = "", AccentColor = "#2563EB", ToolTip = "查看全厂生产网/物理隔离设备（车间/SMT/测试/工模工控机，免除网络超时告警）" });

            // 加载企业级智能视图 (Smart Views)
            try
            {
                var customViews = SmartViewsStore.LoadViews();
                foreach (var cv in customViews)
                {
                    if (!TopicOptions.Any(t => t.Key == cv.Id))
                    {
                        TopicOptions.Add(new TopicFilterItem
                        {
                            Key = cv.Id,
                            Name = cv.Name,
                            Icon = cv.Icon,
                            AccentColor = cv.AccentColor,
                            ToolTip = string.IsNullOrWhiteSpace(cv.ToolTip) ? $"智能视图: {cv.Name}" : cv.ToolTip
                        });
                    }
                }
            }
            catch { }

            SelectedTopicOption = TopicOptions.FirstOrDefault(t => t.Key == "all");
        }

        [RelayCommand]
        private void SelectTopic(string? topic)
        {
            string target = string.IsNullOrWhiteSpace(topic) ? "all" : topic.Trim().ToLowerInvariant();
            if (SelectedTopicFilter == target && target != "all")
            {
                SelectedTopicFilter = "all";
            }
            else
            {
                SelectedTopicFilter = target;
            }

            OnPropertyChanged(nameof(IsTopicAll));
            OnPropertyChanged(nameof(IsTopicWin10));
            OnPropertyChanged(nameof(IsTopicWin11));
            OnPropertyChanged(nameof(IsTopicIncompatible));
            OnPropertyChanged(nameof(IsTopicLegacyOs));
            OnPropertyChanged(nameof(IsTopicHighValueIdle));
            OnPropertyChanged(nameof(IsTopicOverdueAge));
            OnPropertyChanged(nameof(IsTopicDepreciated));
            OnPropertyChanged(nameof(IsTopicOfficeZombie));
            OnPropertyChanged(nameof(IsTopicAirGapped));

            CurrentPage = 0;
            OnFilterChanged();
        }

        /// <summary>切换详情抽屉：无选中资产时忽略</summary>
        [RelayCommand]
        private void ToggleDrawer()
        {
            if (IsDrawerOpen)
            {
                IsDrawerOpen = false;
            }
            else if (SelectedAsset != null)
            {
                IsDrawerOpen = true;
            }
        }

        [RelayCommand]
        private void OpenDrawer()
        {
            if (SelectedAsset != null) IsDrawerOpen = true;
        }

        [RelayCommand]
        private void CloseDrawer() => IsDrawerOpen = false;

        private CancellationTokenSource? _drawerLoadCts;

        /// <summary>取消选中：筛选栏重新出现</summary>
        [RelayCommand]
        private void DeselectAsset() => SelectedAsset = null;

        /// <summary>选中变化：填充抽屉基础字段；仅在抽屉展开时按需并发加载深层业务数据，彻底消除闭合状态下的无效 DB 往返</summary>
        partial void OnSelectedAssetChanged(Asset? value)
        {
            _drawerLoadCts?.Cancel();
            _drawerLoadCts?.Dispose();
            _drawerLoadCts = null;

            if (value == null)
            {
                IsDrawerOpen = false;
                DetailsBasic.Clear();
                DetailsHardware.Clear();
                DetailsNetwork.Clear();
                SelectedLogs.Clear();
                SelectedRelations.Clear();
                SelectedSoftwareRaw.Clear();
                FilteredSoftware.Clear();
                SoftwareFilterText = string.Empty;
                SoftwareTabHeader = "软件";
                HasRiskSoftware = false;
                RiskSoftwareSummary = string.Empty;
                SelectedUsbHistories.Clear();
                UsbTabHeader = "移动存储";
                HasUncontrolledUsb = false;
                UsbRiskSummary = string.Empty;
                HasHardwareUpgradeAdvice = false;
                HardwareUpgradeAdvice = string.Empty;
                AiInsights.Clear();
                HasAiInsights = false;
                RecommendedSops.Clear();
                HasRecommendedSops = false;
                AiHealthScore = 100;
                AiHealthGrade = "健康运行";
                AiSummaryBrief = string.Empty;
                return;
            }

            RebuildSelectedDetails(value);
            UpdateHardwareAdvice(value);
            _logOffset = 0;
            SelectedLogs.Clear();
            HasMoreLogs = false;
            SelectedSoftwareRaw.Clear();
            FilteredSoftware.Clear();
            SoftwareFilterText = string.Empty;
            SoftwareTabHeader = "软件";
            HasRiskSoftware = false;
            RiskSoftwareSummary = string.Empty;
            SelectedUsbHistories.Clear();
            UsbTabHeader = "移动存储";
            HasUncontrolledUsb = false;
            UsbRiskSummary = string.Empty;

            // 仅当抽屉已打开时才加载详情数据；抽屉关闭时纯内存选择（0ms 响应，0 次 DB 往返）
            if (IsDrawerOpen)
            {
                TriggerDrawerDataLoad(value);
            }
        }

        private void TriggerDrawerDataLoad(Asset asset)
        {
            _drawerLoadCts?.Cancel();
            _drawerLoadCts?.Dispose();
            _drawerLoadCts = new CancellationTokenSource();
            var token = _drawerLoadCts.Token;

            // 每次展开抽屉重新拉取时重置履历游标，避免关闭重开后履历重复叠加
            _logOffset = 0;
            SelectedLogs.Clear();
            HasMoreLogs = false;

            _ = LoadDrawerDetailsConcurrentlyAsync(asset, token);
        }

        private async Task LoadDrawerDetailsConcurrentlyAsync(Asset asset, CancellationToken ct)
        {
            try
            {
                string swNo = asset.SwNo;
                await Task.WhenAll(
                    LoadLogPageAsync(swNo, ct),
                    LoadRelationsAsync(swNo, ct),
                    LoadSoftwareAsync(swNo, ct),
                    LoadUsbHistoriesAsync(swNo, ct),
                    LoadRecommendedSopsAsync(asset, ct)
                );
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                AppLogger.Error("LoadDrawerDetailsConcurrentlyAsync", ex);
            }
        }

        private async Task LoadRecommendedSopsAsync(Asset a, CancellationToken ct)
        {
            try
            {
                var kb = new KnowledgeBaseRepository();
                string kw = !string.IsNullOrWhiteSpace(a.Model) ? a.Model : (!string.IsNullOrWhiteSpace(a.Brand) ? a.Brand : a.DeviceType);
                var list = await kb.GetArticlesAsync(kw);
                if (ct.IsCancellationRequested || SelectedAsset?.SwNo != a.SwNo) return;

                if (list.Count == 0 && !string.IsNullOrWhiteSpace(a.OS))
                {
                    list = await kb.GetArticlesAsync(a.OS);
                    if (ct.IsCancellationRequested || SelectedAsset?.SwNo != a.SwNo) return;
                }
                if (list.Count == 0)
                {
                    list = await kb.GetArticlesAsync("");
                    if (ct.IsCancellationRequested || SelectedAsset?.SwNo != a.SwNo) return;
                }

                RecommendedSops.Clear();
                foreach (var art in list.Take(2))
                {
                    RecommendedSops.Add(art);
                }
                HasRecommendedSops = RecommendedSops.Count > 0;
            }
            catch
            {
                if (!ct.IsCancellationRequested && SelectedAsset?.SwNo == a.SwNo)
                {
                    HasRecommendedSops = false;
                }
            }
        }

        private void RebuildSelectedDetails(Asset a)
        {
            DetailsBasic.Clear();
            DetailsHardware.Clear();
            DetailsNetwork.Clear();

            DetailsBasic.Add(new FieldItem("资产编号", a.SwNo));
            DetailsBasic.Add(new FieldItem("名称", a.AssetName));
            DetailsBasic.Add(new FieldItem("设备类型", a.DeviceType));
            DetailsBasic.Add(new FieldItem("使用人", a.OwnerName));
            DetailsBasic.Add(new FieldItem("使用部门", a.Department));
            DetailsBasic.Add(new FieldItem("厂区", a.Site));
            DetailsBasic.Add(new FieldItem("主机名", a.HostName));

            DetailsHardware.Add(new FieldItem("品牌", a.Brand));
            DetailsHardware.Add(new FieldItem("型号", a.Model));
            DetailsHardware.Add(new FieldItem("序列号", a.HostSN));
            DetailsHardware.Add(new FieldItem("处理器", a.Processor));
            DetailsHardware.Add(new FieldItem("内存", a.RAM));
            if (!string.IsNullOrWhiteSpace(a.MemoryType))
                DetailsHardware.Add(new FieldItem("内存类型", a.MemoryType));
            if (!string.IsNullOrWhiteSpace(a.MemorySlots))
                DetailsHardware.Add(new FieldItem("内存插槽", a.MemorySlots));
            if (!string.IsNullOrWhiteSpace(a.MemoryDetail))
                DetailsHardware.Add(new FieldItem("内存明细", a.MemoryDetail));
            DetailsHardware.Add(new FieldItem("硬盘", a.HardDisk));
            DetailsHardware.Add(new FieldItem("硬盘类型", a.DiskType));
            if (!string.IsNullOrWhiteSpace(a.DiskModel))
                DetailsHardware.Add(new FieldItem("硬盘型号", a.DiskModel));
            DetailsHardware.Add(new FieldItem("显示器", a.Monitor));
            DetailsHardware.Add(new FieldItem("电池健康", a.Battery));
            DetailsHardware.Add(new FieldItem("操作系统", a.OS));
            DetailsHardware.Add(new FieldItem("防毒软件", a.Antivirus));

            DetailsNetwork.Add(new FieldItem("IP 地址", a.IPAddress));
            DetailsNetwork.Add(new FieldItem("MAC 地址", a.MacAddress));
            DetailsNetwork.Add(new FieldItem("购买日期", a.BuyDate));
            DetailsNetwork.Add(new FieldItem("设备役龄", a.AgeBadgeText + (a.AgeYears.HasValue ? $" ({a.AgeCategoryText})" : "")));
            DetailsNetwork.Add(new FieldItem("楼层", a.Floor));
            DetailsNetwork.Add(new FieldItem("上次开机", a.LastBoot));
            DetailsNetwork.Add(new FieldItem("采集比对", a.DiscoveryCompare));
            if (!string.IsNullOrEmpty(a.InTune))
                DetailsNetwork.Add(new FieldItem("InTune纳管", a.InTune));
            if (!string.IsNullOrEmpty(a.Automox))
                DetailsNetwork.Add(new FieldItem("Automox", a.Automox + (!string.IsNullOrEmpty(a.AutomoxRemark) ? $" ({a.AutomoxRemark})" : "")));
            if (!string.IsNullOrEmpty(a.CanupgradeToWin11))
                DetailsNetwork.Add(new FieldItem("Win11就绪", a.CanupgradeToWin11 + (!string.IsNullOrEmpty(a.UpgradeToWin11Remark) ? $" ({a.UpgradeToWin11Remark})" : "")));
        }

        private void UpdateHardwareAdvice(Asset a)
        {
            AiInsights.Clear();
            var tips = new List<string>();
            int score = 100;

            // 1. 硬盘瓶颈分析
            var dt = a.DiskType ?? string.Empty;
            var hd = a.HardDisk ?? string.Empty;
            var dm = a.DiskModel ?? string.Empty;
            bool hasSsd = dt.Contains("SSD", StringComparison.OrdinalIgnoreCase) || dt.Contains("NVMe", StringComparison.OrdinalIgnoreCase)
                       || hd.Contains("SSD", StringComparison.OrdinalIgnoreCase) || hd.Contains("NVMe", StringComparison.OrdinalIgnoreCase)
                       || dm.Contains("SSD", StringComparison.OrdinalIgnoreCase) || dm.Contains("NVMe", StringComparison.OrdinalIgnoreCase);
            bool hasHdd = dt.Contains("HDD", StringComparison.OrdinalIgnoreCase) || hd.Contains("HDD", StringComparison.OrdinalIgnoreCase)
                       || dm.Contains("HDD", StringComparison.OrdinalIgnoreCase);

            if (hasHdd && !hasSsd)
            {
                score -= 25;
                tips.Add("[性能瓶颈] 硬盘瓶颈：当前仅搭载机械硬盘(HDD)，读写I/O为整机性能主要瓶颈。建议加装/升级 NVMe 或 SATA SSD 固态硬盘，系统响应与开机速度可大幅提升。");
                AiInsights.Add(new AiAssetInsightItem
                {
                    Category = "性能瓶颈",
                    Icon = "HDD",
                    Title = "机械硬盘 I/O 严重受限",
                    Detail = "当前仅搭载机械硬盘(HDD)，随机读写仅 80~120 MB/s，为系统运行核心瓶颈。建议升级为 NVMe/SATA SSD，预计开机与多任务响应提速 300% 以上。",
                    TagColor = "#D97706",
                    TagBg = "#1FF59E0B"
                });
            }

            // 2. 内存通道与插槽扩容分析
            var ram = a.RAM ?? string.Empty;
            var memDetail = a.MemoryDetail ?? string.Empty;
            var memSlots = a.MemorySlots ?? string.Empty;

            bool isSingleChannel = ram.Contains("1×", StringComparison.OrdinalIgnoreCase)
                                || memDetail.Contains("1×", StringComparison.OrdinalIgnoreCase)
                                || memSlots.Contains("1 / 2")
                                || memSlots.Contains("1 / 4")
                                || memSlots.StartsWith("已用 1");
            bool hasFreeSlot = memSlots.Contains("/ 2")
                            || memSlots.Contains("/ 4")
                            || memSlots.Contains("2 插槽")
                            || memSlots.Contains("4 插槽");

            if (isSingleChannel && hasFreeSlot)
            {
                score -= 10;
                tips.Add("[通道扩容] 当前检测为单通道内存且主板尚有空余插槽，建议加装同频内存条组建双通道，核显性能与数据吞吐可提升 20%~40%。");
                AiInsights.Add(new AiAssetInsightItem
                {
                    Category = "通道扩容",
                    Icon = "RAM",
                    Title = "单通道内存带宽受限",
                    Detail = "检测为主板已插 1 根单通道内存且具备空闲插槽。建议加装同频内存条组建双通道，核显性能与数据吞吐可提升 20%~40%。",
                    TagColor = "#2563EB",
                    TagBg = "#1F3B82F6"
                });
            }

            // 容量建议
            if (ram.StartsWith("4 GB", StringComparison.OrdinalIgnoreCase) || ram.StartsWith("4GB", StringComparison.OrdinalIgnoreCase))
            {
                score -= 20;
                tips.Add("[性能瓶颈] 内存偏小：当前整机内存仅 4GB，易出现多任务卡顿，建议扩容至 16GB 以上。");
                AiInsights.Add(new AiAssetInsightItem
                {
                    Category = "性能瓶颈",
                    Icon = "4GB",
                    Title = "物理内存过小 (仅 4GB)",
                    Detail = "当前整机内存仅 4GB，易发生高频内存交换导致系统假死，建议直接升级至 16GB 双通道标准办公规格。",
                    TagColor = "#EF4444",
                    TagBg = "#1FEF4444"
                });
            }
            else if (ram.StartsWith("8 GB", StringComparison.OrdinalIgnoreCase) || ram.StartsWith("8GB", StringComparison.OrdinalIgnoreCase))
            {
                if (!tips.Any(t => t.Contains("通道扩容")))
                {
                    tips.Add("[性能优化] 内存容量：当前为 8GB 内存，如有重度多任务办公需求，建议升级至 16GB。");
                    AiInsights.Add(new AiAssetInsightItem
                    {
                        Category = "性能优化",
                        Icon = "8GB",
                        Title = "标准 8GB 办公内存",
                        Detail = "满足基础轻办公需求。若涉及复杂多表格、CAD 或大型 IDE 研发，建议升级至 16GB 以消除资源吃紧。",
                        TagColor = "#10B981",
                        TagBg = "#1F10B981"
                    });
                }
            }

            // 3. 硬件安全与防盗/私拆审计提示
            if (!string.IsNullOrEmpty(a.DiscoveryCompare) && (a.DiscoveryCompare.Contains("疑似硬件私拆") || a.DiscoveryCompare.Contains("调包")))
            {
                score -= 35;
                tips.Add($"[安全审计] {a.DiscoveryCompare}");
                AiInsights.Add(new AiAssetInsightItem
                {
                    Category = "安全审计",
                    Icon = "SEC",
                    Title = "硬件防盗异常告警",
                    Detail = $"硬件防盗基线审计异常：{a.DiscoveryCompare}。原装核心配件疑似被私拆或调包，建议立即启动现场实物核验与责任倒查！",
                    TagColor = "#EF4444",
                    TagBg = "#1FEF4444"
                });
            }

            // 4. 超期服役与生命周期研判
            if (a.AgeYears.HasValue && a.AgeYears.Value >= 5.0)
            {
                score -= 15;
                AiInsights.Add(new AiAssetInsightItem
                {
                    Category = "生命周期",
                    Icon = "AGE",
                    Title = "设备已达 5 年超期服役期",
                    Detail = $"当前设备役龄达 {a.AgeBadgeText}，硬件失效率进入浴盆曲线高危区，账面残值已归零，建议列入下一财年换新或转为备用机。",
                    TagColor = "#64748B",
                    TagBg = "#1F64748B"
                });
            }

            // 5. 维保脱保研判
            if (!string.IsNullOrEmpty(a.Warranty) && (a.Warranty.Contains("脱保") || a.Warranty.Contains("过期") || a.Warranty.Contains("已过")))
            {
                score -= 10;
                AiInsights.Add(new AiAssetInsightItem
                {
                    Category = "维保风险",
                    Icon = "SLA",
                    Title = "原厂维保服务已到期",
                    Detail = "该设备已脱保，故障时需依赖企业内部备件库或第三方有偿维修，请做好业务连续性准备。",
                    TagColor = "#D97706",
                    TagBg = "#1FF59E0B"
                });
            }

            // 6. 云端纳管 (InTune / Automox)
            if (string.IsNullOrEmpty(a.InTune) && string.IsNullOrEmpty(a.Automox))
            {
                score -= 5;
                AiInsights.Add(new AiAssetInsightItem
                {
                    Category = "终端纳管",
                    Icon = "MDM",
                    Title = "未纳管至云端端点基线",
                    Detail = "未检索到 Microsoft Intune 或 Automox 纳管 Agent，建议下发组策略统一纳入资产合规防线。",
                    TagColor = "#6366F1",
                    TagBg = "#1F6366F1"
                });
            }

            // 归一化健康评分 (0~100)
            AiHealthScore = Math.Clamp(score, 0, 100);
            if (AiHealthScore >= 90)
            {
                AiHealthGrade = "极佳运行";
                AiHealthColor = "#10B981";
                AiHealthBg = "#1F10B981";
                AiSummaryBrief = "AI 诊断评级为【极佳运行】。核心配件状态优良，无明显 I/O 或内存瓶颈，合规纳管健康。";
            }
            else if (AiHealthScore >= 75)
            {
                AiHealthGrade = "健康运行";
                AiHealthColor = "#3B82F6";
                AiHealthBg = "#1F3B82F6";
                AiSummaryBrief = "AI 诊断评级为【健康运行】。整机性能满足标准日常办公，存在轻微优化空间。";
            }
            else if (AiHealthScore >= 50)
            {
                AiHealthGrade = "亚健康需调优";
                AiHealthColor = "#F59E0B";
                AiHealthBg = "#1FF59E0B";
                AiSummaryBrief = "AI 诊断评级为【亚健康需调优】。检测到关键硬件性能瓶颈或役龄过高，建议升级固态/内存。";
            }
            else
            {
                AiHealthGrade = "高危预警";
                AiHealthColor = "#EF4444";
                AiHealthBg = "#1FEF4444";
                AiSummaryBrief = "AI 诊断评级为【高危预警】！存在严重的硬件私拆调包、核心降级或濒临报废，需立即介入处置。";
            }

            HasAiInsights = AiInsights.Count > 0;
            if (tips.Count > 0)
            {
                HardwareUpgradeAdvice = string.Join("\n", tips);
                HasHardwareUpgradeAdvice = true;
            }
            else
            {
                HardwareUpgradeAdvice = string.Empty;
                HasHardwareUpgradeAdvice = false;
            }
        }

        /// <summary>AI Copilot 一键派发升级/维保工单</summary>
        [RelayCommand]
        private void DispatchAiUpgradeOrder()
        {
            if (SelectedAsset == null || string.IsNullOrEmpty(SelectedAsset.SwNo)) return;
            var win = new WorkOrderWindow(SelectedAsset.SwNo);
            win.ShowDialogCentered();
        }

        /// <summary>AI Copilot 复制诊断报告</summary>
        [RelayCommand]
        private void CopyAiDiagnosticReport()
        {
            if (SelectedAsset == null) return;
            var sb = new StringBuilder();
            sb.AppendLine("【AI 资产健康与智能决策报告】");
            sb.AppendLine($"资产编号: {SelectedAsset.SwNo} ({SelectedAsset.HostName})");
            sb.AppendLine($"设备型号: {SelectedAsset.Brand} {SelectedAsset.Model}");
            sb.AppendLine($"使用人员: {SelectedAsset.OwnerName} / 部门: {SelectedAsset.Department}");
            sb.AppendLine($"整机健康评分: {AiHealthScore} 分 ({AiHealthGrade})");
            sb.AppendLine($"AI 研判综述: {AiSummaryBrief}");
            sb.AppendLine("----------------------------------------");
            sb.AppendLine("详细诊断洞察：");
            foreach (var item in AiInsights)
            {
                sb.AppendLine($"• [{item.Category}] {item.Title}：{item.Detail}");
            }
            sb.AppendLine("----------------------------------------");
            sb.AppendLine($"评估时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss} | ITAssetManager AI Copilot");

            try
            {
                Clipboard.SetText(sb.ToString());
                MessageBox.Show("AI 智能诊断报告已成功复制至剪贴板！", "报告复制成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("复制失败: " + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        /// <summary>加载下一页变更履历（“加载更多”按钮，带并发防重入保护）</summary>
        [RelayCommand]
        private async Task LoadMoreLogsAsync()
        {
            if (_isLoadingLogs || SelectedAsset == null || !HasMoreLogs) return;
            _isLoadingLogs = true;
            try
            {
                var token = _drawerLoadCts?.Token ?? CancellationToken.None;
                await LoadLogPageAsync(SelectedAsset.SwNo, token);
            }
            finally
            {
                _isLoadingLogs = false;
            }
        }

        /// <summary>
        /// 分页拉取变更履历：一次取 LogPageSize + 1 条，多出的 1 条用于判断是否还有下一页。
        /// 与 LogHistoryWindow 同口径（按时间倒序）。
        /// </summary>
        private async Task LoadLogPageAsync(string swNo, CancellationToken ct = default)
        {
            try
            {
                // 与 LogHistoryWindow 同口径（按时间倒序、分页），SQL 集中在 AssetRepository
                DataTable dt = await _assetRepository.GetAssetLogsPageAsync(swNo, _logOffset, LogPageSize + 1);

                // 竞态保护：查询期间用户可能已关闭抽屉或切换到其它资产，旧数据不得写入新资产抽屉
                if (ct.IsCancellationRequested || SelectedAsset?.SwNo != swNo) return;

                int added = 0;
                foreach (DataRow row in dt.Rows)
                {
                    if (added == LogPageSize) break; // 第 9 条只用于探测“还有更多”
                    SelectedLogs.Add(new LogEntryInfo
                    {
                        Time = row["操作时间"] is DateTime t ? t : null,
                        Action = row["操作类型"]?.ToString() ?? "",
                        Operator = row["操作人"]?.ToString() ?? "",
                        Details = row["详细变更内容"]?.ToString() ?? ""
                    });
                    added++;
                }

                _logOffset += added;
                HasMoreLogs = dt.Rows.Count > LogPageSize;
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                AppLogger.Warn("MainViewModel.LoadLogPageAsync 抽屉履历加载失败", ex);
                HasMoreLogs = false;
            }
        }

        partial void OnSoftwareFilterTextChanged(string value)
        {
            ApplySoftwareFilter();
        }

        private void ApplySoftwareFilter()
        {
            FilteredSoftware.Clear();
            string filter = (SoftwareFilterText ?? string.Empty).Trim();
            foreach (var s in SelectedSoftwareRaw)
            {
                if (string.IsNullOrEmpty(filter) ||
                    (s.DisplayName?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (s.Publisher?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (s.DisplayVersion?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false))
                {
                    FilteredSoftware.Add(s);
                }
            }
        }

        /// <summary>加载选中资产的已装软件清单（抽屉「软件」Tab）</summary>
        private async Task LoadSoftwareAsync(string swNo, CancellationToken ct = default)
        {
            try
            {
                var list = await _softwareRepository.GetSoftwareBySwNoAsync(swNo);
                var risks = await _softwareRepository.CheckRiskSoftwareForAssetAsync(swNo);
                if (ct.IsCancellationRequested || SelectedAsset?.SwNo != swNo) return;

                SelectedSoftwareRaw.Clear();
                SelectedSoftwareRaw.AddRange(list);
                ApplySoftwareFilter();
                SoftwareTabHeader = list.Count > 0 ? $"软件 ({list.Count})" : "软件";

                if (risks.Count > 0)
                {
                    HasRiskSoftware = true;
                    int highCount = risks.Count(r => r.RiskLevel == RiskLevels.High);
                    var distinctNames = risks.Select(r => r.SoftwareName).Distinct().ToList();
                    string sampleNames = string.Join("、", distinctNames.Take(3));
                    if (distinctNames.Count > 3) sampleNames += " 等";
                    RiskSoftwareSummary = $"该终端检出 {risks.Count} 项违规软件（含高危 {highCount} 项：{sampleNames}）";
                }
                else
                {
                    HasRiskSoftware = false;
                    RiskSoftwareSummary = string.Empty;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                AppLogger.Warn("抽屉软件加载失败：" + ex.Message);
            }
        }

        public ObservableCollection<UsbHistoryRecord> SelectedUsbHistories { get; } = new ObservableCollection<UsbHistoryRecord>();

        private string _usbTabHeader = "移动存储";
        public string UsbTabHeader
        {
            get => _usbTabHeader;
            set => SetProperty(ref _usbTabHeader, value);
        }

        private bool _hasUncontrolledUsb;
        public bool HasUncontrolledUsb
        {
            get => _hasUncontrolledUsb;
            set => SetProperty(ref _hasUncontrolledUsb, value);
        }

        private string _usbRiskSummary = string.Empty;
        public string UsbRiskSummary
        {
            get => _usbRiskSummary;
            set => SetProperty(ref _usbRiskSummary, value);
        }

        public async Task LoadUsbHistoriesAsync(string swNo, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return;
            try
            {
                var list = await _usbRepository.GetUsbLogsBySwNoAsync(swNo);
                if (ct.IsCancellationRequested || SelectedAsset?.SwNo != swNo) return;

                SelectedUsbHistories.Clear();
                foreach (var item in list) SelectedUsbHistories.Add(item);

                int unauthorizedCount = list.Count(x => !x.IsAuthorized);
                UsbTabHeader = list.Count > 0 ? $"移动存储 ({list.Count})" : "移动存储";

                if (unauthorizedCount > 0)
                {
                    HasUncontrolledUsb = true;
                    UsbRiskSummary = $"安全告警：该终端存在 {unauthorizedCount} 个未经 IT 白名单认证的私人外来移动介质历史接入记录！";
                }
                else
                {
                    HasUncontrolledUsb = false;
                    UsbRiskSummary = string.Empty;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                AppLogger.Error("LoadUsbHistoriesAsync 异常", ex);
            }
        }

        /// <summary>导出当前选中资产的软件清单为 CSV（后台线程写盘，零 UI 阻塞）</summary>
        [RelayCommand]
        private async Task ExportAssetSoftwareAsync()
        {
            if (SelectedAsset == null || SelectedSoftwareRaw.Count == 0)
            {
                MessageBox.Show("当前设备暂无软件清单可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string swNo = SelectedAsset.SwNo;
            string assetName = SelectedAsset.AssetName ?? "";
            string ownerName = SelectedAsset.OwnerName ?? "";
            var snapshot = SelectedSoftwareRaw.ToList();

            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "导出设备软件清单",
                FileName = $"{swNo}_软件清单_{DateTime.Now:yyyyMMddHHmmss}.csv",
                Filter = "CSV 文件 (*.csv)|*.csv"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    string filePath = dialog.FileName;
                    await Task.Run(() =>
                    {
                        using var sw = new System.IO.StreamWriter(filePath, false, CsvUtils.Utf8Bom);
                        sw.WriteLine("资产编号,设备名称,使用人,软件名称,版本,发布商,安装日期,安装路径,采集时间");
                        foreach (var s in snapshot)
                        {
                            sw.WriteLine($"{CsvUtils.Escape(swNo)},{CsvUtils.Escape(assetName)},{CsvUtils.Escape(ownerName)},{CsvUtils.Escape(s.DisplayName)},{CsvUtils.Escape(s.DisplayVersion)},{CsvUtils.Escape(s.Publisher)},{CsvUtils.Escape(s.InstallDate)},{CsvUtils.Escape(s.InstallLocation)},{CsvUtils.Escape(s.CollectedAt)}");
                        }
                    });
                    MessageBox.Show($"已成功导出 {snapshot.Count} 条软件记录！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        /// <summary>加载选中资产的关联资产（抽屉「关联资产」段）</summary>
        private async Task LoadRelationsAsync(string swNo, CancellationToken ct = default)
        {
            try
            {
                DataTable dt = await _assetRepository.GetAssetRelationsAsync(swNo);

                // 竞态保护：查询期间用户可能已切换到其它资产，旧数据不得写入新资产抽屉
                if (ct.IsCancellationRequested || SelectedAsset?.SwNo != swNo) return;

                SelectedRelations.Clear();
                if (dt == null) return;
                foreach (DataRow row in dt.Rows)
                {
                    SelectedRelations.Add(new RelationBrief
                    {
                        Direction = row["方向"]?.ToString() ?? "",
                        RelatedSwNo = row["资产编号"]?.ToString() ?? "",
                        AssetName = row["名称"]?.ToString() ?? "",
                        DeviceType = row["设备类型"]?.ToString() ?? "",
                        OwnerName = row["使用人"]?.ToString() ?? "",
                        RelationType = row["关联类型"]?.ToString() ?? ""
                    });
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                AppLogger.Warn("抽屉关联资产加载失败：" + ex.Message);
            }
        }

        /// <summary>打开资产关联管理窗口（CMDB）</summary>
        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void OpenRelation(Asset? asset)
        {
            if (asset == null) return;
            new AssetRelationWindow(asset.SwNo).ShowDialogCentered();
            _ = LoadRelationsAsync(asset.SwNo);
        }

        // ==================== 批量操作 ====================

        /// <summary>批量修改状态：弹出批量状态窗口，成功后刷新台账</summary>
        [RelayCommand(CanExecute = nameof(HasMultiSelection))]
        private async Task BatchStatusAsync()
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("批量操作为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            BatchAssetWindow win = new(BatchAssetWindow.BatchMode.Status, SwNoArray());
            if (win.ShowDialogCentered() == true)
            {
                await ReloadAsync();
            }
        }

        /// <summary>批量转移：弹出批量转移窗口（责任人/部门/日期），成功后刷新台账</summary>
        [RelayCommand(CanExecute = nameof(HasMultiSelection))]
        private async Task BatchTransferAsync()
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("批量操作为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            BatchAssetWindow win = new(BatchAssetWindow.BatchMode.Transfer, SwNoArray());
            if (win.ShowDialogCentered() == true)
            {
                await ReloadAsync();
            }
        }

        /// <summary>批量报废：确认后对选中的全部设备报废（跳过已报废）</summary>
        [RelayCommand(CanExecute = nameof(HasMultiSelection))]
        private async Task BatchRetireAsync()
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("批量操作为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (MessageBox.Show($"确定将选中的 {MultiSelectedCount} 台设备批量报废吗？\n该操作会同时写入各设备履历。",
                    "批量报废确认", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                string[] targets = SwNoArray();
                int retiredCount = targets.Length;
                await _assetRepository.BatchRetireAsync(targets, CurrentUser.RealName ?? "IT管理员");
                await ReloadAsync();
                MessageBox.Show($"已批量报废 {retiredCount} 台设备。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量报废失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string[] SwNoArray() => MultiSelectedAssets.Select(a => a.SwNo).ToArray();

        /// <summary>批量打印标签：将多选资产编号一次性传入标签窗口，支持弹窗内翻页与批量打印</summary>
        [RelayCommand(CanExecute = nameof(HasMultiSelection))]
        private void BatchPrintLabels()
        {
            List<string> list = MultiSelectedAssets.Select(a => a.SwNo).Distinct().ToList();
            if (list.Count == 0) return;
            new QrCodeWindow(list).ShowDialogCentered();
        }

        /// <summary>批量导出选中：仅导出 MultiSelectedAssets 集合内的资产明细，复用 CSV 转义逻辑</summary>
        [RelayCommand(CanExecute = nameof(HasMultiSelection))]
        private async Task BatchExportSelectedAsync()
        {
            try
            {
                if (MultiSelectedAssets.Count == 0) return;

                Microsoft.Win32.SaveFileDialog sfd = new()
                {
                    Filter = "Excel 工作簿 (*.xlsx)|*.xlsx|CSV 表格文件 (*.csv)|*.csv",
                    FileName = $"ComputerList_选中导出_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
                };
                if (sfd.ShowDialog() != true) return;

                await ExportWithProgressAsync(MultiSelectedAssets.ToList(), sfd.FileName, "批量导出选中资产 (ComputerList)");
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>批量移入回收站：管理员校验后软删除选中资产并逐台写履历，完成后刷新台账</summary>
        [RelayCommand(CanExecute = nameof(HasMultiSelection))]
        private async Task BatchDeleteAsync()
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("批量操作为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (MessageBox.Show($"确定将选中的 {MultiSelectedCount} 台设备移入回收站吗？",
                    "批量移入回收站确认", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                int n = await _assetRepository.BatchSoftDeleteAsync(SwNoArray(), CurrentUser.RealName ?? "IT管理员");
                await ReloadAsync();
                MessageBox.Show($"已移入回收站 {n} 台设备。", "完成",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量移入回收站失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private List<string> GetOperableSwNos()
        {
            if (MultiSelectedAssets.Count > 0)
                return MultiSelectedAssets.Select(a => a.SwNo).Distinct().ToList();
            if (SelectedAsset != null && !string.IsNullOrWhiteSpace(SelectedAsset.SwNo))
                return new List<string> { SelectedAsset.SwNo };
            return new List<string>();
        }

        /// <summary>批量设为生产网隔离（车间/SMT/工模专用，免于网络掉线失联超时告警）</summary>
        [RelayCommand(CanExecute = nameof(HasSelectionOrMulti))]
        private async Task BatchSetAirGappedAsync()
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("修改设备网络隔离模式需要资产编辑权限，当前账号无权操作！", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var targets = GetOperableSwNos();
            if (targets.Count == 0) return;
            var confirm = MessageBox.Show($"确定将选中的 {targets.Count} 台设备设置为【生产网隔离】模式吗？\n设置为隔离模式后，设备将纳入受控物理隔离台账，免于网络掉线失联超时告警，支持现场核验打卡与离线巡检收集。",
                "设为生产网隔离", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                int n = await _assetRepository.BatchUpdateNetworkModeAsync(targets, "生产网隔离", CurrentUser.RealName ?? "IT管理员");
                await ReloadAsync();
                MessageBox.Show($"已成功将 {n} 台设备设为【生产网隔离】模式。", "设置成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量设置失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>批量设为办公网在线（恢复日常网络扫描探测与在线心跳监测）</summary>
        [RelayCommand(CanExecute = nameof(HasSelectionOrMulti))]
        private async Task BatchSetOfficeOnlineAsync()
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("修改设备网络在线模式需要资产编辑权限，当前账号无权操作！", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var targets = GetOperableSwNos();
            if (targets.Count == 0) return;
            var confirm = MessageBox.Show($"确定将选中的 {targets.Count} 台设备恢复为【办公网在线】模式吗？\n恢复后将受日常全自动网络扫描探测与心跳监测，超 90 天未通信将自动触发失联预警。",
                "设为办公网在线", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                int n = await _assetRepository.BatchUpdateNetworkModeAsync(targets, "办公网在线", CurrentUser.RealName ?? "IT管理员");
                await ReloadAsync();
                MessageBox.Show($"已成功将 {n} 台设备设为【办公网在线】模式。", "设置成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量设置失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>批量现场核验打卡（针对生产网离线电脑现场核实实物正常，刷新巡检周期）</summary>
        [RelayCommand(CanExecute = nameof(HasSelectionOrMulti))]
        private async Task BatchMarkAuditedAsync()
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("执行现场核验打卡需要资产编辑权限，当前账号无权操作！", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var targets = GetOperableSwNos();
            if (targets.Count == 0) return;
            var confirm = MessageBox.Show($"确定对选中的 {targets.Count} 台设备执行【现场核验打卡】吗？\n系统将记录核验人【{CurrentUser.RealName ?? "IT管理员"}】与核验时间为今日，刷新受控巡检周期状态。",
                "现场核验打卡", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                int n = await _assetRepository.BatchMarkAuditedAsync(targets, CurrentUser.RealName ?? "IT管理员");
                await ReloadAsync();
                MessageBox.Show($"已成功完成 {n} 台设备的现场实物核验打卡！", "打卡成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("现场核验打卡失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>状态分布条：在用 / 闲置 / 备用 / 报废 按占比伸缩</summary>
        private void RebuildDistribution(DataRow row)
        {
            double total = ParseDouble(row["Total"]);
            if (Distribution.Count >= 4)
            {
                Distribution[0] = new KpiSegment("在用", ParseDouble(row["InUseCount"]), total);
                Distribution[1] = new KpiSegment("闲置", ParseDouble(row["InStockCount"]), total);
                Distribution[2] = new KpiSegment("备用", ParseDouble(row["SpareCount"]), total);
                Distribution[3] = new KpiSegment("报废", ParseDouble(row["RetiredCount"]), total);
            }
            else
            {
                Distribution.Clear();
                Distribution.Add(new KpiSegment("在用", ParseDouble(row["InUseCount"]), total));
                Distribution.Add(new KpiSegment("闲置", ParseDouble(row["InStockCount"]), total));
                Distribution.Add(new KpiSegment("备用", ParseDouble(row["SpareCount"]), total));
                Distribution.Add(new KpiSegment("报废", ParseDouble(row["RetiredCount"]), total));
            }
        }

        private static double ParseDouble(object? value)
            => double.TryParse(value?.ToString(), out double d) ? d : 0;

        // ==================== 状态 / 用户 ====================

        [ObservableProperty]
        private string statusText = "就绪";

        /// <summary>管理员权限：驱动新增/编辑/报废/删除/回收站等功能的显隐</summary>
        public bool IsAdmin => CurrentUser.IsAdmin;

        public string UserInfo => $"{CurrentUser.RealName}（{CurrentUser.Role}）";

        /// <summary>侧边栏头像字符（姓名首字）</summary>
        public string UserAvatarChar => string.IsNullOrWhiteSpace(CurrentUser.RealName) ? "?" : CurrentUser.RealName.Trim()[..1];

        // ==================== 初始化 ====================

        public async Task InitializeAsync()
        {
            SetLoading(true, "正在连接数据库并加载台账数据...");
            try
            {
                // 0. 优先确保数据库表与列结构微迁移已就绪（确保所有查询列存在）
                await _assetRepository.EnsureSchemaAsync();
                await _assetRepository.EnsureSoftwareTableAsync();

                // 1. 先加载筛选项下拉框
                await LoadFilterOptionsAsync();

                // 2. 并行加载 KPI 仪表盘与台账列表数据（耗时减半）
                await Task.WhenAll(LoadDashboardAsync(), LoadAssetsAsync());
            }
            catch (Exception ex)
            {
                StatusText = "数据加载失败：" + ex.Message;
                if (Application.Current?.MainWindow?.IsVisible == true)
                {
                    MessageBox.Show("数据加载失败：" + ex.Message, "系统错误",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            finally
            {
                SetLoading(false);
            }
        }

        private async Task LoadFilterOptionsAsync()
        {
            _suppressFilterLoad = true;
            try
            {
                // 四路并发异步扫描选项，往返延迟降低 75%
                var siteTask = LoadOptionsAsync("Site", "全部厂区", new[] { "BGX", "TRP", "BPS" });
                var deptTask = LoadOptionsAsync("Department", "全部部门");
                var typeTask = LoadOptionsAsync("Device_Type", "全部类型", AssetDeviceTypes.All);
                var statusTask = LoadOptionsAsync("STATUS", "全部状态", AssetStatus.All);

                await Task.WhenAll(siteTask, deptTask, typeTask, statusTask);

                var sites = await siteTask;
                if (!string.IsNullOrWhiteSpace(CurrentUser.ScopedSite))
                {
                    SiteOptions = new[] { CurrentUser.ScopedSite! };
                    SelectedSite = CurrentUser.ScopedSite!;
                }
                else
                {
                    SiteOptions = sites;
                    SelectedSite = "全部厂区";
                }
                DeptOptions = await deptTask;
                TypeOptions = await typeTask;
                var statusList = (await statusTask).ToList();
                if (!statusList.Contains("闲置 / 备用"))
                {
                    int idleIdx = statusList.IndexOf("闲置");
                    if (idleIdx >= 0) statusList.Insert(idleIdx + 1, "闲置 / 备用");
                    else statusList.Add("闲置 / 备用");
                }
                StatusOptions = statusList.ToArray();

                SelectedDept = "全部部门";
                SelectedType = "全部类型";
                SelectedStatus = "全部状态";
            }
            finally
            {
                _suppressFilterLoad = false;
            }
        }

        private static async Task<string[]> LoadOptionsAsync(string column, string allLabel, IEnumerable<string>? defaults = null)
        {
            List<string> items = new() { allLabel };
            if (defaults != null)
            {
                foreach (string d in defaults)
                {
                    if (!items.Contains(d, StringComparer.OrdinalIgnoreCase)) items.Add(d);
                }
            }

            try
            {
                DataTable dt = await new AssetRepository().GetDistinctOptionsAsync(column);
                foreach (DataRow row in dt.Rows)
                {
                    string? v = row["OptionValue"]?.ToString();
                    if (!string.IsNullOrEmpty(v) && !items.Contains(v, StringComparer.OrdinalIgnoreCase)) items.Add(v);
                }
            }
            catch
            {
                // 静默容错：网络或表不可用时不崩
            }
            return items.ToArray();
        }

        // 筛选变化 → 自动重载（双向绑定驱动）
        partial void OnSelectedSiteChanged(string value)
        {
            OnFilterChanged();
            if (!_suppressFilterLoad) _ = RefreshTopicCountsAsync();
        }
        partial void OnSelectedDeptChanged(string value)
        {
            OnFilterChanged();
            if (!_suppressFilterLoad) _ = RefreshTopicCountsAsync();
        }
        partial void OnSelectedTypeChanged(string value)
        {
            OnFilterChanged();
            if (!_suppressFilterLoad) _ = RefreshTopicCountsAsync();
        }
        partial void OnSelectedStatusChanged(string value)
        {
            if (value == AssetStatus.Retired)
            {
                ShowRetired = true;
            }
            UpdateViewModeFromFilters();
            OnFilterChanged();
        }
        partial void OnOnlySuspiciousChanged(bool value)
        {
            UpdateViewModeFromFilters();
            OnFilterChanged();
        }
        partial void OnShowRetiredChanged(bool value) => OnFilterChanged();

        private CancellationTokenSource? _searchDebounceCts;

        /// <summary>
        /// 搜索词防抖响应：键入 260ms 后自动执行筛选，免除必须敲回车的阻断感，同时杜绝频繁过滤造成的 UI 微卡顿
        /// </summary>
        partial void OnSearchTextChanged(string value)
        {
            if (_suppressFilterLoad || _disposed) return;
            _searchDebounceCts?.Cancel();
            _searchDebounceCts?.Dispose();
            var cts = new CancellationTokenSource();
            _searchDebounceCts = cts;
            _ = DebounceSearchAsync(cts.Token);
        }

        private async Task DebounceSearchAsync(CancellationToken token)
        {
            try
            {
                await Task.Delay(320, token);
                if (!token.IsCancellationRequested && !_disposed)
                {
                    OnFilterChanged();
                }
            }
            catch (OperationCanceledException) { }
        }

        private void UpdateViewModeFromFilters()
        {
            if (OnlySuspicious)
            {
                CurrentViewMode = LedgerViewMode.Suspicious;
            }
            else if (SelectedStatus == AssetStatus.Retired)
            {
                CurrentViewMode = LedgerViewMode.Retired;
            }
            else if (SelectedStatus == "闲置 / 备用" || SelectedStatus == AssetStatus.InStock || SelectedStatus == AssetStatus.Spare)
            {
                CurrentViewMode = LedgerViewMode.InStockSpare;
            }
            else if (SelectedStatus == AssetStatus.InUse)
            {
                CurrentViewMode = LedgerViewMode.InUse;
            }
            else
            {
                CurrentViewMode = LedgerViewMode.All;
            }
        }

        private void OnFilterChanged()
        {
            if (_suppressFilterLoad) return;
            CurrentPage = 0;
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher != null)
            {
                dispatcher.InvokeAsync(() => LoadAssetsAsync(), System.Windows.Threading.DispatcherPriority.Background);
            }
            else
            {
                _ = LoadAssetsAsync();
            }
        }

        private async Task LoadDashboardAsync()
        {
            try
            {
                // 并发执行 KPI 综合汇总统计与多维专题快速切片聚合统计，往返延时减少 50%
                var kpiTask = _assetRepository.GetKpiStatisticsAsync();
                var topicTask = _assetRepository.GetTopicCountsAsync(SelectedSite, SelectedDept, SelectedType);
                await Task.WhenAll(kpiTask, topicTask);

                DataTable dt = await kpiTask;
                if (dt != null && dt.Rows.Count > 0)
                {
                    DataRow row = dt.Rows[0];
                    Total = row["Total"]?.ToString() ?? "0";
                    InUseCount = row["InUseCount"]?.ToString() ?? "0";
                    InStockCount = row["InStockCount"]?.ToString() ?? "0";
                    SpareCount = row["SpareCount"]?.ToString() ?? "0";
                    if (dt.Columns.Contains("InStockSpareCount") && row["InStockSpareCount"] != DBNull.Value)
                    {
                        InStockSpareCount = row["InStockSpareCount"]?.ToString() ?? "0";
                    }
                    else
                    {
                        int inStock = int.TryParse(InStockCount, out int s) ? s : 0;
                        int spare = int.TryParse(SpareCount, out int sp) ? sp : 0;
                        InStockSpareCount = (inStock + spare).ToString();
                    }
                    RetiredCount = row["RetiredCount"]?.ToString() ?? "0";
                    SuspiciousCount = row["SuspiciousCount"]?.ToString() ?? "0";

                    RebuildDistribution(row);
                }

                // 同步专题快速切片计数值
                var topicCounts = await topicTask;
                ApplyTopicCounts(topicCounts);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("MainViewModel.LoadDashboardAsync KPI 加载失败", ex);
            }
        }

        private async Task RefreshTopicCountsAsync()
        {
            try
            {
                var topicCounts = await _assetRepository.GetTopicCountsAsync(SelectedSite, SelectedDept, SelectedType);
                ApplyTopicCounts(topicCounts);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("MainViewModel.RefreshTopicCountsAsync 专题计数刷新失败", ex);
            }
        }

        private void ApplyTopicCounts(Dictionary<string, int> topicCounts)
        {
            TopicCountAll = topicCounts.GetValueOrDefault("all");
            TopicCountWin10 = topicCounts.GetValueOrDefault("win10");
            TopicCountWin11 = topicCounts.GetValueOrDefault("win11");
            TopicCountLegacyOs = topicCounts.GetValueOrDefault("legacy_os");
            TopicCountHighValueIdle = topicCounts.GetValueOrDefault("high_value_idle");
            TopicCountOverdueAge = topicCounts.GetValueOrDefault("overdue_age");
            TopicCountDepreciated = topicCounts.GetValueOrDefault("depreciated");
            TopicCountOfficeZombie = topicCounts.GetValueOrDefault("office_zombie");
            TopicCountAirGapped = topicCounts.GetValueOrDefault("air_gapped");

            foreach (var opt in TopicOptions)
            {
                if (topicCounts.TryGetValue(opt.Key, out int count))
                {
                    opt.Count = count;
                }
            }
        }

        private const int MaxFastCacheEntries = 32;
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, (DateTime ExpireAt, int Total, List<Asset> List)> _queryFastCache = new();

        /// <summary>
        /// 主动失效内存高速查询缓存（发生数据编辑、转移、退库、删除或刷新时调用）
        /// </summary>
        public void InvalidateFastCache()
        {
            _queryFastCache.Clear();
        }

        private void UpdateStatusSummary()
        {
            NotifyBoardPropertiesChanged();

            string topicDesc = SelectedTopicFilter switch
            {
                "win10" => " · 十代待迁",
                "win11" => " · 十一就绪",
                "incompatible" => " · 硬件淘汰",
                "legacy_os" => " · 停更系统",
                "high_value_idle" => " · 高值闲置",
                "overdue_age" => " · 超期服役",
                "depreciated" => " · 提足折旧",
                "office_zombie" => " · 失联僵尸",
                "air_gapped" => " · 物理隔离",
                _ => ""
            };
            var multiTokens = SearchText.Split(new[] { '\r', '\n', ',', ';', '\t' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                       .Distinct(StringComparer.OrdinalIgnoreCase)
                                       .Where(t => !string.IsNullOrEmpty(t) && t != "输入姓名" && t != "搜索")
                                       .ToList();
            string multiDesc = multiTokens.Count > 1 ? $" · 批量匹配 {multiTokens.Count} 项" : "";
            StatusText = $"共 {TotalCount} 条记录" + (OnlySuspicious ? " · 仅可疑" : "") + topicDesc + multiDesc;
        }

        private string BuildFastCacheKey()
            => $"{CurrentUser.ScopedSite ?? "ALL"}|{SelectedSite}|{SelectedDept}|{SelectedType}|{SelectedStatus}|{ShowRetired}|{SearchText.Trim()}|{OnlySuspicious}|{CurrentPage}|{SelectedPageSize}|{SortColumn}|{SortAscending}|{SelectedTopicFilter}";

        private void ApplyLoadedAssets(int total, List<Asset> list)
        {
            string? preserveSwNo = IsDrawerOpen ? SelectedAsset?.SwNo : null;
            TotalCount = total;
            TargetPageInput = (CurrentPage + 1).ToString();
            Assets.ReplaceAll(list);

            if (!string.IsNullOrEmpty(preserveSwNo))
            {
                var matched = list.FirstOrDefault(a => string.Equals(a.SwNo, preserveSwNo, StringComparison.OrdinalIgnoreCase));
                SelectedAsset = matched;
                MultiSelectedAssets.Clear();
                if (matched != null) MultiSelectedAssets.Add(matched);
                MultiSelectedCount = MultiSelectedAssets.Count;
            }
            else
            {
                SelectedAsset = null;
                MultiSelectedAssets.Clear();
                MultiSelectedCount = 0;
            }
            UpdateStatusSummary();
        }

        private async Task LoadAssetsAsync()
        {
            _queryCts?.Cancel();
            _queryCts?.Dispose();
            _queryCts = new CancellationTokenSource();
            var ct = _queryCts.Token;

            // 0ms 高速读模型缓存命中（同一筛选往返切换即刻呈现，零网络与零 SQL 开销）
            string cacheKey = BuildFastCacheKey();
            if (_queryFastCache.TryGetValue(cacheKey, out var entry) && DateTime.UtcNow < entry.ExpireAt)
            {
                ApplyLoadedAssets(entry.Total, entry.List);
                SetLoading(false);
                return;
            }

            int version = ++_loadVersion;
            SetLoading(true, "正在查询台账数据...");
            try
            {
                var (total, list) = await _assetRepository.GetFilteredAssetsPageCombinedAsync(
                    SelectedSite, SelectedDept, SelectedType, SelectedStatus,
                    ShowRetired, SearchText.Trim(), OnlySuspicious,
                    CurrentPage * SelectedPageSize, SelectedPageSize, SortColumn, SortAscending, SelectedTopicFilter, ct);

                if (version != _loadVersion || ct.IsCancellationRequested) return; // 过期结果丢弃

                // 当前页超出范围（筛选后数据变少）时回退到最后一页并二次获取，并重算最终缓存键避免污染
                int maxPage = Math.Max(0, (total + SelectedPageSize - 1) / SelectedPageSize - 1);
                if (CurrentPage > maxPage)
                {
                    CurrentPage = maxPage;
                    (total, list) = await _assetRepository.GetFilteredAssetsPageCombinedAsync(
                        SelectedSite, SelectedDept, SelectedType, SelectedStatus,
                        ShowRetired, SearchText.Trim(), OnlySuspicious,
                        CurrentPage * SelectedPageSize, SelectedPageSize, SortColumn, SortAscending, SelectedTopicFilter, ct);
                    if (version != _loadVersion || ct.IsCancellationRequested) return;
                }

                string finalCacheKey = BuildFastCacheKey();
                if (_queryFastCache.Count >= MaxFastCacheEntries)
                {
                    DateTime nowUtc = DateTime.UtcNow;
                    foreach (var kv in _queryFastCache)
                    {
                        if (nowUtc >= kv.Value.ExpireAt) _queryFastCache.TryRemove(kv.Key, out _);
                    }
                    if (_queryFastCache.Count >= MaxFastCacheEntries) _queryFastCache.Clear();
                }
                _queryFastCache[finalCacheKey] = (DateTime.UtcNow.AddSeconds(20), total, list);

                ApplyLoadedAssets(total, list);
            }
            catch (OperationCanceledException)
            {
                // 查询被新的输入或切换动作主动取消，无需报错
            }
            catch (Exception ex)
            {
                if (version == _loadVersion && !ct.IsCancellationRequested)
                {
                    StatusText = "加载失败：" + ex.Message;
                }
            }
            finally
            {
                if (version == _loadVersion && !ct.IsCancellationRequested)
                {
                    SetLoading(false);
                }
            }
        }

        private async Task ReloadAsync()
        {
            InvalidateFastCache();
            await Task.WhenAll(LoadDashboardAsync(), LoadAssetsAsync());
        }

        // ==================== 工具栏命令 ====================

        /// <summary>请求把焦点移到搜索框（Ctrl+K；聚焦是 UI 操作，由 View 订阅此事件执行）</summary>
        public event Action? RequestFocusSearch;

        [RelayCommand]
        private async Task SearchAsync()
        {
            _searchDebounceCts?.Cancel();
            await LoadAssetsAsync();
        }

        [RelayCommand]
        private void FocusSearch() => RequestFocusSearch?.Invoke();

        [RelayCommand]
        private async Task RefreshAsync() => await ReloadAsync();

        /// <summary>重复序列号检测：列出同一序列号对应多条资产的记录，合并或编辑后自动刷新主台账</summary>
        [RelayCommand]
        private async Task ShowDuplicateSerialsAsync()
        {
            var win = new DuplicateSerialsWindow();
            win.ShowDialogCentered();
            if (win.HasMergedOrEdited)
            {
                await ReloadAsync();
            }
        }

        /// <summary>批量导入：打开 Excel 批量导入资产台账向导并在完成后刷新台账</summary>
        [RelayCommand]
        private async Task ImportAsync()
        {
            if (new ImportWindow().ShowDialogCentered() == true)
            {
                await ReloadAsync();
            }
        }

        /// <summary>导出报表：按当前筛选条件导出全量 CSV（与 WinForms 版口径一致）</summary>
        [RelayCommand]
        private async Task ExportReportAsync()
        {
            try
            {
                List<Asset> list = await _assetRepository.GetFilteredAssetListAsync(
                    SelectedSite, SelectedDept, SelectedType, SelectedStatus,
                    ShowRetired, SearchText.Trim(), OnlySuspicious,
                    sortColumn: SortColumn, sortAscending: SortAscending, topicFilter: SelectedTopicFilter);

                if (list.Count == 0)
                {
                    MessageBox.Show("当前筛选条件下没有数据可以导出！", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                Microsoft.Win32.SaveFileDialog sfd = new()
                {
                    Filter = "Excel 工作簿 (*.xlsx)|*.xlsx|CSV 表格文件 (*.csv)|*.csv",
                    FileName = $"ComputerList_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
                };

                if (sfd.ShowDialog() != true) return;

                await ExportWithProgressAsync(list, sfd.FileName, "导出资产台账 (ComputerList)");
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 统一异步动感导出调度：自适应快慢任务，数据较少走顶部轻量指示符，数据较多走 ProgressDialog 动感进度窗口
        /// </summary>
        private async Task ExportWithProgressAsync(List<Asset> list, string filePath, string title)
        {
            if (list.Count == 0) return;

            // 极速模式（数据量 <= 50 条，通常 200ms 内瞬间完成）：不弹窗打扰用户，采用顶部轻量指示符与状态栏通知
            if (list.Count <= 50)
            {
                SetLoading(true, $"正在导出 {list.Count} 条数据...", progress: 30, isDeterminate: true);
                try
                {
                    await Task.Run(() => InventoryExcelExporter.Export(list, filePath));
                    SetLoading(true, $"导出完成 100%", progress: 100, isDeterminate: true);
                    await Task.Delay(300);
                    StatusText = $"✓ 成功导出 {list.Count} 条台账至 {System.IO.Path.GetFileName(filePath)}";
                    MessageBox.Show($"台账数据导出成功！共导出 {list.Count} 条记录。\n已采用《ComputerList》标准模板！", "导出成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                finally
                {
                    SetLoading(false);
                }
                return;
            }

            // 批量大量模式：弹出现代化动感流光进度条对话框，在 ContentRendered 后启动导出彻底消除 ShowDialog 竞态
            var dlg = new ProgressDialog(title, "正在准备数据环境与模板...");
            dlg.SetSafeOwner();
            dlg.RunOnShow(progress => Task.Run(() => InventoryExcelExporter.Export(list, filePath, progress)));

            bool? ok = dlg.ShowDialog();
            if (ok == true)
            {
                StatusText = $"✓ 成功导出 {list.Count} 条台账至 {System.IO.Path.GetFileName(filePath)}";
            }
            else if (dlg.WorkException != null)
            {
                AppLogger.Error("MainViewModel.ExportWithProgressAsync 导出失败", dlg.WorkException);
                StatusText = "导出失败";
                MessageBox.Show("导出失败：" + dlg.WorkException.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>CSV 单元格转义：RFC4180 引号包裹 + 防 Excel 公式注入（与共享 CsvUtils 一致）</summary>
        private static string CsvEscape(string value) => CsvUtils.Escape(value);

        /// <summary>登记设备报修：预填选中设备的资产编号（需要编辑权限，提交成功后刷新主台账）</summary>
        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private async Task ReportWorkOrderAsync(Asset? asset)
        {
            if (asset == null) return;
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("登记设备报修需要资产编辑权限，当前账号无权操作！", "权限不足",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (new WorkOrderWindow(asset.SwNo).ShowDialogCentered() == true)
            {
                await ReloadAsync();
            }
        }

        [RelayCommand]
        private void ToggleSidebar()
        {
            IsSidebarCollapsed = !IsSidebarCollapsed;
        }

        [RelayCommand]
        private async Task AddAssetAsync()
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("新增资产设备需要资产编辑权限，当前账号无权操作！", "权限不足",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            AssetEditWindow addWin = new();
            if (addWin.ShowDialogCentered() == true)
            {
                await ReloadAsync();
            }
        }

        // ==================== 右键命令 ====================

        private bool CanEditAsset(Asset? asset) => asset != null && IsAdmin;

        [RelayCommand(CanExecute = nameof(CanEditAsset))]
        private async Task EditAssetAsync(Asset? asset)
        {
            if (asset == null || !IsAdmin) return;

            AssetEditWindow editWin = new(asset.SwNo);
            if (editWin.ShowDialogCentered() == true)
            {
                await ReloadAsync();
            }
        }

        [RelayCommand(CanExecute = nameof(CanEditAsset))]
        private async Task SyncDiscoveryAsync(Asset? asset)
        {
            if (asset == null || !IsAdmin) return;

            bool ok = await _assetRepository.SyncDiscoveryToLedgerAsync(asset.SwNo, CurrentUser.RealName ?? "管理员");
            if (ok)
            {
                MessageBox.Show($"资产【{asset.SwNo}】已成功同步最新采集配置与责任人！", "同步成功",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                await ReloadAsync();
            }
            else
            {
                MessageBox.Show($"资产【{asset.SwNo}】无待同步的采集差异或同步失败。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void CopyAsset(Asset? asset)
        {
            if (asset == null) return;

            StringBuilder sb = new();
            sb.AppendLine($"资产编号：{asset.SwNo}");
            sb.AppendLine($"姓名：{asset.OwnerName}");
            sb.AppendLine($"使用部门：{asset.Department}");
            sb.AppendLine($"主机名：{asset.HostName}");
            sb.AppendLine($"状态：{asset.Status}");
            sb.AppendLine($"设备类型：{asset.DeviceType}");
            sb.AppendLine($"厂区：{asset.Site}");
            sb.AppendLine($"品牌：{asset.Brand}");
            sb.AppendLine($"型号：{asset.Model}");
            sb.AppendLine($"序列号：{asset.HostSN}");
            sb.AppendLine($"处理器：{asset.Processor}");
            sb.AppendLine($"内存：{asset.RAM}");
            sb.AppendLine($"硬盘：{asset.HardDisk}");
            sb.AppendLine($"操作系统：{asset.OS}");
            sb.AppendLine($"防毒软件：{asset.Antivirus}");
            sb.AppendLine($"购买日期：{asset.BuyDate}");
            sb.AppendLine($"名称：{asset.AssetName}");
            sb.AppendLine($"IP地址：{asset.IPAddress}");
            sb.AppendLine($"楼层：{asset.Floor}");

            try
            {
                Clipboard.SetText(sb.ToString().TrimEnd());
                MessageBox.Show("设备信息已复制到剪贴板！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("复制到剪贴板失败（剪贴板可能被其他程序占用）：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void CopyIp(Asset? asset)
        {
            if (HasMultiSelection && MultiSelectedAssets.Count > 1)
            {
                BatchCopyIps();
                return;
            }

            asset ??= SelectedAsset;
            if (asset == null) return;
            string ip = (asset.IPAddress ?? "").Trim();
            if (string.IsNullOrEmpty(ip))
            {
                MessageBox.Show($"设备【{asset.SwNo}】尚未登记或采集到 IP 地址！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                Clipboard.SetText(ip);
                StatusText = $"已复制设备【{asset.SwNo}】IP 地址：{ip}";
            }
            catch (Exception ex)
            {
                StatusText = $"复制 IP 失败：{ex.Message}";
            }
        }

        /// <summary>批量复制所选设备的 IP 地址（换行分隔，去重并过滤空值）</summary>
        [RelayCommand(CanExecute = nameof(HasMultiSelection))]
        private void BatchCopyIps()
        {
            if (MultiSelectedAssets.Count == 0) return;

            var ipList = MultiSelectedAssets
                .Select(a => (a.IPAddress ?? "").Trim())
                .Where(ip => !string.IsNullOrEmpty(ip))
                .SelectMany(ip => ip.Split(new[] { ',', ';', ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (ipList.Count == 0)
            {
                MessageBox.Show("所选设备均未登记或采集到有效的 IP 地址！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string text = string.Join(Environment.NewLine, ipList);
            try
            {
                Clipboard.SetText(text);
                StatusText = $"已批量复制 {ipList.Count} 个唯一 IP 地址至剪贴板（换行分隔）";
            }
            catch (Exception ex)
            {
                StatusText = $"批量复制 IP 失败：{ex.Message}";
            }
        }

        /// <summary>对所选设备发起即时 ICMP Ping 连通性测试并反馈 RTT / TTL</summary>
        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private async Task PingAssetAsync(Asset? asset)
        {
            asset ??= SelectedAsset;
            if (asset == null) return;
            string rawIp = (asset.IPAddress ?? "").Trim();
            if (string.IsNullOrEmpty(rawIp))
            {
                MessageBox.Show($"设备【{asset.SwNo}】未登记或采集到 IP 地址，无法执行 Ping 探测！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var target = rawIp.Split(new[] { ',', ';', ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (string.IsNullOrEmpty(target)) return;

            StatusText = $"正在 Ping 探测 {target} ({asset.SwNo})...";
            try
            {
                using var ping = new System.Net.NetworkInformation.Ping();
                var reply = await ping.SendPingAsync(target, 2000);
                if (reply.Status == System.Net.NetworkInformation.IPStatus.Success)
                {
                    StatusText = $"✓ Ping {target} ({asset.SwNo}) 连通正常：往返延时 = {reply.RoundtripTime} ms，TTL = {reply.Options?.Ttl}";
                }
                else
                {
                    StatusText = $"✕ Ping {target} ({asset.SwNo}) 探测失败：{reply.Status}";
                }
            }
            catch (Exception ex)
            {
                StatusText = $"✕ Ping {target} ({asset.SwNo}) 异常：{ex.Message}";
            }
        }

        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void ShowLogHistory(Asset? asset)
        {
            if (asset == null) return;
            new LogHistoryWindow(asset.SwNo).ShowDialogCentered();
        }

        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private async Task TransferAssetAsync(Asset? asset)
        {
            if (asset == null) return;

            // 与批量转移一致：转移会改写责任人/部门，属管理员写操作
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("设备转移为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            TransferWindow transferWin = new(asset.SwNo);
            if (transferWin.ShowDialogCentered() == true)
            {
                await ReloadAsync();
            }
        }

        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private async Task QuickDeprovisionAsync(Asset? asset)
        {
            asset ??= SelectedAsset;
            if (asset == null) return;

            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("资产退库为管理员功能，当前账号无权操作！", "无权限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string oldOwner = string.IsNullOrWhiteSpace(asset.OwnerName) ? "无使用人" : asset.OwnerName;
            var confirm = MessageBox.Show(
                $"确定要为【{oldOwner}】办理设备【{asset.SwNo}】的归还退库吗？\n\n" +
                $"• 资产状态将流转为：【闲置】\n" +
                $"• 原负责人【{oldOwner}】将自动解绑\n" +
                $"• 系统将自动记录交接审计履历",
                "归还退库确认", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                // 1. 更新责任人为空
                await _assetRepository.UpdateOwnerAsync(asset.SwNo, "", CurrentUser.RealName ?? "IT管理员");
                // 2. 状态变更为闲置并记录日志
                await _assetRepository.BatchUpdateStatusAsync(new[] { asset.SwNo }, "闲置", CurrentUser.RealName ?? "IT管理员");

                // 3. 重新加载
                await ReloadAsync();
                MessageBox.Show($"设备【{asset.SwNo}】已成功办理归还退库，状态已更新为【闲置】！", "退库成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("办理退库异常：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void ShowQrCode(Asset? asset)
        {
            if (asset == null) return;
            if (MultiSelectedAssets.Count > 1)
            {
                new QrCodeWindow(MultiSelectedAssets.Select(a => a.SwNo).Distinct().ToList()).ShowDialogCentered();
            }
            else
            {
                new QrCodeWindow(asset.SwNo).ShowDialogCentered();
            }
        }

        private bool CanRetireAsset(Asset? asset) => asset != null && IsAdmin;

        [RelayCommand(CanExecute = nameof(CanRetireAsset))]
        private async Task RetireAssetAsync(Asset? asset)
        {
            if (asset == null || !IsAdmin) return;

            if (MessageBox.Show($"你确定要将【{asset.OwnerName}】名下的设备【{asset.SwNo}】作废吗？",
                    "报废确认", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                // 状态更新与报废日志在同一事务内完成（AssetRepository.RetireAssetAsync）
                bool ok = await _assetRepository.RetireAssetAsync(asset.SwNo, CurrentUser.RealName ?? "IT管理员");
                if (ok)
                {
                    MessageBox.Show("操作成功！该设备已标记为报废。", "成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    await ReloadAsync();
                }
                else
                {
                    MessageBox.Show("操作失败，该设备可能已被删除或已处于报废状态。", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("状态更新失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool CanDeleteAsset(Asset? asset) => asset != null && IsAdmin;

        [RelayCommand(CanExecute = nameof(CanDeleteAsset))]
        private async Task DeleteAssetAsync(Asset? asset)
        {
            if (asset == null || !IsAdmin) return;

            if (MessageBox.Show($"确定要将【{asset.OwnerName}】的设备【{asset.SwNo}】移入回收站吗？\n" +
                                "移入回收站后设备将不再显示在资产列表中，可在回收站中恢复或彻底删除。",
                    "移入回收站", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                int rows = await _assetRepository.SoftDeleteAssetAsync(asset.SwNo);
                if (rows > 0)
                {
                    await SqlHelper.WriteLogAsync(asset.SwNo, "删除设备",
                        "设备移入回收站", CurrentUser.RealName ?? "IT管理员");
                    MessageBox.Show("操作成功！该设备已移入回收站。", "成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    await ReloadAsync();
                }
                else
                {
                    MessageBox.Show("操作失败，可能设备已被删除。", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("删除失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==================== 侧边导航 / 退出 ====================

        /// <summary>通用判断：参数是否指向一台选中的设备（供复制/履历/转移/二维码等命令复用）</summary>
        private static bool HasSelectedAsset(Asset? asset) => asset != null;

        /// <summary>
        /// 侧边导航可用性：需要选中设备的入口（设备转移/二维码/变更履历）在表格无选中时禁用（置灰），
        /// 选中后自动点亮。其余入口始终可用。
        /// </summary>
        private bool CanNavigate(string? moduleTag)
        {
            return moduleTag is not ("transfer" or "qrCode" or "logHistory") || SelectedAsset != null;
        }

        [RelayCommand(CanExecute = nameof(CanNavigate))]
        private async Task NavigateAsync(string? moduleTag)
        {
            if (string.IsNullOrWhiteSpace(moduleTag)) return;

            // 1. 若为现代化工作台或电脑台账，执行 SPA 视图平滑切换
            if (WorkbenchHost.IsWorkbench(moduleTag) || moduleTag == "ledger")
            {
                SwitchToWorkbench(moduleTag);
                return;
            }

            // 2. 若为动作对话框，办理具体业务弹窗
            switch (moduleTag)
            {
                case "import":
                    // 批量导入为管理员功能（侧栏已隐藏，此处为入口二重保险）
                    if (!CurrentUser.IsAdmin)
                    {
                        MessageBox.Show("批量导入为管理员功能，当前账号无权使用！", "无权限",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    if (new ImportWindow().ShowDialogCentered() == true)
                    {
                        await ReloadAsync();
                    }
                    return;
                case "changePwd":
                    new ChangePasswordWindow().ShowDialogCentered();
                    return;
                case "workOrder":
                    new WorkOrderWindow().ShowDialogCentered();
                    return;
                case "transfer":
                    // 表格已选中设备 → 直接办理转移（与右键菜单一致）；否则给出指引
                    if (SelectedAsset != null)
                    {
                        await TransferAssetAsync(SelectedAsset);
                        return;
                    }
                    break;
                case "qrCode":
                    if (SelectedAsset != null)
                    {
                        ShowQrCode(SelectedAsset);
                        return;
                    }
                    break;
                case "logHistory":
                    if (SelectedAsset != null)
                    {
                        ShowLogHistory(SelectedAsset);
                        return;
                    }
                    break;
                default:
                    MessageBox.Show("该模块尚未实现。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
            }

            // 无选中设备时给出可操作指引（而非仅告知“只能右键”）
            MessageBox.Show("请先在资产表格中选中一台设备，再点击本入口；\n或在表格中直接右键该设备，从菜单选择对应操作。",
                "提示", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        /// <summary>
        /// 切换当前激活的工作台视图，更新顶部标题、说明及图标，并通知主窗口路由器挂载工作台
        /// </summary>
        public void SwitchToWorkbench(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return;

            // 管理员专属工作台路由级 RBAC 兜底拦截（防止通过命令面板或历史栈越权访问）
            if (!CurrentUser.IsAdmin && tag is ("recycleBin" or "userManagement" or "classification" or "discovery" or "agentConsole"))
            {
                MessageBox.Show("该工作台为管理员专属模块，当前账号无权访问！", "权限不足",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string previousTag = CurrentModuleTag;

            if (!_isNavigatingHistory)
            {
                if (!string.IsNullOrEmpty(CurrentModuleTag) && CurrentModuleTag != tag)
                {
                    _navigationBackStack.Push(CurrentModuleTag);
                    _navigationForwardStack.Clear();
                }
            }

            CurrentModuleTag = tag;
            CurrentModuleSubtitle = string.Empty;
            switch (tag)
            {
                case "ledger":
                    CurrentModuleTitle = "终端";
                    CurrentModuleIcon = "IconLedger";
                    break;
                case "globalSoftware":
                    CurrentModuleTitle = "授权";
                    CurrentModuleIcon = "IconSoftware";
                    break;
                case "dashboard":
                    CurrentModuleTitle = "大盘";
                    CurrentModuleIcon = "IconChart";
                    break;
                case "networkDevices":
                    CurrentModuleTitle = "网络";
                    CurrentModuleIcon = "IconNetwork";
                    break;
                case "opsNavigation":
                    CurrentModuleTitle = "监控";
                    CurrentModuleIcon = "IconPortal";
                    break;
                case "serviceMonitor":
                    CurrentModuleTitle = "监控";
                    CurrentModuleIcon = "IconPulse";
                    break;
                case "inventory":
                    CurrentModuleTitle = "盘点";
                    CurrentModuleIcon = "IconInventory";
                    break;
                case "knowledgeBase":
                    CurrentModuleTitle = "知识";
                    CurrentModuleIcon = "IconBook";
                    break;
                case "recycleBin":
                    CurrentModuleTitle = "回收站";
                    CurrentModuleIcon = "IconTrash";
                    break;
                case "userManagement":
                    CurrentModuleTitle = "用户";
                    CurrentModuleIcon = "IconUsers";
                    break;
                case "discovery":
                    CurrentModuleTitle = "扫描";
                    CurrentModuleIcon = "IconScan";
                    break;
                case "agentConsole":
                    CurrentModuleTitle = "探针";
                    CurrentModuleIcon = "IconUpload";
                    break;
                case "anomalies":
                    CurrentModuleTitle = "预警";
                    CurrentModuleIcon = "IconScan";
                    break;
                case "pivot":
                    CurrentModuleTitle = "透视";
                    CurrentModuleIcon = "IconChart";
                    break;
                case "trends":
                    CurrentModuleTitle = "趋势";
                    CurrentModuleIcon = "IconChart";
                    break;
                case "consumables":
                    CurrentModuleTitle = "耗材";
                    CurrentModuleIcon = "IconBox";
                    break;
                case "osMigration":
                    CurrentModuleTitle = "迁移";
                    CurrentModuleIcon = "IconSettings";
                    break;
                case "assetReutilization":
                    CurrentModuleTitle = "盘活";
                    CurrentModuleIcon = "IconTransfer";
                    break;
                case "classification":
                    CurrentModuleTitle = "分类";
                    CurrentModuleIcon = "IconSettings";
                    break;
                case "usbAudit":
                    CurrentModuleTitle = "取证";
                    CurrentModuleIcon = "IconBox";
                    break;
                case "statusGovernance":
                    CurrentModuleTitle = "状态";
                    CurrentModuleIcon = "IconSettings";
                    break;
                case "workOrders":
                    CurrentModuleTitle = "工单";
                    CurrentModuleIcon = "IconWorkOrder";
                    break;
                case "offboarding":
                    CurrentModuleTitle = "退库";
                    CurrentModuleIcon = "IconUsers";
                    break;
            }

            SetLoading(true, $"正在载入 {CurrentModuleTitle}...");
            try
            {
                RequestNavigateView?.Invoke(tag);
            }
            finally
            {
                SetLoading(false);
            }
            UpdateCanNavigateState();

            // 从可能修改主台账的工作台（回收站/离职退库/扫描归并/状态治理/盘点/工单）返回终端台账时，自动失效缓存并刷新
            if (tag == "ledger" && previousTag is ("recycleBin" or "offboarding" or "discovery" or "statusGovernance" or "inventory" or "workOrders"))
            {
                _ = ReloadAsync();
            }
        }

        public void UpdateCanNavigateState()
        {
            CanGoBack = IsDrawerOpen || _navigationBackStack.Count > 0 || (CurrentModuleTag != "ledger" && !string.IsNullOrEmpty(CurrentModuleTag));
            CanGoForward = _navigationForwardStack.Count > 0;
        }

        [RelayCommand]
        public void GoBack()
        {
            if (IsDrawerOpen)
            {
                IsDrawerOpen = false;
                return;
            }

            if (_navigationBackStack.Count > 0)
            {
                string prevTag = _navigationBackStack.Pop();
                if (!string.IsNullOrEmpty(CurrentModuleTag))
                {
                    _navigationForwardStack.Push(CurrentModuleTag);
                }
                _isNavigatingHistory = true;
                try
                {
                    SwitchToWorkbench(prevTag);
                }
                finally
                {
                    _isNavigatingHistory = false;
                }
            }
            else if (CurrentModuleTag != "ledger" && !string.IsNullOrEmpty(CurrentModuleTag))
            {
                _navigationForwardStack.Push(CurrentModuleTag);
                _isNavigatingHistory = true;
                try
                {
                    SwitchToWorkbench("ledger");
                }
                finally
                {
                    _isNavigatingHistory = false;
                }
            }
            UpdateCanNavigateState();
        }

        [RelayCommand]
        public void GoForward()
        {
            if (_navigationForwardStack.Count > 0)
            {
                string nextTag = _navigationForwardStack.Pop();
                if (!string.IsNullOrEmpty(CurrentModuleTag))
                {
                    _navigationBackStack.Push(CurrentModuleTag);
                }
                _isNavigatingHistory = true;
                try
                {
                    SwitchToWorkbench(nextTag);
                }
                finally
                {
                    _isNavigatingHistory = false;
                }
            }
            UpdateCanNavigateState();
        }

        [RelayCommand]
        private void Exit() => Application.Current.Shutdown();
    }

    /// <summary>抽屉「关联资产」行的简要信息</summary>
    public class RelationBrief
    {
        public string Direction { get; set; } = "";
        public string RelatedSwNo { get; set; } = "";
        public string AssetName { get; set; } = "";
        public string DeviceType { get; set; } = "";
        public string OwnerName { get; set; } = "";
        public string RelationType { get; set; } = "";
    }

    /// <summary>AI Copilot 智能资产诊断与决策条目</summary>
    public class AiAssetInsightItem
    {
        public string Category { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;
        public string TagColor { get; set; } = "#3B82F6";
        public string TagBg { get; set; } = "#1F3B82F6";
        public string Icon { get; set; } = "AI";
    }

    /// <summary>台账情境化视图模式（由 KPI 卡片或状态选择驱动，自适应表格列展示）</summary>
    public enum LedgerViewMode
    {
        All,          // 全生命周期标准全景视图
        InUse,        // 在用终端视图（突出人员、部门、IP、楼层）
        InStockSpare, // 闲置/备用发机视图（突出库存位置、硬件配置，隐藏无意义的使用人和IP）
        Retired,      // 报废残值视图（突出原使用人、原部门、报废时间，隐藏IP和硬件）
        Suspicious    // 比对异常视图（突出采集比对变动与最新发现时间）
    }
}
