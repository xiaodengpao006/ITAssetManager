This file is a merged representation of a subset of the codebase, containing specifically included files, combined into a single document by Repomix.

# File Summary

## Purpose
This file contains a packed representation of a subset of the repository's contents that is considered the most important context.
It is designed to be easily consumable by AI systems for analysis, code review,
or other automated processes.

## File Format
The content is organized as follows:
1. This summary section
2. Repository information
3. Directory structure
4. Repository files (if enabled)
5. Multiple file entries, each consisting of:
  a. A header with the file path (## File: path/to/file)
  b. The full contents of the file in a code block

## Usage Guidelines
- This file should be treated as read-only. Any changes should be made to the
  original repository files, not this packed version.
- When processing this file, use the file path to distinguish
  between different files in the repository.
- Be aware that this file may contain sensitive information. Handle it with
  the same level of security as you would the original repository.

## Notes
- Some files may have been excluded based on .gitignore rules and Repomix's configuration
- Binary files are not included in this packed representation. Please refer to the Repository Structure section for a complete list of file paths, including binary files
- Only files matching these patterns are included: **/*View*.xaml, **/*View*.xaml.cs, **/*ViewModel*.cs
- Files matching patterns in .gitignore are excluded
- Files matching default ignore patterns are excluded
- Files are sorted by Git change count (files with more changes are at the bottom)

# Directory Structure
```
ITAssetManager.Wpf/
  ViewModels/
    AssetEditViewModel.cs
    MainViewModel.cs
```

# Files

## File: ITAssetManager.Wpf/ViewModels/AssetEditViewModel.cs
```csharp
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Windows;
using ITAssetManager;

namespace ITAssetManager.Wpf.ViewModels
{
    /// <summary>
    /// 新增/编辑设备 的 ViewModel（MVVM 改造示范）。
    /// - 所有表单字段：ObservableProperty（双向绑定，输入即更新）
    /// - 保存/取消：RelayCommand（命令，不再用 Click 事件）
    /// - 下拉选项：ItemsSource + SelectedItem 绑定
    /// - 网络设备字段显隐：由 DeviceType 派生的 IsNetworkDevice（NotifyPropertyChangedFor 联动）
    /// - 与仓储交互：完全在 ViewModel 中完成，View 只做显示
    /// </summary>
    public partial class AssetEditViewModel : ObservableObject
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly DictRepository _dictRepository = new();

        private readonly string? _editSwNo;

        /// <summary>保存成功后请求窗口关闭（View 订阅此事件）</summary>
        public event Action? RequestClose;

        public AssetEditViewModel(string? editSwNo = null)
        {
            _editSwNo = editSwNo;
            SwNo = editSwNo ?? "";
            ModeTitle = editSwNo == null ? "添加设备" : $"编辑设备 - [{editSwNo}]";
            SaveButtonText = editSwNo == null ? "确认保存" : "确认修改";
            IsReadOnly = editSwNo != null;
        }

        // ==================== 表单字段（双向绑定） ====================

        [ObservableProperty]
        private string modeTitle;

        [ObservableProperty]
        private string saveButtonText;

        [ObservableProperty]
        private bool isReadOnly;

        [ObservableProperty]
        private string swNo = "";

        [ObservableProperty]
        private string site = "";

        [ObservableProperty]
        private string department = "";

        [ObservableProperty]
        private string brand = "";

        [ObservableProperty]
        private string model = "";

        [ObservableProperty]
        private string ownerName = "";

        [ObservableProperty]
        private string status = "";

        [ObservableProperty]
        private string hostSN = "";

        [ObservableProperty]
        private string hostName = "";

        [ObservableProperty]
        private string processor = "";

        [ObservableProperty]
        private string ram = "";

        [ObservableProperty]
        private string hardDisk = "";

        [ObservableProperty]
        private string os = "";

        [ObservableProperty]
        private string antivirus = "";

        [ObservableProperty]
        private DateTime? buyDate = DateTime.Today;

        [ObservableProperty]
        private string assetName = "";

        [ObservableProperty]
        private string ipAddress = "";

        [ObservableProperty]
        private string floor = "";

        /// <summary>设备类型是否为网络设备 → 控制"名称/IP/楼层"分组显隐（DeviceType 变化时联动通知）</summary>
        [NotifyPropertyChangedFor(nameof(IsNetworkDevice))]
        [ObservableProperty]
        private string deviceType = "";

        public bool IsNetworkDevice
            => AssetDeviceTypes.NetworkTypes.Contains(DeviceType);

        // ==================== 下拉选项（ItemsSource） ====================

        [ObservableProperty]
        private ObservableCollection<string> deviceTypeOptions = new();

        [ObservableProperty]
        private ObservableCollection<string> statusOptions = new();

        [ObservableProperty]
        private ObservableCollection<string> siteOptions = new();

        [ObservableProperty]
        private ObservableCollection<string> departmentOptions = new();

        [ObservableProperty]
        private ObservableCollection<string> brandOptions = new();

        [ObservableProperty]
        private ObservableCollection<string> antivirusOptions = new();

        // ==================== 加载数据 ====================

        /// <summary>窗口 Loaded 时调用：先加载下拉选项，编辑模式再回填资产数据</summary>
        public async Task InitializeAsync()
        {
            await LoadOptionsAsync();

            if (!string.IsNullOrEmpty(_editSwNo))
            {
                await LoadAssetAsync(_editSwNo);
            }
        }

        private async Task LoadOptionsAsync()
        {
            try
            {
                DeviceTypeOptions = ToCollection(await MergeDictAndDistinctAsync(
                    DictRepository.TypeDeviceType, "Device_Type"));
                // 状态/厂区与主界面筛选同口径：字典 + 台账历史值合并（否则历史非字典值编辑时下拉空白），
                // 字典为空时仍回退内置规范值兜底
                StatusOptions = ToCollection(await MergeDictAndDistinctAsync(
                    DictRepository.TypeStatus, "STATUS",
                    new[] { AssetStatus.InUse, AssetStatus.InStock, AssetStatus.Spare,
                            AssetStatus.InRepair, AssetStatus.Borrowed, AssetStatus.Retired }));
                SiteOptions = ToCollection(await MergeDictAndDistinctAsync(
                    DictRepository.TypeSite, "Site", new[] { "BGX", "TRP", "BPS" }));
                DepartmentOptions = ToCollection(await MergeDictAndDistinctAsync(
                    DictRepository.TypeDepartment, "Department"));
                BrandOptions = ToCollection(await MergeDictAndDistinctAsync(
                    DictRepository.TypeBrand, "Brand"));
                AntivirusOptions = ToCollection(new[] { "ESET", "CheckPoint" });  // 与 WinForms 版硬编码项一致
            }
            catch (Exception ex)
            {
                Console.WriteLine("下拉值加载失败：" + ex.Message);
            }
        }

        private async Task LoadAssetAsync(string swNo)
        {
            Asset? asset = await _assetRepository.GetAssetBySwNoAsync(swNo);
            if (asset == null) return;

            SwNo = asset.SwNo ?? "";
            Site = asset.Site ?? "";
            Department = asset.Department ?? "";
            DeviceType = asset.DeviceType ?? "";
            Brand = asset.Brand ?? "";
            Model = asset.Model ?? "";
            OwnerName = asset.OwnerName ?? "";
            Status = asset.Status ?? "";
            HostSN = asset.HostSN ?? "";
            HostName = asset.HostName ?? "";
            Processor = asset.Processor ?? "";
            Ram = asset.RAM ?? "";
            HardDisk = asset.HardDisk ?? "";
            Os = asset.OS ?? "";
            Antivirus = asset.Antivirus ?? "";
            AssetName = asset.AssetName ?? "";
            IpAddress = asset.IPAddress ?? "";
            Floor = asset.Floor ?? "";

            // 台账购买日期为空时保持 null（绝不能回退到初始的“今天”，否则编辑一次就把空日期写成今天）
            BuyDate = DateTime.TryParse(asset.BuyDate, out DateTime buy) ? buy : (DateTime?)null;
        }

        private static ObservableCollection<string> ToCollection(IEnumerable<string> items)
            => new(items);

        private static async Task<string[]> MergeDictAndDistinctAsync(string dictType, string column, string[]? fallback = null)
        {
            List<string> items = new();
            foreach (string v in await new DictRepository().GetItemsAsync(dictType))
            {
                if (!items.Contains(v)) items.Add(v);
            }
            // 字典为空时回退内置规范值，保证下拉不至于空白
            if (items.Count == 0 && fallback != null) items.AddRange(fallback);
            try
            {
                System.Data.DataTable dt = await new AssetRepository().GetDistinctOptionsAsync(column);
                foreach (System.Data.DataRow row in dt.Rows)
                {
                    string? v = row["OptionValue"]?.ToString();
                    if (!string.IsNullOrEmpty(v) && !items.Contains(v)) items.Add(v);
                }
            }
            catch
            {
                // 历史值合并失败不影响字典值
            }
            return items.ToArray();
        }

        // ==================== 命令 ====================

        [RelayCommand]
        private void Cancel()
        {
            RequestClose?.Invoke();
        }

        [RelayCommand]
        private async Task SaveAsync()
        {
            // 保存兜底拦截：新增/编辑为管理员功能（入口层已控制，此处防绕过）
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("新增/编辑资产为管理员功能，当前账号无权操作！", "无权限",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string swNo = SwNo.Trim();
            if (string.IsNullOrEmpty(swNo))
            {
                MessageBox.Show("请输入资产编号！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (string.IsNullOrEmpty(OwnerName.Trim()))
            {
                MessageBox.Show("请输入姓名！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 状态机约束：报废为终态，禁止从报废改回其他状态（逆向流转需业务确认，不在此放开）
            if (_editSwNo != null)
            {
                Asset? current = await _assetRepository.GetAssetBySwNoAsync(_editSwNo);
                if (current != null && current.Status == AssetStatus.Retired && Status != AssetStatus.Retired)
                {
                    MessageBox.Show("该设备已【报废】，不能改为其他状态。", "状态机限制",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            // 业务不变量：在用设备必须登记使用部门（使用人已有全局必填校验）
            if (Status == AssetStatus.InUse && string.IsNullOrEmpty(Department.Trim()))
            {
                MessageBox.Show("【在用】状态的设备必须填写使用部门！", "校验失败",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Asset newAsset = new Asset
            {
                SwNo = swNo,
                Site = Site,
                Department = Department.Trim(),
                DeviceType = DeviceType,
                Brand = Brand.Trim(),
                Model = Model.Trim(),
                OwnerName = OwnerName.Trim(),
                HostSN = HostSN.Trim(),
                HostName = HostName.Trim(),
                Processor = Processor.Trim(),
                RAM = Ram.Trim(),
                HardDisk = HardDisk.Trim(),
                OS = Os.Trim(),
                Antivirus = Antivirus,
                Status = Status,
                BuyDate = BuyDate?.ToString("yyyy-MM-dd") ?? "",
                AssetName = AssetName.Trim(),
                IPAddress = IpAddress.Trim(),
                Floor = Floor.Trim()
            };

            try
            {
                bool success;
                if (_editSwNo == null)
                {
                    success = await _assetRepository.AddAssetAsync(newAsset, CurrentUser.RealName ?? "IT管理员");
                    if (success)
                    {
                        MessageBox.Show("设备信息完整录入成功！", "入库成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                else
                {
                    Asset? oldAsset = await _assetRepository.GetAssetBySwNoAsync(_editSwNo);
                    if (oldAsset == null)
                    {
                        MessageBox.Show("错误：未找到该设备记录！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    List<string> changeList = new();
                    // diff 覆盖全部可编辑字段（与表单字段一一对应），避免“改了硬件但履历写未修改”
                    AddChange(changeList, "厂区", oldAsset.Site, newAsset.Site);
                    AddChange(changeList, "部门", oldAsset.Department, newAsset.Department);
                    AddChange(changeList, "设备类型", oldAsset.DeviceType, newAsset.DeviceType);
                    AddChange(changeList, "姓名", oldAsset.OwnerName, newAsset.OwnerName);
                    AddChange(changeList, "状态", oldAsset.Status, newAsset.Status);
                    AddChange(changeList, "序列号", oldAsset.HostSN, newAsset.HostSN);
                    AddChange(changeList, "主机名", oldAsset.HostName, newAsset.HostName);
                    AddChange(changeList, "品牌", oldAsset.Brand, newAsset.Brand);
                    AddChange(changeList, "型号", oldAsset.Model, newAsset.Model);
                    AddChange(changeList, "处理器", oldAsset.Processor, newAsset.Processor);
                    AddChange(changeList, "内存", oldAsset.RAM, newAsset.RAM);
                    AddChange(changeList, "硬盘", oldAsset.HardDisk, newAsset.HardDisk);
                    AddChange(changeList, "操作系统", oldAsset.OS, newAsset.OS);
                    AddChange(changeList, "防毒软件", oldAsset.Antivirus, newAsset.Antivirus);
                    AddChange(changeList, "购买日期", oldAsset.BuyDate, newAsset.BuyDate);
                    AddChange(changeList, "名称", oldAsset.AssetName, newAsset.AssetName);
                    AddChange(changeList, "IP地址", oldAsset.IPAddress, newAsset.IPAddress);
                    AddChange(changeList, "楼层", oldAsset.Floor, newAsset.Floor);

                    string logDetails = changeList.Count > 0
                        ? $"{oldAsset.DeviceTag} 修改项：" + string.Join("; ", changeList)
                        : $"{oldAsset.DeviceTag} 未修改任何内容";

                    newAsset.SwNo = _editSwNo;
                    success = await _assetRepository.UpdateAssetAsync(newAsset, logDetails, CurrentUser.RealName ?? "IT管理员");
                    if (success)
                    {
                        MessageBox.Show("所有设备信息修改成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        // 0 行 = 资产已被删除，或命中状态机守卫（报废不能改状态）
                        MessageBox.Show("保存失败：该设备可能已被删除，或已【报废】不能修改状态，本次修改未生效。", "提示",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }

                if (success)
                {
                    RequestClose?.Invoke();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存失败，具体原因：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static void AddChange(List<string> list, string field, string oldValue, string newValue)
        {
            if (oldValue != newValue)
            {
                list.Add($"{field}:[{oldValue}]->[{newValue}]");
            }
        }
    }
}
```

## File: ITAssetManager.Wpf/ViewModels/MainViewModel.cs
```csharp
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
    /// - 资产表格：ObservableCollection&lt;Asset&gt; + SelectedItem
    /// - 右键菜单/侧边导航/工具栏：全部 RelayCommand
    /// - 权限：IsAdmin 驱动管理功能的显隐
    /// </summary>
    public partial class MainViewModel : ObservableObject
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly DictRepository _dictRepository = new();

        /// <summary>加载版本号：防止快速切换筛选时旧查询结果覆盖新结果</summary>
        private int _loadVersion;

        /// <summary>筛选项初始化期间抑制重复加载</summary>
        private bool _suppressFilterLoad;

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

        // ==================== 表格 ====================

        public ObservableCollection<Asset> Assets { get; } = new();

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
        [NotifyCanExecuteChangedFor(nameof(ShowLogHistoryCommand))]
        [NotifyCanExecuteChangedFor(nameof(TransferAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(ShowQrCodeCommand))]
        [NotifyCanExecuteChangedFor(nameof(RetireAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteAssetCommand))]
        [NotifyCanExecuteChangedFor(nameof(ReportWorkOrderCommand))]
        [NotifyCanExecuteChangedFor(nameof(OpenRelationCommand))]
        private Asset? selectedAsset;

        /// <summary>是否已选中资产：true 时筛选栏下方出现选中项操作栏</summary>
        public bool HasSelection => SelectedAsset != null;

        // ==================== 台账分页 ====================

        /// <summary>台账每页条数（服务端 OFFSET/FETCH，避免全表物化进内存）</summary>
        private const int AssetPageSize = 200;

        /// <summary>当前页码（0 起）</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPrevPage))]
        [NotifyPropertyChangedFor(nameof(HasNextPage))]
        [NotifyPropertyChangedFor(nameof(PageInfo))]
        [NotifyCanExecuteChangedFor(nameof(PrevPageCommand))]
        [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
        private int currentPage;

        /// <summary>当前筛选下的资产总条数（来自 COUNT 查询，供分页与状态栏）</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasPrevPage))]
        [NotifyPropertyChangedFor(nameof(HasNextPage))]
        [NotifyPropertyChangedFor(nameof(PageInfo))]
        [NotifyCanExecuteChangedFor(nameof(PrevPageCommand))]
        [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
        private int totalCount;

        public bool HasPrevPage => CurrentPage > 0;

        public bool HasNextPage => (CurrentPage + 1) * AssetPageSize < TotalCount;

        public string PageInfo => TotalCount == 0 ? "" : $"第 {CurrentPage + 1} 页 · 共 {TotalCount} 条";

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
            _ = LoadAssetsAsync();
        }

        [RelayCommand(CanExecute = nameof(HasNextPage))]
        private void NextPage()
        {
            CurrentPage++;
            _ = LoadAssetsAsync();
        }

        // ==================== 布局 / 抽屉 ====================

        /// <summary>侧边栏是否折叠（220px ↔ 64px）</summary>
        [ObservableProperty]
        private bool isSidebarCollapsed;

        /// <summary>详情抽屉是否打开</summary>
        [ObservableProperty]
        private bool isDrawerOpen;

        /// <summary>抽屉字段分组：基本信息 / 硬件配置 / 网络与采购</summary>
        public ObservableCollection<FieldItem> DetailsBasic { get; } = new();
        public ObservableCollection<FieldItem> DetailsHardware { get; } = new();
        public ObservableCollection<FieldItem> DetailsNetwork { get; } = new();

        /// <summary>抽屉内变更履历（分页加载，每页 8 条）</summary>
        public ObservableCollection<LogEntryInfo> SelectedLogs { get; } = new();

        /// <summary>履历分页大小</summary>
        private const int LogPageSize = 8;

        /// <summary>已加载的履历条数（用于 OFFSET 分页）</summary>
        private int _logOffset;

        /// <summary>是否还有更多履历可加载（“加载更多”按钮显隐）</summary>
        [ObservableProperty]
        private bool hasMoreLogs;

        /// <summary>状态分布条数据（在用/闲置/备用/报废）</summary>
        public ObservableCollection<KpiSegment> Distribution { get; } = new();

        // ==================== 多选 / 批量操作 ====================

        /// <summary>表格多选集合（由 MainWindow 的 DataGrid.SelectedItems 同步而来）</summary>
        public ObservableCollection<Asset> MultiSelectedAssets { get; } = new();

        /// <summary>多选数量；&gt;1 时切换为批量操作栏</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasMultiSelection))]
        [NotifyPropertyChangedFor(nameof(ShowSelectionBar))]
        [NotifyPropertyChangedFor(nameof(ShowBatchBar))]
        [NotifyCanExecuteChangedFor(nameof(BatchStatusCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchTransferCommand))]
        [NotifyCanExecuteChangedFor(nameof(BatchRetireCommand))]
        private int multiSelectedCount;

        /// <summary>是否处于多选状态（&gt;1 台）</summary>
        public bool HasMultiSelection => MultiSelectedCount > 1;

        /// <summary>显示单选上下文命令栏（选中 1 台且非多选）</summary>
        public bool ShowSelectionBar => HasSelection && !HasMultiSelection;

        /// <summary>显示批量操作栏（多选 &gt;1 台）</summary>
        public bool ShowBatchBar => HasMultiSelection;

        /// <summary>抽屉内关联资产（CMDB，随选中资产加载）</summary>
        public ObservableCollection<RelationBrief> SelectedRelations { get; } = new();

        /// <summary>
        /// 由 MainWindow 同步表格多选集合：清空后重建，并刷新批量操作栏显隐。
        /// </summary>
        public void SyncMultiSelection(System.Collections.IList items)
        {
            MultiSelectedAssets.Clear();
            foreach (Asset a in items)
            {
                MultiSelectedAssets.Add(a);
            }
            MultiSelectedCount = MultiSelectedAssets.Count;
        }

        // ==================== 抽屉数据 ====================

        /// <summary>
        /// KPI 卡片点击筛选：在用 / 闲置 / 疑似异常 / 全部。
        /// 直接改筛选状态（触发 OnFilterChanged 自动重载），并主动刷新一次兜底（重复点击同卡片时值未变也要重载）。
        /// </summary>
        [RelayCommand]
        private async Task KpiFilterAsync(string? tag)
        {
            switch (tag)
            {
                case "inUse":
                    SelectedStatus = AssetStatus.InUse;
                    OnlySuspicious = false;
                    break;
                case "inStock":
                    SelectedStatus = AssetStatus.InStock;
                    OnlySuspicious = false;
                    break;
                case "suspicious":
                    OnlySuspicious = true;
                    break;
                default: // "all"
                    SelectedStatus = "全部状态";
                    OnlySuspicious = false;
                    break;
            }
            await LoadAssetsAsync();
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

        /// <summary>取消选中：筛选栏重新出现</summary>
        [RelayCommand]
        private void DeselectAsset() => SelectedAsset = null;

        /// <summary>选中变化：填充抽屉字段、加载最近履历与关联资产；取消选中时关闭抽屉</summary>
        partial void OnSelectedAssetChanged(Asset? value)
        {
            if (value == null)
            {
                IsDrawerOpen = false;
                DetailsBasic.Clear();
                DetailsHardware.Clear();
                DetailsNetwork.Clear();
                SelectedLogs.Clear();
                SelectedRelations.Clear();
                return;
            }

            RebuildSelectedDetails(value);
            _logOffset = 0;
            SelectedLogs.Clear();
            HasMoreLogs = false;
            _ = LoadLogPageAsync(value.SwNo);
            _ = LoadRelationsAsync(value.SwNo);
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
            DetailsHardware.Add(new FieldItem("硬盘", a.HardDisk));
            DetailsHardware.Add(new FieldItem("硬盘类型", a.DiskType));
            DetailsHardware.Add(new FieldItem("显示器", a.Monitor));
            DetailsHardware.Add(new FieldItem("电池健康", a.Battery));
            DetailsHardware.Add(new FieldItem("操作系统", a.OS));
            DetailsHardware.Add(new FieldItem("防毒软件", a.Antivirus));

            DetailsNetwork.Add(new FieldItem("IP 地址", a.IPAddress));
            DetailsNetwork.Add(new FieldItem("MAC 地址", a.MacAddress));
            DetailsNetwork.Add(new FieldItem("购买日期", a.BuyDate));
            DetailsNetwork.Add(new FieldItem("楼层", a.Floor));
            DetailsNetwork.Add(new FieldItem("上次开机", a.LastBoot));
            DetailsNetwork.Add(new FieldItem("采集比对", a.DiscoveryCompare));
        }

        /// <summary>加载下一页变更履历（“加载更多”按钮）</summary>
        [RelayCommand]
        private async Task LoadMoreLogsAsync()
        {
            if (SelectedAsset == null || !HasMoreLogs) return;
            await LoadLogPageAsync(SelectedAsset.SwNo);
        }

        /// <summary>
        /// 分页拉取变更履历：一次取 LogPageSize + 1 条，多出的 1 条用于判断是否还有下一页。
        /// 与 LogHistoryWindow 同口径（按时间倒序）。
        /// </summary>
        private async Task LoadLogPageAsync(string swNo)
        {
            try
            {
                // 与 LogHistoryWindow 同口径（按时间倒序、分页），SQL 集中在 AssetRepository
                DataTable dt = await _assetRepository.GetAssetLogsPageAsync(swNo, _logOffset, LogPageSize + 1);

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
            catch (Exception ex)
            {
                Console.WriteLine("抽屉履历加载失败：" + ex.Message);
                HasMoreLogs = false;
            }
        }

        /// <summary>加载选中资产的关联资产（抽屉「关联资产」段）</summary>
        private async System.Threading.Tasks.Task LoadRelationsAsync(string swNo)
        {
            try
            {
                DataTable dt = await _assetRepository.GetAssetRelationsAsync(swNo);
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
            catch (Exception ex)
            {
                Console.WriteLine("抽屉关联资产加载失败：" + ex.Message);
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
        private async System.Threading.Tasks.Task BatchStatusAsync()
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
        private async System.Threading.Tasks.Task BatchTransferAsync()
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
        private async System.Threading.Tasks.Task BatchRetireAsync()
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
                await _assetRepository.BatchRetireAsync(SwNoArray(), CurrentUser.RealName ?? "IT管理员");
                await ReloadAsync();
                MessageBox.Show($"已批量报废 {MultiSelectedCount} 台设备。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量报废失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string[] SwNoArray() => MultiSelectedAssets.Select(a => a.SwNo).ToArray();

        /// <summary>状态分布条：在用 / 闲置 / 备用 / 报废 按占比伸缩</summary>
        private void RebuildDistribution(DataRow row)
        {
            double total = ParseDouble(row["Total"]);
            Distribution.Clear();
            Distribution.Add(new KpiSegment("在用", ParseDouble(row["InUseCount"]), total));
            Distribution.Add(new KpiSegment("闲置", ParseDouble(row["InStockCount"]), total));
            Distribution.Add(new KpiSegment("备用", ParseDouble(row["SpareCount"]), total));
            Distribution.Add(new KpiSegment("报废", ParseDouble(row["RetiredCount"]), total));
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
            try
            {
                await _assetRepository.EnsureSchemaAsync();
                await _dictRepository.EnsureSchemaAsync();

                await LoadFilterOptionsAsync();
                await LoadDashboardAsync();
                await LoadAssetsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("数据加载失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task LoadFilterOptionsAsync()
        {
            _suppressFilterLoad = true;
            try
            {
                // 字典值 + 台账历史值合并（与编辑窗 AssetEditViewModel 同口径）：
                // 部门等开放值字典里没有种子，若只读字典会出现“只有全部部门”的空下拉
                SiteOptions = await LoadOptionsAsync(DictRepository.TypeSite, "Site", "全部厂区");
                DeptOptions = await LoadOptionsAsync(DictRepository.TypeDepartment, "Department", "全部部门");
                TypeOptions = await LoadOptionsAsync(DictRepository.TypeDeviceType, "Device_Type", "全部类型");
                StatusOptions = await LoadOptionsAsync(DictRepository.TypeStatus, "STATUS", "全部状态");

                SelectedSite = "全部厂区";
                SelectedDept = "全部部门";
                SelectedType = "全部类型";
                SelectedStatus = "全部状态";
            }
            finally
            {
                _suppressFilterLoad = false;
            }
        }

        private static async Task<string[]> LoadOptionsAsync(string dictType, string column, string allLabel)
        {
            List<string> items = new() { allLabel };
            foreach (string v in await new DictRepository().GetItemsAsync(dictType))
            {
                if (!items.Contains(v)) items.Add(v);
            }

            // 台账中不在字典里的历史值一并补入下拉（保证筛选项永远覆盖存量数据，且去重）
            try
            {
                DataTable dt = await new AssetRepository().GetDistinctOptionsAsync(column);
                foreach (DataRow row in dt.Rows)
                {
                    string? v = row["OptionValue"]?.ToString();
                    if (!string.IsNullOrEmpty(v) && !items.Contains(v)) items.Add(v);
                }
            }
            catch
            {
                // 历史值合并失败不影响字典值
            }
            return items.ToArray();
        }

        // 筛选变化 → 自动重载（双向绑定驱动）
        partial void OnSelectedSiteChanged(string value) => OnFilterChanged();
        partial void OnSelectedDeptChanged(string value) => OnFilterChanged();
        partial void OnSelectedTypeChanged(string value) => OnFilterChanged();
        partial void OnSelectedStatusChanged(string value) => OnFilterChanged();
        partial void OnOnlySuspiciousChanged(bool value) => OnFilterChanged();
        partial void OnShowRetiredChanged(bool value) => OnFilterChanged();

        private void OnFilterChanged()
        {
            if (_suppressFilterLoad) return;
            CurrentPage = 0;
            _ = LoadAssetsAsync();
        }

        private async Task LoadDashboardAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetKpiStatisticsAsync();
                if (dt == null || dt.Rows.Count == 0) return;

                DataRow row = dt.Rows[0];
                Total = row["Total"]?.ToString() ?? "0";
                InUseCount = row["InUseCount"]?.ToString() ?? "0";
                InStockCount = row["InStockCount"]?.ToString() ?? "0";
                SpareCount = row["SpareCount"]?.ToString() ?? "0";
                RetiredCount = row["RetiredCount"]?.ToString() ?? "0";
                SuspiciousCount = row["SuspiciousCount"]?.ToString() ?? "0";

                RebuildDistribution(row);
            }
            catch (Exception ex)
            {
                Console.WriteLine("KPI 加载失败：" + ex.Message);
            }
        }

        private async Task LoadAssetsAsync()
        {
            int version = ++_loadVersion;
            try
            {
                int total = await _assetRepository.GetFilteredAssetCountAsync(
                    SelectedSite, SelectedDept, SelectedType, SelectedStatus,
                    ShowRetired, SearchText.Trim(), OnlySuspicious);
                if (version != _loadVersion) return; // 过期结果丢弃

                // 当前页超出范围（筛选后数据变少）时回退到最后一页
                int maxPage = Math.Max(0, (total + AssetPageSize - 1) / AssetPageSize - 1);
                if (CurrentPage > maxPage) CurrentPage = maxPage;

                List<Asset> list = await _assetRepository.GetFilteredAssetListAsync(
                    SelectedSite, SelectedDept, SelectedType, SelectedStatus,
                    ShowRetired, SearchText.Trim(), OnlySuspicious,
                    CurrentPage * AssetPageSize, AssetPageSize, SortColumn, SortAscending);
                if (version != _loadVersion) return; // 过期结果丢弃

                TotalCount = total;
                Assets.Clear();
                foreach (Asset a in list) Assets.Add(a);
                StatusText = $"共 {TotalCount} 条记录" + (OnlySuspicious ? "（仅可疑资产）" : "");
            }
            catch (Exception ex)
            {
                if (version == _loadVersion)
                {
                    StatusText = "加载失败：" + ex.Message;
                }
            }
        }

        private async Task ReloadAsync()
        {
            await LoadDashboardAsync();
            await LoadAssetsAsync();
        }

        // ==================== 工具栏命令 ====================

        /// <summary>请求把焦点移到搜索框（Ctrl+K；聚焦是 UI 操作，由 View 订阅此事件执行）</summary>
        public event Action? RequestFocusSearch;

        [RelayCommand]
        private async Task SearchAsync() => await LoadAssetsAsync();

        [RelayCommand]
        private void FocusSearch() => RequestFocusSearch?.Invoke();

        [RelayCommand]
        private async Task RefreshAsync() => await ReloadAsync();

        /// <summary>重复序列号检测：列出同一序列号对应多条资产的记录，便于自查</summary>
        [RelayCommand]
        private void ShowDuplicateSerials()
        {
            new DuplicateSerialsWindow() { Owner = Application.Current.MainWindow }.ShowDialog();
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
                    sortColumn: SortColumn, sortAscending: SortAscending);

                if (list.Count == 0)
                {
                    MessageBox.Show("当前筛选条件下没有数据可以导出！", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                Microsoft.Win32.SaveFileDialog sfd = new()
                {
                    Filter = "CSV 表格文件 (*.csv)|*.csv",
                    FileName = $"IT资产台账导出_{DateTime.Now:yyyyMMdd_HHmmss}"
                };

                if (sfd.ShowDialog() != true) return;

                System.Text.StringBuilder sb = new();
                string[] headers = new[] { "资产编号", "姓名", "使用部门", "主机名", "状态", "设备类型", "厂区", "品牌", "型号", "序列号", "处理器", "内存", "硬盘", "操作系统", "防毒软件", "购买日期", "名称", "IP地址", "楼层" };
                sb.AppendLine(string.Join(",", headers.Select(CsvEscape)));

                foreach (Asset a in list)
                {
                    string[] row =
                    {
                        a.SwNo, a.OwnerName, a.Department, a.HostName, a.Status, a.DeviceType,
                        a.Site, a.Brand, a.Model, a.HostSN, a.Processor, a.RAM, a.HardDisk,
                        a.OS, a.Antivirus, a.BuyDate, a.AssetName, a.IPAddress, a.Floor
                    };
                    sb.AppendLine(string.Join(",", row.Select(CsvEscape)));
                }

                System.IO.File.WriteAllText(sfd.FileName, sb.ToString(), new System.Text.UTF8Encoding(false));
                MessageBox.Show($"数据导出成功！共导出 {list.Count} 条。", "成功",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>CSV 单元格转义：RFC4180 引号包裹 + 防 Excel 公式注入（与共享 CsvUtils 一致）</summary>
        private static string CsvEscape(string value) => CsvUtils.Escape(value);

        /// <summary>登记设备报修：预填选中设备的资产编号（与 WinForms 版右键入口一致）</summary>
        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void ReportWorkOrder(Asset? asset)
        {
            if (asset == null) return;
            new WorkOrderWindow(asset.SwNo) { Owner = Application.Current.MainWindow }.ShowDialog();
        }

        [RelayCommand]
        private async Task AddAssetAsync()
        {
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

            Clipboard.SetText(sb.ToString().TrimEnd());
            MessageBox.Show("设备信息已复制到剪贴板！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void ShowLogHistory(Asset? asset)
        {
            if (asset == null) return;
            new LogHistoryWindow(asset.SwNo) { Owner = Application.Current.MainWindow }.ShowDialog();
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
            if (transferWin.ShowDialog() == true)
            {
                await ReloadAsync();
            }
        }

        [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
        private void ShowQrCode(Asset? asset)
        {
            if (asset == null) return;
            new QrCodeWindow(asset.SwNo) { Owner = Application.Current.MainWindow }.ShowDialog();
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
            switch (moduleTag)
            {
                case "ledger":
                    return; // 本窗口
                case "recycleBin":
                    OpenRecycleBin();
                    return;
                case "dashboard":
                    new DashboardWindow().ShowDialogCentered();
                    return;
                case "workOrder":
                    new WorkOrderWindow().ShowDialogCentered();
                    return;
                case "knowledgeBase":
                    new KnowledgeBaseWindow().ShowDialogCentered();
                    return;
                case "inventory":
                    new InventoryWindow().ShowDialogCentered();
                    return;
                case "dictManager":
                    new DictManagerWindow().ShowDialogCentered();
                    return;
                case "userManagement":
                    new UserManagementWindow().ShowDialogCentered();
                    return;
                case "networkDevices":
                    new NetworkDevicesWindow().ShowDialogCentered();
                    return;
                case "discovery":
                    new AssetDiscoveryWindow().ShowDialogCentered();
                    return;
                case "agentConsole":
                    // Agent 采集控制台：GPO 登录脚本 + 本地 Agent 上报的查看/入库/部署包生成
                    new AgentConsoleWindow().ShowDialogCentered();
                    return;
                case "import":
                    // 批量导入为管理员功能（侧栏已隐藏，此处为入口二重保险）
                    if (!CurrentUser.IsAdmin)
                    {
                        MessageBox.Show("批量导入为管理员功能，当前账号无权使用！", "无权限",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    new ImportWindow().ShowDialogCentered();
                    return;
                case "changePwd":
                    new ChangePasswordWindow().ShowDialogCentered();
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

        private async void OpenRecycleBin()
        {
            RecycleBinWindow binWin = new();
            binWin.ShowDialogCentered();
            await ReloadAsync();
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
}
```
