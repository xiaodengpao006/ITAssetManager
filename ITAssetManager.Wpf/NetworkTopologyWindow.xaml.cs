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

        public NetworkTopologyWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadTopologyAsync();
        }

        private async Task LoadTopologyAsync()
        {
            btnRefresh.IsEnabled = false;
            btnRefresh.Content = "⏳ 正在探测全网链路...";

            try
            {
                // 1. 获取网络设备台账列表
                DataTable dt = await _assetRepository.GetNetworkDevicesAsync("", "", "", "", "", "", "", "");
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
                    lblSummary.Text = "当前未检索到网络设备，请先在资产台账中登记设备。";
                    cvsTopology.Children.Clear();
                    return;
                }

                // 2. 拓扑发现与层级坐标计算
                double w = Math.Max(cvsTopology.ActualWidth, 1160);
                double h = Math.Max(cvsTopology.ActualHeight, 680);
                var result = await NetworkTopologyService.BuildTopologyGraphAsync(devices, w, h);

                lblSummary.Text = result.SummaryText;

                // 3. 动态渲染至 Canvas
                RenderTopology(result);
            }
            catch (Exception ex)
            {
                lblSummary.Text = "加载拓扑异常：" + ex.Message;
            }
            finally
            {
                btnRefresh.IsEnabled = true;
                btnRefresh.Content = "🔄 重新扫描链路";
            }
        }

        private void RenderTopology(NetworkTopologyService.TopologyGraphResult graph)
        {
            cvsTopology.Children.Clear();

            // 1. 先绘制链路连接线 (确保线在卡片下方)
            foreach (var link in graph.Links)
            {
                var line = new Line
                {
                    X1 = link.X1,
                    Y1 = link.Y1,
                    X2 = link.X2,
                    Y2 = link.Y2,
                    StrokeThickness = 2,
                    Stroke = link.IsActive ? new SolidColorBrush(Color.FromArgb(180, 16, 185, 129)) : new SolidColorBrush(Color.FromArgb(180, 239, 68, 68)),
                    StrokeDashArray = link.IsActive ? null : new DoubleCollection { 3, 2 }
                };
                cvsTopology.Children.Add(line);

                // 连线中间标注端口文字微胶囊
                double midX = (link.X1 + link.X2) / 2.0;
                double midY = (link.Y1 + link.Y2) / 2.0;

                var portBadge = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(220, 15, 23, 42)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(100, 71, 85, 105)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(4, 1, 4, 1),
                    ToolTip = $"{link.SourceName} [{link.SourcePort}] ── {link.TargetName} [{link.TargetPort}]\n链路速率：{link.LinkSpeed}"
                };

                var txtPort = new TextBlock
                {
                    Text = link.Label,
                    FontSize = 9,
                    Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184))
                };
                portBadge.Child = txtPort;

                Canvas.SetLeft(portBadge, midX - 40);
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
            var border = new Border
            {
                Width = 160,
                Height = 66,
                Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 6, 8, 6),
                Cursor = Cursors.Hand,
                ToolTip = $"【{node.Name}】\n资产编号：{node.SwNo}\n设备类型：{node.DeviceType}\n管理 IP：{node.IpAddress}\n物理位置：{node.Location}\n网络状态：{node.NetStatus}\n拓扑层级：{node.LayerName}\n(双击查看设备详情)"
            };

            // 状态边框色
            if (_brushConverter.ConvertFromString(node.StatusColor) is Brush b)
            {
                border.BorderBrush = b;
            }
            else
            {
                border.BorderBrush = Brushes.Gray;
            }

            // 内容网格
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 第一行：图标 + 名称
            var row1 = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = new TextBlock
            {
                Text = node.IconSymbol,
                FontSize = 12,
                Margin = new Thickness(0, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var title = new TextBlock
            {
                Text = node.Name,
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Foreground = Brushes.White,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 120,
                VerticalAlignment = VerticalAlignment.Center
            };
            row1.Children.Add(icon);
            row1.Children.Add(title);
            Grid.SetRow(row1, 0);
            grid.Children.Add(row1);

            // 第二行：IP 地址
            var row2 = new TextBlock
            {
                Text = string.IsNullOrEmpty(node.IpAddress) ? "无管理IP" : node.IpAddress,
                FontSize = 9.5,
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                FontFamily = new FontFamily("Consolas, Courier New"),
                Margin = new Thickness(0, 2, 0, 0)
            };
            Grid.SetRow(row2, 1);
            grid.Children.Add(row2);

            // 第三行：层级小标签 + 状态指示
            var row3 = new DockPanel { Margin = new Thickness(0, 3, 0, 0) };
            var layerBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(100, 15, 23, 42)),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(4, 1, 4, 1)
            };
            var layerText = new TextBlock
            {
                Text = node.LayerName,
                FontSize = 8.5,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139))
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
                Fill = border.BorderBrush,
                Margin = new Thickness(0, 0, 3, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var statusTxt = new TextBlock
            {
                Text = node.NetStatus,
                FontSize = 9,
                FontWeight = FontWeights.SemiBold,
                Foreground = border.BorderBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            statusDot.Children.Add(dot);
            statusDot.Children.Add(statusTxt);
            row3.Children.Add(statusDot);

            Grid.SetRow(row3, 2);
            grid.Children.Add(row3);

            border.Child = grid;

            // 悬停动画与双击事件
            border.MouseEnter += (_, _) => border.Background = new SolidColorBrush(Color.FromRgb(51, 65, 85));
            border.MouseLeave += (_, _) => border.Background = new SolidColorBrush(Color.FromRgb(30, 41, 59));

            border.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2)
                {
                    var detailWin = new NetworkDeviceDetailWindow(node.SwNo);
                    detailWin.ShowDialogCentered();
                    _ = LoadTopologyAsync();
                }
            };

            return border;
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
