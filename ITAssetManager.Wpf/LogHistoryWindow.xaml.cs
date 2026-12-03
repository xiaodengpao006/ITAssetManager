using System;
using System.Data;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 资产变更履历：按时间倒序分页加载（每页 50 条 + 加载更多），支持即时关键字过滤与后台 CSV 导出。
    /// </summary>
    public partial class LogHistoryWindow : Window
    {
        private const int PageSize = 50;

        private readonly AssetRepository _assetRepository = new();
        private readonly string _swNo;
        private readonly DataTable _table = new();

        private int _offset;
        private bool _bound;

        public LogHistoryWindow(string swNo)
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            _swNo = swNo;
            Title = $"资产 [{swNo}] 的历史变更履历";
            lblTitle.Text = $"资产 [{swNo}] 的历史变更履历";
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadPageAsync(reset: true);
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadPageAsync(reset: true);
        }

        private async void BtnLoadMore_Click(object sender, RoutedEventArgs e)
        {
            await LoadPageAsync(reset: false);
        }

        private void TxtSearchLog_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyRowFilter();
        }

        private void ApplyRowFilter()
        {
            if (!_bound || _table.Columns.Count == 0) return;
            string kw = (txtSearchLog?.Text ?? string.Empty).Trim().Replace("'", "''");
            if (string.IsNullOrEmpty(kw))
            {
                _table.DefaultView.RowFilter = string.Empty;
            }
            else
            {
                _table.DefaultView.RowFilter =
                    $"Convert([操作类型], 'System.String') LIKE '%{kw}%' OR Convert([操作人], 'System.String') LIKE '%{kw}%' OR Convert([详细变更内容], 'System.String') LIKE '%{kw}%'";
            }
        }

        private async void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            if (_table.Rows.Count == 0)
            {
                MessageBox.Show("当前暂无变更履历可供导出。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"资产履历_{InventoryScanParser.SanitizeFileSegment(_swNo, "Asset")}_{DateTime.Now:yyyyMMdd}.csv"
            };
            if (sfd.ShowDialog() != true) return;

            var snapshot = _table.DefaultView.ToTable();
            string path = sfd.FileName;
            btnExport.IsEnabled = false;
            try
            {
                await Task.Run(() =>
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("操作时间,操作类型,操作人,详细变更内容");
                    foreach (DataRow r in snapshot.Rows)
                    {
                        string t = r["操作时间"] is DateTime dtv ? dtv.ToString("yyyy-MM-dd HH:mm:ss") : (r["操作时间"]?.ToString() ?? "");
                        sb.AppendLine(string.Join(",",
                            CsvUtils.Escape(t),
                            CsvUtils.Escape(r["操作类型"]?.ToString()),
                            CsvUtils.Escape(r["操作人"]?.ToString()),
                            CsvUtils.Escape(r["详细变更内容"]?.ToString())));
                    }
                    File.WriteAllText(path, sb.ToString(), CsvUtils.Utf8Bom);
                });
                MessageBox.Show($"已成功导出 {snapshot.Rows.Count} 条变更履历。", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppLogger.Error("LogHistoryWindow.BtnExport_Click", ex);
                MessageBox.Show("导出失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnExport.IsEnabled = true;
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        private async Task LoadPageAsync(bool reset)
        {
            if (reset)
            {
                _offset = 0;
                _table.Clear();
            }

            btnLoadMore.IsEnabled = false;
            try
            {
                DataTable dt = await _assetRepository.GetAssetLogsPageAsync(_swNo, _offset, PageSize + 1);

                if (!_bound)
                {
                    if (_table.Columns.Count == 0 && dt.Columns.Count > 0)
                    {
                        foreach (DataColumn col in dt.Columns) _table.Columns.Add(col.ColumnName, col.DataType);
                    }
                    dgvLogs.ItemsSource = _table.DefaultView;
                    _bound = true;
                }

                int added = 0;
                foreach (DataRow row in dt.Rows)
                {
                    if (added == PageSize) break;
                    _table.ImportRow(row);
                    added++;
                }

                _offset += added;
                bool hasMore = dt.Rows.Count > PageSize;
                lblLogCount.Text = $"已加载 {_offset} 条" + (hasMore ? "（点击加载更多）" : "（全部）");
                btnLoadMore.Visibility = hasMore ? Visibility.Visible : Visibility.Collapsed;
                btnLoadMore.IsEnabled = hasMore;
                ApplyRowFilter();
            }
            catch (Exception ex)
            {
                AppLogger.Error("加载履历失败", ex);
                lblLogCount.Text = "加载履历失败：" + ex.Message;
                btnLoadMore.Visibility = Visibility.Collapsed;
            }
        }
    }
}
