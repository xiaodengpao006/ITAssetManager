using System;
using System.ComponentModel;

namespace ITAssetManager
{
    /// <summary>
    /// IT 运维导航与设备凭据管理 - 数据模型
    /// </summary>
    public class OpsNavigationItem : INotifyPropertyChanged
    {
        public int NavId { get; set; }
        public string Category { get; set; } = "网络设备";
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string IconType { get; set; } = "Web";
        
        private bool _isPinned;
        public bool IsPinned
        {
            get => _isPinned;
            set
            {
                if (_isPinned != value)
                {
                    _isPinned = value;
                    OnPropertyChanged(nameof(IsPinned));
                    OnPropertyChanged(nameof(PinDisplay));
                    OnPropertyChanged(nameof(PinToolTip));
                }
            }
        }

        public string PinDisplay => IsPinned ? "★" : "☆";
        public string PinToolTip => IsPinned ? "取消常用置顶" : "设为常用置顶";

        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public string CreatedBy { get; set; } = string.Empty;

        private string _netStatus = "未知";
        public string NetStatus
        {
            get => _netStatus;
            set
            {
                if (_netStatus != value)
                {
                    _netStatus = value;
                    OnPropertyChanged(nameof(NetStatus));
                    OnPropertyChanged(nameof(StatusDisplay));
                    OnPropertyChanged(nameof(StatusColor));
                }
            }
        }

        private int? _pingLatency;
        public int? PingLatency
        {
            get => _pingLatency;
            set
            {
                if (_pingLatency != value)
                {
                    _pingLatency = value;
                    OnPropertyChanged(nameof(PingLatency));
                    OnPropertyChanged(nameof(StatusDisplay));
                }
            }
        }

        private DateTime? _lastCheckTime;
        public DateTime? LastCheckTime
        {
            get => _lastCheckTime;
            set
            {
                if (_lastCheckTime != value)
                {
                    _lastCheckTime = value;
                    OnPropertyChanged(nameof(LastCheckTime));
                }
            }
        }

        // ==================== UI 交互辅助状态 ====================

        private bool _isPasswordVisible;
        public bool IsPasswordVisible
        {
            get => _isPasswordVisible;
            set
            {
                if (_isPasswordVisible != value)
                {
                    _isPasswordVisible = value;
                    OnPropertyChanged(nameof(IsPasswordVisible));
                    OnPropertyChanged(nameof(PasswordDisplayText));
                }
            }
        }

        public string PasswordDisplayText => IsPasswordVisible ? (string.IsNullOrEmpty(Password) ? "(无密码)" : Password) : (string.IsNullOrEmpty(Password) ? "(无密码)" : "••••••••");

        public bool HasPassword => !string.IsNullOrWhiteSpace(Password);
        public bool HasUsername => !string.IsNullOrWhiteSpace(Username);
        public bool HasIp => !string.IsNullOrWhiteSpace(IpAddress);
        public bool HasUrl => !string.IsNullOrWhiteSpace(Url);

        public string EffectiveUrl
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(Url))
                {
                    return Url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                        ? Url
                        : "http://" + Url;
                }
                if (!string.IsNullOrWhiteSpace(IpAddress))
                {
                    return "http://" + IpAddress;
                }
                return string.Empty;
            }
        }

        public string StatusDisplay
        {
            get
            {
                if (NetStatus == "在线")
                {
                    return PingLatency.HasValue ? $"在线 {PingLatency.Value}ms" : "在线";
                }
                if (NetStatus == "离线") return "离线";
                if (NetStatus == "异常") return "异常";
                return "未检测";
            }
        }

        public string StatusColor => NetStatus switch
        {
            "在线" => "#10B981",    // 绿色
            "离线" => "#EF4444",    // 红色
            "异常" => "#F59E0B",    // 黄色
            _ => "#94A3B8"          // 灰色
        };

        private int _totalChecks;
        public int TotalChecks
        {
            get => _totalChecks;
            set
            {
                if (_totalChecks != value)
                {
                    _totalChecks = value;
                    OnPropertyChanged(nameof(TotalChecks));
                    OnPropertyChanged(nameof(UptimePercent));
                    OnPropertyChanged(nameof(SlaDisplay));
                    OnPropertyChanged(nameof(SlaColor));
                }
            }
        }

        private int _successChecks;
        public int SuccessChecks
        {
            get => _successChecks;
            set
            {
                if (_successChecks != value)
                {
                    _successChecks = value;
                    OnPropertyChanged(nameof(SuccessChecks));
                    OnPropertyChanged(nameof(UptimePercent));
                    OnPropertyChanged(nameof(SlaDisplay));
                    OnPropertyChanged(nameof(SlaColor));
                }
            }
        }

        private DateTime? _offlineStartTime;
        public DateTime? OfflineStartTime
        {
            get => _offlineStartTime;
            set
            {
                if (_offlineStartTime != value)
                {
                    _offlineStartTime = value;
                    OnPropertyChanged(nameof(OfflineStartTime));
                    OnPropertyChanged(nameof(OfflineStartDisplay));
                    OnPropertyChanged(nameof(OfflineDurationDisplay));
                }
            }
        }

        private long _totalDowntimeSeconds;
        public long TotalDowntimeSeconds
        {
            get => _totalDowntimeSeconds;
            set
            {
                if (_totalDowntimeSeconds != value)
                {
                    _totalDowntimeSeconds = value;
                    OnPropertyChanged(nameof(TotalDowntimeSeconds));
                    OnPropertyChanged(nameof(TotalDowntimeDisplay));
                }
            }
        }

        private int _outageCount;
        public int OutageCount
        {
            get => _outageCount;
            set
            {
                if (_outageCount != value)
                {
                    _outageCount = value;
                    OnPropertyChanged(nameof(OutageCount));
                }
            }
        }

        private string _lastErrorReason = string.Empty;
        public string LastErrorReason
        {
            get => _lastErrorReason;
            set
            {
                if (_lastErrorReason != value)
                {
                    _lastErrorReason = value;
                    OnPropertyChanged(nameof(LastErrorReason));
                }
            }
        }

        public double UptimePercent
        {
            get
            {
                if (TotalChecks <= 0)
                {
                    return NetStatus == "离线" ? 0.0 : 100.0;
                }
                return Math.Round((double)SuccessChecks / TotalChecks * 100.0, 2);
            }
        }

        public string SlaDisplay => $"SLA {UptimePercent:F2}%";

        public string SlaColor => UptimePercent >= 99.5
            ? "#10B981"
            : (UptimePercent >= 95.0 ? "#F59E0B" : "#EF4444");

        public string OfflineStartDisplay => OfflineStartTime?.ToString("yyyy-MM-dd HH:mm:ss") ?? "-";

        public string OfflineDurationDisplay
        {
            get
            {
                if (NetStatus == "离线" && OfflineStartTime.HasValue)
                {
                    TimeSpan span = DateTime.Now - OfflineStartTime.Value;
                    return "已离线 " + FormatDuration(span);
                }
                return "-";
            }
        }

        public string TotalDowntimeDisplay => FormatDuration(TimeSpan.FromSeconds(TotalDowntimeSeconds));

        public string LastCheckDisplay => LastCheckTime?.ToString("yyyy-MM-dd HH:mm:ss") ?? "-";

        public static string FormatDuration(TimeSpan span)
        {
            if (span.TotalSeconds <= 0) return "0秒";
            if (span.TotalDays >= 1) return $"{(int)span.TotalDays}天{span.Hours}小时{span.Minutes}分";
            if (span.TotalHours >= 1) return $"{(int)span.TotalHours}小时{span.Minutes}分";
            if (span.TotalMinutes >= 1) return $"{(int)span.TotalMinutes}分{span.Seconds}秒";
            return $"{(int)span.TotalSeconds}秒";
        }

        public void RefreshDuration()
        {
            OnPropertyChanged(nameof(OfflineDurationDisplay));
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        public void OnPropertyChanged(string name)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}