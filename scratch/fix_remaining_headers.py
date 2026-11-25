import re

cs_file = r'ITAssetManager.Wpf/QrCodeWindow.xaml.cs'

with open(cs_file, 'r', encoding='utf-8') as f:
    text = f.read()

# Pattern for DockPanel in header:
# var headerDock = new DockPanel();
# ...
# header.Child = headerDock;
# In each of the 4 methods, replace headerDock with headerGrid and dock setup with grid setup.

# 1. ByteDance
pattern_bd = r'var\s+headerDock\s*=\s*new\s+DockPanel\(\);.*?header\.Child\s*=\s*headerDock;'
def repl_bd(match):
    return '''var headerGrid = new Grid();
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
            header.Child = headerGrid;'''

# 2. Huawei
def repl_hw(match):
    return '''var headerGrid = new Grid();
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
            header.Child = headerGrid;'''

# 3. ThermalPro
def repl_tp(match):
    return '''var headerGrid = new Grid();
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
            header.Child = headerGrid;'''

# 4. SwissGrid
def repl_sw(match):
    return '''var headerGrid = new Grid();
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
            header.Child = headerGrid;'''

replacements = [repl_bd, repl_hw, repl_tp, repl_sw]
count = 0
def multi_repl(match):
    global count
    res = replacements[count](match)
    count += 1
    return res

text = re.sub(pattern_bd, multi_repl, text, count=4, flags=re.DOTALL)
print(f"Replaced {count} headers!")

with open(cs_file, 'w', encoding='utf-8', newline='\r\n') as f:
    f.write(text)
print("Finished!")
