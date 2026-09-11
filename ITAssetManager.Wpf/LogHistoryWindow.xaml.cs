using System.Data;
using System.Windows;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 资产变更履历：按时间倒序显示某设备的所有操作日志，分页加载（每页 50 条 + 加载更多），
    /// 避免履历较多的设备一次性全量查询。
    /// </summary>
    public partial class LogHistoryWindow : Window
    {
        private const int PageSize = 50;

        private readonly AssetRepository _assetRepository = new();
        private readonly string _swNo;

        /// <summary>已加载的履历表（跨页追加行，DataView 自动刷新）</summary>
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

        private async void BtnLoadMore_Click(object sender, RoutedEventArgs e)
        {
            await LoadPageAsync(reset: false);
        }

        /// <summary>
        /// 分页拉取履历：一次取 PageSize + 1 条，多出的 1 条用于判断是否还有下一页。
        /// 首页绑定 ItemsSource，后续页只追加行（同一 DataTable → DataView 自动更新）。
        /// </summary>
        private async Task LoadPageAsync(bool reset)
        {
            if (reset)
            {
                _offset = 0;
                _table.Clear();
            }

            // 加载期间禁用按钮，防止重复点击触发并发查询；结束后按是否有下一页重新启用
            btnLoadMore.IsEnabled = false;
            try
            {
                // 与主界面抽屉履历同口径，SQL 集中在 AssetRepository
                DataTable dt = await _assetRepository.GetAssetLogsPageAsync(_swNo, _offset, PageSize + 1);

                // 首次加载：克隆列结构作为绑定表，并挂到 DataGrid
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
                    if (added == PageSize) break; // 第 51 条只用于探测“还有更多”
                    _table.ImportRow(row);
                    added++;
                }

                _offset += added;
                bool hasMore = dt.Rows.Count > PageSize;
                lblLogCount.Text = $"已加载 {_offset} 条" + (hasMore ? "（点击按钮加载更多）" : "（全部）");
                btnLoadMore.Visibility = hasMore ? Visibility.Visible : Visibility.Collapsed;
                btnLoadMore.IsEnabled = hasMore;
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载履历失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                btnLoadMore.Visibility = Visibility.Collapsed;
            }
        }
    }
}
