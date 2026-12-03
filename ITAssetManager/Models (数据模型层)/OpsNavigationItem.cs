using System;
using System.Collections.ObjectModel;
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
        
        private string _probeProtocol = "自动";
        public string ProbeProtocol
        {
            get => _probeProtocol;
            set
            {
                if (_probeProtocol != value)
                {
                    _probeProtocol = value;
                    OnPropertyChanged(nameof(ProbeProtocol));
                    OnPropertyChanged(nameof(MonitorProtocol));
                }
            }
        }

        private int? _probePort;
        public int? ProbePort
        {
            get => _probePort;
            set
            {
                if (_probePort != value)
                {
                    _probePort = value;
                    OnPropertyChanged(nameof(ProbePort));
                    OnPropertyChanged(nameof(MonitorProtocol));
                }
            }
        }

        public int ConsecutiveFailures { get; set; } = 0;
        public bool HasAlertedThisOutage { get; set; } = false;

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
                    OnPropertyChanged(nameof(LatencyDisplay));
                    OnPropertyChanged(nameof(LatencyColor));
                    OnPropertyChanged(nameof(OfflineDurationDisplay));
                    OnPropertyChanged(nameof(UptimePercent));
                    OnPropertyChanged(nameof(SlaDisplay));
                    OnPropertyChanged(nameof(SlaColor));
                    OnPropertyChanged(nameof(SlaBg));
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
                    OnPropertyChanged(nameof(LatencyDisplay));
                    OnPropertyChanged(nameof(LatencyColor));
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
                    OnPropertyChanged(nameof(LastCheckDisplay));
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
                    OnPropertyChanged(nameof(SlaBg));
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
                    OnPropertyChanged(nameof(SlaBg));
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
                double pct = (double)SuccessChecks / TotalChecks * 100.0;
                return Math.Round(Math.Clamp(pct, 0.0, 100.0), 2);
            }
        }

        public string SlaDisplay => $"SLA {UptimePercent:F2}%";

        public string SlaColor => UptimePercent >= 99.5
            ? "#10B981"
            : (UptimePercent >= 95.0 ? "#F59E0B" : "#EF4444");

        public string SlaBg => UptimePercent >= 99.5
            ? "#1810B981"
            : (UptimePercent >= 95.0 ? "#18F59E0B" : "#18EF4444");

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

        public string TotalDowntimeDisplay => FormatDuration(TimeSpan.FromSeconds(Math.Max(0L, TotalDowntimeSeconds)));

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

        public ObservableCollection<HeartbeatTick> Heartbeats { get; } = new();

        public void InitializeHeartbeats(int count = 28)
        {
            if (Heartbeats.Count > 0) return;
            DateTime baseTime = DateTime.Now.AddSeconds(-count * 30);
            for (int i = 0; i < count; i++)
            {
                DateTime t = baseTime.AddSeconds(i * 30);
                if (i == count - 1 && LastCheckTime.HasValue && NetStatus != "未知")
                {
                    bool up = NetStatus == "在线";
                    int lat = PingLatency ?? (up ? 15 : 0);
                    Heartbeats.Add(new HeartbeatTick
                    {
                        IsPending = false,
                        IsUp = up,
                        LatencyMs = lat,
                        Timestamp = LastCheckTime.Value,
                        ToolTipText = up
                            ? $"[{LastCheckTime.Value:HH:mm:ss}] 正常在线 · 响应时间 {lat}ms"
                            : $"[{LastCheckTime.Value:HH:mm:ss}] 离线异常 · {(string.IsNullOrWhiteSpace(LastErrorReason) ? "响应超时" : LastErrorReason)}"
                    });
                }
                else
                {
                    Heartbeats.Add(new HeartbeatTick
                    {
                        IsPending = true,
                        IsUp = true,
                        LatencyMs = 0,
                        Timestamp = t,
                        ToolTipText = $"[{t:HH:mm:ss}] 等待巡检采样"
                    });
                }
            }
        }

        public void RecordHeartbeat(bool isUp, int latencyMs, DateTime time, string? reason = null)
        {
            var tick = new HeartbeatTick
            {
                IsPending = false,
                IsUp = isUp,
                LatencyMs = latencyMs,
                Timestamp = time,
                ToolTipText = isUp
                    ? $"[{time:HH:mm:ss}] 正常在线 · 响应时间 {latencyMs}ms"
                    : $"[{time:HH:mm:ss}] 故障掉线 · {(string.IsNullOrWhiteSpace(reason) ? "响应超时" : reason)}"
            };

            Heartbeats.Add(tick);
            while (Heartbeats.Count > 28)
            {
                Heartbeats.RemoveAt(0);
            }
            OnPropertyChanged(nameof(Heartbeats));
            OnPropertyChanged(nameof(LatencyDisplay));
            OnPropertyChanged(nameof(LatencyColor));
        }

        public static bool IsAutoProtocol(string? protocol) =>
            string.IsNullOrWhiteSpace(protocol) ||
            string.Equals(protocol.Trim(), "自动", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(protocol.Trim(), "Auto", StringComparison.OrdinalIgnoreCase);

        public string MonitorProtocol
        {
            get
            {
                if (!IsAutoProtocol(ProbeProtocol))
                {
                    string p = ProbeProtocol.Trim().ToUpperInvariant();
                    return ProbePort.HasValue && ProbePort.Value > 0
                        ? $"{p}:{ProbePort.Value}"
                        : p;
                }
                var endpoint = ParseTargetEndpoint();
                if (endpoint.Port.HasValue && endpoint.Port.Value > 0 && endpoint.Port.Value != 80 && endpoint.Port.Value != 443)
                {
                    return $"TCP:{endpoint.Port.Value}";
                }
                if (string.Equals(endpoint.Protocol, "HTTPS", StringComparison.OrdinalIgnoreCase)) return "HTTPS";
                if (string.Equals(endpoint.Protocol, "HTTP", StringComparison.OrdinalIgnoreCase)) return "HTTP";
                if (!string.IsNullOrWhiteSpace(IpAddress)) return "PING";
                return "HTTP";
            }
        }

        public (string Host, int? Port, string Protocol) ParseTargetEndpoint()
        {
            string trimmedIp = IpAddress?.Trim() ?? string.Empty;
            string effectiveUrl = EffectiveUrl;
            bool hasUrl = !string.IsNullOrWhiteSpace(effectiveUrl) && Uri.TryCreate(effectiveUrl, UriKind.Absolute, out var parsedUri);
            Uri? uri = hasUrl ? new Uri(effectiveUrl) : null;

            // 拆分 IP:Port（兼容 IPv6 [::1]:8080，不破坏裸 IPv6 地址）
            string ipOnly = trimmedIp;
            int? ipPort = null;
            if (!string.IsNullOrEmpty(trimmedIp))
            {
                if (trimmedIp.StartsWith('[') && trimmedIp.Contains("]:"))
                {
                    int close = trimmedIp.IndexOf("]:", StringComparison.Ordinal);
                    ipOnly = trimmedIp[1..close];
                    if (int.TryParse(trimmedIp[(close + 2)..], out int p6) && p6 > 0 && p6 <= 65535) ipPort = p6;
                }
                else
                {
                    int firstColon = trimmedIp.IndexOf(':');
                    if (firstColon > 0 && trimmedIp.IndexOf(':', firstColon + 1) < 0)
                    {
                        if (int.TryParse(trimmedIp[(firstColon + 1)..], out int p4) && p4 > 0 && p4 <= 65535)
                        {
                            ipOnly = trimmedIp[..firstColon].Trim();
                            ipPort = p4;
                        }
                    }
                }
            }

            // 1. 显式指定协议时严格遵从用户配置（修复显式 Ping / Http 被忽略的问题）
            if (!IsAutoProtocol(ProbeProtocol))
            {
                string explicitProto = ProbeProtocol.Trim().ToUpperInvariant();
                if (explicitProto == "PING")
                {
                    string pingHost = !string.IsNullOrWhiteSpace(ipOnly) ? ipOnly : (uri?.Host ?? "");
                    return (pingHost, null, "PING");
                }
                if (explicitProto == "HTTP" || explicitProto == "HTTPS")
                {
                    int? httpPort = ProbePort ?? (uri != null && !uri.IsDefaultPort ? uri.Port : (int?)null);
                    string httpHost = uri?.Host ?? ipOnly;
                    string scheme = uri != null ? uri.Scheme.ToUpperInvariant() : explicitProto;
                    return (httpHost, httpPort, scheme);
                }
                if (explicitProto == "TCP")
                {
                    int? tcpPort = ProbePort ?? ipPort ?? (uri?.Port > 0 ? uri.Port : (int?)null);
                    string tcpHost = !string.IsNullOrWhiteSpace(ipOnly) ? ipOnly : (uri?.Host ?? "");
                    return (tcpHost, tcpPort, "TCP");
                }
            }

            // 2. 自动模式：显式端口或 IP:Port 优先走 TCP 端口探测
            int? resolvedPort = (ProbePort.HasValue && ProbePort.Value > 0) ? ProbePort : ipPort;
            if (resolvedPort.HasValue && resolvedPort.Value > 0)
            {
                string host = !string.IsNullOrWhiteSpace(ipOnly) ? ipOnly : (uri?.Host ?? "");
                return (host, resolvedPort.Value, "TCP");
            }

            // 3. 标准网址走 HTTP/HTTPS 探测（含非标准端口如 :5000 则按 URL 方案/端口正确识别）
            if (!string.IsNullOrWhiteSpace(Url) && uri != null)
            {
                bool isCustomPort = uri.Port > 0 && uri.Port != 80 && uri.Port != 443;
                if (isCustomPort && !string.IsNullOrWhiteSpace(ipOnly))
                {
                    return (uri.Host, uri.Port, "TCP");
                }
                return (uri.Host, uri.Port > 0 ? uri.Port : (int?)null, uri.Scheme.ToUpperInvariant());
            }

            return (ipOnly, null, "PING");
        }

        public string LatencyDisplay => PingLatency.HasValue ? $"{PingLatency.Value} ms" : (NetStatus == "离线" ? "超时" : "-");

        public string LatencyColor => NetStatus == "离线"
            ? "#EF4444"
            : (PingLatency.HasValue ? (PingLatency.Value < 100 ? "#10B981" : (PingLatency.Value < 300 ? "#F59E0B" : "#EF4444")) : "#94A3B8");

        public string CategoryBadge => Category switch
        {
            "网络设备" => "网络设备",
            "办公打印机" => "办公打印",
            "安全防护" => "安全防护",
            "服务器/NAS" => "服务器/NAS",
            "业务系统" => "业务系统",
            _ => Category
        };

        public event PropertyChangedEventHandler? PropertyChanged;
        public void OnPropertyChanged(string name)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    /// <summary>
    /// 服务可用性监控心跳状态条单刻度
    /// </summary>
    public class HeartbeatTick : INotifyPropertyChanged
    {
        private bool _isPending = false;
        public bool IsPending
        {
            get => _isPending;
            set
            {
                if (_isPending != value)
                {
                    _isPending = value;
                    OnPropertyChanged(nameof(IsPending));
                    OnPropertyChanged(nameof(FillColor));
                }
            }
        }

        private bool _isUp = true;
        public bool IsUp
        {
            get => _isUp;
            set
            {
                if (_isUp != value)
                {
                    _isUp = value;
                    OnPropertyChanged(nameof(IsUp));
                    OnPropertyChanged(nameof(FillColor));
                }
            }
        }

        private int _latencyMs = 10;
        public int LatencyMs
        {
            get => _latencyMs;
            set
            {
                if (_latencyMs != value)
                {
                    _latencyMs = value;
                    OnPropertyChanged(nameof(LatencyMs));
                    OnPropertyChanged(nameof(FillColor));
                }
            }
        }

        public DateTime Timestamp { get; set; } = DateTime.Now;
        public string ToolTipText { get; set; } = string.Empty;

        public string FillColor => IsPending
            ? "#CBD5E1" // 中性现代浅灰（Slate-300），表示尚未采样的占位刻度
            : (IsUp ? (LatencyMs > 400 ? "#F59E0B" : "#10B981") : "#EF4444");

        public event PropertyChangedEventHandler? PropertyChanged;
        public void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}