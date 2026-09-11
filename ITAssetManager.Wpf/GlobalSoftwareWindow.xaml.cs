using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ITAssetManager;
using ITAssetManager.Wpf.Services;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 全网软件台账与合规安全审计工作台
    /// 包含：全网软件分布与版本下钻、商用授权席位合规、高危黑名单安全审计、策略规则库管理
    /// </summary>
    public partial class GlobalSoftwareWindow : Window
    {
        private readonly SoftwareRepository _softwareRepository = new();
        private readonly AssetRepository _assetRepository = new();
        private readonly DictRepository _dictRepository = new();

        // 数据集合
        private List<GlobalSoftwareSummary> _allSummaries = new();
        private List<SoftwareInstalledAsset> _currentMachines = new();
        private GlobalSoftwareSummary? _selectedSummary;
        private List<SoftwareVersionDistribution> _currentVersionDistributions = new();

        private List<LicenseComplianceItem> _licenseComplianceList = new();
        private List<RiskSoftwareAssetItem> _riskAssetsList = new();
        private List<SoftwarePolicy> _policiesList = new();

        private int _editingPolicyId = 0;
        private bool _isFilterInitialized = false;
        private int _selectionVersion = 0;

        public GlobalSoftwareWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await InitializeFiltersAsync();
            await LoadAllDataAsync();
        }

        private async Task InitializeFiltersAsync()
        {
            try
            {
                cmbFilterSite.Items.Clear();
                cmbFilterSite.Items.Add("全部厂区");
                var sites = await _dictRepository.GetItemsAsync(DictRepository.TypeSite);
                foreach (var s in sites) cmbFilterSite.Items.Add(s);
                cmbFilterSite.SelectedIndex = 0;

                cmbFilterDept.Items.Clear();
                cmbFilterDept.Items.Add("全部部门");
                var depts = await _dictRepository.GetItemsAsync(DictRepository.TypeDepartment);
                foreach (var d in depts) cmbFilterDept.Items.Add(d);
                cmbFilterDept.SelectedIndex = 0;

                _isFilterInitialized = true;
            }
            catch (Exception ex)
            {
                Console.WriteLine("初始化筛选项失败：" + ex.Message);
            }
        }

        public async Task LoadAllDataAsync()
        {
            try
            {
                lblStatus.Text = "正在加载全网软件台账与合规审计数据...";

                await _assetRepository.EnsureSoftwareTableAsync();
                await _softwareRepository.EnsureSoftwarePolicyTableAsync();

                await Task.WhenAll(
                    LoadSummaryDataAsync(),
                    LoadLicenseComplianceAsync(),
                    LoadRiskAuditAsync(),
                    LoadPoliciesAsync());

                lblStatus.Text = $"就绪 · 软件库统计 {_allSummaries.Count} 款 | 商用管控 {_licenseComplianceList.Count} 项 | 检出违规 {_riskAssetsList.Count} 台次";
            }
            catch (Exception ex)
            {
                lblStatus.Text = "加载失败：" + ex.Message;
                MessageBox.Show("加载数据失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #region Tab 1: 全网软件分布台账与版本下钻

        private async Task LoadSummaryDataAsync()
        {
            string? site = cmbFilterSite.SelectedItem?.ToString();
            string? dept = cmbFilterDept.SelectedItem?.ToString();

            _allSummaries = await _softwareRepository.GetGlobalSoftwareSummaryFilteredAsync(null, site, dept);

            // KPI 指标
            int uniqueCount = _allSummaries.Count;
            int totalSeats = _allSummaries.Sum(s => s.InstallCount);
            lblUniqueSoftwareCount.Text = uniqueCount.ToString("N0");
            lblTotalInstallCount.Text = totalSeats.ToString("N0");

            var grouped = await _softwareRepository.GetAllSoftwareGroupedBySwNoAsync();
            lblCoveredMachinesCount.Text = grouped.Count.ToString("N0");

            ApplySummaryFilter();

            if (_allSummaries.Count > 0)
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
            lblSelectedInstallCount.Text = "0";
            lblBreakdownSoftwareName.Text = "（未选择软件）";
            icVersionDistribution.ItemsSource = null;
            lblMachineTitle.Text = "安装终端穿透明细";
            lblMachineCount.Text = "共 0 台";
            dgvMachines.ItemsSource = null;
        }

        private void TxtSummarySearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplySummaryFilter();
        }

        private async void CmbFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isFilterInitialized) return;
            await LoadSummaryDataAsync();
        }

        private async void BtnResetFilter_Click(object sender, RoutedEventArgs e)
        {
            txtSummarySearch.Text = string.Empty;
            cmbFilterSite.SelectedIndex = 0;
            cmbFilterDept.SelectedIndex = 0;
            await LoadSummaryDataAsync();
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
                    (s.Publisher?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
            }

            dgvSummary.ItemsSource = view;
            lblSummaryTotal.Text = view.Count == _allSummaries.Count
                ? $"共 {view.Count} 款"
                : $"筛选出 {view.Count} / {_allSummaries.Count} 款";
        }

        private async void DgvSummary_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgvSummary == null || lblSelectedInstallCount == null) return;
            if (dgvSummary.SelectedItem is GlobalSoftwareSummary summary)
            {
                int currentVersion = ++_selectionVersion;
                _selectedSummary = summary;
                lblSelectedInstallCount.Text = summary.InstallCount.ToString("N0");
                lblBreakdownSoftwareName.Text = $"【{summary.DisplayName}】";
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

        private async Task LoadBreakdownAndMachinesAsync(string softwareName, string? site, string? dept, int requestVersion)
        {
            try
            {
                lblStatus.Text = $"正在拉取【{softwareName}】版本下钻与终端明细...";

                var versionTask = _softwareRepository.GetSoftwareVersionDistributionAsync(softwareName, site, dept);
                var machineTask = _softwareRepository.GetAssetsBySoftwareNameAsync(softwareName, site, dept);

                await Task.WhenAll(versionTask, machineTask);

                // 异步竞态守卫：若用户已点击其他软件（版本号已变更），丢弃当前慢查询结果
                if (requestVersion != _selectionVersion) return;

                _currentVersionDistributions = await versionTask;
                icVersionDistribution.ItemsSource = _currentVersionDistributions;

                _currentMachines = await machineTask;
                ApplyMachineFilter();

                lblStatus.Text = $"就绪 · 【{softwareName}】共部署 {_currentMachines.Count} 台终端，涵盖 {_currentVersionDistributions.Count} 个版本分布";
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
            ApplyMachineFilter();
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
                    (m.InstallLocation?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
            }

            dgvMachines.ItemsSource = view;
            lblMachineCount.Text = view.Count == _currentMachines.Count
                ? $"共 {view.Count} 台"
                : $"筛选出 {view.Count} / {_currentMachines.Count} 台";
        }

        private void DgvMachines_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (dgvMachines.SelectedItem is SoftwareInstalledAsset asset && !string.IsNullOrWhiteSpace(asset.SwNo))
            {
                new AssetEditWindow(asset.SwNo) { Owner = this }.ShowDialogCentered();
            }
        }

        #endregion

        #region Tab 2: 正版商用授权合规

        private async Task LoadLicenseComplianceAsync()
        {
            try
            {
                _licenseComplianceList = await _softwareRepository.GetLicenseComplianceSummaryAsync();

                int totalCount = _licenseComplianceList.Count;
                int overCount = _licenseComplianceList.Count(x => x.InstalledSeats > x.MaxSeats);
                int normalCount = _licenseComplianceList.Count(x => x.InstalledSeats <= x.MaxSeats && (x.MaxSeats - x.InstalledSeats) <= (x.MaxSeats * 0.4));
                int surplusCount = _licenseComplianceList.Count(x => (x.MaxSeats - x.InstalledSeats) > (x.MaxSeats * 0.4) && x.InstalledSeats < x.MaxSeats);

                lblLicensePolicyCount.Text = totalCount.ToString();
                lblLicenseOverCount.Text = overCount.ToString();
                lblLicenseNormalCount.Text = normalCount.ToString();
                lblLicenseSurplusCount.Text = surplusCount.ToString();

                ApplyLicenseFilter();
            }
            catch (Exception ex)
            {
                Console.WriteLine("加载授权合规失败：" + ex.Message);
            }
        }

        private void TxtLicenseSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyLicenseFilter();
        }

        private void ApplyLicenseFilter()
        {
            if (dgvLicenseCompliance == null) return;
            string kw = (txtLicenseSearch?.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(kw))
            {
                dgvLicenseCompliance.ItemsSource = _licenseComplianceList;
            }
            else
            {
                dgvLicenseCompliance.ItemsSource = _licenseComplianceList.Where(x =>
                    (x.SoftwarePattern?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.Remark?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.Status?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
            }
        }

        private async void BtnEditLicenseSeats_Click(object sender, RoutedEventArgs e)
        {
            if (dgvLicenseCompliance.SelectedItem is not LicenseComplianceItem item)
            {
                MessageBox.Show("请先在表格中选择要调整席位的商用软件！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string prompt = $"请输入【{item.SoftwarePattern}】的企业采购正版授权席位数：";
            string? input = InputDialog.Show(this, prompt, item.MaxSeats.ToString());
            if (string.IsNullOrWhiteSpace(input)) return;

            if (!int.TryParse(input.Trim(), out int newSeats) || newSeats < 0)
            {
                MessageBox.Show("授权席位数必须为大于等于 0 的整数！", "格式错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var policy = _policiesList.FirstOrDefault(p => p.PolicyId == item.PolicyId);
            if (policy != null)
            {
                policy.MaxSeats = newSeats;
                await _softwareRepository.SaveSoftwarePolicyAsync(policy);
            }
            else
            {
                await _softwareRepository.SaveSoftwarePolicyAsync(new SoftwarePolicy
                {
                    PolicyId = item.PolicyId,
                    SoftwarePattern = item.SoftwarePattern,
                    PolicyType = SoftwarePolicyTypes.License,
                    MaxSeats = newSeats,
                    RiskLevel = RiskLevels.Low,
                    Remark = item.Remark
                });
            }

            await LoadLicenseComplianceAsync();
            await LoadPoliciesAsync();
            MessageBox.Show($"已成功将【{item.SoftwarePattern}】的采购席位更新为 {newSeats} 套！", "修改成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void DgvLicenseCompliance_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            BtnEditLicenseSeats_Click(sender, e);
        }

        private void BtnJumpToMachines_Click(object sender, RoutedEventArgs e)
        {
            if (dgvLicenseCompliance.SelectedItem is not LicenseComplianceItem item)
            {
                MessageBox.Show("请先在表格中选择要穿透查看的商用软件！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 切换到 Tab 1 并过滤搜索
            mainTabControl.SelectedIndex = 0;
            txtSummarySearch.Text = item.SoftwarePattern;
        }

        #endregion

        #region Tab 3: 高危违规软件安全审计

        private async Task LoadRiskAuditAsync()
        {
            try
            {
                _riskAssetsList = await _softwareRepository.GetRiskSoftwareAssetsAsync();

                int totalCount = _riskAssetsList.Count;
                int highCount = _riskAssetsList.Count(x => x.RiskLevel == RiskLevels.High);
                int otherCount = totalCount - highCount;

                lblRiskMachineCount.Text = totalCount.ToString();
                lblRiskHighCount.Text = highCount.ToString();
                lblRiskOtherCount.Text = otherCount.ToString();

                ApplyRiskFilter();
            }
            catch (Exception ex)
            {
                Console.WriteLine("加载安全审计失败：" + ex.Message);
            }
        }

        private void TxtRiskSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyRiskFilter();
        }

        private void CmbRiskLevelFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgvRiskAssets == null) return;
            ApplyRiskFilter();
        }

        private void ApplyRiskFilter()
        {
            if (dgvRiskAssets == null) return;
            string kw = (txtRiskSearch?.Text ?? string.Empty).Trim();
            string selectedLevel = (cmbRiskLevelFilter?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "全部风险级别";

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
                    (m.Site?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false));
            }

            if (selectedLevel != "全部风险级别")
            {
                view = view.Where(m => m.RiskLevel == selectedLevel);
            }

            dgvRiskAssets.ItemsSource = view.ToList();
        }

        private void DgvRiskAssets_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (dgvRiskAssets.SelectedItem is RiskSoftwareAssetItem item && !string.IsNullOrWhiteSpace(item.SwNo))
            {
                new AssetEditWindow(item.SwNo) { Owner = this }.ShowDialogCentered();
            }
        }

        #endregion

        #region Tab 4: 策略规则设置与维护

        private async Task LoadPoliciesAsync()
        {
            try
            {
                _policiesList = await _softwareRepository.GetSoftwarePoliciesAsync();
                dgvPolicies.ItemsSource = _policiesList;
            }
            catch (Exception ex)
            {
                Console.WriteLine("加载策略规则失败：" + ex.Message);
            }
        }

        private async void BtnSavePolicy_Click(object sender, RoutedEventArgs e)
        {
            string pattern = txtPolicyPattern.Text.Trim();
            if (string.IsNullOrEmpty(pattern))
            {
                MessageBox.Show("请输入软件匹配特征关键词！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtPolicyPattern.Focus();
                return;
            }

            string policyType = (cmbPolicyType.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? SoftwarePolicyTypes.Blacklist;
            int.TryParse(txtPolicySeats.Text.Trim(), out int maxSeats);
            string riskLevel = (cmbPolicyRisk.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? RiskLevels.High;
            string remark = txtPolicyRemark.Text.Trim();

            var policy = new SoftwarePolicy
            {
                PolicyId = _editingPolicyId,
                SoftwarePattern = pattern,
                PolicyType = policyType,
                MaxSeats = maxSeats,
                RiskLevel = riskLevel,
                Remark = remark
            };

            bool success = await _softwareRepository.SaveSoftwarePolicyAsync(policy);
            if (success)
            {
                MessageBox.Show(_editingPolicyId > 0 ? "策略更新成功！" : "策略新增成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                ClearPolicyForm();
                await LoadPoliciesAsync();
                await LoadLicenseComplianceAsync();
                await LoadRiskAuditAsync();
            }
            else
            {
                MessageBox.Show("保存策略失败，请检查数据库连接！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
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
            cmbPolicyType.SelectedIndex = 0;
            txtPolicySeats.Text = "0";
            cmbPolicyRisk.SelectedIndex = 0;
            txtPolicyRemark.Text = string.Empty;
            btnSavePolicy.Content = "保存策略";
        }

        private void BtnEditPolicyRow_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is SoftwarePolicy policy)
            {
                _editingPolicyId = policy.PolicyId;
                txtPolicyPattern.Text = policy.SoftwarePattern;

                foreach (ComboBoxItem item in cmbPolicyType.Items)
                {
                    if (item.Tag?.ToString() == policy.PolicyType)
                    {
                        cmbPolicyType.SelectedItem = item;
                        break;
                    }
                }

                txtPolicySeats.Text = policy.MaxSeats.ToString();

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
            if (sender is FrameworkElement fe && fe.DataContext is SoftwarePolicy policy)
            {
                var result = MessageBox.Show($"确定删除策略【{policy.SoftwarePattern}】吗？", "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (result == MessageBoxResult.Yes)
                {
                    await _softwareRepository.DeleteSoftwarePolicyAsync(policy.PolicyId);
                    if (_editingPolicyId == policy.PolicyId) ClearPolicyForm();
                    await LoadPoliciesAsync();
                    await LoadLicenseComplianceAsync();
                    await LoadRiskAuditAsync();
                }
            }
        }

        private async void BtnResetPolicies_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "确定重置所有策略规则为系统出厂默认库吗？\n此操作将重新写入内置违规黑名单（向日葵/ToDesk/TeamViewer/迅雷/KMS等）与商业授权种子。",
                "确认恢复默认",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                await _softwareRepository.ResetDefaultPoliciesAsync();
                ClearPolicyForm();
                await LoadPoliciesAsync();
                await LoadLicenseComplianceAsync();
                await LoadRiskAuditAsync();
                MessageBox.Show("已成功恢复默认策略规则库！", "恢复成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        #endregion

        #region 全局导出与刷新

        private void MainTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lblStatus == null || mainTabControl == null) return;
            // 切换 Tab 时自动更新状态栏提示
            if (e.Source is TabControl)
            {
                switch (mainTabControl.SelectedIndex)
                {
                    case 0:
                        lblStatus.Text = $"全网软件分布台账 · 共 {_allSummaries.Count} 款软件";
                        break;
                    case 1:
                        lblStatus.Text = $"正版商用授权席位合规 · 监控 {_licenseComplianceList.Count} 项商业软件";
                        break;
                    case 2:
                        lblStatus.Text = $"高危违规软件安全审计 · 命中 {_riskAssetsList.Count} 台终端设备";
                        break;
                    case 3:
                        lblStatus.Text = $"策略规则设置 · 共定义 {_policiesList.Count} 条管控规则";
                        break;
                }
            }
        }

        private void BtnExportCurrentTab_Click(object sender, RoutedEventArgs e)
        {
            int tabIndex = mainTabControl.SelectedIndex;
            switch (tabIndex)
            {
                case 0:
                    ExportTab1();
                    break;
                case 1:
                    ExportTab2();
                    break;
                case 2:
                    ExportTab3();
                    break;
                case 3:
                    ExportTab1();
                    break;
            }
        }

        private void ExportTab1()
        {
            if (_allSummaries.Count == 0)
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

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    var data = dgvSummary.ItemsSource as List<GlobalSoftwareSummary> ?? _allSummaries;
                    SoftwareExcelExporter.ExportSummary(data, dialog.FileName);
                    MessageBox.Show($"成功导出 {data.Count} 款全网软件汇总数据至 Excel！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void ExportTab2()
        {
            if (_licenseComplianceList.Count == 0)
            {
                MessageBox.Show("暂无授权合规数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "导出商用正版授权合规报告 (Excel)",
                FileName = $"商业软件授权席位合规报告_{DateTime.Now:yyyyMMddHHmmss}.xlsx",
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    var data = dgvLicenseCompliance.ItemsSource as List<LicenseComplianceItem> ?? _licenseComplianceList;
                    SoftwareExcelExporter.ExportCompliance(data, dialog.FileName);
                    MessageBox.Show($"成功导出 {data.Count} 项商业软件合规报告至 Excel！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void ExportTab3()
        {
            if (_riskAssetsList.Count == 0)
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

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    var data = dgvRiskAssets.ItemsSource as List<RiskSoftwareAssetItem> ?? _riskAssetsList;
                    SoftwareExcelExporter.ExportRiskAudit(data, dialog.FileName);
                    MessageBox.Show($"成功导出 {data.Count} 条违规安全审计记录至 Excel！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadAllDataAsync();
        }

        #endregion
    }
}
