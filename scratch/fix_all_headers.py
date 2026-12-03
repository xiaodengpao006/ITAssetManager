import re

cs_file = r'ITAssetManager.Wpf/QrCodeWindow.xaml.cs'

with open(cs_file, 'r', encoding='utf-8') as f:
    text = f.read()

# 1. Fix ByteDance headerDock
old_bd = """            var header = new Border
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
            header.Child = headerDock;"""

new_bd = """            var header = new Border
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
                Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59)), // Slate 800
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(titleBlock, 0);
            headerGrid.Children.Add(titleBlock);

            var inServiceBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(236, 253, 245)), // Emerald 50
                BorderBrush = new SolidColorBrush(Color.FromRgb(167, 243, 208)), // Emerald 200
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
                Foreground = new SolidColorBrush(Color.FromRgb(5, 150, 105)) // Emerald 600
            };
            Grid.SetColumn(inServiceBadge, 1);
            headerGrid.Children.Add(inServiceBadge);
            header.Child = headerGrid;"""

# 2. Fix Huawei headerDock
old_hw = """            var header = new Border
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
            header.Child = headerDock;"""

new_hw = """            var header = new Border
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
                Background = new SolidColorBrush(Color.FromRgb(245, 158, 11)), // Amber 500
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
            header.Child = headerGrid;"""

# 3. Fix ThermalPro headerDock
old_tp = """            var header = new Border
            {
                Background = Brushes.Black,
                Padding = new Thickness(7 * scale, 0, 7 * scale, 0)
            };
            var headerDock = new DockPanel();
            var titleBlock = new TextBlock
            {
                Text = companyTitle,
                FontSize = 10.8 * scale,
                FontWeight = FontWeights.Bold,
                FontFamily = CardFontFamily,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(titleBlock, Dock.Left);
            headerDock.Children.Add(titleBlock);

            if (!string.IsNullOrWhiteSpace(data.DeviceType))
            {
                var typeBadge = new Border
                {
                    BorderBrush = Brushes.White,
                    BorderThickness = new Thickness(1 * scale),
                    Padding = new Thickness(5 * scale, 1 * scale, 5 * scale, 1 * scale),
                    VerticalAlignment = VerticalAlignment.Center
                };
                typeBadge.Child = new TextBlock
                {
                    Text = data.DeviceType,
                    FontSize = 8.8 * scale,
                    FontWeight = FontWeights.Bold,
                    FontFamily = CardFontFamily,
                    Foreground = Brushes.White
                };
                DockPanel.SetDock(typeBadge, Dock.Right);
                headerDock.Children.Add(typeBadge);
            }
            header.Child = headerDock;"""

new_tp = """            var header = new Border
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
            header.Child = headerGrid;"""

# 4. Fix SwissGrid headerDock
old_sw = """            var header = new Border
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
            header.Child = headerDock;"""

new_sw = """            var header = new Border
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
            header.Child = headerGrid;"""

def normalize(s):
    return re.sub(r'\r\n|\r|\n', '\n', s).strip()

def replace_fuzzy(src, old, new):
    old_norm = normalize(old)
    # create a regex pattern where newlines match any whitespace
    pattern = re.escape(old_norm)
    pattern = re.sub(r'\\n', r'\\s*', pattern)
    m = re.search(pattern, src)
    if m:
        print("Found match!")
        return src[:m.start()] + new + src[m.end():]
    else:
        print("Match NOT found!")
        return src

for name, o, n in [('ByteDance', old_bd, new_bd), ('Huawei', old_hw, new_hw), ('ThermalPro', old_tp, new_tp), ('SwissGrid', old_sw, new_sw)]:
    print(f"Replacing {name}...")
    text = replace_fuzzy(text, o, n)

with open(cs_file, 'w', encoding='utf-8', newline='\r\n') as f:
    f.write(text)

print("All headers updated successfully!")
