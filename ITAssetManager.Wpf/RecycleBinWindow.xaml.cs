using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 回收站数据展示模型
    /// </summary>
    public class RecycleBinItem : INotifyPropertyChanged
    {
        private bool _isSelected;
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    OnPropertyChanged();
                }
            }
        }

        public string SwNo { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string DeviceType { get; set; } = string.Empty;
        public string Site { get; set; } = string.Empty;
        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string DeletedTime { get; set; } = string.Empty;

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? propName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
    }

    /// <summary>回收站：查看软删除设备，支持全选、批量恢复与批量彻底删除（含历史日志清理）。</summary>
    public partial class RecycleBinWindow : Window
    {
        private readonly AssetRepository _assetRepository = new AssetRepository();
        private readonly ObservableCollection<RecycleBinItem> _items = new ObservableCollection<RecycleBinItem>();

        public RecycleBinWindow()
        {
            InitializeComponent();
            dgvRecycleBin.ItemsSource = _items;
            GridLayoutStore.Register(this);
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadRecycleBinAsync();
        }

        private async Task LoadRecycleBinAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetRecycleBinAssetsAsync();
                _items.Clear();

                foreach (DataRow row in dt.Rows)
                {
                    string delTimeStr = "";
                    if (row["删除时间"] != DBNull.Value && row["删除时间"] is DateTime dtVal)
                    {
                        delTimeStr = dtVal.ToString("yyyy-MM-dd HH:mm");
                    }
                    else if (row["删除时间"] != DBNull.Value)
                    {
                        delTimeStr = row["删除时间"]?.ToString() ?? "";
                    }

                    _items.Add(new RecycleBinItem
                    {
                        SwNo = row["资产编号"]?.ToString() ?? "",
                        OwnerName = row["姓名"]?.ToString() ?? "",
                        Department = row["使用部门"]?.ToString() ?? "",
                        HostName = row["主机名"]?.ToString() ?? "",
                        Status = row["状态"]?.ToString() ?? "",
                        DeviceType = row["设备类型"]?.ToString() ?? "",
                        Site = row["厂区"]?.ToString() ?? "",
                        Brand = row["品牌"]?.ToString() ?? "",
                        Model = row["型号"]?.ToString() ?? "",
                        DeletedTime = delTimeStr
                    });
                }

                UpdateSelectionStats();
            }
            catch (Exception ex)
            {
                MessageBox.Show("回收站加载失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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
                UpdateSelectionStats();
            }
        }

        private void ChkRow_Click(object sender, RoutedEventArgs e)
        {
            UpdateSelectionStats();
        }

        private void UpdateSelectionStats()
        {
            int total = _items.Count;
            int selected = _items.Count(x => x.IsSelected);

            if (lblSummary != null)
            {
                lblSummary.Text = $"总计 {total} 台已删除设备 · 已勾选 {selected} 台";
            }
            if (TxtKpiDeletedCount != null) TxtKpiDeletedCount.Text = $"{total} 台";
            if (TxtKpiSelectedCount != null) TxtKpiSelectedCount.Text = $"{selected} 台";

            if (btnRestore != null)
            {
                btnRestore.Content = "恢复设备";
            }

            if (btnPurge != null)
            {
                btnPurge.Content = "彻底删除";
            }
        }

        private async void BtnRestore_Click(object sender, RoutedEventArgs e)
        {
            var targetList = _items.Where(x => x.IsSelected).ToList();
            if (targetList.Count == 0 && dgvRecycleBin.SelectedItem is RecycleBinItem current)
            {
                targetList.Add(current);
            }

            if (targetList.Count == 0)
            {
                MessageBox.Show("请先勾选或在表格中选中要恢复的设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string prompt = targetList.Count == 1
                ? $"确定要恢复设备【{targetList[0].SwNo}】吗？"
                : $"确定要批量恢复选中的 {targetList.Count} 台设备吗？";

            if (MessageBox.Show(prompt, "恢复确认", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                int successCount = 0;
                string opUser = CurrentUser.RealName ?? "IT管理员";

                foreach (var item in targetList)
                {
                    int rows = await _assetRepository.RestoreAssetAsync(item.SwNo);
                    if (rows > 0)
                    {
                        await SqlHelper.WriteLogAsync(item.SwNo, "恢复设备", "从回收站恢复设备", opUser);
                        successCount++;
                    }
                }

                MessageBox.Show($"成功恢复 {successCount} 台设备！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadRecycleBinAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("恢复失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnPurge_Click(object sender, RoutedEventArgs e)
        {
            var targetList = _items.Where(x => x.IsSelected).ToList();
            if (targetList.Count == 0 && dgvRecycleBin.SelectedItem is RecycleBinItem current)
            {
                targetList.Add(current);
            }

            if (targetList.Count == 0)
            {
                MessageBox.Show("请先勾选或在表格中选中要彻底删除的设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 工业级安全气囊：强制手动键入校验词，终结回车误触与弹窗疲劳
            var (confirmed, reason) = DestructiveActionSafetyDialog.ShowGate(
                this, "彻底物理删除资产", targetList.Count, "彻底删除");

            if (!confirmed) return;

            try
            {
                int successCount = 0;
                string opUser = CurrentUser.RealName ?? "IT管理员";
                string auditDetail = string.IsNullOrWhiteSpace(reason)
                    ? "从回收站物理彻底删除设备"
                    : $"从回收站物理彻底删除设备 (事由/单号: {reason})";

                foreach (var item in targetList)
                {
                    int rows = await _assetRepository.PurgeAssetAsync(item.SwNo);
                    if (rows > 0)
                    {
                        await SqlHelper.WriteLogAsync(item.SwNo, "彻底删除", auditDetail, opUser);
                        successCount++;
                    }
                }

                MessageBox.Show($"已彻底删除 {successCount} 台设备！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadRecycleBinAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("彻底删除失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadRecycleBinAsync();
        }
    }
}