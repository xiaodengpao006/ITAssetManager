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
        }

        private static OpsAlertToastWindow? _activeToast;

        public static void ShowAlert(string title, string message)
        {
            try
            {
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (_activeToast != null && _activeToast.IsLoaded)
                    {
                        _activeToast.txtTitle.Text = title;
                        _activeToast.txtMessage.Text = message;
                        _activeToast._closeTimer.Stop();
                        _activeToast._closeTimer.Start();
                        _activeToast.Activate();
                        return;
                    }

                    var toast = new OpsAlertToastWindow();
                    toast.txtTitle.Text = title;
                    toast.txtMessage.Text = message;

                    var wa = SystemParameters.WorkArea;
                    toast.Left = Math.Max(0, wa.Right - 396);
                    toast.Top = Math.Max(0, wa.Bottom - 110);

                    toast.Closed += (_, _) =>
                    {
                        if (_activeToast == toast) _activeToast = null;
                    };

                    _activeToast = toast;
                    toast.Show();
                    toast._closeTimer.Start();
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine("ShowAlert error: " + ex.Message);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            _closeTimer.Stop();
            Close();
        }
    }
}
