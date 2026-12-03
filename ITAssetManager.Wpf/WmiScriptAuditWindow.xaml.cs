using System;
using System.Collections.ObjectModel;
using System.Data;
using System.Windows;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// WMI 放行脚本审计记录窗口（P3-2）：展示生成/导出记录（谁/何时/哪些主机/脚本路径），
    /// 支持把选中记录标记为「已在目标机执行」——脚本在目标机手动运行，程序无法自动感知，
    /// 由运维人员在执行后回填，形成 生成→下发→执行 的可追溯闭环。
    /// </summary>
    public partial class WmiScriptAuditWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private readonly ObservableCollection<WmiScriptLogRow> _rows = new();

        public WmiScriptAuditWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            dgvLogs.ItemsSource = _rows;
            Loaded += async (_, _) => await ReloadAsync();
        }

        private async System.Threading.Tasks.Task ReloadAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetWmiScriptLogsAsync();
                _rows.Clear();
                if (dt != null)
                {
                    foreach (DataRow r in dt.Rows)
                    {
                        _rows.Add(new WmiScriptLogRow
                        {
                            LogId = Convert.ToInt32(r["Log_ID"]),
                            GeneratedAt = Convert.ToDateTime(r["Generated_At"]).ToString("yyyy-MM-dd HH:mm:ss"),
                            Operator = r["Operator"]?.ToString() ?? "",
                            HostCount = Convert.ToInt32(r["Host_Count"]),
                            Hosts = r["Hosts"]?.ToString() ?? "",
                            ScriptPath = r["Script_Path"]?.ToString() ?? "",
                            ExecutedAt = r["Executed_At"] == DBNull.Value
                                ? ""
                                : Convert.ToDateTime(r["Executed_At"]).ToString("yyyy-MM-dd HH:mm:ss"),
                            ExecutedBy = r["Executed_By"]?.ToString() ?? ""
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载审计记录失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnMarkExecuted_Click(object sender, RoutedEventArgs e)
        {
            if (dgvLogs.SelectedItem is not WmiScriptLogRow row)
            {
                MessageBox.Show("请先选择一条审计记录。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (row.ExecutedAt.Length > 0)
            {
                MessageBox.Show("该记录已标记为已执行。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            bool ok = await _assetRepository.MarkWmiScriptExecutedAsync(row.LogId, CurrentUser.RealName ?? "Admin");
            if (ok)
            {
                await ReloadAsync();
            }
            else
            {
                MessageBox.Show("标记失败（记录可能已被其他操作更新）。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }

    /// <summary>审计记录展示行（DataRow → 可绑定对象，含 Log_ID 供标记操作）</summary>
    public class WmiScriptLogRow
    {
        public int LogId { get; set; }
        public string GeneratedAt { get; set; } = "";
        public string Operator { get; set; } = "";
        public int HostCount { get; set; }
        public string Hosts { get; set; } = "";
        public string ScriptPath { get; set; } = "";
        public string ExecutedAt { get; set; } = "";
        public string ExecutedBy { get; set; } = "";
    }
}
