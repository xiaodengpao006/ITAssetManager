using System;
using System.Data;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    public partial class AssetPivotReportWindow : Window
    {
        private readonly AssetRepository _repo = new();
        private DataTable? _currentPivotTable;

        public AssetPivotReportWindow()
        {
            InitializeComponent();
            Utils.GridLayoutStore.Register(this);
            Loaded += async (_, _) => await GeneratePivotAsync();
        }

        private async void BtnGenerate_Click(object sender, RoutedEventArgs e)
        {
            await GeneratePivotAsync();
        }

        private async Task GeneratePivotAsync()
        {
            string rowDim = (cboRowDim.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "使用部门";
            string colDim = (cboColDim.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "设备类型";
            string metricTag = (cboMetric.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "count";
            string metricName = (cboMetric.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "设备台数";

            if (rowDim == colDim)
            {
                MessageBox.Show("行维度与列维度不能相同，请选择不同的分析维度！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            lblStatus.Text = $"正在交叉聚合计算：[{rowDim}] × [{colDim}] ({metricName})...";

            try
            {
                _currentPivotTable = await _repo.GeneratePivotDataAsync(rowDim, colDim, metricTag);
                dgvPivot.ItemsSource = _currentPivotTable.DefaultView;
                lblStatus.Text = $"交叉透视生成完成！行维度：{rowDim}（{_currentPivotTable.Rows.Count - 1} 项） | 列维度：{colDim}（{_currentPivotTable.Columns.Count - 2} 类） | 统计指标：{metricName}";
            }
            catch (Exception ex)
            {
                MessageBox.Show("生成透视矩阵失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                lblStatus.Text = "透视表生成失败";
            }
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_currentPivotTable == null || _currentPivotTable.Rows.Count == 0)
            {
                MessageBox.Show("当前暂无透视表数据可导出！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string rowDim = (cboRowDim.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "维度";
            string colDim = (cboColDim.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "指标";

            SaveFileDialog sfd = new()
            {
                Filter = "CSV 表格文件 (*.csv)|*.csv",
                FileName = $"资产透视矩阵_{rowDim}x{colDim}_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() != true) return;

            try
            {
                StringBuilder sb = new();

                // 表头
                var colHeaders = new System.Collections.Generic.List<string>();
                foreach (DataColumn c in _currentPivotTable.Columns)
                {
                    colHeaders.Add(CsvUtils.Escape(c.ColumnName));
                }
                sb.AppendLine(string.Join(",", colHeaders));

                // 数据行
                foreach (DataRow row in _currentPivotTable.Rows)
                {
                    var cellValues = new System.Collections.Generic.List<string>();
                    foreach (DataColumn c in _currentPivotTable.Columns)
                    {
                        cellValues.Add(CsvUtils.Escape(row[c]?.ToString() ?? ""));
                    }
                    sb.AppendLine(string.Join(",", cellValues));
                }

                File.WriteAllText(sfd.FileName, sb.ToString(), CsvUtils.Utf8Bom);
                MessageBox.Show("透视矩阵导出成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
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
