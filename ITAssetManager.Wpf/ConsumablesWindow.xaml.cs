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
    public partial class ConsumablesWindow : Window
    {
        private readonly ConsumableRepository _repo = new();
        private List<Consumable> _allConsumables = new();
        private bool _isInitialized;

        public ConsumablesWindow()
        {
            InitializeComponent();
            Utils.GridLayoutStore.Register(this);
            Loaded += async (_, _) =>
            {
                bool canEdit = CurrentUser.CanEditAssets;
                btnInbound.IsEnabled = canEdit;
                btnOutbound.IsEnabled = canEdit;
                btnAddConsumable.IsEnabled = canEdit;
                _isInitialized = true;
                await LoadDataAsync();
            };
        }

        private async Task LoadDataAsync()
        {
            try
            {
                _allConsumables = await _repo.GetAllAsync();
                SyncCategoryFilterOptions();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载耗材数据失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SyncCategoryFilterOptions()
        {
            string current = (cboCategoryFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "全部品类";
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var obj in cboCategoryFilter.Items)
            {
                if (obj is ComboBoxItem ci && ci.Content is string s && !string.IsNullOrWhiteSpace(s))
                    existing.Add(s);
            }
            foreach (var cat in _allConsumables.Select(x => x.Category).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (existing.Add(cat))
                    cboCategoryFilter.Items.Add(new ComboBoxItem { Content = cat });
            }
            foreach (var obj in cboCategoryFilter.Items)
            {
                if (obj is ComboBoxItem ci && string.Equals(ci.Content?.ToString(), current, StringComparison.OrdinalIgnoreCase))
                {
                    cboCategoryFilter.SelectedItem = ci;
                    break;
                }
            }
        }

        private void ApplyFilter()
        {
            var list = _allConsumables.AsEnumerable();

            string cat = (cboCategoryFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "全部品类";
            if (cat != "全部品类")
            {
                list = list.Where(x => string.Equals(x.Category, cat, StringComparison.OrdinalIgnoreCase));
            }

            string kw = txtSearch.Text.Trim();
            if (!string.IsNullOrEmpty(kw))
            {
                list = list.Where(x =>
                    x.Name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    x.Model.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    x.Location.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    x.Remark.Contains(kw, StringComparison.OrdinalIgnoreCase));
            }

            var filtered = list.ToList();
            dgvConsumables.ItemsSource = filtered;

            // 统计指标
            lblTotalItems.Text = $"{_allConsumables.Count} 种";
            lblTotalQty.Text = $"{_allConsumables.Sum(x => x.Quantity)} 件";
            lblTotalVal.Text = $"¥ {_allConsumables.Sum(x => x.TotalValue):N2}";
            int lowCount = _allConsumables.Count(x => x.IsLowStock);
            lblLowStock.Text = $"{lowCount} 种预警";
            try
            {
                lblLowStock.Foreground = lowCount > 0 
                    ? (System.Windows.Media.Brush)FindResource("BrushSemanticDanger") 
                    : (System.Windows.Media.Brush)FindResource("MutedTextBrush");
            }
            catch
            {
                lblLowStock.Foreground = lowCount > 0 ? System.Windows.Media.Brushes.Red : System.Windows.Media.Brushes.Gray;
            }
        }

        private void CboFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitialized) ApplyFilter();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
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

        private async void BtnAddConsumable_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前角色无权新增耗材品类！", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var dlg = new ConsumableAddDialog();
                dlg.SetSafeOwner(this);
                if (dlg.ShowDialog() == true && dlg.ResultConsumable != null)
                {
                    int id = await _repo.AddAsync(dlg.ResultConsumable);
                    if (id > 0)
                    {
                        MessageBox.Show("耗材品类添加成功！请执行【采购入库】登记初始库存。", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                        await LoadDataAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("ConsumablesWindow.BtnAddConsumable_Click", ex);
                MessageBox.Show("新增耗材失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnInbound_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前角色无权办理耗材入库。", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var item = dgvConsumables.SelectedItem as Consumable;
            if (item == null)
            {
                MessageBox.Show("请先在表格中选中需要入库的耗材！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string? qtyStr = InputDialog.Show(this, $"请输入 [{item.Name}] 本次入库数量：", "10", "采购入库登记");
            if (string.IsNullOrWhiteSpace(qtyStr) || !int.TryParse(qtyStr, out int qty) || qty <= 0) return;

            string remark = InputDialog.Show(this, "请输入入库备注（如采购PO单号、供应商或批次）：", "常规采购补库", "入库备注", allowEmpty: true) ?? "常规采购补库";

            try
            {
                bool ok = await _repo.InboundAsync(item.ConsumableId, qty, CurrentUser.RealName ?? "IT管理员", remark);
                if (ok)
                {
                    MessageBox.Show($"成功入库 {qty} {item.Unit}！当前库存更新为 {item.Quantity + qty}。", "入库成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadDataAsync();
                }
                else
                {
                    MessageBox.Show("入库失败，请重试！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("ConsumablesWindow.BtnInbound_Click", ex);
                MessageBox.Show("入库失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnOutbound_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前角色无权办理耗材出库。", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var item = dgvConsumables.SelectedItem as Consumable;
            if (item == null)
            {
                MessageBox.Show("请先在表格中选中需要领用的耗材！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (item.Quantity <= 0)
            {
                MessageBox.Show($"[{item.Name}] 当前库存为 0，无法领用！", "无库存", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string? qtyStr = InputDialog.Show(this, $"请输入领用数量（当前库存: {item.Quantity}）：", "1", "领用出库登记");
            if (string.IsNullOrWhiteSpace(qtyStr) || !int.TryParse(qtyStr, out int qty) || qty <= 0) return;

            if (qty > item.Quantity)
            {
                MessageBox.Show($"领用数量 ({qty}) 超出当前库存 ({item.Quantity})！", "库存不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string? recipient = InputDialog.Show(this, "请输入领用员工姓名：", "", "领用人");
            if (string.IsNullOrWhiteSpace(recipient)) return;

            string dept = InputDialog.Show(this, "请输入领用人部门：", "", "领用部门", allowEmpty: true) ?? "";
            string remark = InputDialog.Show(this, "请输入用途说明（例如：新员工入职配备、损坏更换）：", "员工办公领用", "领用用途", allowEmpty: true) ?? "员工办公领用";

            try
            {
                bool ok = await _repo.OutboundAsync(item.ConsumableId, qty, recipient.Trim(), dept.Trim(), CurrentUser.RealName ?? "IT管理员", remark);
                if (ok)
                {
                    MessageBox.Show($"成功出库 {qty} {item.Unit} 给员工 [{recipient}]！", "出库成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadDataAsync();
                }
                else
                {
                    MessageBox.Show("出库失败，请重试！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("ConsumablesWindow.BtnOutbound_Click", ex);
                MessageBox.Show("出库失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnLogs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var logs = await _repo.GetLogsAsync(100);
                if (logs.Count == 0)
                {
                    MessageBox.Show("暂无耗材出入库流水记录。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                StringBuilder sb = new();
                sb.AppendLine("最近耗材出入库流水审计（前 30 条）：");
                sb.AppendLine("---------------------------------------------------------");
                foreach (var l in logs.Take(30))
                {
                    string line = $"{l.OperatedAt:yyyy-MM-dd HH:mm} | [{l.OperationType}] {l.ConsumableName} x{l.Quantity} (余 {l.Balance}) | 领用:{l.Recipient}({l.Department}) | 经办:{l.Operator} | {l.Remark}";
                    sb.AppendLine(line);
                }

                MessageBox.Show(sb.ToString(), "耗材出入库流水审计", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppLogger.Error("ConsumablesWindow.BtnLogs_Click", ex);
                MessageBox.Show("加载耗材流水失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            var exportList = dgvConsumables.ItemsSource as List<Consumable> ?? _allConsumables;
            if (exportList.Count == 0)
            {
                MessageBox.Show("暂无数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog sfd = new()
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"IT耗材库存台账_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() != true) return;

            try
            {
                StringBuilder sb = new();
                sb.AppendLine("耗材名称,分类,规格型号,单位,当前库存,安全库存,库存状态,单价(元),总金额(元),存放位置,备注");
                foreach (var c in exportList)
                {
                    sb.AppendLine(string.Join(",",
                        CsvUtils.Escape(c.Name),
                        CsvUtils.Escape(c.Category),
                        CsvUtils.Escape(c.Model),
                        CsvUtils.Escape(c.Unit),
                        c.Quantity,
                        c.SafeQuantity,
                        CsvUtils.Escape(c.StockStatus),
                        (c.UnitPrice ?? 0m).ToString("F2"),
                        c.TotalValue.ToString("F2"),
                        CsvUtils.Escape(c.Location),
                        CsvUtils.Escape(c.Remark)
                    ));
                }

                File.WriteAllText(sfd.FileName, sb.ToString(), CsvUtils.Utf8Bom);
                MessageBox.Show("耗材台账导出成功！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnAuthorizedUsb_Click(object sender, RoutedEventArgs e)
        {
            new AuthorizedUsbWindow().ShowDialogCentered();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
