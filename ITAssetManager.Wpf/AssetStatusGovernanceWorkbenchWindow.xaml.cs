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
        private readonly ObservableCollection<StatusRecommendationItem> _recommendations = new();
        private readonly ObservableCollection<StatusAuditLogItem> _auditLogs = new();
        private AssetStatusPolicy _currentPolicy = new();

        public AssetStatusGovernanceWorkbenchWindow()
        {
            InitializeComponent();
            Utils.GridLayoutStore.Register(this);
            DgvRecommendations.ItemsSource = _recommendations;
            DgvAuditLogs.ItemsSource = _auditLogs;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await RefreshAllAsync();
        }

        private async Task RefreshAllAsync()
        {
            TxtStatusBar.Text = "正在初始化状态自动化引擎与刷新指标...";
            try
            {
                await _engine.EnsureInitializedAsync();
                await Task.WhenAll(
                    LoadKpiAsync(),
                    LoadRecommendationsAsync(),
                    LoadPoliciesAsync(),
                    LoadAuditLogsAsync());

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
            if (sender is Button btn && btn.Tag is int id)
            {
                string op = CurrentUser.RealName ?? "系统管理员";
                bool ok = await _engine.Repository.ApproveRecommendationAsync(id, op);
                if (ok)
                {
                    await RefreshAllAsync();
                }
            }
        }

        private async void BtnSingleDismiss_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int id)
            {
                string op = CurrentUser.RealName ?? "系统管理员";
                bool ok = await _engine.Repository.DismissRecommendationAsync(id, op, "管理员单项驳回");
                if (ok)
                {
                    await RefreshAllAsync();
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
            if (IsLoaded)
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
            if (IsLoaded)
            {
                await LoadAuditLogsAsync();
            }
        }

        private async void BtnSavePolicies_Click(object sender, RoutedEventArgs e)
        {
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

                File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
                MessageBox.Show($"成功导出 {_auditLogs.Count} 条状态审计流水至:\n{sfd.FileName}", "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
