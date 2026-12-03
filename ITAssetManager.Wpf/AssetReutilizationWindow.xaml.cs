using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    public partial class AssetReutilizationWindow : Window
    {
        private readonly AssetRepository _repo = new();
        private List<Asset> _idleAssets = new();
        private Asset? _matchedAsset = null;

        public AssetReutilizationWindow()
        {
            InitializeComponent();
            Utils.GridLayoutStore.Register(this);
            Loaded += async (_, _) =>
            {
                if (btnTransferMatched != null) btnTransferMatched.IsEnabled = CurrentUser.CanEditAssets;
                await LoadDataAsync();
            };
        }

        private async Task LoadDataAsync()
        {
            try
            {
                lblStatus.Text = "正在加载闲置与备用资产数据...";
                var list = await _repo.GetAllAssetsForReportAsync();

                // 筛选处于闲置或备用状态的固定资产
                _idleAssets = list.Where(a => a.Status != null &&
                    (a.Status.Contains("闲置") || a.Status.Contains("备用") || string.Equals(a.Status, "In Stock", StringComparison.OrdinalIgnoreCase)) &&
                    !a.Status.Contains("报废")).ToList();

                UpdateKpis();
                dgvIdleAssets.ItemsSource = _idleAssets;
                lblStatus.Text = $"共查出 {_idleAssets.Count} 台闲置/备用设备待盘活调拨";
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载闲置资产数据失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                lblStatus.Text = "加载失败";
            }
        }

        private void UpdateKpis()
        {
            int count = _idleAssets.Count;
            decimal totalBuyPrice = _idleAssets.Sum(a => a.BuyPrice ?? 0m);
            decimal totalNetValue = _idleAssets.Sum(a => a.NetBookValue);

            // 高性能闲置机：内存>=16G 或 Core i5/i7 8代+
            int highSpecCount = _idleAssets.Count(a =>
            {
                int mem = 0;
                if (!string.IsNullOrEmpty(a.RAM))
                {
                    var m = System.Text.RegularExpressions.Regex.Match(a.RAM, @"(\d+)\s*GB", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (m.Success && int.TryParse(m.Groups[1].Value, out int gb)) mem = gb;
                }
                return mem >= 16 || a.IsHardwareWin11Compatible;
            });

            lblIdleTotalCount.Text = $"{count} 件";
            lblIdleBuyPrice.Text = $"¥ {totalBuyPrice:N2}";
            lblIdleNetValue.Text = $"¥ {totalNetValue:N2}";
            lblHighSpecIdleCount.Text = $"{highSpecCount} 台";
        }

        private void BtnMatch_Click(object sender, RoutedEventArgs e)
        {
            if (_idleAssets.Count == 0)
            {
                MessageBox.Show("当前库房无闲置设备可供调拨！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string reqType = (cboReqType.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "不限类型";
            string reqMem = (cboReqMem.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "不限";

            int minMem = 0;
            if (reqMem.Contains("8")) minMem = 8;
            else if (reqMem.Contains("16")) minMem = 16;
            else if (reqMem.Contains("32")) minMem = 32;

            var candidates = _idleAssets.AsEnumerable();

            if (reqType != "不限类型")
            {
                candidates = candidates.Where(a => a.DeviceType != null && a.DeviceType.Contains(reqType));
            }

            if (minMem > 0)
            {
                candidates = candidates.Where(a =>
                {
                    if (string.IsNullOrEmpty(a.RAM)) return false;
                    var m = System.Text.RegularExpressions.Regex.Match(a.RAM, @"(\d+)\s*GB", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    return m.Success && int.TryParse(m.Groups[1].Value, out int gb) && gb >= minMem;
                });
            }

            // 按配置与成色评分：优先选择较新且满足要求的设备
            var best = candidates.OrderByDescending(a => a.BuyPrice ?? 0m).ThenByDescending(a => a.NetBookValue).FirstOrDefault();

            bool isFallback = false;
            if (best == null)
            {
                // 若严格要求未命中，标记降级备选并明确提示用户，避免误配低配机
                best = _idleAssets.OrderByDescending(a => a.BuyPrice ?? 0m).FirstOrDefault();
                isFallback = best != null;
            }

            if (best != null)
            {
                _matchedAsset = best;
                string prefix = isFallback ? "[降级备选 · 未完全满足筛选条件] " : "推荐调拨设备：";
                txtMatchHeadline.Text = $"{prefix}{best.SwNo} ({best.Model} | {best.Processor} | {best.RAM} | 存放:{best.Floor})";
                decimal savedAmount = best.BuyPrice.HasValue && best.BuyPrice.Value > 0 ? best.BuyPrice.Value : 4500m;
                txtMatchSavings.Text = $"调拨此闲置设备可直接盘活现有资产，建议优先调拨给 [{txtReqDept.Text.Trim()} - {txtReqOwner.Text.Trim()}]，预计节约采购资金约 ¥{savedAmount:N0} 元。";
                bdMatchResult.Visibility = Visibility.Visible;
                dgvIdleAssets.SelectedItem = best;
                dgvIdleAssets.ScrollIntoView(best);
            }
            else
            {
                bdMatchResult.Visibility = Visibility.Collapsed;
                MessageBox.Show("未找到符合筛选条件的闲置备选设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void BtnTransferMatched_Click(object sender, RoutedEventArgs e)
        {
            if (_matchedAsset == null) return;

            string targetOwner = txtReqOwner.Text.Trim();
            string targetDept = txtReqDept.Text.Trim();

            if (string.IsNullOrWhiteSpace(targetOwner))
            {
                targetOwner = InputDialog.Show(this, "请输入领用员工姓名：", "", "办理调拨领用") ?? "";
                if (string.IsNullOrWhiteSpace(targetOwner)) return;
            }

            if (string.IsNullOrWhiteSpace(targetDept))
            {
                targetDept = InputDialog.Show(this, "请输入领用部门：", _matchedAsset.Department ?? "", "领用部门", allowEmpty: true) ?? "";
            }

            var confirm = MessageBox.Show(
                $"确认将闲置设备【{_matchedAsset.SwNo}】调拨给员工【{targetOwner}】（部门：{targetDept}）吗？\n" +
                $"状态将自动更新为【在用】并记录资产流转日志。",
                "确认调拨",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前角色无权办理闲置资产调拨。", "权限限制", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                bool ok = await _repo.AllocateIdleAssetAsync(
                    _matchedAsset.SwNo, targetOwner, targetDept, CurrentUser.RealName ?? "IT管理员");
                if (!ok)
                {
                    MessageBox.Show($"调拨未完成：资产【{_matchedAsset.SwNo}】当前可能已被其他同事领用、不属于您管辖的厂区或已非闲置状态。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    await LoadDataAsync();
                    return;
                }

                MessageBox.Show($"调拨成功！资产【{_matchedAsset.SwNo}】已更新为在用状态，领用人：{targetOwner}。", "调拨完成", MessageBoxButton.OK, MessageBoxImage.Information);

                bdMatchResult.Visibility = Visibility.Collapsed;
                _matchedAsset = null;
                await LoadDataAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("调拨失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_idleAssets.Count == 0)
            {
                MessageBox.Show("当前无闲置数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog sfd = new()
            {
                Filter = "CSV 表格文件 (*.csv)|*.csv",
                FileName = $"闲置资产盘活与调拨建议台账_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() != true) return;

            try
            {
                StringBuilder sb = new();
                sb.AppendLine("资产编号,设备类型,品牌型号,处理器,内存,硬盘,采购原值(元),账面净值(元),存放位置,原使用人,原部门,状态");
                foreach (var a in _idleAssets)
                {
                    sb.AppendLine(string.Join(",",
                        CsvUtils.Escape(a.SwNo),
                        CsvUtils.Escape(a.DeviceType),
                        CsvUtils.Escape(a.Model),
                        CsvUtils.Escape(a.Processor),
                        CsvUtils.Escape(a.RAM),
                        CsvUtils.Escape(a.HardDisk),
                        (a.BuyPrice ?? 0m).ToString("F2"),
                        a.NetBookValue.ToString("F2"),
                        CsvUtils.Escape(a.Floor),
                        CsvUtils.Escape(a.OwnerName),
                        CsvUtils.Escape(a.Department),
                        CsvUtils.Escape(a.Status)
                    ));
                }

                File.WriteAllText(sfd.FileName, sb.ToString(), CsvUtils.Utf8Bom);
                MessageBox.Show("闲置资产调拨清单导出成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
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
