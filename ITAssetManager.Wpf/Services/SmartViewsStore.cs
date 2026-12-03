using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace ITAssetManager.Wpf.Services
{
    /// <summary>
    /// 自定义智能视图模型（支持多维复合切片、专属图标与强调色）
    /// </summary>
    public sealed class SmartViewModel
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "";
        public string Icon { get; set; } = "📌";
        public string AccentColor { get; set; } = "#2563EB";
        public string ToolTip { get; set; } = "";

        // 过滤条件切片
        public string Site { get; set; } = "全部";
        public string Dept { get; set; } = "全部";
        public string DeviceType { get; set; } = "全部";
        public string Status { get; set; } = "全部";
        public string Keyword { get; set; } = "";
        public string TopicKey { get; set; } = "all";
    }

    /// <summary>
    /// 企业级智能视图持久化存储管理器
    /// </summary>
    public static class SmartViewsStore
    {
        private static readonly string ConfigDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ITAssetManager");
        private static readonly string FilePath = Path.Combine(ConfigDir, "saved_smart_views.json");
        private static readonly string LegacyFilePath = Path.Combine(AppContext.BaseDirectory, "saved_smart_views.json");

        public static List<SmartViewModel> LoadViews()
        {
            try
            {
                string? source = File.Exists(FilePath) ? FilePath : (File.Exists(LegacyFilePath) ? LegacyFilePath : null);
                if (source != null)
                {
                    string json = File.ReadAllText(source, Encoding.UTF8);
                    return JsonSerializer.Deserialize<List<SmartViewModel>>(json) ?? GetDefaultPresetViews();
                }
            }
            catch { }
            return GetDefaultPresetViews();
        }

        public static void SaveViews(List<SmartViewModel> views)
        {
            try
            {
                Directory.CreateDirectory(ConfigDir);
                string json = JsonSerializer.Serialize(views, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(FilePath, json, Encoding.UTF8);
            }
            catch { }
        }

        public static List<SmartViewModel> GetDefaultPresetViews()
        {
            return new List<SmartViewModel>
            {
                new()
                {
                    Id = "preset_old_hardware",
                    Name = "超期老旧换新池",
                    Icon = "⏳",
                    AccentColor = "#D97706",
                    ToolTip = "服役超期且运行老旧操作系统的低配换新待办池",
                    TopicKey = "overdue_age"
                },
                new()
                {
                    Id = "preset_mes_airgap",
                    Name = "生产网工控专管组",
                    Icon = "🏭",
                    AccentColor = "#2563EB",
                    ToolTip = "全厂生产网/车间物理隔离工业控制机",
                    TopicKey = "air_gapped"
                },
                new()
                {
                    Id = "preset_zombie_investigate",
                    Name = "办公网失联排查池",
                    Icon = "⚠️",
                    AccentColor = "#EF4444",
                    ToolTip = "办公网失联超过 90 天且处于在用状态的存疑设备",
                    TopicKey = "office_zombie"
                }
            };
        }
    }
}
