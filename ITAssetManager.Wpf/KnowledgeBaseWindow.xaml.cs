using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// IT 运维实战手册与故障知识库工作台（支持图文分步操作、截图直接粘贴、指令一键复制、模糊全文检索、工单沉淀）
    /// </summary>
    public partial class KnowledgeBaseWindow : Window
    {
        private readonly KnowledgeBaseRepository _kbRepository = new();

        private List<KnowledgeArticle> _articles = new();
        private KnowledgeArticle? _currentArticle;
        private string _selectedCategory = "全部";

        /// <summary>当前加载的全部工单记录（用于历史工单相似度匹配）</summary>
        private List<KnowledgeRecord> _allRecords = new();

        public KnowledgeBaseWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);

            if (!CurrentUser.IsAdmin)
            {
                miDelete.Visibility = Visibility.Collapsed;
                btnDeleteArticle.Visibility = Visibility.Collapsed;
            }
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadArticlesAsync();
            await SearchTicketsAsync("");
        }

        #region 模式切换
        private void RbMode_Changed(object sender, RoutedEventArgs e)
        {
            if (gridRunbooks == null || gridTickets == null) return;

            bool isRunbooks = rbModeRunbooks?.IsChecked == true;
            gridRunbooks.Visibility = isRunbooks ? Visibility.Visible : Visibility.Collapsed;
            gridTickets.Visibility = isRunbooks ? Visibility.Collapsed : Visibility.Visible;

            if (btnEditArticle != null)
            {
                btnEditArticle.Visibility = isRunbooks ? Visibility.Visible : Visibility.Collapsed;
            }
            if (btnDeleteArticle != null)
            {
                btnDeleteArticle.Visibility = (isRunbooks && CurrentUser.IsAdmin) ? Visibility.Visible : Visibility.Collapsed;
            }
        }
        #endregion

        #region 实战手册 (Runbooks / SOP) 业务逻辑
        private async Task LoadArticlesAsync()
        {
            try
            {
                string kw = txtArticleSearch?.Text?.Trim() ?? "";
                _articles = await _kbRepository.GetArticlesAsync(kw, _selectedCategory);
                lstArticles.ItemsSource = _articles;
                lblArticleCount.Text = $"共 {_articles.Count} 篇实战手册";

                if (_articles.Count > 0)
                {
                    // 若当前选中的文章依然在结果中，保持选中；否则选中第一条
                    int idx = _currentArticle != null ? _articles.FindIndex(a => a.ArticleId == _currentArticle.ArticleId) : 0;
                    lstArticles.SelectedIndex = Math.Max(0, idx);
                }
                else
                {
                    _currentArticle = null;
                    ShowEmptyArticleView(true);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("载入实战手册失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void LstArticles_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstArticles.SelectedItem is KnowledgeArticle article)
            {
                // 获取完整文章（含增加浏览计数与完整 Steps）
                var full = await _kbRepository.GetArticleByIdAsync(article.ArticleId);
                _currentArticle = full ?? article;
                BindArticleToDetailView(_currentArticle);
            }
            else
            {
                _currentArticle = null;
                ShowEmptyArticleView(true);
            }
        }

        private void BindArticleToDetailView(KnowledgeArticle art)
        {
            ShowEmptyArticleView(false);

            txtArtTitle.Text = art.Title;
            txtArtCategory.Text = art.Category;
            txtArtEnv.Text = string.IsNullOrWhiteSpace(art.TargetEnvironment) ? "通用环境" : art.TargetEnvironment;
            txtArtCode.Text = art.ArticleCode;
            txtArtAuthorAndTime.Text = $"编制人：{art.Author} · 更新：{art.FormattedDate} · 浏览 {art.ViewCount} 次";

            if (string.IsNullOrWhiteSpace(art.Summary))
            {
                bdrSummary.Visibility = Visibility.Collapsed;
            }
            else
            {
                bdrSummary.Visibility = Visibility.Visible;
                txtArtSummary.Text = art.Summary;
            }

            icSteps.ItemsSource = art.Steps;
            svArticleDetail.ScrollToTop();
        }

        private void ShowEmptyArticleView(bool isEmpty)
        {
            pnlEmptyArticle.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
            svArticleDetail.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
        }

        private void CatPill_Checked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag)
            {
                _selectedCategory = tag;
                _ = LoadArticlesAsync();
            }
        }

        private void BtnTag_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Content is string tagText)
            {
                txtArticleSearch.Text = tagText.Trim();
                _ = LoadArticlesAsync();
            }
        }

        private void TxtArticleSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                _ = LoadArticlesAsync();
            }
        }

        private void TxtArticleSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            // 防抖即时检索
            _ = LoadArticlesAsync();
        }

        private void BtnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            txtArticleSearch.Text = "";
            _ = LoadArticlesAsync();
        }

        private async void BtnNewArticle_Click(object sender, RoutedEventArgs e)
        {
            var win = new KnowledgeEditWindow();
            win.Owner = Window.GetWindow(this);
            if (win.ShowDialog() == true)
            {
                await LoadArticlesAsync();
            }
        }

        private async void BtnEditArticle_Click(object sender, RoutedEventArgs e)
        {
            if (_currentArticle == null)
            {
                MessageBox.Show("请先在左侧选择一篇需要编辑的实战手册！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var win = new KnowledgeEditWindow(_currentArticle);
            win.Owner = Window.GetWindow(this);
            if (win.ShowDialog() == true)
            {
                await LoadArticlesAsync();
            }
        }

        private async void BtnDeleteArticle_Click(object sender, RoutedEventArgs e)
        {
            if (_currentArticle == null)
            {
                MessageBox.Show("请先在左侧选择需要删除的手册！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var res = MessageBox.Show(
                $"确定要永久删除实战手册【{_currentArticle.Title}】及其全部步骤与截图吗？",
                "删除确认", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (res != MessageBoxResult.Yes) return;

            try
            {
                bool ok = await _kbRepository.DeleteArticleAsync(_currentArticle.ArticleId);
                if (ok)
                {
                    MessageBox.Show("实战手册已安全删除！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadArticlesAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("删除失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCopyStepCommand_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string cmd && !string.IsNullOrWhiteSpace(cmd))
            {
                try
                {
                    Clipboard.SetText(cmd);
                    MessageBox.Show($"指令已成功复制到剪贴板！\n\n{cmd}", "复制指令",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("复制失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void StepImage_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is Image img && img.Tag is string base64 && !string.IsNullOrWhiteSpace(base64))
            {
                img.Source = KnowledgeImageHelper.LoadBitmapFromBase64(base64);
            }
        }

        private void BtnViewStepImage_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string base64 && !string.IsNullOrWhiteSpace(base64))
            {
                var viewer = new KnowledgeImageViewerWindow(base64, $"【实战步骤截图】{_currentArticle?.Title ?? "手册查看"}");
                viewer.Owner = Window.GetWindow(this);
                viewer.ShowDialog();
            }
        }
        #endregion

        #region 历史故障工单 (Troubleshooting Tickets) 业务逻辑
        private async Task SearchTicketsAsync(string keyword)
        {
            try
            {
                DataTable dt = await _kbRepository.GetKnowledgeAsync(keyword);
                List<KnowledgeRecord> list = new();
                foreach (DataRow row in dt.Rows)
                {
                    list.Add(new KnowledgeRecord
                    {
                        TicketId = row["工单号"]?.ToString() ?? "",
                        RepairDate = row["维修日期"]?.ToString() ?? "",
                        Category = row["分类"]?.ToString() ?? "",
                        SwNo = row["关联资产"]?.ToString() ?? "",
                        Requester = row["报修人"]?.ToString() ?? "",
                        Symptom = row["故障现象"]?.ToString() ?? "",
                        Solution = row["解决方案"]?.ToString() ?? "",
                        Keywords = row["关键字标签"]?.ToString() ?? "",
                        Status = row["状态"]?.ToString() ?? "",
                        Handler = row["处理人"]?.ToString() ?? ""
                    });
                }

                _allRecords = list;
                dgvKnowledge.ItemsSource = list;
                lblStatus.Text = $"共 {list.Count} 条记录";
                ClearDetail();
                lstRecommend.ItemsSource = null;
            }
            catch (Exception ex)
            {
                MessageBox.Show("工单查询失败：" + ex.Message, "报错",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DgvKnowledge_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgvKnowledge.SelectedItem is KnowledgeRecord rec)
            {
                txtDetailSymptom.Text = rec.Symptom;
                txtDetailSolution.Text = rec.Solution;
                ShowSimilarRecommendations(rec);
            }
            else
            {
                ClearDetail();
                lstRecommend.ItemsSource = null;
            }
        }

        private void ShowSimilarRecommendations(KnowledgeRecord current)
        {
            List<string> results = new();

            foreach (KnowledgeRecord other in _allRecords)
            {
                if (other.TicketId == current.TicketId) continue;

                double s1 = Utils.TextSimilarity.BigramSimilarity(current.Symptom, other.Symptom) * 0.6;
                double s2 = Utils.TextSimilarity.BigramSimilarity(current.Symptom, other.Solution) * 0.2;
                double s3 = Utils.TextSimilarity.BigramSimilarity(current.Solution, other.Solution) * 0.2;
                double score = s1 + s2 + s3;

                if (score >= 0.12)
                {
                    string solutionExcerpt = other.Solution.Length > 40
                        ? other.Solution.Substring(0, 40) + "…"
                        : other.Solution;
                    results.Add($"【工单 {other.TicketId}】相似度 {score * 100:0}% | {other.Category} | 方案：{solutionExcerpt}");
                }
            }

            results.Sort((a, b) =>
            {
                double sa = ExtractScore(a);
                double sb = ExtractScore(b);
                return sb.CompareTo(sa);
            });

            lstRecommend.ItemsSource = results.Count > 0
                ? results.Take(3).ToList()
                : new List<string> { "暂无可参考的相似历史工单，可点击上方「登记报修」新建工单。" };
        }

        private static double ExtractScore(string line)
        {
            const string marker = "相似度 ";
            int idx = line.IndexOf(marker, StringComparison.Ordinal);
            if (idx < 0) return 0;
            string numPart = new string(line.Substring(idx + marker.Length).TakeWhile(char.IsDigit).ToArray());
            return double.TryParse(numPart, out double v) ? v : 0;
        }

        private void ClearDetail()
        {
            txtDetailSymptom.Text = "";
            txtDetailSolution.Text = "";
        }

        private async void BtnSearch_Click(object sender, RoutedEventArgs e)
        {
            await SearchTicketsAsync(txtSearchKey.Text.Trim());
        }

        private async void TxtSearchKey_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await SearchTicketsAsync(txtSearchKey.Text.Trim());
            }
        }

        private async void BtnAddWorkOrder_Click(object sender, RoutedEventArgs e)
        {
            WorkOrderWindow orderWin = new WorkOrderWindow();
            if (orderWin.ShowDialogCentered() == true)
            {
                await SearchTicketsAsync(txtSearchKey.Text.Trim());
            }
        }

        private async void BtnConvertToSop_Click(object sender, RoutedEventArgs e)
        {
            if (dgvKnowledge.SelectedItem is not KnowledgeRecord rec)
            {
                MessageBox.Show("请先在工单表格中选中一条已排查处置的工单！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 将工单数据预填为新实战手册草稿
            string titleExcerpt = rec.Symptom.Length > 25 ? rec.Symptom.Substring(0, 25) + "…" : rec.Symptom;
            var draftArticle = new KnowledgeArticle
            {
                Title = $"【排障指南】{titleExcerpt}",
                Category = string.IsNullOrWhiteSpace(rec.Category) ? "疑难排错" : rec.Category,
                Keywords = rec.Keywords,
                Summary = $"来源于现场排修工单 #{rec.TicketId} (报修人: {rec.Requester}, 设备: {rec.SwNo})。\n故障现象：{rec.Symptom}",
                TargetEnvironment = "现场终端",
                Steps = new List<KnowledgeStepItem>
                {
                    new KnowledgeStepItem
                    {
                        StepNo = 1,
                        Title = "步骤 1：排查故障原因并执行处置方案",
                        Description = string.IsNullOrWhiteSpace(rec.Solution) ? "请详细补充排错过程与操作细节。" : rec.Solution
                    }
                }
            };

            var editWin = new KnowledgeEditWindow(draftArticle);
            editWin.Owner = Window.GetWindow(this);
            if (editWin.ShowDialog() == true)
            {
                rbModeRunbooks.IsChecked = true;
                await LoadArticlesAsync();
            }
        }

        private async void MiDelete_Click(object sender, RoutedEventArgs e)
        {
            if (dgvKnowledge.SelectedItem is not KnowledgeRecord rec)
            {
                MessageBox.Show("请先选中一条记录！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            MessageBoxResult result = MessageBox.Show(
                $"确定要删除工单号【{rec.TicketId}】的维修记录吗？\n现象：{rec.Symptom}",
                "删除确认", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return;

            try
            {
                bool success = await _kbRepository.DeleteKnowledgeAsync(rec.TicketId);
                if (success)
                {
                    MessageBox.Show("记录删除成功！", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    await SearchTicketsAsync(txtSearchKey.Text.Trim());
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("删除失败：" + ex.Message, "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        #endregion
    }

    /// <summary>历史工单记录行模型</summary>
    public class KnowledgeRecord
    {
        public string TicketId { get; set; } = "";
        public string RepairDate { get; set; } = "";
        public string Category { get; set; } = "";
        public string SwNo { get; set; } = "";
        public string Requester { get; set; } = "";
        public string Symptom { get; set; } = "";
        public string Solution { get; set; } = "";
        public string Keywords { get; set; } = "";
        public string Status { get; set; } = "";
        public string Handler { get; set; } = "";
    }
}
