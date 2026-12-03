using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ClosedXML.Excel;
using ITAssetManager;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 生产网与物理隔离机台 U 盘离线资产采集与对账工作台 (方案 A：二字极简流 -> 采集)
    /// </summary>
    public partial class OfflineCollectionWindow : Window
    {
        private readonly OfflineAssetCollectorService _service = new();
        private readonly ObservableCollection<OfflineCollectItem> _items = new();
        private readonly List<OfflineCollectItem> _allLoadedItems = new();
        private string _currentDirectory = string.Empty;

        public OfflineCollectionWindow()
        {
            InitializeComponent();
            dgvItems.ItemsSource = _items;
            Loaded += OfflineCollectionWindow_Loaded;
        }

        private void OfflineCollectionWindow_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateKpiCounters();
        }

        #region 工具栏四字动作

        /// <summary>
        /// 制作工具：向工程师指定的 U 盘根目录导出全套免安装绿色离线采集包
        /// </summary>
        private void BtnExportTool_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFolderDialog
            {
                Title = "请选择制作导出 U 盘绿色采集工具包的目标文件夹（建议选择 U 盘根目录）："
            };

            if (ofd.ShowDialog() == true)
            {
                try
                {
                    string targetDir = ofd.FolderName;
                    _service.ExportCollectorPackage(targetDir);

                    MessageBox.Show(
                        $"【U 盘免安装绿色离线采集工具包制作成功】\n\n" +
                        $"📁 目标路径: {targetDir}\n\n" +
                        $"已生成文件清单：\n" +
                        $"  • 一键采集(Windows双击运行).bat (支持 XP/7/8/10/11 与工控平板)\n" +
                        $"  • 一键采集(Linux终端运行).sh   (支持 Ubuntu/CentOS/Debian/国产系统)\n" +
                        $"  • engine/collect_core.vbs     (零依赖 VBScript+WMI 核心引擎)\n" +
                        $"  • data/                       (结果存储目录)\n" +
                        $"  • 快速使用指南.txt             (车间运维操作指引)\n\n" +
                        $"操作指引：请将此 U 盘带到生产车间机台直接双击运行脚本，采集完毕后插回本机点击【选择目录】即可自动合流！",
                        "制作成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("制作工具包失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        /// <summary>
        /// 选择目录：扫描 U 盘中的 data 目录或根目录，解析全部 JSON 报告并比对台账
        /// </summary>
        private async void BtnSelectDir_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFolderDialog
            {
                Title = "选择存放离线采集报告的 U 盘 data 目录或 U 盘根目录："
            };

            if (ofd.ShowDialog() == true)
            {
                await LoadFromDirectoryAsync(ofd.FolderName);
            }
        }

        public async Task LoadFromDirectoryAsync(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath) || !Directory.Exists(directoryPath)) return;

            btnSelectDir.IsEnabled = false;
            lblStatusSummary.Text = "正在扫描并深度解析离线采集报告，智能比对存量台账...";
            _currentDirectory = directoryPath;
            lblCurrentDir.Text = "当前目录：" + directoryPath;

            try
            {
                var list = await _service.ScanOfflineDirectoryAsync(directoryPath);
                _allLoadedItems.Clear();
                _allLoadedItems.AddRange(list);

                ApplyFilterAndSearch();
                UpdateKpiCounters();

                lblStatusSummary.Text = $"扫描完成：共解析 {list.Count} 份离线资产报告。可勾选后点击【批量入库】完成合流。";

                if (list.Count == 0)
                {
                    MessageBox.Show($"在目录【{directoryPath}】下未找到有效的离线采集 JSON 报告。\n请确认机台采集脚本已正常运行并生成数据至 data 文件夹！",
                        "未找到报告", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("扫描解析失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                lblStatusSummary.Text = "扫描失败：" + ex.Message;
            }
            finally
            {
                btnSelectDir.IsEnabled = true;
            }
        }

        /// <summary>
        /// 批量入库：合流写入主台账，更新硬件配置并刷新实物核验打卡
        /// </summary>
        private async void BtnBatchImport_Click(object sender, RoutedEventArgs e)
        {
            var selected = _items.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("请先勾选需要入库的离线资产记录！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 🚨 全球 IT 审计防盗与减配拦截：
            var downgrades = selected.Where(x => x.IsUnauthorizedDowngrade).ToList();
            if (downgrades.Count > 0)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"【安全拦截】检测到勾选的入库记录中有 {downgrades.Count} 台设备存在【严重硬件私拆或非授权减配】嫌疑：\n");
                foreach (var d in downgrades.Take(5))
                {
                    sb.AppendLine($"• 主机: {d.HostName} (S/N: {d.HostSN})");
                    sb.AppendLine($"  风险明细: {d.DriftDetails}\n");
                }
                if (downgrades.Count > 5)
                {
                    sb.AppendLine($"... 等共 {downgrades.Count} 台设备\n");
                }
                sb.AppendLine("⚠️ 严密防盗守则：为杜绝高价值内存条、独显等配件被私自拔取后借由离线批量入库被“合法洗白”，建议先现场复核！");
                sb.AppendLine("是否确认为正常业务降配并强制合流？");

                var confirm = MessageBox.Show(sb.ToString(), "🚨 硬件防盗减配拦截警告", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (confirm != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            btnBatchImport.IsEnabled = false;
            lblStatusSummary.Text = "正在执行批量合流对账入库...";

            try
            {
                bool protect = chkProtectOwner.IsChecked == true;
                string op = CurrentUser.RealName ?? "IT管理员";
                var res = await _service.BatchImportAsync(selected, op, protect);

                MessageBox.Show(
                    $"【离线资产批量合流完成】\n\n" +
                    $"✨ 新增设备录入: {res.Added} 台\n" +
                    $"✅ 存量对账更新: {res.Updated} 台 (已自动标记【生产网隔离】并刷新现场核验打卡)\n" +
                    $"❌ 失败记录数: {res.Failed} 台",
                    "入库成功", MessageBoxButton.OK, MessageBoxImage.Information);

                // 重新刷新当前目录的比对状态
                if (!string.IsNullOrWhiteSpace(_currentDirectory))
                {
                    await LoadFromDirectoryAsync(_currentDirectory);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量入库异常：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnBatchImport.IsEnabled = true;
            }
        }

        /// <summary>
        /// 导出报告：将当前列表导出为 Excel 表格
        /// </summary>
        private void BtnExportReport_Click(object sender, RoutedEventArgs e)
        {
            if (_items.Count == 0)
            {
                MessageBox.Show("当前无数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new SaveFileDialog
            {
                Title = "导出离线巡检与硬件比对报表",
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx|CSV 逗号分隔文本 (*.csv)|*.csv",
                FileName = $"生产网离线资产巡检报告_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    using var wb = new XLWorkbook();
                    var ws = wb.Worksheets.Add("离线资产巡检清单");

                    string[] headers =
                    {
                        "对账状态", "资产编号", "主机名", "出厂序列号", "品牌", "型号",
                        "操作系统", "比对明细与审计预警", "内存容量", "CPU处理器",
                        "硬盘信息", "显卡", "IP地址", "MAC地址", "网络模式", "采集平台", "采集时间", "报告路径"
                    };

                    for (int i = 0; i < headers.Length; i++)
                    {
                        var cell = ws.Cell(1, i + 1);
                        cell.Value = headers[i];
                        cell.Style.Font.Bold = true;
                        cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E293B");
                        cell.Style.Font.FontColor = XLColor.White;
                    }

                    int row = 2;
                    foreach (var item in _items)
                    {
                        ws.Cell(row, 1).Value = item.Status;
                        ws.Cell(row, 2).Value = item.SwNo;
                        ws.Cell(row, 3).Value = item.HostName;
                        ws.Cell(row, 4).Value = item.HostSN;
                        ws.Cell(row, 5).Value = item.Brand;
                        ws.Cell(row, 6).Value = item.Model;
                        ws.Cell(row, 7).Value = item.OS;
                        ws.Cell(row, 8).Value = item.DriftDetails;
                        ws.Cell(row, 9).Value = item.RAM;
                        ws.Cell(row, 10).Value = item.Processor;
                        ws.Cell(row, 11).Value = item.HardDisk;
                        ws.Cell(row, 12).Value = item.VideoController;
                        ws.Cell(row, 13).Value = item.IPAddress;
                        ws.Cell(row, 14).Value = item.MacAddress;
                        ws.Cell(row, 15).Value = item.NetworkMode;
                        ws.Cell(row, 16).Value = item.CollectorPlatform;
                        ws.Cell(row, 17).Value = item.CollectedAt;
                        ws.Cell(row, 18).Value = item.FilePath;
                        row++;
                    }

                    ws.Columns().AdjustToContents();
                    wb.SaveAs(sfd.FileName);

                    MessageBox.Show($"报表已成功导出至：\n{sfd.FileName}", "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        /// <summary>
        /// 清空列表
        /// </summary>
        private void BtnClearList_Click(object sender, RoutedEventArgs e)
        {
            _allLoadedItems.Clear();
            _items.Clear();
            _currentDirectory = string.Empty;
            lblCurrentDir.Text = "当前目录：未加载";
            lblStatusSummary.Text = "列表已清空。";
            UpdateKpiCounters();
        }

        #endregion

        #region 筛选、搜索与全选

        private void CmbFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplyFilterAndSearch();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilterAndSearch();
        }

        private void BtnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            txtSearch.Text = string.Empty;
        }

        private void ChkSelectAll_Click(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox chk)
            {
                bool isChecked = chk.IsChecked == true;
                foreach (var item in _items)
                {
                    item.IsSelected = isChecked;
                }
                dgvItems.Items.Refresh();
            }
        }

        private void ApplyFilterAndSearch()
        {
            if (_allLoadedItems == null || txtSearch == null || _items == null || lblKpiTotal == null) return;

            string query = txtSearch.Text?.Trim() ?? string.Empty;
            int filterIdx = cmbFilter?.SelectedIndex ?? 0;

            var filtered = _allLoadedItems.AsEnumerable();

            // 状态筛选
            if (filterIdx == 1) filtered = filtered.Where(x => x.Status.Contains("新设备"));
            else if (filterIdx == 2) filtered = filtered.Where(x => x.Status.Contains("账实一致"));
            else if (filterIdx == 3) filtered = filtered.Where(x => x.Status.Contains("配置漂移"));
            else if (filterIdx == 4) filtered = filtered.Where(x => x.Status.Contains("减配预警"));

            // 关键字搜索
            if (!string.IsNullOrWhiteSpace(query))
            {
                filtered = filtered.Where(x =>
                    (x.HostName?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.HostSN?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.SwNo?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.Brand?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.Model?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.OS?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.IPAddress?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.MacAddress?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.Processor?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
                );
            }

            _items.Clear();
            foreach (var item in filtered)
            {
                _items.Add(item);
            }
        }

        private void UpdateKpiCounters()
        {
            if (lblKpiTotal == null || lblKpiNew == null || lblKpiMatched == null || lblKpiDrift == null || lblKpiDowngrade == null) return;

            int total = _allLoadedItems.Count;
            int newCount = _allLoadedItems.Count(x => x.Status.Contains("新设备"));
            int matched = _allLoadedItems.Count(x => x.Status.Contains("账实一致"));
            int drift = _allLoadedItems.Count(x => x.Status.Contains("配置漂移"));
            int downgrade = _allLoadedItems.Count(x => x.Status.Contains("减配预警"));

            lblKpiTotal.Text = total.ToString();
            lblKpiNew.Text = newCount.ToString();
            lblKpiMatched.Text = matched.ToString();
            lblKpiDrift.Text = drift.ToString();
            lblKpiDowngrade.Text = downgrade.ToString();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        #endregion
    }
}
