using System.Collections.Generic;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 字典维护（迁移自 FormDictManager）：
    /// 设备类型/状态/厂区/部门/品牌的下拉规范值维护 —— 新增/重命名/删除/启用停用/一键同步。
    /// </summary>
    public partial class DictManagerWindow : Window
    {
        private readonly DictRepository _dictRepository = new();
        private readonly List<DictItem> _allItems = new();

        private bool _isViewLoaded = false;

        public DictManagerWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);

            if (Content is FrameworkElement root)
            {
                root.Loaded += (_, _) => _isViewLoaded = true;
            }

            cmbType.ItemsSource = new[]
            {
                new ComboBoxItem { Content = "设备类型", Tag = DictRepository.TypeDeviceType },
                new ComboBoxItem { Content = "状态", Tag = DictRepository.TypeStatus },
                new ComboBoxItem { Content = "厂区", Tag = DictRepository.TypeSite },
                new ComboBoxItem { Content = "部门", Tag = DictRepository.TypeDepartment },
                new ComboBoxItem { Content = "品牌", Tag = DictRepository.TypeBrand }
            };
            cmbType.SelectedIndex = 0;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _isViewLoaded = true;
            await LoadValuesAsync();
        }

        private string CurrentType
            => (cmbType.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? DictRepository.TypeDeviceType;

        private async void CmbType_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (!_isViewLoaded && !IsLoaded && !(cmbType?.IsLoaded ?? false)) return; // 窗口或控件尚未加载时跳过（构造期 SelectedIndex=0 触发）
            await LoadValuesAsync();
        }

        private async Task LoadValuesAsync()
        {
            _allItems.Clear();
            DataTable dt = await _dictRepository.GetAllItemsAsync();
            if (dt == null) return;

            foreach (DataRow row in dt.Rows)
            {
                _allItems.Add(new DictItem
                {
                    DictId = row["Dict_ID"] is DBNull ? 0 : Convert.ToInt32(row["Dict_ID"]),
                    DictType = row["Dict_Type"]?.ToString() ?? "",
                    DictValue = row["Dict_Value"]?.ToString() ?? "",
                    SortOrder = row["Sort_Order"] is DBNull ? 0 : Convert.ToInt32(row["Sort_Order"]),
                    IsActive = row["Is_Active"] is not DBNull && Convert.ToBoolean(row["Is_Active"])
                });
            }

            ApplyFilter();
        }

        /// <summary>按 当前类型 + 搜索关键字 过滤并绑定表格</summary>
        private void ApplyFilter()
        {
            string keyword = txtSearch.Text.Trim();
            List<DictItem> filtered = _allItems.FindAll(x =>
                x.DictType == CurrentType &&
                (keyword.Length == 0 || x.DictValue.Contains(keyword)));

            dgv.ItemsSource = filtered;

            int activeCount = filtered.Count(x => x.IsActive);
            lblInfo.Text = keyword.Length > 0
                ? $"筛选出 {filtered.Count} 项（搜索：{keyword}）"
                : $"共 {filtered.Count} 项（启用 {activeCount} · 停用 {filtered.Count - activeCount}）";
        }

        private void TxtSearch_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            ApplyFilter();
        }

        // ==================== 新增 / 重命名 / 删除 / 启用停用 / 同步 ====================

        private async void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            string value = txtNewValue.Text.Trim();
            if (string.IsNullOrEmpty(value))
            {
                MessageBox.Show("请输入要添加的字典值！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            bool ok = await _dictRepository.AddItemAsync(CurrentType, value);
            MessageBox.Show(ok ? $"已添加「{value}」" : "添加失败：该值已存在！", "提示",
                MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);

            txtNewValue.Clear();
            await LoadValuesAsync();
        }

        private async void BtnRename_Click(object sender, RoutedEventArgs e)
        {
            DictItem? item = SelectedItem();
            if (item == null) return;

            string newValue = txtNewValue.Text.Trim();
            if (string.IsNullOrEmpty(newValue))
            {
                MessageBox.Show("请先在输入框中输入新的字典值！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (item.DictValue == newValue) return;

            int usage = await _dictRepository.GetUsageCountAsync(CurrentType, item.DictValue);
            MessageBoxResult ask = MessageBox.Show(
                $"将字典值「{item.DictValue}」重命名为「{newValue}」？\n当前有 {usage} 条资产使用该值，将同步更新。",
                "确认重命名", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (ask != MessageBoxResult.Yes) return;

            bool ok = await _dictRepository.RenameItemAsync(item.DictId, newValue, item.DictValue, CurrentType);
            MessageBox.Show(ok ? "重命名成功，相关资产已同步更新。" : "重命名失败：新值已存在或数据异常！", "提示",
                MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);

            txtNewValue.Clear();
            await LoadValuesAsync();
        }

        private async void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            DictItem? item = SelectedItem();
            if (item == null) return;

            MessageBoxResult ask = MessageBox.Show(
                $"确定删除字典值「{item.DictValue}」？\n（不影响已入库资产中的现有值）",
                "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (ask != MessageBoxResult.Yes) return;

            await _dictRepository.DeleteItemAsync(item.DictId);
            await LoadValuesAsync();
        }

        private async void BtnToggle_Click(object sender, RoutedEventArgs e)
        {
            DictItem? item = SelectedItem();
            if (item == null) return;

            if (item.IsActive)
            {
                MessageBoxResult ask = MessageBox.Show(
                    $"确定停用「{item.DictValue}」？\n停用后新增/编辑下拉中将不再出现，但库中该值保留。",
                    "确认停用", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (ask != MessageBoxResult.Yes) return;
            }

            await _dictRepository.SetActiveAsync(item.DictId, !item.IsActive);
            await LoadValuesAsync();
        }

        private async void BtnSync_Click(object sender, RoutedEventArgs e)
        {
            MessageBoxResult ask = MessageBox.Show(
                $"把 Assets_Master 中所有不在字典里的【{CurrentTypeDisplay()}】值批量补录进字典？",
                "确认同步", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (ask != MessageBoxResult.Yes) return;

            int added = await _dictRepository.SyncFromAssetsAsync(CurrentType);
            MessageBox.Show(added > 0 ? $"已补录 {added} 个新值到字典。" : "没有需要补录的新值。", "同步完成",
                MessageBoxButton.OK, MessageBoxImage.Information);
            await LoadValuesAsync();
        }

        private void TxtNewValue_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                BtnAdd_Click(sender, e);
            }
        }

        private string CurrentTypeDisplay()
            => (cmbType.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "";

        private DictItem? SelectedItem()
        {
            if (dgv.SelectedItem is DictItem item) return item;
            MessageBox.Show("请先选中一行！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return null;
        }
    }

    /// <summary>字典项行模型</summary>
    public class DictItem
    {
        public int DictId { get; set; }
        public string DictType { get; set; } = "";
        public string DictValue { get; set; } = "";
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
        public string ActiveText => IsActive ? "启用" : "停用";
    }
}
