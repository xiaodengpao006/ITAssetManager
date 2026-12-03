using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;
using System.Windows;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 采集历史窗口（P3）：展示 Discovery_Tasks 任务列表（手动采集 + 定时巡检），
    /// 选中任务显示 总主机/失败主机 明细；「重采选中任务失败主机」把失败列表回传给主窗口
    /// （通过 RetryHosts 属性），由资产收集窗口载入主机列表并启动采集。
    /// </summary>
    public partial class DiscoveryHistoryWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly ObservableCollection<DiscoveryTaskRow> _rows = new();

        /// <summary>用户选择重采的失败主机列表；未选择时为 null</summary>
        public List<string>? RetryHosts { get; private set; }

        public DiscoveryHistoryWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            dgvTasks.ItemsSource = _rows;
            Loaded += async (_, _) => await ReloadAsync();
        }

        private async System.Threading.Tasks.Task ReloadAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetDiscoveryTasksAsync();
                _rows.Clear();
                if (dt != null)
                {
                    foreach (DataRow r in dt.Rows)
                    {
                        _rows.Add(new DiscoveryTaskRow
                        {
                            TaskId = Convert.ToInt32(r["Task_ID"]),
                            TaskName = r["Task_Name"]?.ToString() ?? "",
                            StartedAt = Convert.ToDateTime(r["Started_At"]).ToString("yyyy-MM-dd HH:mm"),
                            FinishedAt = r["Finished_At"] == DBNull.Value
                                ? ""
                                : Convert.ToDateTime(r["Finished_At"]).ToString("yyyy-MM-dd HH:mm"),
                            Status = r["Status"]?.ToString() ?? "",
                            TotalHosts = Convert.ToInt32(r["Total_Hosts"]),
                            SuccessCount = Convert.ToInt32(r["Success_Count"]),
                            FailedCount = Convert.ToInt32(r["Failed_Count"]),
                            Operator = r["Operator"]?.ToString() ?? "",
                            Summary = r["Summary"]?.ToString() ?? "",
                            HostsTotal = r["Hosts_Total"]?.ToString() ?? "",
                            HostsFailed = r["Hosts_Failed"]?.ToString() ?? ""
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载采集历史失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DgvTasks_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (dgvTasks.SelectedItem is not DiscoveryTaskRow row) return;
            lblHostsTotal.Text = string.IsNullOrWhiteSpace(row.HostsTotal) ? "—" : row.HostsTotal;
            lblHostsFailed.Text = string.IsNullOrWhiteSpace(row.HostsFailed) ? "—" : row.HostsFailed;
        }

        private async void BtnRetry_Click(object sender, RoutedEventArgs e)
        {
            if (dgvTasks.SelectedItem is not DiscoveryTaskRow row)
            {
                MessageBox.Show("请先选择一条采集任务。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (string.IsNullOrWhiteSpace(row.HostsFailed))
            {
                MessageBox.Show("该任务没有失败主机（或未记录失败列表）。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            List<string> hosts = row.HostsFailed
                .Split(new[] { ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(h => h.Trim())
                .Where(h => h.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (hosts.Count == 0)
            {
                MessageBox.Show("未解析到可重采的主机。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            RetryHosts = hosts;
            Close();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }

    /// <summary>采集任务展示行（DataRow → 可绑定对象，含 Task_ID 供操作）</summary>
    public class DiscoveryTaskRow
    {
        public int TaskId { get; set; }
        public string TaskName { get; set; } = "";
        public string StartedAt { get; set; } = "";
        public string FinishedAt { get; set; } = "";
        public string Status { get; set; } = "";
        public int TotalHosts { get; set; }
        public int SuccessCount { get; set; }
        public int FailedCount { get; set; }
        public string Operator { get; set; } = "";
        public string Summary { get; set; } = "";
        public string HostsTotal { get; set; } = "";
        public string HostsFailed { get; set; } = "";
    }
}
