using System;
using System.Windows;
using System.Windows.Media;
using ITAssetManager.Wpf;

class Program
{
    [STAThread]
    static int Main()
    {
        try
        {
            var app = new App();
            app.InitializeComponent();
            // 主题关键画刷抽查
            var checks = new (string Key, string Desc)[]
            {
                ("BrushWindowBg", "窗口底(渐变)"), ("CardBrush", "卡片白"), ("BrushSidebarBg", "侧边栏粉白"),
                ("BrushPrimary", "主色玫红"), ("TextBrush", "深梅子文字"), ("MutedTextBrush", "梅子灰正文"),
                ("BrushStatusInUseFg", "在用胶囊字"), ("BrushSelectionBg", "选中行底"), ("BrushGridLine", "网格线")
            };
            foreach (var (k, d) in checks)
            {
                var r = app.TryFindResource(k);
                var b = r as Brush;
                string desc = b switch
                {
                    SolidColorBrush s => $"#{s.Color.R:X2}{s.Color.G:X2}{s.Color.B:X2}",
                    LinearGradientBrush => "渐变",
                    _ => "???"
                };
                Console.WriteLine($"  {k,-18} ({d}) = {desc}");
            }
            // 关键窗口构造（浅色主题下资源完整）
            var login = new LoginWindow();
            Console.WriteLine("OK: LoginWindow 构造成功");
            var disc = new AssetDiscoveryWindow();
            Console.WriteLine("OK: AssetDiscoveryWindow 构造成功");
            var dash = new DashboardWindow();
            Console.WriteLine("OK: DashboardWindow 构造成功");
            var stats = new DiscoveryStatsWindow(new List<ITAssetManager.MachineDiscoveryResult>());
            Console.WriteLine("OK: DiscoveryStatsWindow 构造成功");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FAIL: {ex.GetType().Name}: {ex.Message}");
            return 1;
        }
    }
}
