using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// IT 服务台工单全景工作台（ITSM Service Desk Workbench）：
    /// 支持多厂区隔离、实时全局 KPI、可点击筛选、动态分类、防抖搜索、多行 SOP 办结闭环与防注入异步 CSV 导出。
    /// </summary>
    public partial class WorkOrderWorkbenchWindow : Window, IWorkbenchLifecycle
    {
        private readonly WorkOrderRepository _workOrderRepository = new();
        private readonly AssetRepository _assetRepository = new();
        private readonly DispatcherTimer _searchTimer;
        private CancellationTokenSource? _loadCts;
        private int _loadVersion;
        private int _selectionVersion;
        private bool _isInitialized;
        private bool _suppressFilterReload;
        private string? _currentAssetSwNo;
        private DateTime _lastRefreshUtc = DateTime.MinValue;

        public WorkOrderWorkbenchWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);

            _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) };
            _searchTimer.Tick += async (_, _) =>
            {
                _searchTimer.Stop();
                await LoadWorkOrdersAsync();
            };

            ApplyRbacVisibility();
        }

        private void ApplyRbacVisibility()
        {
            bool canEdit = CurrentUser.CanEditAssets;
            btnNewOrder.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            colAction.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            if (ctxResolveOrder != null)
            {
                ctxResolveOrder.IsEnabled = canEdit;
            }
        }

        public void OnActivated()
        {
            ApplyRbacVisibility();
            if (!_isInitialized) return;
            if ((DateTime.UtcNow - _lastRefreshUtc).TotalSeconds >= 2)
            {
                _ = LoadWorkOrdersAsync();
            }
        }

        public void OnDeactivated()
        {
            _searchTimer.Stop();
            CancelPendingLoad();
        }

        public void DisposeWorkbench()
        {
            _searchTimer.Stop();
            CancelPendingLoad();
        }

        private void CancelPendingLoad()
        {
            var old = Interlocked.Exchange(ref _loadCts, null);
            try { old?.Cancel(); } catch { }
            old?.Dispose();
        }

        /// <summary>支持外部模块（如资产台账右键“查看工单”）带资产编号精准定位工单</summary>
        public async Task ApplyFilterKeywordAsync(string keyword)
        {
            _suppressFilterReload = true;
            try
            {
                txtKeyword.Text = keyword?.Trim() ?? string.Empty;
                if (cmbCategory.Items.Count > 0) cmbCategory.SelectedIndex = 0;
                if (cmbStatus.Items.Count > 0) cmbStatus.SelectedIndex = 0;
            }
            finally
            {
                _suppressFilterReload = false;
            }
            if (_isInitialized)
            {
                await LoadWorkOrdersAsync();
            }
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (_isInitialized) return;

            try
            {
                _suppressFilterReload = true;
                var categories = await _workOrderRepository.GetDistinctCategoriesAsync();
                cmbCategory.ItemsSource = categories;
                cmbCategory.SelectedIndex = 0;

                cmbStatus.ItemsSource = new[] { "全部", "待跟进", "已解决" };
                cmbStatus.SelectedIndex = 0;
                _suppressFilterReload = false;

                _isInitialized = true;
                ApplyRbacVisibility();
                await LoadWorkOrdersAsync();
            }
            catch (Exception ex)
            {
                _suppressFilterReload = false;
                AppLogger.Error("WorkOrderWorkbenchWindow.Window_Loaded", ex);
                lblStatus.Text = "初始化失败：" + ex.Message;
            }
        }

        public async Task LoadWorkOrdersAsync()
        {
            int version = Interlocked.Increment(ref _loadVersion);
            CancelPendingLoad();
            var cts = new CancellationTokenSource();
            _loadCts = cts;
            CancellationToken ct = cts.Token;

            try
            {
                lblStatus.Text = "正在加载工单数据...";
                btnRefresh.IsEnabled = false;

                string keyword = txtKeyword.Text.Trim();
                string category = cmbCategory.SelectedItem?.ToString() ?? "全部";
                string status = cmbStatus.SelectedItem?.ToString() ?? "全部";

                bool? isResolved = status switch
                {
                    "已解决" => true,
                    "待跟进" => false,
                    _ => null
                };

                var listTask = _workOrderRepository.GetAllWorkOrdersAsync(
                    category: category == "全部" ? null : category,
                    isResolved: isResolved,
                    keyword: string.IsNullOrEmpty(keyword) ? null : keyword,
                    limit: 500,
                    ct: ct
                );
                var kpiTask = _workOrderRepository.GetWorkOrderKpiSummaryAsync(ct);
                await Task.WhenAll(listTask, kpiTask);

                if (version != _loadVersion || ct.IsCancellationRequested) return;

                DataTable dt = await listTask;
                if (!dt.Columns.Contains("SolutionDisplay"))
                {
                    dt.Columns.Add("SolutionDisplay", typeof(string));
                }
                foreach (DataRow row in dt.Rows)
                {
                    string sol = row["Solution"]?.ToString()?.Trim() ?? string.Empty;
                    row["SolutionDisplay"] = string.IsNullOrEmpty(sol) ? "对策: 待分析制定排障对策" : "对策: " + sol;
                }

                dgvWorkOrders.ItemsSource = dt.DefaultView;
                pnlEmptyOrders.Visibility = dt.Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

                // 顶部 KPI 始终展示厂区/全网真实汇总，避免切换筛选状态时已闭环归零
                var (globalTotal, globalPending, globalResolved) = await kpiTask;
                lblTotalTickets.Text = globalTotal.ToString();
                lblPendingTickets.Text = globalPending.ToString();
                lblResolvedTickets.Text = globalResolved.ToString();
                lblResolutionRate.Text = globalTotal > 0 ? $"{(globalResolved * 100.0 / globalTotal):F1}%" : "-";

                UpdateKpiActiveVisual(status);

                int viewPending = 0;
                int viewResolved = 0;
                foreach (DataRow row in dt.Rows)
                {
                    if (row["IsResolved"] != DBNull.Value && Convert.ToBoolean(row["IsResolved"])) viewResolved++;
                    else viewPending++;
                }

                lblStatus.Text = $"当前筛选共 {dt.Rows.Count} 条工单（待跟进 {viewPending} 条，已闭环 {viewResolved} 条）";
                _lastRefreshUtc = DateTime.UtcNow;
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (version == _loadVersion)
                {
                    AppLogger.Error("WorkOrderWorkbenchWindow.LoadWorkOrdersAsync", ex);
                    lblStatus.Text = "加载失败：" + ex.Message;
                }
            }
            finally
            {
                if (version == _loadVersion)
                {
                    btnRefresh.IsEnabled = true;
                }
            }
        }

        private void UpdateKpiActiveVisual(string status)
        {
            UiIcon.SetIsActive(kpiCardTotal, status == "全部");
            UiIcon.SetIsActive(kpiCardPending, status == "待跟进");
            UiIcon.SetIsActive(kpiCardResolved, status == "已解决");
        }

        private async void KpiFilter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string statusTag)
            {
                try
                {
                    _suppressFilterReload = true;
                    cmbStatus.SelectedItem = statusTag;
                    _suppressFilterReload = false;
                    await LoadWorkOrdersAsync();
                }
                catch (Exception ex)
                {
                    _suppressFilterReload = false;
                    AppLogger.Error("WorkOrderWorkbenchWindow.KpiFilter_Click", ex);
                }
            }
        }

        private async void BtnResetFilters_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await ApplyFilterKeywordAsync(string.Empty);
            }
            catch (Exception ex)
            {
                AppLogger.Error("WorkOrderWorkbenchWindow.BtnResetFilters_Click", ex);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await LoadWorkOrdersAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("WorkOrderWorkbenchWindow.BtnRefresh_Click", ex);
            }
        }

        private void TxtKeyword_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_isInitialized || _suppressFilterReload) return;
            _searchTimer.Stop();
            _searchTimer.Start();
        }

        private async void TxtKeyword_KeyDown(object sender, KeyEventArgs e)
        {
            try
            {
                if (e.Key == Key.Enter)
                {
                    _searchTimer.Stop();
                    await LoadWorkOrdersAsync();
                }
                else if (e.Key == Key.Escape && !string.IsNullOrEmpty(txtKeyword.Text))
                {
                    _searchTimer.Stop();
                    txtKeyword.Text = string.Empty;
                    await LoadWorkOrdersAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("WorkOrderWorkbenchWindow.TxtKeyword_KeyDown", ex);
            }
        }

        private async void CmbFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized || _suppressFilterReload) return;
            try
            {
                await LoadWorkOrdersAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("WorkOrderWorkbenchWindow.CmbFilter_SelectionChanged", ex);
            }
        }

        private async void BtnNewOrder_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("登记维修工单需要资产编辑权限，当前账号无权操作。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                var win = new WorkOrderWindow();
                if (win.ShowDialogCentered(this) == true)
                {
                    await LoadWorkOrdersAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("WorkOrderWorkbenchWindow.BtnNewOrder_Click", ex);
                MessageBox.Show("打开报修窗口异常：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnResolveOrder_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is DataRowView rowView)
            {
                btn.IsEnabled = false;
                try
                {
                    await ResolveRowAsync(rowView);
                }
                finally
                {
                    btn.IsEnabled = true;
                }
            }
        }

        private async void DgvWorkOrders_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            DataRowView? target = null;
            UiHelper.HandleDataGridDoubleClick<DataRowView>(dgvWorkOrders, e, row => target = row);
            if (target != null && CurrentUser.CanEditAssets)
            {
                await ResolveRowAsync(target);
            }
        }

        private async void CtxResolveOrder_Click(object sender, RoutedEventArgs e)
        {
            if (dgvWorkOrders.SelectedItem is DataRowView rowView)
            {
                await ResolveRowAsync(rowView);
            }
        }

        private async Task ResolveRowAsync(DataRowView rowView)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("办结工单需要资产编辑权限，当前账号无权操作。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                int ticketId = Convert.ToInt32(rowView["TicketId"]);
                string swNo = rowView["SwNo"]?.ToString() ?? string.Empty;
                string existingSolution = rowView["Solution"]?.ToString() ?? string.Empty;

                string prompt = string.IsNullOrEmpty(swNo)
                    ? $"工单 #{ticketId}：请输入排障处置对策与闭环结论："
                    : $"工单 #{ticketId}（关联资产 {swNo}）：请输入排障处置对策与闭环结论：";

                string? solution = InputDialog.ShowMultiline(
                    this,
                    prompt,
                    string.IsNullOrWhiteSpace(existingSolution) ? "故障已排查修复并验证通过。" : existingSolution,
                    title: $"办结工单 #{ticketId}");
                if (solution == null) return;

                string handler = !string.IsNullOrWhiteSpace(CurrentUser.RealName)
                    ? CurrentUser.RealName
                    : (!string.IsNullOrWhiteSpace(CurrentUser.Username) ? CurrentUser.Username : "IT运维");

                bool ok = await _workOrderRepository.ResolveWorkOrderAsync(ticketId, solution.Trim(), handler);
                if (ok)
                {
                    await LoadWorkOrdersAsync();
                }
                else
                {
                    MessageBox.Show("更新工单失败，请刷新后重试。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(ex.Message, "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                AppLogger.Error("WorkOrderWorkbenchWindow.ResolveRowAsync", ex);
                MessageBox.Show("办结工单异常：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CtxLocateAsset_Click(object sender, RoutedEventArgs e)
        {
            if (dgvWorkOrders.SelectedItem is DataRowView rowView)
            {
                string swNo = rowView["SwNo"]?.ToString()?.Trim() ?? string.Empty;
                if (!string.IsNullOrEmpty(swNo))
                {
                    AppNavigation.DrillDown("search", swNo);
                }
                else
                {
                    MessageBox.Show("该工单未关联资产编号。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        private void CtxViewAudit_Click(object sender, RoutedEventArgs e)
        {
            BtnViewAudit_Click(sender, e);
        }

        private void CtxCopyTicketId_Click(object sender, RoutedEventArgs e)
        {
            if (dgvWorkOrders.SelectedItem is DataRowView rowView)
            {
                string ticket = "#" + (rowView["TicketId"]?.ToString() ?? string.Empty);
                TryCopyClipboard(ticket, $"已复制工单号：{ticket}");
            }
        }

        private void CtxCopySwNo_Click(object sender, RoutedEventArgs e)
        {
            if (dgvWorkOrders.SelectedItem is DataRowView rowView)
            {
                string swNo = rowView["SwNo"]?.ToString()?.Trim() ?? string.Empty;
                if (!string.IsNullOrEmpty(swNo))
                {
                    TryCopyClipboard(swNo, $"已复制资产编号：{swNo}");
                }
            }
        }

        private async void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (dgvWorkOrders.ItemsSource is not DataView dv || dv.Count == 0)
            {
                MessageBox.Show("当前无工单数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog sfd = new()
            {
                Title = "导出工单清单",
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"IT服务台工单_{DateTime.Now:yyyyMMdd_HHmm}.csv"
            };
            if (sfd.ShowDialog() != true) return;

            var snapshot = new List<string[]>(dv.Count);
            foreach (DataRowView row in dv)
            {
                string dateStr = row["RepairDate"] is DateTime dt ? dt.ToString("yyyy-MM-dd HH:mm:ss") : (row["RepairDate"]?.ToString() ?? string.Empty);
                snapshot.Add(new[]
                {
                    row["TicketId"]?.ToString() ?? string.Empty,
                    dateStr,
                    row["SwNo"]?.ToString() ?? string.Empty,
                    row["Requester"]?.ToString() ?? string.Empty,
                    row["Category"]?.ToString() ?? string.Empty,
                    row["Symptom"]?.ToString() ?? string.Empty,
                    row["StatusText"]?.ToString() ?? string.Empty,
                    row["Solution"]?.ToString() ?? string.Empty,
                    row["Handler"]?.ToString() ?? string.Empty
                });
            }

            btnExport.IsEnabled = false;
            try
            {
                string filePath = sfd.FileName;
                await Task.Run(() =>
                {
                    using var sw = new StreamWriter(filePath, false, CsvUtils.Utf8Bom);
                    sw.WriteLine("工单号,报修时间,关联资产,报修人,问题分类,故障现象,解决状态,处置方案,处理人");
                    foreach (var r in snapshot)
                    {
                        sw.WriteLine(string.Join(",", r.Select(CsvUtils.Escape)));
                    }
                });
                lblStatus.Text = $"已成功导出 {snapshot.Count} 条工单至 {Path.GetFileName(filePath)}";
                MessageBox.Show($"工单列表已成功导出（共 {snapshot.Count} 条）！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppLogger.Error("WorkOrderWorkbenchWindow.BtnExport_Click", ex);
                MessageBox.Show("导出异常：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnExport.IsEnabled = true;
            }
        }

        private async void DgvWorkOrders_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            int selVer = Interlocked.Increment(ref _selectionVersion);
            try
            {
                if (dgvWorkOrders.SelectedItem is not DataRowView rowView)
                {
                    ResetAssetSidePanel("未选中工单", "选择左侧工单查看设备档案");
                    borderRecommendedSops.Visibility = Visibility.Collapsed;
                    return;
                }

                string swNo = rowView["SwNo"]?.ToString()?.Trim() ?? string.Empty;
                string symptom = rowView["Symptom"]?.ToString() ?? string.Empty;
                // 修正原 P0 崩溃缺陷：SQL 别名为 Category 而非 IssueCategory
                string category = rowView.DataView.Table?.Columns.Contains("Category") == true
                    ? (rowView["Category"]?.ToString() ?? string.Empty)
                    : string.Empty;

                txtAssetSwNoBadge.Text = string.IsNullOrEmpty(swNo) ? "未关联资产" : swNo;

                // 并发加载 SOP 推荐（即使无关联资产也正常展示）与设备硬件档案
                var sopTask = LoadRecommendedSopsForOrderAsync(symptom, category, selVer);

                if (!string.IsNullOrWhiteSpace(swNo))
                {
                    var asset = await _assetRepository.GetAssetBySwNoAsync(swNo);
                    if (selVer != _selectionVersion) return;

                    if (asset != null)
                    {
                        _currentAssetSwNo = asset.SwNo;
                        pnlAssetEmptyNotice.Visibility = Visibility.Collapsed;
                        pnlAssetContent.Visibility = Visibility.Visible;
                        btnCopySn.IsEnabled = !string.IsNullOrWhiteSpace(asset.HostSN);
                        btnViewAudit.IsEnabled = true;

                        string model = $"{asset.Brand} {asset.Model}".Trim();
                        txtAssetModel.Text = string.IsNullOrEmpty(model) ? (string.IsNullOrEmpty(asset.AssetName) ? asset.SwNo : asset.AssetName) : model;
                        txtAssetUserDept.Text = $"{(string.IsNullOrWhiteSpace(asset.OwnerName) ? "未指定" : asset.OwnerName)} · {(string.IsNullOrWhiteSpace(asset.Department) ? "未分配" : asset.Department)} ({asset.Site})";
                        txtAssetIpStatus.Text = $"IP: {asset.IPAddressDisplay} · 状态: {asset.Status} · 役龄: {asset.AgeBadgeText}";
                        txtCpu.Text = string.IsNullOrWhiteSpace(asset.Processor) ? "-" : asset.Processor;
                        txtRam.Text = string.IsNullOrWhiteSpace(asset.RAM) ? "-" : $"{asset.RAM} {asset.MemoryType} {asset.MemoryDetail}".Trim();
                        txtDisk.Text = string.IsNullOrWhiteSpace(asset.HardDisk) ? "-" : $"{asset.HardDisk} {asset.DiskType} {asset.DiskModel}".Trim();
                        txtSn.Text = string.IsNullOrWhiteSpace(asset.HostSN) ? "-" : asset.HostSN;

                        // 双主题语义化硬件基线漂移体检
                        string compare = asset.DiscoveryCompare ?? string.Empty;
                        bool hasDrift = asset.HasHardwareIntegrityIssue ||
                                        compare.Contains("配置变化", StringComparison.OrdinalIgnoreCase) ||
                                        compare.Contains("疑似换机", StringComparison.OrdinalIgnoreCase) ||
                                        compare.Contains("私拆", StringComparison.OrdinalIgnoreCase) ||
                                        compare.Contains("调包", StringComparison.OrdinalIgnoreCase) ||
                                        compare.Contains("不一致", StringComparison.OrdinalIgnoreCase);
                        if (hasDrift)
                        {
                            borderDriftAlert.SetResourceReference(Border.BackgroundProperty, "BrushSemanticDangerDim");
                            borderDriftAlert.SetResourceReference(Border.BorderBrushProperty, "BrushSemanticDanger");
                            icoDrift.SetResourceReference(System.Windows.Shapes.Path.DataProperty, "IconAlert");
                            icoDrift.SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "BrushSemanticDanger");
                            txtDriftTitle.Text = "硬件基线疑似发生漂移";
                            txtDriftTitle.SetResourceReference(TextBlock.ForegroundProperty, "BrushSemanticDanger");
                            txtDriftDetail.Text = $"采集比对提示：{compare}。请现场核对内存、硬盘或关键配件是否变动。";
                        }
                        else
                        {
                            borderDriftAlert.SetResourceReference(Border.BackgroundProperty, "BrushStatusInUseBg");
                            borderDriftAlert.SetResourceReference(Border.BorderBrushProperty, "BrushStatusInUseDot");
                            icoDrift.SetResourceReference(System.Windows.Shapes.Path.DataProperty, "IconCheckCircle");
                            icoDrift.SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "BrushStatusInUseFg");
                            txtDriftTitle.Text = "硬件配置与出厂基线一致";
                            txtDriftTitle.SetResourceReference(TextBlock.ForegroundProperty, "BrushStatusInUseFg");
                            txtDriftDetail.Text = "CPU、内存与硬盘指纹健康，未检测到未授权拆调。";
                        }
                    }
                    else
                    {
                        ResetAssetSidePanel(swNo, $"未在当前厂区台账中找到资产 {swNo}");
                    }
                }
                else
                {
                    ResetAssetSidePanel("未关联资产", "该工单未绑定设备编号");
                }

                await sopTask;
            }
            catch (Exception ex)
            {
                AppLogger.Error("WorkOrderWorkbenchWindow.DgvWorkOrders_SelectionChanged", ex);
                if (selVer == _selectionVersion)
                {
                    ResetAssetSidePanel("加载异常", "加载设备档案失败，请稍后重试");
                }
            }
        }

        private void ResetAssetSidePanel(string badgeText, string noticeTitle)
        {
            _currentAssetSwNo = null;
            txtAssetSwNoBadge.Text = badgeText;
            txtAssetEmptyNotice.Text = noticeTitle;
            pnlAssetEmptyNotice.Visibility = Visibility.Visible;
            pnlAssetContent.Visibility = Visibility.Collapsed;
            btnCopySn.IsEnabled = false;
            btnViewAudit.IsEnabled = false;
        }

        private async Task LoadRecommendedSopsForOrderAsync(string symptom, string category, int selVer)
        {
            try
            {
                var kb = new KnowledgeBaseRepository();
                string kw = !string.IsNullOrWhiteSpace(symptom) ? symptom : category;
                var list = await kb.GetArticlesAsync(kw);
                if (selVer != _selectionVersion) return;

                if (list.Count == 0 && !string.IsNullOrWhiteSpace(category))
                {
                    list = await kb.GetArticlesAsync(category);
                    if (selVer != _selectionVersion) return;
                }

                if (list.Count > 0)
                {
                    borderRecommendedSops.Visibility = Visibility.Visible;
                    lblRecommendedSopCount.Text = $"{list.Count} 条匹配";
                    icRecommendedSops.ItemsSource = list.Take(2).ToList();
                }
                else
                {
                    borderRecommendedSops.Visibility = Visibility.Collapsed;
                }
            }
            catch (Exception ex)
            {
                AppLogger.Warn("WorkOrderWorkbenchWindow.LoadRecommendedSopsForOrderAsync", ex);
                if (selVer == _selectionVersion)
                {
                    borderRecommendedSops.Visibility = Visibility.Collapsed;
                }
            }
        }

        private void BtnApplySopSolution_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is KnowledgeArticle sop)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"【SOP 处置方案参考：{sop.Title}】");
                foreach (var s in sop.Steps)
                {
                    sb.AppendLine($"• {s.Title}：{s.Description}");
                    if (!string.IsNullOrWhiteSpace(s.Command))
                    {
                        sb.AppendLine($"  命令：{s.Command}");
                    }
                }
                TryCopyClipboard(sb.ToString(), $"已复制 SOP 排障步骤：{sop.Title}（可在办结窗口直接多行粘贴）", showDialog: true);
            }
        }

        private void BtnCopySn_Click(object sender, RoutedEventArgs e)
        {
            string sn = txtSn.Text;
            if (!string.IsNullOrWhiteSpace(sn) && sn != "-")
            {
                TryCopyClipboard(sn, $"已复制硬件 S/N：{sn}");
            }
        }

        private void TryCopyClipboard(string text, string successStatus, bool showDialog = false)
        {
            try
            {
                Clipboard.SetText(text);
                lblStatus.Text = successStatus;
                if (showDialog)
                {
                    MessageBox.Show(successStatus, "方案已复制", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = "复制失败：" + ex.Message;
            }
        }

        private void BtnViewAudit_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_currentAssetSwNo)) return;
            try
            {
                var win = new LogHistoryWindow(_currentAssetSwNo);
                win.ShowDialogCentered(this);
            }
            catch (Exception ex)
            {
                AppLogger.Error("WorkOrderWorkbenchWindow.BtnViewAudit_Click", ex);
                MessageBox.Show("打开履历窗体失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
