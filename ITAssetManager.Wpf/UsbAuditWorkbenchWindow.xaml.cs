using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 全网移动存储合规与取证审计大盘 (DLP &amp; USB Forensics Workbench)
    /// </summary>
    public partial class UsbAuditWorkbenchWindow : Window
    {
        private readonly UsbRepository _usbRepo = new();
        private readonly WorkOrderRepository _workOrderRepo = new();
        private List<UsbAuditRecord> _currentRecords = new();
        private bool _isInitialized;

        public UsbAuditWorkbenchWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _isInitialized = true;
            await LoadDataAsync();
        }

        private async Task LoadDataAsync()
        {
            try
            {
                // 1. 加载 KPI 态势大盘统计
                UsbAuditStats stats = await _usbRepo.GetUsbAuditStatsAsync();
                TxtKpiActive.Text = stats.RecentActiveCount.ToString();
                TxtKpiUnauthorized.Text = stats.UnauthorizedCount.ToString();
                TxtKpiLargeDrive.Text = stats.LargeDriveCount.ToString();
                TxtKpiHosts.Text = stats.TotalHosts.ToString();
                TxtKpiWhitelist.Text = stats.AuthorizedWhitelistCount.ToString();

                // 2. 加载明细数据
                string? filterCategory = GetCurrentFilterCategory();
                string keyword = TxtSearch.Text.Trim();

                _currentRecords = await _usbRepo.GetAllUsbAuditRecordsAsync(keyword, filterCategory);
                if (ChkSuppressNoise?.IsChecked == true)
                {
                    _currentRecords = _currentRecords.Where(r => !r.IsPeripheralNoise).ToList();
                }
                DgvUsbLogs.ItemsSource = _currentRecords;

                TxtSelectedSummary.Text = $"当前共展示 {_currentRecords.Count} 条移动介质取证记录（全网已登记总日志 {stats.TotalRecords} 条）";
            }
            catch (Exception ex)
            {
                MessageBox.Show("载入移动存储审计数据失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void ChkSuppressNoise_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized) return;
            await LoadDataAsync();
        }

        private string? GetCurrentFilterCategory()
        {
            if (RbFilterUnauthorized?.IsChecked == true) return "unauthorized";
            if (RbFilterLargeDrive?.IsChecked == true) return "largeDrive";
            if (RbFilterRecentActive?.IsChecked == true) return "recentActive";
            if (RbFilterAuthorized?.IsChecked == true) return "authorized";
            return null; // 全部
        }

        private async void FilterRadio_Checked(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized) return;
            await LoadDataAsync();
        }

        private void KpiActive_Click(object sender, RoutedEventArgs e)
        {
            RbFilterRecentActive.IsChecked = true;
        }

        private void KpiUnauthorized_Click(object sender, RoutedEventArgs e)
        {
            RbFilterUnauthorized.IsChecked = true;
        }

        private void KpiLargeDrive_Click(object sender, RoutedEventArgs e)
        {
            RbFilterLargeDrive.IsChecked = true;
        }

        private void KpiHosts_Click(object sender, RoutedEventArgs e)
        {
            RbFilterAll.IsChecked = true;
        }

        private void KpiWhitelist_Click(object sender, RoutedEventArgs e)
        {
            RbFilterAuthorized.IsChecked = true;
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        private async void BtnSearch_Click(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        private async void TxtSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await LoadDataAsync();
            }
        }

        private void DgvUsbLogs_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DgvUsbLogs.SelectedItem is UsbAuditRecord sel)
            {
                TxtSelectedSummary.Text = $"已选中：【{sel.DeviceName}】(S/N: {sel.DeviceSerial}) · 终端: {sel.HostName} ({sel.SwNo}) · 使用人: {sel.OwnerName} · 判定: {sel.StatusBadge}";
            }
            else
            {
                TxtSelectedSummary.Text = $"当前共展示 {_currentRecords.Count} 条记录，请选中一条记录执行处置";
            }
        }

        private async void BtnAddWhitelist_Click(object sender, RoutedEventArgs e)
        {
            if (DgvUsbLogs.SelectedItem is not UsbAuditRecord sel)
            {
                MessageBox.Show("请先在表格中选中要纳管的移动存储设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (sel.IsAuthorized)
            {
                MessageBox.Show($"该介质【{sel.DeviceName}】(S/N: {sel.DeviceSerial}) 已经是企业合规白名单介质！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var ans = MessageBox.Show(
                $"确认将以下移动介质纳入企业官方受控白名单？\n\n" +
                $"设备型号：{sel.DeviceName}\n" +
                $"硬件序列号：{sel.DeviceSerial}\n" +
                $"归属领用人：{sel.OwnerName} ({sel.Department})\n" +
                $"当前终端：{sel.HostName} ({sel.SwNo})\n\n" +
                "纳入白名单后，全网安全审计将视其为官方授权介质，不再产生违规报警。",
                "纳入白名单确认",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (ans == MessageBoxResult.Yes)
            {
                try
                {
                    var device = new AuthorizedUsbDevice
                    {
                        DeviceSerial = sel.DeviceSerial,
                        DeviceName = string.IsNullOrWhiteSpace(sel.DeviceName) ? "企业受控U盘" : sel.DeviceName,
                        Capacity = sel.IsLargeExternalDrive ? "移动硬盘" : "U盘",
                        AssignedTo = sel.OwnerName,
                        Department = sel.Department,
                        SecurityLevel = "受控读写",
                        Operator = CurrentUser.RealName ?? "Admin",
                        Remark = $"从终端 {sel.HostName} ({sel.SwNo}) 审计记录直接纳入纳管"
                    };

                    bool ok = await _usbRepo.SaveAuthorizedUsbDeviceAsync(device, CurrentUser.RealName ?? "Admin");
                    if (ok)
                    {
                        MessageBox.Show($"介质【{sel.DeviceName}】已成功加入白名单！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                        await LoadDataAsync();
                    }
                    else
                    {
                        MessageBox.Show("登记白名单失败，请检查数据库连接。", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Error("UsbAuditWorkbenchWindow.BtnAddWhitelist_Click", ex);
                    MessageBox.Show("登记白名单失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void BtnCreateWorkOrder_Click(object sender, RoutedEventArgs e)
        {
            if (DgvUsbLogs.SelectedItem is not UsbAuditRecord sel)
            {
                MessageBox.Show("请先在表格中选中一条移动存储接入记录！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                string category = "数据安全/USB违规";
                string symptom = $"[USB安全合规工单] 终端 {sel.HostName} (资产编号:{sel.SwNo} / 使用人:{sel.OwnerName} / 部门:{sel.Department}) 检测到违规接入外来移动介质：【{sel.DeviceName}】(S/N: {sel.DeviceSerial})，介质形态: {sel.StorageTypeCategory}，首次接入: {sel.FirstConnectedDisplay}，最近接入: {sel.LastConnectedDisplay}。";
                string solution = "待合规排查：请联系使用人核实该外来移动介质用途及拷贝资料范围；若属违规私接，请现场收缴介质并下发强制只读防泄密策略。";

                bool ok = await _workOrderRepo.AddWorkOrderAsync(
                    sel.SwNo,
                    CurrentUser.RealName ?? "系统安全审计",
                    category,
                    symptom,
                    false,
                    solution,
                    "USB,移动硬盘,数据防泄密,外来介质",
                    "IT运维组");
                if (ok)
                {
                    MessageBox.Show(
                        $"已成功为终端 {sel.HostName} ({sel.SwNo}) 生成【安全合规排查工单】！\n\n" +
                        $"工单分类：{category}\n" +
                        $"排障说明已同步至服务台工单大厅，便于 IT 运维人员跟进闭环。",
                        "工单生成成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("生成排查工单失败，请检查工单表状态。", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("UsbAuditWorkbenchWindow.BtnCreateWorkOrder_Click", ex);
                MessageBox.Show("派发工单失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSetReadOnly_Click(object sender, RoutedEventArgs e)
        {
            var (ok, msg) = UsbPolicyService.SetPolicyMode(UsbPolicyMode.ReadOnly);
            if (ok)
            {
                MessageBox.Show("已成功下发【🛡️ 强制只读防泄密】策略！\n\n系统已启用注册表 WriteProtect 写入锁：\n所有插入的移动介质只允许查阅资料，严禁向外拷出任何公司数据。",
                    "策略下发成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("策略下发失败：" + msg, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnSetBlocked_Click(object sender, RoutedEventArgs e)
        {
            var (ok, msg) = UsbPolicyService.SetPolicyMode(UsbPolicyMode.Blocked);
            if (ok)
            {
                MessageBox.Show("已成功下发【⛔ 彻底禁用移动存储】策略！\n\n系统已将 USBSTOR 驱动启动项禁用：\n所有移动硬盘与U盘插入后将被物理阻断不识别，鼠标键盘网卡不受影响。",
                    "策略下发成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("策略下发失败：" + msg, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnSetNormal_Click(object sender, RoutedEventArgs e)
        {
            var (ok, msg) = UsbPolicyService.SetPolicyMode(UsbPolicyMode.Normal);
            if (ok)
            {
                MessageBox.Show("已成功恢复【🟢 正常放行】模式！\n移动存储介质已解除写入保护或禁用。",
                    "策略下发成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("策略恢复失败：" + msg, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async void BtnWhitelist_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var list = await _usbRepo.GetAuthorizedUsbDevicesAsync();
                var sb = new StringBuilder();
                sb.AppendLine($"【企业受信移动存储白名单列表（共 {list.Count} 块）】");
                sb.AppendLine("--------------------------------------------------------------------------------");
                if (list.Count == 0)
                {
                    sb.AppendLine("当前暂无白名单登记介质。可在审计大盘选中介质后点击「加白名单」快速登记。");
                }
                else
                {
                    foreach (var item in list)
                    {
                        sb.AppendLine($"• [{item.SecurityLevel}] {item.DeviceName} (S/N: {item.DeviceSerial}) · 领用人: {item.AssignedTo} ({item.Department}) · 录入时间: {item.CreatedAt:yyyy-MM-dd}");
                    }
                }
                MessageBox.Show(sb.ToString(), "企业官方移动存储白名单", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("查看白名单失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_currentRecords.Count == 0)
            {
                MessageBox.Show("当前暂无审计记录可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "导出全网移动存储合规与取证审计报告",
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"全网移动存储审计报告_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };

            Window? ownerWin = IsVisible ? this : Application.Current?.MainWindow;
            bool? picked = ownerWin != null && ownerWin.IsVisible ? dlg.ShowDialog(ownerWin) : dlg.ShowDialog();
            if (picked == true)
            {
                try
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("资产编号,使用人,所属部门,厂区,计算机名,IP地址,介质形态,设备商业名称/型号,盘符/卷标,硬件物理序列号(S/N),合规判定,活跃状态,首次接入时间,最近插拔时间,最后操作账号");
                    foreach (var r in _currentRecords)
                    {
                        sb.AppendLine($"\"{EscapeCsv(r.SwNo)}\",\"{EscapeCsv(r.OwnerName)}\",\"{EscapeCsv(r.Department)}\",\"{EscapeCsv(r.Site)}\",\"{EscapeCsv(r.HostName)}\",\"{EscapeCsv(r.IpAddress)}\",\"{EscapeCsv(r.StorageTypeCategory)}\",\"{EscapeCsv(r.DeviceName)}\",\"{EscapeCsv(r.VolumeLabel)}\",\"{EscapeCsv(r.DeviceSerial)}\",\"{EscapeCsv(r.StatusBadge)}\",\"{EscapeCsv(r.MountStateBadge)}\",\"{EscapeCsv(r.FirstConnectedDisplay)}\",\"{EscapeCsv(r.LastConnectedDisplay)}\",\"{EscapeCsv(r.LastUser)}\"");
                    }
                    File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
                    MessageBox.Show($"审计报告导出成功！\n文件保存在：{dlg.FileName}", "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private static string EscapeCsv(string? val) => (val ?? "").Replace("\"", "\"\"");
    }
}
