using System.Text.RegularExpressions;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// IT 资产盘点管理中心 - 全新旗舰交互版
    /// </summary>
    public partial class InventoryWindow : Window
    {
        private readonly InventoryRepository _inventoryRepository = new();
        private int _currentTaskId;
        private bool _isCurrentTaskFinished;

        /// <summary>当前任务全部明细缓存</summary>
        private List<InventoryDetailItem> _fullList = new();

        /// <summary>当前选中的状态分类过滤器（全部 / 待盘点 / 已盘点 / 疑丢失）</summary>
        private string _selectedFilter = "全部";

        public InventoryWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);

            // 非管理员隐藏管理操作
            if (!CurrentUser.IsAdmin)
            {
                btnCreateTask.Visibility = Visibility.Collapsed;
                btnFinishTask.Visibility = Visibility.Collapsed;
                btnDeleteTask.Visibility = Visibility.Collapsed;
                miMarkInventoried.Visibility = Visibility.Collapsed;
                miResetPending.Visibility = Visibility.Collapsed;
                miRemove.Visibility = Visibility.Collapsed;
                miMarkMissing.Visibility = Visibility.Collapsed;
                miCorrectOwner.Visibility = Visibility.Collapsed;
            }
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadTasksComboAsync();
        }

        // ==================== 任务选择与加载 ====================

        private async Task LoadTasksComboAsync()
        {
            cmbTasks.Items.Clear();
            DataTable dt = await _inventoryRepository.GetTasksAsync();

            if (dt != null && dt.Rows.Count > 0)
            {
                foreach (DataRow row in dt.Rows)
                {
                    string id = row["Task_ID"]?.ToString() ?? "0";
                    string name = row["Task_Name"]?.ToString() ?? "";
                    string status = row["STATUS"]?.ToString() ?? "进行中";
                    cmbTasks.Items.Add(new ComboBoxItem
                    {
                        Content = $"{name} (#{id})",
                        Tag = id
                    });
                }
                cmbTasks.SelectedIndex = 0; // 默认选中最新任务
            }
            else
            {
                _currentTaskId = 0;
                dgvInventory.ItemsSource = null;
                lblTaskTotal.Text = "-";
                lblInventoried.Text = "-";
                lblPending.Text = "-";
                lblMissing.Text = "-";
                lblProgress.Text = "0%";
                pbProgress.Value = 0;
                txtTaskStatusBadge.Text = "无任务";
                lblBottomSummary.Text = "暂无盘点任务，请点击右上方「+ 发起新盘点」";
            }
        }

        private async void CmbTasks_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbTasks.SelectedItem is not ComboBoxItem item) return;

            _currentTaskId = int.TryParse(item.Tag?.ToString(), out int id) ? id : 0;
            
            // 查询任务状态
            DataTable dt = await _inventoryRepository.GetTasksAsync();
            DataRow? currentTaskRow = dt?.AsEnumerable().FirstOrDefault(r => r["Task_ID"]?.ToString() == id.ToString());
            string status = currentTaskRow?["STATUS"]?.ToString() ?? "进行中";
            _isCurrentTaskFinished = status == "已完成";

            txtTaskStatusBadge.Text = _isCurrentTaskFinished ? "已归档" : "进行中";
            txtTaskStatusBadge.Foreground = _isCurrentTaskFinished
                ? (Brush)FindResource("MutedTextBrush")
                : (Brush)FindResource("BrushPrimary");
            bdTaskStatus.Background = _isCurrentTaskFinished
                ? (Brush)FindResource("BrushSurfaceHover")
                : (Brush)FindResource("BrushPrimaryDim");

            btnFinishTask.IsEnabled = !_isCurrentTaskFinished;
            txtScanInput.IsEnabled = !_isCurrentTaskFinished;
            txtScanInput.Text = "";
            bdScanFeedback.Visibility = Visibility.Collapsed;

            await LoadInventoryDataAsync();

            if (!_isCurrentTaskFinished)
            {
                txtScanInput.Focus();
            }
        }

        /// <summary>加载盘点明细 + 刷新 KPI 看板 + 进度条</summary>
        private async Task LoadInventoryDataAsync()
        {
            if (_currentTaskId == 0) return;

            DataTable dt = await _inventoryRepository.GetInventoryDetailsAsync(_currentTaskId);
            _fullList = new List<InventoryDetailItem>();
            if (dt != null)
            {
                foreach (DataRow row in dt.Rows)
                {
                    _fullList.Add(new InventoryDetailItem
                    {
                        SwNo = row["资产编号"]?.ToString() ?? "",
                        OwnerName = row["姓名"]?.ToString() ?? "",
                        Department = row["使用部门"]?.ToString() ?? "",
                        DeviceType = row["设备类型"]?.ToString() ?? "",
                        Model = row["型号"]?.ToString() ?? "",
                        ScanStatus = row["盘点状态"]?.ToString() ?? "待盘点",
                        ScanTime = row["盘点时间"]?.ToString() ?? "",
                        Operator = row["盘点人"]?.ToString() ?? ""
                    });
                }
            }

            int total = _fullList.Count;
            int inventoried = _fullList.Count(x => x.ScanStatus == "已盘点" || x.ScanStatus == "盘盈");
            int missing = _fullList.Count(x => x.ScanStatus == "疑丢失" || x.ScanStatus == "异常");
            int pending = total - inventoried - missing;
            if (pending < 0) pending = 0;

            lblTaskTotal.Text = total.ToString();
            lblInventoried.Text = inventoried.ToString();
            lblPending.Text = pending.ToString();
            lblMissing.Text = missing.ToString();

            // 进度条
            double progress = total > 0 ? (double)inventoried / total : 0;
            pbProgress.Value = progress;
            lblProgress.Text = total > 0 ? $"{(int)Math.Round(progress * 100.0)}%" : "0%";

            ApplyFilterAndSearch();
        }

        private void ApplyFilterAndSearch()
        {
            if (dgvInventory == null) return;
            string keyword = txtSearchTable?.Text?.Trim() ?? "";

            var filtered = _fullList.AsEnumerable();

            // 状态过滤
            if (_selectedFilter == "待盘点")
            {
                filtered = filtered.Where(x => x.ScanStatus == "待盘点");
            }
            else if (_selectedFilter == "已盘点")
            {
                filtered = filtered.Where(x => x.ScanStatus == "已盘点" || x.ScanStatus == "盘盈");
            }
            else if (_selectedFilter == "疑丢失")
            {
                filtered = filtered.Where(x => x.ScanStatus == "疑丢失" || x.ScanStatus == "异常");
            }

            // 关键字即时搜索
            if (!string.IsNullOrEmpty(keyword))
            {
                filtered = filtered.Where(x =>
                    x.SwNo.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    x.OwnerName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    x.Department.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    x.DeviceType.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    x.Model.Contains(keyword, StringComparison.OrdinalIgnoreCase));
            }

            var resultList = filtered.ToList();
            dgvInventory.ItemsSource = resultList;

            if (lblBottomSummary != null)
            {
                string progressText = lblProgress?.Text ?? "0%";
                lblBottomSummary.Text = $"共 {_fullList.Count} 条记录 · 当前筛选显示 {resultList.Count} 条 · 盘点完成率 {progressText}";
            }
        }

        private void FilterTab_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag)
            {
                _selectedFilter = tag;
                ApplyFilterAndSearch();
            }
        }

        private void TxtSearchTable_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilterAndSearch();
        }

        // ==================== 发起/归档/删除任务 ====================

        private async void BtnCreateTask_Click(object sender, RoutedEventArgs e)
        {
            string? taskName = InputDialog.Show(this, "请输入新的盘点任务名称：",
                $"{DateTime.Now:yyyy年MM月} IT资产盘点");
            if (string.IsNullOrEmpty(taskName)) return;

            btnCreateTask.IsEnabled = false;
            try
            {
                int newTaskId = await _inventoryRepository.CreateTaskAsync(taskName, CurrentUser.RealName ?? "IT管理员");
                if (newTaskId > 0)
                {
                    MessageBox.Show($"盘点任务【{taskName}】发起成功！已全量载入待盘点资产。", "成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadTasksComboAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("发起新盘点失败：" + ex.Message, "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnCreateTask.IsEnabled = true;
            }
        }

        private async void BtnFinishTask_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTaskId == 0) return;

            MessageBoxResult result = MessageBox.Show("确定要归档结束当前盘点任务吗？归档后将锁定数据并不能继续扫码盘点。",
                "归档确认", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;

            bool success = await _inventoryRepository.FinishTaskAsync(_currentTaskId);
            if (success)
            {
                MessageBox.Show("盘点任务已成功归档！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadTasksComboAsync();
            }
        }

        private async void BtnDeleteTask_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTaskId == 0) return;

            MessageBoxResult result = MessageBox.Show(
                $"警告：确定要删除当前的整个盘点批次（Task_ID: {_currentTaskId}）及其所有明细吗？删除后不可恢复！",
                "删除确认", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;

            bool success = await _inventoryRepository.DeleteTaskBatchAsync(_currentTaskId);
            if (success)
            {
                MessageBox.Show("该盘点任务已彻底删除！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadTasksComboAsync();
            }
        }

        // ==================== 扫码/回车录入 ====================

        
        /// <summary>
        /// 智能穿透解析扫码输入内容 (支持二维码 URL、名片文本、原厂序列号反查与标准编号)
        /// </summary>
        private string ResolveScannedSwNo(string rawScan)
        {
            if (string.IsNullOrWhiteSpace(rawScan)) return "";
            string clean = rawScan.Trim();

            // 1. 如果包含 URL 路由 /m/asset/{SwNo}
            var mUrl = Regex.Match(clean, @"/m/asset/([A-Za-z0-9_\-]+)", RegexOptions.IgnoreCase);
            if (mUrl.Success) return mUrl.Groups[1].Value.Trim();

            // 2. 如果包含中文名片卡标签 "资产编号：{SwNo}"
            var mLabel = Regex.Match(clean, @"资产编号[：:]\s*([A-Za-z0-9_\-]+)");
            if (mLabel.Success) return mLabel.Groups[1].Value.Trim();

            // 3. 直接在当前清单中匹配 SwNo
            if (_fullList.Any(x => string.Equals(x.SwNo, clean, StringComparison.OrdinalIgnoreCase)))
                return clean;

            // 4. 如果扫到的是原厂出厂序列号，尝试在清单中比对
            var bySn = _fullList.FirstOrDefault(x => string.Equals(x.Model, clean, StringComparison.OrdinalIgnoreCase));
            if (bySn != null) return bySn.SwNo;

            return clean;
        }

        private async void TxtScanInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;

            if (_isCurrentTaskFinished)
            {
                System.Media.SystemSounds.Hand.Play();
                MessageBox.Show("当前盘点批次已归档结束，无法继续扫码！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                txtScanInput.Clear();
                return;
            }

            string rawInput = txtScanInput.Text.Trim();
            txtScanInput.Clear();

            if (string.IsNullOrEmpty(rawInput) || _currentTaskId == 0) return;

            // 智能穿透提取资产编号 (兼容 URL / 中文卡片文本 / 序列号SN反查 / 纯SW_No)
            string swNo = ResolveScannedSwNo(rawInput);

            bool exists = await _inventoryRepository.IsAssetInTaskAsync(_currentTaskId, swNo);

            // 盘盈处理：不在预设清单中，询问是否快捷补录
            if (!exists)
            {
                System.Media.SystemSounds.Exclamation.Play();
                MessageBoxResult ask = MessageBox.Show(
                    $"资产【{swNo}】不在本次预设清单中。\n\n是否作为【盘盈资产】直接补录并标记为已盘点？",
                    "盘盈资产", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (ask == MessageBoxResult.Yes)
                {
                    await _inventoryRepository.AddProfitAssetAsync(_currentTaskId, swNo, CurrentUser.RealName ?? "IT运维");
                    ShowScanFeedback($"✓ 盘盈已录入: {swNo}");
                    await LoadInventoryDataAsync();
                }
                return;
            }

            bool success = await _inventoryRepository.MarkInventoriedAsync(_currentTaskId, swNo, CurrentUser.RealName ?? "IT运维");
            if (success)
            {
                System.Media.SystemSounds.Asterisk.Play();
                var item = _fullList.FirstOrDefault(x => string.Equals(x.SwNo, swNo, StringComparison.OrdinalIgnoreCase));
                string hint = item != null ? $"{swNo} ({item.OwnerName} - {item.Department})" : swNo;
                ShowScanFeedback($"✓ 已盘点: {hint}");
                await LoadInventoryDataAsync();
            }
        }

        private void ShowScanFeedback(string message)
        {
            txtScanFeedback.Text = message;
            bdScanFeedback.Visibility = Visibility.Visible;
        }

        // ==================== 右键菜单操作 ====================

        private List<InventoryDetailItem> GetSelectedRows()
        {
            return dgvInventory.SelectedItems.OfType<InventoryDetailItem>().ToList();
        }

        /// <summary>双击行 = 打开该资产的台账详情/编辑窗口；双击列头 = 自适应列宽</summary>
        private void DgvInventory_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            UiHelper.HandleDataGridDoubleClick<InventoryDetailItem>(dgvInventory, e, row =>
            {
                if (string.IsNullOrEmpty(row.SwNo)) return;
                new AssetEditWindow(row.SwNo).ShowDialogCentered(this);
            });
        }

        private async void MiMarkInventoried_Click(object sender, RoutedEventArgs e)
        {
            if (_isCurrentTaskFinished) return;
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;

            foreach (var r in rows)
            {
                await _inventoryRepository.MarkInventoriedAsync(_currentTaskId, r.SwNo, CurrentUser.RealName ?? "IT运维");
            }
            await LoadInventoryDataAsync();
        }

        private async void MiResetPending_Click(object sender, RoutedEventArgs e)
        {
            if (_isCurrentTaskFinished) return;
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;

            foreach (var r in rows)
            {
                await _inventoryRepository.ResetToPendingAsync(_currentTaskId, r.SwNo);
            }
            await LoadInventoryDataAsync();
        }

        private async void MiRemove_Click(object sender, RoutedEventArgs e)
        {
            if (_isCurrentTaskFinished) return;
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;

            string confirmText = rows.Count == 1
                ? $"确定要将设备【{rows[0].SwNo}】从本次盘点清单中彻底剔除吗？"
                : $"确定要将选中的 {rows.Count} 台设备从本次盘点清单中彻底剔除吗？";

            MessageBoxResult ask = MessageBox.Show(confirmText, "剔除确认", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (ask != MessageBoxResult.Yes) return;

            foreach (var r in rows)
            {
                await _inventoryRepository.RemoveDetailAsync(_currentTaskId, r.SwNo);
            }
            await LoadInventoryDataAsync();
        }

        private async void MiMarkMissing_Click(object sender, RoutedEventArgs e)
        {
            if (_isCurrentTaskFinished) return;
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;

            string confirmText = rows.Count == 1
                ? $"确定要将设备【{rows[0].SwNo}】标记为【疑丢失/异常】吗？"
                : $"确定要将选中的 {rows.Count} 台设备标记为【疑丢失/异常】吗？";

            MessageBoxResult ask = MessageBox.Show(confirmText, "标记确认", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (ask != MessageBoxResult.Yes) return;

            foreach (var r in rows)
            {
                await _inventoryRepository.MarkMissingAsync(_currentTaskId, r.SwNo, CurrentUser.RealName ?? "IT运维");
            }
            await LoadInventoryDataAsync();
        }

        private async void MiCreateTicket_Click(object sender, RoutedEventArgs e)
        {
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;

            string confirmPrompt = rows.Count == 1
                ? $"确定要为盘亏/异常设备【{rows[0].SwNo}】自动生成现场排查工单吗？"
                : $"确定要为选中的 {rows.Count} 台盘亏/异常设备批量生成现场排查工单吗？";

            if (MessageBox.Show(confirmPrompt, "生成排查工单", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            var woRepo = new WorkOrderRepository();
            int createdCount = 0;
            string op = CurrentUser.RealName ?? "IT运维";

            foreach (var r in rows)
            {
                bool ok = await woRepo.AddWorkOrderAsync(
                    r.SwNo,
                    string.IsNullOrWhiteSpace(r.OwnerName) ? "现场盘点组" : r.OwnerName,
                    "资产盘点差异",
                    $"【实物盘点差异待查】：任务批次 [{_currentTaskId}] 核验未找到该设备。登记部门: [{r.Department}]，登记责任人: [{r.OwnerName}]。需运维工程师现场核实物理位置与使用状态。",
                    false,
                    "",
                    "盘点异常, 盘亏待查",
                    op);
                if (ok) createdCount++;
            }

            MessageBox.Show($"已成功生成 {createdCount} 张现场排查工单，已联动推送至工单大盘！", "工单已建立",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MiQuickRegister_Click(object sender, RoutedEventArgs e)
        {
            var rows = GetSelectedRows();
            string targetSwNo = rows.Count > 0 ? rows[0].SwNo : "";
            var editWin = new AssetEditWindow(targetSwNo);
            editWin.ShowDialogCentered(this);
        }

        private void MiLocateLedger_Click(object sender, RoutedEventArgs e)
        {
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;
            ITAssetManager.Wpf.Utils.AppNavigation.LocateAssetInLedger(rows[0].SwNo);
        }

        private async void MiCorrectOwner_Click(object sender, RoutedEventArgs e)
        {
            if (_isCurrentTaskFinished) return;
            var rows = GetSelectedRows();
            if (rows.Count == 0) return;
            var row = rows[0];

            string? newOwner = InputDialog.Show(this, $"正在为设备【{row.SwNo}】修正责任人：", row.OwnerName);
            if (string.IsNullOrEmpty(newOwner) || newOwner == row.OwnerName) return;

            string? newDept = InputDialog.Show(this, $"请输入【{newOwner}】所在的新部门：", "ICT");
            if (string.IsNullOrEmpty(newDept)) return;

            bool success = await _inventoryRepository.CorrectOwnerAndDeptAsync(
                row.SwNo, newOwner, newDept, CurrentUser.RealName ?? "IT运维");
            if (success)
            {
                MessageBox.Show("资产责任人与部门已修正！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadInventoryDataAsync();
            }
        }

        // ==================== 导出 CSV 报告 ====================

        private void BtnExportReport_Click(object sender, RoutedEventArgs e)
        {
            if (dgvInventory.Items.Count == 0)
            {
                MessageBox.Show("当前无盘点数据可供导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"IT资产盘点报告_Task{_currentTaskId}_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() != true) return;

            try
            {
                using (StreamWriter sw = new StreamWriter(sfd.FileName, false, CsvUtils.Utf8Bom))
                {
                    sw.WriteLine("资产编号,责任人,使用部门,设备类型,型号,盘点状态,盘点时间,盘点人");

                    foreach (InventoryDetailItem row in dgvInventory.Items)
                    {
                        sw.WriteLine(string.Join(",",
                            CsvUtils.Escape(row.SwNo), CsvUtils.Escape(row.OwnerName), CsvUtils.Escape(row.Department), CsvUtils.Escape(row.DeviceType),
                            CsvUtils.Escape(row.Model), CsvUtils.Escape(row.ScanStatus), CsvUtils.Escape(row.ScanTime), CsvUtils.Escape(row.Operator)));
                    }
                }
                MessageBox.Show("盘点分析报告导出成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败，原因：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnMobileInventory_Click(object sender, RoutedEventArgs e)
        {
            string hostIp = "127.0.0.1";
            try
            {
                var ips = System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName());
                var local = ips.FirstOrDefault(ip => ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(ip));
                if (local != null) hostIp = local.ToString();
            }
            catch { }

            string mobileUrl = $"http://{hostIp}:5188/mobile/inventory";
            var result = MessageBox.Show(
                $"📱 移动端自适应扫码盘点门户\n\n" +
                $"请在智能手机、iPad 或 PDA 浏览器中访问以下局域网链接：\n\n" +
                $"{mobileUrl}\n\n" +
                $"★ 特性：支持手机摄像头实时扫码识读条码/二维码、在线核对使用人与位置、即时更新盘点状态。\n\n" +
                $"是否立即在默认浏览器中打开该移动盘点页面？",
                "移动端扫码盘点入口",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = mobileUrl,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show("打开浏览器失败：" + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void BtnPrintLabels_Click(object sender, RoutedEventArgs e)
        {
            var rows = dgvInventory.ItemsSource as List<InventoryDetailItem>;
            if (rows == null || rows.Count == 0)
            {
                MessageBox.Show("当前盘点任务暂无资产明细可打印！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var assets = rows.Select(r => new Asset
            {
                SwNo = r.SwNo,
                DeviceType = r.DeviceType,
                Model = r.Model,
                OwnerName = r.OwnerName,
                Department = r.Department
            }).ToList();

            new LabelPrintWindow(assets).ShowDialogCentered(this);
        }
    }

    /// <summary>盘点明细行模型（支持现代胶囊状态徽章配色）</summary>
    public class InventoryDetailItem
    {
        public string SwNo { get; set; } = "";
        public string OwnerName { get; set; } = "";
        public string Department { get; set; } = "";
        public string DeviceType { get; set; } = "";
        public string Model { get; set; } = "";
        public string ScanStatus { get; set; } = "待盘点";
        public string ScanTime { get; set; } = "";
        public string Operator { get; set; } = "";

        public string StatusBg => ScanStatus switch
        {
            "已盘点" => "#1810B981", // 浅绿
            "待盘点" => "#18F59E0B", // 浅黄
            "疑丢失" => "#18EF4444", // 浅红
            "异常" => "#18EF4444",
            "盘盈" => "#188B5CF6",   // 浅紫
            _ => "#1894A3B8"
        };

        public string StatusFg => ScanStatus switch
        {
            "已盘点" => "#10B981",
            "待盘点" => "#D97706",
            "疑丢失" => "#EF4444",
            "异常" => "#EF4444",
            "盘盈" => "#8B5CF6",
            _ => "#64748B"
        };
    }
}