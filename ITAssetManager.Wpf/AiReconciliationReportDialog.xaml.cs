using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// CMDB AI 智能对账决策与全网资产研判报告交互逻辑
    /// </summary>
    public partial class AiReconciliationReportDialog : Window
    {
        private readonly List<MachineDiscoveryResult> _targets;
        public string ActionRequested { get; private set; } = string.Empty;

        public AiReconciliationReportDialog() : this(new List<MachineDiscoveryResult>(), 0, 0, 0, 0)
        {
        }

        public AiReconciliationReportDialog(List<MachineDiscoveryResult> targets, int consistent, int merged, int drift, int shadow)
        {
            InitializeComponent();
            _targets = targets ?? new List<MachineDiscoveryResult>();

            TxtConsistent.Text = consistent.ToString();
            TxtMerged.Text = merged.ToString();
            TxtDrift.Text = drift.ToString();
            TxtShadow.Text = shadow.ToString();

            // 生成 AI 智能研判综述
            var sb = new StringBuilder();
            sb.Append($"【AI 研判结论】：全网对账引擎已完成对 {_targets.Count} 台在线终端的指纹交叉比对。");
            if (consistent > 0)
            {
                sb.Append($"其中 {consistent} 台与台账基线完全相符，运行正常；");
            }
            if (merged > 0)
            {
                sb.Append($"检测到 {merged} 台发生 IP/网段漫游漂移，已通过 BIOS 序列号/UUID 完成物理实体的安全归并；");
            }
            if (drift > 0)
            {
                sb.Append($"⚠️ 发现 {drift} 台存在硬件异常漂移（如独立显卡缺失、内存缩水等），系统已阻断常规批量入库，必须走【减配审计复核】；");
            }
            if (shadow > 0)
            {
                sb.Append($"识别出 {shadow} 台全网影子资产（未入库纳管），建议批量入库并下发端点基线策略；");
            }

            TxtAiSummary.Text = sb.ToString();

            // 若无硬件漂移，隐藏减配审计按钮
            if (drift == 0)
            {
                BtnAuditDowngrades.Visibility = Visibility.Collapsed;
            }

            DgvResults.ItemsSource = _targets;
        }

        private void BtnAuditDowngrades_Click(object sender, RoutedEventArgs e)
        {
            ActionRequested = "audit";
            DialogResult = true;
            Close();
        }

        private void BtnConfirmImport_Click(object sender, RoutedEventArgs e)
        {
            ActionRequested = "import";
            DialogResult = true;
            Close();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            ActionRequested = string.Empty;
            DialogResult = false;
            Close();
        }
    }
}
