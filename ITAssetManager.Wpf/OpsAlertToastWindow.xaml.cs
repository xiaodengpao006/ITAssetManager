using System;
using System.Windows;
using System.Windows.Threading;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 异常节点桌面微型防抖气泡告警窗（右下角常驻显示 6 秒并支持即时关闭）
    /// </summary>
    public partial class OpsAlertToastWindow : Window
    {
        private readonly DispatcherTimer _closeTimer;

        public OpsAlertToastWindow()
        {
            InitializeComponent();
            _closeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
            _closeTimer.Tick += (_, _) =>
            {
                _closeTimer.Stop();
                try { Close(); } catch { }
            };
            SizeChanged += (_, _) => PositionAtBottomRight();
            Closed += (_, _) => _closeTimer.Stop();
        }

        private void PositionAtBottomRight()
        {
            var wa = SystemParameters.WorkArea;
            double h = ActualHeight > 0 ? ActualHeight : 112;
            double w = ActualWidth > 0 ? ActualWidth : 380;
            Left = Math.Max(wa.Left, wa.Right - w - 14);
            Top = Math.Max(wa.Top, wa.Bottom - h - 14);
        }

        private static OpsAlertToastWindow? _activeToast;

        public static void ShowAlert(string title, string message)
        {
            try
            {
                Application.Current?.Dispatcher.InvokeAsync(() =>
                {
                    if (_activeToast != null && _activeToast.IsLoaded)
                    {
                        _activeToast.txtTitle.Text = title;
                        _activeToast.txtMessage.Text = message;
                        _activeToast._closeTimer.Stop();
                        _activeToast._closeTimer.Start();
                        _activeToast.PositionAtBottomRight();
                        return;
                    }

                    var toast = new OpsAlertToastWindow();
                    toast.txtTitle.Text = title;
                    toast.txtMessage.Text = message;
                    toast.PositionAtBottomRight();

                    toast.Closed += (_, _) =>
                    {
                        if (_activeToast == toast) _activeToast = null;
                    };

                    _activeToast = toast;
                    toast.Show();
                    toast.PositionAtBottomRight();
                    toast._closeTimer.Start();
                });
            }
            catch (Exception ex)
            {
                AppLogger.Warn("OpsAlertToastWindow.ShowAlert", ex);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            _closeTimer.Stop();
            Close();
        }
    }
}
