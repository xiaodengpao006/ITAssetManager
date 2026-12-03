using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ITAssetManager;
using ITAssetManager.Wpf.Services;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 全网软件台账、商业授权与终端安全合规工作台
    /// </summary>
    public partial class GlobalSoftwareWindow : Window, IWorkbenchLifecycle
    {
        private readonly SoftwareRepository _softwareRepository = new();
        private readonly AssetRepository _assetRepository = new();

        // Tab 1: 软件分布
        private List<GlobalSoftwareSummary> _allSummaries = new();
        private List<SoftwareInstalledAsset> _currentMachines = new();
        private GlobalSoftwareSummary? _selectedSummary;
        private List<SoftwareVersionDistribution> _currentVersionDistributions = new();

        // Tab 2: 商业许可证与席位
        private List<SoftwareLicense> _licensesList = new();
        private SoftwareLicense? _selectedLicense;
        private SoftwareLicense? _editingLicenseSnapshot;
        private List<SoftwareLicenseSeat> _currentSeats = new();
        private List<SoftwareInstalledAsset> _currentUnlicensed = new();
        private List<SoftwareLicenseSeat> _currentIdleSeats = new();
        private int _editingLicenseId = 0;

        // Tab 3: 高危违规审计
        private List<RiskSoftwareAssetItem> _riskAssetsList = new();

        // Tab 4: 软件变更审计流水
        private List<SoftwareChangeHistory> _historyList = new();
        private int _historyDays = 0;
        private bool _isInitialized;

        // Tab 5: 补丁与终端安全
        private List<HotfixAssetItem> _hotfixList = new();
        private List<SecurityAssetItem> _securityList = new();

        // Tab 6: 策略规则与归一化规则
        private List<SoftwarePolicy> _policiesList = new();
        private List<SoftwareCatalogRule> _rulesList = new();
        private int _editingPolicyId = 0;
        private int _editingRuleId = 0;
        private bool _editingRuleIsActive = true;

        // 状态守卫与防抖
        private bool _isFilterInitialized = false;
        private bool _isLoadingAll = false;
        private int _selectionVersion = 0;
        private int _licenseSelectionVersion = 0;
        private bool _isCompactMode = true;
        private DateTime _lastLoadedUtc = DateTime.MinValue;
        private readonly DispatcherTimer _searchDebounceTimer;
        private Action? _pendingSearchAction;

        public GlobalSoftwareWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);

            _searchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            _searchDebounceTimer.Tick += (_, _) =>
            {
                _searchDebounceTimer.Stop();
                var act = _pendingSearchAction;
                _pendingSearchAction = null;
                act?.Invoke();
            };
        }

        private void ScheduleSearch(Action action)
        {
            _pendingSearchAction = action;
            _searchDebounceTimer.Stop();
            _searchDebounceTimer.Start();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                _isInitialized = true;
                ApplyRbacVisibility();
                ApplyViewMode();
                InitLicenseTypesCombo();
                UpdateHistoryPeriodHighlight();
                await InitializeFiltersAsync();
                await LoadAllDataAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.Window_Loaded", ex);
                if (lblStatus != null) lblStatus.Text = "初始化失败：" + ex.Message;
            }
        }

        public void OnActivated()
        {
            ApplyRbacVisibility();
            if (_isInitialized && !_isLoadingAll && (DateTime.UtcNow - _lastLoadedUtc).TotalSeconds > 30)
            {
                _ = LoadAllDataAsync();
            }
        }

        public void OnDeactivated()
        {
            _searchDebounceTimer.Stop();
            _pendingSearchAction = null;
        }

        public void DisposeWorkbench()
        {
            _searchDebounceTimer.Stop();
            _pendingSearchAction = null;
        }

        private void ApplyRbacVisibility()
        {
            bool isAdmin = CurrentUser.IsAdmin;
            bool canEdit = CurrentUser.CanEditAssets;

            if (btnToggleNewLicensePanel != null) btnToggleNewLicensePanel.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            if (colLicActions != null) colLicActions.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            if (!isAdmin && borderLicenseEditPanel != null) borderLicenseEditPanel.Visibility = Visibility.Collapsed;

            if (pnlQuickAssignSeat != null) pnlQuickAssignSeat.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            if (colSeatActions != null) colSeatActions.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            if (colUnlicensedAssign != null) colUnlicensedAssign.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            if (colIdleSeatRemove != null) colIdleSeatRemove.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;

            if (borderPolicyEditPanel != null) borderPolicyEditPanel.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            if (colPolicyActions != null) colPolicyActions.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            if (borderRuleEditPanel != null) borderRuleEditPanel.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            if (colRuleActions != null) colRuleActions.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        }

        private void InitLicenseTypesCombo()
        {
            if (cmbEditLicType.Items.Count == 0)
            {
                foreach (string t in LicenseTypes.All)
                {
                    cmbEditLicType.Items.Add(t);
                }
                if (cmbEditLicType.Items.Count > 0) cmbEditLicType.SelectedIndex = 0;
            }
        }

        private async Task InitializeFiltersAsync()
        {
            try
            {
                _isFilterInitialized = false;
                string? scopedSite = CurrentUser.ScopedSite;

                cmbFilterSite.Items.Clear();
                if (!string.IsNullOrWhiteSpace(scopedSite))
                {
                    cmbFilterSite.Items.Add(scopedSite);
                    cmbFilterSite.SelectedIndex = 0;
                    cmbFilterSite.IsEnabled = false;
                }
                else
                {
                    cmbFilterSite.IsEnabled = true;
                    cmbFilterSite.Items.Add("全部厂区");
                    try
                    {
                        DataTable dtSite = await _assetRepository.GetDistinctOptionsAsync("Site");
                        foreach (DataRow row in dtSite.Rows)
                        {
                            string? s = row["OptionValue"]?.ToString();
                            if (!string.IsNullOrWhiteSpace(s) && !cmbFilterSite.Items.Contains(s))
                                cmbFilterSite.Items.Add(s);
                        }
                    }
                    catch (Exception ex) { AppLogger.Warn("GlobalSoftwareWindow.InitSiteFilter", ex); }
                    cmbFilterSite.SelectedIndex = 0;
                }

                cmbFilterDept.Items.Clear();
                cmbFilterDept.Items.Add("全部部门");
                try
                {
                    DataTable dtDept = await _assetRepository.GetDistinctOptionsAsync("Department");
                    foreach (DataRow row in dtDept.Rows)
                    {
                        string? d = row["OptionValue"]?.ToString();
                        if (!string.IsNullOrWhiteSpace(d) && !cmbFilterDept.Items.Contains(d))
                            cmbFilterDept.Items.Add(d);
                    }
                }
                catch (Exception ex) { AppLogger.Warn("GlobalSoftwareWindow.InitDeptFilter", ex); }
                cmbFilterDept.SelectedIndex = 0;

                _isFilterInitialized = true;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.InitializeFiltersAsync", ex);
            }
        }

        public async Task LoadAllDataAsync()
        {
            if (_isLoadingAll) return;
            _isLoadingAll = true;
            if (btnRefreshAll != null) btnRefreshAll.IsEnabled = false;
            try
            {
                lblStatus.Text = "正在加载全网软件台账、商业授权与终端安全数据...";

                await _assetRepository.EnsureSoftwareTableAsync();
                await _softwareRepository.EnsureSoftwareTablesAsync();

                await Task.WhenAll(
                    LoadSummaryDataAsync(),
                    LoadLicensesDataAsync(),
                    LoadRiskAuditAsync(),
                    LoadHistoryAsync(_historyDays),
                    LoadHotfixesAndSecurityAsync(),
                    LoadPoliciesAsync(),
                    LoadCatalogRulesAsync());

                _lastLoadedUtc = DateTime.UtcNow;
                lblStatus.Text = $"就绪 · 软件库收录 {_allSummaries.Count} 款 | 商业许可 {_licensesList.Count} 项 | 检出违规 {_riskAssetsList.Count} 台次 | 变更流水 {_historyList.Count} 条 | 补丁库 {_hotfixList.Count} 条";
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.LoadAllDataAsync", ex);
                lblStatus.Text = "加载失败：" + ex.Message;
                MessageBox.Show("加载数据失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isLoadingAll = false;
                if (btnRefreshAll != null) btnRefreshAll.IsEnabled = true;
            }
        }

        #region Tab 1: 全网软件分布台账与版本下钻

        private async Task LoadSummaryDataAsync()
        {
            string? site = cmbFilterSite.SelectedItem?.ToString();
            string? dept = cmbFilterDept.SelectedItem?.ToString();

            var summaryTask = _softwareRepository.GetGlobalSoftwareSummaryFilteredAsync(null, site, dept);
            var coveredTask = _softwareRepository.GetCoveredMachinesCountAsync(site, dept);
            await Task.WhenAll(summaryTask, coveredTask);

            _allSummaries = await summaryTask;
            int coveredMachines = await coveredTask;

            lblUniqueSoftwareCount.Text = _allSummaries.Count.ToString("N0");
            lblTotalInstallCount.Text = _allSummaries.Sum(s => s.InstallCount).ToString("N0");
            lblCoveredMachinesCount.Text = coveredMachines.ToString("N0");

            ApplySummaryFilter();

            if (dgvSummary.Items.Count > 0)
            {
                dgvSummary.SelectedIndex = 0;
            }
            else
            {
                ClearSelectionDetail();
            }
        }

        private void ClearSelectionDetail()
        {
            _selectedSummary = null;
            _currentMachines = new();
            _currentVersionDistributions = new();
            if (lblSelectedInstallCount != null) lblSelectedInstallCount.Text = "0";
            if (lblMachineTitle != null) lblMachineTitle.Text = "安装终端穿透明细";
            if (lblMachinesFilteredCount != null) lblMachinesFilteredCount.Text = "0 台";
            if (rbTabMachines != null) rbTabMachines.Content = "安装终端 (0台)";
            if (rbTabVersions != null) rbTabVersions.Content = "版本分布 (0款)";
            dgvMachines.ItemsSource = null;
            dgvVersionDist.ItemsSource = null;
            if (pnlEmptyMachinesHint != null) pnlEmptyMachinesHint.Visibility = Visibility.Visible;
        }

        private void TxtSummarySearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ScheduleSearch(ApplySummaryFilter);
        }

        private async void CmbFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isFilterInitialized) return;
            try
            {
                await LoadSummaryDataAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.CmbFilter_SelectionChanged", ex);
                lblStatus.Text = "筛选软件分布失败：" + ex.Message;
            }
        }

        private void ApplySummaryFilter()
        {
            if (dgvSummary == null) return;
            string kw = (txtSummarySearch?.Text ?? string.Empty).Trim();
            List<GlobalSoftwareSummary> view;
            if (string.IsNullOrEmpty(kw))
            {
                view = _allSummaries;
            }
            else
            {
                view = _allSummaries.Where(s =>
                    (s.DisplayName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (s.CanonicalName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (s.Publisher?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
            }

            dgvSummary.ItemsSource = view;
            lblSummaryListCount.Text = view.Count == _allSummaries.Count
                ? $"共 {view.Count} 款"
                : $"筛选 {view.Count} / {_allSummaries.Count} 款";
            if (pnlEmptySummaryHint != null)
                pnlEmptySummaryHint.Visibility = view.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void DgvSummary_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgvSummary == null || lblSelectedInstallCount == null) return;
            try
            {
                if (dgvSummary.SelectedItem is GlobalSoftwareSummary summary)
                {
                    int currentVersion = ++_selectionVersion;
                    _selectedSummary = summary;
                    lblSelectedInstallCount.Text = summary.InstallCount.ToString("N0");
                    lblMachineTitle.Text = $"安装终端穿透明细 - 【{summary.DisplayName}】";

                    string? site = cmbFilterSite.SelectedItem?.ToString();
                    string? dept = cmbFilterDept.SelectedItem?.ToString();

                    await LoadBreakdownAndMachinesAsync(summary.DisplayName, site, dept, currentVersion);
                }
                else
                {
                    _selectionVersion++;
                    ClearSelectionDetail();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.DgvSummary_SelectionChanged", ex);
                lblStatus.Text = "拉取软件明细失败：" + ex.Message;
            }
        }

        private async Task LoadBreakdownAndMachinesAsync(string softwareName, string? site, string? dept, int requestVersion)
        {
            try
            {
                lblStatus.Text = $"正在拉取【{softwareName}】版本下钻与终端明细...";

                var versionTask = _softwareRepository.GetSoftwareVersionDistributionAsync(softwareName, site, dept);
                var machineTask = _softwareRepository.GetAssetsBySoftwareNameAsync(softwareName, site, dept);

                await Task.WhenAll(versionTask, machineTask);

                if (requestVersion != _selectionVersion) return;

                _currentVersionDistributions = await versionTask;
                dgvVersionDist.ItemsSource = _currentVersionDistributions;

                _currentMachines = await machineTask;
                ApplyMachineFilter();

                if (rbTabMachines != null) rbTabMachines.Content = $"安装终端 ({_currentMachines.Count}台)";
                if (rbTabVersions != null) rbTabVersions.Content = $"版本分布 ({_currentVersionDistributions.Count}款)";

                lblStatus.Text = $"就绪 · 【{softwareName}】共部署 {_currentMachines.Count} 台终端，涵盖 {_currentVersionDistributions.Count} 个版本";
            }
            catch (Exception ex)
            {
                if (requestVersion == _selectionVersion)
                {
                    lblStatus.Text = "拉取终端明细失败：" + ex.Message;
                }
            }
        }

        private void TxtMachineSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ScheduleSearch(ApplyMachineFilter);
        }

        private void ApplyMachineFilter()
        {
            if (dgvMachines == null) return;
            string kw = (txtMachineSearch?.Text ?? string.Empty).Trim();
            List<SoftwareInstalledAsset> view;
            if (string.IsNullOrEmpty(kw))
            {
                view = _currentMachines;
            }
            else
            {
                view = _currentMachines.Where(m =>
                    (m.SwNo?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.HostName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.OwnerName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.Department?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.Site?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.IPAddress?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.DisplayVersion?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.InstallLocation?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.InstallSource?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
            }

            dgvMachines.ItemsSource = view;
            lblMachinesFilteredCount.Text = view.Count == _currentMachines.Count
                ? $"共 {view.Count} 台"
                : $"筛选 {view.Count} / {_currentMachines.Count} 台";
            if (pnlEmptyMachinesHint != null)
                pnlEmptyMachinesHint.Visibility = view.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnViewModeToggle_Click(object sender, RoutedEventArgs e)
        {
            _isCompactMode = !_isCompactMode;
            ApplyViewMode();
        }

        private void ApplyViewMode()
        {
            if (btnViewModeToggle == null || colMachSite == null) return;

            if (_isCompactMode)
            {
                btnViewModeToggle.Content = "极简视图";
                btnViewModeToggle.ToolTip = "当前为极简视图（显示核心高频列）。点击切换为完整视图（展示全量技术列）";

                colMachSite.Visibility = Visibility.Collapsed;
                colMachSize.Visibility = Visibility.Collapsed;
                colMachSource.Visibility = Visibility.Collapsed;
                colMachLocation.Visibility = Visibility.Collapsed;
                colMachDate.Visibility = Visibility.Collapsed;
            }
            else
            {
                btnViewModeToggle.Content = "完整视图";
                btnViewModeToggle.ToolTip = "当前为完整视图（展示全量技术列）。点击切换为极简视图（核心高频列）";

                colMachSite.Visibility = Visibility.Visible;
                colMachSize.Visibility = Visibility.Visible;
                colMachSource.Visibility = Visibility.Visible;
                colMachLocation.Visibility = Visibility.Visible;
                colMachDate.Visibility = Visibility.Visible;
            }
        }

        private void RightTab_Checked(object sender, RoutedEventArgs e)
        {
            if (viewMachines == null || viewVersions == null) return;
            if (sender is RadioButton rb && rb.Tag is string tag)
            {
                if (tag == "machines")
                {
                    viewMachines.Visibility = Visibility.Visible;
                    viewVersions.Visibility = Visibility.Collapsed;
                    if (pnlMachineSearch != null) pnlMachineSearch.Visibility = Visibility.Visible;
                }
                else if (tag == "versions")
                {
                    viewMachines.Visibility = Visibility.Collapsed;
                    viewVersions.Visibility = Visibility.Visible;
                    if (pnlMachineSearch != null) pnlMachineSearch.Visibility = Visibility.Collapsed;
                }
            }
        }

        #endregion

        #region Tab 2: 商业许可与席位流转

        private async Task LoadLicensesDataAsync()
        {
            try
            {
                int? prevSelectedId = _selectedLicense?.LicenseId;
                _licensesList = await _softwareRepository.GetLicensesAsync();

                lblTotalLicensesCount.Text = _licensesList.Count.ToString("N0");
                lblTotalLicenseCost.Text = _licensesList.Sum(l => l.PurchaseCost).ToString("C2");
                lblTotalPurchasedSeats.Text = _licensesList.Sum(l => l.TotalSeats).ToString("N0");
                lblTotalAssignedSeats.Text = _licensesList.Sum(l => l.AssignedSeats).ToString("N0");
                lblTotalIdleSeats.Text = _licensesList.Sum(l => l.AvailableSeats).ToString("N0");
                lblExpiringLicensesCount.Text = _licensesList.Count(l =>
                    l.ExpiryStatus.Contains("临期") || l.ExpiryStatus.Contains("过期") || l.ExpiryStatus.Contains("即将到期")).ToString("N0");

                ApplyLicenseFilter();

                if (dgvLicenses.ItemsSource is List<SoftwareLicense> currentView && currentView.Count > 0)
                {
                    var restore = prevSelectedId.HasValue
                        ? currentView.FirstOrDefault(l => l.LicenseId == prevSelectedId.Value)
                        : null;
                    dgvLicenses.SelectedItem = restore ?? currentView[0];
                }
                else
                {
                    ClearLicenseDetailView();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.LoadLicensesDataAsync", ex);
            }
        }

        private void ClearLicenseDetailView()
        {
            _selectedLicense = null;
            lblSeatsDetailTitle.Text = "当前许可证已分配席位明细";
            dgvLicenseSeats.ItemsSource = null;
            dgvUnlicensedAudit.ItemsSource = null;
            dgvIdleSeatsAudit.ItemsSource = null;
            if (pnlEmptySeatsHint != null) pnlEmptySeatsHint.Visibility = Visibility.Visible;
            if (pnlEmptyUnlicensedHint != null) pnlEmptyUnlicensedHint.Visibility = Visibility.Collapsed;
            if (pnlEmptyIdleSeatsHint != null) pnlEmptyIdleSeatsHint.Visibility = Visibility.Collapsed;
        }

        private void TxtLicenseFilterSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ScheduleSearch(ApplyLicenseFilter);
        }

        private void ApplyLicenseFilter()
        {
            if (dgvLicenses == null) return;
            string kw = (txtLicenseFilterSearch?.Text ?? string.Empty).Trim();
            List<SoftwareLicense> filtered = string.IsNullOrEmpty(kw)
                ? _licensesList
                : _licensesList.Where(l =>
                    (l.SoftwareName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (l.Publisher?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (l.LicenseType?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (l.Supplier?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (l.ContractNo?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (l.ExpiryStatus?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();

            dgvLicenses.ItemsSource = filtered;
            if (lblLicenseFilteredCount != null)
                lblLicenseFilteredCount.Text = $"{filtered.Count} 项资产";
            if (pnlEmptyLicensesHint != null)
                pnlEmptyLicensesHint.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void DgvLicenses_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (dgvLicenses.SelectedItem is SoftwareLicense lic)
                {
                    int version = ++_licenseSelectionVersion;
                    _selectedLicense = lic;
                    lblSeatsDetailTitle.Text = $"【{lic.SoftwareName}】已分配席位明细 (总席位: {lic.TotalSeats} | 已分配: {lic.AssignedSeats} | 闲置: {lic.AvailableSeats})";
                    await LoadLicenseSeatsAndAuditAsync(lic, version);
                }
                else
                {
                    _licenseSelectionVersion++;
                    ClearLicenseDetailView();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.DgvLicenses_SelectionChanged", ex);
            }
        }

        private async Task LoadLicenseSeatsAndAuditAsync(SoftwareLicense lic, int requestVersion)
        {
            try
            {
                var seatsTask = _softwareRepository.GetSeatsByLicenseIdAsync(lic.LicenseId);
                var diffTask = _softwareRepository.GetLicenseAuditDiffAsync(lic.LicenseId, lic.SoftwareName);

                await Task.WhenAll(seatsTask, diffTask);
                if (requestVersion != _licenseSelectionVersion) return;

                _currentSeats = await seatsTask;
                (var unlicensed, var idle) = await diffTask;
                _currentUnlicensed = unlicensed;
                _currentIdleSeats = idle;

                dgvLicenseSeats.ItemsSource = _currentSeats;
                dgvUnlicensedAudit.ItemsSource = _currentUnlicensed;
                dgvIdleSeatsAudit.ItemsSource = _currentIdleSeats;

                if (pnlEmptySeatsHint != null)
                    pnlEmptySeatsHint.Visibility = _currentSeats.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                if (pnlEmptyUnlicensedHint != null)
                    pnlEmptyUnlicensedHint.Visibility = _currentUnlicensed.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                if (pnlEmptyIdleSeatsHint != null)
                    pnlEmptyIdleSeatsHint.Visibility = _currentIdleSeats.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.LoadLicenseSeatsAndAuditAsync", ex);
            }
        }

        private void BtnToggleNewLicensePanel_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("当前账号无管理员权限，无法登记或修改商业软件许可证。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (borderLicenseEditPanel.Visibility == Visibility.Visible)
            {
                borderLicenseEditPanel.Visibility = Visibility.Collapsed;
                ClearLicenseForm();
            }
            else
            {
                ClearLicenseForm();
                borderLicenseEditPanel.Visibility = Visibility.Visible;
                txtEditLicName.Focus();
            }
        }

        private void BtnCancelLicenseEdit_Click(object sender, RoutedEventArgs e)
        {
            borderLicenseEditPanel.Visibility = Visibility.Collapsed;
            ClearLicenseForm();
        }

        private void ClearLicenseForm()
        {
            _editingLicenseId = 0;
            _editingLicenseSnapshot = null;
            txtEditLicName.Text = string.Empty;
            txtEditLicPublisher.Text = string.Empty;
            if (cmbEditLicType.Items.Count > 0) cmbEditLicType.SelectedIndex = 0;
            txtEditLicSeats.Text = "1";
            txtEditLicCost.Text = "0.00";
            dpEditLicExpire.SelectedDate = null;
            txtEditLicSupplier.Text = string.Empty;
            btnSaveLicense.Content = "保存许可";
            if (lblLicenseFormTitle != null) lblLicenseFormTitle.Text = "登记商业软件许可证主档";
        }

        private async void BtnSaveLicense_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("当前账号无管理员权限，无法保存商业软件许可证。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string name = txtEditLicName.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show("请输入商业软件名称！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtEditLicName.Focus();
                return;
            }

            if (!int.TryParse(txtEditLicSeats.Text.Trim(), out int seats) || seats <= 0)
            {
                MessageBox.Show("采购席位数必须为大于 0 的整数！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtEditLicSeats.Focus();
                return;
            }

            if (!decimal.TryParse(txtEditLicCost.Text.Trim(), out decimal cost) || cost < 0)
            {
                MessageBox.Show("采购金额格式无效，请输入非负数字！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtEditLicCost.Focus();
                return;
            }

            string licType = cmbEditLicType.SelectedItem?.ToString()?.Trim() ?? cmbEditLicType.Text.Trim();
            if (string.IsNullOrEmpty(licType)) licType = LicenseTypes.PerDevice;

            // 编辑时保留未在简化表单中展示的扩展字段（合同号/序列号/采购日期/备注），彻底防止静默覆盖丢失
            var lic = new SoftwareLicense
            {
                LicenseId = _editingLicenseId,
                SoftwareName = name,
                Publisher = txtEditLicPublisher.Text.Trim(),
                LicenseType = licType,
                TotalSeats = seats,
                PurchaseCost = cost,
                PurchaseDate = _editingLicenseSnapshot?.PurchaseDate,
                ExpireDate = dpEditLicExpire.SelectedDate,
                Supplier = txtEditLicSupplier.Text.Trim(),
                ContractNo = _editingLicenseSnapshot?.ContractNo ?? string.Empty,
                LicenseKey = _editingLicenseSnapshot?.LicenseKey ?? string.Empty,
                Remark = _editingLicenseSnapshot?.Remark ?? string.Empty
            };

            btnSaveLicense.IsEnabled = false;
            try
            {
                bool isEdit = _editingLicenseId > 0;
                bool success = await _softwareRepository.SaveLicenseAsync(lic);
                if (success)
                {
                    MessageBox.Show(isEdit ? "商业许可证更新成功！" : "商业许可证登记成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    borderLicenseEditPanel.Visibility = Visibility.Collapsed;
                    ClearLicenseForm();
                    await LoadLicensesDataAsync();
                }
                else
                {
                    MessageBox.Show("保存许可证失败，请检查数据库连接！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.BtnSaveLicense_Click", ex);
                MessageBox.Show("保存许可证失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSaveLicense.IsEnabled = true;
            }
        }

        private void BtnEditLicenseRow_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin) return;
            if (sender is FrameworkElement fe && fe.DataContext is SoftwareLicense lic)
            {
                _editingLicenseId = lic.LicenseId;
                _editingLicenseSnapshot = lic;
                txtEditLicName.Text = lic.SoftwareName;
                txtEditLicPublisher.Text = lic.Publisher;

                if (!string.IsNullOrWhiteSpace(lic.LicenseType) && !cmbEditLicType.Items.Contains(lic.LicenseType))
                {
                    cmbEditLicType.Items.Add(lic.LicenseType);
                }
                cmbEditLicType.SelectedItem = lic.LicenseType;

                txtEditLicSeats.Text = lic.TotalSeats.ToString();
                txtEditLicCost.Text = lic.PurchaseCost.ToString("F2");
                dpEditLicExpire.SelectedDate = lic.ExpireDate;
                txtEditLicSupplier.Text = lic.Supplier;

                btnSaveLicense.Content = "更新许可";
                if (lblLicenseFormTitle != null) lblLicenseFormTitle.Text = $"编辑商业软件许可证主档 (#{lic.LicenseId})";
                borderLicenseEditPanel.Visibility = Visibility.Visible;
                txtEditLicName.Focus();
            }
        }

        private async void BtnDeleteLicenseRow_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin) return;
            if (sender is FrameworkElement fe && fe.DataContext is SoftwareLicense lic)
            {
                var result = MessageBox.Show($"确定删除商业许可证【{lic.SoftwareName}】及其所有分配席位记录吗？\n此操作不可恢复！", "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (result != MessageBoxResult.Yes) return;

                try
                {
                    await _softwareRepository.DeleteLicenseAsync(lic.LicenseId);
                    if (_editingLicenseId == lic.LicenseId)
                    {
                        borderLicenseEditPanel.Visibility = Visibility.Collapsed;
                        ClearLicenseForm();
                    }
                    await LoadLicensesDataAsync();
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("GlobalSoftwareWindow.BtnDeleteLicenseRow_Click", ex);
                    MessageBox.Show("删除许可证失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void BtnAssignSeat_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前账号为只读权限，无法分配商业授权席位。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_selectedLicense == null)
            {
                MessageBox.Show("请先在上方表格选中要分配席位的商业软件许可证！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string swNo = txtAssignSwNo.Text.Trim();
            string empNo = txtAssignEmpNo.Text.Trim();

            if (string.IsNullOrEmpty(swNo) && string.IsNullOrEmpty(empNo))
            {
                MessageBox.Show("请至少输入资产编号或员工工号进行席位分配绑定！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtAssignSwNo.Focus();
                return;
            }

            if (_selectedLicense.AvailableSeats <= 0)
            {
                var ask = MessageBox.Show($"该许可证采购席位已满（总席位: {_selectedLicense.TotalSeats}，已分配: {_selectedLicense.AssignedSeats}）！\n继续分配将导致超量授权合规风险，是否仍要分配？", "超额警告", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (ask != MessageBoxResult.Yes) return;
            }

            btnAssignSeat.IsEnabled = false;
            try
            {
                bool ok = await _softwareRepository.AssignSeatAsync(_selectedLicense.LicenseId, swNo, empNo);
                if (ok)
                {
                    txtAssignSwNo.Text = string.Empty;
                    txtAssignEmpNo.Text = string.Empty;
                    await LoadLicensesDataAsync();
                }
                else
                {
                    MessageBox.Show("席位分配失败，请核实资产编号或数据库状态！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.BtnAssignSeat_Click", ex);
                MessageBox.Show("席位分配失败：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                btnAssignSeat.IsEnabled = true;
            }
        }

        private async void BtnRemoveSeatRow_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets) return;
            if (sender is not FrameworkElement fe || fe.DataContext is not SoftwareLicenseSeat seat || seat.SeatId <= 0) return;

            string targetName = !string.IsNullOrWhiteSpace(seat.SwNo)
                ? $"{seat.SwNo} ({seat.OwnerName})"
                : seat.UserEmpNo;

            var result = MessageBox.Show($"确定收回【{targetName}】占用的正版商业授权席位吗？\n收回后该席位将释放为可用闲置状态。", "确认收回席位", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes) return;

            try
            {
                bool ok = await _softwareRepository.RemoveSeatAsync(seat.SeatId);
                if (!ok)
                {
                    MessageBox.Show("未能收回该席位（可能不存在或不属于当前授权厂区）。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                await LoadLicensesDataAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.BtnRemoveSeatRow_Click", ex);
                MessageBox.Show("收回席位失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnQuickAssignUnlicensed_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets) return;
            if (_selectedLicense == null)
            {
                MessageBox.Show("请先在上方表格选中商业许可证！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (sender is FrameworkElement fe && fe.DataContext is SoftwareInstalledAsset asset)
            {
                var ask = MessageBox.Show($"确定为终端【{asset.SwNo} ({asset.OwnerName})】快速补配【{_selectedLicense.SoftwareName}】正版席位吗？", "确认补配席位", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (ask != MessageBoxResult.Yes) return;

                try
                {
                    bool ok = await _softwareRepository.AssignSeatAsync(_selectedLicense.LicenseId, asset.SwNo, null);
                    if (ok)
                    {
                        await LoadLicensesDataAsync();
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("GlobalSoftwareWindow.BtnQuickAssignUnlicensed_Click", ex);
                    MessageBox.Show("补配席位失败：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        #endregion

        #region Tab 3: 高危违规软件安全审计

        private async Task LoadRiskAuditAsync()
        {
            try
            {
                var riskTask = _softwareRepository.GetRiskSoftwareAssetsAsync();
                var policyTask = _softwareRepository.GetSoftwarePoliciesAsync(SoftwarePolicyTypes.Blacklist);
                await Task.WhenAll(riskTask, policyTask);

                _riskAssetsList = await riskTask;
                var blPolicies = await policyTask;

                int totalCount = _riskAssetsList.Count;
                int distinctMachines = _riskAssetsList.Select(x => x.SwNo).Distinct().Count();
                int highCount = _riskAssetsList.Count(x => x.RiskLevel == RiskLevels.High || x.RiskLevel == "高危");

                lblBlacklistRuleCount.Text = blPolicies.Count.ToString("N0");
                lblRiskTotalHits.Text = totalCount.ToString("N0");
                lblRiskDistinctMachines.Text = distinctMachines.ToString("N0");
                lblHighRiskPercent.Text = totalCount > 0 ? $"{(double)highCount / totalCount:P1}" : "0.0%";

                ApplyRiskFilter();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.LoadRiskAuditAsync", ex);
            }
        }

        private void TxtRiskSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ScheduleSearch(ApplyRiskFilter);
        }

        private void ApplyRiskFilter()
        {
            if (dgvRiskAssets == null) return;
            string kw = (txtRiskSearch?.Text ?? string.Empty).Trim();

            var view = _riskAssetsList.AsEnumerable();
            if (!string.IsNullOrEmpty(kw))
            {
                view = view.Where(m =>
                    (m.SwNo?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.HostName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.OwnerName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.SoftwareName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.IPAddress?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.Department?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.Site?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (m.RiskReason?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false));
            }

            var list = view.ToList();
            dgvRiskAssets.ItemsSource = list;
            lblRiskFilteredCount.Text = list.Count == _riskAssetsList.Count
                ? $"共 {list.Count} 条违规记录"
                : $"筛选 {list.Count} / {_riskAssetsList.Count} 条";
            if (pnlEmptyRiskHint != null)
                pnlEmptyRiskHint.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        #endregion

        #region Tab 4: 软件变更审计流水

        private void UpdateHistoryPeriodHighlight()
        {
            if (btnHistoryAll == null || btnHistory7Days == null || btnHistory30Days == null) return;
            var primary = TryFindResource("PrimaryButton") as Style;
            var secondary = TryFindResource("SecondaryButton") as Style;
            btnHistoryAll.Style = _historyDays == 0 ? primary : secondary;
            btnHistory7Days.Style = _historyDays == 7 ? primary : secondary;
            btnHistory30Days.Style = _historyDays == 30 ? primary : secondary;
        }

        private async Task LoadHistoryAsync(int days = 0)
        {
            try
            {
                _historyDays = days;
                UpdateHistoryPeriodHighlight();

                string? actionType = null;
                if (cmbHistoryAction.SelectedItem is ComboBoxItem item)
                {
                    string tag = item.Tag?.ToString() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(tag)) actionType = tag;
                }

                _historyList = await _softwareRepository.GetSoftwareChangeHistoryAsync(days: days, actionType: actionType);
                ApplyHistoryFilter();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.LoadHistoryAsync", ex);
            }
        }

        private async void CmbHistoryAction_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            try
            {
                await LoadHistoryAsync(_historyDays);
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.CmbHistoryAction_SelectionChanged", ex);
            }
        }

        private void TxtHistorySearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ScheduleSearch(ApplyHistoryFilter);
        }

        private void ApplyHistoryFilter()
        {
            if (dgvHistory == null) return;
            string kw = (txtHistorySearch?.Text ?? string.Empty).Trim();
            List<SoftwareChangeHistory> view = string.IsNullOrEmpty(kw)
                ? _historyList
                : _historyList.Where(h =>
                    (h.SwNo?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (h.HostName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (h.OwnerName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (h.Department?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (h.SoftwareName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (h.SoftwareVersion?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (h.Publisher?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();

            dgvHistory.ItemsSource = view;
            if (pnlEmptyHistoryHint != null)
                pnlEmptyHistoryHint.Visibility = view.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void BtnHistoryAll_Click(object sender, RoutedEventArgs e)
        {
            try { await LoadHistoryAsync(0); }
            catch (Exception ex) { AppLogger.Warn("GlobalSoftwareWindow.BtnHistoryAll_Click", ex); }
        }

        private async void BtnHistory7Days_Click(object sender, RoutedEventArgs e)
        {
            try { await LoadHistoryAsync(7); }
            catch (Exception ex) { AppLogger.Warn("GlobalSoftwareWindow.BtnHistory7Days_Click", ex); }
        }

        private async void BtnHistory30Days_Click(object sender, RoutedEventArgs e)
        {
            try { await LoadHistoryAsync(30); }
            catch (Exception ex) { AppLogger.Warn("GlobalSoftwareWindow.BtnHistory30Days_Click", ex); }
        }

        #endregion

        #region Tab 5: 系统补丁与终端安全

        private async Task LoadHotfixesAndSecurityAsync()
        {
            try
            {
                var hotfixTask = _softwareRepository.GetHotfixAssetsAsync();
                var secTask = _softwareRepository.GetSecurityAssetsAsync();

                await Task.WhenAll(hotfixTask, secTask);

                _hotfixList = await hotfixTask;
                _securityList = await secTask;

                lblTotalHotfixCount.Text = _hotfixList.Count.ToString("N0");
                lblHotfixCoveredAssets.Text = $"{_hotfixList.Select(h => h.SwNo).Distinct().Count():N0} 台";

                int totalSec = _securityList.Count;
                if (totalSec > 0)
                {
                    int rtOk = _securityList.Count(s => s.IsRealTimeProtectionEnabled);
                    int defOk = _securityList.Count(s => s.IsDefinitionsUpToDate);
                    int fwOk = _securityList.Count(s => s.IsFirewallEnabled);

                    lblAvRealTimeRate.Text = $"{(double)rtOk / totalSec:P0}";
                    lblAvDefsRate.Text = $"{(double)defOk / totalSec:P0}";
                    lblFirewallRate.Text = $"{(double)fwOk / totalSec:P0}";
                }
                else
                {
                    lblAvRealTimeRate.Text = "--";
                    lblAvDefsRate.Text = "--";
                    lblFirewallRate.Text = "--";
                }

                ApplyHotfixFilter();
                ApplySecurityFilter();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.LoadHotfixesAndSecurityAsync", ex);
            }
        }

        private void TxtHotfixSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ScheduleSearch(ApplyHotfixFilter);
        }

        private void ApplyHotfixFilter()
        {
            if (dgvHotfixes == null) return;
            string kw = (txtHotfixSearch?.Text ?? string.Empty).Trim();
            List<HotfixAssetItem> view = string.IsNullOrEmpty(kw)
                ? _hotfixList
                : _hotfixList.Where(h =>
                    (h.HotfixCode?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (h.Description?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (h.SwNo?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (h.HostName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (h.Department?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (h.OwnerName?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();

            dgvHotfixes.ItemsSource = view;
            if (pnlEmptyHotfixesHint != null)
                pnlEmptyHotfixesHint.Visibility = view.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ChkSecurityRiskOnly_Click(object sender, RoutedEventArgs e)
        {
            ApplySecurityFilter();
        }

        private void ApplySecurityFilter()
        {
            if (dgvSecurity == null) return;
            bool riskOnly = chkSecurityRiskOnly.IsChecked == true;
            List<SecurityAssetItem> view = riskOnly
                ? _securityList.Where(s => !string.Equals(s.HealthLevel, "安全合规", StringComparison.Ordinal)).ToList()
                : _securityList;

            dgvSecurity.ItemsSource = view;
            if (pnlEmptySecurityHint != null)
                pnlEmptySecurityHint.Visibility = view.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void BtnRefreshSecurity_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await LoadHotfixesAndSecurityAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.BtnRefreshSecurity_Click", ex);
            }
        }

        #endregion

        #region Tab 6: 策略与归一化规则库

        private async Task LoadPoliciesAsync()
        {
            try
            {
                _policiesList = await _softwareRepository.GetSoftwarePoliciesAsync();
                dgvPolicies.ItemsSource = _policiesList.Where(p => p.PolicyType == SoftwarePolicyTypes.Blacklist).ToList();
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.LoadPoliciesAsync", ex);
            }
        }

        private async Task LoadCatalogRulesAsync()
        {
            try
            {
                _rulesList = await _softwareRepository.GetCatalogRulesAsync();
                dgvCatalogRules.ItemsSource = _rulesList;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.LoadCatalogRulesAsync", ex);
            }
        }

        private async void BtnSavePolicy_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("当前账号无管理员权限，无法维护合规策略。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string pattern = txtPolicyPattern.Text.Trim();
            if (string.IsNullOrEmpty(pattern))
            {
                MessageBox.Show("请输入软件匹配特征关键词！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtPolicyPattern.Focus();
                return;
            }

            string riskLevel = (cmbPolicyRisk.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? RiskLevels.High;
            string remark = txtPolicyRemark.Text.Trim();

            var policy = new SoftwarePolicy
            {
                PolicyId = _editingPolicyId,
                SoftwarePattern = pattern,
                PolicyType = SoftwarePolicyTypes.Blacklist,
                MaxSeats = 0,
                RiskLevel = riskLevel,
                Remark = remark
            };

            btnSavePolicy.IsEnabled = false;
            try
            {
                bool isEdit = _editingPolicyId > 0;
                bool success = await _softwareRepository.SaveSoftwarePolicyAsync(policy);
                if (success)
                {
                    MessageBox.Show(isEdit ? "黑名单策略更新成功！" : "黑名单策略新增成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    ClearPolicyForm();
                    await LoadPoliciesAsync();
                    await LoadRiskAuditAsync();
                }
                else
                {
                    MessageBox.Show("保存策略失败，请检查数据库连接！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.BtnSavePolicy_Click", ex);
                MessageBox.Show("保存策略失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSavePolicy.IsEnabled = true;
            }
        }

        private void BtnClearPolicyForm_Click(object sender, RoutedEventArgs e)
        {
            ClearPolicyForm();
        }

        private void ClearPolicyForm()
        {
            _editingPolicyId = 0;
            txtPolicyPattern.Text = string.Empty;
            cmbPolicyRisk.SelectedIndex = 0;
            txtPolicyRemark.Text = string.Empty;
            btnSavePolicy.Content = "保存策略";
        }

        private void BtnEditPolicyRow_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin) return;
            if (sender is FrameworkElement fe && fe.DataContext is SoftwarePolicy policy)
            {
                _editingPolicyId = policy.PolicyId;
                txtPolicyPattern.Text = policy.SoftwarePattern;

                foreach (ComboBoxItem item in cmbPolicyRisk.Items)
                {
                    if (item.Content?.ToString() == policy.RiskLevel)
                    {
                        cmbPolicyRisk.SelectedItem = item;
                        break;
                    }
                }

                txtPolicyRemark.Text = policy.Remark;
                btnSavePolicy.Content = "更新策略";
                txtPolicyPattern.Focus();
            }
        }

        private async void BtnDeletePolicyRow_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin) return;
            if (sender is FrameworkElement fe && fe.DataContext is SoftwarePolicy policy)
            {
                var result = MessageBox.Show($"确定删除黑名单策略【{policy.SoftwarePattern}】吗？", "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (result != MessageBoxResult.Yes) return;

                try
                {
                    await _softwareRepository.DeleteSoftwarePolicyAsync(policy.PolicyId);
                    if (_editingPolicyId == policy.PolicyId) ClearPolicyForm();
                    await LoadPoliciesAsync();
                    await LoadRiskAuditAsync();
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("GlobalSoftwareWindow.BtnDeletePolicyRow_Click", ex);
                    MessageBox.Show("删除策略失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void BtnSaveRule_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("当前账号无管理员权限，无法维护软件归一化规则。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string pattern = txtRulePattern.Text.Trim();
            string canonical = txtRuleCanonical.Text.Trim();

            if (string.IsNullOrEmpty(pattern) || string.IsNullOrEmpty(canonical))
            {
                MessageBox.Show("请输入匹配正则表达式和归一化规范产品名！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtRulePattern.Focus();
                return;
            }

            try
            {
                _ = new Regex(pattern, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));
            }
            catch (ArgumentException rxEx)
            {
                MessageBox.Show($"正则表达式语法无效：{rxEx.Message}", "正则校验失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtRulePattern.Focus();
                return;
            }

            var rule = new SoftwareCatalogRule
            {
                RuleId = _editingRuleId,
                MatchPattern = pattern,
                CanonicalName = canonical,
                Category = cmbRuleCategory.Text.Trim(),
                DefaultPublisher = txtRulePublisher.Text.Trim(),
                IsActive = _editingRuleId > 0 ? _editingRuleIsActive : true
            };

            btnSaveRule.IsEnabled = false;
            try
            {
                bool isEdit = _editingRuleId > 0;
                bool ok = await _softwareRepository.SaveCatalogRuleAsync(rule);
                if (ok)
                {
                    MessageBox.Show(isEdit ? "归一化清洗规则更新成功！" : "归一化清洗规则新增成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    ClearRuleForm();
                    await LoadCatalogRulesAsync();
                }
                else
                {
                    MessageBox.Show("保存归一化规则失败，请检查数据库！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.BtnSaveRule_Click", ex);
                MessageBox.Show("保存归一化规则失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSaveRule.IsEnabled = true;
            }
        }

        private void BtnClearRuleForm_Click(object sender, RoutedEventArgs e)
        {
            ClearRuleForm();
        }

        private void ClearRuleForm()
        {
            _editingRuleId = 0;
            _editingRuleIsActive = true;
            txtRulePattern.Text = string.Empty;
            txtRuleCanonical.Text = string.Empty;
            cmbRuleCategory.Text = "办公套件";
            txtRulePublisher.Text = string.Empty;
            btnSaveRule.Content = "保存规则";
        }

        private void BtnEditRuleRow_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin) return;
            if (sender is FrameworkElement fe && fe.DataContext is SoftwareCatalogRule rule)
            {
                _editingRuleId = rule.RuleId;
                _editingRuleIsActive = rule.IsActive;
                txtRulePattern.Text = rule.MatchPattern;
                txtRuleCanonical.Text = rule.CanonicalName;
                cmbRuleCategory.Text = rule.Category;
                txtRulePublisher.Text = rule.DefaultPublisher;
                btnSaveRule.Content = "更新规则";
                txtRulePattern.Focus();
            }
        }

        private async void BtnDeleteRuleRow_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin) return;
            if (sender is FrameworkElement fe && fe.DataContext is SoftwareCatalogRule rule)
            {
                var result = MessageBox.Show($"确定删除归一化清洗规则【{rule.MatchPattern} -> {rule.CanonicalName}】吗？", "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (result != MessageBoxResult.Yes) return;

                try
                {
                    await _softwareRepository.DeleteCatalogRuleAsync(rule.RuleId);
                    if (_editingRuleId == rule.RuleId) ClearRuleForm();
                    await LoadCatalogRulesAsync();
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("GlobalSoftwareWindow.BtnDeleteRuleRow_Click", ex);
                    MessageBox.Show("删除归一化规则失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        #endregion

        #region 全局异步导出与刷新

        private void MainTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lblStatus == null || mainTabControl == null) return;
            if (!ReferenceEquals(e.Source, mainTabControl)) return;

            switch (mainTabControl.SelectedIndex)
            {
                case 0:
                    lblStatus.Text = $"全网软件分布台账 · 共 {_allSummaries.Count} 款软件";
                    break;
                case 1:
                    lblStatus.Text = $"商业许可证与席位流转 · 管理 {_licensesList.Count} 项商业软件授权";
                    break;
                case 2:
                    lblStatus.Text = $"高危违规软件安全审计 · 命中 {_riskAssetsList.Count} 台次违规安装";
                    break;
                case 3:
                    lblStatus.Text = $"软件变更审计流水 · 记录 {_historyList.Count} 条增删变动日志";
                    break;
                case 4:
                    lblStatus.Text = $"系统补丁与终端安全 · 清点 {_hotfixList.Count} 条 QFE 补丁，评估 {_securityList.Count} 台终端安全基线";
                    break;
                case 5:
                    lblStatus.Text = $"策略与归一化规则库 · 包含 {_rulesList.Count} 条正则清洗规则与 {_policiesList.Count(p => p.PolicyType == SoftwarePolicyTypes.Blacklist)} 条黑名单";
                    break;
            }
        }

        private async void BtnExportCurrentTab_Click(object sender, RoutedEventArgs e)
        {
            btnExportCurrent.IsEnabled = false;
            try
            {
                switch (mainTabControl.SelectedIndex)
                {
                    case 0: await ExportTab1Async(); break;
                    case 1: await ExportTab2Async(); break;
                    case 2: await ExportTab3Async(); break;
                    case 3: await ExportTab4Async(); break;
                    case 4: await ExportTab5Async(); break;
                    case 5: await ExportTab6Async(); break;
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("GlobalSoftwareWindow.BtnExportCurrentTab_Click", ex);
                MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnExportCurrent.IsEnabled = true;
            }
        }

        private async Task ExportTab1Async()
        {
            var data = (dgvSummary.ItemsSource as IEnumerable<GlobalSoftwareSummary>)?.ToList() ?? _allSummaries.ToList();
            if (data.Count == 0)
            {
                MessageBox.Show("暂无软件汇总数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "导出全网软件分布台账 (Excel)",
                FileName = $"全网软件分布台账_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx"
            };
            if (dialog.ShowDialog() != true) return;

            lblStatus.Text = "正在导出全网软件分布台账...";
            string path = dialog.FileName;
            await Task.Run(() => SoftwareExcelExporter.ExportSummary(data, path));
            lblStatus.Text = $"已导出 {data.Count} 款软件汇总至 {path}";
            MessageBox.Show($"成功导出 {data.Count} 款全网软件汇总数据至 Excel！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async Task ExportTab2Async()
        {
            var data = (dgvLicenses.ItemsSource as IEnumerable<SoftwareLicense>)?.ToList() ?? _licensesList.ToList();
            if (data.Count == 0)
            {
                MessageBox.Show("暂无商业许可证数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "导出商业软件许可证与席位主档 (Excel)",
                FileName = $"商业软件许可证与席位主档_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx"
            };
            if (dialog.ShowDialog() != true) return;

            lblStatus.Text = "正在导出商业软件许可证主档...";
            string path = dialog.FileName;
            await Task.Run(() => SoftwareExcelExporter.ExportLicenses(data, path));
            lblStatus.Text = $"已导出 {data.Count} 项商业软件许可证至 {path}";
            MessageBox.Show($"成功导出 {data.Count} 项商业软件许可证主档至 Excel！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async Task ExportTab3Async()
        {
            var data = (dgvRiskAssets.ItemsSource as IEnumerable<RiskSoftwareAssetItem>)?.ToList() ?? _riskAssetsList.ToList();
            if (data.Count == 0)
            {
                MessageBox.Show("暂无违规软件数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "导出高危违规软件安全审计整改单 (Excel)",
                FileName = $"违规黑名单软件安全审计整改单_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx"
            };
            if (dialog.ShowDialog() != true) return;

            lblStatus.Text = "正在导出高危违规安全审计记录...";
            string path = dialog.FileName;
            await Task.Run(() => SoftwareExcelExporter.ExportRiskAudit(data, path));
            lblStatus.Text = $"已导出 {data.Count} 条违规记录至 {path}";
            MessageBox.Show($"成功导出 {data.Count} 条违规安全审计记录至 Excel！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async Task ExportTab4Async()
        {
            var data = (dgvHistory.ItemsSource as IEnumerable<SoftwareChangeHistory>)?.ToList() ?? _historyList.ToList();
            if (data.Count == 0)
            {
                MessageBox.Show("暂无软件变更流水数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "导出全网软件变动审计流水 (Excel)",
                FileName = $"全网软件变更审计流水_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx"
            };
            if (dialog.ShowDialog() != true) return;

            lblStatus.Text = "正在导出软件变更审计流水...";
            string path = dialog.FileName;
            await Task.Run(() => SoftwareExcelExporter.ExportHistory(data, path));
            lblStatus.Text = $"已导出 {data.Count} 条变更流水至 {path}";
            MessageBox.Show($"成功导出 {data.Count} 条软件变更流水记录至 Excel！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async Task ExportTab5Async()
        {
            bool exportSecurity = tabSecuritySub != null && tabSecuritySub.SelectedIndex == 1;
            if (exportSecurity)
            {
                var data = (dgvSecurity.ItemsSource as IEnumerable<SecurityAssetItem>)?.ToList() ?? _securityList.ToList();
                if (data.Count == 0)
                {
                    MessageBox.Show("暂无终端安全健康度数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var dialog = new SaveFileDialog
                {
                    Title = "导出终端安全健康度清单 (Excel)",
                    FileName = $"终端防病毒与防火墙健康度_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                    Filter = "Excel 工作簿 (*.xlsx)|*.xlsx"
                };
                if (dialog.ShowDialog() != true) return;

                lblStatus.Text = "正在导出终端安全健康度...";
                string path = dialog.FileName;
                await Task.Run(() => SoftwareExcelExporter.ExportSecurity(data, path));
                lblStatus.Text = $"已导出 {data.Count} 条终端安全记录至 {path}";
                MessageBox.Show($"成功导出 {data.Count} 条终端安全健康度记录至 Excel！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                var data = (dgvHotfixes.ItemsSource as IEnumerable<HotfixAssetItem>)?.ToList() ?? _hotfixList.ToList();
                if (data.Count == 0)
                {
                    MessageBox.Show("暂无系统补丁清点数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var dialog = new SaveFileDialog
                {
                    Title = "导出 Windows 系统补丁清点 (Excel)",
                    FileName = $"Windows系统补丁清点_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                    Filter = "Excel 工作簿 (*.xlsx)|*.xlsx"
                };
                if (dialog.ShowDialog() != true) return;

                lblStatus.Text = "正在导出 Windows 系统补丁清点...";
                string path = dialog.FileName;
                await Task.Run(() => SoftwareExcelExporter.ExportHotfixes(data, path));
                lblStatus.Text = $"已导出 {data.Count} 条系统补丁记录至 {path}";
                MessageBox.Show($"成功导出 {data.Count} 条系统补丁清点记录至 Excel！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async Task ExportTab6Async()
        {
            bool exportPolicies = tabRulesSub != null && tabRulesSub.SelectedIndex == 0;
            if (exportPolicies)
            {
                var data = _policiesList.Where(p => p.PolicyType == SoftwarePolicyTypes.Blacklist).ToList();
                if (data.Count == 0)
                {
                    MessageBox.Show("暂无黑名单策略规则可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var dialog = new SaveFileDialog
                {
                    Title = "导出高危违规黑名单策略 (Excel)",
                    FileName = $"高危违规黑名单策略_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                    Filter = "Excel 工作簿 (*.xlsx)|*.xlsx"
                };
                if (dialog.ShowDialog() != true) return;

                lblStatus.Text = "正在导出黑名单策略...";
                string path = dialog.FileName;
                await Task.Run(() => SoftwareExcelExporter.ExportPolicies(data, path));
                lblStatus.Text = $"已导出 {data.Count} 条黑名单策略至 {path}";
                MessageBox.Show($"成功导出 {data.Count} 条黑名单策略至 Excel！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                var data = _rulesList.ToList();
                if (data.Count == 0)
                {
                    MessageBox.Show("暂无软件归一化清洗规则可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var dialog = new SaveFileDialog
                {
                    Title = "导出软件归一化规则库 (Excel)",
                    FileName = $"软件归一化与清洗规则库_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                    Filter = "Excel 工作簿 (*.xlsx)|*.xlsx"
                };
                if (dialog.ShowDialog() != true) return;

                lblStatus.Text = "正在导出软件归一化规则库...";
                string path = dialog.FileName;
                await Task.Run(() => SoftwareExcelExporter.ExportCatalogRules(data, path));
                lblStatus.Text = $"已导出 {data.Count} 条归一化规则至 {path}";
                MessageBox.Show($"成功导出 {data.Count} 条软件归一化规则至 Excel！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadAllDataAsync();
        }

        #endregion
    }
}
