using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 硬件变更明细：列出该机器「台账历史值 vs 本次采集值」逐字段对比（内存/硬盘序列号/显卡/CPU/OS 等），
    /// 类似 Git diff 的旧值→新值视图；变更行旧值删除线、新值红色强调。资产防盗/盘点的事后诊断看板。
    /// </summary>
    public partial class HardwareDiffWindow : Window
    {
        private readonly MachineDiscoveryResult _result;
        private readonly AssetRepository _assetRepository = new();

        public HardwareDiffWindow(MachineDiscoveryResult result)
        {
            InitializeComponent();
            _result = result;
            Loaded += async (_, _) => await LoadAsync();
        }

        private async Task LoadAsync()
        {
            lblTitle.Text = $"硬件变更明细 — {_result.Host}";

            Asset? old;
            try
            {
                // 与采集比对（CompareWithLedgerAsync）同口径：序列号 → 主机名 优先匹配，未命中再按资产编号兜底
                old = await _assetRepository.GetAssetByHostKeyAsync(_result.HostName, _result.HostSN, _result.MacAddress)
                    ?? await _assetRepository.GetAssetBySwNoAsync(_result.SwNo);
            }
            catch (Exception ex)
            {
                SetVerdict("台账查询失败：" + ex.Message, "BrushSemanticWarningDim", "BrushSemanticWarning");
                lblCompare.Text = string.Empty;
                ShowEmpty("台账查询失败，请检查数据库连接后重试。");
                return;
            }

            if (old == null)
            {
                SetVerdict("未找到历史记录", "BrushSemanticWarningDim", "BrushSemanticWarning");
                lblCompare.Text = $"本次采集资产编号：{_result.SwNo}（首采入库将建立基线，之后采集即可自动比对）";
                ShowEmpty("台账中未找到该机器的历史记录（新资产，暂无基线可对比）。");
                return;
            }

            List<HardwareDiffRow> rows = new();
            AddRow(rows, "内存", old.RAM, _result.RAM);
            AddRow(rows, "内存插槽", old.MemorySlots, _result.MemorySlots);
            AddRow(rows, "内存类型", old.MemoryType, _result.MemoryType);
            AddRow(rows, "硬盘序列号", old.DiskSerials, _result.DiskSerials);
            AddRow(rows, "硬盘型号", old.DiskModel, _result.DiskModel);
            AddRow(rows, "显卡", old.VideoController, _result.VideoController);
            AddRow(rows, "CPU", old.Processor, _result.Processor);
            AddRow(rows, "操作系统", old.OS, _result.OS);
            AddRow(rows, "序列号", old.HostSN, _result.HostSN);
            AddRow(rows, "品牌", old.Brand, _result.Brand);
            AddRow(rows, "型号", old.Model, _result.Model);
            AddRow(rows, "硬盘", old.HardDisk, _result.HardDisk);
            AddRow(rows, "负责人", old.OwnerName, _result.OwnerName);

            lstDiff.ItemsSource = rows;
            lblEmpty.Visibility = Visibility.Collapsed;
            lblCompare.Text = $"台账资产：{old.SwNo}（{old.HostName}）｜ 本次采集：{_result.SwNo}";

            int changed = rows.Count(r => r.Changed);
            if (changed == 0)
            {
                SetVerdict("✓ 与台账一致，无字段变化", "BrushStatusInUseBg", "BrushStatusInUseFg");
            }
            else
            {
                SetVerdict(
                    _result.HasHardwareChange
                        ? _result.HardwareChange
                        : $"发现 {changed} 项差异（详见下表）",
                    "BrushSemanticDangerDim", "BrushSemanticDangerFg");
            }
        }

        private void SetVerdict(string text, string bgKey, string fgKey)
        {
            lblVerdict.Text = text;
            bdVerdict.Background = TryFindBrush(bgKey);
            lblVerdict.Foreground = TryFindBrush(fgKey);
        }

        private void ShowEmpty(string text)
        {
            lstDiff.Visibility = Visibility.Collapsed;
            lblEmpty.Text = text;
            lblEmpty.Visibility = Visibility.Visible;
        }

        private static void AddRow(List<HardwareDiffRow> rows, string field, string? oldValue, string? newValue)
        {
            bool changed = !string.Equals((oldValue ?? string.Empty).Trim(),
                (newValue ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);
            rows.Add(new HardwareDiffRow
            {
                Field = field,
                OldValue = oldValue ?? string.Empty,
                NewValue = newValue ?? string.Empty,
                Changed = changed
            });
        }

        private Brush TryFindBrush(string key)
            => TryFindResource(key) is Brush brush ? brush : Brushes.Gray;

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
    }

    /// <summary>硬件变更明细行：字段 + 台账历史值 vs 本次采集值 + 变更标记</summary>
    public class HardwareDiffRow
    {
        public string Field { get; set; } = string.Empty;
        public string OldValue { get; set; } = string.Empty;
        public string NewValue { get; set; } = string.Empty;
        public bool Changed { get; set; }

        /// <summary>差异类型：新增（空→值）/ 移除（值→空）/ 变更（值→值）/ 一致</summary>
        public string ResultText =>
            !Changed ? "一致"
            : string.IsNullOrWhiteSpace(OldValue) ? "新增"
            : string.IsNullOrWhiteSpace(NewValue) ? "移除"
            : "变更";
    }
}
