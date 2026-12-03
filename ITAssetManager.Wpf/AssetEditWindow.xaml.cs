using System.Windows;
using ITAssetManager.Wpf.ViewModels;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 统一设备新增/编辑窗口（MVVM 版）。
    /// 视图职责只剩：创建 ViewModel → 设为 DataContext → 订阅关闭事件 → 触发初始化。
    /// 所有字段校验、仓储调用、日志写入都在 AssetEditViewModel 中完成。
    /// </summary>
    public partial class AssetEditWindow : Window
    {
        private readonly AssetEditViewModel _viewModel;

        public AssetEditWindow() : this(null, false) { }

        public AssetEditWindow(string? swNo, bool forceCreateMode = false)
        {
            InitializeComponent();

            _viewModel = new AssetEditViewModel(swNo, forceCreateMode);
            DataContext = _viewModel;

            // ViewModel 请求关闭时（保存成功/取消），窗口设置 DialogResult 并关闭
            _viewModel.RequestClose += OnRequestClose;

            Loaded += async (_, _) =>
            {
                try
                {
                    // 屏幕高度自适应：小屏（如 1366x768）或高 DPI 缩放下，确保窗口高度不超过工作区 90%
                    var workArea = SystemParameters.WorkArea;
                    if (ActualHeight > workArea.Height * 0.90 || Height > workArea.Height * 0.90)
                    {
                        Height = workArea.Height * 0.90;
                    }
                    await _viewModel.InitializeAsync();
                }
                catch (Exception ex)
                {
                    AppLogger.Error("AssetEditWindow.Loaded", ex);
                    MessageBox.Show("初始化设备编辑窗口失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };

            // 关窗退订，避免 VM↔View 事件环在窗口复用场景下滞留引用
            Closed += (_, _) => _viewModel.RequestClose -= OnRequestClose;
        }

        private void OnRequestClose(bool saved)
        {
            try { DialogResult = saved; } catch { }
            Close();
        }
    }
}
