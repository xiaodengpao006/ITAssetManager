import os
import re

cs_path = r'ITAssetManager.Wpf/QrCodeWindow.xaml.cs'

with open(cs_path, 'r', encoding='utf-8') as f:
    content = f.read()

# 1. Update line 102 comment if present
content = content.replace("cbTemplate.SelectedIndex = 0; // 默认：工业高对比上下分区版", "cbTemplate.SelectedIndex = 0; // 默认：✨ 硅谷极简科技版 (Apple / Stripe 风格)")

# 2. Helper method FormatCompactSpec
format_compact_spec_code = '''        /// <summary>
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
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\\s+CPU\\s+@\\s+[\\d\\.]+GHz", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\\s+@\\s+[\\d\\.]+GHz", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\\s+CPU\\b", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return s.Trim();
        }
'''

# 3. New BuildCardVisual
new_build_card_visual = '''        /// <summary>
        /// 核心多模板渲染构建器：生成像素级严谨的标签视觉树
        /// </summary>
        private FrameworkElement BuildCardVisual(AssetCardData data, int templateIndex, CardSize size, bool showQr, bool showBar, BitmapSource? qrBmp, BitmapSource? barBmp)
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
'''

# 4. Template 0: 硅谷极简科技版
template_0_code = '''        // ==================== 模板 0: ✨ 硅谷极简科技版 (Apple / Stripe 风格 · 极致克制 · 现代留白美学) ====================
        private FrameworkElement BuildSiliconValleyMinimalistTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, BitmapSource? qrBmp, BitmapSource? barBmp)
        {
            double scale = Math.Clamp(Math.Min(size.WidthMm / 70.0, size.HeightMm / 50.0), 0.65, 1.5);

            var root = new Border
            {
                Width = size.WidthDip,
                Height = size.HeightDip,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)), // Slate 200
                BorderThickness = new Thickness(1.0 * scale),
                CornerRadius = new CornerRadius(5 * scale),
                ClipToBounds = true
            };
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.ClearType);
            RenderOptions.SetClearTypeHint(root, ClearTypeHint.Enabled);

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24 * scale) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1 * scale) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1 * scale) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(16 * scale) });

            // 0. 顶部极简品牌条（纯白底色 + 精致小标）
            string companyTitle = !string.IsNullOrWhiteSpace(txtCompanyTitle?.Text) ? txtCompanyTitle.Text.Trim() : "固定资产管理标签";
            var header = new Border
            {
                Background = Brushes.White,
                Padding = new Thickness(8 * scale, 0, 8 * scale, 0)
            };
            var headerDock = new DockPanel();

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var dot = new Border
            {
                Width = 6 * scale,
                Height = 6 * scale,
                CornerRadius = new CornerRadius(3 * scale),
                Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)), // Blue 600
                Margin = new Thickness(0, 0, 6 * scale, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            titleStack.Children.Add(dot);

            var titleBlock = new TextBlock
            {
                Text = companyTitle,
                FontSize = 10.2 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)), // Slate 900
                VerticalAlignment = VerticalAlignment.Center
            };
            titleStack.Children.Add(titleBlock);
            DockPanel.SetDock(titleStack, Dock.Left);
            headerDock.Children.Add(titleStack);

            // 右侧极简类别胶囊
            if (!string.IsNullOrWhiteSpace(data.DeviceType))
            {
                var typeBadge = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)), // Slate 100
                    BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                    BorderThickness = new Thickness(0.8 * scale),
                    CornerRadius = new CornerRadius(3 * scale),
                    Padding = new Thickness(6 * scale, 1.2 * scale, 6 * scale, 1.2 * scale),
                    VerticalAlignment = VerticalAlignment.Center
                };
                typeBadge.Child = new TextBlock
                {
                    Text = data.DeviceType,
                    FontSize = 8.2 * scale,
                    FontWeight = FontWeights.SemiBold,
                    FontFamily = CardFontFamily,
                    Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)) // Slate 600
                };
                DockPanel.SetDock(typeBadge, Dock.Right);
                headerDock.Children.Add(typeBadge);
            }
            header.Child = headerDock;
            Grid.SetRow(header, 0);
            grid.Children.Add(header);

            // 细分割线
            var topDivider = new Border { Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)) };
            Grid.SetRow(topDivider, 1);
            grid.Children.Add(topDivider);

            // 2. 主体区（左侧大二维码 + 右侧英雄编号与属性）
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
                    BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                    BorderThickness = new Thickness(1 * scale),
                    CornerRadius = new CornerRadius(4 * scale),
                    Padding = new Thickness(2.5 * scale),
                    Background = Brushes.White
                };
                var qrImg = new Image
                {
                    Source = qrBmp,
                    Width = qrColWidth - 10 * scale,
                    Height = qrColWidth - 10 * scale,
                    Stretch = Stretch.Uniform
                };
                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);
                qrBox.Child = qrImg;
                qrStack.Children.Add(qrBox);

                var qrTip = new TextBlock
                {
                    Text = "扫码查验 · ITSM",
                    FontSize = 7.5 * scale,
                    FontWeight = FontWeights.Medium,
                    FontFamily = CardFontFamily,
                    Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)), // Slate 400
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 2.5 * scale, 0, 0)
                };
                qrStack.Children.Add(qrTip);

                Grid.SetColumn(qrStack, 0);
                body.Children.Add(qrStack);
            }

            // 右侧内容栈
            var rightStack = new StackPanel
            {
                Margin = new Thickness(showQr ? 8 * scale : 2 * scale, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            // 核心大资产编号
            var swBlock = new TextBlock
            {
                Text = data.SwNo,
                FontSize = 18 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = ModernCodeFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)), // Slate 900
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 0, 1 * scale)
            };
            rightStack.Children.Add(swBlock);

            // Code128 条形码（紧凑嵌入在编号下方，优雅不占位）
            if (showBar && barBmp != null)
            {
                var barImg = new Image
                {
                    Source = barBmp,
                    Height = 15 * scale,
                    MaxWidth = 135 * scale,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 3 * scale),
                    Stretch = Stretch.Uniform
                };
                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);
                rightStack.Children.Add(barImg);
            }

            // 结构化元数据行（极简键值）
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

            Grid.SetColumn(rightStack, 1);
            body.Children.Add(rightStack);
            Grid.SetRow(body, 2);
            grid.Children.Add(body);

            // 细分割线
            var botDivider = new Border { Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)) };
            Grid.SetRow(botDivider, 3);
            grid.Children.Add(botDivider);

            // 4. 底栏
            var footer = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(250, 250, 250)),
                Padding = new Thickness(8 * scale, 0, 8 * scale, 0)
            };
            var footerDock = new DockPanel();
            var hotlineBlock = new TextBlock
            {
                Text = chkShowHotline.IsChecked == true && !string.IsNullOrWhiteSpace(txtHotline?.Text)
                    ? txtHotline.Text.Trim()
                    : "企业固定资产 · 妥善保管 · 服务热线: 8888",
                FontSize = 8.0 * scale,
                FontWeight = FontWeights.Medium,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)), // Slate 500
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(hotlineBlock, Dock.Left);
            footerDock.Children.Add(hotlineBlock);

            var markBlock = new TextBlock
            {
                Text = "PROPERTY OF IT",
                FontSize = 7.2 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = ModernCodeFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)), // Slate 400
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(markBlock, Dock.Right);
            footerDock.Children.Add(markBlock);

            footer.Child = footerDock;
            Grid.SetRow(footer, 4);
            grid.Children.Add(footer);

            root.Child = grid;
            return root;
        }

        private static void AddMinimalistField(StackPanel parent, string label, string value, double scale, bool isMonospace = false)
        {
            var g = new Grid { Margin = new Thickness(0, 0.5 * scale, 0, 0.5 * scale) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38 * scale) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var lbl = new TextBlock
            {
                Text = label + "：",
                FontSize = 8.8 * scale,
                FontWeight = FontWeights.Normal,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)), // Slate 500
                VerticalAlignment = VerticalAlignment.Center
            };
            var val = new TextBlock
            {
                Text = string.IsNullOrEmpty(value) ? "—" : value,
                FontSize = 9.2 * scale,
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
'''

# 5. Template 1: 大厂数字化流转版 (字节跳动 / 腾讯 飞书企微风格)
template_1_code = '''        // ==================== 模板 1: 🏢 大厂数字化流转版 (字节跳动 / 腾讯 飞书企微风格) ====================
        private FrameworkElement BuildByteDanceDigitalTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, BitmapSource? qrBmp, BitmapSource? barBmp)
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
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.ClearType);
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
            var headerDock = new DockPanel();
            var titleBlock = new TextBlock
            {
                Text = companyTitle,
                FontSize = 10.5 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59)), // Slate 800
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(titleBlock, Dock.Left);
            headerDock.Children.Add(titleBlock);

            var inServiceBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(236, 253, 245)), // Emerald 50
                BorderBrush = new SolidColorBrush(Color.FromRgb(167, 243, 208)), // Emerald 200
                BorderThickness = new Thickness(0.8 * scale),
                CornerRadius = new CornerRadius(3 * scale),
                Padding = new Thickness(5 * scale, 1 * scale, 5 * scale, 1 * scale),
                VerticalAlignment = VerticalAlignment.Center
            };
            inServiceBadge.Child = new TextBlock
            {
                Text = !string.IsNullOrWhiteSpace(data.DeviceType) ? $"● {data.DeviceType}" : "● 在册在用",
                FontSize = 8.2 * scale,
                FontWeight = FontWeights.SemiBold,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(5, 150, 105)) // Emerald 600
            };
            DockPanel.SetDock(inServiceBadge, Dock.Right);
            headerDock.Children.Add(inServiceBadge);
            header.Child = headerDock;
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
                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);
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
                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);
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
'''

# 6. Template 2: 高端哑银工业耐候版 (华为 / 3M / Brady 风格)
template_2_code = '''        // ==================== 模板 2: 🛡️ 高端哑银工业耐候版 (华为 / 3M / Brady 风格) ====================
        private FrameworkElement BuildHuaweiMatteSilverTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, BitmapSource? qrBmp, BitmapSource? barBmp)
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
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.ClearType);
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
            var headerDock = new DockPanel();
            var titleBlock = new TextBlock
            {
                Text = companyTitle,
                FontSize = 10.2 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(titleBlock, Dock.Left);
            headerDock.Children.Add(titleBlock);

            var secBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(245, 158, 11)), // Amber 500
                CornerRadius = new CornerRadius(2 * scale),
                Padding = new Thickness(5 * scale, 1 * scale, 5 * scale, 1 * scale),
                VerticalAlignment = VerticalAlignment.Center
            };
            secBadge.Child = new TextBlock
            {
                Text = !string.IsNullOrWhiteSpace(data.DeviceType) ? $"★ {data.DeviceType}" : "★ 内部固定资产",
                FontSize = 8.0 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42))
            };
            DockPanel.SetDock(secBadge, Dock.Right);
            headerDock.Children.Add(secBadge);
            header.Child = headerDock;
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
                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);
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
                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);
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
'''

# 7. Template 4: 瑞士国际主义排版 (Helvetica / 纯黑白几何 · 极简几何网格)
template_4_code = '''        // ==================== 模板 4: 💎 瑞士国际主义排版 (Helvetica / 纯黑白几何 · 极简几何网格) ====================
        private FrameworkElement BuildSwissGridTemplate(AssetCardData data, CardSize size, bool showQr, bool showBar, BitmapSource? qrBmp, BitmapSource? barBmp)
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
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.ClearType);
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
            var headerDock = new DockPanel();
            var titleBlock = new TextBlock
            {
                Text = companyTitle.ToUpper(),
                FontSize = 9.8 * scale,
                FontWeight = FontWeights.ExtraBold,
                FontFamily = ModernCodeFontFamily,
                Foreground = Brushes.Black,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(titleBlock, Dock.Left);
            headerDock.Children.Add(titleBlock);

            if (!string.IsNullOrWhiteSpace(data.DeviceType))
            {
                var typeBadge = new Border
                {
                    Background = Brushes.Black,
                    Padding = new Thickness(6 * scale, 1 * scale, 6 * scale, 1 * scale),
                    VerticalAlignment = VerticalAlignment.Center
                };
                typeBadge.Child = new TextBlock
                {
                    Text = data.DeviceType,
                    FontSize = 8.0 * scale,
                    FontWeight = FontWeights.Bold,
                    FontFamily = CardFontFamily,
                    Foreground = Brushes.White
                };
                DockPanel.SetDock(typeBadge, Dock.Right);
                headerDock.Children.Add(typeBadge);
            }
            header.Child = headerDock;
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
                RenderOptions.SetBitmapScalingMode(qrImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(qrImg, EdgeMode.Aliased);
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
                RenderOptions.SetBitmapScalingMode(barImg, BitmapScalingMode.NearestNeighbor);
                RenderOptions.SetEdgeMode(barImg, EdgeMode.Aliased);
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
'''

# Now let's perform the replacements in content
# Range 1: from `/// <summary>\n        /// 核心多模板渲染构建器：生成像素级严谨的标签视觉树`
# down to `// ------------ 模板 3: 🖨️ 2026 热敏高保真版`

start_marker = "        /// <summary>\n        /// 核心多模板渲染构建器：生成像素级严谨的标签视觉树"
end_marker = "        // ------------ 模板 3: 🖨️ 2026 热敏高保真版"

# Normalize newlines
content = content.replace('\r\n', '\n')

if start_marker in content and end_marker in content:
    idx_start = content.index(start_marker)
    idx_end = content.index(end_marker)
    
    first_part = content[:idx_start]
    middle_replacement = (
        format_compact_spec_code + "\n" +
        new_build_card_visual + "\n" +
        template_0_code + "\n" +
        template_1_code + "\n" +
        template_2_code + "\n"
    )
    rest_part = content[idx_end:]
    
    # In rest_part, find `// ------------ 模板 5: 经典商务双线版 ------------`
    classic_marker = "        // ------------ 模板 5: 经典商务双线版 ------------"
    if classic_marker in rest_part:
        idx_classic = rest_part.index(classic_marker)
        part_thermal = rest_part[:idx_classic]
        part_classic = rest_part[idx_classic:]
        
        final_content = first_part + middle_replacement + part_thermal + template_4_code + "\n" + part_classic
        
        # Also update HardwareSummary to use FormatCompactSpec
        old_hw = "if (!string.IsNullOrWhiteSpace(Processor)) parts.Add(Processor.Trim());"
        new_hw = "if (!string.IsNullOrWhiteSpace(Processor)) parts.Add(FormatCompactSpec(Processor));"
        final_content = final_content.replace(old_hw, new_hw)
        
        with open(cs_path, 'w', encoding='utf-8', newline='\r\n') as f:
            f.write(final_content.replace('\n', '\r\n'))
        print("QrCodeWindow.xaml.cs updated successfully!")
    else:
        print("ERROR: classic_marker not found in rest_part!")
else:
    print("ERROR: start_marker or end_marker not found in content!")
