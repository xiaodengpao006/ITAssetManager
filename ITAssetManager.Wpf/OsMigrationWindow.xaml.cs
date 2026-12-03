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
    public partial class OsMigrationWindow : Window
    {
        private readonly AssetRepository _repo = new();
        private List<Asset> _allAssets = new();
        private bool _isInitialized;

        public OsMigrationWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            Loaded += async (_, _) =>
            {
                _isInitialized = true;
                await LoadDataAsync();
            };
        }

        private async Task LoadDataAsync()
        {
            try
            {
                lblStatus.Text = "正在加载全网终端资产与配置数据...";
                var list = await _repo.GetAllAssetsForReportAsync();

                // 筛选出 PC、笔记本、工作站终端（排除网络设备与打印机）
                _allAssets = list.Where(a => !AssetDeviceTypes.NetworkTypes.Contains(a.DeviceType) &&
                                            (a.Status == null || !a.Status.Contains("报废"))).ToList();

                UpdateKpis();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载评估数据失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                lblStatus.Text = "加载失败";
            }
        }

        private void UpdateKpis()
        {
            int total = _allAssets.Count;
            int win11 = _allAssets.Count(a => a.IsWin11);
            int win10Upgrade = _allAssets.Count(a => a.IsWin10 && a.IsHardwareWin11Compatible);
            int incompatible = _allAssets.Count(a => (a.IsWin10 && !a.IsHardwareWin11Compatible) || a.IsLegacyOs);
            int legacy = _allAssets.Count(a => a.IsLegacyOs);

            lblTotalCount.Text = total.ToString();
            lblWin11Count.Text = win11.ToString();
            lblWin11Rate.Text = total > 0 ? $"占比 {(double)win11 / total * 100:F1}%" : "占比 0%";

            lblWin10UpgradeCount.Text = win10Upgrade.ToString();
            lblIncompatibleCount.Text = incompatible.ToString();
            lblLegacyCount.Text = legacy.ToString();

            // 测算需换新预算：不兼容台数 × ¥4,500
            decimal budget = incompatible * 4500m;
            lblEstimatedBudget.Text = $"¥ {budget:N0}";
        }

        private void ApplyFilter()
        {
            var query = _allAssets.AsEnumerable();

            string filterStatus = (cboStatusFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "全部终端";
            if (filterStatus != "全部终端")
            {
                query = query.Where(a => a.Win11CompatibilityStatus == filterStatus);
            }

            string kw = txtSearch.Text.Trim();
            if (!string.IsNullOrEmpty(kw))
            {
                query = query.Where(a =>
                    (a.SwNo != null && a.SwNo.Contains(kw, StringComparison.OrdinalIgnoreCase)) ||
                    (a.OwnerName != null && a.OwnerName.Contains(kw, StringComparison.OrdinalIgnoreCase)) ||
                    (a.Department != null && a.Department.Contains(kw, StringComparison.OrdinalIgnoreCase)) ||
                    (a.HostName != null && a.HostName.Contains(kw, StringComparison.OrdinalIgnoreCase)) ||
                    (a.Processor != null && a.Processor.Contains(kw, StringComparison.OrdinalIgnoreCase)));
            }

            var result = query.ToList();
            dgvReport.ItemsSource = result;
            lblStatus.Text = $"当前显示 {result.Count} 台终端（共 {_allAssets.Count} 台）";
        }

        private void CboStatusFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitialized) ApplyFilter();
        }

        private void KpiFilter_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.Tag is string filterVal)
            {
                for (int i = 0; i < cboStatusFilter.Items.Count; i++)
                {
                    if (cboStatusFilter.Items[i] is ComboBoxItem item &&
                        string.Equals(item.Content?.ToString(), filterVal, StringComparison.OrdinalIgnoreCase))
                    {
                        cboStatusFilter.SelectedIndex = i;
                        return;
                    }
                }
                cboStatusFilter.SelectedIndex = 0;
            }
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

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            var list = dgvReport.ItemsSource as List<Asset>;
            if (list == null || list.Count == 0)
            {
                MessageBox.Show("当前列表无数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog sfd = new()
            {
                Filter = "CSV 表格文件 (*.csv)|*.csv",
                FileName = $"Windows10_11升级与硬件置换测算明细_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() != true) return;

            try
            {
                StringBuilder sb = new();
                sb.AppendLine("资产编号,使用人,使用部门,厂区,主机名,操作系统,处理器,内存,购买日期,服役年限,评估状态,建议处置方案");
                foreach (var a in list)
                {
                    sb.AppendLine(string.Join(",",
                        CsvUtils.Escape(a.SwNo),
                        CsvUtils.Escape(a.OwnerName),
                        CsvUtils.Escape(a.Department),
                        CsvUtils.Escape(a.Site),
                        CsvUtils.Escape(a.HostName),
                        CsvUtils.Escape(a.OS),
                        CsvUtils.Escape(a.Processor),
                        CsvUtils.Escape(a.RAM),
                        CsvUtils.Escape(a.BuyDate),
                        CsvUtils.Escape(a.AgeBadgeText),
                        CsvUtils.Escape(a.Win11CompatibilityStatus),
                        CsvUtils.Escape(a.Win11UpgradeAdvice)
                    ));
                }

                File.WriteAllText(sfd.FileName, sb.ToString(), CsvUtils.Utf8Bom);
                MessageBox.Show("测算明细表导出成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
