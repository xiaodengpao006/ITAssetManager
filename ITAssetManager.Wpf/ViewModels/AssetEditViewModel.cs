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

        private readonly string? _editSwNo;
        private Asset? _originalAsset;

        /// <summary>请求窗口关闭（参数 true = 保存成功需刷新台账，false = 取消无需重载）</summary>
        public event Action<bool>? RequestClose;

        public AssetEditViewModel(string? editSwNo = null, bool forceCreateMode = false)
        {
            bool isEdit = !forceCreateMode && !string.IsNullOrWhiteSpace(editSwNo);
            _editSwNo = isEdit ? editSwNo!.Trim() : null;
            SwNo = editSwNo?.Trim() ?? "";
            ModeTitle = isEdit ? $"编辑设备 - [{_editSwNo}]" : (string.IsNullOrEmpty(SwNo) ? "添加设备" : $"盘盈建卡 - [{SwNo}]");
            SaveButtonText = isEdit ? "确认修改" : "确认保存";
            IsReadOnly = isEdit;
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
        private string memoryType = "";

        [ObservableProperty]
        private string memorySlots = "";

        [ObservableProperty]
        private string memoryDetail = "";

        [ObservableProperty]
        private string hardDisk = "";

        [ObservableProperty]
        private string diskType = "";

        [ObservableProperty]
        private string diskModel = "";

        [ObservableProperty]
        private string os = "";

        [ObservableProperty]
        private string antivirus = "";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(AccumulatedDepreciationDisplay))]
        [NotifyPropertyChangedFor(nameof(NetBookValueDisplay))]
        private DateTime? buyDate = DateTime.Today;

        [ObservableProperty]
        private string assetName = "";

        [ObservableProperty]
        private string ipAddress = "";

        [ObservableProperty]
        private string floor = "";

        [ObservableProperty]
        private string inTune = "";

        [ObservableProperty]
        private string automox = "";

        [ObservableProperty]
        private string automoxRemark = "";

        [ObservableProperty]
        private string canupgradeToWin11 = "";

        [ObservableProperty]
        private string upgradeToWin11Remark = "";

        [ObservableProperty]
        private string networkMode = "办公网在线";

        public ObservableCollection<string> NetworkModeOptions { get; } = new()
        {
            "办公网在线",
            "生产网隔离",
            "移动备用"
        };

        // ==================== 财务采购与维保属性 ====================

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(AccumulatedDepreciationDisplay))]
        [NotifyPropertyChangedFor(nameof(NetBookValueDisplay))]
        private decimal? buyPrice;

        [ObservableProperty]
        private string poNumber = "";

        [ObservableProperty]
        private string invoiceNo = "";

        [ObservableProperty]
        private string vendor = "";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(AccumulatedDepreciationDisplay))]
        [NotifyPropertyChangedFor(nameof(NetBookValueDisplay))]
        private int depreciationYears = 3;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(AccumulatedDepreciationDisplay))]
        [NotifyPropertyChangedFor(nameof(NetBookValueDisplay))]
        private decimal salvageRate = 5.0m;

        [ObservableProperty]
        private string warrantyLevel = "";

        [ObservableProperty]
        private string supportContact = "";

        [ObservableProperty]
        private string warranty = "";

        public ObservableCollection<string> WarrantyLevelOptions { get; private set; } = new(new[] { "原厂7x24金牌维保", "原厂5x8次工作日响应", "第三方维保服务", "整机标准质保", "配件延保", "已过保" });

        public string AccumulatedDepreciationDisplay
        {
            get
            {
                if (!BuyPrice.HasValue || BuyPrice.Value <= 0) return "¥ 0.00";
                Asset dummy = new Asset { BuyPrice = BuyPrice, BuyDate = BuyDate?.ToString("yyyy-MM-dd") ?? "", DepreciationYears = DepreciationYears, SalvageRate = SalvageRate };
                return dummy.AccumulatedDepreciationDisplay;
            }
        }

        public string NetBookValueDisplay
        {
            get
            {
                if (!BuyPrice.HasValue || BuyPrice.Value <= 0) return "¥ 0.00";
                Asset dummy = new Asset { BuyPrice = BuyPrice, BuyDate = BuyDate?.ToString("yyyy-MM-dd") ?? "", DepreciationYears = DepreciationYears, SalvageRate = SalvageRate };
                return dummy.NetBookValueDisplay;
            }
        }

        /// <summary>设备类型是否为网络设备 → 控制"名称/IP/楼层"分组显隐（DeviceType 变化时联动通知）</summary>
        [NotifyPropertyChangedFor(nameof(IsNetworkDevice))]
        [NotifyPropertyChangedFor(nameof(IsComputeDevice))]
        [NotifyPropertyChangedFor(nameof(RequiresOwnerName))]
        [NotifyPropertyChangedFor(nameof(OwnerFieldLabel))]
        [ObservableProperty]
        private string deviceType = "";

        public bool IsNetworkDevice
            => AssetDeviceTypes.NetworkTypes.Contains(DeviceType);

        /// <summary>是否为计算/电脑类设备（台式电脑/笔记本电脑/一体机/服务器等）：需要展示硬件规格与操作系统</summary>
        public bool IsComputeDevice
            => !IsNetworkDevice && DeviceType != "显示器";

        /// <summary>是否必须登记个人使用人姓名（仅个人终端电脑强制必填，网络设备/公共打印机/服务器等免除）</summary>
        public bool RequiresOwnerName
            => IsComputeDevice && DeviceType != "服务器";

        /// <summary>动态姓名标签：电脑显示“姓名 *”，网络设备/公用设备显示“责任人 (选填)”</summary>
        public string OwnerFieldLabel
            => RequiresOwnerName ? "姓名 *" : "责任人 (选填)";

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

        [ObservableProperty]
        private ObservableCollection<string> memoryTypeOptions = new() { "", "DDR3", "DDR4", "DDR5", "LPDDR4", "LPDDR5", "其他" };

        [ObservableProperty]
        private ObservableCollection<string> diskTypeOptions = new() { "", "NVMe SSD", "SATA SSD", "SATA HDD", "NVMe SSD + SATA HDD", "其他" };

        [ObservableProperty]
        private ObservableCollection<string> yesNoOptions = new() { "", "Yes", "No" };

        [ObservableProperty]
        private ObservableCollection<string> win11Options = new() { "", "Already Win 11", "Yes", "No" };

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
                var tDeviceType = LoadDistinctOptionsAsync("Device_Type", AssetDeviceTypes.All);
                var tStatus = LoadDistinctOptionsAsync("STATUS",
                    new[] { AssetStatus.InUse, AssetStatus.InStock, AssetStatus.Spare,
                            AssetStatus.InRepair, AssetStatus.Borrowed, AssetStatus.Retired });
                var tSite = LoadDistinctOptionsAsync("Site", new[] { "BGX", "TRP", "BPS" });
                var tDept = LoadDistinctOptionsAsync("Department");
                var tBrand = LoadDistinctOptionsAsync("Brand");
                var tAv = LoadDistinctOptionsAsync("Antivirus", new[] { "ESET", "CheckPoint", "Windows Defender" });
                var tMemType = LoadDistinctOptionsAsync("Memory_Type", new[] { "", "DDR3", "DDR4", "DDR5", "LPDDR4", "LPDDR5", "其他" });
                var tDiskType = LoadDistinctOptionsAsync("Disk_Type", new[] { "", "NVMe SSD", "SATA SSD", "SATA HDD", "NVMe SSD + SATA HDD", "其他" });

                await Task.WhenAll(tDeviceType, tStatus, tSite, tDept, tBrand, tAv, tMemType, tDiskType);

                DeviceTypeOptions = ToCollection(tDeviceType.Result);
                StatusOptions = ToCollection(tStatus.Result);
                SiteOptions = ToCollection(tSite.Result);
                DepartmentOptions = ToCollection(tDept.Result);
                BrandOptions = ToCollection(tBrand.Result);
                AntivirusOptions = ToCollection(tAv.Result);
                MemoryTypeOptions = ToCollection(tMemType.Result);
                DiskTypeOptions = ToCollection(tDiskType.Result);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("AssetEditViewModel.LoadOptionsAsync 下拉值加载失败", ex);
            }
        }

        private async Task LoadAssetAsync(string swNo)
        {
            try
            {
                Asset? asset = await _assetRepository.GetAssetBySwNoAsync(swNo);
                if (asset == null) return;
                _originalAsset = asset;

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
            MemoryType = asset.MemoryType ?? "";
            MemorySlots = asset.MemorySlots ?? "";
            MemoryDetail = asset.MemoryDetail ?? "";
            HardDisk = asset.HardDisk ?? "";
            DiskType = asset.DiskType ?? "";
            DiskModel = asset.DiskModel ?? "";
            Os = asset.OS ?? "";
            Antivirus = asset.Antivirus ?? "";
            AssetName = asset.AssetName ?? "";
            IpAddress = asset.IPAddress ?? "";
            Floor = asset.Floor ?? "";
            InTune = asset.InTune ?? "";
            Automox = asset.Automox ?? "";
            AutomoxRemark = asset.AutomoxRemark ?? "";
            CanupgradeToWin11 = asset.CanupgradeToWin11 ?? "";
            UpgradeToWin11Remark = asset.UpgradeToWin11Remark ?? "";
            NetworkMode = string.IsNullOrWhiteSpace(asset.NetworkMode) ? "办公网在线" : asset.NetworkMode;

            // 财务与维保属性
            BuyPrice = asset.BuyPrice;
            PoNumber = asset.PoNumber ?? "";
            InvoiceNo = asset.InvoiceNo ?? "";
            Vendor = asset.Vendor ?? "";
                DepreciationYears = asset.DepreciationYears > 0 ? asset.DepreciationYears : 3;
                SalvageRate = asset.SalvageRate >= 0 && asset.SalvageRate <= 100 ? asset.SalvageRate : 5.0m;
                WarrantyLevel = asset.WarrantyLevel ?? "";
                SupportContact = asset.SupportContact ?? "";
                Warranty = asset.Warranty ?? "";

                // 台账购买日期为空时保持 null（绝不能回退到初始的“今天”，否则编辑一次就把空日期写成今天）
                string normalizedBuy = Asset.NormalizeDate(asset.BuyDate);
                BuyDate = DateTime.TryParse(normalizedBuy, out DateTime buy) ? buy : (DateTime?)null;
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetEditViewModel.LoadAssetAsync", ex);
                MessageBox.Show("加载资产详情失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static ObservableCollection<string> ToCollection(IEnumerable<string> items)
            => new(items);

        private static async Task<string[]> LoadDistinctOptionsAsync(string column, string[]? defaults = null)
        {
            List<string> items = new();
            if (defaults != null)
            {
                foreach (string d in defaults)
                {
                    if (!items.Contains(d, StringComparer.OrdinalIgnoreCase)) items.Add(d);
                }
            }

            try
            {
                System.Data.DataTable dt = await new AssetRepository().GetDistinctOptionsAsync(column);
                foreach (System.Data.DataRow row in dt.Rows)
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

        // ==================== 命令 ====================

        [RelayCommand]
        private void Cancel()
        {
            RequestClose?.Invoke(false);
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
            // 姓名必填仅对电脑/计算终端生效；网络设备、打印机、服务器等基础设施彻底免除！
            if (RequiresOwnerName && string.IsNullOrEmpty(OwnerName.Trim()))
            {
                MessageBox.Show("电脑终端设备必须登记使用人姓名！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 状态机约束：报废为终态，禁止从报废改回其他状态（优先使用打开窗口时的快照 _originalAsset 保证乐观并发锁不被绕过）
            Asset? existingAssetForEdit = _originalAsset;
            if (_editSwNo != null)
            {
                if (existingAssetForEdit == null)
                {
                    try { existingAssetForEdit = await _assetRepository.GetAssetBySwNoAsync(_editSwNo); }
                    catch (Exception ex)
                    {
                        MessageBox.Show("读取设备原记录失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }
                }
                if (existingAssetForEdit != null &&
                    (existingAssetForEdit.Status == AssetStatus.Retired || string.Equals(existingAssetForEdit.Status, "Retired", StringComparison.OrdinalIgnoreCase)) &&
                    Status != AssetStatus.Retired && !string.Equals(Status, "Retired", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("该设备已【报废】，不能改为其他状态。", "状态机限制",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
            }

            // 业务不变量：在用电脑设备必须登记使用部门（网络基础设施归属机房/公共区域，不强求）
            if (RequiresOwnerName && Status == AssetStatus.InUse && string.IsNullOrEmpty(Department.Trim()))
            {
                MessageBox.Show("【在用】状态的电脑终端设备必须填写使用部门！", "校验失败",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Asset newAsset = new Asset
            {
                SwNo = swNo,
                Site = (Site ?? "").Trim(),
                Department = (Department ?? "").Trim(),
                DeviceType = (DeviceType ?? "").Trim(),
                Brand = (Brand ?? "").Trim(),
                Model = (Model ?? "").Trim(),
                OwnerName = (OwnerName ?? "").Trim(),
                HostSN = (HostSN ?? "").Trim(),
                HostName = (HostName ?? "").Trim(),
                Processor = (Processor ?? "").Trim(),
                RAM = (Ram ?? "").Trim(),
                MemoryType = (MemoryType ?? "").Trim(),
                MemorySlots = (MemorySlots ?? "").Trim(),
                MemoryDetail = (MemoryDetail ?? "").Trim(),
                HardDisk = (HardDisk ?? "").Trim(),
                DiskType = (DiskType ?? "").Trim(),
                DiskModel = (DiskModel ?? "").Trim(),
                OS = (Os ?? "").Trim(),
                Antivirus = (Antivirus ?? "").Trim(),
                Status = (Status ?? "").Trim(),
                BuyDate = BuyDate?.ToString("yyyy-MM-dd") ?? "",
                AssetName = (AssetName ?? "").Trim(),
                IPAddress = (IpAddress ?? "").Trim(),
                Floor = (Floor ?? "").Trim(),
                InTune = (InTune ?? "").Trim(),
                Automox = (Automox ?? "").Trim(),
                AutomoxRemark = (AutomoxRemark ?? "").Trim(),
                CanupgradeToWin11 = (CanupgradeToWin11 ?? "").Trim(),
                UpgradeToWin11Remark = (UpgradeToWin11Remark ?? "").Trim(),
                BuyPrice = BuyPrice,
                PoNumber = (PoNumber ?? "").Trim(),
                InvoiceNo = (InvoiceNo ?? "").Trim(),
                Vendor = (Vendor ?? "").Trim(),
                DepreciationYears = DepreciationYears,
                SalvageRate = SalvageRate,
                WarrantyLevel = (WarrantyLevel ?? "").Trim(),
                SupportContact = (SupportContact ?? "").Trim(),
                Warranty = (Warranty ?? "").Trim(),
                NetworkMode = (NetworkMode ?? "办公网在线").Trim()
            };

            try
            {
                bool success;
                if (_editSwNo == null)
                {
                    // 查重防撞保护：检查 Host_SN, HostName/AssetName, MAC 是否已存在，防止产生“一机双账”
                    var conflict = await _assetRepository.FindConflictingAssetAsync(null, newAsset.HostName, newAsset.AssetName, newAsset.HostSN, null);
                    if (conflict != null)
                    {
                        string idType = !string.IsNullOrEmpty(newAsset.HostSN) && string.Equals(newAsset.HostSN, conflict.HostSN, StringComparison.OrdinalIgnoreCase) ? "序列号" : "设备/主机名";

                        var warnResult = MessageBox.Show(
                            $"系统检测到已有资产具有相同的【{idType}】，继续保存将产生【一机双账】冲突：\n\n" +
                            $"• 现有资产编号：[{conflict.SwNo}]\n" +
                            $"• 设备名称：{conflict.DeviceTag}\n" +
                            $"• 负责人/部门：{conflict.OwnerName} / {conflict.Department}\n" +
                            $"• 当前状态/IP：{conflict.Status} / {conflict.IPAddressDisplay}\n\n" +
                            $"建议：如实物为同一台设备，请前往【序列查重】工具核验合并，或直接编辑现有资产。\n\n" +
                            $"是否仍要强制新增？",
                            "发现重复资产冲突",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Warning);

                        if (warnResult != MessageBoxResult.Yes)
                        {
                            return;
                        }
                    }

                    success = await _assetRepository.AddAssetAsync(newAsset, CurrentUser.RealName ?? "IT管理员");
                    if (success)
                    {
                        MessageBox.Show("设备信息完整录入成功！", "入库成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                else
                {
                    Asset? oldAsset = existingAssetForEdit ?? await _assetRepository.GetAssetBySwNoAsync(_editSwNo);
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
                    AddChange(changeList, "网络维护模式", oldAsset.NetworkMode, newAsset.NetworkMode);
                    AddChange(changeList, "序列号", oldAsset.HostSN, newAsset.HostSN);
                    AddChange(changeList, "主机名", oldAsset.HostName, newAsset.HostName);
                    AddChange(changeList, "品牌", oldAsset.Brand, newAsset.Brand);
                    AddChange(changeList, "型号", oldAsset.Model, newAsset.Model);
                    AddChange(changeList, "处理器", oldAsset.Processor, newAsset.Processor);
                    AddChange(changeList, "内存", oldAsset.RAM, newAsset.RAM);
                    AddChange(changeList, "内存类型", oldAsset.MemoryType, newAsset.MemoryType);
                    AddChange(changeList, "内存插槽", oldAsset.MemorySlots, newAsset.MemorySlots);
                    AddChange(changeList, "内存明细", oldAsset.MemoryDetail, newAsset.MemoryDetail);
                    AddChange(changeList, "硬盘", oldAsset.HardDisk, newAsset.HardDisk);
                    AddChange(changeList, "硬盘类型", oldAsset.DiskType, newAsset.DiskType);
                    AddChange(changeList, "硬盘型号", oldAsset.DiskModel, newAsset.DiskModel);
                    AddChange(changeList, "操作系统", oldAsset.OS, newAsset.OS);
                    AddChange(changeList, "防毒软件", oldAsset.Antivirus, newAsset.Antivirus);
                    AddChange(changeList, "购买日期", oldAsset.BuyDate, newAsset.BuyDate);
                    AddChange(changeList, "名称", oldAsset.AssetName, newAsset.AssetName);
                    AddChange(changeList, "IP地址", oldAsset.IPAddress, newAsset.IPAddress);
                    AddChange(changeList, "楼层", oldAsset.Floor, newAsset.Floor);
                    AddChange(changeList, "InTune", oldAsset.InTune, newAsset.InTune);
                    AddChange(changeList, "Automox", oldAsset.Automox, newAsset.Automox);
                    AddChange(changeList, "Automox备注", oldAsset.AutomoxRemark, newAsset.AutomoxRemark);
                    AddChange(changeList, "Win11就绪", oldAsset.CanupgradeToWin11, newAsset.CanupgradeToWin11);
                    AddChange(changeList, "Win11升级备注", oldAsset.UpgradeToWin11Remark, newAsset.UpgradeToWin11Remark);
                    AddChange(changeList, "采购原值", oldAsset.BuyPrice?.ToString("N2") ?? "", newAsset.BuyPrice?.ToString("N2") ?? "");
                    AddChange(changeList, "采购PO号", oldAsset.PoNumber, newAsset.PoNumber);
                    AddChange(changeList, "发票号", oldAsset.InvoiceNo, newAsset.InvoiceNo);
                    AddChange(changeList, "供应商", oldAsset.Vendor, newAsset.Vendor);
                    AddChange(changeList, "折旧年限", oldAsset.DepreciationYears.ToString(), newAsset.DepreciationYears.ToString());
                    AddChange(changeList, "残值率", $"{oldAsset.SalvageRate:F2}%", $"{newAsset.SalvageRate:F2}%");
                    AddChange(changeList, "维保服务级别", oldAsset.WarrantyLevel, newAsset.WarrantyLevel);
                    AddChange(changeList, "保修期", oldAsset.Warranty, newAsset.Warranty);
                    AddChange(changeList, "支持联系人", oldAsset.SupportContact, newAsset.SupportContact);

                    bool hasFinancialChange = oldAsset.BuyPrice != newAsset.BuyPrice ||
                                              oldAsset.DepreciationYears != newAsset.DepreciationYears ||
                                              oldAsset.SalvageRate != newAsset.SalvageRate ||
                                              oldAsset.PoNumber != newAsset.PoNumber;

                    string logPrefix = hasFinancialChange ? "【财务与合规审计变更】" : "";

                    string logDetails = changeList.Count > 0
                        ? $"{logPrefix}{oldAsset.DeviceTag} 修改项：" + string.Join("; ", changeList)
                        : $"{oldAsset.DeviceTag} 未修改任何内容";

                    // 构造精准增量变更集 (Delta Patching)
                    var dirtyFields = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    void CheckAndAdd(string propName, string? oldVal, string? newVal)
                    {
                        oldVal = (oldVal ?? "").Trim();
                        newVal = (newVal ?? "").Trim();
                        if (oldVal != newVal) dirtyFields[propName] = newVal;
                    }

                    CheckAndAdd("Site", oldAsset.Site, newAsset.Site);
                    CheckAndAdd("Department", oldAsset.Department, newAsset.Department);
                    CheckAndAdd("DeviceType", oldAsset.DeviceType, newAsset.DeviceType);
                    CheckAndAdd("Brand", oldAsset.Brand, newAsset.Brand);
                    CheckAndAdd("Model", oldAsset.Model, newAsset.Model);
                    CheckAndAdd("OwnerName", oldAsset.OwnerName, newAsset.OwnerName);
                    CheckAndAdd("HostSN", oldAsset.HostSN, newAsset.HostSN);
                    CheckAndAdd("HostName", oldAsset.HostName, newAsset.HostName);
                    CheckAndAdd("Processor", oldAsset.Processor, newAsset.Processor);
                    CheckAndAdd("RAM", oldAsset.RAM, newAsset.RAM);
                    CheckAndAdd("MemoryType", oldAsset.MemoryType, newAsset.MemoryType);
                    CheckAndAdd("MemorySlots", oldAsset.MemorySlots, newAsset.MemorySlots);
                    CheckAndAdd("MemoryDetail", oldAsset.MemoryDetail, newAsset.MemoryDetail);
                    CheckAndAdd("HardDisk", oldAsset.HardDisk, newAsset.HardDisk);
                    CheckAndAdd("DiskType", oldAsset.DiskType, newAsset.DiskType);
                    CheckAndAdd("DiskModel", oldAsset.DiskModel, newAsset.DiskModel);
                    CheckAndAdd("OS", oldAsset.OS, newAsset.OS);
                    CheckAndAdd("Antivirus", oldAsset.Antivirus, newAsset.Antivirus);
                    CheckAndAdd("Status", oldAsset.Status, newAsset.Status);
                    CheckAndAdd("BuyDate", oldAsset.BuyDate, newAsset.BuyDate);
                    CheckAndAdd("AssetName", oldAsset.AssetName, newAsset.AssetName);
                    CheckAndAdd("IPAddress", oldAsset.IPAddress, newAsset.IPAddress);
                    CheckAndAdd("Floor", oldAsset.Floor, newAsset.Floor);
                    CheckAndAdd("InTune", oldAsset.InTune, newAsset.InTune);
                    CheckAndAdd("Automox", oldAsset.Automox, newAsset.Automox);
                    CheckAndAdd("AutomoxRemark", oldAsset.AutomoxRemark, newAsset.AutomoxRemark);
                    CheckAndAdd("CanupgradeToWin11", oldAsset.CanupgradeToWin11, newAsset.CanupgradeToWin11);
                    CheckAndAdd("UpgradeToWin11Remark", oldAsset.UpgradeToWin11Remark, newAsset.UpgradeToWin11Remark);
                    CheckAndAdd("PoNumber", oldAsset.PoNumber, newAsset.PoNumber);
                    CheckAndAdd("InvoiceNo", oldAsset.InvoiceNo, newAsset.InvoiceNo);
                    CheckAndAdd("Vendor", oldAsset.Vendor, newAsset.Vendor);
                    CheckAndAdd("WarrantyLevel", oldAsset.WarrantyLevel, newAsset.WarrantyLevel);
                    CheckAndAdd("SupportContact", oldAsset.SupportContact, newAsset.SupportContact);
                    CheckAndAdd("Warranty", oldAsset.Warranty, newAsset.Warranty);
                    CheckAndAdd("NetworkMode", oldAsset.NetworkMode, newAsset.NetworkMode);

                    if (oldAsset.BuyPrice != newAsset.BuyPrice) dirtyFields["BuyPrice"] = newAsset.BuyPrice;
                    if (oldAsset.DepreciationYears != newAsset.DepreciationYears) dirtyFields["DepreciationYears"] = newAsset.DepreciationYears;
                    if (Math.Abs(oldAsset.SalvageRate - newAsset.SalvageRate) > 0.001m) dirtyFields["SalvageRate"] = newAsset.SalvageRate;

                    if (dirtyFields.Count == 0)
                    {
                        MessageBox.Show("数据未作任何修改，已是最新状态。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                        RequestClose?.Invoke(false);
                        return;
                    }

                    // 全生命周期配件与授权提醒：若改为报废/退库/闲置且历史有加装高价值配件，提前警示
                    if (dirtyFields.ContainsKey("Status"))
                    {
                        string targetStatus = newAsset.Status ?? "";
                        if (targetStatus.Contains("报废") || targetStatus.Contains("退库") || targetStatus.Contains("闲置") ||
                            targetStatus.Equals("Retired", StringComparison.OrdinalIgnoreCase))
                        {
                            var parts = await AssetLifecycleCascadeManager.Instance.GetUpgradedPartsAsync(_editSwNo);
                            if (parts.Count > 0)
                            {
                                string partsList = string.Join("\n", parts.Select(p => $"• {p.ActionType}: {p.ConsumableName} x{p.Quantity} (型号: {p.ConsumableModel})"));
                                var confirm = MessageBox.Show(
                                    $"【全生命周期配件与授权提醒】\n\n该设备历史登记加装过以下 {parts.Count} 项配件：\n{partsList}\n\n状态变更为【{targetStatus}】将自动回收商业软件授权席位并记录配件审计流水。\n是否确认提交？",
                                    "配件与授权级联确认", MessageBoxButton.YesNo, MessageBoxImage.Information);
                                if (confirm != MessageBoxResult.Yes) return;
                            }
                        }
                    }

                    newAsset.SwNo = _editSwNo;
                    success = await _assetRepository.PatchAssetAsync(_editSwNo, dirtyFields, logDetails, CurrentUser.RealName ?? "IT管理员", oldAsset.UpdatedAt);
                    if (success)
                    {
                        MessageBox.Show("设备信息增量保存成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        Asset? latest = await _assetRepository.GetAssetBySwNoAsync(_editSwNo);
                        if (latest == null)
                        {
                            MessageBox.Show("保存失败：该设备可能已被删除，本次修改未生效。", "提示",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                        else if (latest.Status == AssetStatus.Retired && newAsset.Status != AssetStatus.Retired)
                        {
                            MessageBox.Show("保存失败：该设备已【报废】不能修改状态，本次修改未生效。", "状态机限制",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                        else
                        {
                            MessageBox.Show("保存失败：该设备已被其他管理员或后台任务并发修改，请重新打开确认最新数据后再保存，避免覆盖他人更改。", "并发冲突提示",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                    }
                }

                if (success)
                {
                    RequestClose?.Invoke(true);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存失败，具体原因：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static void AddChange(List<string> list, string field, string oldValue, string newValue)
        {
            // 统一规整为「非空字符串 + 去首尾空格」再比对，杜绝 null vs "" 或仅首尾空格差异
            // 产生的虚假变更履历（如 DB 存 NULL、表单提交空串时误记一条“修改”）。
            oldValue = (oldValue ?? "").Trim();
            newValue = (newValue ?? "").Trim();
            if (oldValue != newValue)
            {
                list.Add($"{field}:[{oldValue}]->[{newValue}]");
            }
        }
    }
}
