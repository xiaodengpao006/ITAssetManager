using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 网络拓扑与链路互联全景图窗口 (IEEE 802.1AB LLDP / CDP)
    /// </summary>
    public partial class NetworkTopologyWindow : Window
    {
        private readonly AssetRepository _assetRepository = new();
        private static readonly BrushConverter _brushConverter = new();
        private readonly System.Collections.ObjectModel.ObservableCollection<SwitchPortLocationItem> _locateResults = new();
        private readonly System.Threading.CancellationTokenSource _closeCts = new();
        private bool _isClosed;
        private bool _isLoadingTopo;
        private bool _isLocating;
        private List<NetworkDeviceTarget> _lastDevices = new();
        private NetworkTopologyService.TopologyGraphResult? _lastGraph;

        private static SolidColorBrush FreezeBrush(byte a, byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        private static readonly SolidColorBrush BrushLinkActive = FreezeBrush(200, 16, 185, 129);
        private static readonly SolidColorBrush BrushLinkCongested = FreezeBrush(220, 245, 158, 11);
        private static readonly SolidColorBrush BrushLinkBroken = FreezeBrush(200, 239, 68, 68);
        private static readonly SolidColorBrush BrushBadgeBg = FreezeBrush(230, 15, 23, 42);
        private static readonly SolidColorBrush BrushBadgeBorder = FreezeBrush(120, 71, 85, 105);
        private static readonly SolidColorBrush BrushBadgeText = FreezeBrush(255, 148, 163, 184);
        private static readonly SolidColorBrush BrushCardBg = FreezeBrush(255, 30, 41, 59);
        private static readonly SolidColorBrush BrushCardHoverBg = FreezeBrush(255, 51, 65, 85);
        private static readonly SolidColorBrush BrushLayerBg = FreezeBrush(130, 15, 23, 42);
        private static readonly SolidColorBrush BrushLayerText = FreezeBrush(255, 148, 163, 184);
        private static readonly DoubleCollection BrokenDash = new() { 4, 3 };

        static NetworkTopologyWindow()
        {
            BrokenDash.Freeze();
        }

        public NetworkTopologyWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            dgvLocateResults.ItemsSource = _locateResults;
            Closing += (_, _) =>
            {
                _isClosed = true;
                try { _closeCts.Cancel(); } catch { }
            };
            Closed += (_, _) => _closeCts.Dispose();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadTopologyAsync();
        }

        private async Task LoadTopologyAsync()
        {
            if (_isLoadingTopo || _isClosed) return;
            _isLoadingTopo = true;
            btnRefresh.IsEnabled = false;
            btnRefresh.Content = "扫描中...";

            try
            {
                DataTable dt = await _assetRepository.GetNetworkDevicesAsync("", "", "", "", "", "", "", "");
                if (_isClosed) return;

                var devices = new List<NetworkDeviceTarget>();
                if (dt != null)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        devices.Add(new NetworkDeviceTarget
                        {
                            AssetName = row["名称"]?.ToString() ?? "",
                            DeviceType = row["设备类型"]?.ToString() ?? "",
                            Model = row["型号"]?.ToString() ?? "",
                            IpAddress = row["IP地址"]?.ToString() ?? "",
                            Brand = row["品牌"]?.ToString() ?? "",
                            SwNo = row["资产编号"]?.ToString() ?? "",
                            NetStatus = row["网络状态"]?.ToString() ?? "在线",
                            LocationDisplay = $"{row["厂区"]} {row["楼层"]}".Trim()
                        });
                    }
                }

                if (devices.Count == 0)
                {
                    lblSummary.Text = "当前未检索到网络设备，请先在网络设备台账中登记设备。";
                    cvsTopology.Children.Clear();
                    if (FindName("bdTopoEmpty") is UIElement empty) empty.Visibility = Visibility.Visible;
                    return;
                }

                if (FindName("bdTopoEmpty") is UIElement emptyEl) emptyEl.Visibility = Visibility.Collapsed;

                double w = Math.Max(cvsTopology.ActualWidth, 1180);
                double h = Math.Max(cvsTopology.ActualHeight, 660);
                var result = await NetworkTopologyService.BuildTopologyGraphAsync(devices, w, h, _closeCts.Token);
                if (_isClosed) return;

                _lastDevices = devices;
                _lastGraph = result;
                lblSummary.Text = result.SummaryText;

                RenderTopology(result);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!_isClosed) lblSummary.Text = "加载拓扑异常：" + ex.Message;
            }
            finally
            {
                _isLoadingTopo = false;
                if (!_isClosed)
                {
                    btnRefresh.IsEnabled = true;
                    btnRefresh.Content = "重新扫描";
                }
            }
        }

        private void RenderTopology(NetworkTopologyService.TopologyGraphResult graph)
        {
            cvsTopology.Children.Clear();

            // 动态扩展画布尺寸，防止宽层级节点或深层拓扑被裁切
            double maxX = graph.Nodes.Count > 0 ? graph.Nodes.Max(n => n.X + 220) : 1180;
            double maxY = graph.Nodes.Count > 0 ? graph.Nodes.Max(n => n.Y + 130) : 660;
            cvsTopology.Width = Math.Max(1180, maxX);
            cvsTopology.Height = Math.Max(660, maxY);

            // 1. 先绘制链路连接线（按真实 DynamicLinkColor 区分畅通/拥塞/中断）
            foreach (var link in graph.Links)
            {
                Brush strokeBrush = !link.IsActive
                    ? BrushLinkBroken
                    : (link.BandwidthStatus == "拥塞" ? BrushLinkCongested : BrushLinkActive);

                var line = new Line
                {
                    X1 = link.X1,
                    Y1 = link.Y1,
                    X2 = link.X2,
                    Y2 = link.Y2,
                    StrokeThickness = link.BandwidthStatus == "拥塞" ? 2.5 : 2,
                    Stroke = strokeBrush,
                    StrokeDashArray = link.IsActive ? null : BrokenDash
                };
                cvsTopology.Children.Add(line);

                double midX = (link.X1 + link.X2) / 2.0;
                double midY = (link.Y1 + link.Y2) / 2.0;

                var portBadge = new Border
                {
                    Background = BrushBadgeBg,
                    BorderBrush = link.BandwidthStatus == "拥塞" ? BrushLinkCongested : BrushBadgeBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(5, 1.5, 5, 1.5),
                    ToolTip = $"{link.SourceName} [{link.SourcePort}] ── {link.TargetName} [{link.TargetPort}]\n链路速率：{link.LinkSpeed} · 负载：{link.BandwidthUsagePercent}% ({link.BandwidthStatus})"
                };

                var txtPort = new TextBlock
                {
                    Text = link.Label,
                    FontSize = 9.5,
                    Foreground = link.BandwidthStatus == "拥塞" ? BrushLinkCongested : BrushBadgeText
                };
                portBadge.Child = txtPort;

                Canvas.SetLeft(portBadge, midX - 48);
                Canvas.SetTop(portBadge, midY - 10);
                cvsTopology.Children.Add(portBadge);
            }

            // 2. 绘制设备卡片节点
            foreach (var node in graph.Nodes)
            {
                var card = CreateNodeCard(node);
                Canvas.SetLeft(card, node.X);
                Canvas.SetTop(card, node.Y);
                cvsTopology.Children.Add(card);
            }
        }

        private Border CreateNodeCard(TopologyNodeItem node)
        {
            Brush statusBrush = Brushes.Gray;
            if (_brushConverter.ConvertFromString(node.StatusColor) is Brush parsedBrush)
            {
                if (parsedBrush.CanFreeze) parsedBrush.Freeze();
                statusBrush = parsedBrush;
            }

            var border = new Border
            {
                Width = 176,
                Height = 76,
                Background = BrushCardBg,
                BorderBrush = statusBrush,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 7, 10, 7),
                Cursor = Cursors.Hand,
                ToolTip = $"【{node.Name}】\n资产编号：{node.SwNo}\n设备类型：{node.DeviceType}\n管理 IP：{node.IpAddress}\n物理位置：{node.Location}\n网络状态：{node.NetStatus}\n拓扑层级：{node.LayerName}\n(双击查看设备详情)"
            };

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 第一行：Lucide 矢量图标 + 名称
            var row1 = new StackPanel { Orientation = Orientation.Horizontal };
            if (TryFindResource(node.IconKey) is Geometry iconGeo)
            {
                var iconPath = new System.Windows.Shapes.Path
                {
                    Data = iconGeo,
                    Width = 13,
                    Height = 13,
                    Stretch = Stretch.Uniform,
                    Stroke = statusBrush,
                    StrokeThickness = 1.8,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                row1.Children.Add(iconPath);
            }
            var title = new TextBlock
            {
                Text = node.Name,
                FontWeight = FontWeights.SemiBold,
                FontSize = 11.5,
                Foreground = Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 132,
                VerticalAlignment = VerticalAlignment.Center
            };
            row1.Children.Add(title);
            Grid.SetRow(row1, 0);
            grid.Children.Add(row1);

            // 第二行：IP 地址
            var row2 = new TextBlock
            {
                Text = string.IsNullOrEmpty(node.IpAddress) ? "无管理 IP" : node.IpAddress,
                FontSize = 10,
                Foreground = BrushBadgeText,
                FontFamily = new FontFamily("Consolas, Courier New"),
                Margin = new Thickness(0, 3, 0, 0)
            };
            Grid.SetRow(row2, 1);
            grid.Children.Add(row2);

            // 第三行：层级小标签 + 状态指示
            var row3 = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            var layerBadge = new Border
            {
                Background = BrushLayerBg,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1, 5, 1)
            };
            var layerText = new TextBlock
            {
                Text = node.LayerName,
                FontSize = 9,
                Foreground = BrushLayerText
            };
            layerBadge.Child = layerText;
            DockPanel.SetDock(layerBadge, Dock.Left);
            row3.Children.Add(layerBadge);

            var statusDot = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            var dot = new Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = statusBrush,
                Margin = new Thickness(0, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var statusTxt = new TextBlock
            {
                Text = node.NetStatus,
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = statusBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            statusDot.Children.Add(dot);
            statusDot.Children.Add(statusTxt);
            row3.Children.Add(statusDot);

            Grid.SetRow(row3, 2);
            grid.Children.Add(row3);

            border.Child = grid;

            border.MouseEnter += (_, _) => border.Background = BrushCardHoverBg;
            border.MouseLeave += (_, _) => border.Background = BrushCardBg;

            border.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount == 2)
                {
                    var detailWin = new NetworkDeviceDetailWindow(node.SwNo);
                    detailWin.ShowDialogCentered(this);
                    _ = LoadTopologyAsync();
                }
            };

            return border;
        }

        private void BtnToggleLocator_Click(object sender, RoutedEventArgs e)
        {
            pnlPortLocator.Visibility = pnlPortLocator.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            if (pnlPortLocator.Visibility == Visibility.Visible)
            {
                txtLocateInput.Focus();
                if (_locateResults.Count == 0)
                {
                    _ = BulkLocateInternalAsync();
                }
            }
        }

        private void BtnCloseLocator_Click(object sender, RoutedEventArgs e)
        {
            pnlPortLocator.Visibility = Visibility.Collapsed;
        }

        private async void BtnExecuteLocate_Click(object sender, RoutedEventArgs e)
        {
            if (_isLocating || _isClosed) return;
            string kw = txtLocateInput.Text.Trim();
            if (string.IsNullOrWhiteSpace(kw))
            {
                MessageBox.Show("请输入终端 IP 地址、物理 MAC、资产编号或姓名！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _isLocating = true;
            btnExecuteLocate.IsEnabled = false;
            try
            {
                var assets = await _assetRepository.GetFilteredAssetListAsync("", "", "", "在用", false, kw, null, 0, 10);
                if (_isClosed) return;
                if (assets.Count == 0)
                {
                    bool isValidIp = System.Net.IPAddress.TryParse(kw, out _);
                    string cleanMac = kw.Replace(":", "").Replace("-", "").Replace(".", "");
                    bool isValidMac = cleanMac.Length == 12 && cleanMac.All(Uri.IsHexDigit);
                    if (!isValidIp && !isValidMac)
                    {
                        MessageBox.Show($"台账中未找到匹配「{kw}」的在用终端；如需临时探测，请输入合法 IPv4 或 MAC 地址。", "未找到终端", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }
                    assets.Add(new Asset
                    {
                        SwNo = "PROBE-" + DateTime.Now.ToString("HHmmss"),
                        AssetName = "临时定位探针",
                        IPAddress = isValidIp ? kw : "",
                        MacAddress = isValidMac ? kw : ""
                    });
                }

                _locateResults.Clear();
                foreach (var a in assets)
                {
                    if (_isClosed) break;
                    var item = await SwitchPortLocatorService.Instance.LocateAssetPortAsync(a, _lastDevices, _closeCts.Token);
                    _locateResults.Add(item);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                MessageBox.Show("定位异常: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isLocating = false;
                if (!_isClosed) btnExecuteLocate.IsEnabled = true;
            }
        }

        private async void BtnBulkLocateAll_Click(object sender, RoutedEventArgs e)
        {
            await BulkLocateInternalAsync();
        }

        private async Task BulkLocateInternalAsync()
        {
            if (_isLocating || _isClosed) return;
            _isLocating = true;
            btnBulkLocateAll.IsEnabled = false;
            btnBulkLocateAll.Content = "定位中...";
            try
            {
                var assets = await _assetRepository.GetFilteredAssetListAsync("", "", "", "在用", false, "", null, 0, 30);
                if (_isClosed) return;
                var items = await SwitchPortLocatorService.Instance.BulkLocateAssetsAsync(assets, _lastDevices, null, _closeCts.Token);
                if (_isClosed) return;
                _locateResults.Clear();
                foreach (var item in items)
                {
                    _locateResults.Add(item);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量定位异常: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isLocating = false;
                if (!_isClosed)
                {
                    btnBulkLocateAll.IsEnabled = true;
                    btnBulkLocateAll.Content = "全员定位";
                }
            }
        }

        private void BtnDiagnoseLinks_Click(object sender, RoutedEventArgs e)
        {
            if (_lastGraph == null || _lastGraph.Links.Count == 0)
            {
                MessageBox.Show("当前拓扑链路为空，请先点击【重新扫描】！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnDiagnoseLinks.IsEnabled = false;
            try
            {
                NetworkTopologyService.EnrichDynamicLinkHealth(_lastGraph.Links);
                RenderTopology(_lastGraph);

                int congested = _lastGraph.Links.Count(l => l.BandwidthStatus == "拥塞");
                int broken = _lastGraph.Links.Count(l => !l.IsActive);
                int normal = _lastGraph.Links.Count(l => l.BandwidthStatus == "正常" && l.IsActive);

                string msg = $"全网链路实时诊断完成：\n\n• 正常畅通链路：{normal} 条\n• 高危拥塞链路 (>80%)：{congested} 条（画布已琥珀色高亮）\n• 离线中断链路：{broken} 条（画布已红色虚线高亮）\n\n双击设备卡片可打开对应设备的详情看板。";
                MessageBox.Show(msg, "链路诊断报告", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally
            {
                btnDiagnoseLinks.IsEnabled = true;
            }
        }

        private async void BtnQuarantinePort_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is SwitchPortLocationItem item)
            {
                if (!CurrentUser.IsAdmin)
                {
                    MessageBox.Show("交换机端口应急隔离为管理员高危操作，当前账号无权执行！", "权限拦截", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (!item.IsSnmpVerified || !item.ResolvedIfIndex.HasValue || item.ResolvedIfIndex.Value <= 0)
                {
                    MessageBox.Show($"该定位结果（{item.PortName}）为网段启发式推算，未经 SNMP FDB/IF-MIB 实测确认真实 ifIndex，已拦截远程断网以防误关核心或管理端口。",
                        "安全拦截", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (MessageBox.Show($"确定要对终端【{item.AssetName} ({item.IpAddress})】所在的交换机【{item.SwitchName}】物理端口【{item.PortName} (ifIndex={item.ResolvedIfIndex})】执行【应急端口隔离 (Shutdown)】吗？\n\n隔离后该端口将立即切断物理通信！",
                    "高危操作确认", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                {
                    btn.IsEnabled = false;
                    try
                    {
                        var res = await SwitchPortLocatorService.Instance.QuarantinePortAsync(
                            item.SwitchIp, item.PortName, item.MacAddress,
                            verifiedIfIndex: item.ResolvedIfIndex,
                            isSnmpVerified: item.IsSnmpVerified);
                        MessageBox.Show(res.Message, res.IsSuccess ? "隔离指令下发成功" : "隔离指令下发失败", MessageBoxButton.OK, res.IsSuccess ? MessageBoxImage.Information : MessageBoxImage.Error);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("下发端口隔离异常：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    finally
                    {
                        if (!_isClosed) btn.IsEnabled = true;
                    }
                }
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadTopologyAsync();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
