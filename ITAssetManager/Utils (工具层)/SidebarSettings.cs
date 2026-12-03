using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ITAssetManager
{
    /// <summary>
    /// 主界面侧边栏个人化设置（按登录用户持久化）：收藏的导航项 + 折叠的分组。
    /// 收藏置顶常用功能；分组折叠让功能入口更清爽。
    /// </summary>
    public class SidebarSettings
    {
        public List<string> Favorites { get; set; } = new List<string>();
        public List<string> CollapsedGroups { get; set; } = new List<string> { "Sys" };

        /// <summary>侧边栏整体是否折叠（220px ↔ 64px 图标模式）</summary>
        public bool SidebarCollapsed { get; set; }

        /// <summary>侧边栏自定义展开宽度（默认 220px，支持 160 ~ 450px 自由拖动）</summary>
        public double SidebarWidth { get; set; } = 220;

        /// <summary>设备详情侧滑抽屉展开宽度（默认 420px，支持 320 ~ 800px 自由拖动）</summary>
        public double DrawerWidth { get; set; } = 420;

        /// <summary>表格行高紧凑模式（true 为 28px 紧凑，false 为 36px 标准）</summary>
        public bool CompactGrid { get; set; } = false;
    }

    /// <summary>
    /// 读写到 %LOCALAPPDATA%\ITAssetManager\sidebar-{用户名}.json，按登录用户隔离，
    /// 不同账号各自维护收藏与折叠状态。
    /// </summary>
    public static class SidebarSettingsStore
    {
        private static readonly string SettingsDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ITAssetManager");

        private static string SettingsPath =>
            Path.Combine(SettingsDir, "sidebar-" + (string.IsNullOrWhiteSpace(CurrentUser.Username) ? "default" : CurrentUser.Username) + ".json");

        public static SidebarSettings Load()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return new SidebarSettings { CollapsedGroups = new List<string> { "Sys" } };
                return JsonSerializer.Deserialize<SidebarSettings>(File.ReadAllText(SettingsPath)) ?? new SidebarSettings();
            }
            catch
            {
                return new SidebarSettings();
            }
        }

        public static void Save(SidebarSettings settings)
        {
            try
            {
                if (!Directory.Exists(SettingsDir))
                {
                    Directory.CreateDirectory(SettingsDir);
                }
                File.WriteAllText(SettingsPath,
                    JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch
            {
                // 保存失败不影响主流程
            }
        }
    }
}
