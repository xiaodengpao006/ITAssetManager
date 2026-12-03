using System;
using System.Collections.Generic;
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
    public partial class AssetAnomalyReportWindow : Window
    {
        private readonly AssetRepository _repo = new();
        private List<AssetAnomalyItem> _allAnomalies = new();
        private bool _isInitialized;

        public AssetAnomalyReportWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            Loaded += async (_, _) =>
            {
                if (btnReturnSelected != null) btnReturnSelected.IsEnabled = CurrentUser.CanEditAssets;
                _isInitialized = true;
                await LoadDataAsync();
            };
        }

        private async Task LoadDataAsync()
        {
            try
            {
                lblStatus.Text = "正在扫描全网资产运行异常与合规隐患...";
                _allAnomalies = await _repo.GetAssetAnomaliesAsync();

                UpdateKpis();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载异常排查数据失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                lblStatus.Text = "加载失败";
            }
        }

        private void UpdateKpis()
        {
            int total = _allAnomalies.Count;
            int zombie = _allAnomalies.Count(x => x.AnomalyCategory == "长久离线/疑似闲置");
            int noOwner = _allAnomalies.Count(x => x.AnomalyCategory == "无责任人悬空");
            int warranty = _allAnomalies.Count(x => x.AnomalyCategory == "维保临期预警");
            int underpowered = _allAnomalies.Count(x => x.AnomalyCategory == "低配卡顿在用机" || x.AnomalyCategory == "超期服役 (>=5年)");

            lblTotalAnomalies.Text = $"{total} 项";
            lblZombieCount.Text = $"{zombie} 台";
            lblNoOwnerCount.Text = $"{noOwner} 台";
            lblWarrantyExpiringCount.Text = $"{warranty} 台";
            lblUnderpoweredCount.Text = $"{underpowered} 台";
        }

        private void ApplyFilter()
        {
            var query = _allAnomalies.AsEnumerable();

            string cat = (cboCategoryFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "全部异常隐患";
            if (cat != "全部异常隐患")
            {
                query = query.Where(x => x.AnomalyCategory == cat);
            }

            string level = (cboLevelFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "全部等级";
            if (level != "全部等级")
            {
                query = query.Where(x => x.RiskLevel == level);
            }

            string kw = txtSearch.Text.Trim();
            if (!string.IsNullOrEmpty(kw))
            {
                query = query.Where(x =>
                    x.SwNo.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    x.HostName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    x.OwnerName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    x.Department.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    x.Model.Contains(kw, StringComparison.OrdinalIgnoreCase));
            }

            var list = query.ToList();
            dgvAnomalies.ItemsSource = list;
            lblStatus.Text = $"当前显示 {list.Count} 条隐患（全网共检出 {_allAnomalies.Count} 条）";
        }

        private void CboCategoryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitialized) ApplyFilter();
        }

        private void KpiFilter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is string cat)
            {
                for (int i = 0; i < cboCategoryFilter.Items.Count; i++)
                {
                    if (cboCategoryFilter.Items[i] is ComboBoxItem item &&
                        string.Equals(item.Content?.ToString(), cat, StringComparison.OrdinalIgnoreCase))
                    {
                        cboCategoryFilter.SelectedIndex = i;
                        return;
                    }
                }
                cboCategoryFilter.SelectedIndex = 0;
            }
        }

        private void CboLevelFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitialized) ApplyFilter();
        }

        private void BtnSearch_Click(object sender, RoutedEventArgs e)
        {
            ApplyFilter();
        }

        private void TxtSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) ApplyFilter();
        }

        private void TxtSearch_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (_isInitialized) ApplyFilter();
        }

        private async void BtnReturnSelected_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前角色无权执行批量退库。", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var selected = dgvAnomalies.SelectedItems.Cast<AssetAnomalyItem>().ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请先在表格中勾选需要退库的离线或异常设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"确认将选中的 {selected.Count} 台异常设备一键退库为【闲置备用】吗？\n" +
                $"系统将自动清空使用人并记入审计日志，方便后续重新调拨盘活。",
                "批量退库确认",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                var swNos = selected.Select(x => x.SwNo).ToList();
                int ret = await _repo.BatchReturnAssetsAsync(swNos, CurrentUser.RealName ?? "IT管理员", "异常风险排查集中退库");
                MessageBox.Show($"已成功将 {ret} 台设备办理退库为闲置！", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadDataAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量退库失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            var list = dgvAnomalies.ItemsSource as List<AssetAnomalyItem>;
            if (list == null || list.Count == 0)
            {
                MessageBox.Show("当前列表暂无数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog sfd = new()
            {
                Filter = "CSV 表格文件 (*.csv)|*.csv",
                FileName = $"资产运行风险与异常预警排查表_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() != true) return;

            try
            {
                StringBuilder sb = new();
                sb.AppendLine("风险等级,异常类别,资产编号,主机名,使用人,部门,厂区,设备类型,品牌型号,配置概要,风险成因,建议处置措施");
                foreach (var a in list)
                {
                    sb.AppendLine(string.Join(",",
                        CsvUtils.Escape(a.RiskLevel),
                        CsvUtils.Escape(a.AnomalyCategory),
                        CsvUtils.Escape(a.SwNo),
                        CsvUtils.Escape(a.HostName),
                        CsvUtils.Escape(a.OwnerName),
                        CsvUtils.Escape(a.Department),
                        CsvUtils.Escape(a.Site),
                        CsvUtils.Escape(a.DeviceType),
                        CsvUtils.Escape(a.Model),
                        CsvUtils.Escape(a.HardwareSpec),
                        CsvUtils.Escape(a.RiskDescription),
                        CsvUtils.Escape(a.SuggestedAction)
                    ));
                }

                File.WriteAllText(sfd.FileName, sb.ToString(), CsvUtils.Utf8Bom);
                MessageBox.Show("异常排查表导出成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
