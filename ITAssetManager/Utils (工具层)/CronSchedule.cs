using System;
using System.Collections.Generic;
using System.Linq;

namespace ITAssetManager
{
    /// <summary>
    /// 轻量级 Cron 表达式解析器（支持标准 5 段：分 时 日 月 周），无外部 NuGet 依赖。
    /// 用于服务端无头巡检的“下一次触发时间”计算，满足“深夜/业务低峰期按 Cron 自动巡检”的运维诉求。
    ///
    /// 支持的语法：
    ///   *        每单位
    ///   5        固定值
    ///   1,2,3    枚举
    ///   1-5      范围
    ///   */10     步长（从最小值起）
    /// 例："0 2 * * *"（每天 02:00）、"*/15 * * * *"（每 15 分钟）、"0 3 * * 1"（每周一 03:00）。
    /// </summary>
    public sealed class CronSchedule
    {
        private readonly HashSet<int> _minutes = new();
        private readonly HashSet<int> _hours = new();
        private readonly HashSet<int> _daysOfMonth = new();
        private readonly HashSet<int> _months = new();
        private readonly HashSet<int> _daysOfWeek = new();

        public string Expression { get; }

        private CronSchedule(string expression)
        {
            Expression = expression;
        }

        /// <summary>解析 Cron 表达式；格式非法时抛出 ArgumentException。</summary>
        public static CronSchedule Parse(string expression)
        {
            if (string.IsNullOrWhiteSpace(expression))
                throw new ArgumentException("Cron 表达式不能为空", nameof(expression));

            var parts = expression.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 5)
                throw new ArgumentException("Cron 表达式必须为 5 段（分 时 日 月 周）", nameof(expression));

            var cron = new CronSchedule(expression);
            ParseField(parts[0], cron._minutes, 0, 59);
            ParseField(parts[1], cron._hours, 0, 23);
            ParseField(parts[2], cron._daysOfMonth, 1, 31);
            ParseField(parts[3], cron._months, 1, 12);
            // 周：0 和 7 都表示周日，统一规范为 0
            ParseField(parts[4], cron._daysOfWeek, 0, 7);
            if (cron._daysOfWeek.Remove(7)) cron._daysOfWeek.Add(0);
            return cron;
        }

        private static void ParseField(string field, HashSet<int> target, int min, int max)
        {
            foreach (var segment in field.Split(','))
            {
                string seg = segment.Trim();
                if (seg.Length == 0) throw new ArgumentException("Cron 字段含空段");

                int step = 1;
                string body = seg;
                int slash = seg.IndexOf('/');
                if (slash >= 0)
                {
                    body = seg[..slash];
                    if (!int.TryParse(seg[(slash + 1)..], out step) || step <= 0)
                        throw new ArgumentException($"Cron 步长非法: {seg}");
                }

                int from, to;
                if (body == "*")
                {
                    from = min;
                    to = max;
                }
                else if (body.Contains('-'))
                {
                    var range = body.Split('-');
                    if (range.Length != 2 || !int.TryParse(range[0], out from) || !int.TryParse(range[1], out to))
                        throw new ArgumentException($"Cron 范围非法: {seg}");
                }
                else
                {
                    if (!int.TryParse(body, out from))
                        throw new ArgumentException($"Cron 数值非法: {seg}");
                    to = step > 1 ? max : from;
                }

                if (from < min || to > max || from > to)
                    throw new ArgumentException($"Cron 数值越界: {seg}");

                for (int v = from; v <= to; v += step)
                    target.Add(v);
            }
        }

        /// <summary>
        /// 计算从 from 时刻之后（不含 from）的下一次触发时间。
        /// 逐分钟推进，最多回溯 4 年，覆盖"每年 2 月 29 日"等罕见场景。
        /// </summary>
        public DateTime GetNextOccurrence(DateTime from)
        {
            var cursor = new DateTime(from.Year, from.Month, from.Day, from.Hour, from.Minute, 0, from.Kind)
                .AddMinutes(1);
            var limit = cursor.AddYears(4);
            while (cursor <= limit)
            {
                if (_months.Contains(cursor.Month) &&
                    _daysOfMonth.Contains(cursor.Day) &&
                    _daysOfWeek.Contains((int)cursor.DayOfWeek) &&
                    _hours.Contains(cursor.Hour) &&
                    _minutes.Contains(cursor.Minute))
                    return cursor;
                cursor = cursor.AddMinutes(1);
            }
            throw new InvalidOperationException("无法在 4 年内找到匹配的 Cron 触发时间");
        }

        public override string ToString() => Expression;
    }
}
