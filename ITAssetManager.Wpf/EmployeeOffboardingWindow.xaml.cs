using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    public partial class EmployeeOffboardingWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly ObservableCollection<OffboardingAssetItem> _items = new();

        public class OffboardingAssetItem
        {
            public bool IsSelected { get; set; } = true;
            public Asset Asset { get; set; } = new();
            public string SwNo => Asset.SwNo;
            public string DeviceType => Asset.DeviceType;
            public string Brand => Asset.Brand;
            public string Model => Asset.Model;
            public string HostSN => Asset.HostSN;
            public string Status => Asset.Status;
            public string BuyPriceDisplay => Asset.BuyPriceDisplay;
            public string NetBookValueDisplay => Asset.NetBookValueDisplay;
            public string Floor => $"{Asset.Site} {Asset.Floor}".Trim();
        }

        public EmployeeOffboardingWindow(string? initialKeyword = null)
        {
            InitializeComponent();
            Utils.GridLayoutStore.Register(this);
            dgvAssets.ItemsSource = _items;
            if (!string.IsNullOrWhiteSpace(initialKeyword))
            {
                txtKeyword.Text = initialKeyword;
                Loaded += async (_, _) => await SearchAssetsAsync();
            }
        }

        private async void BtnSearch_Click(object sender, RoutedEventArgs e)
        {
            await SearchAssetsAsync();
        }

        private async void TxtKeyword_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await SearchAssetsAsync();
            }
        }

        private async Task SearchAssetsAsync()
        {
            string kw = txtKeyword.Text.Trim();
            if (string.IsNullOrEmpty(kw))
            {
                MessageBox.Show("请输入离职员工姓名或域账号！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnSearch.IsEnabled = false;
            lblSearchTip.Text = "正在检索名下资产...";
            try
            {
                List<Asset> assets = await _assetRepository.GetAssetsByEmployeeAsync(kw);
                _items.Clear();
                foreach (var a in assets)
                {
                    _items.Add(new OffboardingAssetItem { Asset = a, IsSelected = true });
                }

                lblEmployee.Text = kw;
                lblTotalCount.Text = $"{_items.Count} 件";
                decimal totalBuy = _items.Sum(x => x.Asset.BuyPrice ?? 0m);
                decimal totalNet = _items.Sum(x => x.Asset.NetBookValue);
                lblTotalBuyPrice.Text = $"¥ {totalBuy:N2}";
                lblTotalNetValue.Text = $"¥ {totalNet:N2}";
                lblSearchTip.Text = _items.Count > 0 ? $"找到 {_items.Count} 件名下资产" : "未找到名下领用的有效资产";
            }
            catch (Exception ex)
            {
                lblSearchTip.Text = "查询失败：" + ex.Message;
                MessageBox.Show($"查询失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSearch.IsEnabled = true;
            }
        }

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _items) item.IsSelected = true;
            dgvAssets.Items.Refresh();
        }

        private void BtnUnselectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _items) item.IsSelected = false;
            dgvAssets.Items.Refresh();
        }

        private async void BtnReturn_Click(object sender, RoutedEventArgs e)
        {
            var selected = _items.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请勾选需要退库归还的资产！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前角色权限不足，无法执行退库！", "无权限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string emp = lblEmployee.Text;
            var confirm = MessageBox.Show(
                $"确定要将离职员工 [{emp}] 名下的 {selected.Count} 件资产执行批量归还退库吗？\n\n状态将变更为【闲置】，使用人清空，并记录退库审计日志。",
                "确认批量退库",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            btnReturn.IsEnabled = false;
            try
            {
                List<string> swNos = selected.Select(x => x.SwNo).ToList();
                int ret = await _assetRepository.BatchReturnAssetsAsync(swNos, CurrentUser.RealName ?? "IT管理员", $"员工离职退库（原领用人: {emp}）");
                MessageBox.Show($"成功退库 {ret} 件资产！已自动转入闲置库。", "退库成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await SearchAssetsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"退库失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnReturn.IsEnabled = true;
            }
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_items.Count == 0)
            {
                MessageBox.Show("当前列表无资产，请先查询！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog sfd = new()
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"员工离职资产交接单_{lblEmployee.Text}_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() != true) return;

            try
            {
                StringBuilder sb = new();
                sb.AppendLine("== 员工离职资产交接确认清册 ==");
                sb.AppendLine($"离职员工姓名,{lblEmployee.Text},交接日期,{DateTime.Now:yyyy-MM-dd HH:mm}");
                sb.AppendLine($"资产总计,{_items.Count} 件,总账面净值,{lblTotalNetValue.Text}");
                sb.AppendLine();
                sb.AppendLine("资产编号,设备类型,品牌,型号,序列号,资产状态,采购原值,当前净值,存放位置,交接核验结果");
                foreach (var item in _items)
                {
                    sb.AppendLine(string.Join(",",
                        CsvUtils.Escape(item.SwNo),
                        CsvUtils.Escape(item.DeviceType),
                        CsvUtils.Escape(item.Brand),
                        CsvUtils.Escape(item.Model),
                        CsvUtils.Escape(item.HostSN),
                        CsvUtils.Escape(item.Status),
                        CsvUtils.Escape(item.BuyPriceDisplay),
                        CsvUtils.Escape(item.NetBookValueDisplay),
                        CsvUtils.Escape(item.Floor),
                        CsvUtils.Escape("配件齐全/完好")
                    ));
                }

                sb.AppendLine();
                sb.AppendLine("== 离职资产交接签署确认 ==");
                sb.AppendLine("离职员工签字: ______________ , 人事HR确认: ______________ , IT资产接收人: ______________");
                File.WriteAllText(sfd.FileName, sb.ToString(), CsvUtils.Utf8Bom);
                MessageBox.Show("交接单已成功导出！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnPrintHandover_Click(object sender, RoutedEventArgs e)
        {
            var selectedAssets = _items.Where(x => x.IsSelected).Select(x => x.Asset).ToList();
            if (selectedAssets.Count == 0)
            {
                selectedAssets = _items.Select(x => x.Asset).ToList();
            }

            if (selectedAssets.Count == 0)
            {
                MessageBox.Show("当前名下无资产可生成退库交接确认单！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                string employeeName = lblEmployee.Text?.Trim() ?? "";
                string dept = selectedAssets.FirstOrDefault()?.Department ?? "";

                // 逆向核收：异步检索当前退库设备历史加装的所有高价值配件记录
                var consumableRepo = new ConsumableRepository();
                var allUpgradedParts = new List<ConsumableLog>();
                var usbRepo = new UsbRepository();
                UsbRiskAssessment? consolidatedUsbRisk = null;

                foreach (var asset in selectedAssets)
                {
                    if (!string.IsNullOrWhiteSpace(asset.SwNo))
                    {
                        var parts = await consumableRepo.GetUpgradedPartsForSwNoAsync(asset.SwNo);
                        if (parts != null && parts.Count > 0)
                        {
                            allUpgradedParts.AddRange(parts);
                        }

                        // 离职前夕移动存储泄密风险排查 (近 30 天未受控私人 U 盘)
                        var risk = await usbRepo.CheckOffboardingUsbRiskAsync(asset.SwNo, days: 30);
                        if (risk != null && risk.HasRecentUncontrolledUsb)
                        {
                            if (consolidatedUsbRisk == null)
                            {
                                consolidatedUsbRisk = risk;
                            }
                            else
                            {
                                consolidatedUsbRisk.UncontrolledUsbCount += risk.UncontrolledUsbCount;
                                consolidatedUsbRisk.RiskyDevices.AddRange(risk.RiskyDevices);
                            }
                        }
                    }
                }

                string htmlPath = AssetHandoverDocumentGenerator.GenerateHandoverDocument(
                    selectedAssets,
                    docType: "退库",
                    recipientName: employeeName,
                    department: dept,
                    operatorName: CurrentUser.RealName ?? "IT管理员",
                    remark: "员工离职退库移交，设备经核验完好",
                    upgradedParts: allUpgradedParts,
                    usbRisk: consolidatedUsbRisk);

                if (consolidatedUsbRisk != null && consolidatedUsbRisk.HasRecentUncontrolledUsb)
                {
                    MessageBox.Show($"【🚨 离职安全审计警告】\n检测到该员工电脑在近 30 天内曾接入过 {consolidatedUsbRisk.UncontrolledUsbCount} 次未经授权的私人外来移动存储！\n退库移交单中已自动标注【移动存储泄密风险警示】，请主管核对签字！",
                        "外接移动存储预警", MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                new AssetHandoverPrintWindow(htmlPath, $"员工【{employeeName}】离职资产退库确认单").ShowDialogCentered(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show("生成退库交接确认单失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnHarvestParts_Click(object sender, RoutedEventArgs e)
        {
            var selectedAssets = _items.Where(x => x.IsSelected).Select(x => x.Asset).ToList();
            if (selectedAssets.Count == 0)
            {
                selectedAssets = _items.Select(x => x.Asset).ToList();
            }

            if (selectedAssets.Count == 0)
            {
                MessageBox.Show("请先勾选需要核查配件的退库主机！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnHarvestParts.IsEnabled = false;
            try
            {
                var consumableRepo = new ConsumableRepository();
                var foundUpgrades = new List<(Asset asset, ConsumableLog part)>();

                foreach (var a in selectedAssets)
                {
                    if (string.IsNullOrWhiteSpace(a.SwNo)) continue;
                    var parts = await consumableRepo.GetUpgradedPartsForSwNoAsync(a.SwNo);
                    if (parts != null)
                    {
                        foreach (var p in parts)
                        {
                            foundUpgrades.Add((a, p));
                        }
                    }
                }

                if (foundUpgrades.Count == 0)
                {
                    MessageBox.Show("所选退库设备均为出厂标配，未检索到历史加装的高价值内存、固态硬盘等扩展配件，无需拆解。", "核验通过", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var sb = new StringBuilder();
                sb.AppendLine($"在待退库主机中共检索到 {foundUpgrades.Count} 件历史加装利旧配件：\n");
                foreach (var item in foundUpgrades)
                {
                    sb.AppendLine($"• 主机【{item.asset.SwNo}】: {item.part.ConsumableName} x{item.part.Quantity} (加装日期: {item.part.LogTime:yyyy-MM-dd})");
                }
                sb.AppendLine("\n确定要将上述配件逆向拆卸回收至【耗材与配件库存】作为「利旧可用」资产吗？");

                if (MessageBox.Show(sb.ToString(), "确认配件拆解回收", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    int harvested = 0;
                    foreach (var item in foundUpgrades)
                    {
                        // 记录拆卸入库日志与恢复库存
                        await consumableRepo.InboundAsync(item.part.ConsumableId, item.part.Quantity,
                            null,
                            CurrentUser.RealName ?? "IT管理员",
                            $"员工离职退库逆向拆解回收，原挂靠主机: {item.asset.SwNo}");
                        harvested++;
                    }

                    MessageBox.Show($"✅ 成功拆解回收 {harvested} 件利旧配件至耗材配件库！已自动建立逆向追溯审计链。", "配件拆解完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("配件拆解核验异常: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnHarvestParts.IsEnabled = true;
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
