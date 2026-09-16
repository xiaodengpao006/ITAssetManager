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

        public static void ShowAlert(string title, string message)
        {
            try
            {
                Application.Current?.Dispatcher.Invoke(() =>
                {
                    var toast = new OpsAlertToastWindow();
                    toast.txtTitle.Text = title;
                    toast.txtMessage.Text = message;

                    var wa = SystemParameters.WorkArea;
                    toast.Left = Math.Max(0, wa.Right - 396);
                    toast.Top = Math.Max(0, wa.Bottom - 110);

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
