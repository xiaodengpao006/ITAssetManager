using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 员工离职资产交接与退库工作台：
    /// 支持多维检索（中文名/英文名/域账号/资产号/主机名）、厂区隔离、实时勾选统计、
    /// 防重复配件拆解回收、USB 泄密合规审计单打印与原子批量退库。
    /// </summary>
    public partial class EmployeeOffboardingWindow : Window, IWorkbenchLifecycle
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly ObservableCollection<OffboardingAssetItem> _items = new();
        private CancellationTokenSource? _searchCts;
        private int _searchVersion;
        private bool _hasSearched;

        public class OffboardingAssetItem : INotifyPropertyChanged
        {
            public event PropertyChangedEventHandler? PropertyChanged;

            private bool _isSelected = true;
            public bool IsSelected
            {
                get => _isSelected;
                set
                {
                    if (_isSelected == value) return;
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }

            public Asset Asset { get; set; } = new();
            public string SwNo => Asset.SwNo;
            public string DeviceType => Asset.DeviceType;
            public string Brand => Asset.Brand;
            public string Model => Asset.Model;
            public string OwnerName => Asset.OwnerName ?? string.Empty;
            public string OwnerDisplay => string.IsNullOrWhiteSpace(Asset.OwnerName) ? "未指定使用人" : Asset.OwnerName;
            public string DepartmentDisplay => string.IsNullOrWhiteSpace(Asset.Department) ? "未分配部门" : Asset.Department;
            public string HostSN => Asset.HostSN ?? string.Empty;
            public string HostSnDisplay => string.IsNullOrWhiteSpace(Asset.HostSN) ? "-" : Asset.HostSN;
            public string Status => Asset.Status;
            public string BuyPriceDisplay => Asset.BuyPriceDisplay;
            public string NetBookValueDisplay => Asset.NetBookValueDisplay;
            public string Floor => $"{Asset.Site} {Asset.Floor}".Trim();
            public string FloorDisplay => string.IsNullOrWhiteSpace(Floor) ? "未指定位置" : Floor;
        }

        public EmployeeOffboardingWindow(string? initialKeyword = null)
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            dgvAssets.ItemsSource = _items;
            ApplyRbacVisibility();

            Loaded += async (_, _) =>
            {
                try
                {
                    // SPA 嵌入模式下隐藏独立弹窗用的“关闭窗口”按钮
                    if (WorkbenchHost.IsEmbeddedWindow(this))
                    {
                        btnClose.Visibility = Visibility.Collapsed;
                    }
                    ApplyRbacVisibility();
                    if (!string.IsNullOrWhiteSpace(initialKeyword) && !_hasSearched)
                    {
                        txtKeyword.Text = initialKeyword;
                        await SearchAssetsAsync();
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Error("EmployeeOffboardingWindow.Loaded", ex);
                }
            };
        }

        private void ApplyRbacVisibility()
        {
            bool canEdit = CurrentUser.CanEditAssets;
            btnReturn.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
            btnHarvestParts.Visibility = canEdit ? Visibility.Visible : Visibility.Collapsed;
        }

        public void OnActivated()
        {
            ApplyRbacVisibility();
            if (WorkbenchHost.IsEmbeddedWindow(this))
            {
                btnClose.Visibility = Visibility.Collapsed;
            }
            if (_hasSearched && !string.IsNullOrWhiteSpace(txtKeyword.Text))
            {
                _ = SearchAssetsAsync();
            }
        }

        public void OnDeactivated() => CancelPendingSearch();

        public void DisposeWorkbench() => CancelPendingSearch();

        private void CancelPendingSearch()
        {
            var old = Interlocked.Exchange(ref _searchCts, null);
            try { old?.Cancel(); } catch { }
            old?.Dispose();
        }

        private static string ResolveOperatorName()
        {
            if (!string.IsNullOrWhiteSpace(CurrentUser.RealName)) return CurrentUser.RealName;
            if (!string.IsNullOrWhiteSpace(CurrentUser.Username)) return CurrentUser.Username;
            return "IT管理员";
        }

        private static string SanitizeFileSegment(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "未命名";
            char[] invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(raw.Length);
            foreach (char c in raw.Trim())
            {
                sb.Append(invalid.Contains(c) ? '_' : c);
            }
            string cleaned = sb.ToString().Trim('_', '.');
            return string.IsNullOrWhiteSpace(cleaned) ? "未命名" : cleaned;
        }

        private string ResolveEmployeeDisplayName(IEnumerable<OffboardingAssetItem> items, string fallbackKeyword)
        {
            var distinctOwners = items
                .Select(x => x.OwnerName.Trim())
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (distinctOwners.Count == 1) return distinctOwners[0];
            if (distinctOwners.Count > 1) return $"{distinctOwners[0]} 等 {distinctOwners.Count} 人";
            return string.IsNullOrWhiteSpace(fallbackKeyword) ? "-" : fallbackKeyword;
        }

        private void UpdateSelectionSummary()
        {
            if (_items.Count == 0)
            {
                lblSearchTip.Text = _hasSearched ? "未检索到名下待退库有效资产" : "等待检索离职员工名下资产...";
                return;
            }

            var selected = _items.Where(x => x.IsSelected).ToList();
            decimal selNet = selected.Sum(x => x.Asset.NetBookValue);
            lblSearchTip.Text = $"共检索到 {_items.Count} 件资产 · 已勾选 {selected.Count} 件（勾选净值 ¥ {selNet:N2}）";
        }

        private void SetActionButtonsEnabled(bool enabled)
        {
            btnSearch.IsEnabled = enabled;
            btnSelectAll.IsEnabled = enabled;
            btnUnselectAll.IsEnabled = enabled;
            btnExport.IsEnabled = enabled;
            btnPrintHandover.IsEnabled = enabled;
            btnReturn.IsEnabled = enabled;
            btnHarvestParts.IsEnabled = enabled;
        }

        private async void BtnSearch_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await SearchAssetsAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("EmployeeOffboardingWindow.BtnSearch_Click", ex);
            }
        }

        private async void TxtKeyword_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                try
                {
                    await SearchAssetsAsync();
                }
                catch (Exception ex)
                {
                    AppLogger.Error("EmployeeOffboardingWindow.TxtKeyword_KeyDown", ex);
                }
            }
        }

        private async Task SearchAssetsAsync()
        {
            string kw = txtKeyword.Text.Trim();
            if (string.IsNullOrEmpty(kw))
            {
                MessageBox.Show("请输入离职员工姓名、域账号或资产编号！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int ver = Interlocked.Increment(ref _searchVersion);
            CancelPendingSearch();
            var cts = new CancellationTokenSource();
            _searchCts = cts;
            CancellationToken ct = cts.Token;

            SetActionButtonsEnabled(false);
            lblSearchTip.Text = "正在检索名下资产...";
            try
            {
                List<Asset> assets = await _assetRepository.GetAssetsByEmployeeAsync(kw, ct);
                if (ver != _searchVersion || ct.IsCancellationRequested) return;

                _hasSearched = true;
                _items.Clear();
                foreach (var a in assets)
                {
                    _items.Add(new OffboardingAssetItem { Asset = a, IsSelected = true });
                }

                lblEmployee.Text = ResolveEmployeeDisplayName(_items, kw);
                lblTotalCount.Text = $"{_items.Count} 件";
                decimal totalBuy = _items.Sum(x => x.Asset.BuyPrice ?? 0m);
                decimal totalNet = _items.Sum(x => x.Asset.NetBookValue);
                lblTotalBuyPrice.Text = $"¥ {totalBuy:N2}";
                lblTotalNetValue.Text = $"¥ {totalNet:N2}";

                if (_items.Count == 0)
                {
                    lblEmptyTitle.Text = $"未检索到与「{kw}」匹配的待退库资产";
                    lblEmptySubtitle.Text = "该员工名下资产可能已全部退库、报废，或属于其他厂区作用域";
                    pnlEmptyState.Visibility = Visibility.Visible;
                }
                else
                {
                    pnlEmptyState.Visibility = Visibility.Collapsed;
                }

                UpdateSelectionSummary();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (ver == _searchVersion)
                {
                    // 查询失败时清空旧员工残留数据，避免误操作上一位员工的设备
                    _items.Clear();
                    lblEmployee.Text = "-";
                    lblTotalCount.Text = "0 件";
                    lblTotalBuyPrice.Text = "¥ 0.00";
                    lblTotalNetValue.Text = "¥ 0.00";
                    pnlEmptyState.Visibility = Visibility.Visible;
                    lblEmptyTitle.Text = "检索失败，请稍后重试";
                    lblEmptySubtitle.Text = ex.Message;
                    lblSearchTip.Text = "查询失败：" + ex.Message;
                    AppLogger.Error("EmployeeOffboardingWindow.SearchAssetsAsync", ex);
                    MessageBox.Show($"查询失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            finally
            {
                if (ver == _searchVersion)
                {
                    SetActionButtonsEnabled(true);
                }
            }
        }

        private void ChkRowSelect_Click(object sender, RoutedEventArgs e)
        {
            UpdateSelectionSummary();
        }

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _items) item.IsSelected = true;
            UpdateSelectionSummary();
        }

        private void BtnUnselectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var item in _items) item.IsSelected = false;
            UpdateSelectionSummary();
        }

        private async void BtnReturn_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前角色权限不足，无法执行退库！", "无权限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var selected = _items.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请先勾选需要退库归还的资产！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var distinctOwners = selected
                .Select(x => x.OwnerName.Trim())
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            string ownerWarn = distinctOwners.Count > 1
                ? $"\n\n注意：当前勾选的资产涉及 {distinctOwners.Count} 位不同使用人（{string.Join("、", distinctOwners.Take(4))}），请确认无误后再继续！"
                : string.Empty;

            string emp = ResolveEmployeeDisplayName(selected, txtKeyword.Text.Trim());
            var confirm = MessageBox.Show(
                $"确定要将 [{emp}] 名下的 {selected.Count} 件资产执行批量归还退库吗？\n\n" +
                "• 资产状态将流转为【闲置】\n" +
                "• 自动清空使用人、英文名、部门与主使用人记录\n" +
                "• 同步触发商业软件席位级联回收与审计留痕" + ownerWarn,
                "确认批量退库",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            SetActionButtonsEnabled(false);
            try
            {
                List<string> swNos = selected.Select(x => x.SwNo).ToList();
                int ret = await _assetRepository.BatchReturnAssetsAsync(swNos, ResolveOperatorName(), $"员工离职退库（原领用人: {emp}）");
                if (ret < selected.Count)
                {
                    int skipped = selected.Count - ret;
                    MessageBox.Show($"已成功退库 {ret} 件资产，另有 {skipped} 件因已处于闲置无归属状态、已报废或跨厂区限制而被跳过。",
                        "部分退库完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show($"成功退库 {ret} 件资产！已自动转入闲置库并完成级联审计。", "退库成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                await SearchAssetsAsync();
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(ex.Message, "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                AppLogger.Error("EmployeeOffboardingWindow.BtnReturn_Click", ex);
                MessageBox.Show($"退库失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetActionButtonsEnabled(true);
            }
        }

        private async void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            var selected = _items.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请先勾选需要导出的待退库资产！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string emp = ResolveEmployeeDisplayName(selected, txtKeyword.Text.Trim());
            decimal selNet = selected.Sum(x => x.Asset.NetBookValue);

            SaveFileDialog sfd = new()
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"员工离职资产交接单_{SanitizeFileSegment(emp)}_{DateTime.Now:yyyyMMdd}.csv"
            };
            if (sfd.ShowDialog() != true) return;

            btnExport.IsEnabled = false;
            try
            {
                string filePath = sfd.FileName;
                string netDisplay = $"¥ {selNet:N2}";
                await Task.Run(() =>
                {
                    using var sw = new StreamWriter(filePath, false, CsvUtils.Utf8Bom);
                    sw.WriteLine(CsvUtils.Escape("员工离职资产交接确认清册"));
                    sw.WriteLine(string.Join(",", CsvUtils.Escape("离职员工姓名"), CsvUtils.Escape(emp), CsvUtils.Escape("交接日期"), CsvUtils.Escape(DateTime.Now.ToString("yyyy-MM-dd HH:mm"))));
                    sw.WriteLine(string.Join(",", CsvUtils.Escape("资产总计"), CsvUtils.Escape($"{selected.Count} 件"), CsvUtils.Escape("总账面净值"), CsvUtils.Escape(netDisplay)));
                    sw.WriteLine();
                    sw.WriteLine("资产编号,使用人,所属部门,设备类型,品牌,型号,序列号,资产状态,采购原值,当前净值,存放位置,交接核验结果");
                    foreach (var item in selected)
                    {
                        sw.WriteLine(string.Join(",",
                            CsvUtils.Escape(item.SwNo),
                            CsvUtils.Escape(item.OwnerDisplay),
                            CsvUtils.Escape(item.DepartmentDisplay),
                            CsvUtils.Escape(item.DeviceType),
                            CsvUtils.Escape(item.Brand),
                            CsvUtils.Escape(item.Model),
                            CsvUtils.Escape(item.HostSN),
                            CsvUtils.Escape(item.Status),
                            CsvUtils.Escape(item.BuyPriceDisplay),
                            CsvUtils.Escape(item.NetBookValueDisplay),
                            CsvUtils.Escape(item.FloorDisplay),
                            CsvUtils.Escape("配件齐全/完好")
                        ));
                    }
                    sw.WriteLine();
                    sw.WriteLine(CsvUtils.Escape("离职资产交接签署确认"));
                    sw.WriteLine("离职员工签字: ______________,人事HR确认: ______________,IT资产接收人: ______________");
                });
                lblSearchTip.Text = $"已成功导出 {selected.Count} 件资产交接清册至 {Path.GetFileName(filePath)}";
                MessageBox.Show("交接单已成功导出！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppLogger.Error("EmployeeOffboardingWindow.BtnExport_Click", ex);
                MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnExport.IsEnabled = true;
            }
        }

        private async void BtnPrintHandover_Click(object sender, RoutedEventArgs e)
        {
            var selectedItems = _items.Where(x => x.IsSelected).ToList();
            if (selectedItems.Count == 0)
            {
                MessageBox.Show("请先勾选需要生成退库交接确认单的资产！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SetActionButtonsEnabled(false);
            try
            {
                var selectedAssets = selectedItems.Select(x => x.Asset).ToList();
                string employeeName = ResolveEmployeeDisplayName(selectedItems, txtKeyword.Text.Trim());
                string dept = selectedAssets.Select(a => a.Department).FirstOrDefault(d => !string.IsNullOrWhiteSpace(d)) ?? string.Empty;

                var consumableRepo = new ConsumableRepository();
                var allUpgradedParts = new List<ConsumableLog>();
                var usbRepo = new UsbRepository();

                // 始终初始化 UsbRiskAssessment，确保无风险离职也展示绿色合规审计印章
                var consolidatedUsbRisk = new UsbRiskAssessment { RecentDays = 30 };

                foreach (var asset in selectedAssets)
                {
                    if (string.IsNullOrWhiteSpace(asset.SwNo)) continue;

                    var parts = await consumableRepo.GetUpgradedPartsForSwNoAsync(asset.SwNo);
                    if (parts is { Count: > 0 })
                    {
                        allUpgradedParts.AddRange(parts);
                    }

                    var risk = await usbRepo.CheckOffboardingUsbRiskAsync(asset.SwNo, days: 30);
                    if (risk != null && risk.HasRecentUncontrolledUsb)
                    {
                        consolidatedUsbRisk.HasRecentUncontrolledUsb = true;
                        consolidatedUsbRisk.UncontrolledUsbCount += risk.UncontrolledUsbCount;
                        consolidatedUsbRisk.RiskyDevices.AddRange(risk.RiskyDevices);
                    }
                }

                string htmlPath = AssetHandoverDocumentGenerator.GenerateHandoverDocument(
                    selectedAssets,
                    docType: "退库",
                    recipientName: employeeName,
                    department: dept,
                    operatorName: ResolveOperatorName(),
                    remark: "员工离职退库移交，设备经核验完好",
                    upgradedParts: allUpgradedParts,
                    usbRisk: consolidatedUsbRisk);

                if (consolidatedUsbRisk.HasRecentUncontrolledUsb)
                {
                    MessageBox.Show(
                        $"【离职安全审计警告】\n检测到该员工电脑在近 30 天内曾接入过 {consolidatedUsbRisk.UncontrolledUsbCount} 次未经授权的私人外来移动存储！\n退库移交单中已自动标注【移动存储泄密风险警示】，请主管核对签字！",
                        "外接移动存储预警", MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                new AssetHandoverPrintWindow(htmlPath, $"员工【{employeeName}】离职资产退库确认单").ShowDialogCentered(this);
            }
            catch (Exception ex)
            {
                AppLogger.Error("EmployeeOffboardingWindow.BtnPrintHandover_Click", ex);
                MessageBox.Show("生成退库交接确认单失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetActionButtonsEnabled(true);
            }
        }

        private async void BtnHarvestParts_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("配件拆解回收需要资产编辑权限，当前账号无权操作。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var selectedAssets = _items.Where(x => x.IsSelected).Select(x => x.Asset).ToList();
            if (selectedAssets.Count == 0)
            {
                MessageBox.Show("请先勾选需要核查配件的退库主机！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SetActionButtonsEnabled(false);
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
                    MessageBox.Show("所选退库设备均为出厂标配（或历史加装配件已全部拆解回收），无需重复拆解。", "核验通过", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var sb = new StringBuilder();
                sb.AppendLine($"在待退库主机中共检索到 {foundUpgrades.Count} 项尚未回收的历史加装利旧配件：\n");
                foreach (var item in foundUpgrades)
                {
                    sb.AppendLine($"• 主机【{item.asset.SwNo}】: {item.part.ConsumableName} x{item.part.Quantity}（加装日期: {item.part.LogTime:yyyy-MM-dd}）");
                }
                sb.AppendLine("\n确定要将上述配件逆向拆卸回收至【耗材与配件库存】吗？（采用单事务防重复机制）");

                if (MessageBox.Show(sb.ToString(), "确认配件拆解回收", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    var payload = foundUpgrades
                        .Select(x => (x.asset.SwNo, x.part.ConsumableId, x.part.Quantity, x.part.ConsumableName))
                        .ToList();

                    int harvested = await consumableRepo.HarvestUpgradedPartsAsync(payload, ResolveOperatorName());
                    MessageBox.Show($"已成功拆解回收 {harvested} 项利旧配件至耗材配件库，并建立完整双向追溯审计链。",
                        "配件拆解完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(ex.Message, "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                AppLogger.Error("EmployeeOffboardingWindow.BtnHarvestParts_Click", ex);
                MessageBox.Show("配件拆解核验异常：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetActionButtonsEnabled(true);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
