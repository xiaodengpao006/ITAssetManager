using System;
using System.Collections.Generic;
using System.Data;
using System.Windows;
using System.Windows.Input;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 重复序列号检测：列出台账中“同一序列号对应多条资产”的记录（排除占位序列号），
    /// 便于巡检自查。历史重复数据可人工核对后处理；采集入库已按序列号去重 + 数据库唯一索引兜底。
    /// </summary>
    public partial class DuplicateSerialsWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();

        public DuplicateSerialsWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadDataAsync();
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

        private async System.Threading.Tasks.Task LoadDataAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetDuplicateSerialsAsync();
                List<DuplicateSerialItem> rows = new();
                if (dt != null)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        rows.Add(new DuplicateSerialItem
                        {
                            SwNo = row["资产编号"]?.ToString() ?? "",
                            HostSn = row["序列号"]?.ToString() ?? "",
                            OwnerName = row["姓名"]?.ToString() ?? "",
                            Department = row["使用部门"]?.ToString() ?? "",
                            Status = row["状态"]?.ToString() ?? "",
                            Site = row["厂区"]?.ToString() ?? ""
                        });
                    }
                }
                dgv.ItemsSource = rows;
                lblSummary.Text = rows.Count > 0
                    ? $"共 {rows.Count} 条记录涉及重复序列号（同序列号多台，请人工核对）"
                    : "未发现重复序列号";
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public class DuplicateSerialItem
        {
            public string SwNo { get; set; } = "";
            public string HostSn { get; set; } = "";
            public string OwnerName { get; set; } = "";
            public string Department { get; set; } = "";
            public string Status { get; set; } = "";
            public string Site { get; set; } = "";
        }
    }
}
