using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 全网资产查重与冲突治理窗口：支持并发版本守卫、管理员合并权限控制与编辑后自动刷新。
    /// </summary>
    public partial class DuplicateSerialsWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private bool _isInitialized;
        private int _loadVersion;
        public bool HasMergedOrEdited { get; private set; }

        public DuplicateSerialsWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            btnMerge.Visibility = CurrentUser.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _isInitialized = true;
            await LoadDataAsync();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        private async void CboDimension_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            await LoadDataAsync();
        }

        private async void BtnDetails_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is DuplicateSerialItem item && !string.IsNullOrEmpty(item.SwNo))
            {
                if (new AssetEditWindow(item.SwNo).ShowDialogCentered(this) == true)
                {
                    HasMergedOrEdited = true;
                    await LoadDataAsync();
                }
            }
            else
            {
                MessageBox.Show("请先在列表中选中一台资产！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void Dgv_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            DuplicateSerialItem? target = null;
            UiHelper.HandleDataGridDoubleClick<DuplicateSerialItem>(dgv, e, row => target = row);
            if (target == null || string.IsNullOrEmpty(target.SwNo)) return;

            if (new AssetEditWindow(target.SwNo).ShowDialogCentered(this) == true)
            {
                HasMergedOrEdited = true;
                await LoadDataAsync();
            }
        }

        private async void BtnMerge_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("仅管理员可执行重复资产主副合并操作。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var selectedList = dgv.SelectedItems.OfType<DuplicateSerialItem>().ToList();
            DuplicateSerialItem? itemA = null;
            DuplicateSerialItem? itemB = null;

            if (selectedList.Count == 2)
            {
                itemA = selectedList[0];
                itemB = selectedList[1];
            }
            else if (selectedList.Count == 1)
            {
                itemA = selectedList[0];
                if (dgv.ItemsSource is IEnumerable<DuplicateSerialItem> allItems)
                {
                    itemB = allItems.FirstOrDefault(x =>
                        x.SwNo != itemA.SwNo &&
                        (!string.IsNullOrEmpty(itemA.ConflictKey) && x.ConflictKey == itemA.ConflictKey ||
                         !string.IsNullOrEmpty(itemA.DeviceName) && x.DeviceName == itemA.DeviceName));
                }

                if (itemB == null)
                {
                    MessageBox.Show("未能在当前列表中自动匹配到冲突配对设备。\n请按住 Ctrl 键同时选中需要合并的两台设备。",
                        "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
            }
            else
            {
                MessageBox.Show("请在列表中选中需要合并的重复设备行（单选自动配对，或 Ctrl 多选两台）。",
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var assetA = await _assetRepository.GetAssetBySwNoAsync(itemA.SwNo);
                var assetB = await _assetRepository.GetAssetBySwNoAsync(itemB.SwNo);

                if (assetA == null || assetB == null)
                {
                    MessageBox.Show("获取资产实体详情失败，请刷新数据后重试。", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                Asset master = assetA;
                Asset duplicate = assetB;

                bool aHasIp = !string.IsNullOrWhiteSpace(assetA.IPAddress);
                bool bHasIp = !string.IsNullOrWhiteSpace(assetB.IPAddress);

                if (!aHasIp && bHasIp)
                {
                    master = assetB;
                    duplicate = assetA;
                }
                else if (aHasIp == bHasIp && assetA.Status != AssetStatus.InUse && assetB.Status == AssetStatus.InUse)
                {
                    master = assetB;
                    duplicate = assetA;
                }

                var mergeDialog = new AssetMergeDialog(master, duplicate);
                if (mergeDialog.ShowDialogCentered(this) == true)
                {
                    HasMergedOrEdited = true;
                    await LoadDataAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("DuplicateSerialsWindow.BtnMerge_Click", ex);
                MessageBox.Show("准备合并数据失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task LoadDataAsync()
        {
            int version = Interlocked.Increment(ref _loadVersion);
            btnRefresh.IsEnabled = false;
            try
            {
                string dimension = "All";
                if (cboDimension != null && cboDimension.SelectedIndex >= 0)
                {
                    dimension = cboDimension.SelectedIndex switch
                    {
                        1 => "Name",
                        2 => "Serial",
                        3 => "Mac",
                        _ => "All"
                    };
                }

                DataTable dt = await _assetRepository.GetDuplicateAssetsAsync(dimension);
                if (version != _loadVersion) return;

                List<DuplicateSerialItem> rows = new();
                if (dt != null)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        rows.Add(new DuplicateSerialItem
                        {
                            SwNo = row["资产编号"]?.ToString() ?? "",
                            ConflictType = row.Table.Columns.Contains("冲突类型") ? row["冲突类型"]?.ToString() ?? "序列号冲突" : "序列号冲突",
                            ConflictKey = row.Table.Columns.Contains("冲突标识") ? row["冲突标识"]?.ToString() ?? "" : (row["序列号"]?.ToString() ?? ""),
                            DeviceName = row.Table.Columns.Contains("设备名称") ? row["设备名称"]?.ToString() ?? "" : "",
                            HostSn = row.Table.Columns.Contains("序列号") ? row["序列号"]?.ToString() ?? "" : "",
                            IpAddress = row.Table.Columns.Contains("IP地址") ? row["IP地址"]?.ToString() ?? "" : "",
                            Specs = row.Table.Columns.Contains("主要配置") ? row["主要配置"]?.ToString() ?? "" : "",
                            OwnerName = row.Table.Columns.Contains("姓名") ? row["姓名"]?.ToString() ?? "" : "",
                            Department = row.Table.Columns.Contains("使用部门") ? row["使用部门"]?.ToString() ?? "" : "",
                            Status = row.Table.Columns.Contains("状态") ? row["状态"]?.ToString() ?? "" : "",
                            NetworkMode = row.Table.Columns.Contains("生命体征") ? row["生命体征"]?.ToString() ?? "" : "",
                            Site = row.Table.Columns.Contains("厂区") ? row["厂区"]?.ToString() ?? "" : ""
                        });
                    }
                }

                dgv.ItemsSource = rows;

                int groupCount = rows.Select(r => r.ConflictKey).Distinct().Count();
                lblSummary.Text = rows.Count > 0
                    ? $"共检出 {groupCount} 组、{rows.Count} 条重复冲突资产（选中冲突行后点击「合并资产」主副归档）"
                    : "已扫描完毕 · 当前维度无重复冲突资产";
            }
            catch (Exception ex)
            {
                AppLogger.Error("DuplicateSerialsWindow.LoadDataAsync", ex);
                MessageBox.Show("检索重复资产失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (version == _loadVersion) btnRefresh.IsEnabled = true;
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        public class DuplicateSerialItem
        {
            public string SwNo { get; set; } = "";
            public string ConflictType { get; set; } = "";
            public string ConflictKey { get; set; } = "";
            public string DeviceName { get; set; } = "";
            public string HostSn { get; set; } = "";
            public string IpAddress { get; set; } = "";
            public string Specs { get; set; } = "";
            public string OwnerName { get; set; } = "";
            public string Department { get; set; } = "";
            public string Status { get; set; } = "";
            public string NetworkMode { get; set; } = "";
            public string Site { get; set; } = "";
        }
    }
}
