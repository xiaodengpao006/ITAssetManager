using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 全网资产查重与冲突治理窗口：支持按 综合/设备名/序列号/MAC 多维查重，
    /// 排查并治理同一设备被录入不同资产编号导致的【一机双账】问题，支持一键主副合并与注销归档。
    /// </summary>
    public partial class DuplicateSerialsWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private bool _isInitialized = false;

        public DuplicateSerialsWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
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

        /// <summary>查看详情：打开当前选中行的台账编辑窗口</summary>
        private void BtnDetails_Click(object sender, RoutedEventArgs e)
        {
            if (dgv.SelectedItem is DuplicateSerialItem item && !string.IsNullOrEmpty(item.SwNo))
            {
                new AssetEditWindow(item.SwNo).ShowDialogCentered();
            }
            else
            {
                MessageBox.Show("请先在列表中选中一台资产！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        /// <summary>双击行 = 打开该资产的台账详情/编辑窗口；双击列头 = 自适应列宽</summary>
        private void Dgv_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            UiHelper.HandleDataGridDoubleClick<DuplicateSerialItem>(dgv, e, row =>
            {
                if (string.IsNullOrEmpty(row.SwNo)) return;
                new AssetEditWindow(row.SwNo).ShowDialogCentered();
            });
        }

        /// <summary>合并资产：将选中的重复设备进行主副比对与合并归档</summary>
        private async void BtnMerge_Click(object sender, RoutedEventArgs e)
        {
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
                // 在全列表中寻找相同冲突标识或相同设备名/序列号的配对记录
                if (dgv.ItemsSource is IEnumerable<DuplicateSerialItem> allItems)
                {
                    var partner = allItems.FirstOrDefault(x =>
                        x.SwNo != itemA.SwNo &&
                        (!string.IsNullOrEmpty(itemA.ConflictKey) && x.ConflictKey == itemA.ConflictKey ||
                         !string.IsNullOrEmpty(itemA.DeviceName) && x.DeviceName == itemA.DeviceName));

                    if (partner != null)
                    {
                        itemB = partner;
                    }
                }

                if (itemB == null)
                {
                    MessageBox.Show("未能在当前列表中自动匹配到冲突配对设备。\n请按住 Ctrl 键同时选中需要合并的两台设备（主台账与待注销副台账）。",
                        "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
            }
            else
            {
                MessageBox.Show("请在列表中选中需要合并的重复设备行（可单选一台自动配对，或按住 Ctrl 键多选两台）。",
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

                // 启发式推荐：谁更有资格作为主台账 (Master)
                // 1) 拥有有效 IP 地址优先
                // 2) 状态为“在用”优先
                // 3) 内存/硬件规格更高优先 (8G > 4G)
                // 4) 非静默模式优先
                Asset master = assetA;
                Asset duplicate = assetB;

                bool aHasIp = !string.IsNullOrWhiteSpace(assetA.IPAddress);
                bool bHasIp = !string.IsNullOrWhiteSpace(assetB.IPAddress);

                if (!aHasIp && bHasIp)
                {
                    master = assetB;
                    duplicate = assetA;
                }
                else if (aHasIp == bHasIp)
                {
                    bool aInUse = assetA.Status == AssetStatus.InUse;
                    bool bInUse = assetB.Status == AssetStatus.InUse;
                    if (!aInUse && bInUse)
                    {
                        master = assetB;
                        duplicate = assetA;
                    }
                }

                var mergeDialog = new AssetMergeDialog(master, duplicate);
                if (mergeDialog.ShowDialogCentered() == true)
                {
                    await LoadDataAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("准备合并数据失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task LoadDataAsync()
        {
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
                    ? $"共检出 {groupCount} 组、{rows.Count} 条重复冲突资产（支持选中冲突行后点击【合并资产】进行主副注销归档）"
                    : "未发现重复冲突资产";
            }
            catch (Exception ex)
            {
                MessageBox.Show("检索重复资产失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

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
