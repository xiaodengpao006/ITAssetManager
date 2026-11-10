using System;

namespace ITAssetManager.Wpf.Utils
{
    /// <summary>
    /// 全局视图导航与图表下钻交互中枢
    /// </summary>
    public static class AppNavigation
    {
        /// <summary>下钻请求事件：(维度, 维度取值) 例如 ("部门", "研发部"), ("状态", "在用")</summary>
        public static event Action<string, string>? RequestDrillDown;

        public static void DrillDown(string dimension, string value)
        {
            RequestDrillDown?.Invoke(dimension, value);
        }
    }
}
