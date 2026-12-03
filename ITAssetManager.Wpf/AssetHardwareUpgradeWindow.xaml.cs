using ITAssetManager.Wpf.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace ITAssetManager.Wpf
{
    public partial class AssetHardwareUpgradeWindow : Window
    {
        private readonly Asset _asset;
        private readonly AssetRepository _assetRepository = new();
        private readonly ConsumableRepository _consumableRepository = new();
        private List<Consumable> _consumables = new();

        public AssetHardwareUpgradeWindow() : this(new Asset { SwNo = "IT-TEST-001", AssetName = "测试电脑", RAM = "16 GB", HardDisk = "512GB NVMe" })
        {
        }

        public AssetHardwareUpgradeWindow(Asset asset)
        {
            InitializeComponent();
            _asset = asset ?? new Asset();
            InitAssetCard();
            Loaded += async (_, _) => await LoadConsumablesAsync();
        }

        public bool? ShowDialogCentered(Window? owner = null)
        {
            this.SetSafeOwner(owner);
            return ShowDialog();
        }

        private void InitAssetCard()
        {
            lblSwNo.Text = _asset.SwNo ?? "-";
            string brandModel = $"{_asset.Brand} {_asset.Model}".Trim();
            lblModel.Text = string.IsNullOrWhiteSpace(brandModel) ? (_asset.AssetName ?? "-") : brandModel;
            string owner = !string.IsNullOrWhiteSpace(_asset.OwnerName) ? _asset.OwnerName : "未指定";
            string dept = !string.IsNullOrWhiteSpace(_asset.Department) ? _asset.Department : "-";
            lblOwnerDept.Text = $"{owner} / {dept}";

            lblCpu.Text = !string.IsNullOrWhiteSpace(_asset.Processor) ? _asset.Processor : "未知";
            lblRam.Text = !string.IsNullOrWhiteSpace(_asset.RAM) ? _asset.RAM : "未登记";
            lblHardDisk.Text = !string.IsNullOrWhiteSpace(_asset.HardDisk) ? _asset.HardDisk : "未登记";

            txtOperator.Text = CurrentUser.RealName ?? "IT管理员";
        }

        private async Task LoadConsumablesAsync()
        {
            try
            {
                var list = await _consumableRepository.GetConsumablesAsync();
                _consumables = list.Where(c => c.CurrentStock > 0).ToList();
                RefreshConsumablesDropdown();
            }
            catch (Exception ex)
            {
                MessageBox.Show("拉取耗材配件库存失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void RefreshConsumablesDropdown()
        {
            string type = (cmbUpgradeType.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "内存";

            IEnumerable<Consumable> filtered = _consumables;
            if (type == "内存")
            {
                filtered = _consumables.Where(c => (c.Category?.Contains("内存") == true)
                                                || (c.Name?.Contains("内存") == true)
                                                || (c.Name?.Contains("DDR") == true)
                                                || (c.Name?.Contains("RAM") == true));
            }
            else if (type == "硬盘")
            {
                filtered = _consumables.Where(c => (c.Category?.Contains("硬盘") == true)
                                                || (c.Category?.Contains("SSD") == true)
                                                || (c.Name?.Contains("SSD") == true)
                                                || (c.Name?.Contains("固态") == true)
                                                || (c.Name?.Contains("硬盘") == true)
                                                || (c.Name?.Contains("NVMe") == true));
            }

            // 若精准类别无匹配，回退显示全部可用配件
            var displayList = filtered.ToList();
            if (displayList.Count == 0)
            {
                displayList = _consumables;
            }

            cmbConsumables.ItemsSource = null;
            cmbConsumables.ItemsSource = displayList.Select(c => new ConsumableDropdownItem
            {
                Consumable = c,
                DisplayText = $"【{c.Name}】(规格/型号: {c.Model ?? "-"} ｜ 现存: {c.CurrentStock} {c.Unit ?? "件"})"
            }).ToList();

            if (cmbConsumables.Items.Count > 0)
            {
                cmbConsumables.SelectedIndex = 0;
            }
            else
            {
                lblStockHint.Text = "⚠️ 耗材库中暂无可用库存，请先在耗材中心办理入库";
            }

            SuggestNewSpec();
        }

        private class ConsumableDropdownItem
        {
            public Consumable Consumable { get; set; } = new();
            public string DisplayText { get; set; } = string.Empty;
            public override string ToString() => DisplayText;
        }

        private Consumable? SelectedConsumable => (cmbConsumables.SelectedItem as ConsumableDropdownItem)?.Consumable;

        private void CmbUpgradeType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            RefreshConsumablesDropdown();
        }

        private void CmbConsumables_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SelectedConsumable != null)
            {
                lblStockHint.Text = $"当前可用库存：{SelectedConsumable.CurrentStock} {SelectedConsumable.Unit ?? "件"}";
            }
            else
            {
                lblStockHint.Text = string.Empty;
            }
            SuggestNewSpec();
        }

        private void TxtQuantity_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            SuggestNewSpec();
        }

        private void BtnSuggest_Click(object sender, RoutedEventArgs e)
        {
            SuggestNewSpec();
        }

        private void SuggestNewSpec()
        {
            if (txtNewSpec == null) return;
            string type = (cmbUpgradeType.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "内存";
            var cons = SelectedConsumable;
            if (cons == null) return;

            int.TryParse(txtQuantity.Text.Trim(), out int qty);
            if (qty <= 0) qty = 1;

            if (type == "内存")
            {
                // 解析现有内存大小（如 "16 GB"、"8G"、"32GB"）
                int currentGb = ParseGigabytes(_asset.RAM);
                int consGb = ParseGigabytes(cons.Model) > 0 ? ParseGigabytes(cons.Model) : ParseGigabytes(cons.Name);

                if (currentGb > 0 && consGb > 0)
                {
                    int totalGb = currentGb + (consGb * qty);
                    txtNewSpec.Text = $"{totalGb} GB";
                }
                else if (consGb > 0)
                {
                    txtNewSpec.Text = $"{consGb * qty} GB";
                }
                else
                {
                    txtNewSpec.Text = $"{_asset.RAM} + {cons.Name} x{qty}".Trim(' ', '+');
                }
            }
            else if (type == "硬盘")
            {
                string oldHdd = !string.IsNullOrWhiteSpace(_asset.HardDisk) ? _asset.HardDisk.Trim() : "";
                string newPart = !string.IsNullOrWhiteSpace(cons.Model) ? cons.Model.Trim() : cons.Name.Trim();
                if (!string.IsNullOrEmpty(oldHdd))
                {
                    txtNewSpec.Text = $"{oldHdd} + {newPart}";
                }
                else
                {
                    txtNewSpec.Text = newPart;
                }
            }
            else
            {
                txtNewSpec.Text = $"{cons.Name} x{qty}";
            }
        }

        private static int ParseGigabytes(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            // 匹配数字 + G / GB
            var m = Regex.Match(text, @"(\d+)\s*(?:GB|G)", RegexOptions.IgnoreCase);
            if (m.Success && int.TryParse(m.Groups[1].Value, out int val))
            {
                return val;
            }
            // 匹配 TB
            var mt = Regex.Match(text, @"(\d+)\s*(?:TB|T)", RegexOptions.IgnoreCase);
            if (mt.Success && int.TryParse(mt.Groups[1].Value, out int tb))
            {
                return tb * 1024;
            }
            return 0;
        }

        private async void BtnConfirm_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前账号为只读权限，无法执行硬件加装与耗材出库。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var cons = SelectedConsumable;
            if (cons == null)
            {
                MessageBox.Show("请先选择要加装的耗材配件！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(txtQuantity.Text.Trim(), out int qty) || qty <= 0)
            {
                MessageBox.Show("请输入大于 0 的有效加装数量！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtQuantity.Focus();
                return;
            }

            if (qty > cons.CurrentStock)
            {
                MessageBox.Show($"配件库存不足！当前【{cons.Name}】库存仅余 {cons.CurrentStock} 件，无法加装 {qty} 件。", "库存不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string newSpec = txtNewSpec.Text.Trim();
            if (string.IsNullOrWhiteSpace(newSpec))
            {
                MessageBox.Show("扩容后的新规格配置不能为空！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtNewSpec.Focus();
                return;
            }

            string upgradeType = (cmbUpgradeType.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "内存";
            string op = !string.IsNullOrWhiteSpace(txtOperator.Text) ? txtOperator.Text.Trim() : (CurrentUser.RealName ?? "IT管理员");
            string remark = txtRemark.Text.Trim();

            string oldSpecDisplay = upgradeType switch
            {
                "硬盘" => string.IsNullOrWhiteSpace(_asset.HardDisk) ? "-" : _asset.HardDisk,
                "内存" => string.IsNullOrWhiteSpace(_asset.RAM) ? "-" : _asset.RAM,
                _ => "-"
            };

            string confirmMsg = $"确认对电脑【{_asset.SwNo}】执行硬件加装吗？\n\n" +
                               $"• 消耗配件：{cons.Name} × {qty} {cons.Unit ?? "件"}\n" +
                               $"• 配件库存：{cons.CurrentStock} → {cons.CurrentStock - qty}\n" +
                               $"• {upgradeType} 规格：{oldSpecDisplay} → {newSpec}\n" +
                               $"• 经办人员：{op}";

            if (MessageBox.Show(confirmMsg, "确认加装与出库", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            btnConfirm.IsEnabled = false;
            try
            {
                var (success, msg) = await _assetRepository.ApplyHardwareUpgradeAsync(
                    _asset.SwNo, cons.ConsumableId, qty, upgradeType, newSpec, op, remark);

                if (success)
                {
                    MessageBox.Show(msg, "加装成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    DialogResult = true;
                    Close();
                }
                else
                {
                    MessageBox.Show(msg, "操作失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("提交加装异常：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnConfirm.IsEnabled = true;
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
