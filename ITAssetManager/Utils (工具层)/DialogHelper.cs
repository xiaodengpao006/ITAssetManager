using System;
using System.IO;
using System.Windows.Forms;

namespace ITAssetManager
{
    /// <summary>
    /// 文件对话框（打开/保存）辅助：记住用户最后一次使用的目录，
    /// 避免每次打开都跳回程序所在盘（D 盘）。
    /// </summary>
    public static class DialogHelper
    {
        private static readonly string SettingsDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ITAssetManager");

        private static readonly string LastDirPath = Path.Combine(SettingsDir, "lastdir.txt");

        /// <summary>
        /// 读取上次使用的目录；不存在时返回桌面，避免对话框跳回程序所在盘。
        /// </summary>
        public static string GetLastDirectory()
        {
            try
            {
                if (File.Exists(LastDirPath))
                {
                    string dir = File.ReadAllText(LastDirPath).Trim();
                    if (Directory.Exists(dir)) return dir;
                }
            }
            catch
            {
                // 读取失败时走兜底路径
            }

            return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }

        /// <summary>
        /// 打开文件对话框前调用：把初始目录设为上次使用的目录。
        /// </summary>
        public static void PrepareOpen(FileDialog dialog)
        {
            dialog.InitialDirectory = GetLastDirectory();
        }

        /// <summary>
        /// 保存文件对话框前调用：把初始目录设为上次使用的目录。
        /// </summary>
        public static void PrepareSave(FileDialog dialog)
        {
            dialog.InitialDirectory = GetLastDirectory();
        }

        /// <summary>
        /// 对话框返回 OK 后调用：记住用户本次选择的目录，供下次打开。
        /// </summary>
        public static void Remember(FileDialog dialog)
        {
            try
            {
                if (string.IsNullOrEmpty(dialog.FileName)) return;

                string? dir = Path.GetDirectoryName(dialog.FileName);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

                if (!Directory.Exists(SettingsDir))
                {
                    Directory.CreateDirectory(SettingsDir);
                }

                File.WriteAllText(LastDirPath, dir);
            }
            catch
            {
                // 记住目录失败不应影响主流程
            }
        }
    }
}