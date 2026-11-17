using System;
using System.Data;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// IT 服务台工单全景大厅与工作台（ITSM Service Desk Workbench）
    /// 支持全部报修工单查询、状态过滤、办结更新对策与导出。
    /// </summary>
    public partial class WorkOrderWorkbenchWindow : Window
    {
        private readonly WorkOrderRepository _workOrderRepository = new();
        private readonly AssetRepository _assetRepository = new();
        private bool _isInitialized = false;

        public WorkOrderWorkbenchWindow()
        {
            InitializeComponent();
            Utils.GridLayoutStore.Register(this);
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (_isInitialized) return;

            cmbCategory.ItemsSource = new[]
            {
                "全部", "软件报错", "硬件故障", "网络连接", "系统蓝屏",
                "打印机/外设", "账号权限", "其他"
            };
            cmbCategory.SelectedIndex = 0;

            cmbStatus.ItemsSource = new[] { "全部", "待跟进", "已解决" };
            cmbStatus.SelectedIndex = 0;

            _isInitialized = true;
            await LoadWorkOrdersAsync();
        }

        public async Task LoadWorkOrdersAsync()
        {
            try
            {
                lblStatus.Text = "正在加载工单数据...";
                string keyword = txtKeyword.Text.Trim();
                string category = cmbCategory.SelectedItem?.ToString() ?? "全部";
                string status = cmbStatus.SelectedItem?.ToString() ?? "全部";

                bool? isResolved = status switch
                {
                    "已解决" => true,
                    "待跟进" => false,
                    _ => null
                };

                DataTable dt = await _workOrderRepository.GetAllWorkOrdersAsync(
                    category: category == "全部" ? null : category,
                    isResolved: isResolved,
                    keyword: string.IsNullOrEmpty(keyword) ? null : keyword,
                    limit: 500
                );

                dgvWorkOrders.ItemsSource = dt.DefaultView;

                // 统计数据
                int total = dt.Rows.Count;
                int resolved = 0;
                int pending = 0;

                foreach (DataRow row in dt.Rows)
                {
                    if (row["IsResolved"] != DBNull.Value && Convert.ToBoolean(row["IsResolved"]))
                    {
                        resolved++;
                    }
                    else
                    {
                        pending++;
                    }
                }

                lblTotalTickets.Text = total.ToString();
                lblPendingTickets.Text = pending.ToString();
                lblResolvedTickets.Text = resolved.ToString();
                double rate = total > 0 ? (resolved * 100.0 / total) : 0.0;
                lblResolutionRate.Text = $"{rate:F1}%";

                lblStatus.Text = $"共查询到 {total} 条工单记录（待跟进 {pending} 条，已闭环 {resolved} 条）";
            }
            catch (Exception ex)
            {
                lblStatus.Text = "加载失败：" + ex.Message;
                MessageBox.Show("加载工单列表异常：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadWorkOrdersAsync();
        }

        private async void TxtKeyword_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await LoadWorkOrdersAsync();
            }
        }

        private async void CmbFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            await LoadWorkOrdersAsync();
        }

        private async void BtnNewOrder_Click(object sender, RoutedEventArgs e)
        {
            var win = new WorkOrderWindow();
            if (win.ShowDialogCentered() == true)
            {
                await LoadWorkOrdersAsync();
            }
        }

        private async void BtnResolveOrder_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is DataRowView rowView)
            {
                int ticketId = Convert.ToInt32(rowView["TicketId"]);
                string swNo = rowView["SwNo"]?.ToString() ?? "";
                string existingSolution = rowView["Solution"]?.ToString() ?? "";

                string prompt = string.IsNullOrEmpty(swNo)
                    ? $"工单 #{ticketId}：请输入排障处置对策与解决方案："
                    : $"工单 #{ticketId} (关联资产 {swNo})：请输入排障对策与解决方案：";

                string? solution = InputDialog.Show(this, prompt, string.IsNullOrWhiteSpace(existingSolution) ? "故障已排查修复并验证通过。" : existingSolution);
                if (solution == null) return; // 用户取消

                bool ok = await _workOrderRepository.ResolveWorkOrderAsync(ticketId, solution.Trim(), CurrentUser.RealName ?? "IT运维");
                if (ok)
                {
                    await LoadWorkOrdersAsync();
                }
                else
                {
                    MessageBox.Show("更新工单失败，请重试。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (dgvWorkOrders.ItemsSource is not DataView dv || dv.Count == 0)
            {
                MessageBox.Show("当前无工单数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SaveFileDialog sfd = new()
            {
                Title = "导出工单清单",
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"IT服务台工单_{DateTime.Now:yyyyMMdd_HHmm}.csv"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("工单号,报修时间,关联资产,报修人,问题分类,故障现象,解决状态,处置方案,处理人");
                    foreach (DataRowView row in dv)
                    {
                        sb.AppendLine(string.Join(",",
                            EscapeCsv(row["TicketId"]),
                            EscapeCsv(row["RepairDate"]),
                            EscapeCsv(row["SwNo"]),
                            EscapeCsv(row["Requester"]),
                            EscapeCsv(row["Category"]),
                            EscapeCsv(row["Symptom"]),
                            EscapeCsv(row["StatusText"]),
                            EscapeCsv(row["Solution"]),
                            EscapeCsv(row["Handler"])
                        ));
                    }

                    File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
                    MessageBox.Show("工单列表已成功导出！", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出异常：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private static string EscapeCsv(object? val)
        {
            if (val == null || val == DBNull.Value) return "\"\"";
            string s = val.ToString() ?? "";
            return $"\"{s.Replace("\"", "\"\"")}\"";
        }

        private async void DgvWorkOrders_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgvWorkOrders.SelectedItem is DataRowView rowView)
            {
                string swNo = rowView["SwNo"]?.ToString() ?? "";
                string symptom = rowView["Symptom"]?.ToString() ?? "";
                string category = rowView["IssueCategory"]?.ToString() ?? "";
                txtAssetSwNoBadge.Text = string.IsNullOrEmpty(swNo) ? "未关联资产编号" : swNo;

                // 智能关联推荐匹配的 SOP 手册
                _ = LoadRecommendedSopsForOrderAsync(symptom, category);

                if (!string.IsNullOrWhiteSpace(swNo))
                {
                    try
                    {
                        var asset = await _assetRepository.GetAssetBySwNoAsync(swNo);
                        if (asset != null)
                        {
                            txtAssetEmptyNotice.Visibility = Visibility.Collapsed;
                            pnlAssetContent.Visibility = Visibility.Visible;

                            txtAssetModel.Text = $"{asset.Brand} {asset.Model}".Trim();
                            if (string.IsNullOrEmpty(txtAssetModel.Text)) txtAssetModel.Text = asset.AssetName;
                            txtAssetUserDept.Text = $"{asset.OwnerName} · {asset.Department} ({asset.Site})";
                            txtAssetIpStatus.Text = $"IP: {asset.IPAddress} · 状态: {asset.Status} · 役龄: {asset.AgeBadgeText}";
                            txtCpu.Text = string.IsNullOrEmpty(asset.Processor) ? "-" : asset.Processor;
                            txtRam.Text = string.IsNullOrEmpty(asset.RAM) ? "-" : $"{asset.RAM} ({asset.MemoryType} {asset.MemoryDetail})";
                            txtDisk.Text = string.IsNullOrEmpty(asset.HardDisk) ? "-" : $"{asset.HardDisk} ({asset.DiskType} {asset.DiskModel})";
                            txtSn.Text = string.IsNullOrEmpty(asset.HostSN) ? "-" : asset.HostSN;

                            // 硬件基线漂移体检判断
                            string compare = asset.DiscoveryCompare ?? "";
                            if (compare.Contains("配置变化") || compare.Contains("疑似换机") || compare.Contains("内存") || compare.Contains("硬盘") || compare.Contains("新机"))
                            {
                                borderDriftAlert.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(254, 242, 242));
                                borderDriftAlert.BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(252, 165, 165));
                                txtDriftTitle.Text = "🚨 硬件基线疑似发生漂移！";
                                txtDriftTitle.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(220, 38, 38));
                                txtDriftDetail.Text = $"采集比对提示：{compare}。请现场技术员核对内存条或硬盘是否被私自拆调。";
                                txtDriftDetail.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(153, 27, 27));
                            }
                            else
                            {
                                borderDriftAlert.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(240, 253, 244));
                                borderDriftAlert.BorderBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(134, 239, 172));
                                txtDriftTitle.Text = "🟢 硬件配置与出厂基线一致";
                                txtDriftTitle.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(22, 101, 52));
                                txtDriftDetail.Text = "CPU、内存与硬盘指纹健康，未检测到未授权拆调。";
                                txtDriftDetail.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(21, 128, 61));
                            }
                            return;
                        }
                    }
                    catch { }
                }
            }

            txtAssetEmptyNotice.Visibility = Visibility.Visible;
            pnlAssetContent.Visibility = Visibility.Collapsed;
            txtAssetSwNoBadge.Text = "未选中或未找到资产";
        }

        private async Task LoadRecommendedSopsForOrderAsync(string symptom, string category)
        {
            try
            {
                var kb = new KnowledgeBaseRepository();
                string kw = !string.IsNullOrWhiteSpace(symptom) ? symptom : category;
                var list = await kb.GetArticlesAsync(kw);
                if (list.Count == 0 && !string.IsNullOrWhiteSpace(category))
                {
                    list = await kb.GetArticlesAsync(category);
                }

                if (list.Count > 0)
                {
                    borderRecommendedSops.Visibility = Visibility.Visible;
                    lblRecommendedSopCount.Text = $"{list.Count} 条匹配";
                    icRecommendedSops.ItemsSource = list.Take(2).ToList();
                }
                else
                {
                    borderRecommendedSops.Visibility = Visibility.Collapsed;
                }
            }
            catch
            {
                borderRecommendedSops.Visibility = Visibility.Collapsed;
            }
        }

        private void BtnApplySopSolution_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is KnowledgeArticle sop)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"【SOP 处置方案参考：{sop.Title}】");
                foreach (var s in sop.Steps)
                {
                    sb.AppendLine($"• {s.Title}：{s.Description}");
                    if (!string.IsNullOrWhiteSpace(s.Command))
                    {
                        sb.AppendLine($"  命令：{s.Command}");
                    }
                }
                string content = sb.ToString();
                try
                {
                    Clipboard.SetText(content);
                    MessageBox.Show($"已将 SOP 标准排障步骤复制至剪贴板！可在办结窗口中直接粘贴作为处置对策。\n\n{sop.Title}", "方案已复制", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("复制失败: " + ex.Message);
                }
            }
        }

        private void BtnCopySn_Click(object sender, RoutedEventArgs e)
        {
            string sn = txtSn.Text;
            if (!string.IsNullOrWhiteSpace(sn) && sn != "-")
            {
                Clipboard.SetText(sn);
                lblStatus.Text = $"已复制硬件 S/N: {sn}";
            }
        }

        private void BtnViewAudit_Click(object sender, RoutedEventArgs e)
        {
            string sw = txtAssetSwNoBadge.Text;
            if (!string.IsNullOrWhiteSpace(sw) && sw != "未选中工单" && sw != "未选中或未找到资产" && sw != "未关联资产编号")
            {
                try
                {
                    var win = new LogHistoryWindow(sw);
                    win.ShowDialogCentered();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("打开履历窗体失败: " + ex.Message);
                }
            }
        }
    }
}
