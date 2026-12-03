import re
import os

cs_file = r'ITAssetManager.Wpf/QrCodeWindow.xaml.cs'

with open(cs_file, 'r', encoding='utf-8') as f:
    text = f.read()

start_marker = '// ==================== 模板 0: ✨ 硅谷极简科技版'
end_marker = '// ==================== 模板 1: 🏢 大厂数字化流转版'

idx1 = text.find(start_marker)
idx2 = text.find(end_marker)

assert idx1 != -1 and idx2 != -1, f"Markers not found! idx1={idx1}, idx2={idx2}"

new_template_0 = """// ==================== 模板 0: ✨ 2026 工业新美学 · 极简旗舰版 (全新重构 · 绝对网格对齐 · 呼吸感留白 · 旗舰质感) ====================
        private FrameworkElement BuildSiliconValleyMinimalistTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, BitmapSource? qrBmp, BitmapSource? barBmp)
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
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.ClearType);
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
                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);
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
                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);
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

        """

text = text[:idx1] + new_template_0 + text[idx2:]

with open(cs_file, 'w', encoding='utf-8', newline='\r\n') as f:
    f.write(text)

print("Applied new Template 0 successfully!")
