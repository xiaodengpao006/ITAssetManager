using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 实战手册版本修订历史与回滚
    /// </summary>
    public partial class KnowledgeHistoryWindow : Window
    {
        private readonly KnowledgeBaseRepository _repository = new();
        private readonly int _articleId;
        private readonly string _currentTitle;
        private List<KnowledgeRevisionItem> _revisions = new();
        private KnowledgeRevisionItem? _selectedRevision;

        public bool WasRolledBack { get; private set; } = false;

        public KnowledgeHistoryWindow() : this(0, "示例手册")
        {
        }

        public KnowledgeHistoryWindow(int articleId, string currentTitle)
        {
            InitializeComponent();
            _articleId = articleId;
            _currentTitle = currentTitle;

            lblArticleTitle.Text = $"手册：{_currentTitle}";
            Loaded += KnowledgeHistoryWindow_Loaded;
        }

        private async void KnowledgeHistoryWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadRevisionsAsync();
        }

        private async Task LoadRevisionsAsync()
        {
            try
            {
                _revisions = await _repository.GetRevisionsAsync(_articleId);
                lblRevisionCount.Text = $"共 {_revisions.Count} 个修订版本";
                lstRevisions.ItemsSource = _revisions;

                if (_revisions.Count > 0)
                {
                    lstRevisions.SelectedIndex = 0;
                }
                else
                {
                    txtRevSelectedTitle.Text = "当前手册暂无更早的历史修订版本记录";
                    txtRevMeta.Text = "";
                    txtRevSummary.Text = "每次在实战手册中点击「保存手册」或回滚时，系统均会自动捕获并记录历史快照。";
                    icRevSteps.ItemsSource = null;
                    btnRollback.IsEnabled = false;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("获取版本历史记录失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LstRevisions_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstRevisions.SelectedItem is KnowledgeRevisionItem rev)
            {
                _selectedRevision = rev;
                btnRollback.IsEnabled = true;

                txtRevSelectedTitle.Text = rev.Title;
                txtRevMeta.Text = $"修订编号：#{rev.RevisionNo} · 修订人：{rev.ModifiedBy} · 归档时间：{rev.FormattedDate} · 包含步骤：{rev.StepCount} 步";
                txtRevSummary.Text = string.IsNullOrWhiteSpace(rev.ChangeSummary) ? "（系统自动归档快照）" : rev.ChangeSummary;

                try
                {
                    var steps = JsonSerializer.Deserialize<List<KnowledgeStepItem>>(rev.StepsJson) ?? new List<KnowledgeStepItem>();
                    icRevSteps.ItemsSource = steps;
                }
                catch
                {
                    icRevSteps.ItemsSource = null;
                }
            }
            else
            {
                _selectedRevision = null;
                btnRollback.IsEnabled = false;
            }
        }

        private async void BtnRollback_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedRevision == null) return;

            var confirm = MessageBox.Show(
                $"确定要将手册【{_currentTitle}】回滚恢复至版本 #{_selectedRevision.RevisionNo} 吗？\n\n回滚前系统将自动把当前工作副本记录为最新审计备份，保障数据零丢失。",
                "版本回滚确认",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                string operatorName = CurrentUser.RealName ?? "系统管理员";
                bool ok = await _repository.RollbackToRevisionAsync(_articleId, _selectedRevision.RevisionId, operatorName);
                if (ok)
                {
                    MessageBox.Show($"🎉 已成功回滚至版本 #{_selectedRevision.RevisionNo}！", "回滚成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    WasRolledBack = true;
                    DialogResult = true;
                    Close();
                }
                else
                {
                    MessageBox.Show("回滚失败：未能找到目标快照记录。", "错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("回滚操作失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
