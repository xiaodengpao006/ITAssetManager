using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ITAssetManager;
using ITAssetManager.Wpf.Services;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// IT 资产盘点管理工作台 — 旗舰重构版
    /// 支持 SPA 生命周期、原子事务扫码、多厂区隔离、部门筛选、多表 Excel 报告与离线同步闭环。
    /// </summary>
    public partial class InventoryWindow : Window, IWorkbenchLifecycle
    {
        private readonly InventoryRepository _inventoryRepository = new();
        private readonly SemaphoreSlim _scanLock = new(1, 1);
        private readonly DispatcherTimer _searchDebounceTimer;

        private CancellationTokenSource? _loadCts;
        private int _loadGeneration;
        private int _currentTaskId;
        private string _currentTaskName = string.Empty;
        private string _currentTaskSite = "全部";
        private bool _isCurrentTaskFinished;
        private bool _isLoadedOnce;
        private bool _isUpdatingTaskCombo;
        private DateTime _lastActivatedRefreshUtc = DateTime.MinValue;

        /// <summary>当前任务全部明细缓存</summary>
        private List<InventoryDetailItem> _fullList = new();

        /// <summary>当前筛选后的明细缓存</summary>
        private List<InventoryDetailItem> _filteredList = new();

        /// <summary>当前选中的状态过滤器（全部 / 待盘点 / 已盘点 / 疑丢失 / 盘盈）</summary>
        private string _selectedFilter = "全部";

        /// <summary>当前选中的部门过滤器</summary>
        private string _selectedDept = "全部部门";

        public InventoryWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);

            _searchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            _searchDebounceTimer.Tick += (_, _) =>
            {
                _searchDebounceTimer.Stop();
                ApplyFilterAndSearch();
            };

            ApplyRbacVisibility();
        }

        private void ApplyRbacVisibility()
        {
            bool canEdit = CurrentUser.CanEditAssets;
            bool canDelete = CurrentUser.CanDeleteAssets;

            btnCreateTask.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            miTopFinishTask.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            miTopOfflineSync.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            miTopDeleteTask.Visibility = canDelete ? Visibility.Visible : Visibility.Collapsed;

            txtScanInput.IsEnabled = canEdit && !_isCurrentTaskFinished;

            miMarkInventoried.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            miResetPending.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            miMarkMissing.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            miEditRemark.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            miCreateTicket.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            miQuickRegister.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            miCorrectOwner.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            miRemove.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;

            btnBatchMarkDone.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            btnBatchMarkMissing.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            btnBatchReset.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                _isLoadedOnce = true;
                await LoadTasksComboAsync(preserveSelectedTask: false);
                await RefreshPendingSyncBadgeAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.Window_Loaded", ex);
                MessageBox.Show("加载盘点工作台失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==================== SPA IWorkbenchLifecycle ====================

        public void OnActivated()
        {
            ApplyRbacVisibility();
            if (!_isLoadedOnce) return;
            if ((DateTime.UtcNow - _lastActivatedRefreshUtc).TotalSeconds < 2.0) return;
            _lastActivatedRefreshUtc = DateTime.UtcNow;

            _ = SafeRefreshOnActivatedAsync();
        }

        private async Task SafeRefreshOnActivatedAsync()
        {
            try
            {
                await LoadTasksComboAsync(preserveSelectedTask: true);
                await RefreshPendingSyncBadgeAsync();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.OnActivated", ex);
            }
        }

        public void OnDeactivated()
        {
            _searchDebounceTimer.Stop();
            CancelPendingLoad();
        }

        public void DisposeWorkbench()
        {
            _searchDebounceTimer.Stop();
            CancelPendingLoad();
            _scanLock.Dispose();
        }

        private void CancelPendingLoad()
        {
            var cts = Interlocked.Exchange(ref _loadCts, null);
            if (cts != null)
            {
                try { cts.Cancel(); } catch { }
                try { cts.Dispose(); } catch { }
            }
        }

        // ==================== 任务选择与加载 ====================

        private async Task LoadTasksComboAsync(bool preserveSelectedTask)
        {
            int previousTaskId = preserveSelectedTask ? _currentTaskId : 0;
            DataTable dt = await _inventoryRepository.GetTasksAsync();

            _isUpdatingTaskCombo = true;
            try
            {
                cmbTasks.Items.Clear();

                if (dt != null && dt.Rows.Count > 0)
                {
                    int selectIdx = 0;
                    int idx = 0;
                    foreach (DataRow row in dt.Rows)
                    {
                        int id = Convert.ToInt32(row["Task_ID"]);
                        string name = row["Task_Name"]?.ToString() ?? "";
                        string status = row["STATUS"]?.ToString() ?? "进行中";
                        string site = dt.Columns.Contains("Site") ? (row["Site"]?.ToString() ?? "全部") : "全部";
                        int total = dt.Columns.Contains("Total_Assets") && row["Total_Assets"] != DBNull.Value ? Convert.ToInt32(row["Total_Assets"]) : 0;
                        int checkedCnt = dt.Columns.Contains("Checked_Assets") && row["Checked_Assets"] != DBNull.Value ? Convert.ToInt32(row["Checked_Assets"]) : 0;

                        var meta = new InventoryTaskMeta(id, name, status, site, total, checkedCnt);
                        cmbTasks.Items.Add(new ComboBoxItem
                        {
                            Content = $"{name} (#{id})",
                            Tag = meta
                        });

                        if (previousTaskId > 0 && id == previousTaskId)
                            selectIdx = idx;
                        idx++;
                    }

                    cmbTasks.SelectedIndex = selectIdx;
                }
                else
                {
                    _currentTaskId = 0;
                    _currentTaskName = string.Empty;
                    _currentTaskSite = "全部";
                    _isCurrentTaskFinished = true;
                    _fullList = new List<InventoryDetailItem>();
                    _filteredList = new List<InventoryDetailItem>();
                    dgvInventory.ItemsSource = null;

                    lblTaskTotal.Text = "-";
                    lblInventoried.Text = "-";
                    lblPending.Text = "-";
                    lblMissing.Text = "-";
                    lblSurplus.Text = "-";
                    lblProgressBadge.Text = "0%";
                    lblProgress.Text = "计划完成率 0%";
                    pbProgress.Value = 0;
                    SetTaskStatusBadge("无任务", isArchived: true);
                    txtTaskSiteBadge.Text = CurrentUser.ScopedSite ?? "全厂区";
                    txtEmptyTitle.Text = "暂无盘点任务";
                    txtEmptyHint.Text = "请点击右上角「发起盘点」创建首个盘点批次";
                    lblBottomSummary.Text = "暂无盘点任务，请点击右上角「发起盘点」";
                    txtScanInput.IsEnabled = false;
                    miTopFinishTask.IsEnabled = false;
                    miTopDeleteTask.IsEnabled = false;
                    return;
                }
            }
            finally
            {
                _isUpdatingTaskCombo = false;
            }

            if (cmbTasks.SelectedItem is ComboBoxItem selectedItem && selectedItem.Tag is InventoryTaskMeta selectedMeta)
            {
                await ActivateTaskAsync(selectedMeta);
            }
        }

        private async void CmbTasks_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingTaskCombo) return;
            if (cmbTasks.SelectedItem is not ComboBoxItem item || item.Tag is not InventoryTaskMeta meta) return;

            try
            {
                await ActivateTaskAsync(meta);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.CmbTasks_SelectionChanged", ex);
                MessageBox.Show("切换盘点任务失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task ActivateTaskAsync(InventoryTaskMeta meta)
        {
            _currentTaskId = meta.TaskId;
            _currentTaskName = meta.TaskName;
            _currentTaskSite = string.IsNullOrWhiteSpace(meta.Site) ? "全部" : meta.Site;
            _isCurrentTaskFinished = meta.Status == "已完成";

            SetTaskStatusBadge(_isCurrentTaskFinished ? "已归档" : "进行中", _isCurrentTaskFinished);
            txtTaskSiteBadge.Text = _currentTaskSite == "全部" ? "全厂区" : _currentTaskSite;

            bool canEdit = CurrentUser.CanEditAssets;
            miTopFinishTask.IsEnabled = canEdit && !_isCurrentTaskFinished;
            miTopDeleteTask.IsEnabled = CurrentUser.CanDeleteAssets && _currentTaskId > 0;
            txtScanInput.IsEnabled = canEdit && !_isCurrentTaskFinished;
            txtScanInput.Text = string.Empty;
            bdScanFeedback.Visibility = Visibility.Collapsed;

            await LoadInventoryDataAsync();

            if (canEdit && !_isCurrentTaskFinished && !App.IsTestMode)
            {
                txtScanInput.Focus();
            }
        }

        /// <summary>使用 SetResourceReference 绑定主题资源，确保浅色/深色热切换零残留</summary>
        private void SetTaskStatusBadge(string text, bool isArchived)
        {
            txtTaskStatusBadge.Text = text;
            txtTaskStatusBadge.SetResourceReference(TextBlock.ForegroundProperty, isArchived ? "MutedTextBrush" : "BrushPrimary");
            bdTaskStatus.SetResourceReference(Border.BackgroundProperty, isArchived ? "BrushSurfaceHover" : "BrushPrimaryDim");
        }

        private void ShowScanFeedback(string message, string bgResourceKey, string fgResourceKey)
        {
            txtScanFeedback.Text = message;
            bdScanFeedback.SetResourceReference(Border.BackgroundProperty, bgResourceKey);
            txtScanFeedback.SetResourceReference(TextBlock.ForegroundProperty, fgResourceKey);
            bdScanFeedback.Visibility = Visibility.Visible;
        }

        /// <summary>加载盘点明细 + 刷新 5 维 KPI 看板 + 部门下拉与进度条（并发版本守卫防乱序）</summary>
        private async Task LoadInventoryDataAsync()
        {
            if (_currentTaskId <= 0) return;

            CancelPendingLoad();
            var cts = new CancellationTokenSource();
            _loadCts = cts;
            int generation = Interlocked.Increment(ref _loadGeneration);
            int targetTaskId = _currentTaskId;

            DataTable dt = await _inventoryRepository.GetInventoryDetailsAsync(targetTaskId);
            if (cts.IsCancellationRequested || generation != _loadGeneration || targetTaskId != _currentTaskId)
                return;

            var list = new List<InventoryDetailItem>(dt?.Rows.Count ?? 0);
            if (dt != null)
            {
                bool hasSn = dt.Columns.Contains("序列号");
                bool hasSite = dt.Columns.Contains("厂区");
                bool hasBrand = dt.Columns.Contains("品牌");
                bool hasLoc = dt.Columns.Contains("位置");
                bool hasRemark = dt.Columns.Contains("差异备注");
                bool hasInLedger = dt.Columns.Contains("在账标记");

                foreach (DataRow row in dt.Rows)
                {
                    string scanTimeStr = string.Empty;
                    object rawTime = row["盘点时间"];
                    if (rawTime != null && rawTime != DBNull.Value)
                    {
                        scanTimeStr = rawTime is DateTime dtv
                            ? dtv.ToString("yyyy-MM-dd HH:mm")
                            : rawTime.ToString() ?? string.Empty;
                    }

                    list.Add(new InventoryDetailItem
                    {
                        SwNo = row["资产编号"]?.ToString() ?? string.Empty,
                        OwnerName = row["姓名"]?.ToString() ?? string.Empty,
                        Department = row["使用部门"]?.ToString() ?? string.Empty,
                        DeviceType = row["设备类型"]?.ToString() ?? string.Empty,
                        Model = row["型号"]?.ToString() ?? string.Empty,
                        HostSn = hasSn ? (row["序列号"]?.ToString() ?? string.Empty) : string.Empty,
                        Site = hasSite ? (row["厂区"]?.ToString() ?? string.Empty) : string.Empty,
                        Brand = hasBrand ? (row["品牌"]?.ToString() ?? string.Empty) : string.Empty,
                        Location = hasLoc ? (row["位置"]?.ToString() ?? string.Empty) : string.Empty,
                        ScanStatus = InventoryScanParser.NormalizeScanStatus(row["盘点状态"]?.ToString()),
                        ScanTime = scanTimeStr,
                        Operator = row["盘点人"]?.ToString() ?? string.Empty,
                        DiffRemark = hasRemark ? (row["差异备注"]?.ToString() ?? string.Empty) : string.Empty,
                        IsInLedger = !hasInLedger || (row["在账标记"] != DBNull.Value && Convert.ToInt32(row["在账标记"]) == 1)
                    });
                }
            }

            _fullList = list;
            RebuildDepartmentFilter();
            RefreshKpiDisplay();
            ApplyFilterAndSearch();
        }

        private void RebuildDepartmentFilter()
        {
            if (cmbDeptFilter == null) return;
            string prev = _selectedDept;

            var depts = _fullList
                .Select(x => string.IsNullOrWhiteSpace(x.Department) ? "未知部门" : x.Department.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var options = new List<string> { "全部部门" };
            options.AddRange(depts);

            cmbDeptFilter.ItemsSource = options;
            if (options.Contains(prev))
                cmbDeptFilter.SelectedItem = prev;
            else
            {
                _selectedDept = "全部部门";
                cmbDeptFilter.SelectedIndex = 0;
            }
        }

        private void RefreshKpiDisplay()
        {
            var kpi = InventoryScanParser.ComputeKpi(_fullList.Select(x => x.ScanStatus));

            lblTaskTotal.Text = kpi.PlannedTotal.ToString();
            lblInventoried.Text = kpi.Inventoried.ToString();
            lblPending.Text = kpi.Pending.ToString();
            lblMissing.Text = kpi.Missing.ToString();
            lblSurplus.Text = kpi.Surplus.ToString();

            pbProgress.Value = kpi.CompletionRate;
            lblProgressBadge.Text = $"{kpi.CompletionPercent}%";
            lblProgress.Text = $"计划已完成 {kpi.Inventoried} / {kpi.PlannedTotal} 台 · {kpi.CompletionPercent}%"
                + (kpi.Surplus > 0 ? $" · 另盘盈 {kpi.Surplus} 台" : string.Empty);

            UpdateActiveKpiBorder();
        }

        private void UpdateActiveKpiBorder()
        {
            SetKpiActive(btnKpiTotal, _selectedFilter == "全部");
            SetKpiActive(btnKpiInventoried, _selectedFilter == "已盘点");
            SetKpiActive(btnKpiPending, _selectedFilter == "待盘点");
            SetKpiActive(btnKpiMissing, _selectedFilter == "疑丢失");
            SetKpiActive(btnKpiSurplus, _selectedFilter == "盘盈");
        }

        private static void SetKpiActive(Button? btn, bool active)
        {
            if (btn == null) return;
            btn.SetResourceReference(Button.BorderBrushProperty, active ? "BrushPrimary" : "BorderBrush");
            btn.BorderThickness = active ? new Thickness(1.5) : new Thickness(1);
        }

        private void ApplyFilterAndSearch()
        {
            if (dgvInventory == null) return;
            string keyword = txtSearchTable?.Text?.Trim() ?? string.Empty;

            IEnumerable<InventoryDetailItem> filtered = _fullList;

            // 状态过滤（与 KPI 口径 100% 严格一致）
            if (_selectedFilter == "待盘点")
                filtered = filtered.Where(x => InventoryScanParser.IsPendingStatus(x.ScanStatus));
            else if (_selectedFilter == "已盘点")
                filtered = filtered.Where(x => x.ScanStatus == "已盘点");
            else if (_selectedFilter == "疑丢失")
                filtered = filtered.Where(x => InventoryScanParser.IsMissingStatus(x.ScanStatus));
            else if (_selectedFilter == "盘盈")
                filtered = filtered.Where(x => x.ScanStatus == "盘盈");

            // 部门过滤
            if (!string.IsNullOrEmpty(_selectedDept) && _selectedDept != "全部部门")
            {
                filtered = filtered.Where(x =>
                    string.Equals(string.IsNullOrWhiteSpace(x.Department) ? "未知部门" : x.Department.Trim(),
                        _selectedDept, StringComparison.OrdinalIgnoreCase));
            }

            // 关键字即时搜索（覆盖编号 / 责任人 / 部门 / 厂区 / 类型 / 型号 / 序列号 / 备注）
            if (!string.IsNullOrEmpty(keyword))
            {
                filtered = filtered.Where(x =>
                    x.SwNo.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    x.OwnerName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    x.Department.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    x.Site.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    x.DeviceType.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    x.Model.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    x.HostSn.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    x.DiffRemark.Contains(keyword, StringComparison.OrdinalIgnoreCase));
            }

            _filteredList = filtered.ToList();
            dgvInventory.ItemsSource = _filteredList;

            txtEmptyTitle.Text = _fullList.Count == 0 ? "当前批次暂无盘点明细" : "暂无符合当前筛选条件的资产";
            txtEmptyHint.Text = _fullList.Count == 0
                ? "请扫描或发起新的盘点任务"
                : "可切换上方状态标签或清空搜索关键字查看全部记录";

            if (lblBottomSummary != null)
            {
                var kpi = InventoryScanParser.ComputeKpi(_fullList.Select(x => x.ScanStatus));
                lblBottomSummary.Text =
                    $"当前批次共 {_fullList.Count} 条明细 · 筛选显示 {_filteredList.Count} 条 · 已盘 {kpi.Inventoried}/{kpi.PlannedTotal} ({kpi.CompletionPercent}%)"
                    + (kpi.Surplus > 0 ? $" · 盘盈 {kpi.Surplus}" : string.Empty);
            }

            UpdateSelectionBar();
        }

        private void KpiCard_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string tag) return;
            _selectedFilter = tag;

            rbFilterAll.IsChecked = tag == "全部";
            rbFilterPending.IsChecked = tag == "待盘点";
            rbFilterDone.IsChecked = tag == "已盘点";
            rbFilterMissing.IsChecked = tag == "疑丢失";
            rbFilterSurplus.IsChecked = tag == "盘盈";

            UpdateActiveKpiBorder();
            ApplyFilterAndSearch();
        }

        private void FilterTab_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag)
            {
                _selectedFilter = tag;
                UpdateActiveKpiBorder();
                ApplyFilterAndSearch();
            }
        }

        private void CmbDeptFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbDeptFilter?.SelectedItem is string dept)
            {
                _selectedDept = dept;
                ApplyFilterAndSearch();
            }
        }

        private void TxtSearchTable_TextChanged(object sender, TextChangedEventArgs e)
        {
            _searchDebounceTimer.Stop();
            _searchDebounceTimer.Start();
        }

        private void TxtScanInput_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (txtScanWatermark != null)
            {
                txtScanWatermark.Visibility = string.IsNullOrEmpty(txtScanInput.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        private void DgvInventory_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateSelectionBar();
        }

        private void UpdateSelectionBar()
        {
            if (bdSelectionBar == null || dgvInventory == null) return;
            int count = dgvInventory.SelectedItems.Count;
            if (count > 0)
            {
                txtSelectionCount.Text = $"已选中 {count} 台资产";
                bool canMutate = CurrentUser.CanEditAssets && !_isCurrentTaskFinished;
                btnBatchMarkDone.IsEnabled = canMutate;
                btnBatchMarkMissing.IsEnabled = canMutate;
                btnBatchReset.IsEnabled = canMutate;
                bdSelectionBar.Visibility = Visibility.Visible;
            }
            else
            {
                bdSelectionBar.Visibility = Visibility.Collapsed;
            }
        }

        // ==================== 顶栏操作：刷新 / 发起 / 更多 / 归档 / 删除 / 离线同步 ====================

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            btnRefresh.IsEnabled = false;
            try
            {
                await LoadTasksComboAsync(preserveSelectedTask: true);
                await RefreshPendingSyncBadgeAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.BtnRefresh_Click", ex);
                MessageBox.Show("刷新盘点数据失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnRefresh.IsEnabled = true;
            }
        }

        private void BtnMoreActions_Click(object sender, RoutedEventArgs e)
        {
            if (btnMoreActions.ContextMenu == null) return;
            miTopFinishTask.IsEnabled = CurrentUser.CanEditAssets && _currentTaskId > 0 && !_isCurrentTaskFinished;
            miTopDeleteTask.IsEnabled = CurrentUser.CanDeleteAssets && _currentTaskId > 0;
            btnMoreActions.ContextMenu.PlacementTarget = btnMoreActions;
            btnMoreActions.ContextMenu.IsOpen = true;
        }

        private async void BtnCreateTask_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前账号为只读权限，无法发起盘点任务。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string defaultScope = string.IsNullOrEmpty(CurrentUser.ScopedSite) ? "" : $" [{CurrentUser.ScopedSite}]";
            string? taskName = InputDialog.Show(this, "请输入新的盘点任务名称：",
                $"{DateTime.Now:yyyy年MM月} IT资产盘点{defaultScope}");
            if (string.IsNullOrWhiteSpace(taskName)) return;

            btnCreateTask.IsEnabled = false;
            try
            {
                int newTaskId = await _inventoryRepository.CreateTaskAsync(
                    taskName.Trim(),
                    CurrentUser.RealName ?? "IT管理员",
                    CurrentUser.ScopedSite);
                if (newTaskId > 0)
                {
                    MessageBox.Show($"盘点任务【{taskName.Trim()}】发起成功，已按在账快照生成待盘清单。", "发起成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadTasksComboAsync(preserveSelectedTask: false);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.BtnCreateTask_Click", ex);
                MessageBox.Show("发起新盘点失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnCreateTask.IsEnabled = true;
            }
        }

        private async void BtnFinishTask_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTaskId <= 0 || _isCurrentTaskFinished || !CurrentUser.CanEditAssets) return;

            var kpi = InventoryScanParser.ComputeKpi(_fullList.Select(x => x.ScanStatus));
            string pendingWarning = kpi.Pending > 0
                ? $"\n\n注意：当前仍有 {kpi.Pending} 台资产处于【待盘点】状态、{kpi.Missing} 台处于【盘亏异常】状态。"
                : string.Empty;

            MessageBoxResult result = MessageBox.Show(
                $"确定要归档锁定盘点任务【{_currentTaskName}】(#{_currentTaskId}) 吗？\n归档后将永久冻结快照，禁止继续扫码或修改明细。{pendingWarning}",
                "归档任务确认", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;

            try
            {
                bool success = await _inventoryRepository.FinishTaskAsync(_currentTaskId, CurrentUser.RealName);
                if (success)
                {
                    MessageBox.Show("盘点任务已归档锁定，历史快照已冻结。", "归档成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadTasksComboAsync(preserveSelectedTask: true);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.BtnFinishTask_Click", ex);
                MessageBox.Show("归档盘点任务失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnDeleteTask_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTaskId <= 0 || !CurrentUser.CanDeleteAssets) return;

            var (confirmed, _) = DestructiveActionSafetyDialog.ShowGate(
                this,
                $"彻底删除盘点批次【{_currentTaskName}】(#{_currentTaskId})",
                Math.Max(1, _fullList.Count),
                $"TASK-{_currentTaskId}");
            if (!confirmed) return;

            try
            {
                bool success = await _inventoryRepository.DeleteTaskBatchAsync(_currentTaskId);
                if (success)
                {
                    MessageBox.Show("该盘点任务及其全部明细已彻底删除。", "删除成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadTasksComboAsync(preserveSelectedTask: false);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.BtnDeleteTask_Click", ex);
                MessageBox.Show("删除盘点批次失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnOfflineSync_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets) return;

            try
            {
                int pending = await OfflineWorkingSetService.GetPendingSyncCountAsync();
                if (pending == 0)
                {
                    MessageBox.Show("当前本地沙箱暂无待回写的离线盘点记录。", "离线同步", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (MessageBox.Show($"检测到本地有 {pending} 条离线核验记录等待回写数据库，是否立即同步？",
                        "离线同步确认", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    return;

                var (ok, synced, msg) = await OfflineWorkingSetService.SyncPendingRecordsToDatabaseAsync();
                MessageBox.Show(msg, ok ? "同步完成" : "部分记录需重试",
                    MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);

                await RefreshPendingSyncBadgeAsync();
                await LoadInventoryDataAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.BtnOfflineSync_Click", ex);
                MessageBox.Show("离线同步失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task RefreshPendingSyncBadgeAsync()
        {
            try
            {
                int pending = await OfflineWorkingSetService.GetPendingSyncCountAsync();
                if (pending > 0)
                {
                    lblPendingSyncHint.Text = $"离线待同步 {pending} 条（更多操作 → 离线同步）";
                    lblPendingSyncHint.Visibility = Visibility.Visible;
                    miTopOfflineSync.Header = $"离线同步 ({pending})";
                }
                else
                {
                    lblPendingSyncHint.Visibility = Visibility.Collapsed;
                    miTopOfflineSync.Header = "离线同步";
                }
            }
            catch { }
        }

        // ==================== 扫码/回车录入（串行锁 + 原地更新 + 重复扫码识别） ====================

        private async void TxtScanInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter && e.Key != Key.Tab) return;
            e.Handled = true;

            if (!CurrentUser.CanEditAssets)
            {
                System.Media.SystemSounds.Hand.Play();
                ShowScanFeedback("只读权限不可扫码核验", "BrushSemanticDangerDim", "BrushSemanticDanger");
                txtScanInput.Clear();
                return;
            }

            if (_isCurrentTaskFinished)
            {
                System.Media.SystemSounds.Hand.Play();
                ShowScanFeedback("批次已归档锁定，禁止继续扫码", "BrushSemanticDangerDim", "BrushSemanticDanger");
                txtScanInput.Clear();
                return;
            }

            string rawInput = txtScanInput.Text.Trim();
            txtScanInput.Clear();

            if (string.IsNullOrEmpty(rawInput) || _currentTaskId <= 0) return;

            await _scanLock.WaitAsync();
            try
            {
                var candidates = _fullList.Select(x => new InventoryLookupCandidate(x.SwNo, x.HostSn));
                string swNo = InventoryScanParser.ResolveSwNo(rawInput, candidates);
                if (string.IsNullOrWhiteSpace(swNo)) return;

                // 若清单中未直接命中，尝试向数据库按原厂序列号反查资产编号
                if (!_fullList.Any(x => string.Equals(x.SwNo, swNo, StringComparison.OrdinalIgnoreCase)))
                {
                    string? resolved = await _inventoryRepository.ResolveSwNoBySerialAsync(swNo);
                    if (!string.IsNullOrEmpty(resolved)) swNo = resolved;
                }

                string op = CurrentUser.RealName ?? "IT运维";
                var scanRes = await _inventoryRepository.ScanAssetAsync(_currentTaskId, swNo, op, allowAutoProfit: false, forceOverwrite: false);

                switch (scanRes.Outcome)
                {
                    case InventoryScanOutcome.Marked:
                    {
                        System.Media.SystemSounds.Asterisk.Play();
                        var item = _fullList.FirstOrDefault(x => string.Equals(x.SwNo, swNo, StringComparison.OrdinalIgnoreCase));
                        if (item != null)
                        {
                            item.ScanStatus = "已盘点";
                            item.ScanTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                            item.Operator = op;
                            RefreshKpiDisplay();
                            if (_selectedFilter != "全部") ApplyFilterAndSearch();
                            else UpdateBottomSummaryOnly();
                            dgvInventory.SelectedItem = item;
                            dgvInventory.ScrollIntoView(item);
                            ShowScanFeedback($"已核验 · {item.SwNo} ({item.OwnerName})", "BrushSemanticSuccessDim", "BrushSemanticSuccess");
                        }
                        else
                        {
                            ShowScanFeedback($"已核验 · {swNo}", "BrushSemanticSuccessDim", "BrushSemanticSuccess");
                            await LoadInventoryDataAsync();
                        }
                        break;
                    }
                    case InventoryScanOutcome.AlreadyInventoried:
                    {
                        System.Media.SystemSounds.Beep.Play();
                        string tStr = scanRes.PreviousScanTime?.ToString("HH:mm") ?? "先前";
                        ShowScanFeedback($"重复扫码 · {swNo} 已于 {tStr} 核验", "BrushSemanticWarningDim", "BrushSemanticWarning");
                        var existing = _fullList.FirstOrDefault(x => string.Equals(x.SwNo, swNo, StringComparison.OrdinalIgnoreCase));
                        if (existing != null)
                        {
                            dgvInventory.SelectedItem = existing;
                            dgvInventory.ScrollIntoView(existing);
                        }
                        break;
                    }
                    case InventoryScanOutcome.NotInTask:
                    {
                        System.Media.SystemSounds.Exclamation.Play();
                        MessageBoxResult ask = MessageBox.Show(
                            $"资产【{swNo}】不在本次预设盘点清单中。\n\n是否作为【盘盈资产】补录至当前批次？",
                            "发现盘盈资产", MessageBoxButton.YesNo, MessageBoxImage.Question);
                        if (ask == MessageBoxResult.Yes)
                        {
                            bool added = await _inventoryRepository.AddProfitAssetAsync(_currentTaskId, swNo, op);
                            if (added)
                            {
                                ShowScanFeedback($"盘盈已登记 · {swNo}", "BrushPrimaryDim", "BrushPrimary");
                                await LoadInventoryDataAsync();
                            }
                        }
                        break;
                    }
                    case InventoryScanOutcome.TaskArchived:
                        System.Media.SystemSounds.Hand.Play();
                        _isCurrentTaskFinished = true;
                        SetTaskStatusBadge("已归档", true);
                        txtScanInput.IsEnabled = false;
                        ShowScanFeedback("当前批次已被归档锁定", "BrushSemanticDangerDim", "BrushSemanticDanger");
                        break;
                    default:
                        System.Media.SystemSounds.Hand.Play();
                        ShowScanFeedback(scanRes.Message ?? "扫码处理失败", "BrushSemanticDangerDim", "BrushSemanticDanger");
                        break;
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.TxtScanInput_KeyDown", ex);
                ShowScanFeedback("扫码异常：" + ex.Message, "BrushSemanticDangerDim", "BrushSemanticDanger");
            }
            finally
            {
                _scanLock.Release();
                if (txtScanInput.IsEnabled && !App.IsTestMode)
                    txtScanInput.Focus();
            }
        }

        private void UpdateBottomSummaryOnly()
        {
            if (lblBottomSummary == null) return;
            var kpi = InventoryScanParser.ComputeKpi(_fullList.Select(x => x.ScanStatus));
            lblBottomSummary.Text =
                $"当前批次共 {_fullList.Count} 条明细 · 筛选显示 {_filteredList.Count} 条 · 已盘 {kpi.Inventoried}/{kpi.PlannedTotal} ({kpi.CompletionPercent}%)"
                + (kpi.Surplus > 0 ? $" · 盘盈 {kpi.Surplus}" : string.Empty);
        }

        // ==================== 右键菜单与批量操作 ====================

        private List<InventoryDetailItem> GetSelectedRows()
        {
            return dgvInventory.SelectedItems.OfType<InventoryDetailItem>().ToList();
        }

        private void DgvInventory_ContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            var rows = GetSelectedRows();
            bool hasSelection = rows.Count > 0;
            bool canMutate = hasSelection && CurrentUser.CanEditAssets && !_isCurrentTaskFinished;

            miMarkInventoried.IsEnabled = canMutate;
            miResetPending.IsEnabled = canMutate;
            miMarkMissing.IsEnabled = canMutate;
            miEditRemark.IsEnabled = canMutate && rows.Count == 1;
            miCorrectOwner.IsEnabled = canMutate && rows.Count == 1 && rows[0].IsInLedger;
            miRemove.IsEnabled = canMutate;

            bool hasDiscrepancy = rows.Any(r => InventoryScanParser.IsMissingStatus(r.ScanStatus) || InventoryScanParser.IsPendingStatus(r.ScanStatus));
            miCreateTicket.IsEnabled = hasSelection && CurrentUser.CanEditAssets && hasDiscrepancy;
            miQuickRegister.IsEnabled = hasSelection && CurrentUser.CanEditAssets && !rows[0].IsInLedger;
            miLocateLedger.IsEnabled = hasSelection && rows[0].IsInLedger;
            miPrintSelected.IsEnabled = hasSelection;
        }

        private async void DgvInventory_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            InventoryDetailItem? target = null;
            UiHelper.HandleDataGridDoubleClick<InventoryDetailItem>(dgvInventory, e, row => target = row);
            if (target == null || string.IsNullOrWhiteSpace(target.SwNo)) return;

            if (!CurrentUser.CanEditAssets)
            {
                AppNavigation.LocateAssetInLedger(target.SwNo);
                return;
            }

            try
            {
                bool forceCreate = !target.IsInLedger;
                bool? saved = new AssetEditWindow(target.SwNo, forceCreate).ShowDialogCentered(this);
                if (saved == true)
                {
                    await LoadInventoryDataAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.DgvInventory_MouseDoubleClick", ex);
                MessageBox.Show("打开资产卡片失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void MiMarkInventoried_Click(object sender, RoutedEventArgs e)
        {
            if (_isCurrentTaskFinished || !CurrentUser.CanEditAssets) return;
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;

            try
            {
                int affected = await _inventoryRepository.MarkInventoriedBatchAsync(
                    _currentTaskId, rows.Select(r => r.SwNo), CurrentUser.RealName ?? "IT运维");
                if (affected > 0)
                {
                    ShowScanFeedback($"已批量核验 {affected} 台资产", "BrushSemanticSuccessDim", "BrushSemanticSuccess");
                    await LoadInventoryDataAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.MiMarkInventoried_Click", ex);
                MessageBox.Show("批量标记已盘点失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void MiResetPending_Click(object sender, RoutedEventArgs e)
        {
            if (_isCurrentTaskFinished || !CurrentUser.CanEditAssets) return;
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;

            try
            {
                int affected = await _inventoryRepository.ResetToPendingBatchAsync(_currentTaskId, rows.Select(r => r.SwNo));
                if (affected > 0)
                {
                    ShowScanFeedback($"已重置 {affected} 台资产为待盘", "BrushSemanticWarningDim", "BrushSemanticWarning");
                    await LoadInventoryDataAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.MiResetPending_Click", ex);
                MessageBox.Show("批量重置待盘失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void MiRemove_Click(object sender, RoutedEventArgs e)
        {
            if (_isCurrentTaskFinished || !CurrentUser.CanEditAssets) return;
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;

            string confirmText = rows.Count == 1
                ? $"确定要将设备【{rows[0].SwNo}】从本次盘点清单中剔除吗？"
                : $"确定要将选中的 {rows.Count} 台设备从本次盘点清单中剔除吗？";

            if (MessageBox.Show(confirmText, "剔除明细确认", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            try
            {
                int removed = await _inventoryRepository.RemoveDetailBatchAsync(_currentTaskId, rows.Select(r => r.SwNo));
                if (removed > 0)
                {
                    ShowScanFeedback($"已剔除 {removed} 条盘点明细", "BrushSurfaceHover", "MutedTextBrush");
                    await LoadInventoryDataAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.MiRemove_Click", ex);
                MessageBox.Show("剔除盘点明细失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void MiMarkMissing_Click(object sender, RoutedEventArgs e)
        {
            if (_isCurrentTaskFinished || !CurrentUser.CanEditAssets) return;
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;

            string confirmText = rows.Count == 1
                ? $"确定要将设备【{rows[0].SwNo}】标记为【疑丢失】吗？"
                : $"确定要将选中的 {rows.Count} 台设备标记为【疑丢失】吗？";

            if (MessageBox.Show(confirmText, "标记盘亏确认", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            try
            {
                int affected = await _inventoryRepository.MarkMissingBatchAsync(
                    _currentTaskId, rows.Select(r => r.SwNo), CurrentUser.RealName ?? "IT运维");
                if (affected > 0)
                {
                    ShowScanFeedback($"已标记 {affected} 台资产为疑丢失", "BrushSemanticDangerDim", "BrushSemanticDanger");
                    await LoadInventoryDataAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.MiMarkMissing_Click", ex);
                MessageBox.Show("标记盘亏失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void MiEditRemark_Click(object sender, RoutedEventArgs e)
        {
            if (_isCurrentTaskFinished || !CurrentUser.CanEditAssets) return;
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;
            var row = rows[0];

            string? remark = InputDialog.Show(this, $"请输入设备【{row.SwNo}】的现场差异备注：", row.DiffRemark);
            if (remark == null) return;

            try
            {
                bool ok = await _inventoryRepository.UpdateDiffRemarkAsync(_currentTaskId, row.SwNo, remark);
                if (ok)
                {
                    row.DiffRemark = remark.Trim();
                    ShowScanFeedback($"已更新 {row.SwNo} 差异备注", "BrushPrimaryDim", "BrushPrimary");
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.MiEditRemark_Click", ex);
                MessageBox.Show("更新差异备注失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void MiCreateTicket_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets) return;
            var eligible = GetSelectedRows()
                .Where(r => InventoryScanParser.IsMissingStatus(r.ScanStatus) || InventoryScanParser.IsPendingStatus(r.ScanStatus))
                .ToList();
            if (eligible.Count == 0)
            {
                MessageBox.Show("仅支持为【待盘点】或【疑丢失/异常】状态的资产生成现场排查工单。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string confirmPrompt = eligible.Count == 1
                ? $"确定要为盘点差异设备【{eligible[0].SwNo}】生成现场排查工单吗？（不会将资产状态改为维修中）"
                : $"确定要为选中的 {eligible.Count} 台盘点差异设备批量生成现场排查工单吗？（不会将资产状态改为维修中）";

            if (MessageBox.Show(confirmPrompt, "生成排查工单", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            try
            {
                var woRepo = new WorkOrderRepository();
                int createdCount = 0;
                int skippedDup = 0;
                string op = CurrentUser.RealName ?? "IT运维";

                foreach (var r in eligible)
                {
                    if (await woRepo.HasOpenWorkOrderAsync(r.SwNo, "资产盘点差异"))
                    {
                        skippedDup++;
                        continue;
                    }

                    // autoSetInRepair: false 防止盘亏/待查资产被错误翻转为「维修中」
                    bool ok = await woRepo.AddWorkOrderAsync(
                        r.SwNo,
                        string.IsNullOrWhiteSpace(r.OwnerName) ? "现场盘点组" : r.OwnerName,
                        "资产盘点差异",
                        $"【实物盘点差异待查】：任务批次 #{_currentTaskId}（{_currentTaskName}）现场核验未找到该设备。登记部门:[{r.Department}]，登记责任人:[{r.OwnerName}]，厂区:[{r.Site}]。",
                        false,
                        "",
                        "盘点异常, 盘亏待查",
                        op,
                        autoSetInRepair: false);
                    if (ok) createdCount++;
                }

                string dupNote = skippedDup > 0 ? $"（跳过 {skippedDup} 台已有未结盘点差异工单的设备）" : string.Empty;
                MessageBox.Show($"已成功生成 {createdCount} 张现场排查工单并推送至工单模块。{dupNote}", "工单已建立",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.MiCreateTicket_Click", ex);
                MessageBox.Show("生成现场排查工单失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void MiQuickRegister_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets) return;
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;

            var row = rows[0];
            try
            {
                // 盘盈未建账设备使用 forceCreateMode: true，真正进入新增建卡流程
                bool? saved = new AssetEditWindow(row.SwNo, forceCreateMode: !row.IsInLedger).ShowDialogCentered(this);
                if (saved == true)
                {
                    await LoadInventoryDataAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.MiQuickRegister_Click", ex);
                MessageBox.Show("快速建卡失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void MiLocateLedger_Click(object sender, RoutedEventArgs e)
        {
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;
            AppNavigation.LocateAssetInLedger(rows[0].SwNo);
        }

        private async void MiCorrectOwner_Click(object sender, RoutedEventArgs e)
        {
            if (_isCurrentTaskFinished || !CurrentUser.CanEditAssets) return;
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;
            var row = rows[0];

            string? newOwner = InputDialog.Show(this, $"正在为设备【{row.SwNo}】修正责任人（不改请直接确定）：", row.OwnerName);
            if (newOwner == null) return;

            string defaultDept = string.IsNullOrWhiteSpace(row.Department) || row.Department == "未知部门" ? "" : row.Department;
            string? newDept = InputDialog.Show(this, $"请输入设备【{row.SwNo}】的最新使用部门（不改请直接确定）：", defaultDept);
            if (newDept == null) return;

            string trimmedOwner = newOwner.Trim();
            string trimmedDept = newDept.Trim();
            if (string.Equals(trimmedOwner, row.OwnerName, StringComparison.Ordinal) &&
                string.Equals(trimmedDept, row.Department, StringComparison.Ordinal))
            {
                return;
            }

            try
            {
                bool success = await _inventoryRepository.CorrectOwnerAndDeptAsync(
                    row.SwNo, trimmedOwner, trimmedDept, CurrentUser.RealName ?? "IT运维");
                if (success)
                {
                    ShowScanFeedback($"已修正 {row.SwNo} 归属信息", "BrushSemanticSuccessDim", "BrushSemanticSuccess");
                    await LoadInventoryDataAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.MiCorrectOwner_Click", ex);
                MessageBox.Show("修正资产归属失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==================== 导出多工作表 Excel / CSV 报告（后台线程非阻塞） ====================

        private async void BtnExportReport_Click(object sender, RoutedEventArgs e)
        {
            if (_fullList.Count == 0)
            {
                MessageBox.Show("当前盘点批次暂无数据可供导出。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            List<InventoryDetailItem> exportSource = _fullList;
            string scopeSuffix = "全量";
            if (_filteredList.Count != _fullList.Count)
            {
                var choice = MessageBox.Show(
                    $"当前已启用筛选条件（筛选结果 {_filteredList.Count} 条 / 批次全量 {_fullList.Count} 条）。\n\n" +
                    "选择「是」导出当前筛选结果；选择「否」导出该批次全部明细。",
                    "选择导出范围",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);
                if (choice == MessageBoxResult.Cancel) return;
                if (choice == MessageBoxResult.Yes)
                {
                    exportSource = _filteredList;
                    scopeSuffix = "筛选";
                }
            }

            string safeTaskName = InventoryScanParser.SanitizeFileSegment(_currentTaskName, $"Task{_currentTaskId}");
            var sfd = new SaveFileDialog
            {
                Filter = "Excel 盘点分析报告 (*.xlsx)|*.xlsx|CSV 明细文件 (*.csv)|*.csv",
                FileName = $"IT资产盘点报告_{safeTaskName}_{scopeSuffix}_{DateTime.Now:yyyyMMdd}.xlsx"
            };

            if (sfd.ShowDialog() != true) return;

            var reportRows = exportSource.Select(r => new InventoryReportRow(
                r.SwNo, r.OwnerName, r.Department, r.Site, r.Location,
                r.DeviceType, r.Model, r.HostSn, r.ScanStatus, r.ScanTime, r.Operator, r.DiffRemark)).ToList();

            string taskNameSnap = _currentTaskName;
            int taskIdSnap = _currentTaskId;
            string taskStatusSnap = _isCurrentTaskFinished ? "已归档" : "进行中";
            string targetFile = sfd.FileName;

            btnExportReport.IsEnabled = false;
            try
            {
                await Task.Run(() =>
                    InventoryExcelExporter.ExportInventoryReport(taskNameSnap, taskIdSnap, taskStatusSnap, reportRows, targetFile));

                MessageBox.Show($"盘点分析报告已成功导出（共 {reportRows.Count} 条记录）。", "导出成功",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppLogger.Error("InventoryWindow.BtnExportReport_Click", ex);
                MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnExportReport.IsEnabled = true;
            }
        }

        // ==================== 移动盘点门户（跳过虚拟网卡提取真实局域网 IP） ====================

        private static string DetectPreferredLanIp()
        {
            try
            {
                var candidates = new List<(int Priority, string Ip)>();
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                    string desc = (ni.Name + " " + ni.Description).ToLowerInvariant();
                    if (desc.Contains("hyper-v") || desc.Contains("vethernet") || desc.Contains("wsl") ||
                        desc.Contains("docker") || desc.Contains("vmware") || desc.Contains("virtualbox") ||
                        desc.Contains("tailscale") || desc.Contains("zerotier"))
                        continue;

                    var props = ni.GetIPProperties();
                    bool hasGateway = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.Any.Equals(g.Address));
                    foreach (var ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (IPAddress.IsLoopback(ua.Address)) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("169.254.", StringComparison.Ordinal)) continue;
                        int priority = hasGateway ? 0 : 1;
                        candidates.Add((priority, ip));
                    }
                }

                if (candidates.Count > 0)
                    return candidates.OrderBy(c => c.Priority).First().Ip;
            }
            catch { }

            return "127.0.0.1";
        }

        private void BtnMobileInventory_Click(object sender, RoutedEventArgs e)
        {
            string hostIp = DetectPreferredLanIp();
            string mobileUrl = $"http://{hostIp}:5188/mobile/inventory";

            try { Clipboard.SetText(mobileUrl); } catch { }

            var result = MessageBox.Show(
                $"移动端自适应扫码盘点门户（链接已自动复制至剪贴板）\n\n" +
                $"访问地址：{mobileUrl}\n\n" +
                $"• 请确认 ITAssetManager.Server 接收服务已启动（默认端口 5188）。\n" +
                $"• 首次进入手机端将提示输入管理员配置的 AgentToken 进行鉴权。\n" +
                $"• 若需启用手机原生摄像头扫码，请通过企业内网 HTTPS 反向代理访问。\n\n" +
                $"是否立即在默认浏览器中打开移动盘点门户？",
                "移动盘点门户",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = mobileUrl,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show("打开浏览器失败：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        // ==================== 标签打印（直连专业 300-DPI 矢量 QrCodeWindow） ====================

        private void BtnPrintLabels_Click(object sender, RoutedEventArgs e)
        {
            var selected = GetSelectedRows();
            List<string> swNos;

            if (selected.Count > 0)
            {
                swNos = selected.Select(r => r.SwNo).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
            }
            else if (_filteredList.Count > 0)
            {
                if (_filteredList.Count > 50)
                {
                    var ask = MessageBox.Show(
                        $"当前未勾选单台设备，将把当前筛选列表中的全部 {_filteredList.Count} 台资产导入标签打印中心，是否继续？",
                        "批量打印确认", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (ask != MessageBoxResult.Yes) return;
                }
                swNos = _filteredList.Select(r => r.SwNo).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
            }
            else
            {
                MessageBox.Show("当前盘点任务暂无资产明细可打印标签。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            new QrCodeWindow(swNos).ShowDialogCentered(this);
        }

        private sealed record InventoryTaskMeta(int TaskId, string TaskName, string Status, string Site, int TotalAssets, int CheckedAssets);
    }

    /// <summary>盘点明细行模型（支持属性变更通知，实现扫码原地增量刷新不重置滚动条）</summary>
    public class InventoryDetailItem : INotifyPropertyChanged
    {
        private string _scanStatus = "待盘点";
        private string _scanTime = string.Empty;
        private string _operator = string.Empty;
        private string _diffRemark = string.Empty;

        public string SwNo { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Site { get; set; } = string.Empty;
        public string Brand { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string DeviceType { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string HostSn { get; set; } = string.Empty;
        public bool IsInLedger { get; set; } = true;

        public string ScanStatus
        {
            get => _scanStatus;
            set { if (_scanStatus != value) { _scanStatus = value; OnPropertyChanged(); } }
        }

        public string ScanTime
        {
            get => _scanTime;
            set { if (_scanTime != value) { _scanTime = value; OnPropertyChanged(); } }
        }

        public string Operator
        {
            get => _operator;
            set { if (_operator != value) { _operator = value; OnPropertyChanged(); } }
        }

        public string DiffRemark
        {
            get => _diffRemark;
            set { if (_diffRemark != value) { _diffRemark = value; OnPropertyChanged(); } }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
