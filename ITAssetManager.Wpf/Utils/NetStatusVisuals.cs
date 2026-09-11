using System.Windows;
using System.Windows.Media;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 网络状态显示助手（列表 / 详情共用，单点维护）：
    /// NULL 统一按“未知”展示；色点与主题语义色对齐（绿=在线 红=离线 橙=异常 蓝=维护中 灰=未知）。
    /// </summary>
    public static class NetStatusVisuals
    {
        public static string Display(string? status)
            => string.IsNullOrEmpty(status) ? NetStatus.Unknown : status;

        public static Brush ResolveBrush(string? status)
        {
            string key = Display(status) switch
            {
                NetStatus.Online => "AccentBrush",
                NetStatus.Offline => "BrushSemanticDanger",
                NetStatus.Abnormal => "BrushSemanticWarning",
                NetStatus.Maintenance => "BrushSemanticIdle",
                _ => "BrushSemanticRetired"
            };
            return Application.Current.TryFindResource(key) as Brush ?? Brushes.Gray;
        }
    }
}
