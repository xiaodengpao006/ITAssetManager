using System;
using System.ComponentModel;

namespace ITAssetManager
{
    /// <summary>
    /// 运维导航 / 核心网站历史掉线故障日志实体
    /// </summary>
    public class OpsNavOutageLog : INotifyPropertyChanged
    {
        public int LogId { get; set; }
        public int NavId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Target { get; set; } = string.Empty;
        public DateTime OfflineAt { get; set; }
        public DateTime? RecoveredAt { get; set; }
        public int DurationSeconds { get; set; }
        public string ErrorReason { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public string OfflineAtDisplay => OfflineAt.ToString("yyyy-MM-dd HH:mm:ss");
        public string RecoveredAtDisplay => RecoveredAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "(正在故障中...)";

        public string DurationDisplay
        {
            get
            {
                if (RecoveredAt.HasValue)
                {
                    return OpsNavigationItem.FormatDuration(TimeSpan.FromSeconds(DurationSeconds));
                }
                return OpsNavigationItem.FormatDuration(DateTime.Now - OfflineAt);
            }
        }

        public string StatusDisplay => RecoveredAt.HasValue ? "已恢复" : "持续故障中";
        public string StatusColor => RecoveredAt.HasValue ? "#10B981" : "#EF4444";
        public string StatusBg => RecoveredAt.HasValue ? "#1510B981" : "#1AEF4444";
        public string StatusBorder => RecoveredAt.HasValue ? "#3310B981" : "#33EF4444";

        public event PropertyChangedEventHandler? PropertyChanged;
        public void RefreshDuration() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DurationDisplay)));
    }
}