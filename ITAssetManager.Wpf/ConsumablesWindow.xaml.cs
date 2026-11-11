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

        public ConsumablesWindow()
        {
            InitializeComponent();
            Loaded += async (_, _) => await LoadDataAsync();
        }

        private async Task LoadDataAsync()
        {
            try
            {
                _allConsumables = await _repo.GetAllAsync();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载耗材数据失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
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
            lblLowStock.Foreground = lowCount > 0 ? System.Windows.Media.Brushes.Red : System.Windows.Media.Brushes.LightGray;
        }

        private void CboFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded) ApplyFilter();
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

            string name = Microsoft.VisualBasic.Interaction.InputBox("请输入耗材名称（例如：Type-C 转 HDMI 转换器）：", "新增耗材品类", "");
            if (string.IsNullOrWhiteSpace(name)) return;

            string cat = Microsoft.VisualBasic.Interaction.InputBox("请输入分类（线缆/转接头 / 键盘/鼠标 / 存储/内存 / 办公网络配件 / 打印耗材 / 其它）：", "耗材分类", "线缆/转接头");
            string model = Microsoft.VisualBasic.Interaction.InputBox("请输入规格型号（例如：4K 60Hz 编织线）：", "规格型号", "");
            string safeQtyStr = Microsoft.VisualBasic.Interaction.InputBox("请输入安全库存警戒线（低于该值将报警）：", "安全库存", "5");
            int.TryParse(safeQtyStr, out int safeQty);

            string priceStr = Microsoft.VisualBasic.Interaction.InputBox("请输入参考采购单价 (元)：", "单价", "0.00");
            decimal.TryParse(priceStr, out decimal price);

            string location = Microsoft.VisualBasic.Interaction.InputBox("请输入存放位置 / 货架号：", "存放位置", "IT库房A架-01");

            var c = new Consumable
            {
                Name = name.Trim(),
                Category = string.IsNullOrWhiteSpace(cat) ? "其它耗材" : cat.Trim(),
                Model = model.Trim(),
                Unit = "个",
                Quantity = 0,
                SafeQuantity = safeQty > 0 ? safeQty : 5,
                UnitPrice = price,
                Location = location.Trim()
            };

            int id = await _repo.AddAsync(c);
            if (id > 0)
            {
                MessageBox.Show("耗材品类添加成功！请执行【采购入库】登记初始库存。", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadDataAsync();
            }
        }

        private async void BtnInbound_Click(object sender, RoutedEventArgs e)
        {
            var item = dgvConsumables.SelectedItem as Consumable;
            if (item == null)
            {
                MessageBox.Show("请先在表格中选中需要入库的耗材！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string qtyStr = Microsoft.VisualBasic.Interaction.InputBox($"请输入 [{item.Name}] 本次入库数量：", "采购入库登记", "10");
            if (!int.TryParse(qtyStr, out int qty) || qty <= 0) return;

            string remark = Microsoft.VisualBasic.Interaction.InputBox("请输入入库备注（如采购PO单号、供应商或批次）：", "入库备注", "常规采购补库");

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

        private async void BtnOutbound_Click(object sender, RoutedEventArgs e)
        {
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

            string qtyStr = Microsoft.VisualBasic.Interaction.InputBox($"请输入领用数量（当前库存: {item.Quantity}）：", "领用出库登记", "1");
            if (!int.TryParse(qtyStr, out int qty) || qty <= 0) return;

            if (qty > item.Quantity)
            {
                MessageBox.Show($"领用数量 ({qty}) 超出当前库存 ({item.Quantity})！", "库存不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string recipient = Microsoft.VisualBasic.Interaction.InputBox("请输入领用员工姓名：", "领用人", "");
            if (string.IsNullOrWhiteSpace(recipient)) return;

            string dept = Microsoft.VisualBasic.Interaction.InputBox("请输入领用人部门：", "领用部门", "");
            string remark = Microsoft.VisualBasic.Interaction.InputBox("请输入用途说明（例如：新员工入职配备、损坏更换）：", "领用用途", "员工办公领用");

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

        private async void BtnLogs_Click(object sender, RoutedEventArgs e)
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

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_allConsumables.Count == 0)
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
                foreach (var c in _allConsumables)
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
            new AuthorizedUsbWindow { Owner = this }.ShowDialogCentered(this);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
