using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Xps;
using ITAssetManager;
using Microsoft.Data.SqlClient;
using Microsoft.Win32;
using QRCoder;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 专业资产标签与打印中心：
    /// 1. 多模板引擎：现代科技版、黑白热敏高对比版、经典商务表格版、机房狭窄条形版；
    /// 2. 真实物理尺寸换算（毫米 mm ↔ DIP 像素，300 DPI 工业高清导出）；
    /// 3. 热敏连续批量打印、A4 拼版打印（含 A4 残页跳格续打，不浪费贴纸）；
    /// 4. 纯文本 / 移动端 URL 扫码直达、Code128 一维条形码 + 二维码双模混合。
    /// </summary>
    public partial class QrCodeWindow : Window
    {
        private List<string> _swNos = new();
        private int _index;
        private AssetCardData? _current;
        private readonly Dictionary<string, AssetCardData?> _cache = new();

        public sealed record CardSize(string Label, double WidthMm, double HeightMm)
        {
            public double WidthDip => WidthMm * (96.0 / 25.4);
            public double HeightDip => HeightMm * (96.0 / 25.4);
        }

        private static readonly CardSize[] Sizes =
        {
            new("70 × 50 mm（标准热敏固定资产贴纸）", 70, 50),
            new("60 × 40 mm（常用中型设备/笔记本贴纸）", 60, 40),
            new("80 × 50 mm（大号机柜/大型设备贴纸）", 80, 50),
            new("50 × 30 mm（紧凑型配件/外设贴纸）", 50, 30),
            new("40 × 20 mm（机房交换机狭窄条形贴纸）", 40, 20),
            new("📐 自定义尺寸 (宽 × 高 mm)...", 0, 0)
        };

        private const string DefaultMobileBase = "http://127.0.0.1:5188";
        private string _mobileBaseUrl = DefaultMobileBase;
        private static readonly string ConfigPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "qrconfig.json");

        // 统一标签高保真字体（优先微软雅黑UI、黑体，规避宋体横细发虚问题）
        private static readonly FontFamily CardFontFamily = new FontFamily("Microsoft YaHei UI, SimHei, Segoe UI, Arial");
        private static readonly FontFamily CardCodeFontFamily = new FontFamily("Microsoft YaHei UI, Consolas, Arial, Segoe UI");

        // Code 128 (Code B) 符号宽度表
        private static readonly string[] Code128Widths =
        {
            "212222", "222122", "222221", "121223", "121322", "131222", "122213", "122312",
            "132212", "221213", "221312", "231212", "112232", "122132", "122231", "113222",
            "123122", "123221", "223211", "221132", "221231", "213212", "223112", "312131",
            "311222", "321122", "321221", "312212", "322112", "322211", "212123", "212321",
            "232121", "111323", "131123", "131321", "112313", "132113", "132311", "211313",
            "231113", "231311", "112133", "112331", "132131", "113123", "113321", "133121",
            "313121", "211331", "231131", "213113", "213311", "213131", "311123", "311321",
            "331121", "312113", "312311", "332111", "314111", "221411", "431111", "111224",
            "111422", "121124", "121421", "141122", "141221", "112214", "112412", "122114",
            "122411", "142112", "142211", "241211", "221114", "413111", "241112", "134111",
            "111242", "121142", "121241", "114212", "124112", "124211", "411212", "421112",
            "421211", "212141", "214121", "412121", "111143", "111341", "131141", "114113",
            "114311", "411113", "411311", "113141", "114131", "311141", "411131", "211412",
            "211214", "211232", "2331112"
        };

        public QrCodeWindow(string targetSwNo) : this(new List<string> { targetSwNo })
        {
        }

        public QrCodeWindow(List<string> swNos)
        {
            InitializeComponent();
            _swNos = (swNos ?? new List<string>())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct()
                .ToList();
            Title = _swNos.Count > 1
                ? $"专业资产标签与打印中心 - 批量（{_swNos.Count} 台）"
                : $"专业资产标签与打印中心 - [{_swNos.FirstOrDefault() ?? ""}]";
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                cbTemplate.SelectedIndex = 0; // 默认：工业高对比上下分区版
                cbSize.ItemsSource = Sizes.Select(s => s.Label).ToList();
                cbSize.SelectedIndex = 0; // 默认：70x50mm

                cbEcc.ItemsSource = new[] { "Q（25% 推荐，高抗损）", "H（30% 工业高抗损）", "M（15% 标准）", "L（7% 密集字符）" };
                cbEcc.SelectedIndex = 0;

                cbBarcodeMode.SelectedIndex = 0; // 默认：双模 (条码+二维码)
                cbQrMode.SelectedIndex = 0; // 默认：规整中文名片卡
                cbA4.SelectedIndex = 0; // 默认 2x4

                LoadConfig();
                txtServerBase.Text = _mobileBaseUrl;
                ToggleServerBaseVisibility();

                if (_swNos.Count == 0)
                {
                    MessageBox.Show("未提供有效的资产编号，无法生成标签！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    Close();
                    return;
                }

                foreach (var sw in _swNos)
                {
                    _cache[sw] = await LoadAssetAsync(sw);
                }

                _index = 0;
                ShowCurrent();
            }
            catch (Exception ex)
            {
                MessageBox.Show("初始化标签窗口失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task<AssetCardData?> LoadAssetAsync(string swNo)
        {
            const string sql = "SELECT SW_No, Model, [Host_SN], Owner_Chinese_Name, Department, Brand, " +
                               "Buy_Date, IP_Address, Floor, Site, Device_Type, Processor, RAM, Hard_Disk FROM Assets_Master WHERE SW_No = @swNo";
            try
            {
                DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@swNo", swNo));
                if (dt == null || dt.Rows.Count == 0) return null;

                DataRow r = dt.Rows[0];
                string buy = r["Buy_Date"] == System.DBNull.Value
                    ? ""
                    : System.Convert.ToDateTime(r["Buy_Date"]).ToString("yyyy-MM-dd");

                return new AssetCardData
                {
                    SwNo = swNo,
                    Model = r["Model"]?.ToString() ?? "",
                    Sn = r["Host_SN"]?.ToString() ?? "未填写",
                    Owner = r["Owner_Chinese_Name"]?.ToString() ?? "未指定",
                    Dept = r["Department"]?.ToString() ?? "未指定",
                    Brand = r["Brand"]?.ToString() ?? "",
                    BuyDate = buy,
                    Ip = r["IP_Address"]?.ToString() ?? "",
                    Floor = r["Floor"]?.ToString() ?? "",
                    Site = r["Site"]?.ToString() ?? "",
                    DeviceType = r["Device_Type"]?.ToString() ?? "固定资产",
                    Processor = r["Processor"]?.ToString() ?? "",
                    RAM = r["RAM"]?.ToString() ?? "",
                    HardDisk = r["Hard_Disk"]?.ToString() ?? ""
                };
            }
            catch
            {
                return null;
            }
        }

        // ==================== 导航 ====================

        private void BtnPrev_Click(object sender, RoutedEventArgs e)
        {
            if (_index > 0) { _index--; ShowCurrent(); }
        }

        private void BtnNext_Click(object sender, RoutedEventArgs e)
        {
            if (_index < _swNos.Count - 1) { _index++; ShowCurrent(); }
        }

        private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Left && btnPrev.IsEnabled)
            {
                BtnPrev_Click(sender, e); e.Handled = true;
            }
            else if (e.Key == System.Windows.Input.Key.Right && btnNext.IsEnabled)
            {
                BtnNext_Click(sender, e); e.Handled = true;
            }
        }

        private void ShowCurrent()
        {
            if (_swNos.Count == 0) return;
            if (_index < 0) _index = 0;
            if (_index >= _swNos.Count) _index = _swNos.Count - 1;

            string sw = _swNos[_index];
            _cache.TryGetValue(sw, out var data);

            if (data == null)
            {
                lblNav.Text = $"第 {_index + 1} / {_swNos.Count} 台（{sw}：未找到）";
                lblAssetBrief.Text = "该设备编号在数据库中不存在";
                cardContainer.Child = new TextBlock
                {
                    Text = $"设备 {sw} 数据未找到",
                    Foreground = Brushes.Gray,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            else
            {
                _current = data;
                lblNav.Text = $"第 {_index + 1} / {_swNos.Count} 台";
                lblAssetBrief.Text = $"{data.SwNo} · {data.DeviceType} · {data.Owner} · {data.Dept}";
                Regenerate();
            }

            btnPrev.IsEnabled = _index > 0;
            btnNext.IsEnabled = _index < _swNos.Count - 1;
        }

        // ==================== 动态卡片渲染引擎 ====================

        private CardSize GetSelectedSize()
        {
            int idx = cbSize != null ? cbSize.SelectedIndex : 0;
            if (idx >= 0 && idx < Sizes.Length - 1) return Sizes[idx];
            if (idx == Sizes.Length - 1)
            {
                double w = 70, h = 50;
                if (double.TryParse(txtCustomWidth?.Text?.Trim(), out double cw) && cw >= 15 && cw <= 300) w = cw;
                if (double.TryParse(txtCustomHeight?.Text?.Trim(), out double ch) && ch >= 15 && ch <= 300) h = ch;
                return new CardSize($"自定义 {w:0} × {h:0} mm", w, h);
            }
            return Sizes[0];
        }

        private void Regenerate()
        {
            if (!IsLoaded || _current == null) return;

            CardSize size = GetSelectedSize();
            lblDimensionBadge.Text = $"{size.WidthMm:0} × {size.HeightMm:0} mm (300 DPI 高清)";

            string payload = BuildPayload();
            txtPayload.Text = payload;
            lblPayloadLen.Text = $"{Encoding.UTF8.GetByteCount(payload)} 字节";

            int templateIndex = cbTemplate.SelectedIndex >= 0 ? cbTemplate.SelectedIndex : 0;
            int mode = cbBarcodeMode.SelectedIndex >= 0 ? cbBarcodeMode.SelectedIndex : 0; // 0=双模, 1=仅QR, 2=仅Bar
            bool showQr = mode != 2;
            bool showBar = mode != 1;

            BitmapSource? qrBmp = null;
            if (showQr && !string.IsNullOrWhiteSpace(payload))
            {
                qrBmp = GenerateQrBitmap(payload);
            }

            BitmapSource? barBmp = null;
            if (showBar && !string.IsNullOrWhiteSpace(_current.SwNo))
            {
                barBmp = RenderCode128(_current.SwNo);
            }

            // 动态构建卡片 Visual
            FrameworkElement cardVisual = BuildCardVisual(_current, templateIndex, size, showQr, showBar, qrBmp, barBmp);

            cardContainer.Width = size.WidthDip;
            cardContainer.Height = size.HeightDip;
            cardContainer.Child = cardVisual;
        }

        private BitmapSource? GenerateQrBitmap(string payload)
        {
            QRCodeGenerator.ECCLevel level = cbEcc.SelectedIndex switch
            {
                1 => QRCodeGenerator.ECCLevel.H,
                2 => QRCodeGenerator.ECCLevel.M,
                3 => QRCodeGenerator.ECCLevel.L,
                _ => QRCodeGenerator.ECCLevel.Q
            };

            using var qr = new QRCodeGenerator();
            using var data = qr.CreateQrCode(payload, level);
            using var png = new PngByteQRCode(data);
            byte[] bytes = png.GetGraphic(16);

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = new MemoryStream(bytes);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        /// <summary>
        /// 核心多模板渲染构建器：生成像素级严谨的标签视觉树
        /// </summary>
        private FrameworkElement BuildCardVisual(AssetCardData data, int templateIndex, CardSize size, bool showQr, bool showBar, BitmapSource? qrBmp, BitmapSource? barBmp)
        {
            return templateIndex switch
            {
                1 => BuildThermalMonochromeTemplate(data, size, showQr, showBar, qrBmp, barBmp),
                2 => BuildClassicGridTemplate(data, size, showQr, showBar, qrBmp, barBmp),
                3 => BuildCompactStripTemplate(data, size, showQr, showBar, qrBmp, barBmp),
                4 => BuildModernTemplate(data, size, showQr, showBar, qrBmp, barBmp),
                _ => BuildSplitHighContrastTemplate(data, size, showQr, showBar, qrBmp, barBmp)
            };
        }

        // ------------ 模板 0: 工业高对比上下分区版（大编号+条码+大二维码+离线设备名片） ------------
        private FrameworkElement BuildSplitHighContrastTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, BitmapSource? qrBmp, BitmapSource? barBmp)
        {
            double scale = Math.Clamp(Math.Min(size.WidthMm / 70.0, size.HeightMm / 50.0), 0.72, 1.45);

            var root = new Border
            {
                Width = size.WidthDip,
                Height = size.HeightDip,
                Background = Brushes.White,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1.8 * scale),
                CornerRadius = new CornerRadius(0)
            };
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.ClearType);
            RenderOptions.SetClearTypeHint(root, ClearTypeHint.Enabled);

            var grid = new Grid();
            // Row 0: 公司抬头
            // Row 1: 上部大编号 + 条码
            // Row 2: 下部左右分列（二维码 + 属性卡片）
            // Row 3: 底栏服务支持
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22 * scale) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18 * scale) });

            // 0. 顶部公司抬头栏
            string companyTitle = !string.IsNullOrWhiteSpace(txtCompanyTitle.Text) ? txtCompanyTitle.Text.Trim() : "固定资产管理标签";
            var header = new Border
            {
                Background = Brushes.White,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0, 0, 0, 1.2 * scale),
                Padding = new Thickness(6 * scale, 0, 6 * scale, 0)
            };
            var headerDock = new DockPanel();
            var titleBlock = new TextBlock
            {
                Text = companyTitle,
                FontSize = 11.2 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = Brushes.Black,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(titleBlock, Dock.Left);
            headerDock.Children.Add(titleBlock);

            if (!string.IsNullOrWhiteSpace(data.DeviceType))
            {
                var typeBadge = new Border
                {
                    BorderBrush = Brushes.Black,
                    BorderThickness = new Thickness(1 * scale),
                    CornerRadius = new CornerRadius(2 * scale),
                    Padding = new Thickness(5 * scale, 1 * scale, 5 * scale, 1 * scale),
                    VerticalAlignment = VerticalAlignment.Center
                };
                typeBadge.Child = new TextBlock
                {
                    Text = data.DeviceType,
                    FontSize = 9.2 * scale,
                    FontWeight = FontWeights.Bold,
                    FontFamily = CardFontFamily,
                    Foreground = Brushes.Black
                };
                DockPanel.SetDock(typeBadge, Dock.Right);
                headerDock.Children.Add(typeBadge);
            }
            header.Child = headerDock;
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            // 1. 上部核心区：超大资产编号 + Code128 条形码
            var topPanel = new StackPanel
            {
                Margin = new Thickness(5 * scale, 2 * scale, 5 * scale, 2 * scale),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var swBlock = new TextBlock
            {
                Text = data.SwNo,
                FontSize = 16.5 * scale,
                FontWeight = FontWeights.ExtraBold,
                FontFamily = CardCodeFontFamily,
                Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            topPanel.Children.Add(swBlock);

            if (showBar && barBmp != null)
            {
                var barImg = new Image
                {
                    Source = barBmp,
                    Width = Math.Min(size.WidthDip - 16 * scale, 185 * scale),
                    Height = showQr ? 19 * scale : 34 * scale,
                    Margin = new Thickness(0, 1 * scale, 0, 0),
                    Stretch = Stretch.Uniform
                };
                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);
                topPanel.Children.Add(barImg);
            }

            // 分割线
            var topBorder = new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0, 0, 0, 1 * scale),
                Child = topPanel
            };
            Grid.SetRow(topBorder, 1);
            grid.Children.Add(topBorder);

            // 2. 下部左右分列区（左侧大二维码 + 右侧结构化信息卡片）
            var body = new Grid { Margin = new Thickness(5 * scale, 2 * scale, 5 * scale, 2 * scale) };
            double qrColWidth = showQr ? Math.Max(74 * scale, size.HeightDip * 0.44) : 0;
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(qrColWidth) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            if (showQr && qrBmp != null)
            {
                var qrBox = new Border
                {
                    BorderBrush = Brushes.Black,
                    BorderThickness = new Thickness(1 * scale),
                    Padding = new Thickness(2 * scale),
                    Background = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var qrImg = new Image
                {
                    Source = qrBmp,
                    Width = qrColWidth - 6 * scale,
                    Height = qrColWidth - 6 * scale,
                    Stretch = Stretch.Uniform
                };
                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);
                qrBox.Child = qrImg;
                Grid.SetColumn(qrBox, 0);
                body.Children.Add(qrBox);
            }

            // 右侧属性字段
            var fieldsStack = new StackPanel
            {
                Margin = new Thickness(showQr ? 6 * scale : 0, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            // 责任人 & 部门
            if (chkShowOwner.IsChecked == true || chkShowDept.IsChecked == true)
            {
                string ownerStr = "";
                if (chkShowOwner.IsChecked == true && chkShowDept.IsChecked == true)
                    ownerStr = !string.IsNullOrWhiteSpace(data.Dept) ? $"{data.Owner} ({data.Dept})" : data.Owner;
                else if (chkShowOwner.IsChecked == true)
                    ownerStr = data.Owner;
                else
                    ownerStr = data.Dept;
                AddSplitField(fieldsStack, "使用人", ownerStr, scale);
            }

            // 型号 / 品牌
            if (chkShowModel.IsChecked == true || chkShowBrand.IsChecked == true)
            {
                string modelStr = "";
                if (chkShowBrand.IsChecked == true && chkShowModel.IsChecked == true)
                    modelStr = string.Join(" ", new[] { data.Brand, data.Model }.Where(s => !string.IsNullOrWhiteSpace(s)));
                else if (chkShowModel.IsChecked == true)
                    modelStr = data.Model;
                else
                    modelStr = data.Brand;
                AddSplitField(fieldsStack, "型 号", modelStr, scale);
            }

            // 序列号
            if (chkShowSn.IsChecked == true)
            {
                AddSplitField(fieldsStack, "序列号", data.Sn, scale);
            }

            // 硬件配置 (CPU/内存/硬盘)
            if (chkShowConfig.IsChecked == true && !string.IsNullOrWhiteSpace(data.HardwareSummary))
            {
                AddSplitField(fieldsStack, "配 置", data.HardwareSummary, scale);
            }

            // 购买/启用日期
            if (chkShowBuyDate.IsChecked == true && !string.IsNullOrWhiteSpace(data.BuyDate))
            {
                AddSplitField(fieldsStack, "日 期", data.BuyDate, scale);
            }

            // 所属厂区
            if (chkShowSite.IsChecked == true && !string.IsNullOrWhiteSpace(data.Site))
            {
                AddSplitField(fieldsStack, "厂 区", data.Site, scale);
            }

            // IP 地址
            if (chkShowIp.IsChecked == true && !string.IsNullOrWhiteSpace(data.Ip))
            {
                AddSplitField(fieldsStack, "I P", data.Ip, scale);
            }

            // 楼层位置
            if (chkShowFloor.IsChecked == true && !string.IsNullOrWhiteSpace(data.Floor))
            {
                AddSplitField(fieldsStack, "位 置", data.Floor, scale);
            }

            Grid.SetColumn(fieldsStack, 1);
            body.Children.Add(fieldsStack);

            Grid.SetRow(body, 2);
            grid.Children.Add(body);

            // 3. 底栏服务热线
            var footer = new Border
            {
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(0, 1 * scale, 0, 0),
                Background = Brushes.White,
                Padding = new Thickness(4 * scale, 0, 4 * scale, 0)
            };
            footer.Child = new TextBlock
            {
                Text = chkShowHotline.IsChecked == true && !string.IsNullOrWhiteSpace(txtHotline.Text)
                    ? txtHotline.Text.Trim()
                    : "IT服务支持: 8888 · 扫码查看设备档案",
                FontSize = 9.2 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(footer, 3);
            grid.Children.Add(footer);

            root.Child = grid;
            return root;
        }

        private static void AddSplitField(StackPanel parent, string label, string value, double scale)
        {
            var g = new Grid { Margin = new Thickness(0, 0.8 * scale, 0, 0.8 * scale) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46 * scale) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var lbl = new TextBlock
            {
                Text = label + "：",
                FontSize = 10.2 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = Brushes.Black,
                VerticalAlignment = VerticalAlignment.Center
            };
            var val = new TextBlock
            {
                Text = string.IsNullOrEmpty(value) ? "—" : value,
                FontSize = 10.5 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = Brushes.Black,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(lbl, 0);
            Grid.SetColumn(val, 1);
            g.Children.Add(lbl);
            g.Children.Add(val);
            parent.Children.Add(g);
        }

        // ------------ 模板 4: 现代科技版 ------------
        private FrameworkElement BuildModernTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, BitmapSource? qrBmp, BitmapSource? barBmp)
        {
            var root = new Border
            {
                Width = size.WidthDip,
                Height = size.HeightDip,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129)), // #10B981
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(6)
            };
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.ClearType);
            RenderOptions.SetClearTypeHint(root, ClearTypeHint.Enabled);

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) }); // Header
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Body
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) }); // Footer

            // 顶部条
            var header = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(240, 253, 244)), // #F0FDF4
                BorderBrush = new SolidColorBrush(Color.FromRgb(209, 250, 229)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(6, 0, 6, 0)
            };
            var headerDock = new DockPanel();

            // Logo + 品牌名
            var brandStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (TryFindResource("IconBrand") is Geometry iconGeo || TryFindResource("IconFeng") is Geometry iconGeoFallback && (iconGeo = iconGeoFallback) != null)
            {
                var iconBorder = new Border
                {
                    Width = 16, Height = 16, CornerRadius = new CornerRadius(3.5),
                    Background = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
                    Margin = new Thickness(0, 0, 5, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var path = new System.Windows.Shapes.Path
                {
                    Data = iconGeo, Width = 10, Height = 10, Stretch = Stretch.Uniform,
                    Stroke = Brushes.White, StrokeThickness = 1.3,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                };
                iconBorder.Child = path;
                brandStack.Children.Add(iconBorder);
            }
            brandStack.Children.Add(new TextBlock
            {
                Text = "IT 资产管理",
                FontSize = 11.5, FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(brandStack, Dock.Left);
            headerDock.Children.Add(brandStack);

            // 设备类型徽章
            var typeBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(220, 252, 231)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
                BorderThickness = new Thickness(0.8),
                CornerRadius = new CornerRadius(3.5),
                Padding = new Thickness(5, 1, 5, 1),
                VerticalAlignment = VerticalAlignment.Center
            };
            typeBorder.Child = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(data.DeviceType) ? "固定资产" : data.DeviceType,
                FontSize = 9.5, FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(6, 95, 70))
            };
            DockPanel.SetDock(typeBorder, Dock.Right);
            headerDock.Children.Add(typeBorder);

            header.Child = headerDock;
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            // 中间主体
            var body = new Grid { Margin = new Thickness(6, 4, 6, 2) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(showQr || showBar ? 84 : 0) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // 左侧：条形码/二维码
            if (showQr || showBar)
            {
                var codeStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                if (showQr && qrBmp != null)
                {
                    var qrBox = new Border
                    {
                        BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(3.5),
                        Padding = new Thickness(2),
                        Background = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center
                    };
                    var qrImg = new Image { Source = qrBmp, Width = showBar ? 58 : 72, Height = showBar ? 58 : 72, Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.NearestNeighbor);
                    RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);
                    qrBox.Child = qrImg;
                    codeStack.Children.Add(qrBox);
                }
                if (showBar && barBmp != null)
                {
                    var barImg = new Image
                    {
                        Source = barBmp,
                        Width = 78,
                        Height = showQr ? 18 : 42,
                        Margin = new Thickness(0, showQr ? 2 : 0, 0, 0),
                        Stretch = Stretch.Uniform
                    };
                    RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.NearestNeighbor);
                    RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);
                    codeStack.Children.Add(barImg);
                }
                Grid.SetColumn(codeStack, 0);
                body.Children.Add(codeStack);
            }

            // 右侧：属性字段列表
            var fieldsStack = new StackPanel { Margin = new Thickness(showQr || showBar ? 6 : 0, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            AddModernField(fieldsStack, "编号", data.SwNo, true, Color.FromRgb(16, 185, 129));
            if (chkShowModel.IsChecked == true) AddModernField(fieldsStack, "型号", data.Model, false);
            if (chkShowSn.IsChecked == true) AddModernField(fieldsStack, "序列", data.Sn, false);
            if (chkShowBrand.IsChecked == true && !string.IsNullOrWhiteSpace(data.Brand)) AddModernField(fieldsStack, "品牌", data.Brand, false);
            if (chkShowOwner.IsChecked == true) AddModernField(fieldsStack, "姓名", data.Owner, false);
            if (chkShowDept.IsChecked == true) AddModernField(fieldsStack, "部门", data.Dept, false);
            if (chkShowBuyDate.IsChecked == true && !string.IsNullOrWhiteSpace(data.BuyDate)) AddModernField(fieldsStack, "日期", data.BuyDate, false);
            if (chkShowIp.IsChecked == true && !string.IsNullOrWhiteSpace(data.Ip)) AddModernField(fieldsStack, "IP", data.Ip, false);
            if (chkShowFloor.IsChecked == true && !string.IsNullOrWhiteSpace(data.Floor)) AddModernField(fieldsStack, "位置", data.Floor, false);

            Grid.SetColumn(fieldsStack, 1);
            body.Children.Add(fieldsStack);

            Grid.SetRow(body, 1);
            grid.Children.Add(body);

            // 底栏热线
            var footer = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(4, 0, 4, 0)
            };
            footer.Child = new TextBlock
            {
                Text = chkShowHotline.IsChecked == true && !string.IsNullOrWhiteSpace(txtHotline.Text)
                    ? txtHotline.Text.Trim()
                    : "资产认证 · 扫码报修/盘点 · IT 支持",
                FontSize = 9.2,
                FontWeight = FontWeights.SemiBold,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(footer, 2);
            grid.Children.Add(footer);

            root.Child = grid;
            return root;
        }

        private static void AddModernField(StackPanel parent, string label, string value, bool isPrimary, Color? color = null)
        {
            var g = new Grid { Margin = new Thickness(0, 0.8, 0, 0.8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var lbl = new TextBlock
            {
                Text = label + "：",
                FontSize = isPrimary ? 11 : 10,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                VerticalAlignment = VerticalAlignment.Center
            };
            var val = new TextBlock
            {
                Text = string.IsNullOrEmpty(value) ? "—" : value,
                FontSize = isPrimary ? 12 : 10.5,
                FontWeight = FontWeights.Bold,
                FontFamily = isPrimary ? CardCodeFontFamily : CardFontFamily,
                Foreground = color.HasValue ? new SolidColorBrush(color.Value) : new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(lbl, 0);
            Grid.SetColumn(val, 1);
            g.Children.Add(lbl);
            g.Children.Add(val);
            parent.Children.Add(g);
        }

        // ------------ 模板 1: 黑白热敏高对比版 ------------
        private FrameworkElement BuildThermalMonochromeTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, BitmapSource? qrBmp, BitmapSource? barBmp)
        {
            var root = new Border
            {
                Width = size.WidthDip,
                Height = size.HeightDip,
                Background = Brushes.White,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(0)
            };
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.ClearType);
            RenderOptions.SetClearTypeHint(root, ClearTypeHint.Enabled);

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(26) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });

            // 黑底白字标题
            var header = new Border { Background = Brushes.Black };
            header.Child = new TextBlock
            {
                Text = $"固定资产标签 · {data.SwNo}",
                FontSize = 11.5, FontWeight = FontWeights.Bold,
                FontFamily = CardCodeFontFamily,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            // 中间网格
            var body = new Grid { Margin = new Thickness(5, 3, 5, 2) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(showQr || showBar ? 80 : 0) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            if (showQr || showBar)
            {
                var codeStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                if (showQr && qrBmp != null)
                {
                    var qrImg = new Image { Source = qrBmp, Width = showBar ? 56 : 68, Height = showBar ? 56 : 68, Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.NearestNeighbor);
                    RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);
                    codeStack.Children.Add(qrImg);
                }
                if (showBar && barBmp != null)
                {
                    var barImg = new Image { Source = barBmp, Width = 74, Height = showQr ? 18 : 38, Margin = new Thickness(0, 2, 0, 0), Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.NearestNeighbor);
                    RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);
                    codeStack.Children.Add(barImg);
                }
                Grid.SetColumn(codeStack, 0);
                body.Children.Add(codeStack);
            }

            var fields = new StackPanel { Margin = new Thickness(showQr || showBar ? 5 : 0, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            AddMonoField(fields, "型号", data.Model);
            AddMonoField(fields, "SN", data.Sn);
            AddMonoField(fields, "姓名", data.Owner);
            AddMonoField(fields, "部门", data.Dept);
            if (chkShowBuyDate.IsChecked == true) AddMonoField(fields, "日期", data.BuyDate);
            if (chkShowIp.IsChecked == true) AddMonoField(fields, "IP", data.Ip);
            if (chkShowFloor.IsChecked == true) AddMonoField(fields, "位置", data.Floor);

            Grid.SetColumn(fields, 1);
            body.Children.Add(fields);
            Grid.SetRow(body, 1);
            grid.Children.Add(body);

            // 底部黑字
            var footer = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(0, 1, 0, 0) };
            footer.Child = new TextBlock
            {
                Text = chkShowHotline.IsChecked == true && !string.IsNullOrWhiteSpace(txtHotline.Text)
                    ? txtHotline.Text.Trim()
                    : "内部资产 · 妥善保管 · 遗失必究",
                FontSize = 9.2, FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(footer, 2);
            grid.Children.Add(footer);

            root.Child = grid;
            return root;
        }

        private static void AddMonoField(StackPanel parent, string label, string value)
        {
            var g = new Grid { Margin = new Thickness(0, 0.8, 0, 0.8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var lbl = new TextBlock { Text = label + "：", FontSize = 10.2, FontWeight = FontWeights.Bold, FontFamily = CardFontFamily, Foreground = Brushes.Black };
            var val = new TextBlock { Text = string.IsNullOrEmpty(value) ? "—" : value, FontSize = 10.5, FontWeight = FontWeights.Bold, FontFamily = CardFontFamily, Foreground = Brushes.Black, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(lbl, 0);
            Grid.SetColumn(val, 1);
            g.Children.Add(lbl);
            g.Children.Add(val);
            parent.Children.Add(g);
        }

        // ------------ 模板 2: 经典商务表格版 ------------
        private FrameworkElement BuildClassicGridTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, BitmapSource? qrBmp, BitmapSource? barBmp)
        {
            var root = new Border
            {
                Width = size.WidthDip, Height = size.HeightDip,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(30, 58, 138)), // Deep Navy
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(3)
            };
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.ClearType);
            RenderOptions.SetClearTypeHint(root, ClearTypeHint.Enabled);

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(28) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var header = new Border { Background = new SolidColorBrush(Color.FromRgb(30, 58, 138)) };
            header.Child = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(data.Site) ? "IT 固定资产标识卡 (ASSET TAG)" : $"{data.Site} 固定资产标识卡",
                FontSize = 11.5, FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            // 表格主体
            var table = new Grid { Margin = new Thickness(5) };
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(showQr || showBar ? 84 : 0) });
            table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            if (showQr || showBar)
            {
                var codeBox = new Border
                {
                    BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 5, 0),
                    Padding = new Thickness(2)
                };
                var codeStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                if (showQr && qrBmp != null)
                {
                    var qrImg = new Image { Source = qrBmp, Width = 64, Height = 64, Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.NearestNeighbor);
                    RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);
                    codeStack.Children.Add(qrImg);
                }
                if (showBar && barBmp != null)
                {
                    var barImg = new Image { Source = barBmp, Width = 74, Height = 18, Margin = new Thickness(0, 2, 0, 0), Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.NearestNeighbor);
                    RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);
                    codeStack.Children.Add(barImg);
                }
                codeBox.Child = codeStack;
                Grid.SetColumn(codeBox, 0);
                table.Children.Add(codeBox);
            }

            var rows = new StackPanel();
            AddClassicRow(rows, "资产编号", data.SwNo, true);
            AddClassicRow(rows, "设备型号", data.Model, false);
            AddClassicRow(rows, "序 列 号", data.Sn, false);
            AddClassicRow(rows, "责 任 人", data.Owner, false);
            AddClassicRow(rows, "使用部门", data.Dept, false);
            if (chkShowBuyDate.IsChecked == true) AddClassicRow(rows, "购买日期", data.BuyDate, false);
            if (chkShowIp.IsChecked == true) AddClassicRow(rows, "IP 地址", data.Ip, false);

            Grid.SetColumn(rows, 1);
            table.Children.Add(rows);
            Grid.SetRow(table, 1);
            grid.Children.Add(table);

            root.Child = grid;
            return root;
        }

        private static void AddClassicRow(StackPanel parent, string label, string value, bool isBold)
        {
            var b = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(1, 1.5, 1, 1.5)
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var lbl = new TextBlock { Text = label, FontSize = 10.2, FontWeight = FontWeights.Bold, FontFamily = CardFontFamily, Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)) };
            var val = new TextBlock { Text = string.IsNullOrEmpty(value) ? "—" : value, FontSize = 10.5, FontWeight = isBold ? FontWeights.ExtraBold : FontWeights.SemiBold, FontFamily = isBold ? CardCodeFontFamily : CardFontFamily, Foreground = Brushes.Black, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(lbl, 0);
            Grid.SetColumn(val, 1);
            g.Children.Add(lbl);
            g.Children.Add(val);
            b.Child = g;
            parent.Children.Add(b);
        }

        // ------------ 模板 3: 机房狭窄条形版 ------------
        private FrameworkElement BuildCompactStripTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, BitmapSource? qrBmp, BitmapSource? barBmp)
        {
            var root = new Border
            {
                Width = size.WidthDip, Height = size.HeightDip,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(3)
            };
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.ClearType);
            RenderOptions.SetClearTypeHint(root, ClearTypeHint.Enabled);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(showBar ? 100 : 0) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(showQr ? 48 : 0) });

            if (showBar && barBmp != null)
            {
                var barStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                barStack.Children.Add(new TextBlock { Text = data.SwNo, FontSize = 9.5, FontWeight = FontWeights.ExtraBold, FontFamily = CardCodeFontFamily, HorizontalAlignment = HorizontalAlignment.Center });
                var barImg = new Image { Source = barBmp, Height = 24, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);
                barStack.Children.Add(barImg);
                Grid.SetColumn(barStack, 0);
                grid.Children.Add(barStack);
            }

            var mid = new StackPanel { Margin = new Thickness(3, 0, 3, 0), VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(new TextBlock { Text = data.Model, FontSize = 9.2, FontWeight = FontWeights.Bold, FontFamily = CardFontFamily, TextTrimming = TextTrimming.CharacterEllipsis });
            mid.Children.Add(new TextBlock { Text = $"{data.Owner} / {data.Dept}", FontSize = 8.5, FontWeight = FontWeights.SemiBold, FontFamily = CardFontFamily, Foreground = Brushes.DarkSlateGray, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!string.IsNullOrWhiteSpace(data.Sn)) mid.Children.Add(new TextBlock { Text = "SN:" + data.Sn, FontSize = 8, FontFamily = CardCodeFontFamily, Foreground = Brushes.Gray, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(mid, 1);
            grid.Children.Add(mid);

            if (showQr && qrBmp != null)
            {
                var qrImg = new Image { Source = qrBmp, Width = 44, Height = 44, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);
                Grid.SetColumn(qrImg, 2);
                grid.Children.Add(qrImg);
            }

            root.Child = grid;
            return root;
        }

        // ==================== 编码内容生成 ====================

        private string BuildPayload()
        {
            if (_current == null) return "";
            if (cbQrMode.SelectedIndex == 2) // 移动端 URL
            {
                string baseU = string.IsNullOrWhiteSpace(_mobileBaseUrl) ? DefaultMobileBase : _mobileBaseUrl.Trim().TrimEnd('/');
                return $"{baseU}/m/asset/{_current.SwNo}";
            }

            if (cbQrMode.SelectedIndex == 1) // 紧凑纯文本
            {
                var lines = new List<string>();
                if (chkSwNo.IsChecked == true) lines.Add($"资产编号:{_current.SwNo}");
                if (chkSn.IsChecked == true && !string.IsNullOrWhiteSpace(_current.Sn) && _current.Sn != "未填写") lines.Add($"序列号:{_current.Sn}");
                if (chkOwner.IsChecked == true && !string.IsNullOrWhiteSpace(_current.Owner)) lines.Add($"姓名:{_current.Owner}");
                if (chkDept.IsChecked == true && !string.IsNullOrWhiteSpace(_current.Dept)) lines.Add($"部门:{_current.Dept}");
                if (chkModelPayload.IsChecked == true && !string.IsNullOrWhiteSpace(_current.Model)) lines.Add($"型号:{_current.Model}");
                if (lines.Count == 0) lines.Add($"资产编号:{_current.SwNo}");
                return string.Join(Environment.NewLine, lines);
            }

            // 默认 (Index 0): 规整中文名片卡（离线全量设备档案）
            var card = new List<string> { "【固定资产设备档案】" };
            if (chkSwNo.IsChecked == true && !string.IsNullOrWhiteSpace(_current.SwNo))
                card.Add($"资产编号：{_current.SwNo}");
            if (!string.IsNullOrWhiteSpace(_current.DeviceType))
                card.Add($"设备类型：{_current.DeviceType}");
            if (chkModelPayload.IsChecked == true)
            {
                string bm = string.Join(" ", new[] { _current.Brand, _current.Model }.Where(s => !string.IsNullOrWhiteSpace(s)));
                if (!string.IsNullOrWhiteSpace(bm)) card.Add($"品牌型号：{bm}");
            }
            if (chkSn.IsChecked == true && !string.IsNullOrWhiteSpace(_current.Sn) && _current.Sn != "未填写")
                card.Add($"序列号SN：{_current.Sn}");
            if (chkOwner.IsChecked == true && !string.IsNullOrWhiteSpace(_current.Owner))
                card.Add($"责任人：{_current.Owner}");
            if (chkDept.IsChecked == true && !string.IsNullOrWhiteSpace(_current.Dept))
                card.Add($"使用部门：{_current.Dept}");
            if (chkConfigPayload.IsChecked == true && !string.IsNullOrWhiteSpace(_current.HardwareSummary))
                card.Add($"硬件配置：{_current.HardwareSummary}");
            if (chkBuyDatePayload.IsChecked == true && !string.IsNullOrWhiteSpace(_current.BuyDate))
                card.Add($"启用日期：{_current.BuyDate}");
            if (chkSitePayload.IsChecked == true && !string.IsNullOrWhiteSpace(_current.Site))
                card.Add($"所属厂区：{_current.Site}");
            if (chkShowHotline.IsChecked == true && !string.IsNullOrWhiteSpace(txtHotline?.Text))
                card.Add($"服务支持：{txtHotline.Text.Trim()}");

            return string.Join(Environment.NewLine, card);
        }

        private static List<int> Code128Symbols(string text)
        {
            var vals = new List<int> { 104 };
            int check = 104;
            int pos = 1;
            foreach (char c in text)
            {
                if (c < 32 || c > 126) continue;
                int v = c - 32;
                vals.Add(v);
                check += pos * v;
                pos++;
            }
            if (vals.Count == 1) return new List<int>();
            vals.Add(check % 103);
            vals.Add(106);
            return vals;
        }

        private BitmapSource? RenderCode128(string text)
        {
            List<int> vals = Code128Symbols(text);
            if (vals.Count == 0) return null;

            var sb = new StringBuilder();
            sb.Append('0', 10);
            bool bar = true;
            foreach (int v in vals)
            {
                string widths = Code128Widths[v];
                foreach (char c in widths)
                {
                    int n = c - '0';
                    sb.Append(bar ? '1' : '0', n);
                    bar = !bar;
                }
            }
            sb.Append('0', 10);

            string mods = sb.ToString();
            int module = 2;
            int h = 48;
            int wpx = mods.Length * module;

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, wpx, h));
                double x = 0;
                foreach (char c in mods)
                {
                    if (c == '1') dc.DrawRectangle(Brushes.Black, null, new Rect(x, 0, module, h));
                    x += module;
                }
            }

            var rtb = new RenderTargetBitmap(wpx, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        // ==================== 高清渲染与打印输出 ====================

        private RenderTargetBitmap RenderCardToBitmap(AssetCardData data, double dpi = 300)
        {
            CardSize size = GetSelectedSize();
            int templateIndex = cbTemplate.SelectedIndex >= 0 ? cbTemplate.SelectedIndex : 0;
            int mode = cbBarcodeMode.SelectedIndex >= 0 ? cbBarcodeMode.SelectedIndex : 0;
            bool showQr = mode != 2;
            bool showBar = mode != 1;

            string payload = BuildPayload();
            BitmapSource? qrBmp = showQr ? GenerateQrBitmap(payload) : null;
            BitmapSource? barBmp = showBar ? RenderCode128(data.SwNo) : null;

            FrameworkElement visual = BuildCardVisual(data, templateIndex, size, showQr, showBar, qrBmp, barBmp);

            double w = size.WidthDip;
            double h = size.HeightDip;

            visual.Measure(new Size(w, h));
            visual.Arrange(new Rect(0, 0, w, h));
            visual.UpdateLayout();

            double scale = dpi / 96.0;
            int pixelW = (int)Math.Ceiling(w * scale);
            int pixelH = (int)Math.Ceiling(h * scale);

            var rtb = new RenderTargetBitmap(pixelW, pixelH, dpi, dpi, PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();
            return rtb;
        }

        // ==================== 用户操作处理 ====================

        private void CbTemplate_Changed(object sender, SelectionChangedEventArgs e) => Regenerate();
        private void CbSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cbSize == null) return;
            bool isCustom = cbSize.SelectedIndex == Sizes.Length - 1;
            if (panelCustomSize != null)
            {
                panelCustomSize.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
            }
            if (!IsLoaded) return;
            Regenerate();
            SaveConfig();
        }
        private void CbBarcodeMode_Changed(object sender, SelectionChangedEventArgs e) => Regenerate();
        private void CbEcc_SelectionChanged(object sender, SelectionChangedEventArgs e) => Regenerate();
        private void CbQrMode_Changed(object sender, SelectionChangedEventArgs e)
        {
            ToggleServerBaseVisibility();
            Regenerate();
        }
        private void Chk_Changed(object sender, RoutedEventArgs e) => Regenerate();
        private void ChkField_Changed(object sender, RoutedEventArgs e) => Regenerate();
        private void TxtHotline_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            Regenerate();
            SaveConfig();
        }

        private void TxtCompanyTitle_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            Regenerate();
            SaveConfig();
        }

        private void TxtCustomSize_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            Regenerate();
            SaveConfig();
        }

        private void ToggleServerBaseVisibility()
        {
            if (panelServerBase != null)
                panelServerBase.Visibility = cbQrMode?.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void TxtServerBase_Changed(object sender, TextChangedEventArgs e)
        {
            _mobileBaseUrl = txtServerBase.Text.Trim();
            SaveConfig();
            Regenerate();
        }

        private void LoadConfig()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("MobileBaseUrl", out var pUrl) && !string.IsNullOrWhiteSpace(pUrl.GetString()))
                        _mobileBaseUrl = pUrl.GetString()!;
                    if (root.TryGetProperty("CompanyTitle", out var pComp) && txtCompanyTitle != null && !string.IsNullOrWhiteSpace(pComp.GetString()))
                        txtCompanyTitle.Text = pComp.GetString()!;
                    if (root.TryGetProperty("Hotline", out var pHotline) && txtHotline != null && !string.IsNullOrWhiteSpace(pHotline.GetString()))
                        txtHotline.Text = pHotline.GetString()!;
                    if (root.TryGetProperty("CustomWidth", out var pW) && txtCustomWidth != null && !string.IsNullOrWhiteSpace(pW.GetString()))
                        txtCustomWidth.Text = pW.GetString()!;
                    if (root.TryGetProperty("CustomHeight", out var pH) && txtCustomHeight != null && !string.IsNullOrWhiteSpace(pH.GetString()))
                        txtCustomHeight.Text = pH.GetString()!;
                }
            }
            catch { }
        }

        private void SaveConfig()
        {
            try
            {
                var dict = new Dictionary<string, string>
                {
                    ["MobileBaseUrl"] = _mobileBaseUrl,
                    ["CompanyTitle"] = txtCompanyTitle?.Text?.Trim() ?? "",
                    ["Hotline"] = txtHotline?.Text?.Trim() ?? "",
                    ["CustomWidth"] = txtCustomWidth?.Text?.Trim() ?? "70",
                    ["CustomHeight"] = txtCustomHeight?.Text?.Trim() ?? "50"
                };
                File.WriteAllText(ConfigPath, JsonSerializer.Serialize(dict));
            }
            catch { }
        }

        // 1. 保存当前高清 PNG
        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (_current == null) return;
            var dlg = new SaveFileDialog
            {
                Filter = "PNG 高清图片 (*.png)|*.png",
                FileName = $"资产标签_{_current.SwNo}.png"
            };
            if (dlg.ShowDialog() == true)
            {
                RenderTargetBitmap rtb = RenderCardToBitmap(_current, 300);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using var fs = File.OpenWrite(dlg.FileName);
                enc.Save(fs);
                MessageBox.Show("高清标签保存成功！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // 2. 批量导出 PNG
        private async void BtnExportBatch_Click(object sender, RoutedEventArgs e)
        {
            if (_swNos.Count == 0) return;
            var dlg = new OpenFolderDialog { Title = "选择标签导出目标文件夹" };
            if (dlg.ShowDialog() != true) return;

            string folder = dlg.FolderName;
            int count = 0;
            foreach (var sw in _swNos)
            {
                _cache.TryGetValue(sw, out var data);
                if (data == null) continue;

                RenderTargetBitmap rtb = RenderCardToBitmap(data, 300);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                string path = System.IO.Path.Combine(folder, $"资产标签_{sw}.png");
                using (var fs = File.OpenWrite(path))
                {
                    enc.Save(fs);
                }
                count++;
            }
            MessageBox.Show($"已成功批量导出 {count} 张 300 DPI 高清标签至：\n{folder}", "批量导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // 3. 复制图片到剪贴板
        private void BtnCopy_Click(object sender, RoutedEventArgs e)
        {
            if (_current == null) return;
            RenderTargetBitmap rtb = RenderCardToBitmap(_current, 192);
            Clipboard.SetImage(rtb);
            MessageBox.Show("标签图片已复制到剪贴板，可直接在微信/Word/PPT中粘贴！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // 4. 复制二维码编码内容
        private void BtnCopyText_Click(object sender, RoutedEventArgs e)
        {
            string payload = txtPayload.Text;
            if (!string.IsNullOrEmpty(payload))
            {
                Clipboard.SetText(payload);
                MessageBox.Show("二维码内容已复制到剪贴板！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // 5. 打印当前单张标签
        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            if (_current == null) return;
            int copies = int.TryParse(txtCopies.Text, out int c) ? Math.Max(1, c) : 1;

            var dlg = new PrintDialog();
            if (dlg.ShowDialog() == true)
            {
                CardSize size = GetSelectedSize();
                RenderTargetBitmap rtb = RenderCardToBitmap(_current, 203); // 热敏标准 203 DPI

                var doc = new FixedDocument();
                for (int i = 0; i < copies; i++)
                {
                    var page = new FixedPage { Width = size.WidthDip, Height = size.HeightDip };
                    var img = new Image { Source = rtb, Width = size.WidthDip, Height = size.HeightDip, Stretch = Stretch.Uniform };
                    page.Children.Add(img);
                    doc.Pages.Add(new PageContent { Child = page });
                }
                dlg.PrintDocument(doc.DocumentPaginator, $"IT资产标签_{_current.SwNo}");
            }
        }

        // 6. 批量连续打印
        private void BtnBatchPrint_Click(object sender, RoutedEventArgs e)
        {
            if (_swNos.Count == 0) return;
            int copies = int.TryParse(txtCopies.Text, out int c) ? Math.Max(1, c) : 1;

            var dlg = new PrintDialog();
            if (dlg.ShowDialog() == true)
            {
                CardSize size = GetSelectedSize();
                var doc = new FixedDocument();

                foreach (var sw in _swNos)
                {
                    _cache.TryGetValue(sw, out var data);
                    if (data == null) continue;

                    RenderTargetBitmap rtb = RenderCardToBitmap(data, 203);
                    for (int i = 0; i < copies; i++)
                    {
                        var page = new FixedPage { Width = size.WidthDip, Height = size.HeightDip };
                        var img = new Image { Source = rtb, Width = size.WidthDip, Height = size.HeightDip, Stretch = Stretch.Uniform };
                        page.Children.Add(img);
                        doc.Pages.Add(new PageContent { Child = page });
                    }
                }
                dlg.PrintDocument(doc.DocumentPaginator, $"IT资产标签_批量_{_swNos.Count}台");
            }
        }

        // 7. A4 拼版打印（含残页起始格数跳格续打）
        private void BtnA4_Click(object sender, RoutedEventArgs e)
        {
            if (_swNos.Count == 0) return;

            int a4Mode = cbA4.SelectedIndex;
            int cols = a4Mode == 2 ? 3 : 2;
            int rows = a4Mode == 1 ? 8 : (a4Mode == 2 ? 8 : 4);
            int perPage = cols * rows;

            int startOffset = int.TryParse(txtA4StartOffset.Text, out int so) ? Math.Max(1, Math.Min(perPage, so)) : 1;
            int skipCells = startOffset - 1;

            var dlg = new PrintDialog();
            if (dlg.ShowDialog() == true)
            {
                const double A4W = 793.7, A4H = 1122.5, margin = 20;
                var doc = new FixedDocument();

                var allAssets = new List<AssetCardData?>();
                // 1. 添加残页跳过的空白格
                for (int i = 0; i < skipCells; i++) allAssets.Add(null);
                // 2. 添加实际资产
                foreach (var sw in _swNos)
                {
                    _cache.TryGetValue(sw, out var data);
                    if (data != null) allAssets.Add(data);
                }

                int pageCount = (int)Math.Ceiling(allAssets.Count / (double)perPage);

                for (int p = 0; p < pageCount; p++)
                {
                    var page = new FixedPage { Width = A4W, Height = A4H };
                    var grid = new Grid
                    {
                        Width = A4W - margin * 2,
                        Height = A4H - margin * 2,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };

                    for (int r = 0; r < rows; r++)
                        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                    for (int col = 0; col < cols; col++)
                        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    for (int cell = 0; cell < perPage; cell++)
                    {
                        int itemIdx = p * perPage + cell;
                        if (itemIdx >= allAssets.Count) break;

                        AssetCardData? asset = allAssets[itemIdx];
                        if (asset != null)
                        {
                            RenderTargetBitmap bmp = RenderCardToBitmap(asset, 203);
                            var img = new Image { Source = bmp, Stretch = Stretch.Uniform, Margin = new Thickness(4) };
                            Grid.SetRow(img, cell / cols);
                            Grid.SetColumn(img, cell % cols);
                            grid.Children.Add(img);
                        }
                    }

                    page.Children.Add(grid);
                    doc.Pages.Add(new PageContent { Child = page });
                }

                dlg.PrintDocument(doc.DocumentPaginator, $"IT资产标签_A4拼版_{_swNos.Count}台");
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        private sealed class AssetCardData
        {
            public string SwNo { get; set; } = "";
            public string Model { get; set; } = "";
            public string Sn { get; set; } = "";
            public string Owner { get; set; } = "";
            public string Dept { get; set; } = "";
            public string Brand { get; set; } = "";
            public string BuyDate { get; set; } = "";
            public string Ip { get; set; } = "";
            public string Floor { get; set; } = "";
            public string Site { get; set; } = "";
            public string DeviceType { get; set; } = "固定资产";
            public string Processor { get; set; } = "";
            public string RAM { get; set; } = "";
            public string HardDisk { get; set; } = "";

            public string HardwareSummary
            {
                get
                {
                    var parts = new List<string>();
                    if (!string.IsNullOrWhiteSpace(Processor)) parts.Add(Processor.Trim());
                    if (!string.IsNullOrWhiteSpace(RAM))
                    {
                        string r = RAM.Trim();
                        parts.Add(r.EndsWith("G", StringComparison.OrdinalIgnoreCase) || r.EndsWith("GB", StringComparison.OrdinalIgnoreCase) ? r : r + "G");
                    }
                    if (!string.IsNullOrWhiteSpace(HardDisk)) parts.Add(HardDisk.Trim());
                    return string.Join(" / ", parts);
                }
            }
        }
    }
}
