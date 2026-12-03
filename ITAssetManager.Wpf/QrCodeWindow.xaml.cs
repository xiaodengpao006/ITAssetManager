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

            new("自定义尺寸 (宽 × 高 mm)...", 0, 0)

        };



        private const string DefaultMobileBase = "http://127.0.0.1:5188";

        private string _mobileBaseUrl = DefaultMobileBase;

        private static readonly string ConfigDir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ITAssetManager");

        private static readonly string ConfigPath = System.IO.Path.Combine(ConfigDir, "qrconfig.json");

        private static readonly string LegacyConfigPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "qrconfig.json");



        // 统一标签高保真字体（优先微软雅黑UI、黑体，规避宋体横细发虚问题）

        private static readonly FontFamily CardFontFamily = new FontFamily("Microsoft YaHei UI, SimHei, Segoe UI, Arial");

        private static readonly FontFamily CardCodeFontFamily = new FontFamily("Microsoft YaHei UI, Consolas, Arial, Segoe UI");

        private static readonly FontFamily ModernCodeFontFamily = new FontFamily("Cascadia Code, Consolas, Segoe UI, Microsoft YaHei UI");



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

                cbTemplate.SelectedIndex = 0; // 默认：✨ 硅谷极简科技版 (Apple / Stripe 风格)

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



                await LoadAssetsBatchAsync(_swNos);



                _index = 0;

                ShowCurrent();

            }

            catch (Exception ex)

            {

                MessageBox.Show("初始化标签窗口失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);

            }

        }



        private async Task LoadAssetsBatchAsync(IReadOnlyList<string> swNos)
        {
            if (swNos == null || swNos.Count == 0) return;

            string? scopedSite = CurrentUser.ScopedSite;
            string siteClause = string.IsNullOrEmpty(scopedSite) ? string.Empty : " AND Site = @scopedSite";

            // 分块 IN 批量查询（每批 200 条），彻底消除 500x N+1 SQL 风暴并强制隔离厂区与软删除记录
            const int chunkSize = 200;
            for (int offset = 0; offset < swNos.Count; offset += chunkSize)
            {
                var batch = swNos.Skip(offset).Take(chunkSize).ToList();
                var parameters = new List<SqlParameter>(batch.Count + 1);
                var paramNames = new List<string>(batch.Count);

                for (int i = 0; i < batch.Count; i++)
                {
                    string pName = $"@sw{i}";
                    paramNames.Add(pName);
                    parameters.Add(new SqlParameter(pName, batch[i]));
                }
                if (!string.IsNullOrEmpty(scopedSite))
                {
                    parameters.Add(new SqlParameter("@scopedSite", scopedSite));
                }

                string sql = "SELECT SW_No, Model, [Host_SN], Owner_Chinese_Name, Department, Brand, " +
                             "Buy_Date, IP_Address, Floor, Site, Device_Type, Processor, RAM, Hard_Disk " +
                             $"FROM Assets_Master WHERE (IsDeleted IS NULL OR IsDeleted = 0) AND SW_No IN ({string.Join(",", paramNames)}){siteClause}";

                try
                {
                    DataTable dt = await SqlHelper.ExecuteTableAsync(sql, parameters.ToArray());
                    if (dt == null) continue;

                    foreach (DataRow r in dt.Rows)
                    {
                        string sw = r["SW_No"]?.ToString()?.Trim() ?? string.Empty;
                        if (string.IsNullOrEmpty(sw)) continue;

                        string buy = string.Empty;
                        object rawBuy = r["Buy_Date"];
                        if (rawBuy != null && rawBuy != DBNull.Value)
                        {
                            if (rawBuy is DateTime dtBuy)
                                buy = dtBuy.ToString("yyyy-MM-dd");
                            else if (DateTime.TryParse(rawBuy.ToString(), out DateTime parsedBuy))
                                buy = parsedBuy.ToString("yyyy-MM-dd");
                            else
                                buy = rawBuy.ToString() ?? string.Empty;
                        }

                        var card = new AssetCardData
                        {
                            SwNo = sw,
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

                        // 按原始请求大小写回填缓存键
                        string matchedKey = batch.FirstOrDefault(b => string.Equals(b, sw, StringComparison.OrdinalIgnoreCase)) ?? sw;
                        _cache[matchedKey] = card;
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Error("QrCodeWindow.LoadAssetsBatchAsync", ex);
                }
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
            if (System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase)
                return;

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



            string payload = BuildPayload(_current);

            txtPayload.Text = payload;

            lblPayloadLen.Text = $"{Encoding.UTF8.GetByteCount(payload)} 字节";



            int templateIndex = cbTemplate.SelectedIndex >= 0 ? cbTemplate.SelectedIndex : 0;

            int mode = cbBarcodeMode.SelectedIndex >= 0 ? cbBarcodeMode.SelectedIndex : 0; // 0=双模, 1=仅QR, 2=仅Bar

            bool showQr = mode != 2;

            bool showBar = mode != 1;



            ImageSource? qrBmp = null;

            if (showQr && !string.IsNullOrWhiteSpace(payload))

            {

                qrBmp = GenerateQrImage(payload);

            }



            ImageSource? barBmp = null;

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



                private ImageSource? GenerateQrImage(string payload)
        {
            if (string.IsNullOrWhiteSpace(payload)) return null;

            QRCodeGenerator.ECCLevel level = cbEcc.SelectedIndex switch
            {
                1 => QRCodeGenerator.ECCLevel.H,
                2 => QRCodeGenerator.ECCLevel.M,
                3 => QRCodeGenerator.ECCLevel.L,
                _ => QRCodeGenerator.ECCLevel.Q
            };

            using var qr = new QRCodeGenerator();
            using var data = qr.CreateQrCode(payload, level);
            var matrix = data.ModuleMatrix;
            int count = matrix.Count;
            if (count == 0) return null;

            // 矢量化几何构建：将所有黑色模块合并为一个纯矢量 GeometryDrawing
            // 使用纯矢量 DrawingImage，彻底根除缩放抗锯齿失真与模糊
            var group = new DrawingGroup();
            using (var dc = group.Open())
            {
                // 纯白背景
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, count, count));

                var geom = new StreamGeometry();
                using (var ctx = geom.Open())
                {
                    for (int y = 0; y < count; y++)
                    {
                        var row = matrix[y];
                        for (int x = 0; x < count; x++)
                        {
                            if (row[x])
                            {
                                ctx.BeginFigure(new Point(x, y), isFilled: true, isClosed: true);
                                ctx.LineTo(new Point(x + 1, y), false, false);
                                ctx.LineTo(new Point(x + 1, y + 1), false, false);
                                ctx.LineTo(new Point(x, y + 1), false, false);
                            }
                        }
                    }
                }
                geom.Freeze();
                dc.DrawGeometry(Brushes.Black, null, geom);
            }
            group.Freeze();

            var drawingImage = new DrawingImage(group);
            drawingImage.Freeze();
            return drawingImage;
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
            byte[] bytes = png.GetGraphic(20);

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = new MemoryStream(bytes);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }



        /// <summary>

        /// 格式化硬件规格为紧凑高可读性格式，避免在小尺寸物理标签上超长截断

        /// </summary>

        public static string FormatCompactSpec(string? raw)

        {

            if (string.IsNullOrWhiteSpace(raw)) return "";

            string s = raw.Trim();

            s = s.Replace("Intel(R) Core(TM) ", "Intel ");

            s = s.Replace("Intel(R) Xeon(R) ", "Xeon ");

            s = s.Replace("Intel(R) ", "Intel ");

            s = s.Replace("AMD Ryzen ", "Ryzen ");

            s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+CPU\s+@\s+[\d\.]+GHz", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+@\s+[\d\.]+GHz", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+CPU\b", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            return s.Trim();

        }



        /// <summary>

        /// 核心多模板渲染构建器：生成像素级严谨的标签视觉树

        /// </summary>

        private FrameworkElement BuildCardVisual(AssetCardData data, int templateIndex, CardSize size, bool showQr, bool showBar, ImageSource? qrBmp, ImageSource? barBmp)

        {

            return templateIndex switch

            {

                0 => BuildSiliconValleyMinimalistTemplate(data, size, showQr, showBar, qrBmp, barBmp),

                1 => BuildByteDanceDigitalTemplate(data, size, showQr, showBar, qrBmp, barBmp),

                2 => BuildHuaweiMatteSilverTemplate(data, size, showQr, showBar, qrBmp, barBmp),

                3 => BuildThermalProTemplate(data, size, showQr, showBar, qrBmp, barBmp),

                4 => BuildSwissGridTemplate(data, size, showQr, showBar, qrBmp, barBmp),

                5 => BuildClassicGridTemplate(data, size, showQr, showBar, qrBmp, barBmp),

                6 => BuildCompactStripTemplate(data, size, showQr, showBar, qrBmp, barBmp),

                _ => BuildSiliconValleyMinimalistTemplate(data, size, showQr, showBar, qrBmp, barBmp)

            };

        }



        // ==================== 模板 0: ✨ 2026 工业新美学 · 极简旗舰版 (全新重构 · 绝对网格对齐 · 呼吸感留白 · 旗舰质感) ====================
        private FrameworkElement BuildSiliconValleyMinimalistTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, ImageSource? qrBmp, ImageSource? barBmp)
        {
            double scale = Math.Clamp(Math.Min(size.WidthMm / 70.0, size.HeightMm / 50.0), 0.65, 1.5);

            var root = new Border
            {
                Width = size.WidthDip,
                Height = size.HeightDip,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)), // Slate 300
                BorderThickness = new Thickness(1.0 * scale),
                CornerRadius = new CornerRadius(4.5 * scale),
                ClipToBounds = true
            };
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.Auto);
            RenderOptions.SetClearTypeHint(root, ClearTypeHint.Enabled);

            var grid = new Grid();
            // 7段式严谨工业架构：
            // Row 0: 顶栏 (品牌与设备类型胶囊) ~22 DIP
            // Row 1: 顶部分割微线 ~0.8 DIP
            // Row 2: 资产标识横梁区 (大编号 + 条形码/认证标) ~26 DIP
            // Row 3: 中部分割微线 ~0.8 DIP
            // Row 4: 主体核心区 (左侧二维码 + 右侧结构化属性) * (自适应充盈)
            // Row 5: 底部分割微线 ~0.8 DIP
            // Row 6: 底栏 (服务热线 + 版权防伪印记) ~18 DIP
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22 * scale) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(0.8 * scale) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(26 * scale) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(0.8 * scale) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(0.8 * scale) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18 * scale) });

            // ----------------------------------------------------
            // Row 0: 顶栏 (2 栏式 Grid，彻底杜绝重叠与不对齐)
            // ----------------------------------------------------
            string companyTitle = !string.IsNullOrWhiteSpace(txtCompanyTitle?.Text) ? txtCompanyTitle.Text.Trim() : "固定资产管理标签";
            var headerGrid = new Grid
            {
                Margin = new Thickness(10 * scale, 0, 10 * scale, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // 左侧：品牌微点 + 标题
            var titleStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            var dot = new Border
            {
                Width = 5.5 * scale,
                Height = 5.5 * scale,
                CornerRadius = new CornerRadius(3 * scale),
                Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)), // 科技蓝 #2563EB
                Margin = new Thickness(0, 0, 6 * scale, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            titleStack.Children.Add(dot);

            var titleBlock = new TextBlock
            {
                Text = companyTitle,
                FontSize = 9.8 * scale,
                FontWeight = FontWeights.SemiBold,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)), // Slate 900
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            titleStack.Children.Add(titleBlock);
            Grid.SetColumn(titleStack, 0);
            headerGrid.Children.Add(titleStack);

            // 右侧：设备类型胶囊 (吸附在右上角，独立列，绝不重叠)
            if (!string.IsNullOrWhiteSpace(data.DeviceType))
            {
                var typeBadge = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)), // Slate 100
                    BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)), // Slate 200
                    BorderThickness = new Thickness(0.8 * scale),
                    CornerRadius = new CornerRadius(3 * scale),
                    Padding = new Thickness(6 * scale, 1.2 * scale, 6 * scale, 1.2 * scale),
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(6 * scale, 0, 0, 0)
                };
                typeBadge.Child = new TextBlock
                {
                    Text = data.DeviceType,
                    FontSize = 8.0 * scale,
                    FontWeight = FontWeights.SemiBold,
                    FontFamily = CardFontFamily,
                    Foreground = new SolidColorBrush(Color.FromRgb(51, 65, 85)) // Slate 700
                };
                Grid.SetColumn(typeBadge, 1);
                headerGrid.Children.Add(typeBadge);
            }
            Grid.SetRow(headerGrid, 0);
            grid.Children.Add(headerGrid);

            // Row 1: 顶部分割线
            var topDivider = new Border { Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)) };
            Grid.SetRow(topDivider, 1);
            grid.Children.Add(topDivider);

            // ----------------------------------------------------
            // Row 2: 资产标识横梁区 (大编号 + 条形码/认证微标)
            // ----------------------------------------------------
            var heroGrid = new Grid
            {
                Margin = new Thickness(10 * scale, 0, 10 * scale, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // 核心大编号
            var swBlock = new TextBlock
            {
                Text = data.SwNo,
                FontSize = 16.5 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = ModernCodeFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)), // Slate 900
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(swBlock, 0);
            heroGrid.Children.Add(swBlock);

            // 右侧：Code 128 条形码 (或认证微标签)
            if (showBar && barBmp != null)
            {
                var barImg = new Image
                {
                    Source = barBmp,
                    Height = 17 * scale,
                    MaxWidth = 135 * scale,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(8 * scale, 0, 0, 0)
                };
                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.HighQuality);
                // RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);
                Grid.SetColumn(barImg, 1);
                heroGrid.Children.Add(barImg);
            }
            else
            {
                var authBadge = new TextBlock
                {
                    Text = "● 认证资产 · 2026 IN-SERVICE",
                    FontSize = 7.5 * scale,
                    FontWeight = FontWeights.Medium,
                    FontFamily = ModernCodeFontFamily,
                    Foreground = new SolidColorBrush(Color.FromRgb(16, 185, 129)), // Emerald 500
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(authBadge, 1);
                heroGrid.Children.Add(authBadge);
            }
            Grid.SetRow(heroGrid, 2);
            grid.Children.Add(heroGrid);

            // Row 3: 中部分割线
            var midDivider = new Border { Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)) };
            Grid.SetRow(midDivider, 3);
            grid.Children.Add(midDivider);

            // ----------------------------------------------------
            // Row 4: 主体核心区 (左侧机器识读 + 右侧结构化属性)
            // ----------------------------------------------------
            var bodyGrid = new Grid
            {
                Margin = new Thickness(10 * scale, 4 * scale, 10 * scale, 4 * scale),
                VerticalAlignment = VerticalAlignment.Center
            };
            double qrColWidth = showQr ? Math.Max(72 * scale, size.HeightDip * 0.42) : 0;
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(qrColWidth) });
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10 * scale) });
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            if (showQr && qrBmp != null)
            {
                var qrStack = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var qrBox = new Border
                {
                    BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                    BorderThickness = new Thickness(0.8 * scale),
                    CornerRadius = new CornerRadius(3.5 * scale),
                    Padding = new Thickness(2 * scale),
                    Background = Brushes.White
                };
                var qrImg = new Image
                {
                    Source = qrBmp,
                    Width = qrColWidth - 8 * scale,
                    Height = qrColWidth - 8 * scale,
                    Stretch = Stretch.Uniform
                };
                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.HighQuality);
                // RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);
                qrBox.Child = qrImg;
                qrStack.Children.Add(qrBox);

                var qrTip = new TextBlock
                {
                    Text = "扫码查验 · ITSM",
                    FontSize = 7.0 * scale,
                    FontWeight = FontWeights.Medium,
                    FontFamily = CardFontFamily,
                    Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)), // Slate 400
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 2.5 * scale, 0, 0)
                };
                qrStack.Children.Add(qrTip);

                Grid.SetColumn(qrStack, 0);
                bodyGrid.Children.Add(qrStack);
            }

            // 右侧属性字段栈 (网格式严格垂直对齐，呼吸感行高)
            var rightStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center
            };

            if (chkShowOwner.IsChecked == true || chkShowDept.IsChecked == true)
            {
                string ownerStr = "";
                if (chkShowOwner.IsChecked == true && chkShowDept.IsChecked == true)
                    ownerStr = !string.IsNullOrWhiteSpace(data.Dept) ? $"{data.Owner} · {data.Dept}" : data.Owner;
                else if (chkShowOwner.IsChecked == true)
                    ownerStr = data.Owner;
                else
                    ownerStr = data.Dept;
                AddMinimalistField(rightStack, "使用人", ownerStr, scale);
            }

            if (chkShowModel.IsChecked == true || chkShowBrand.IsChecked == true)
            {
                string modelStr = "";
                if (chkShowBrand.IsChecked == true && chkShowModel.IsChecked == true)
                    modelStr = string.Join(" ", new[] { data.Brand, data.Model }.Where(s => !string.IsNullOrWhiteSpace(s)));
                else if (chkShowModel.IsChecked == true)
                    modelStr = data.Model;
                else
                    modelStr = data.Brand;
                AddMinimalistField(rightStack, "型 号", modelStr, scale);
            }

            if (chkShowSn.IsChecked == true && !string.IsNullOrWhiteSpace(data.Sn))
            {
                AddMinimalistField(rightStack, "序列号", data.Sn, scale, isMonospace: true);
            }

            if (chkShowConfig.IsChecked == true && !string.IsNullOrWhiteSpace(data.HardwareSummary))
            {
                AddMinimalistField(rightStack, "配 置", FormatCompactSpec(data.HardwareSummary), scale);
            }

            if (chkShowBuyDate.IsChecked == true && !string.IsNullOrWhiteSpace(data.BuyDate))
            {
                AddMinimalistField(rightStack, "日 期", data.BuyDate, scale);
            }

            if (chkShowSite.IsChecked == true && !string.IsNullOrWhiteSpace(data.Site))
            {
                AddMinimalistField(rightStack, "厂 区", data.Site, scale);
            }

            if (chkShowIp.IsChecked == true && !string.IsNullOrWhiteSpace(data.Ip))
            {
                AddMinimalistField(rightStack, "I P", data.Ip, scale, isMonospace: true);
            }

            Grid.SetColumn(rightStack, 2);
            bodyGrid.Children.Add(rightStack);

            Grid.SetRow(bodyGrid, 4);
            grid.Children.Add(bodyGrid);

            // Row 5: 底部分割线
            var botDivider = new Border { Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)) };
            Grid.SetRow(botDivider, 5);
            grid.Children.Add(botDivider);

            // ----------------------------------------------------
            // Row 6: 底栏 (服务热线 + 版权印记，2 栏式 Grid 绝不重叠)
            // ----------------------------------------------------
            var footerGrid = new Grid
            {
                Margin = new Thickness(10 * scale, 0, 10 * scale, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var hotlineBlock = new TextBlock
            {
                Text = chkShowHotline.IsChecked == true && !string.IsNullOrWhiteSpace(txtHotline?.Text)
                    ? txtHotline.Text.Trim()
                    : "企业固定资产 · 妥善保管 · 服务热线: 8888",
                FontSize = 7.6 * scale,
                FontWeight = FontWeights.Medium,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)), // Slate 500
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(hotlineBlock, 0);
            footerGrid.Children.Add(hotlineBlock);

            var markBlock = new TextBlock
            {
                Text = "PROPERTY OF IT",
                FontSize = 7.0 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = ModernCodeFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)), // Slate 400
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(8 * scale, 0, 0, 0)
            };
            Grid.SetColumn(markBlock, 1);
            footerGrid.Children.Add(markBlock);

            Grid.SetRow(footerGrid, 6);
            grid.Children.Add(footerGrid);

            root.Child = grid;
            return root;
        }

        private static void AddMinimalistField(StackPanel parent, string label, string value, double scale, bool isMonospace = false)
        {
            var g = new Grid { Margin = new Thickness(0, 1.2 * scale, 0, 1.2 * scale) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38 * scale) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var lbl = new TextBlock
            {
                Text = label + "：",
                FontSize = 8.2 * scale,
                FontWeight = FontWeights.Normal,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)), // Slate 500
                VerticalAlignment = VerticalAlignment.Center
            };
            var val = new TextBlock
            {
                Text = string.IsNullOrEmpty(value) ? "—" : value,
                FontSize = 8.8 * scale,
                FontWeight = FontWeights.SemiBold,
                FontFamily = isMonospace ? ModernCodeFontFamily : CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)), // Slate 900
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(lbl, 0);
            Grid.SetColumn(val, 1);
            g.Children.Add(lbl);
            g.Children.Add(val);
            parent.Children.Add(g);
        }

        // ==================== 模板 1: 🏢 大厂数字化流转版 (字节跳动 / 腾讯 飞书企微风格) ====================

        private FrameworkElement BuildByteDanceDigitalTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, ImageSource? qrBmp, ImageSource? barBmp)

        {

            double scale = Math.Clamp(Math.Min(size.WidthMm / 70.0, size.HeightMm / 50.0), 0.65, 1.5);



            var root = new Border

            {

                Width = size.WidthDip,

                Height = size.HeightDip,

                Background = Brushes.White,

                BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)), // Slate 300

                BorderThickness = new Thickness(1.0 * scale),

                CornerRadius = new CornerRadius(4 * scale),

                ClipToBounds = true

            };

            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);

            TextOptions.SetTextRenderingMode(root, TextRenderingMode.Auto);

            RenderOptions.SetClearTypeHint(root, ClearTypeHint.Enabled);



            var grid = new Grid();

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3 * scale) });  // 顶部大厂品牌色条 (飞书蓝 #3370FF)

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22 * scale) }); // 顶栏

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 主体

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(17 * scale) }); // 底栏



            // Row 0: 品牌色线

            var topAccent = new Border { Background = new SolidColorBrush(Color.FromRgb(51, 112, 255)) }; // #3370FF

            Grid.SetRow(topAccent, 0);

            grid.Children.Add(topAccent);



            // Row 1: 顶栏

            string companyTitle = !string.IsNullOrWhiteSpace(txtCompanyTitle?.Text) ? txtCompanyTitle.Text.Trim() : "固定资产管理标签";

            var header = new Border

            {

                Background = Brushes.White,

                Padding = new Thickness(8 * scale, 0, 8 * scale, 0)

            };

            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleBlock = new TextBlock
            {
                Text = companyTitle,
                FontSize = 10.5 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(titleBlock, 0);
            headerGrid.Children.Add(titleBlock);

            var inServiceBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(236, 253, 245)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(167, 243, 208)),
                BorderThickness = new Thickness(0.8 * scale),
                CornerRadius = new CornerRadius(3 * scale),
                Padding = new Thickness(5 * scale, 1 * scale, 5 * scale, 1 * scale),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(6 * scale, 0, 0, 0)
            };
            inServiceBadge.Child = new TextBlock
            {
                Text = !string.IsNullOrWhiteSpace(data.DeviceType) ? $"● {data.DeviceType}" : "● 在册在用",
                FontSize = 8.2 * scale,
                FontWeight = FontWeights.SemiBold,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(5, 150, 105))
            };
            Grid.SetColumn(inServiceBadge, 1);
            headerGrid.Children.Add(inServiceBadge);
            header.Child = headerGrid;

            Grid.SetRow(header, 1);

            grid.Children.Add(header);



            // Row 2: 主体

            var body = new Grid { Margin = new Thickness(7 * scale, 3 * scale, 7 * scale, 3 * scale) };

            double qrColWidth = showQr ? Math.Max(74 * scale, size.HeightDip * 0.44) : 0;

            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(qrColWidth) });

            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });



            if (showQr && qrBmp != null)

            {

                var qrStack = new StackPanel

                {

                    HorizontalAlignment = HorizontalAlignment.Center,

                    VerticalAlignment = VerticalAlignment.Center

                };

                var qrBox = new Border

                {

                    BorderBrush = new SolidColorBrush(Color.FromRgb(219, 234, 254)), // Blue 100

                    BorderThickness = new Thickness(1 * scale),

                    CornerRadius = new CornerRadius(4 * scale),

                    Padding = new Thickness(2.5 * scale),

                    Background = new SolidColorBrush(Color.FromRgb(248, 250, 252))

                };

                var qrImg = new Image

                {

                    Source = qrBmp,

                    Width = qrColWidth - 10 * scale,

                    Height = qrColWidth - 10 * scale,

                    Stretch = Stretch.Uniform

                };

                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.HighQuality);

                // RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);

                qrBox.Child = qrImg;

                qrStack.Children.Add(qrBox);



                var qrTip = new TextBlock

                {

                    Text = "飞书/企微 扫码直达",

                    FontSize = 7.5 * scale,

                    FontWeight = FontWeights.SemiBold,

                    FontFamily = CardFontFamily,

                    Foreground = new SolidColorBrush(Color.FromRgb(51, 112, 255)), // #3370FF

                    HorizontalAlignment = HorizontalAlignment.Center,

                    Margin = new Thickness(0, 2 * scale, 0, 0)

                };

                qrStack.Children.Add(qrTip);

                Grid.SetColumn(qrStack, 0);

                body.Children.Add(qrStack);

            }



            var rightStack = new StackPanel

            {

                Margin = new Thickness(showQr ? 7 * scale : 2 * scale, 0, 0, 0),

                VerticalAlignment = VerticalAlignment.Center

            };



            // 资产卡片微标

            var idCard = new Border

            {

                Background = new SolidColorBrush(Color.FromRgb(239, 246, 255)), // Blue 50

                BorderBrush = new SolidColorBrush(Color.FromRgb(191, 219, 254)), // Blue 200

                BorderThickness = new Thickness(0.8 * scale),

                CornerRadius = new CornerRadius(3 * scale),

                Padding = new Thickness(6 * scale, 2 * scale, 6 * scale, 2 * scale),

                HorizontalAlignment = HorizontalAlignment.Left,

                Margin = new Thickness(0, 0, 0, 2 * scale)

            };

            idCard.Child = new TextBlock

            {

                Text = data.SwNo,

                FontSize = 15.5 * scale,

                FontWeight = FontWeights.ExtraBold,

                FontFamily = ModernCodeFontFamily,

                Foreground = new SolidColorBrush(Color.FromRgb(30, 64, 175)) // Blue 800

            };

            rightStack.Children.Add(idCard);



            if (showBar && barBmp != null)

            {

                var barImg = new Image

                {

                    Source = barBmp,

                    Height = 14 * scale,

                    MaxWidth = 130 * scale,

                    HorizontalAlignment = HorizontalAlignment.Left,

                    Margin = new Thickness(0, 1 * scale, 0, 3 * scale),

                    Stretch = Stretch.Uniform

                };

                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.HighQuality);

                // RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);

                rightStack.Children.Add(barImg);

            }



            if (chkShowOwner.IsChecked == true || chkShowDept.IsChecked == true)

            {

                string ownerStr = (chkShowOwner.IsChecked == true && chkShowDept.IsChecked == true && !string.IsNullOrWhiteSpace(data.Dept))

                    ? $"{data.Owner} ({data.Dept})"

                    : (chkShowOwner.IsChecked == true ? data.Owner : data.Dept);

                AddByteDanceField(rightStack, "使用人员", ownerStr, scale);

            }

            if (chkShowModel.IsChecked == true || chkShowBrand.IsChecked == true)

            {

                string modelStr = string.Join(" ", new[] { data.Brand, data.Model }.Where(s => !string.IsNullOrWhiteSpace(s)));

                AddByteDanceField(rightStack, "设备型号", string.IsNullOrWhiteSpace(modelStr) ? data.Model : modelStr, scale);

            }

            if (chkShowSn.IsChecked == true && !string.IsNullOrWhiteSpace(data.Sn)) AddByteDanceField(rightStack, "出厂序列", data.Sn, scale, isMonospace: true);

            if (chkShowConfig.IsChecked == true && !string.IsNullOrWhiteSpace(data.HardwareSummary)) AddByteDanceField(rightStack, "硬件配置", FormatCompactSpec(data.HardwareSummary), scale);

            if (chkShowBuyDate.IsChecked == true && !string.IsNullOrWhiteSpace(data.BuyDate)) AddByteDanceField(rightStack, "启用日期", data.BuyDate, scale);



            Grid.SetColumn(rightStack, 1);

            body.Children.Add(rightStack);

            Grid.SetRow(body, 2);

            grid.Children.Add(body);



            // Row 3: 底栏

            var footer = new Border

            {

                Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),

                BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),

                BorderThickness = new Thickness(0, 0.8 * scale, 0, 0),

                Padding = new Thickness(8 * scale, 0, 8 * scale, 0)

            };

            footer.Child = new TextBlock

            {

                Text = chkShowHotline.IsChecked == true && !string.IsNullOrWhiteSpace(txtHotline?.Text)

                    ? txtHotline.Text.Trim()

                    : "IT服务台热线: 8888 · 扫码即享自助盘点与排障",

                FontSize = 8.2 * scale,

                FontWeight = FontWeights.Medium,

                FontFamily = CardFontFamily,

                Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)),

                VerticalAlignment = VerticalAlignment.Center,

                HorizontalAlignment = HorizontalAlignment.Center

            };

            Grid.SetRow(footer, 3);

            grid.Children.Add(footer);



            root.Child = grid;

            return root;

        }



        private static void AddByteDanceField(StackPanel parent, string label, string value, double scale, bool isMonospace = false)

        {

            var g = new Grid { Margin = new Thickness(0, 0.5 * scale, 0, 0.5 * scale) };

            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42 * scale) });

            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });



            var lbl = new TextBlock

            {

                Text = label + "：",

                FontSize = 8.8 * scale,

                FontWeight = FontWeights.Normal,

                FontFamily = CardFontFamily,

                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),

                VerticalAlignment = VerticalAlignment.Center

            };

            var val = new TextBlock

            {

                Text = string.IsNullOrEmpty(value) ? "—" : value,

                FontSize = 9.2 * scale,

                FontWeight = FontWeights.SemiBold,

                FontFamily = isMonospace ? ModernCodeFontFamily : CardFontFamily,

                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)),

                VerticalAlignment = VerticalAlignment.Center,

                TextTrimming = TextTrimming.CharacterEllipsis

            };

            Grid.SetColumn(lbl, 0);

            Grid.SetColumn(val, 1);

            g.Children.Add(lbl);

            g.Children.Add(val);

            parent.Children.Add(g);

        }



        // ==================== 模板 2: 🛡️ 高端哑银工业耐候版 (华为 / 3M / Brady 风格) ====================

        private FrameworkElement BuildHuaweiMatteSilverTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, ImageSource? qrBmp, ImageSource? barBmp)

        {

            double scale = Math.Clamp(Math.Min(size.WidthMm / 70.0, size.HeightMm / 50.0), 0.65, 1.5);



            // 哑银金属拉丝背景效果

            var silverBg = new LinearGradientBrush

            {

                StartPoint = new Point(0, 0),

                EndPoint = new Point(1, 1),

                GradientStops = new GradientStopCollection

                {

                    new GradientStop(Color.FromRgb(248, 250, 252), 0.0), // Slate 50

                    new GradientStop(Color.FromRgb(226, 232, 240), 0.4), // Slate 200

                    new GradientStop(Color.FromRgb(203, 213, 225), 0.7), // Slate 300

                    new GradientStop(Color.FromRgb(226, 232, 240), 1.0)

                }

            };



            var root = new Border

            {

                Width = size.WidthDip,

                Height = size.HeightDip,

                Background = silverBg,

                BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)), // Slate 700

                BorderThickness = new Thickness(1.4 * scale),

                CornerRadius = new CornerRadius(3 * scale),

                ClipToBounds = true

            };

            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);

            TextOptions.SetTextRenderingMode(root, TextRenderingMode.Auto);

            RenderOptions.SetClearTypeHint(root, ClearTypeHint.Enabled);



            var grid = new Grid();

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24 * scale) }); // 顶部深灰工业条

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 银色主体

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(17 * scale) }); // 底部警示条



            // 0. 深灰标头

            string companyTitle = !string.IsNullOrWhiteSpace(txtCompanyTitle?.Text) ? txtCompanyTitle.Text.Trim() : "固定资产与工控网络标牌";

            var header = new Border

            {

                Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)), // Slate 900

                Padding = new Thickness(8 * scale, 0, 8 * scale, 0)

            };

            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleBlock = new TextBlock
            {
                Text = companyTitle,
                FontSize = 10.2 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(titleBlock, 0);
            headerGrid.Children.Add(titleBlock);

            var secBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(245, 158, 11)),
                CornerRadius = new CornerRadius(2 * scale),
                Padding = new Thickness(5 * scale, 1 * scale, 5 * scale, 1 * scale),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(6 * scale, 0, 0, 0)
            };
            secBadge.Child = new TextBlock
            {
                Text = !string.IsNullOrWhiteSpace(data.DeviceType) ? $"★ {data.DeviceType}" : "★ 内部固定资产",
                FontSize = 8.0 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42))
            };
            Grid.SetColumn(secBadge, 1);
            headerGrid.Children.Add(secBadge);
            header.Child = headerGrid;

            Grid.SetRow(header, 0);

            grid.Children.Add(header);



            // 1. 中间主体

            var body = new Grid { Margin = new Thickness(7 * scale, 3 * scale, 7 * scale, 3 * scale) };

            double qrColWidth = showQr ? Math.Max(74 * scale, size.HeightDip * 0.44) : 0;

            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(qrColWidth) });

            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });



            if (showQr && qrBmp != null)

            {

                var qrStack = new StackPanel

                {

                    HorizontalAlignment = HorizontalAlignment.Center,

                    VerticalAlignment = VerticalAlignment.Center

                };

                var qrBox = new Border

                {

                    BorderBrush = new SolidColorBrush(Color.FromRgb(15, 23, 42)),

                    BorderThickness = new Thickness(1.2 * scale),

                    CornerRadius = new CornerRadius(2 * scale),

                    Padding = new Thickness(2 * scale),

                    Background = Brushes.White

                };

                var qrImg = new Image

                {

                    Source = qrBmp,

                    Width = qrColWidth - 10 * scale,

                    Height = qrColWidth - 10 * scale,

                    Stretch = Stretch.Uniform

                };

                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.HighQuality);

                // RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);

                qrBox.Child = qrImg;

                qrStack.Children.Add(qrBox);



                var qrTip = new TextBlock

                {

                    Text = "扫码查验档案",

                    FontSize = 7.5 * scale,

                    FontWeight = FontWeights.Bold,

                    FontFamily = CardFontFamily,

                    Foreground = new SolidColorBrush(Color.FromRgb(51, 65, 85)),

                    HorizontalAlignment = HorizontalAlignment.Center,

                    Margin = new Thickness(0, 2 * scale, 0, 0)

                };

                qrStack.Children.Add(qrTip);

                Grid.SetColumn(qrStack, 0);

                body.Children.Add(qrStack);

            }



            var rightStack = new StackPanel

            {

                Margin = new Thickness(showQr ? 7 * scale : 2 * scale, 0, 0, 0),

                VerticalAlignment = VerticalAlignment.Center

            };



            var swBlock = new TextBlock

            {

                Text = data.SwNo,

                FontSize = 17 * scale,

                FontWeight = FontWeights.ExtraBold,

                FontFamily = ModernCodeFontFamily,

                Foreground = Brushes.Black,

                Margin = new Thickness(0, 0, 0, 1 * scale)

            };

            rightStack.Children.Add(swBlock);



            if (showBar && barBmp != null)

            {

                var barImg = new Image

                {

                    Source = barBmp,

                    Height = 15 * scale,

                    MaxWidth = 135 * scale,

                    HorizontalAlignment = HorizontalAlignment.Left,

                    Margin = new Thickness(0, 0, 0, 2.5 * scale),

                    Stretch = Stretch.Uniform

                };

                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.HighQuality);

                // RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);

                rightStack.Children.Add(barImg);

            }



            if (chkShowSn.IsChecked == true && !string.IsNullOrWhiteSpace(data.Sn)) AddHuaweiField(rightStack, "主机 SN", data.Sn, scale, true);

            if (chkShowIp.IsChecked == true && !string.IsNullOrWhiteSpace(data.Ip)) AddHuaweiField(rightStack, "网络 IP", data.Ip, scale, true);

            if (chkShowModel.IsChecked == true || chkShowBrand.IsChecked == true)

            {

                string modelStr = string.Join(" ", new[] { data.Brand, data.Model }.Where(s => !string.IsNullOrWhiteSpace(s)));

                AddHuaweiField(rightStack, "设备型号", string.IsNullOrWhiteSpace(modelStr) ? data.Model : modelStr, scale);

            }

            if (chkShowOwner.IsChecked == true || chkShowDept.IsChecked == true)

            {

                string o = (chkShowOwner.IsChecked == true && chkShowDept.IsChecked == true && !string.IsNullOrWhiteSpace(data.Dept))

                    ? $"{data.Owner} ({data.Dept})"

                    : (chkShowOwner.IsChecked == true ? data.Owner : data.Dept);

                AddHuaweiField(rightStack, "责任部门", o, scale);

            }

            if (chkShowConfig.IsChecked == true && !string.IsNullOrWhiteSpace(data.HardwareSummary)) AddHuaweiField(rightStack, "硬件配置", FormatCompactSpec(data.HardwareSummary), scale);



            Grid.SetColumn(rightStack, 1);

            body.Children.Add(rightStack);

            Grid.SetRow(body, 1);

            grid.Children.Add(body);



            // 2. 警示底栏

            var footer = new Border

            {

                Background = new SolidColorBrush(Color.FromRgb(254, 243, 199)), // Amber 100

                BorderBrush = new SolidColorBrush(Color.FromRgb(253, 230, 138)),

                BorderThickness = new Thickness(0, 1 * scale, 0, 0),

                Padding = new Thickness(6 * scale, 0, 6 * scale, 0)

            };

            footer.Child = new TextBlock

            {

                Text = chkShowHotline.IsChecked == true && !string.IsNullOrWhiteSpace(txtHotline?.Text)

                    ? txtHotline.Text.Trim()

                    : "★ 涉密/固定资产 严禁私拆 · 撕毁作废 VOID IF REMOVED · 专线: 8888 ★",

                FontSize = 7.8 * scale,

                FontWeight = FontWeights.Bold,

                FontFamily = CardFontFamily,

                Foreground = new SolidColorBrush(Color.FromRgb(146, 64, 14)), // Amber 800

                HorizontalAlignment = HorizontalAlignment.Center,

                VerticalAlignment = VerticalAlignment.Center

            };

            Grid.SetRow(footer, 2);

            grid.Children.Add(footer);



            root.Child = grid;

            return root;

        }



        private static void AddHuaweiField(StackPanel parent, string label, string value, double scale, bool isMono = false)

        {

            var g = new Grid { Margin = new Thickness(0, 0.4 * scale, 0, 0.4 * scale) };

            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40 * scale) });

            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });



            var lbl = new TextBlock

            {

                Text = label + "：",

                FontSize = 8.8 * scale,

                FontWeight = FontWeights.Bold,

                FontFamily = CardFontFamily,

                Foreground = new SolidColorBrush(Color.FromRgb(51, 65, 85)),

                VerticalAlignment = VerticalAlignment.Center

            };

            var val = new TextBlock

            {

                Text = string.IsNullOrEmpty(value) ? "—" : value,

                FontSize = 9.2 * scale,

                FontWeight = FontWeights.Bold,

                FontFamily = isMono ? ModernCodeFontFamily : CardFontFamily,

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



        // ------------ 模板 3: 🖨️ 2026 热敏高保真版 (斑马/得力等热敏机 · 纯黑白零毛刺) ------------

        private FrameworkElement BuildThermalProTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, ImageSource? qrBmp, ImageSource? barBmp)

        {

            double scale = Math.Clamp(Math.Min(size.WidthMm / 70.0, size.HeightMm / 50.0), 0.65, 1.5);



            var root = new Border

            {

                Width = size.WidthDip,

                Height = size.HeightDip,

                Background = Brushes.White,

                BorderBrush = Brushes.Black,

                BorderThickness = new Thickness(1.5 * scale),

                CornerRadius = new CornerRadius(0)

            };

            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);

            TextOptions.SetTextRenderingMode(root, TextRenderingMode.Auto);

            RenderOptions.SetClearTypeHint(root, ClearTypeHint.Enabled);



            var grid = new Grid();

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24 * scale) });

            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(17 * scale) });



            // 0. 纯黑反白标题栏

            string companyTitle = !string.IsNullOrWhiteSpace(txtCompanyTitle?.Text) ? txtCompanyTitle.Text.Trim() : "固定资产管理标签";

            var header = new Border

            {

                Background = Brushes.Black,

                Padding = new Thickness(7 * scale, 0, 7 * scale, 0)

            };

            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleBlock = new TextBlock
            {
                Text = companyTitle,
                FontSize = 10.8 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(titleBlock, 0);
            headerGrid.Children.Add(titleBlock);

            if (!string.IsNullOrWhiteSpace(data.DeviceType))
            {
                var typeBadge = new Border
                {
                    BorderBrush = Brushes.White,
                    BorderThickness = new Thickness(1 * scale),
                    Padding = new Thickness(5 * scale, 1 * scale, 5 * scale, 1 * scale),
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(6 * scale, 0, 0, 0)
                };
                typeBadge.Child = new TextBlock
                {
                    Text = data.DeviceType,
                    FontSize = 8.8 * scale,
                    FontWeight = FontWeights.Bold,
                    FontFamily = CardFontFamily,
                    Foreground = Brushes.White
                };
                Grid.SetColumn(typeBadge, 1);
                headerGrid.Children.Add(typeBadge);
            }
            header.Child = headerGrid;

            Grid.SetRow(header, 0);

            grid.Children.Add(header);



            // 1. 编号 + 条码

            var topPanel = new StackPanel { Margin = new Thickness(6 * scale, 2 * scale, 6 * scale, 2 * scale) };

            var swBlock = new TextBlock

            {

                Text = data.SwNo,

                FontSize = 16 * scale,

                FontWeight = FontWeights.ExtraBold,

                FontFamily = ModernCodeFontFamily,

                Foreground = Brushes.Black,

                HorizontalAlignment = HorizontalAlignment.Center

            };

            topPanel.Children.Add(swBlock);



            if (showBar && barBmp != null)

            {

                var barImg = new Image

                {

                    Source = barBmp,

                    Width = Math.Min(size.WidthDip - 18 * scale, 185 * scale),

                    Height = showQr ? 18 * scale : 34 * scale,

                    Margin = new Thickness(0, 1.5 * scale, 0, 0),

                    HorizontalAlignment = HorizontalAlignment.Center,

                    Stretch = Stretch.Uniform

                };

                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.HighQuality);

                // RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);

                topPanel.Children.Add(barImg);

            }



            var topDivider = new Border

            {

                BorderBrush = Brushes.Black,

                BorderThickness = new Thickness(0, 0, 0, 1 * scale),

                Child = topPanel

            };

            Grid.SetRow(topDivider, 1);

            grid.Children.Add(topDivider);



            // 2. 数据主体

            var body = new Grid { Margin = new Thickness(6 * scale, 2 * scale, 6 * scale, 2 * scale) };

            double qrColWidth = showQr ? Math.Max(72 * scale, size.HeightDip * 0.43) : 0;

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

                    Width = qrColWidth - 8 * scale,

                    Height = qrColWidth - 8 * scale,

                    Stretch = Stretch.Uniform

                };

                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.HighQuality);

                // RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);

                qrBox.Child = qrImg;

                Grid.SetColumn(qrBox, 0);

                body.Children.Add(qrBox);

            }



            var fieldsStack = new StackPanel

            {

                Margin = new Thickness(showQr ? 6 * scale : 2 * scale, 0, 0, 0),

                VerticalAlignment = VerticalAlignment.Center

            };

            if (chkShowOwner.IsChecked == true || chkShowDept.IsChecked == true)

            {

                string o = (chkShowOwner.IsChecked == true && chkShowDept.IsChecked == true && !string.IsNullOrWhiteSpace(data.Dept))

                    ? $"{data.Owner} ({data.Dept})"

                    : (chkShowOwner.IsChecked == true ? data.Owner : data.Dept);

                AddThermalField(fieldsStack, "使用人", o, scale);

            }

            if (chkShowModel.IsChecked == true || chkShowBrand.IsChecked == true)

            {

                string m = string.Join(" ", new[] { data.Brand, data.Model }.Where(s => !string.IsNullOrWhiteSpace(s)));

                AddThermalField(fieldsStack, "型 号", string.IsNullOrWhiteSpace(m) ? data.Model : m, scale);

            }

            if (chkShowSn.IsChecked == true) AddThermalField(fieldsStack, "序列号", data.Sn, scale);

            if (chkShowConfig.IsChecked == true && !string.IsNullOrWhiteSpace(data.HardwareSummary)) AddThermalField(fieldsStack, "配 置", data.HardwareSummary, scale);

            if (chkShowBuyDate.IsChecked == true && !string.IsNullOrWhiteSpace(data.BuyDate)) AddThermalField(fieldsStack, "日 期", data.BuyDate, scale);

            if (chkShowSite.IsChecked == true && !string.IsNullOrWhiteSpace(data.Site)) AddThermalField(fieldsStack, "厂 区", data.Site, scale);

            if (chkShowIp.IsChecked == true && !string.IsNullOrWhiteSpace(data.Ip)) AddThermalField(fieldsStack, "I P", data.Ip, scale);

            if (chkShowFloor.IsChecked == true && !string.IsNullOrWhiteSpace(data.Floor)) AddThermalField(fieldsStack, "位 置", data.Floor, scale);



            Grid.SetColumn(fieldsStack, 1);

            body.Children.Add(fieldsStack);

            Grid.SetRow(body, 2);

            grid.Children.Add(body);



            // 3. 底部黑线与热线

            var footer = new Border

            {

                BorderBrush = Brushes.Black,

                BorderThickness = new Thickness(0, 1 * scale, 0, 0),

                Padding = new Thickness(4 * scale, 0, 4 * scale, 0)

            };

            footer.Child = new TextBlock

            {

                Text = chkShowHotline.IsChecked == true && !string.IsNullOrWhiteSpace(txtHotline?.Text)

                    ? txtHotline.Text.Trim()

                    : "内部资产 · 妥善保管 · 遗失必究",

                FontSize = 8.6 * scale,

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



        private static void AddThermalField(StackPanel parent, string label, string value, double scale)

        {

            var g = new Grid { Margin = new Thickness(0, 0.6 * scale, 0, 0.6 * scale) };

            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42 * scale) });

            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });



            var lbl = new TextBlock

            {

                Text = label + "：",

                FontSize = 9.4 * scale,

                FontWeight = FontWeights.Bold,

                FontFamily = CardFontFamily,

                Foreground = Brushes.Black,

                VerticalAlignment = VerticalAlignment.Center

            };

            var val = new TextBlock

            {

                Text = string.IsNullOrEmpty(value) ? "—" : value,

                FontSize = 9.8 * scale,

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



        // ==================== 模板 4: 💎 瑞士国际主义排版 (Helvetica / 纯黑白几何 · 极简几何网格) ====================

        private FrameworkElement BuildSwissGridTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, ImageSource? qrBmp, ImageSource? barBmp)

        {

            double scale = Math.Clamp(Math.Min(size.WidthMm / 70.0, size.HeightMm / 50.0), 0.65, 1.5);



            var root = new Border

            {

                Width = size.WidthDip,

                Height = size.HeightDip,

                Background = Brushes.White,

                BorderBrush = Brushes.Black,

                BorderThickness = new Thickness(1.8 * scale),

                CornerRadius = new CornerRadius(0),

                ClipToBounds = true

            };

            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);

            TextOptions.SetTextRenderingMode(root, TextRenderingMode.Auto);

            RenderOptions.SetClearTypeHint(root, ClearTypeHint.Enabled);



            var grid = new Grid();

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22 * scale) });

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.2 * scale) });

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.2 * scale) });

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(16 * scale) });



            // 0. 瑞士极简标头

            string companyTitle = !string.IsNullOrWhiteSpace(txtCompanyTitle?.Text) ? txtCompanyTitle.Text.Trim() : "ENTERPRISE ASSET MANAGEMENT";

            var header = new Border

            {

                Background = Brushes.White,

                Padding = new Thickness(8 * scale, 0, 8 * scale, 0)

            };

            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleBlock = new TextBlock
            {
                Text = companyTitle.ToUpper(),
                FontSize = 9.8 * scale,
                FontWeight = FontWeights.ExtraBold,
                FontFamily = ModernCodeFontFamily,
                Foreground = Brushes.Black,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(titleBlock, 0);
            headerGrid.Children.Add(titleBlock);

            if (!string.IsNullOrWhiteSpace(data.DeviceType))
            {
                var typeBadge = new Border
                {
                    Background = Brushes.Black,
                    Padding = new Thickness(6 * scale, 1 * scale, 6 * scale, 1 * scale),
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(6 * scale, 0, 0, 0)
                };
                typeBadge.Child = new TextBlock
                {
                    Text = data.DeviceType,
                    FontSize = 8.0 * scale,
                    FontWeight = FontWeights.Bold,
                    FontFamily = CardFontFamily,
                    Foreground = Brushes.White
                };
                Grid.SetColumn(typeBadge, 1);
                headerGrid.Children.Add(typeBadge);
            }
            header.Child = headerGrid;

            Grid.SetRow(header, 0);

            grid.Children.Add(header);



            var line1 = new Border { Background = Brushes.Black };

            Grid.SetRow(line1, 1);

            grid.Children.Add(line1);



            // 2. 主体左右严格网格

            var body = new Grid { Margin = new Thickness(8 * scale, 4 * scale, 8 * scale, 4 * scale) };

            double qrColWidth = showQr ? Math.Max(74 * scale, size.HeightDip * 0.44) : 0;

            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(qrColWidth) });

            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });



            if (showQr && qrBmp != null)

            {

                var qrStack = new StackPanel

                {

                    HorizontalAlignment = HorizontalAlignment.Center,

                    VerticalAlignment = VerticalAlignment.Center

                };

                var qrBox = new Border

                {

                    BorderBrush = Brushes.Black,

                    BorderThickness = new Thickness(1 * scale),

                    Padding = new Thickness(2 * scale),

                    Background = Brushes.White

                };

                var qrImg = new Image

                {

                    Source = qrBmp,

                    Width = qrColWidth - 10 * scale,

                    Height = qrColWidth - 10 * scale,

                    Stretch = Stretch.Uniform

                };

                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.HighQuality);

                // RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);

                qrBox.Child = qrImg;

                qrStack.Children.Add(qrBox);



                var qrTip = new TextBlock

                {

                    Text = "AUDIT / INVENTORY",

                    FontSize = 7.0 * scale,

                    FontWeight = FontWeights.Bold,

                    FontFamily = ModernCodeFontFamily,

                    Foreground = Brushes.Black,

                    HorizontalAlignment = HorizontalAlignment.Center,

                    Margin = new Thickness(0, 2 * scale, 0, 0)

                };

                qrStack.Children.Add(qrTip);

                Grid.SetColumn(qrStack, 0);

                body.Children.Add(qrStack);

            }



            var rightStack = new StackPanel

            {

                Margin = new Thickness(showQr ? 8 * scale : 2 * scale, 0, 0, 0),

                VerticalAlignment = VerticalAlignment.Center

            };



            var swBlock = new TextBlock

            {

                Text = data.SwNo,

                FontSize = 18 * scale,

                FontWeight = FontWeights.Black,

                FontFamily = ModernCodeFontFamily,

                Foreground = Brushes.Black,

                Margin = new Thickness(0, 0, 0, 1 * scale)

            };

            rightStack.Children.Add(swBlock);



            if (showBar && barBmp != null)

            {

                var barImg = new Image

                {

                    Source = barBmp,

                    Height = 15 * scale,

                    MaxWidth = 135 * scale,

                    HorizontalAlignment = HorizontalAlignment.Left,

                    Margin = new Thickness(0, 0, 0, 2.5 * scale),

                    Stretch = Stretch.Uniform

                };

                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.HighQuality);

                // RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);

                rightStack.Children.Add(barImg);

            }



            if (chkShowOwner.IsChecked == true || chkShowDept.IsChecked == true)

            {

                string o = (chkShowOwner.IsChecked == true && chkShowDept.IsChecked == true && !string.IsNullOrWhiteSpace(data.Dept))

                    ? $"{data.Owner} / {data.Dept}"

                    : (chkShowOwner.IsChecked == true ? data.Owner : data.Dept);

                AddSwissField(rightStack, "USER", o, scale);

            }

            if (chkShowModel.IsChecked == true || chkShowBrand.IsChecked == true)

            {

                string modelStr = string.Join(" ", new[] { data.Brand, data.Model }.Where(s => !string.IsNullOrWhiteSpace(s)));

                AddSwissField(rightStack, "MODEL", string.IsNullOrWhiteSpace(modelStr) ? data.Model : modelStr, scale);

            }

            if (chkShowSn.IsChecked == true && !string.IsNullOrWhiteSpace(data.Sn)) AddSwissField(rightStack, "S/N", data.Sn, scale, true);

            if (chkShowConfig.IsChecked == true && !string.IsNullOrWhiteSpace(data.HardwareSummary)) AddSwissField(rightStack, "SPEC", FormatCompactSpec(data.HardwareSummary), scale);



            Grid.SetColumn(rightStack, 1);

            body.Children.Add(rightStack);

            Grid.SetRow(body, 2);

            grid.Children.Add(body);



            var line2 = new Border { Background = Brushes.Black };

            Grid.SetRow(line2, 3);

            grid.Children.Add(line2);



            // 4. 底栏

            var footer = new Border

            {

                Background = Brushes.White,

                Padding = new Thickness(8 * scale, 0, 8 * scale, 0)

            };

            footer.Child = new TextBlock

            {

                Text = chkShowHotline.IsChecked == true && !string.IsNullOrWhiteSpace(txtHotline?.Text)

                    ? txtHotline.Text.Trim()

                    : "DO NOT REMOVE · IT HELPDESK EXT: 8888",

                FontSize = 7.8 * scale,

                FontWeight = FontWeights.Bold,

                FontFamily = ModernCodeFontFamily,

                Foreground = Brushes.Black,

                HorizontalAlignment = HorizontalAlignment.Center,

                VerticalAlignment = VerticalAlignment.Center

            };

            Grid.SetRow(footer, 4);

            grid.Children.Add(footer);



            root.Child = grid;

            return root;

        }



        private static void AddSwissField(StackPanel parent, string label, string value, double scale, bool isMono = false)

        {

            var g = new Grid { Margin = new Thickness(0, 0.4 * scale, 0, 0.4 * scale) };

            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38 * scale) });

            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });



            var lbl = new TextBlock

            {

                Text = label,

                FontSize = 8.5 * scale,

                FontWeight = FontWeights.ExtraBold,

                FontFamily = ModernCodeFontFamily,

                Foreground = Brushes.Black,

                VerticalAlignment = VerticalAlignment.Center

            };

            var val = new TextBlock

            {

                Text = string.IsNullOrEmpty(value) ? "—" : value,

                FontSize = 9.0 * scale,

                FontWeight = FontWeights.Bold,

                FontFamily = isMono ? ModernCodeFontFamily : CardFontFamily,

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



        // ------------ 模板 5: 经典商务双线版 ------------

        private FrameworkElement BuildClassicGridTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, ImageSource? qrBmp, ImageSource? barBmp)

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

            TextOptions.SetTextRenderingMode(root, TextRenderingMode.Auto);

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

                    RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.HighQuality);

                    // RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);

                    codeStack.Children.Add(qrImg);

                }

                if (showBar && barBmp != null)

                {

                    var barImg = new Image { Source = barBmp, Width = 74, Height = 18, Margin = new Thickness(0, 2, 0, 0), Stretch = Stretch.Uniform };

                    RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.HighQuality);

                    // RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);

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

        private FrameworkElement BuildCompactStripTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, ImageSource? qrBmp, ImageSource? barBmp)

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

            TextOptions.SetTextRenderingMode(root, TextRenderingMode.Auto);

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

                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.HighQuality);

                // RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);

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

                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.HighQuality);

                // RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);

                Grid.SetColumn(qrImg, 2);

                grid.Children.Add(qrImg);

            }



            root.Child = grid;

            return root;

        }



        // ==================== 编码内容生成 ====================



        private string BuildPayload(AssetCardData? target = null)

        {

            var cur = target ?? _current;

            if (cur == null) return "";

            if (cbQrMode.SelectedIndex == 2) // 移动端 URL

            {

                string baseU = string.IsNullOrWhiteSpace(_mobileBaseUrl) ? DefaultMobileBase : _mobileBaseUrl.Trim().TrimEnd('/');

                return $"{baseU}/m/asset/{cur.SwNo}";

            }



            if (cbQrMode.SelectedIndex == 1) // 紧凑纯文本

            {

                var lines = new List<string>();

                if (chkSwNo.IsChecked == true) lines.Add($"资产编号:{cur.SwNo}");

                if (chkSn.IsChecked == true && !string.IsNullOrWhiteSpace(cur.Sn) && cur.Sn != "未填写") lines.Add($"序列号:{cur.Sn}");

                if (chkOwner.IsChecked == true && !string.IsNullOrWhiteSpace(cur.Owner)) lines.Add($"姓名:{cur.Owner}");

                if (chkDept.IsChecked == true && !string.IsNullOrWhiteSpace(cur.Dept)) lines.Add($"部门:{cur.Dept}");

                if (chkModelPayload.IsChecked == true && !string.IsNullOrWhiteSpace(cur.Model)) lines.Add($"型号:{cur.Model}");

                if (lines.Count == 0) lines.Add($"资产编号:{cur.SwNo}");

                return string.Join(Environment.NewLine, lines);

            }



            // 默认 (Index 0): 规整中文名片卡（离线全量设备档案）

            var card = new List<string> { "【固定资产设备档案】" };

            if (chkSwNo.IsChecked == true && !string.IsNullOrWhiteSpace(cur.SwNo))

                card.Add($"资产编号：{cur.SwNo}");

            if (!string.IsNullOrWhiteSpace(cur.DeviceType))

                card.Add($"设备类型：{cur.DeviceType}");

            if (chkModelPayload.IsChecked == true)

            {

                string bm = string.Join(" ", new[] { cur.Brand, cur.Model }.Where(s => !string.IsNullOrWhiteSpace(s)));

                if (!string.IsNullOrWhiteSpace(bm)) card.Add($"品牌型号：{bm}");

            }

            if (chkSn.IsChecked == true && !string.IsNullOrWhiteSpace(cur.Sn) && cur.Sn != "未填写")

                card.Add($"序列号SN：{cur.Sn}");

            if (chkOwner.IsChecked == true && !string.IsNullOrWhiteSpace(cur.Owner))

                card.Add($"责任人：{cur.Owner}");

            if (chkDept.IsChecked == true && !string.IsNullOrWhiteSpace(cur.Dept))

                card.Add($"使用部门：{cur.Dept}");

            if (chkConfigPayload.IsChecked == true && !string.IsNullOrWhiteSpace(cur.HardwareSummary))

                card.Add($"硬件配置：{cur.HardwareSummary}");

            if (chkBuyDatePayload.IsChecked == true && !string.IsNullOrWhiteSpace(cur.BuyDate))

                card.Add($"启用日期：{cur.BuyDate}");

            if (chkSitePayload.IsChecked == true && !string.IsNullOrWhiteSpace(cur.Site))

                card.Add($"所属厂区：{cur.Site}");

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



                private ImageSource? RenderCode128(string text)
        {
            List<int> vals = Code128Symbols(text);
            if (vals.Count == 0) return null;

            var sb = new StringBuilder();
            sb.Append('0', 10); // 静区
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
            sb.Append('0', 10); // 静区

            string mods = sb.ToString();
            double h = 48.0;

            var group = new DrawingGroup();
            using (var dc = group.Open())
            {
                // 纯白背景
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, mods.Length, h));

                var geom = new StreamGeometry();
                using (var ctx = geom.Open())
                {
                    int runStart = -1;
                    for (int i = 0; i <= mods.Length; i++)
                    {
                        bool isBar = i < mods.Length && mods[i] == '1';
                        if (isBar)
                        {
                            if (runStart < 0) runStart = i;
                        }
                        else
                        {
                            if (runStart >= 0)
                            {
                                double barW = i - runStart;
                                ctx.BeginFigure(new Point(runStart, 0), isFilled: true, isClosed: true);
                                ctx.LineTo(new Point(runStart + barW, 0), false, false);
                                ctx.LineTo(new Point(runStart + barW, h), false, false);
                                ctx.LineTo(new Point(runStart, h), false, false);
                                runStart = -1;
                            }
                        }
                    }
                }
                geom.Freeze();
                dc.DrawGeometry(Brushes.Black, null, geom);
            }
            group.Freeze();

            var drawingImage = new DrawingImage(group);
            drawingImage.Freeze();
            return drawingImage;
        }



        // ==================== 高清渲染与打印输出 ====================



        private RenderTargetBitmap RenderCardToBitmap(AssetCardData data, double dpi = 300)

        {

            CardSize size = GetSelectedSize();

            int templateIndex = cbTemplate.SelectedIndex >= 0 ? cbTemplate.SelectedIndex : 0;

            int mode = cbBarcodeMode.SelectedIndex >= 0 ? cbBarcodeMode.SelectedIndex : 0;

            bool showQr = mode != 2;

            bool showBar = mode != 1;

            string payload = BuildPayload(data);

            ImageSource? qrBmp = showQr ? GenerateQrImage(payload) : null;

            ImageSource? barBmp = showBar ? RenderCode128(data.SwNo) : null;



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



        private void CbTemplate_Changed(object sender, SelectionChangedEventArgs e)

        {

            if (!IsLoaded) return;

            Regenerate();

            SaveConfig();

        }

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

                string? pathToRead = File.Exists(ConfigPath) ? ConfigPath : (File.Exists(LegacyConfigPath) ? LegacyConfigPath : null);
                if (!string.IsNullOrEmpty(pathToRead))
                {
                    string json = File.ReadAllText(pathToRead);

                    using var doc = JsonDocument.Parse(json);

                    var root = doc.RootElement;

                    if (root.TryGetProperty("TemplateIndex", out var pTpl) && pTpl.TryGetInt32(out int tplIdx) && cbTemplate != null)

                    {

                        if (tplIdx >= 0 && tplIdx < cbTemplate.Items.Count)

                            cbTemplate.SelectedIndex = tplIdx;

                    }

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

                var dict = new Dictionary<string, object>

                {

                    ["TemplateIndex"] = cbTemplate?.SelectedIndex ?? 0,

                    ["MobileBaseUrl"] = _mobileBaseUrl,

                    ["CompanyTitle"] = txtCompanyTitle?.Text?.Trim() ?? "",

                    ["Hotline"] = txtHotline?.Text?.Trim() ?? "",

                    ["CustomWidth"] = txtCustomWidth?.Text?.Trim() ?? "70",

                    ["CustomHeight"] = txtCustomHeight?.Text?.Trim() ?? "50"

                };

                Directory.CreateDirectory(ConfigDir);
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
            try
            {
                foreach (var sw in _swNos)
                {
                    _cache.TryGetValue(sw, out var data);
                    if (data == null) continue;

                    RenderTargetBitmap rtb = RenderCardToBitmap(data, 300);
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(rtb));

                    string safeSw = string.Join("_", sw.Split(System.IO.Path.GetInvalidFileNameChars()));
                    string path = System.IO.Path.Combine(folder, $"资产标签_{safeSw}.png");
                    using (var fs = File.Create(path))
                    {
                        enc.Save(fs);
                    }
                    count++;
                    // 每导出 5 张让出一次 UI 消息泵，防止批量渲染时界面假死
                    if (count % 5 == 0) await Task.Yield();
                }

                MessageBox.Show($"已成功批量导出 {count} 张 300 DPI 高清标签至：\n{folder}", "批量导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppLogger.Error("QrCodeWindow.BtnExportBatch_Click", ex);
                MessageBox.Show("批量导出标签失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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

                    if (!string.IsNullOrWhiteSpace(Processor)) parts.Add(FormatCompactSpec(Processor));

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

