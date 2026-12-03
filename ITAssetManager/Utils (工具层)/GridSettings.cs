using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ITAssetManager
{
    /// <summary>
    /// 单列宽设置（含显示/隐藏状态）
    /// </summary>
    public class GridColumnSetting
    {
        public string Name { get; set; } = "";
        public int Width { get; set; }
        public bool Visible { get; set; }
    }

    /// <summary>
    /// 表格整体设置：列宽 + 排序
    /// </summary>
    public class GridSettings
    {
        public List<GridColumnSetting> Columns { get; set; } = new List<GridColumnSetting>();
        public string SortColumn { get; set; } = "";
        public string SortOrder { get; set; } = "";
    }

    /// <summary>
    /// 列宽/排序记忆：持久化到 %LOCALAPPDATA%\ITAssetManager\gridsettings.json
    /// </summary>
    public static class GridSettingsHelper
    {
        private static readonly string SettingsDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ITAssetManager");

        private static readonly string SettingsPath = Path.Combine(SettingsDir, "gridsettings.json");

        public static GridSettings Load()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return new GridSettings();

                string json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<GridSettings>(json) ?? new GridSettings();
            }
            catch
            {
                return new GridSettings();
            }
        }

        public static void Save(GridSettings settings)
        {
            try
            {
                if (!Directory.Exists(SettingsDir))
                {
                    Directory.CreateDirectory(SettingsDir);
                }

                string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsPath, json);
            }
            catch
            {
                // 配置写入失败不应影响主流程
            }
        }
    }
}
