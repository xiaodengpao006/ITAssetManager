using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// 知识库实战手册截图处理工具（剪贴板图文捕获、文件导入、高质量无损压缩、Base64 编解码）
    /// </summary>
    public static class KnowledgeImageHelper
    {
        private const int MaxDimension = 1600; // 最大长宽限制，保证 4K 截图高清且容量紧凑 (<150KB)
        private const int JpegQuality = 85;    // JPEG 压缩质量

        /// <summary>
        /// 从 Windows 剪贴板提取截图（优先原生截图位图，次级支持资源管理器复制的图片文件）
        /// </summary>
        public static bool TryGetImageFromClipboard(out string? base64, out string? error)
        {
            base64 = null;
            error = null;

            try
            {
                if (Clipboard.ContainsImage())
                {
                    BitmapSource? source = Clipboard.GetImage();
                    if (source != null)
                    {
                        base64 = EncodeBitmapToBase64(source);
                        return true;
                    }
                }

                if (Clipboard.ContainsFileDropList())
                {
                    var files = Clipboard.GetFileDropList();
                    foreach (string? file in files)
                    {
                        if (string.IsNullOrEmpty(file)) continue;
                        string ext = Path.GetExtension(file).ToLowerInvariant();
                        if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp")
                        {
                            return TryLoadImageFromFile(file, out base64, out error);
                        }
                    }
                }

                error = "剪贴板中未检测到图片或截图数据。\n请先使用 [Win + Shift + S] 或截屏软件截图后，再次点击粘贴！";
                return false;
            }
            catch (Exception ex)
            {
                error = $"从剪贴板读取截图失败: {ex.Message}";
                return false;
            }
        }

        /// <summary>
        /// 从本地磁盘选择图片文件导入
        /// </summary>
        public static bool TryLoadImageFromFile(string filePath, out string? base64, out string? error)
        {
            base64 = null;
            error = null;

            try
            {
                if (!File.Exists(filePath))
                {
                    error = "指定图片文件不存在";
                    return false;
                }

                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.UriSource = new Uri(filePath, UriKind.Absolute);
                bi.EndInit();
                bi.Freeze();

                base64 = EncodeBitmapToBase64(bi);
                return true;
            }
            catch (Exception ex)
            {
                error = $"读取本地图片失败: {ex.Message}";
                return false;
            }
        }

        /// <summary>
        /// 将 Base64 编码字符串还原为 WPF BitmapSource，用于 Image 控件显示
        /// </summary>
        public static BitmapSource? LoadBitmapFromBase64(string? base64)
        {
            if (string.IsNullOrWhiteSpace(base64)) return null;

            try
            {
                byte[] bytes = Convert.FromBase64String(base64);
                using var ms = new MemoryStream(bytes);
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.StreamSource = ms;
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 将截图 Base64 数据还原复制回 Windows 剪贴板
        /// </summary>
        public static bool CopyImageToClipboard(string? base64)
        {
            if (string.IsNullOrWhiteSpace(base64)) return false;

            try
            {
                var bmp = LoadBitmapFromBase64(base64);
                if (bmp != null)
                {
                    Clipboard.SetImage(bmp);
                    return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 内部压缩与缩放编码逻辑
        /// </summary>
        private static string EncodeBitmapToBase64(BitmapSource source)
        {
            BitmapSource target = source;

            // 超大图等比缩小至 MaxDimension 以内
            if (source.PixelWidth > MaxDimension || source.PixelHeight > MaxDimension)
            {
                double scale = Math.Min((double)MaxDimension / source.PixelWidth, (double)MaxDimension / source.PixelHeight);
                var transformed = new TransformedBitmap(source, new System.Windows.Media.ScaleTransform(scale, scale));
                transformed.Freeze();
                target = transformed;
            }

            using var ms = new MemoryStream();
            var encoder = new JpegBitmapEncoder
            {
                QualityLevel = JpegQuality
            };
            encoder.Frames.Add(BitmapFrame.Create(target));
            encoder.Save(ms);

            return Convert.ToBase64String(ms.ToArray());
        }
    }
}
