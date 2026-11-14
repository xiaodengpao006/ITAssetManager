using CommunityToolkit.Mvvm.ComponentModel;

namespace ITAssetManager.Wpf.ViewModels
{
    /// <summary>
    /// 终端台账快捷切片预设项模型（支持图标、名称、计数值与高亮色彩）
    /// </summary>
    public class TopicFilterItem : ObservableObject
    {
        public string Key { get; init; } = "all";
        public string Name { get; init; } = "";
        public string Icon { get; init; } = "";
        public string ToolTip { get; init; } = "";
        public string AccentColor { get; init; } = "#0F172A";

        private int _count;
        public int Count
        {
            get => _count;
            set
            {
                if (SetProperty(ref _count, value))
                {
                    OnPropertyChanged(nameof(DisplayName));
                    OnPropertyChanged(nameof(HasCount));
                }
            }
        }

        public bool HasCount => Count > 0 && Key != "all";

        public string DisplayName => Count > 0 && Key != "all" ? $"{Icon} {Name} ({Count})" : $"{Icon} {Name}".Trim();

        public override string ToString() => DisplayName;
    }
}
