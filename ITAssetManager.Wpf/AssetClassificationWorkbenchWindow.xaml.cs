using ITAssetManager.Wpf.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    public partial class AssetClassificationWorkbenchWindow : Window
    {
        private readonly ClassificationRepository _repo = new();
        private readonly AssetRepository _assetRepo = new();

        private List<ClassificationRule> _rules = new();
        private List<SubnetZoneRule> _subnets = new();
        private ClassificationDryRunResult? _dryRunResult;

        public AssetClassificationWorkbenchWindow()
        {
            InitializeComponent();
            Utils.GridLayoutStore.Register(this);
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            ApplyRolePermissions();
            try
            {
                await _repo.EnsureClassificationSchemaAsync();
                await LoadRulesAndSubnetsAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetClassificationWorkbenchWindow.Window_Loaded", ex);
                TxtStatus.Text = "初始化失败: " + ex.Message;
            }
        }

        private void ApplyRolePermissions()
        {
            bool isAdmin = CurrentUser.IsAdmin;
            BtnAddRule.IsEnabled = isAdmin;
            BtnAddSubnet.IsEnabled = isAdmin;
            BtnApplyBatch.IsEnabled = CurrentUser.CanEditAssets && (_dryRunResult?.ChangedCount > 0);
        }

        private async Task LoadRulesAndSubnetsAsync()
        {
            try
            {
                TxtStatus.Text = "正在加载分类规则库与 IPAM 网段规划...";
                _rules = await _repo.GetAllRulesAsync();
                _subnets = await _repo.GetAllSubnetRulesAsync();

                DgvRules.ItemsSource = null;
                DgvRules.ItemsSource = _rules;

                DgvSubnets.ItemsSource = null;
                DgvSubnets.ItemsSource = _subnets;

                TxtKpiActiveRules.Text = _rules.Count(r => r.IsEnabled).ToString();
                TxtKpiSubnetZones.Text = _subnets.Count(s => s.IsEnabled).ToString();

                var assets = await _assetRepo.GetFilteredAssetListAsync("", "", "", "", showRetired: false, searchKey: "", onlySuspicious: false);
                TxtKpiTotalAssets.Text = assets.Count.ToString();
                TxtKpiVirtualCount.Text = assets.Count(a => a.IsVirtual || a.Model.Contains("Virtual") || a.Brand.Contains("VMware")).ToString();
                TxtKpiIndustrialCount.Text = assets.Count(a => a.DeviceType.Contains("工控") || a.IsAirGapped).ToString();

                TxtStatus.Text = $"已装载 {_rules.Count} 条分类规则，{_subnets.Count} 个 IPAM 网段安全区域。评估基准资产 {assets.Count} 台。";
            }
            catch (Exception ex)
            {
                TxtStatus.Text = "加载失败: " + ex.Message;
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadRulesAndSubnetsAsync();
        }

        private void BtnAddRule_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("权限不足：新增分类规则需要系统管理员权限。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var win = new ClassificationRuleEditWindow();
            if (win.ShowDialogCentered() == true)
            {
                _ = LoadRulesAndSubnetsAsync();
            }
        }

        private void BtnEditRule_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("权限不足：编辑分类规则需要系统管理员权限。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (sender is Button btn && btn.DataContext is ClassificationRule rule)
            {
                EditRule(rule);
            }
        }

        private void DgvRules_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (!CurrentUser.IsAdmin) return;
            if (DgvRules.SelectedItem is ClassificationRule rule)
            {
                EditRule(rule);
            }
        }

        private void EditRule(ClassificationRule rule)
        {
            var win = new ClassificationRuleEditWindow(rule);
            if (win.ShowDialogCentered() == true)
            {
                _ = LoadRulesAndSubnetsAsync();
            }
        }

        private async void BtnDeleteRule_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("权限不足：删除分类规则需要系统管理员权限。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (sender is Button btn && btn.DataContext is ClassificationRule rule)
            {
                var confirm = MessageBox.Show($"确定要删除规则【{rule.RuleName}】吗？", "删除确认", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm == MessageBoxResult.Yes)
                {
                    try
                    {
                        await _repo.DeleteRuleAsync(rule.RuleId);
                        await LoadRulesAndSubnetsAsync();
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Error("AssetClassificationWorkbenchWindow.BtnDeleteRule_Click", ex);
                        MessageBox.Show("删除分类规则失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private void BtnAddSubnet_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("权限不足：新增网段规划需要系统管理员权限。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var win = new SubnetZoneRuleEditWindow();
            if (win.ShowDialogCentered() == true)
            {
                _ = LoadRulesAndSubnetsAsync();
            }
        }

        private void BtnEditSubnet_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("权限不足：编辑网段规划需要系统管理员权限。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (sender is Button btn && btn.DataContext is SubnetZoneRule subnet)
            {
                EditSubnet(subnet);
            }
        }

        private void DgvSubnets_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (!CurrentUser.IsAdmin) return;
            if (DgvSubnets.SelectedItem is SubnetZoneRule subnet)
            {
                EditSubnet(subnet);
            }
        }

        private void EditSubnet(SubnetZoneRule subnet)
        {
            var win = new SubnetZoneRuleEditWindow(subnet);
            if (win.ShowDialogCentered() == true)
            {
                _ = LoadRulesAndSubnetsAsync();
            }
        }

        private async void BtnDeleteSubnet_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("权限不足：删除网段规划需要系统管理员权限。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (sender is Button btn && btn.DataContext is SubnetZoneRule subnet)
            {
                var confirm = MessageBox.Show($"确定要删除网段规则【{subnet.SubnetCidr} - {subnet.ZoneName}】吗？", "删除确认", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm == MessageBoxResult.Yes)
                {
                    try
                    {
                        await _repo.DeleteSubnetRuleAsync(subnet.SubnetId);
                        await LoadRulesAndSubnetsAsync();
                    }
                    catch (Exception ex)
                    {
                        AppLogger.Error("AssetClassificationWorkbenchWindow.BtnDeleteSubnet_Click", ex);
                        MessageBox.Show("删除网段规则失败：" + ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private async void BtnDryRun_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                TxtStatus.Text = "正在进行全网零风险试运行仿真 (Dry-Run)...";
                BtnDryRun.IsEnabled = false;

                _dryRunResult = await _repo.DryRunClassificationAsync(_rules, _subnets);

                TxtKpiTotalAssets.Text = _dryRunResult.TotalEvaluated.ToString();
                TxtKpiChangedCount.Text = _dryRunResult.ChangedCount.ToString();
                TxtKpiVirtualCount.Text = _dryRunResult.VirtualCount.ToString();
                TxtKpiIndustrialCount.Text = _dryRunResult.IndustrialCount.ToString();

                ApplySimulationFilter();

                TabSimulation.IsSelected = true;
                BtnApplyBatch.IsEnabled = CurrentUser.CanEditAssets && _dryRunResult.ChangedCount > 0;

                TxtStatus.Text = $"仿真试运行完成！评估 {_dryRunResult.TotalEvaluated} 台资产，其中 {_dryRunResult.ChangedCount} 台属性拟发生更新，{_dryRunResult.VirtualCount} 台虚机，{_dryRunResult.IndustrialCount} 台工控机。";
            }
            catch (Exception ex)
            {
                MessageBox.Show("仿真试运行出错: " + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                TxtStatus.Text = "仿真失败: " + ex.Message;
            }
            finally
            {
                BtnDryRun.IsEnabled = true;
            }
        }

        private void ChkOnlyShowChanges_Changed(object sender, RoutedEventArgs e)
        {
            ApplySimulationFilter();
        }

        private void ApplySimulationFilter()
        {
            if (_dryRunResult == null) return;
            bool onlyChanges = ChkOnlyShowChanges.IsChecked == true;

            var displayList = onlyChanges
                ? _dryRunResult.Changes.Where(c => c.HasChanged).ToList()
                : _dryRunResult.Changes;

            DgvSimulation.ItemsSource = null;
            DgvSimulation.ItemsSource = displayList;
        }

        private async void BtnApplyBatch_Click(object sender, RoutedEventArgs e)
        {
            if (_dryRunResult == null || _dryRunResult.ChangedCount == 0)
            {
                MessageBox.Show("当前没有需要更新的资产变动！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"【企业自动化分类执行确认】\n\n" +
                $"本次批量执行将对 {_dryRunResult.ChangedCount} 台资产应用最新的设备类型、网络模式与虚拟化属性。\n" +
                $"变更过程记录审计履历，确保企业合规。\n\n" +
                $"确定要正式写入数据库生效吗？",
                "确认批量应用",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                BtnApplyBatch.IsEnabled = false;
                TxtStatus.Text = "正在执行全网分类生效对账入库...";

                int updated = await _repo.ApplyClassificationBatchAsync(_dryRunResult.Changes, CurrentUser.RealName ?? "IT管理员");

                MessageBox.Show($"批量分类应用成功！已更新 {updated} 台资产台账。", "执行成功", MessageBoxButton.OK, MessageBoxImage.Information);

                await LoadRulesAndSubnetsAsync();
                _dryRunResult = null;
                DgvSimulation.ItemsSource = null;
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量应用失败: " + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnApplyBatch.IsEnabled = false;
            }
        }
    }
}
