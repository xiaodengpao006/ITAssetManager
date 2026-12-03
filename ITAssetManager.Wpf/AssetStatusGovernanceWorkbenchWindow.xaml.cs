using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 资产状态全生命周期自动化与有限状态机治理中心交互逻辑
    /// </summary>
    public partial class AssetStatusGovernanceWorkbenchWindow : Window
    {
        private readonly AssetStatusAutomationEngine _engine = AssetStatusAutomationEngine.Instance;
        private readonly AssetRepository _assetRepository = new();
        private readonly ObservableCollection<StatusRecommendationItem> _recommendations = new();
        private readonly ObservableCollection<StatusAuditLogItem> _auditLogs = new();
        private readonly ObservableCollection<GraduatedDormancyItem> _dormancyItems = new();
        private readonly ObservableCollection<AssetRefreshForecastResult> _forecastItems = new();
        private readonly ObservableCollection<OwnerDetectionResult> _ownerDetectionItems = new();
        private readonly ObservableCollection<TamperDetectionResult> _tamperDetectionItems = new();
        private readonly ObservableCollection<AssetHealthEvaluationResult> _healthScoringItems = new();
        private readonly ObservableCollection<LicenseReclaimItem> _licenseReclaimItems = new();
        private RefreshForecastSummary? _lastForecastSummary;
        private HealthScoringSummary? _lastHealthSummary;
        private LicenseReclaimSummary? _lastLicenseSummary;
        private AssetStatusPolicy _currentPolicy = new();
        private bool _isInitialized;

        public AssetStatusGovernanceWorkbenchWindow()
        {
            InitializeComponent();
            Utils.GridLayoutStore.Register(this);
            DgvRecommendations.ItemsSource = _recommendations;
            DgvAuditLogs.ItemsSource = _auditLogs;
            DgvGraduatedDormancy.ItemsSource = _dormancyItems;
            DgvRefreshForecast.ItemsSource = _forecastItems;
            DgvOwnerDetection.ItemsSource = _ownerDetectionItems;
            DgvTamperDetection.ItemsSource = _tamperDetectionItems;
            DgvHealthScoring.ItemsSource = _healthScoringItems;
            DgvLicenseReclaim.ItemsSource = _licenseReclaimItems;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            ApplyRolePermissions();
            _isInitialized = true;
            try
            {
                await RefreshAllAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusGovernanceWorkbenchWindow.Window_Loaded", ex);
                TxtStatusBar.Text = "初始化失败: " + ex.Message;
            }
        }

        private void ApplyRolePermissions()
        {
            bool canEdit = CurrentUser.CanEditAssets;
            bool isAdmin = CurrentUser.IsAdmin;
            BtnRunAudit.IsEnabled = canEdit;
            BtnApproveBatch.IsEnabled = canEdit;
            BtnSetIsolatedBatch.IsEnabled = canEdit;
            BtnBatchDismiss.IsEnabled = canEdit;
            BtnCreateDispatchTicket.IsEnabled = canEdit;
            BtnAutoFreezeTier3.IsEnabled = canEdit;
            BtnRunNightlyCycle.IsEnabled = canEdit;
            BtnApplySilentHandover.IsEnabled = canEdit;
            BtnResetBaseline.IsEnabled = canEdit;
            BtnLockTamper.IsEnabled = canEdit;
            BtnDispatchHealthWorkOrders.IsEnabled = canEdit;
            BtnToggleLeaveExempt.IsEnabled = canEdit;
            BtnExecuteLicenseReclaim.IsEnabled = canEdit;
            BtnSavePolicies.IsEnabled = isAdmin;
        }

        private async Task RefreshAllAsync()
        {
            TxtStatusBar.Text = "正在初始化状态自动化引擎与刷新指标...";
            try
            {
                await _engine.EnsureInitializedAsync();
                var allAssets = await _assetRepository.GetAllAssetsForReportAsync();
                await Task.WhenAll(
                    LoadKpiAsync(),
                    LoadRecommendationsAsync(),
                    LoadPoliciesAsync(),
                    LoadAuditLogsAsync(),
                    LoadDormancyAsync(allAssets),
                    LoadForecastAsync(allAssets),
                    LoadOwnerDetectionAsync(allAssets),
                    LoadTamperDetectionAsync(allAssets),
                    LoadHealthScoreAsync(allAssets),
                    LoadLicenseReclaimAsync(allAssets));

                TxtStatusBar.Text = $"就绪 - 有限状态机运行正常，最后同步: {DateTime.Now:HH:mm:ss}";
            }
            catch (Exception ex)
            {
                TxtStatusBar.Text = "刷新异常: " + ex.Message;
            }
        }

        private async Task LoadKpiAsync()
        {
            var kpi = await _engine.Repository.GetStatusGovernanceKpiAsync();
            TxtKpiTotalInUse.Text = $"{kpi.TotalAssets} / {kpi.InUseCount}";
            TxtKpiPendingZombies.Text = kpi.PendingZombieRecommendations.ToString();
            TxtKpiTodayAuto.Text = kpi.TodayAutoTransitions.ToString();
            TxtKpiInRepair.Text = kpi.InRepairCount.ToString();
            TxtKpiInStockSpare.Text = $"{kpi.InStockCount} / {kpi.SpareCount}";
            TxtKpiRogueAlerts.Text = kpi.RogueRetiredAlerts.ToString();
        }

        private async Task LoadRecommendationsAsync()
        {
            string? trigger = (CmbTriggerFilter.SelectedItem as ComboBoxItem)?.Content?.ToString();
            var list = await _engine.Repository.GetPendingRecommendationsAsync(trigger);

            _recommendations.Clear();
            foreach (var item in list)
            {
                _recommendations.Add(item);
            }
        }

        private async Task LoadPoliciesAsync()
        {
            _currentPolicy = await _engine.Repository.GetPoliciesAsync();
            TxtZombieDays.Text = _currentPolicy.ZombieDaysThreshold.ToString();
            ChkEnableZombieSuggestion.IsChecked = _currentPolicy.EnableZombieSuggestion;
            ChkEnableZeroTouch.IsChecked = _currentPolicy.EnableZeroTouchActivation;
            ChkAutoAssignUser.IsChecked = _currentPolicy.AutoAssignLoggedInUser;
            ChkEnableRepairSync.IsChecked = _currentPolicy.EnableRepairClosureSync;
            ChkEnableRogueAlert.IsChecked = _currentPolicy.EnableRogueRetiredAlert;
            TxtProdAuditDays.Text = _currentPolicy.ProdAuditCycleDays.ToString();
            ChkEnableInventoryTelemetry.IsChecked = _currentPolicy.EnableInventoryTelemetrySync;
            TxtMultiDeviceDays.Text = _currentPolicy.MultiDeviceRetentionDays.ToString();
            ChkEnableMultiDeviceAudit.IsChecked = _currentPolicy.EnableMultiDeviceAudit;
        }

        private async Task LoadAuditLogsAsync()
        {
            string? swNo = TxtSearchSwNo.Text.Trim();
            string? trigger = (CmbLogTriggerFilter.SelectedItem as ComboBoxItem)?.Content?.ToString();

            var logs = await _engine.Repository.GetStatusAuditLogsAsync(swNo, trigger, 200);
            _auditLogs.Clear();
            foreach (var log in logs)
            {
                _auditLogs.Add(log);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await RefreshAllAsync();
        }

        private async void BtnRunAudit_Click(object sender, RoutedEventArgs e)
        {
            BtnRunAudit.IsEnabled = false;
            TxtStatusBar.Text = "正在执行全网状态自动化体检评估...";
            try
            {
                string op = CurrentUser.RealName ?? "系统管理员";
                var summary = await _engine.RunFullEvaluationAsync(op);

                await RefreshAllAsync();

                MessageBox.Show(
                    $"【全网状态自动化体检完成】\n\n" +
                    $"• 评估资产范围: {summary.EvaluatedTotal} 台\n" +
                    $"• 新增失联/僵尸机审核建议: {summary.ZombieRecommendationsCount} 台\n" +
                    $"• 借出超期催还建议: {summary.OverdueLoanRecommendationsCount} 台\n" +
                    $"• 疑似离职未退库建议: {summary.SuspectedOffboardingCount} 台\n" +
                    $"• 今日累计自动跃迁: {summary.AutoActivatedCount} 台\n" +
                    $"• 报废非法连网拦截: {summary.RogueAlertCount} 次\n" +
                    $"• 耗时: {summary.ExecutionTime.TotalMilliseconds:N0} ms\n\n" +
                    $"已更新至【智能建议审核池】，请查看并批量确认。",
                    "状态自动化体检报告",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("体检执行失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnRunAudit.IsEnabled = true;
            }
        }

        /// <summary>试跑评估：按当前策略预演影响面，只统计不写入建议池。</summary>
        private async void BtnDryRun_Click(object sender, RoutedEventArgs e)
        {
            BtnDryRun.IsEnabled = false;
            TxtStatusBar.Text = "正在按当前策略试跑评估（不会写入建议池）...";
            try
            {
                string op = CurrentUser.RealName ?? "系统管理员";
                var summary = await _engine.RunFullEvaluationAsync(op, dryRun: true);

                MessageBox.Show(
                    $"【试跑评估 · 不会写入建议池】\n\n" +
                    $"• 失联/僵尸机: {summary.ZombieRecommendationsCount} 台\n" +
                    $"• 借出超期: {summary.OverdueLoanRecommendationsCount} 台\n" +
                    $"• 疑似离职未退库: {summary.SuspectedOffboardingCount} 台\n" +
                    $"• 合计影响面: {summary.GeneratedRecommendations.Count} 台\n" +
                    $"• 耗时: {summary.ExecutionTime.TotalMilliseconds:N0} ms\n\n" +
                    "以上为按当前策略的预演结果。确认影响面合理后，请点击【全网体检】正式写入审核池。",
                    "试跑评估报告",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("试跑评估失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnDryRun.IsEnabled = true;
                TxtStatusBar.Text = "就绪";
            }
        }

        private async void BtnApproveBatch_Click(object sender, RoutedEventArgs e)
        {
            var selected = _recommendations.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请先勾选需要批准生效的建议项！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"确定要批量批准所选的 {selected.Count} 项状态跃迁建议吗？\n\n" +
                $"批准后，资产主台账状态将变更为【闲置】，原领用人将被清空释放，并记入全生命周期审计流水。",
                "确认批量批准",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            BtnApproveBatch.IsEnabled = false;
            try
            {
                string op = CurrentUser.RealName ?? "系统管理员";
                List<int> ids = selected.Select(x => x.RecommendationId).ToList();
                int approved = await _engine.BatchApproveRecommendationsAsync(ids, op);

                MessageBox.Show($"成功批准并更新 {approved} 项资产状态！", "生效成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await RefreshAllAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量批准失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnApproveBatch.IsEnabled = true;
            }
        }

        private async void BtnBatchDismiss_Click(object sender, RoutedEventArgs e)
        {
            var selected = _recommendations.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请先勾选需要忽略/驳回的建议项！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"确定要忽略/驳回所选的 {selected.Count} 项建议吗？资产将保持当前状态不变。",
                "确认驳回",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                string op = CurrentUser.RealName ?? "系统管理员";
                List<int> ids = selected.Select(x => x.RecommendationId).ToList();
                int count = await _engine.BatchDismissRecommendationsAsync(ids, op, "管理员批量驳回");

                MessageBox.Show($"已驳回并移出建议池 {count} 项记录！", "操作成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await RefreshAllAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("操作失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnSetIsolatedBatch_Click(object sender, RoutedEventArgs e)
        {
            var selected = _recommendations.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请先勾选需要设为【生产网隔离】的建议项！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"确定要将选中的 {selected.Count} 台车间生产设备批量设为【生产网隔离】吗？\n\n" +
                "• 系统将自动更新资产网络属性为 [生产网隔离]；\n" +
                "• 永久免除办公网 AD 域与连续心跳检测，杜绝误报僵尸机；\n" +
                "• 自动归档并结案对应的待审核建议项。",
                "确认设为生产网隔离",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            BtnSetIsolatedBatch.IsEnabled = false;
            try
            {
                string op = CurrentUser.RealName ?? "系统管理员";
                List<int> ids = selected.Select(x => x.RecommendationId).ToList();
                int affected = await _engine.BatchSetIsolatedModeAsync(ids, op);

                MessageBox.Show($"成功将 {affected} 台生产设备设为【生产网隔离】并完成白名单建档！", "治理成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await RefreshAllAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("操作失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnSetIsolatedBatch.IsEnabled = true;
            }
        }

        private async void BtnSingleApprove_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前只读账号不可批准状态建议。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (sender is Button btn && btn.Tag is int id)
            {
                try
                {
                    string op = CurrentUser.RealName ?? "系统管理员";
                    bool ok = await _engine.Repository.ApproveRecommendationAsync(id, op);
                    if (ok)
                    {
                        await RefreshAllAsync();
                    }
                    else
                    {
                        MessageBox.Show("审批未生效：目标资产可能不存在、已删除或不在当前管辖厂区。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Error("AssetStatusGovernanceWorkbenchWindow.BtnSingleApprove_Click", ex);
                    MessageBox.Show("单项审批失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void BtnSingleDismiss_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前只读账号不可驳回状态建议。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (sender is Button btn && btn.Tag is int id)
            {
                try
                {
                    string op = CurrentUser.RealName ?? "系统管理员";
                    bool ok = await _engine.Repository.DismissRecommendationAsync(id, op, "管理员单项驳回");
                    if (ok)
                    {
                        await RefreshAllAsync();
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Error("AssetStatusGovernanceWorkbenchWindow.BtnSingleDismiss_Click", ex);
                    MessageBox.Show("单项驳回失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnSelectAllRecs_Click(object sender, RoutedEventArgs e)
        {
            foreach (var r in _recommendations) r.IsSelected = true;
        }

        private void BtnUnselectAllRecs_Click(object sender, RoutedEventArgs e)
        {
            foreach (var r in _recommendations) r.IsSelected = false;
        }

        private async void CmbTriggerFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitialized)
            {
                await LoadRecommendationsAsync();
            }
        }

        private async void BtnCreateDispatchTicket_Click(object sender, RoutedEventArgs e)
        {
            var selected = _recommendations.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请先勾选需要派发核查工单的建议项！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"确定要将选中的 {selected.Count} 台疑似僵尸/失联设备，一键转派至【IT服务台工单系统】生成现场盘点核查任务吗？",
                "确认派发核查工单",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                string op = CurrentUser.RealName ?? "系统管理员";

                // 高危硬件私拆漂移 → 自动路由到【资产流失核查】高优先级工单（状态冻结）；
                // 其余失联/超期/离职类 → 常规【现场资产核查】工单。
                var driftItems = selected.Where(x => x.TriggerType == StatusTransitionTrigger.HardwareDrift).ToList();
                var normalItems = selected.Where(x => x.TriggerType != StatusTransitionTrigger.HardwareDrift).ToList();

                int driftTicketCount = await _engine.DispatchHighRiskDriftWorkOrdersAsync(driftItems, op);
                int ticketCount = await _engine.DispatchVerificationWorkOrdersAsync(normalItems, op);

                MessageBox.Show(
                    $"已成功生成并派发 {ticketCount} 张【现场资产核查】工单" +
                    (driftTicketCount > 0 ? $"、{driftTicketCount} 张【高危-资产流失核查】工单" : "") + "！\n\n" +
                    "• 现场工程师可在【工单】工作台查看明细工单；\n" +
                    "• 硬件私拆/减配类已自动冻结状态并指派资产管理员/安全组优先核查；\n" +
                    "• 经现场核实后，可在工单直接确认在用或办理入库退库。",
                    "派单成功",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                await RefreshAllAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("派单失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnQueryLogs_Click(object sender, RoutedEventArgs e)
        {
            await LoadAuditLogsAsync();
        }

        private async void TxtSearchSwNo_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await LoadAuditLogsAsync();
            }
        }

        private async void CmbLogTriggerFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitialized)
            {
                await LoadAuditLogsAsync();
            }
        }

        private async void BtnSavePolicies_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("权限不足：修改全局状态机自动化策略需要系统管理员权限。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!int.TryParse(TxtZombieDays.Text.Trim(), out int zombieDays) || zombieDays < 7)
            {
                MessageBox.Show("请输入有效的失联判定天数（必须为 ≥7 的整数）！", "验证错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!int.TryParse(TxtProdAuditDays.Text.Trim(), out int prodAuditDays) || prodAuditDays < 30)
            {
                MessageBox.Show("请输入有效的生产隔离实物巡检周期（必须为 ≥30 的整数）！", "验证错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!int.TryParse(TxtMultiDeviceDays.Text.Trim(), out int multiDays) || multiDays < 15)
            {
                MessageBox.Show("请输入有效的一人多机留置判定天数（必须为 ≥15 的整数）！", "验证错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                _currentPolicy.ZombieDaysThreshold = zombieDays;
                _currentPolicy.EnableZombieSuggestion = ChkEnableZombieSuggestion.IsChecked == true;
                _currentPolicy.EnableZeroTouchActivation = ChkEnableZeroTouch.IsChecked == true;
                _currentPolicy.AutoAssignLoggedInUser = ChkAutoAssignUser.IsChecked == true;
                _currentPolicy.EnableRepairClosureSync = ChkEnableRepairSync.IsChecked == true;
                _currentPolicy.EnableRogueRetiredAlert = ChkEnableRogueAlert.IsChecked == true;
                _currentPolicy.ProdAuditCycleDays = prodAuditDays;
                _currentPolicy.EnableInventoryTelemetrySync = ChkEnableInventoryTelemetry.IsChecked == true;
                _currentPolicy.MultiDeviceRetentionDays = multiDays;
                _currentPolicy.EnableMultiDeviceAudit = ChkEnableMultiDeviceAudit.IsChecked == true;

                bool ok = await _engine.Repository.SavePolicyAsync(
                    _currentPolicy, CurrentUser.RealName ?? CurrentUser.Username ?? "系统");
                if (ok)
                {
                    MessageBox.Show("有限状态机自动化治理策略已成功保存并立即生效！", "策略保存成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    await RefreshAllAsync();
                }
                else
                {
                    MessageBox.Show("策略保存失败，请检查数据库连接！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusGovernanceWorkbenchWindow.BtnSavePolicies_Click", ex);
                MessageBox.Show("保存治理策略失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExportAuditLogs_Click(object sender, RoutedEventArgs e)
        {
            if (_auditLogs.Count == 0)
            {
                MessageBox.Show("当前无状态审计流水记录可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"资产状态全生命周期审计流水_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };

            if (sfd.ShowDialog() != true) return;

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("流水ID,资产编号,原状态,新状态,触发源,判定原因与依据,置信度,操作人/引擎,记录时间");
                foreach (var log in _auditLogs)
                {
                    sb.AppendLine(string.Join(",",
                        log.LogId,
                        CsvUtils.Escape(log.SwNo),
                        CsvUtils.Escape(log.OldStatus),
                        CsvUtils.Escape(log.NewStatus),
                        CsvUtils.Escape(log.TriggerType),
                        CsvUtils.Escape(log.Reason),
                        $"{log.Confidence}%",
                        CsvUtils.Escape(log.Operator),
                        log.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss")));
                }

                File.WriteAllText(sfd.FileName, sb.ToString(), CsvUtils.Utf8Bom);
                MessageBox.Show($"成功导出 {_auditLogs.Count} 条状态审计流水至:\n{sfd.FileName}", "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #region 三段式失联阶梯降级治理与 TCO 置换预测扩展

        private async Task LoadDormancyAsync(List<Asset>? preloadedAssets = null)
        {
            try
            {
                var assets = preloadedAssets ?? await _assetRepository.GetAllAssetsForReportAsync();
                var items = _engine.EvaluateGraduatedDormancy(assets);
                _dormancyItems.Clear();
                foreach (var i in items)
                {
                    _dormancyItems.Add(i);
                }
            }
            catch { }
        }

        private async void BtnRefreshDormancy_Click(object sender, RoutedEventArgs e)
        {
            BtnRefreshDormancy.IsEnabled = false;
            try
            {
                await LoadDormancyAsync();
                MessageBox.Show($"阶梯评估扫描完成！当前共发现 {_dormancyItems.Count} 台超期失联终端进入治理阶梯。", "扫描完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally
            {
                BtnRefreshDormancy.IsEnabled = true;
            }
        }

        private async void BtnAutoFreezeTier3_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前只读账号不可执行保全冻结。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var tier3List = _dormancyItems.Where(x => x.Tier == 3).ToList();
            if (tier3List.Count == 0)
            {
                MessageBox.Show("当前无失联满 60 天的阶梯3设备需要保全冻结。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (MessageBox.Show($"确定要对失联满 60 天的 {tier3List.Count} 台高危设备批量执行【状态冻结并回收商业软件许可】吗？",
                "高危操作确认", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            BtnAutoFreezeTier3.IsEnabled = false;
            try
            {
                int count = 0;
                string op = CurrentUser.RealName ?? "IT管理员";
                foreach (var item in tier3List)
                {
                    if (await _engine.ApplyGraduatedGovernanceAsync(item.SwNo, 3, op))
                    {
                        count++;
                    }
                }

                MessageBox.Show($"已成功对 {count} 台超期失联设备执行保全冻结！", "治理生效", MessageBoxButton.OK, MessageBoxImage.Information);
                await RefreshAllAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusGovernanceWorkbenchWindow.BtnAutoFreezeTier3_Click", ex);
                MessageBox.Show("批量保全冻结失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnAutoFreezeTier3.IsEnabled = CurrentUser.CanEditAssets;
            }
        }

        private async void BtnExecuteDormancyTier_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前只读账号不可执行失联阶梯治理。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (sender is Button btn && btn.DataContext is GraduatedDormancyItem item)
            {
                try
                {
                    string op = CurrentUser.RealName ?? "IT管理员";
                    bool ok = await _engine.ApplyGraduatedGovernanceAsync(item.SwNo, item.Tier, op);
                    if (ok)
                    {
                        MessageBox.Show($"设备【{item.SwNo}】已按【{item.TierName}】执行治理动作与审计留痕！", "治理已记录", MessageBoxButton.OK, MessageBoxImage.Information);
                        await RefreshAllAsync();
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Error("AssetStatusGovernanceWorkbenchWindow.BtnExecuteDormancyTier_Click", ex);
                    MessageBox.Show("执行失联治理动作失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async Task LoadForecastAsync(List<Asset>? preloadedAssets = null)
        {
            try
            {
                var assets = preloadedAssets ?? await _assetRepository.GetAllAssetsForReportAsync();
                var summary = AssetTcoRefreshForecastingService.Instance.EvaluateRefreshForecast(assets);
                _lastForecastSummary = summary;

                TxtForecastTotal.Text = $"{summary.TotalEvaluated} 台";
                TxtForecastUrgent.Text = $"{summary.UrgentCount} 台";
                TxtForecastRecommended.Text = $"{summary.RecommendedCount} 台";
                TxtForecastAvgAge.Text = $"{summary.AverageAgeYears} 年";
                TxtForecastBudget.Text = $"¥{summary.TotalEstimatedBudget:N0}";

                _forecastItems.Clear();
                foreach (var r in summary.Results)
                {
                    _forecastItems.Add(r);
                }
            }
            catch { }
        }

        private async void BtnRunForecast_Click(object sender, RoutedEventArgs e)
        {
            BtnRunForecast.IsEnabled = false;
            try
            {
                await LoadForecastAsync();
                MessageBox.Show($"硬件置换与 TCO 预算推演完成！共推演出 {_lastForecastSummary?.UrgentCount ?? 0} 台急需置换设备，建议年度预算 ¥{_lastForecastSummary?.TotalEstimatedBudget ?? 0:N0}。", "推演就绪", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally
            {
                BtnRunForecast.IsEnabled = true;
            }
        }

        private void BtnExportBudgetExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_lastForecastSummary == null || _lastForecastSummary.Results.Count == 0)
            {
                MessageBox.Show("当前无置换预算数据，请先点击【重新预测】！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx",
                FileName = $"企业IT硬件换新与TCO预算白皮书_{DateTime.Now:yyyyMMdd}.xlsx"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    AssetTcoRefreshForecastingService.Instance.ExportForecastToExcel(_lastForecastSummary, sfd.FileName);
                    MessageBox.Show("预算白皮书导出成功！已保存在：\n" + sfd.FileName, "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        #endregion

        #region 自动识别与多源遥测自愈 (Autonomous AI & Self-Healing)

        private async void BtnRunNightlyCycle_Click(object sender, RoutedEventArgs e)
        {
            BtnRunNightlyCycle.IsEnabled = false;
            TxtStatusBar.Text = "正在执行 24x7 夜间无人值守全自动巡航自治闭环...";
            try
            {
                string op = CurrentUser.RealName ?? "系统管理员";
                var report = await _engine.RunAutonomousNightlyCycleAsync(op);

                await RefreshAllAsync();

                MessageBox.Show(
                    $"【24x7 夜间无人值守全自动巡航自治早报】\n\n" +
                    $"• 巡检资产总数: {report.TotalAssets} 台\n" +
                    $"• 发现人机脱节: {report.OwnerMismatchCount} 台 (公共终端豁免: {report.OwnerExemptPublicCount} 台)\n" +
                    $"• 黄金基线私拆异动: {report.TamperCriticalCount} 台 (合规硬件升级: {report.LegitimateUpgradeCount} 台)\n" +
                    $"• 终端平均健康度: {report.HealthAverageScore:F1} 分 (高危濒危: {report.CriticalHealthCount} 台)\n" +
                    $"• 自动派发主动维保工单: {report.PreventiveWorkOrdersDispatched} 份 (已自动联动耗材备件)\n" +
                    $"• 商业软件许可回收: 已回收 {report.LicenseReclaimedSeats} 席 (冷静期: {report.LicenseGracePeriodSeats} 席, 休假豁免: {report.LicenseExemptSeats} 席)\n" +
                    $"• 预计年化节省订阅成本: ¥{report.AnnualSavingsEstimated:N0} / 年\n" +
                    $"• 耗时: {report.ExecutionDuration.TotalMilliseconds:N0} ms\n\n" +
                    $"自治巡航全部自愈完毕并已记入全生命周期审计流水！",
                    "夜间自治巡航报告",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("夜间巡检异常: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnRunNightlyCycle.IsEnabled = true;
                TxtStatusBar.Text = "就绪";
            }
        }

        private async Task LoadOwnerDetectionAsync(List<Asset>? preloadedAssets = null)
        {
            try
            {
                var assets = preloadedAssets ?? await _assetRepository.GetAllAssetsForReportAsync();
                var results = AutonomousOwnerDetectionService.Instance.EvaluateAllAssets(assets);
                _ownerDetectionItems.Clear();
                foreach (var r in results)
                {
                    _ownerDetectionItems.Add(r);
                }
                int mismatch = results.Count(x => x.IsMismatch);
                int exempt = results.Count(x => x.IsExemptFromHandover);
                TxtOwnerSummary.Text = $"共评估 {results.Count} 台 · 检出脱节 {mismatch} 台 · 公共豁免 {exempt} 台";
            }
            catch { }
        }

        private async void BtnRunOwnerDetection_Click(object sender, RoutedEventArgs e)
        {
            BtnRunOwnerDetection.IsEnabled = false;
            try
            {
                await LoadOwnerDetectionAsync();
                int mismatch = _ownerDetectionItems.Count(x => x.IsMismatch);
                int exempt = _ownerDetectionItems.Count(x => x.IsExemptFromHandover);
                MessageBox.Show($"人机自动识别完成！共评估 {_ownerDetectionItems.Count} 台终端，检出 {mismatch} 台存在实际使用人与登记人脱节，{exempt} 台公共终端已启用防震荡保护豁免过户。", "识别完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally
            {
                BtnRunOwnerDetection.IsEnabled = true;
            }
        }

        private async void BtnApplySilentHandover_Click(object sender, RoutedEventArgs e)
        {
            var mismatchList = _ownerDetectionItems.Where(x => x.IsMismatch && !x.IsExemptFromHandover && !string.IsNullOrWhiteSpace(x.DetectedOwner)).ToList();
            if (mismatchList.Count == 0)
            {
                MessageBox.Show("当前无脱节的人机资产需要过户（公共共享终端已受豁免保护）！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"确定要对检出的 {mismatchList.Count} 台人机脱节终端批量执行【静默自动过户】吗？\n\n系统将自动更新台账领用人与部门，并记入全生命周期状态审计流水。",
                "确认自动过户",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            BtnApplySilentHandover.IsEnabled = false;
            try
            {
                int count = 0;
                string op = CurrentUser.RealName ?? "智能人机自动识别引擎";
                foreach (var item in mismatchList)
                {
                    if (await AutonomousOwnerDetectionService.Instance.ApplySilentHandoverAsync(item.SwNo, item.DetectedOwner, item.DetectedDept, op))
                    {
                        count++;
                    }
                }

                MessageBox.Show($"成功为 {count} 台终端办理静默自动过户并同步部门！", "过户成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await RefreshAllAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusGovernanceWorkbenchWindow.BtnApplySilentHandover_Click", ex);
                MessageBox.Show("静默过户失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnApplySilentHandover.IsEnabled = CurrentUser.CanEditAssets;
            }
        }

        private void BtnExportOwnerReport_Click(object sender, RoutedEventArgs e)
        {
            if (_ownerDetectionItems.Count == 0)
            {
                MessageBox.Show("当前无评估数据，请先执行【人机识别】！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"终端领用人无感识别与过户审计报告_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    AutonomousOwnerDetectionService.Instance.ExportDetectionReport(_ownerDetectionItems.ToList(), sfd.FileName);
                    MessageBox.Show("人机识别清册导出成功！已保存在：\n" + sfd.FileName, "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async Task LoadTamperDetectionAsync(List<Asset>? preloadedAssets = null)
        {
            try
            {
                var assets = preloadedAssets ?? await _assetRepository.GetAllAssetsForReportAsync();
                var results = GoldenBaselineTamperDetectionService.Instance.BulkEvaluateTamper(assets);
                _tamperDetectionItems.Clear();
                foreach (var r in results)
                {
                    _tamperDetectionItems.Add(r);
                }
                int tampered = results.Count(x => x.IsTampered);
                int upgraded = results.Count(x => x.Severity == "合规升级");
                TxtTamperSummary.Text = $"共比对 {results.Count} 台 · 私拆异动 {tampered} 台 · 合规升级 {upgraded} 台";
            }
            catch { }
        }

        private async void BtnRunTamperCheck_Click(object sender, RoutedEventArgs e)
        {
            BtnRunTamperCheck.IsEnabled = false;
            try
            {
                await LoadTamperDetectionAsync();
                int tampered = _tamperDetectionItems.Count(x => x.IsTampered);
                int upgraded = _tamperDetectionItems.Count(x => x.Severity == "合规升级");
                MessageBox.Show($"黄金基线防私拆巡检完成！共排查 {_tamperDetectionItems.Count} 台设备，截获 {tampered} 台存在内存缩水或SSD偷换，发现 {upgraded} 台合规升级扩容。", "巡检完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally
            {
                BtnRunTamperCheck.IsEnabled = true;
            }
        }

        private async void BtnResetBaseline_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前只读账号不可重置黄金基线。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var selected = DgvTamperDetection.SelectedItem as TamperDetectionResult;
            if (selected == null)
            {
                MessageBox.Show("请先在表格中选中一台需要重置黄金基线的设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"确定要将设备【{selected.SwNo}】当前的实测硬件：\n【{selected.CurrentSpecs}】\n确认为新的合法【黄金基线】吗？\n\n基线重置后，该设备将恢复正常合规在用状态，并解除配置异动锁定。",
                "确认重置黄金基线",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                string op = CurrentUser.RealName ?? "系统管理员";
                bool ok = await GoldenBaselineTamperDetectionService.Instance.ResetBaselineFromCurrentHardwareAsync(selected.SwNo, op, "管理员手动确认新基线");
                if (ok)
                {
                    MessageBox.Show($"设备【{selected.SwNo}】黄金基线已成功重置！已解除状态锁定。", "基线更新成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    await RefreshAllAsync();
                }
                else
                {
                    MessageBox.Show("基线重置失败！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusGovernanceWorkbenchWindow.BtnResetBaseline_Click", ex);
                MessageBox.Show("重置黄金基线失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnLockTamper_Click(object sender, RoutedEventArgs e)
        {
            var tamperedList = _tamperDetectionItems.Where(x => x.IsTampered).ToList();
            if (tamperedList.Count == 0)
            {
                MessageBox.Show("当前无私拆异动设备需要锁死。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"确定要将检出私拆/缩水的 {tamperedList.Count} 台终端状态紧急变更为【配置异动】并执行安全锁死吗？\n\n该操作将记入最高级安全审计流水，直至桌面运维现场核查完毕。",
                "高危安全锁定确认",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;

            BtnLockTamper.IsEnabled = false;
            try
            {
                int count = 0;
                string op = CurrentUser.RealName ?? "基线防盗感知引擎";
                foreach (var item in tamperedList)
                {
                    if (await GoldenBaselineTamperDetectionService.Instance.LockTamperedAssetAsync(item.SwNo, item.TamperEvidence, op))
                    {
                        count++;
                    }
                }

                MessageBox.Show($"成功对 {count} 台硬件异动终端执行【配置异动】安全锁死！", "锁定生效", MessageBoxButton.OK, MessageBoxImage.Information);
                await RefreshAllAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusGovernanceWorkbenchWindow.BtnLockTamper_Click", ex);
                MessageBox.Show("安全锁定失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnLockTamper.IsEnabled = CurrentUser.CanEditAssets;
            }
        }

        private void BtnExportTamperReport_Click(object sender, RoutedEventArgs e)
        {
            if (_tamperDetectionItems.Count == 0)
            {
                MessageBox.Show("当前无基线比对数据，请先执行【基线对比】！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"企业IT硬件黄金基线防私拆巡检清册_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    GoldenBaselineTamperDetectionService.Instance.ExportTamperReport(_tamperDetectionItems.ToList(), sfd.FileName);
                    MessageBox.Show("基线防私拆报告导出成功！已保存在：\n" + sfd.FileName, "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async Task LoadHealthScoreAsync(List<Asset>? preloadedAssets = null)
        {
            try
            {
                var assets = preloadedAssets ?? await _assetRepository.GetAllAssetsForReportAsync();
                var summary = AssetHealthScoringService.Instance.BulkEvaluateHealth(assets);
                _lastHealthSummary = summary;

                TxtHealthTotal.Text = $"{summary.TotalEvaluated} 台";
                TxtHealthAvgScore.Text = $"{summary.AverageScore:F1} 分";
                TxtHealthGood.Text = $"{summary.HealthyCount} 台";
                TxtHealthWarning.Text = $"{summary.SubHealthCount} 台";
                TxtHealthCritical.Text = $"{summary.CriticalRiskCount} 台";

                _healthScoringItems.Clear();
                foreach (var r in summary.Results)
                {
                    _healthScoringItems.Add(r);
                }
            }
            catch { }
        }

        private async void BtnRunHealthScore_Click(object sender, RoutedEventArgs e)
        {
            BtnRunHealthScore.IsEnabled = false;
            try
            {
                await LoadHealthScoreAsync();
                MessageBox.Show($"终端全维健康评分完成！全网平均分: {_lastHealthSummary?.AverageScore ?? 0:F1} 分，检出亚健康 {_lastHealthSummary?.SubHealthCount ?? 0} 台、高危濒危 {_lastHealthSummary?.CriticalRiskCount ?? 0} 台。", "评测就绪", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally
            {
                BtnRunHealthScore.IsEnabled = true;
            }
        }

        private async void BtnDispatchHealthWorkOrders_Click(object sender, RoutedEventArgs e)
        {
            var criticals = _healthScoringItems.Where(x => x.HealthScore < 70 || x.HealthGrade.Contains("C") || x.HealthGrade.Contains("B")).ToList();
            if (criticals.Count == 0)
            {
                MessageBox.Show("当前无亚健康或高危濒危设备需要派发预防性维保工单！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"系统共检出 {criticals.Count} 台存在硬件衰退与故障风险的设备。\n\n确定要批量派发 ITSM 《预防性硬件维保工单》并自动联动耗材库预占备件吗？",
                "确认故障派单",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            BtnDispatchHealthWorkOrders.IsEnabled = false;
            try
            {
                string op = CurrentUser.RealName ?? "健康前置预测引擎";
                int count = await AssetHealthScoringService.Instance.BatchDispatchPreventiveWorkOrdersAsync(criticals, op);
                MessageBox.Show($"已成功派发 {count} 份预防性维保工单！已核查可用备件库存并写入工单处置建议。", "派单成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await RefreshAllAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusGovernanceWorkbenchWindow.BtnDispatchHealthWorkOrders_Click", ex);
                MessageBox.Show("派发维保工单失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnDispatchHealthWorkOrders.IsEnabled = CurrentUser.CanEditAssets;
            }
        }

        private void BtnExportHealthReport_Click(object sender, RoutedEventArgs e)
        {
            if (_healthScoringItems.Count == 0)
            {
                MessageBox.Show("当前无健康评分数据，请先执行【健康评测】！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"终端全维健康评分与故障预测报告_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    bool ok = AssetHealthScoringService.Instance.ExportHealthReport(_healthScoringItems.ToList(), sfd.FileName);
                    if (ok)
                    {
                        MessageBox.Show("健康度预测报告导出成功！已保存在：\n" + sfd.FileName, "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        MessageBox.Show("导出文件写入失败！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async Task LoadLicenseReclaimAsync(List<Asset>? preloadedAssets = null)
        {
            try
            {
                var assets = preloadedAssets ?? await _assetRepository.GetAllAssetsForReportAsync();
                var summary = SoftwareLicenseAutoReclaimService.Instance.EvaluateIdleLicenseReclaims(assets);
                _lastLicenseSummary = summary;

                TxtLicenseIdleTotal.Text = $"{summary.TotalIdleDevices} 台";
                TxtLicenseSeats.Text = $"{summary.TotalReclaimedSeats} 席";
                TxtLicenseGraceSeats.Text = $"{summary.TotalGracePeriodSeats} 席";
                TxtLicenseExemptSeats.Text = $"{summary.TotalExemptSeats} 席";
                TxtLicenseSavings.Text = $"¥{summary.TotalAnnualSavings:N0} / 年";

                _licenseReclaimItems.Clear();
                foreach (var item in summary.Items)
                {
                    _licenseReclaimItems.Add(item);
                }
            }
            catch { }
        }

        private async void BtnEvaluateLicenseReclaim_Click(object sender, RoutedEventArgs e)
        {
            BtnEvaluateLicenseReclaim.IsEnabled = false;
            try
            {
                await LoadLicenseReclaimAsync();
                MessageBox.Show($"软件授权回收盘查完成！发现关联闲置/冻结终端 {_lastLicenseSummary?.TotalIdleDevices ?? 0} 台，已回收 {_lastLicenseSummary?.TotalReclaimedSeats ?? 0} 席，冷静期待释放 {_lastLicenseSummary?.TotalGracePeriodSeats ?? 0} 席，休假在册豁免 {_lastLicenseSummary?.TotalExemptSeats ?? 0} 席，预计年化节约成本 ¥{_lastLicenseSummary?.TotalAnnualSavings ?? 0:N0}。", "盘查完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally
            {
                BtnEvaluateLicenseReclaim.IsEnabled = true;
            }
        }

        private async void BtnToggleLeaveExempt_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前只读账号不可调整休假豁免。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var selected = DgvLicenseReclaim.SelectedItem as LicenseReclaimItem;
            if (selected == null)
            {
                MessageBox.Show("请先在列表中选中需要设置/解除休假豁免保护的设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                bool newExempt = !selected.IsOnLeaveExempt;
                string op = CurrentUser.RealName ?? "系统管理员";
                bool ok = await SoftwareLicenseAutoReclaimService.Instance.SetLeaveExemptionAsync(selected.SwNo, newExempt, op);
                if (ok)
                {
                    MessageBox.Show($"设备【{selected.SwNo}】已{(newExempt ? "开启" : "解除")} HR 休假许可豁免保护！", "操作成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadLicenseReclaimAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusGovernanceWorkbenchWindow.BtnToggleLeaveExempt_Click", ex);
                MessageBox.Show("切换休假豁免状态失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnExecuteLicenseReclaim_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前只读账号不可执行软件许可回收。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var pendingItems = _licenseReclaimItems.Where(x => x.ReclaimStatus.Contains("待释放") && !x.IsOnLeaveExempt).ToList();
            if (pendingItems.Count == 0)
            {
                MessageBox.Show("当前无待释放的软件许可席位（处于休假豁免保护的设备已被自动保护）！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"确定要批量回收这 {pendingItems.Count} 个闲置设备的商业软件许可吗？\n\n系统将调用云端 API 解绑账号并释放席位至企业可用许可池。",
                "确认回收许可",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            BtnExecuteLicenseReclaim.IsEnabled = false;
            try
            {
                int count = 0;
                string op = CurrentUser.RealName ?? "软件许可自动回收引擎";
                foreach (var item in pendingItems)
                {
                    if (await SoftwareLicenseAutoReclaimService.Instance.ExecuteAutoReclaimAsync(item.SwNo, item.LicenseType, op))
                    {
                        item.ReclaimStatus = "已自动回收";
                        count++;
                    }
                }

                MessageBox.Show($"成功解绑并回收 {count} 个商业软件许可证席位！", "回收成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadLicenseReclaimAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetStatusGovernanceWorkbenchWindow.BtnExecuteLicenseReclaim_Click", ex);
                MessageBox.Show("批量回收软件许可失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnExecuteLicenseReclaim.IsEnabled = CurrentUser.CanEditAssets;
            }
        }

        private void BtnExportLicenseReport_Click(object sender, RoutedEventArgs e)
        {
            if (_lastLicenseSummary == null || _lastLicenseSummary.Items.Count == 0)
            {
                MessageBox.Show("当前无软件许可回收数据，请先执行【许可盘查】！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"状态联动软件许可回收与成本节约报表_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    SoftwareLicenseAutoReclaimService.Instance.ExportReclaimReport(_lastLicenseSummary, sfd.FileName);
                    MessageBox.Show("软件许可回收报表导出成功！已保存在：\n" + sfd.FileName, "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        #endregion
    }
}
