namespace ITAssetManager.Wpf.ViewModels
{
    /// <summary>
    /// 状态分布条的一段：名称 / 数量 / 占比（百分比 + 星号宽度，供 Grid ColumnDefinition 绑定）。
    /// </summary>
    public sealed record KpiSegment(string Name, double Value, double Total)
    {
        public double Percent => Total > 0 ? Value / Total * 100.0 : 0.0;

        /// <summary>如 "62.50*"，直接绑定到 ColumnDefinition.Width 实现按占比伸缩</summary>
        public string StarWidth => $"{Percent:F2}*";
    }

    /// <summary>抽屉字段（标签 + 值；空值显示为 “-”）</summary>
    public sealed record FieldItem
    {
        public FieldItem(string label, string? value)
        {
            Label = label;
            Value = string.IsNullOrWhiteSpace(value) ? "-" : value;
        }

        public string Label { get; init; }
        public string Value { get; init; }
    }

    /// <summary>变更履历条目（抽屉内最近记录预览）</summary>
    public class LogEntryInfo
    {
        public DateTime? Time { get; set; }
        public string Action { get; set; } = string.Empty;
        public string Operator { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
    }
}
