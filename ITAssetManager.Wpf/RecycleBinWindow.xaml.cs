using System;
using System.Collections.Generic;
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

    /// <summary>
    /// 回收站工作台：实现 SPA 生命周期自动刷新、管理员 RBAC 守卫、即时检索与批量勾选恢复/彻底销毁。
    /// </summary>
    public partial class RecycleBinWindow : Window, IWorkbenchLifecycle
    {
        private readonly AssetRepository _assetRepository = new AssetRepository();
        private readonly List<RecycleBinItem> _allItems = new();
        private readonly ObservableCollection<RecycleBinItem> _items = new();
        private bool _isLoadedOnce;
        private DateTime _lastActivatedRefreshUtc = DateTime.MinValue;

        public RecycleBinWindow()
        {
            InitializeComponent();
            dgvRecycleBin.ItemsSource = _items;
            GridLayoutStore.Register(this);
            ApplyRbacVisibility();
        }

        private void ApplyRbacVisibility()
        {
            bool isAdmin = CurrentUser.IsAdmin;
            btnRestore.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            btnPurge.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _isLoadedOnce = true;
            await LoadRecycleBinAsync();
        }

        public void OnActivated()
        {
            ApplyRbacVisibility();
            if (!_isLoadedOnce) return;
            if ((DateTime.UtcNow - _lastActivatedRefreshUtc).TotalSeconds < 1.5) return;
            _lastActivatedRefreshUtc = DateTime.UtcNow;
            _ = SafeReloadAsync();
        }

        private async Task SafeReloadAsync()
        {
            try { await LoadRecycleBinAsync(); }
            catch (Exception ex) { AppLogger.Error("RecycleBinWindow.OnActivated", ex); }
        }

        public void OnDeactivated() { }
        public void DisposeWorkbench() { }

        private async Task LoadRecycleBinAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetRecycleBinAssetsAsync();
                _allItems.Clear();

                foreach (DataRow row in dt.Rows)
                {
                    string delTimeStr = "";
                    if (row["删除时间"] != DBNull.Value && row["删除时间"] is DateTime dtVal)
                        delTimeStr = dtVal.ToString("yyyy-MM-dd HH:mm");
                    else if (row["删除时间"] != DBNull.Value)
                        delTimeStr = row["删除时间"]?.ToString() ?? "";

                    _allItems.Add(new RecycleBinItem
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

                ApplyFilter();
            }
            catch (Exception ex)
            {
                AppLogger.Error("RecycleBinWindow.LoadRecycleBinAsync", ex);
                MessageBox.Show("回收站加载失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

        private void ApplyFilter()
        {
            string kw = (txtSearch?.Text ?? string.Empty).Trim();
            _items.Clear();
            foreach (var it in _allItems)
            {
                if (string.IsNullOrEmpty(kw) ||
                    it.SwNo.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    it.HostName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    it.OwnerName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    it.Department.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    it.Model.Contains(kw, StringComparison.OrdinalIgnoreCase))
                {
                    _items.Add(it);
                }
            }
            UpdateSelectionStats();
        }

        private void ChkSelectAll_Click(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox chk)
            {
                bool isChecked = chk.IsChecked == true;
                foreach (var item in _items) item.IsSelected = isChecked;
                UpdateSelectionStats();
            }
        }

        private void ChkRow_Click(object sender, RoutedEventArgs e)
        {
            UpdateSelectionStats();
        }

        private void UpdateSelectionStats()
        {
            int total = _allItems.Count;
            int visible = _items.Count;
            int selected = _items.Count(x => x.IsSelected);

            if (chkSelectAll != null)
            {
                chkSelectAll.IsChecked = visible > 0 && selected == visible
                    ? true
                    : (selected == 0 ? false : (bool?)null);
            }

            if (lblSummary != null)
                lblSummary.Text = $"总计 {total} 台已删除设备 · 当前显示 {visible} 台 · 已勾选 {selected} 台";
            if (TxtKpiDeletedCount != null) TxtKpiDeletedCount.Text = $"{total} 台";
            if (TxtKpiSelectedCount != null) TxtKpiSelectedCount.Text = $"{selected} 台";
        }

        private async void BtnRestore_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("仅管理员可执行回收站恢复操作。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var targetList = _items.Where(x => x.IsSelected).ToList();
            if (targetList.Count == 0 && dgvRecycleBin.SelectedItem is RecycleBinItem current)
                targetList.Add(current);

            if (targetList.Count == 0)
            {
                MessageBox.Show("请先勾选或在表格中选中要恢复的设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string prompt = targetList.Count == 1
                ? $"确定要恢复设备【{targetList[0].SwNo}】回正式台账吗？"
                : $"确定要批量恢复选中的 {targetList.Count} 台设备回正式台账吗？";

            if (MessageBox.Show(prompt, "恢复确认", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            btnRestore.IsEnabled = false;
            btnPurge.IsEnabled = false;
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
                AppLogger.Error("RecycleBinWindow.BtnRestore_Click", ex);
                MessageBox.Show("恢复失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnRestore.IsEnabled = true;
                btnPurge.IsEnabled = true;
            }
        }

        private async void BtnPurge_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("仅管理员可执行彻底删除操作。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var targetList = _items.Where(x => x.IsSelected).ToList();
            if (targetList.Count == 0 && dgvRecycleBin.SelectedItem is RecycleBinItem current)
                targetList.Add(current);

            if (targetList.Count == 0)
            {
                MessageBox.Show("请先勾选或在表格中选中要彻底删除的设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var (confirmed, reason) = DestructiveActionSafetyDialog.ShowGate(
                this, "彻底物理删除资产", targetList.Count, "彻底删除");
            if (!confirmed) return;

            btnRestore.IsEnabled = false;
            btnPurge.IsEnabled = false;
            try
            {
                int successCount = 0;
                string opUser = CurrentUser.RealName ?? "IT管理员";

                foreach (var item in targetList)
                {
                    int rows = await _assetRepository.PurgeAssetAsync(item.SwNo);
                    if (rows > 0)
                    {
                        successCount++;
                    }
                }

                if (successCount > 0)
                {
                    // 仅记入系统级审计摘要（不向已销毁资产写孤儿 SW_No 日志）
                    string auditDetail = string.IsNullOrWhiteSpace(reason)
                        ? $"管理员从回收站物理彻底销毁 {successCount} 台资产（首批：{string.Join(",", targetList.Take(5).Select(x => x.SwNo))}）"
                        : $"管理员从回收站物理彻底销毁 {successCount} 台资产（事由：{reason}）";
                    await SqlHelper.WriteLogAsync("SYSTEM-PURGE", "彻底删除", auditDetail, opUser);
                }

                MessageBox.Show($"已彻底删除 {successCount} 台设备！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                await LoadRecycleBinAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("RecycleBinWindow.BtnPurge_Click", ex);
                MessageBox.Show("彻底删除失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnRestore.IsEnabled = true;
                btnPurge.IsEnabled = true;
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            btnRefresh.IsEnabled = false;
            try { await LoadRecycleBinAsync(); }
            finally { btnRefresh.IsEnabled = true; }
        }
    }
}
