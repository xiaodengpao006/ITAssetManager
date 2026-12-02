using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace ITAssetManager.Wpf.Themes
{
    public enum AppTheme
    {
        Apple = 0,     // 主题 1：🍎 苹果极简原生风（macOS 银灰与系统蓝，默认）
        CyberDark = 1  // 主题 2：⚡ 暗黑极客沉浸风（夜间极客黑）
    }

    /// <summary>
    /// 全局主题管理器：支持运行时秒级无闪烁主题热切换与本地偏好持久化
    /// </summary>
    public static class ThemeManager
    {
        private static readonly string ConfigDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ITAssetManager");
        private static readonly string ConfigPath = Path.Combine(ConfigDir, "themeconfig.json");
        private static readonly string LegacyConfigPath = Path.Combine(AppContext.BaseDirectory, "themeconfig.json");

        public static AppTheme CurrentTheme { get; private set; } = AppTheme.Apple;

        public static event Action<AppTheme>? ThemeChanged;

        public static void Initialize()
        {
            AppTheme saved = LoadSavedTheme();
            ApplyTheme(saved, persist: false);
        }

        public static AppTheme LoadSavedTheme()
        {
            try
            {
                string? source = File.Exists(ConfigPath) ? ConfigPath : (File.Exists(LegacyConfigPath) ? LegacyConfigPath : null);
                if (source != null)
                {
                    string json = File.ReadAllText(source);
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("Theme", out var prop))
                    {
                        if (Enum.TryParse<AppTheme>(prop.GetString(), true, out var t))
                            return t;
                    }
                }
            }
            catch { }
            return AppTheme.Apple;
        }

        public static void ApplyTheme(AppTheme theme, bool persist = true)
        {
            CurrentTheme = theme;
            string themePath = theme switch
            {
                AppTheme.CyberDark => "/ITAssetManager.Wpf;component/Themes/ThemeCyberDark.xaml",
                _ => "/ITAssetManager.Wpf;component/Themes/ThemeApple.xaml"
            };

            if (Application.Current != null)
            {
                var appRes = Application.Current.Resources;
                var targetUri = new Uri(themePath, UriKind.RelativeOrAbsolute);
                var newThemeDict = new ResourceDictionary { Source = targetUri };

                // 1. 替换或插入 MergedDictionaries
                int themeIdx = -1;
                for (int i = 0; i < appRes.MergedDictionaries.Count; i++)
                {
                    var d = appRes.MergedDictionaries[i];
                    if (d.Source != null && d.Source.OriginalString.IndexOf("Theme", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        themeIdx = i;
                        break;
                    }
                }

                if (themeIdx >= 0)
                {
                    appRes.MergedDictionaries[themeIdx] = newThemeDict;
                }
                else
                {
                    appRes.MergedDictionaries.Insert(0, newThemeDict);
                }

                // 2. 将新主题字典中的所有项直接写入 Application.Current.Resources 根级
                foreach (var key in newThemeDict.Keys)
                {
                    var val = newThemeDict[key];
                    appRes[key] = val;

                    if (key is string sKey && sKey.StartsWith("Brush"))
                    {
                        string legacyKey = GetLegacyBrushKey(sKey);
                        if (!string.IsNullOrEmpty(legacyKey))
                        {
                            appRes[legacyKey] = val;
                        }
                    }
                }

                // 3. 通知所有已打开窗口刷新重绘
                if (Application.Current.Windows != null)
                {
                    foreach (Window win in Application.Current.Windows)
                    {
                        win.InvalidateVisual();
                    }
                }
            }

            if (persist)
            {
                try
                {
                    Directory.CreateDirectory(ConfigDir);
                    var dict = new Dictionary<string, string> { ["Theme"] = theme.ToString() };
                    File.WriteAllText(ConfigPath, JsonSerializer.Serialize(dict));
                }
                catch { }
            }

            ThemeChanged?.Invoke(theme);
        }

        private static string GetLegacyBrushKey(string modernKey)
        {
            return modernKey switch
            {
                "BrushWindowBg" => "WindowBgBrush",
                "BrushSurfaceCard" => "CardBrush",
                "BrushInputBg" => "InputBgBrush",
                "BrushSurfaceHover" => "HeaderBgBrush",
                "BrushGridLine" => "GridLineBrush",
                "BrushTextHigh" => "TextBrush",
                "BrushTextMedium" => "MutedTextBrush",
                "BrushBorder" => "BorderBrush",
                "BrushPrimary" => "PrimaryBrush",
                "BrushPrimaryActive" => "PrimaryDarkBrush",
                "BrushPrimaryHover" => "AccentBrush",
                "BrushSelectionBg" => "SelectionBgBrush",
                "BrushPrimarySurface" => "PrimarySurfaceBrush",
                "BrushSemanticSuccess" => "SemanticSuccessBrush",
                "BrushAccentDark" => "AccentDarkBrush",
                _ => ""
            };
        }
    }
}
