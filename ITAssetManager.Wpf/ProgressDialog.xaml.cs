using System;
using System.Windows;
using System.Windows.Threading;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 现代化通用动感进度提示对话框（会动的流光进度条 + 精确数字百分比 + 多阶段状态文本）
    /// </summary>
    public partial class ProgressDialog : Window
    {
        public ProgressDialog() : this("任务处理中", "正在准备数据，请稍候...")
        {
        }

        public ProgressDialog(string title, string initialStatus)
        {
            InitializeComponent();
            lblTitle.Text = title;
            lblStatus.Text = initialStatus;
        }

        /// <summary>
        /// 线程安全地更新当前进度与状态文本
        /// </summary>
        public void UpdateProgress(int percent, string message)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Render, () => UpdateProgress(percent, message));
                return;
            }

            int clamped = Math.Clamp(percent, 0, 100);
            progressBar.Value = clamped;
            lblPercent.Text = $"{clamped}%";
            if (!string.IsNullOrWhiteSpace(message))
            {
                lblStatus.Text = message;
            }

            // 若进度为 0 或 100，或需要流光效果，可开启平滑过渡
            if (progressBar.IsIndeterminate && clamped > 0)
            {
                progressBar.IsIndeterminate = false;
            }
        }

        /// <summary>
        /// 标记任务已完成并延迟平滑自动关闭
        /// </summary>
        public void Complete(string completionMessage = "处理完成！")
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Normal, () => Complete(completionMessage));
                return;
            }

            progressBar.Value = 100;
            lblPercent.Text = "100%";
            lblStatus.Text = completionMessage;

            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                try
                {
                    DialogResult = true;
                }
                catch
                {
                    Close();
                }
            };
            timer.Start();
        }
    }
}
