using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ClosedXML.Excel;
using ITAssetManager;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// CMDB 配置项拓扑关联与故障影响面推演工作台 (方案 A：二字极简流 -> 图谱)
    /// </summary>
    public partial class CiTopologyGraphWindow : Window
    {
        private readonly CiRelationshipService _service = new();
        private readonly List<CiRelationship> _allRelations = new();
        private readonly ObservableCollection<CiRelationship> _viewRelations = new();
        private readonly ObservableCollection<CiImpactedNode> _impactedNodes = new();

        public CiTopologyGraphWindow()
        {
            InitializeComponent();
            dgvRelations.ItemsSource = _viewRelations;
            dgvImpactedNodes.ItemsSource = _impactedNodes;
            Loaded += async (_, _) => await ReloadAsync();
        }

        public async Task ReloadAsync()
        {
            try
            {
                lblStatus.Text = "正在加载全网 CMDB 配置项拓扑图谱...";
                var list = await _service.GetAllRelationshipsAsync();
                _allRelations.Clear();
                _allRelations.AddRange(list);

                ApplyFilterAndSearch();
                UpdateKpiCards();

                lblStatus.Text = $"图谱已就绪：共加载 {list.Count} 条配置项关联边。可选中任意节点点击【分析影响】推演级联受损面。";

                // 默认自动对第一条记录进行推演演示
                if (_allRelations.Count > 0)
                {
                    await RunImpactSimulationAsync(_allRelations[0].SourceSwNo);
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = "加载图谱异常：" + ex.Message;
            }
        }

        private async void DgvRelations_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgvRelations.SelectedItem is CiRelationship rel)
            {
                await RunImpactSimulationAsync(rel.SourceSwNo);
            }
        }

        private async void BtnAnalyzeImpact_Click(object sender, RoutedEventArgs e)
        {
            if (dgvRelations.SelectedItem is CiRelationship rel)
            {
                await RunImpactSimulationAsync(rel.SourceSwNo);
            }
            else if (_allRelations.Count > 0)
            {
                await RunImpactSimulationAsync(_allRelations[0].SourceSwNo);
            }
            else
            {
                MessageBox.Show("请先选择一条拓扑关联记录！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async Task RunImpactSimulationAsync(string sourceSwNo)
        {
            if (string.IsNullOrWhiteSpace(sourceSwNo)) return;

            try
            {
                var report = await _service.AnalyzeFailureImpactAsync(sourceSwNo);

                lblRootAssetTarget.Text = $"{report.RootAssetName} [{report.RootSwNo}]";
                lblRiskLevelBadge.Text = $"{report.RiskLevel}风险";
                lblImpactTotal.Text = $"{report.TotalImpactedCount} 台";
                lblImpactDirect.Text = $"{report.DirectImpactedCount} 台";
                lblImpactDepts.Text = $"{report.ImpactedDepartments.Count} 个";

                _impactedNodes.Clear();
                foreach (var node in report.ImpactedNodes)
                {
                    _impactedNodes.Add(node);
                }
            }
            catch (Exception ex)
            {
                lblStatus.Text = "推演异常：" + ex.Message;
            }
        }

        private async void BtnAddRelation_Click(object sender, RoutedEventArgs e)
        {
            string? input = InputDialog.Show(this, "建立拓扑关联 (格式: 源资产编号,目标资产编号,关联类型,描述)",
                "SW001,SW002,RunsOn,虚拟化宿主机承载");
            if (!string.IsNullOrWhiteSpace(input))
            {
                var parts = input.Split(new[] { ',', '，' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2)
                {
                    string src = parts[0].Trim();
                    string tgt = parts[1].Trim();
                    string type = parts.Length > 2 ? parts[2].Trim() : "RunsOn";
                    string desc = parts.Length > 3 ? parts[3].Trim() : "拓扑关联";

                    bool ok = await _service.CreateRelationshipAsync(new CiRelationship
                    {
                        SourceSwNo = src,
                        TargetSwNo = tgt,
                        RelationType = type,
                        Description = desc,
                        CreatedBy = CurrentUser.RealName ?? "Admin"
                    });

                    if (ok)
                    {
                        await ReloadAsync();
                        MessageBox.Show("拓扑关联创建成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        MessageBox.Show("创建失败，请检查资产编号是否存在。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
        }

        private async void BtnDeleteRelation_Click(object sender, RoutedEventArgs e)
        {
            if (dgvRelations.SelectedItem is not CiRelationship rel)
            {
                MessageBox.Show("请先在表格中选择要删除的关联边！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show($"确认解除【{rel.SourceName}】与【{rel.TargetName}】之间的拓扑关系吗？", "确认删除",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm == MessageBoxResult.Yes)
            {
                bool ok = await _service.DeleteRelationshipAsync(rel.RelationId);
                if (ok)
                {
                    await ReloadAsync();
                }
            }
        }

        private async void BtnRefreshGraph_Click(object sender, RoutedEventArgs e)
        {
            await ReloadAsync();
        }

        private void BtnExportReport_Click(object sender, RoutedEventArgs e)
        {
            if (_allRelations.Count == 0)
            {
                MessageBox.Show("当前无拓扑数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new SaveFileDialog
            {
                Title = "导出 CMDB 拓扑与故障影响面报表",
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx",
                FileName = $"CMDB_拓扑影响面推演_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    using var wb = new XLWorkbook();
                    var ws1 = wb.Worksheets.Add("拓扑配置项关系清单");

                    string[] headers = { "关系ID", "关联类型", "源配置项编号", "源配置项名称", "目标配置项编号", "目标配置项名称", "关联描述", "影响权重", "登记时间", "登记人" };
                    for (int i = 0; i < headers.Length; i++)
                    {
                        var cell = ws1.Cell(1, i + 1);
                        cell.Value = headers[i];
                        cell.Style.Font.Bold = true;
                        cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E293B");
                        cell.Style.Font.FontColor = XLColor.White;
                    }

                    int row = 2;
                    foreach (var r in _allRelations)
                    {
                        ws1.Cell(row, 1).Value = r.RelationId;
                        ws1.Cell(row, 2).Value = r.RelationType;
                        ws1.Cell(row, 3).Value = r.SourceSwNo;
                        ws1.Cell(row, 4).Value = r.SourceName;
                        ws1.Cell(row, 5).Value = r.TargetSwNo;
                        ws1.Cell(row, 6).Value = r.TargetName;
                        ws1.Cell(row, 7).Value = r.Description;
                        ws1.Cell(row, 8).Value = r.ImpactWeight;
                        ws1.Cell(row, 9).Value = r.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss");
                        ws1.Cell(row, 10).Value = r.CreatedBy;
                        row++;
                    }

                    ws1.Columns().AdjustToContents();
                    wb.SaveAs(sfd.FileName);
                    MessageBox.Show($"拓扑报表已成功导出至：\n{sfd.FileName}", "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出异常：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void CmbRelationFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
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

        private void ApplyFilterAndSearch()
        {
            if (_allRelations == null || txtSearch == null || _viewRelations == null) return;

            string query = txtSearch.Text?.Trim() ?? string.Empty;
            int filterIdx = cmbRelationFilter?.SelectedIndex ?? 0;

            var filtered = _allRelations.AsEnumerable();

            if (filterIdx == 1) filtered = filtered.Where(r => r.RelationType == "RunsOn");
            else if (filterIdx == 2) filtered = filtered.Where(r => r.RelationType == "ConnectedTo");
            else if (filterIdx == 3) filtered = filtered.Where(r => r.RelationType == "DependsOn");
            else if (filterIdx == 4) filtered = filtered.Where(r => r.RelationType == "Powers");

            if (!string.IsNullOrWhiteSpace(query))
            {
                filtered = filtered.Where(r =>
                    r.SourceSwNo.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    r.TargetSwNo.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    r.SourceName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    r.TargetName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    r.Description.Contains(query, StringComparison.OrdinalIgnoreCase)
                );
            }

            _viewRelations.Clear();
            foreach (var r in filtered)
            {
                _viewRelations.Add(r);
            }
        }

        private void UpdateKpiCards()
        {
            if (lblKpiTotalEdges == null) return;
            lblKpiTotalEdges.Text = _allRelations.Count.ToString();
            lblKpiRunsOn.Text = _allRelations.Count(r => r.RelationType == "RunsOn").ToString();
            lblKpiConnectedTo.Text = _allRelations.Count(r => r.RelationType == "ConnectedTo").ToString();
            lblKpiDependsOn.Text = _allRelations.Count(r => r.RelationType == "DependsOn").ToString();
            lblKpiPowers.Text = _allRelations.Count(r => r.RelationType == "Powers" || r.RelationType == "BacksUp").ToString();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
