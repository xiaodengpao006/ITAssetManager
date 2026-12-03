using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ITAssetManager;

namespace ITAssetManager.Wpf.Converters
{
    /// <summary>
    /// 将近 30 次心跳列表转换为 Polyline 的 PointCollection 平滑折线微图 (Sparkline)
    /// </summary>
    public class HeartbeatsToSparklineConverter : IValueConverter
    {
        public double Width { get; set; } = 64.0;
        public double Height { get; set; } = 18.0;

        private static readonly PointCollection EmptyPoints = CreateFrozenEmpty();

        private static PointCollection CreateFrozenEmpty()
        {
            var p = new PointCollection();
            p.Freeze();
            return p;
        }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not IEnumerable<HeartbeatTick> ticks) return EmptyPoints;

            var list = ticks.ToList();
            if (list.Count == 0) return EmptyPoints;

            var points = new PointCollection(list.Count);
            double w = Width;
            double h = Height;
            if (parameter is string paramStr && double.TryParse(paramStr, out double customW))
            {
                w = customW;
            }

            int n = list.Count;
            if (n == 1)
            {
                points.Add(new Point(0, h / 2));
                points.Add(new Point(w, h / 2));
                points.Freeze();
                return points;
            }

            int maxLat = 80;
            foreach (var t in list)
            {
                if (t.IsUp && t.LatencyMs > maxLat)
                {
                    maxLat = t.LatencyMs;
                }
            }

            double topY = 2.0;
            double bottomY = h - 2.0;
            double rangeY = bottomY - topY;

            for (int i = 0; i < n; i++)
            {
                double x = (double)i / (n - 1) * w;
                var t = list[i];
                double y;
                if (!t.IsUp)
                {
                    y = bottomY;
                }
                else
                {
                    double ratio = Math.Clamp((double)t.LatencyMs / maxLat, 0.0, 1.0);
                    y = bottomY - (ratio * rangeY);
                }
                points.Add(new Point(Math.Round(x, 1), Math.Round(y, 1)));
            }

            points.Freeze();
            return points;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
