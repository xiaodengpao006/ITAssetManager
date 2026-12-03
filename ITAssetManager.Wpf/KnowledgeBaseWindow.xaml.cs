using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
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
        private System.Threading.CancellationTokenSource? _searchDebounceCts;
        private int _detailLoadVersion;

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
            ApplyRolePermissions();
            try
            {
                await LoadArticlesAsync();
                await SearchTicketsAsync("");
            }
            catch (Exception ex)
            {
                AppLogger.Error("KnowledgeBaseWindow.Window_Loaded", ex);
                MessageBox.Show("知识库加载失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ApplyRolePermissions()
        {
            bool canEdit = CurrentUser.CanEditAssets;
            bool isAdmin = CurrentUser.IsAdmin;
            if (btnNewArticle != null) btnNewArticle.IsEnabled = canEdit;
            if (btnEditArticle != null) btnEditArticle.IsEnabled = canEdit;
            if (btnAddWorkOrder != null) btnAddWorkOrder.IsEnabled = canEdit;
            if (btnAddNote != null) btnAddNote.IsEnabled = canEdit;
            if (btnConvertToSop != null) btnConvertToSop.IsEnabled = canEdit;
            if (btnDeleteArticle != null) btnDeleteArticle.IsEnabled = isAdmin;
        }

        #region 模式切换
        private void RbMode_Changed(object sender, RoutedEventArgs e)
        {
            if (gridRunbooks == null || gridTickets == null) return;

            bool isRunbooks = rbModeRunbooks?.IsChecked == true;
            gridRunbooks.Visibility = isRunbooks ? Visibility.Visible : Visibility.Collapsed;
            gridTickets.Visibility = isRunbooks ? Visibility.Collapsed : Visibility.Visible;

            if (btnEditArticle != null) btnEditArticle.Visibility = isRunbooks ? Visibility.Visible : Visibility.Collapsed;
            if (btnExportArticle != null) btnExportArticle.Visibility = isRunbooks ? Visibility.Visible : Visibility.Collapsed;
            if (btnPrintArticle != null) btnPrintArticle.Visibility = isRunbooks ? Visibility.Visible : Visibility.Collapsed;
            if (btnArticleHistory != null) btnArticleHistory.Visibility = isRunbooks ? Visibility.Visible : Visibility.Collapsed;
            if (btnDeleteArticle != null)
            {
                btnDeleteArticle.Visibility = (isRunbooks && CurrentUser.IsAdmin) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        /// <summary>
        /// 支持鼠标侧键与导航后退：若在历史工单视图，返回实战手册列表
        /// </summary>
        public bool HandleInternalBack()
        {
            if (rbModeTickets?.IsChecked == true)
            {
                if (rbModeRunbooks != null) rbModeRunbooks.IsChecked = true;
                return true;
            }
            return false;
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
            int version = ++_detailLoadVersion;
            try
            {
                if (lstArticles.SelectedItem is KnowledgeArticle article)
                {
                    // 获取完整文章（含增加浏览计数与完整 Steps），带版本号防乱序覆写
                    var full = await _kbRepository.GetArticleByIdAsync(article.ArticleId);
                    if (version != _detailLoadVersion) return;
                    _currentArticle = full ?? article;
                    BindArticleToDetailView(_currentArticle);
                }
                else
                {
                    _currentArticle = null;
                    ShowEmptyArticleView(true);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("KnowledgeBaseWindow.LstArticles_SelectionChanged", ex);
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

            // 绑定附件与离线脚本包
            icAttachments.ItemsSource = art.Attachments;
            lblAttachmentCount.Text = $"（共 {art.Attachments.Count} 个附件）";
            txtEmptyAttachmentsNotice.Visibility = art.HasAttachments ? Visibility.Collapsed : Visibility.Visible;

            // 绑定一线实战踩坑笔记
            icNotes.ItemsSource = art.Notes;
            lblNoteCount.Text = $"（共 {art.Notes.Count} 条实战经验）";
            txtEmptyNotesNotice.Visibility = art.HasNotes ? Visibility.Collapsed : Visibility.Visible;
            txtNewNoteText.Text = "";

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

        private async void TxtArticleSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            // 真正 300ms 异步防抖，避免每次击键并发触发全表 SQL 查询
            _searchDebounceCts?.Cancel();
            _searchDebounceCts?.Dispose();
            var cts = new System.Threading.CancellationTokenSource();
            _searchDebounceCts = cts;
            try
            {
                await Task.Delay(300, cts.Token);
                if (!cts.IsCancellationRequested)
                {
                    await LoadArticlesAsync();
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                AppLogger.Warn("KnowledgeBaseWindow.TxtArticleSearch_TextChanged", ex);
            }
        }

        private void BtnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            txtArticleSearch.Text = "";
            _ = LoadArticlesAsync();
        }

        private async void BtnNewArticle_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前只读账号不可新建实战手册。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                var win = new KnowledgeEditWindow();
                if (win.ShowDialogCentered() == true)
                {
                    await LoadArticlesAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("KnowledgeBaseWindow.BtnNewArticle_Click", ex);
                MessageBox.Show("新建实战手册失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnEditArticle_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前只读账号不可编辑实战手册。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (_currentArticle == null)
            {
                MessageBox.Show("请先在左侧选择一篇需要编辑的实战手册！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var win = new KnowledgeEditWindow(_currentArticle);
                if (win.ShowDialogCentered() == true)
                {
                    await LoadArticlesAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("KnowledgeBaseWindow.BtnEditArticle_Click", ex);
                MessageBox.Show("编辑实战手册失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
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

        private void BtnExecuteStepCommand_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string cmd && !string.IsNullOrWhiteSpace(cmd))
            {
                // 安全加固：禁止自动提权（Verb="runas"）直接执行数据库任意文本，防存储型 UAC 提权 RCE。
                // 改为安全复制到剪贴板并由运维人员在手动核验后粘贴至终端执行。
                try
                {
                    Clipboard.SetText(cmd);
                    MessageBox.Show(
                        $"出于安全防护策略，系统已禁止自动提权执行知识库指令。\n\n以下指令已安全复制到剪贴板，请人工核对无误后手动粘贴至终端执行：\n\n{cmd}",
                        "安全提示（指令已复制）",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"复制指令失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void BtnDownloadAttachment_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int attachmentId && attachmentId > 0)
            {
                try
                {
                    var result = await _kbRepository.GetAttachmentDataAsync(attachmentId);
                    if (result == null)
                    {
                        MessageBox.Show("未找到目标附件数据！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    var sfd = new Microsoft.Win32.SaveFileDialog
                    {
                        FileName = result.Value.FileName,
                        Filter = "所有文件 (*.*)|*.*",
                        Title = "保存离线附件至本地磁盘"
                    };

                    if (sfd.ShowDialog() == true)
                    {
                        await System.IO.File.WriteAllBytesAsync(sfd.FileName, result.Value.Data);
                        MessageBox.Show($"附件已成功保存至：\n{sfd.FileName}", "下载完成", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"下载保存附件失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void BtnAddNote_Click(object sender, RoutedEventArgs e)
        {
            if (_currentArticle == null) return;

            string text = txtNewNoteText.Text.Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                MessageBox.Show("请输入笔记内容后再进行追加！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                txtNewNoteText.Focus();
                return;
            }

            try
            {
                string author = CurrentUser.RealName ?? "一线运维";
                await _kbRepository.AddNoteAsync(_currentArticle.ArticleId, author, text);
                txtNewNoteText.Text = "";

                // 重新拉取最新笔记
                var notes = await _kbRepository.GetNotesAsync(_currentArticle.ArticleId);
                _currentArticle.Notes = notes;
                icNotes.ItemsSource = notes;
                lblNoteCount.Text = $"（共 {notes.Count} 条实战经验）";
                txtEmptyNotesNotice.Visibility = notes.Count > 0 ? Visibility.Collapsed : Visibility.Visible;

                MessageBox.Show("现场实战踩坑笔记已成功追加！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"追加笔记失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnArticleHistory_Click(object sender, RoutedEventArgs e)
        {
            if (_currentArticle == null)
            {
                MessageBox.Show("请先在左侧选择需要查看历史版本的手册！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var win = new KnowledgeHistoryWindow(_currentArticle.ArticleId, _currentArticle.Title);
                if (win.ShowDialogCentered() == true && win.WasRolledBack)
                {
                    await LoadArticlesAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("KnowledgeBaseWindow.BtnArticleHistory_Click", ex);
                MessageBox.Show("查看版本历史失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnExportDocument_Click(object sender, RoutedEventArgs e)
        {
            if (_currentArticle == null)
            {
                MessageBox.Show("请先在左侧选择需要导出的手册！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                FileName = $"{_currentArticle.ArticleCode}_{_currentArticle.Title}",
                Filter = "Markdown 文档 (*.md)|*.md|离线 HTML 文档 (*.html)|*.html",
                Title = "导出 IT 运维实战手册"
            };

            if (sfd.ShowDialog() != true) return;

            try
            {
                string ext = System.IO.Path.GetExtension(sfd.FileName).ToLowerInvariant();
                if (ext == ".html" || ext == ".htm")
                {
                    string html = GenerateArticleHtml(_currentArticle, forPrint: false);
                    System.IO.File.WriteAllText(sfd.FileName, html, Encoding.UTF8);
                }
                else
                {
                    string md = GenerateArticleMarkdown(_currentArticle);
                    System.IO.File.WriteAllText(sfd.FileName, md, Encoding.UTF8);
                }

                MessageBox.Show($"手册已成功导出至：\n{sfd.FileName}", "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导出文档失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnPrintArticle_Click(object sender, RoutedEventArgs e)
        {
            if (_currentArticle == null)
            {
                MessageBox.Show("请先在左侧选择需要打印的手册！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                string tempHtml = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"SOP_Print_{_currentArticle.ArticleId}_{DateTime.Now.Ticks}.html");
                string html = GenerateArticleHtml(_currentArticle, forPrint: true);
                System.IO.File.WriteAllText(tempHtml, html, Encoding.UTF8);

                // 唤起浏览器并触发打印预览
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = tempHtml,
                    UseShellExecute = true
                };
                System.Diagnostics.Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"生成打印预览失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string GenerateArticleMarkdown(KnowledgeArticle art)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# {art.Title}");
            sb.AppendLine();
            sb.AppendLine($"> **手册编号**: `{art.ArticleCode}` | **分类**: `{art.Category}` | **适用环境**: `{art.TargetEnvironment}` | **编制人**: {art.Author} | **更新时间**: {art.FormattedDate}");
            sb.AppendLine();
            if (!string.IsNullOrWhiteSpace(art.Keywords))
            {
                sb.AppendLine($"**标签**: {art.Keywords}");
                sb.AppendLine();
            }
            if (!string.IsNullOrWhiteSpace(art.Summary))
            {
                sb.AppendLine("## 故障背景与概要");
                sb.AppendLine(art.Summary);
                sb.AppendLine();
            }
            sb.AppendLine("## 分步实战操作指南");
            sb.AppendLine();
            foreach (var step in art.Steps)
            {
                sb.AppendLine($"### 步骤 {step.StepNo}：{step.Title}");
                sb.AppendLine();
                if (!string.IsNullOrWhiteSpace(step.Description))
                {
                    sb.AppendLine(step.Description);
                    sb.AppendLine();
                }
                if (!string.IsNullOrWhiteSpace(step.WarningNotice))
                {
                    sb.AppendLine($"> **避坑提醒**: {step.WarningNotice}");
                    sb.AppendLine();
                }
                if (!string.IsNullOrWhiteSpace(step.Command))
                {
                    sb.AppendLine("```cmd");
                    sb.AppendLine(step.Command);
                    sb.AppendLine("```");
                    sb.AppendLine();
                }
            }
            if (art.Notes.Count > 0)
            {
                sb.AppendLine("## 一线实战踩坑笔记");
                sb.AppendLine();
                foreach (var n in art.Notes)
                {
                    sb.AppendLine($"- **{n.Author}** ({n.FormattedDate}): {n.NoteText}");
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        private static string GenerateArticleHtml(KnowledgeArticle art, bool forPrint)
        {
            static string H(string? s) => System.Net.WebUtility.HtmlEncode(s ?? string.Empty);
            static string HMultiline(string? s) => H(s).Replace("\r\n", "\n").Replace("\n", "<br />");

            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"zh-CN\">");
            sb.AppendLine("<head>");
            sb.AppendLine("    <meta charset=\"UTF-8\" />");
            sb.AppendLine($"    <title>{H(art.Title)}</title>");
            sb.AppendLine("    <style>");
            sb.AppendLine("        body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Microsoft YaHei', sans-serif; margin: 40px auto; max-width: 900px; color: #1e293b; line-height: 1.6; }");
            sb.AppendLine("        .header { border-bottom: 2px solid #e2e8f0; padding-bottom: 16px; margin-bottom: 24px; }");
            sb.AppendLine("        .title { font-size: 24px; font-weight: bold; margin: 0 0 10px 0; color: #0f172a; }");
            sb.AppendLine("        .meta { font-size: 13px; color: #64748b; }");
            sb.AppendLine("        .badge { display: inline-block; background: #e0e7ff; color: #3730a3; padding: 2px 8px; border-radius: 4px; font-size: 12px; font-weight: bold; margin-right: 8px; }");
            sb.AppendLine("        .summary { background: #f8fafc; border-left: 4px solid #3b82f6; padding: 12px 16px; border-radius: 0 8px 8px 0; margin-bottom: 24px; }");
            sb.AppendLine("        .step-card { border: 1px solid #e2e8f0; border-radius: 8px; padding: 16px; margin-bottom: 20px; page-break-inside: avoid; }");
            sb.AppendLine("        .step-header { font-size: 16px; font-weight: bold; margin-bottom: 8px; color: #1e3a8a; }");
            sb.AppendLine("        .step-desc { font-size: 14px; margin-bottom: 12px; }");
            sb.AppendLine("        .warning { background: #fffbeb; border: 1px solid #fde68a; border-left: 4px solid #f59e0b; padding: 10px 14px; border-radius: 4px; color: #92400e; font-size: 13px; margin-bottom: 12px; }");
            sb.AppendLine("        .cmd-box { background: #0c0c0c; color: #38bdf8; padding: 12px 14px; border-radius: 6px; font-family: Consolas, monospace; font-size: 13px; overflow-x: auto; margin-bottom: 12px; }");
            sb.AppendLine("        .img-box { text-align: center; margin-top: 10px; }");
            sb.AppendLine("        .img-box img { max-width: 100%; max-height: 480px; border-radius: 6px; border: 1px solid #cbd5e1; }");
            sb.AppendLine("        .notes-section { margin-top: 30px; border-top: 1px dashed #cbd5e1; padding-top: 20px; }");
            sb.AppendLine("        .note-item { background: #f1f5f9; padding: 10px 14px; border-radius: 6px; margin-bottom: 10px; font-size: 13px; }");
            sb.AppendLine("        @media print { body { margin: 20mm; font-size: 12pt; } .cmd-box { border: 1px solid #475569; } }");
            sb.AppendLine("    </style>");
            if (forPrint)
            {
                sb.AppendLine("    <script>window.onload = function() { setTimeout(function() { window.print(); }, 500); };</script>");
            }
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");
            sb.AppendLine("    <div class=\"header\">");
            sb.AppendLine($"        <h1 class=\"title\">{H(art.Title)}</h1>");
            sb.AppendLine("        <div class=\"meta\">");
            sb.AppendLine($"            <span class=\"badge\">{H(art.Category)}</span> 适用环境：{H(art.TargetEnvironment)} | 编号：{H(art.ArticleCode)} | 编制人：{H(art.Author)} | 更新：{H(art.FormattedDate)}");
            sb.AppendLine("        </div>");
            sb.AppendLine("    </div>");

            if (!string.IsNullOrWhiteSpace(art.Summary))
            {
                sb.AppendLine("    <div class=\"summary\">");
                sb.AppendLine("        <strong>故障背景与概要：</strong><br />");
                sb.AppendLine($"        {HMultiline(art.Summary)}");
                sb.AppendLine("    </div>");
            }

            sb.AppendLine("    <h2>分步实战操作指南</h2>");
            foreach (var step in art.Steps)
            {
                sb.AppendLine("    <div class=\"step-card\">");
                sb.AppendLine($"        <div class=\"step-header\">步骤 {step.StepNo}：{H(step.Title)}</div>");
                if (!string.IsNullOrWhiteSpace(step.Description))
                {
                    sb.AppendLine($"        <div class=\"step-desc\">{HMultiline(step.Description)}</div>");
                }
                if (!string.IsNullOrWhiteSpace(step.WarningNotice))
                {
                    sb.AppendLine($"        <div class=\"warning\"><strong>避坑提醒：</strong>{H(step.WarningNotice)}</div>");
                }
                if (!string.IsNullOrWhiteSpace(step.Command))
                {
                    sb.AppendLine($"        <div class=\"cmd-box\">C:\\Windows\\System32&gt; {H(step.Command)}</div>");
                }
                if (!string.IsNullOrWhiteSpace(step.ImageBase64))
                {
                    string safeB64 = System.Text.RegularExpressions.Regex.Replace(step.ImageBase64, @"[^A-Za-z0-9+/=]", "");
                    sb.AppendLine("        <div class=\"img-box\">");
                    sb.AppendLine($"            <img src=\"data:image/png;base64,{safeB64}\" alt=\"步骤配图\" />");
                    sb.AppendLine("        </div>");
                }
                sb.AppendLine("    </div>");
            }

            if (art.Notes.Count > 0)
            {
                sb.AppendLine("    <div class=\"notes-section\">");
                sb.AppendLine("        <h3>一线实战踩坑笔记</h3>");
                foreach (var n in art.Notes)
                {
                    sb.AppendLine("        <div class=\"note-item\">");
                    sb.AppendLine($"            <strong>{H(n.Author)}</strong> ({H(n.FormattedDate)})：<br />{HMultiline(n.NoteText)}");
                    sb.AppendLine("        </div>");
                }
                sb.AppendLine("    </div>");
            }

            sb.AppendLine("</body>");
            sb.AppendLine("</html>");
            return sb.ToString();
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
                viewer.ShowDialogCentered();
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
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前只读账号不可登记报修工单。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try
            {
                WorkOrderWindow orderWin = new WorkOrderWindow();
                if (orderWin.ShowDialogCentered() == true)
                {
                    await SearchTicketsAsync(txtSearchKey.Text.Trim());
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("KnowledgeBaseWindow.BtnAddWorkOrder_Click", ex);
                MessageBox.Show("登记报修失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnConvertToSop_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("权限不足：当前只读账号不可沉淀实战手册。", "权限受限", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (dgvKnowledge.SelectedItem is not KnowledgeRecord rec)
            {
                MessageBox.Show("请先在工单表格中选中一条已排查处置的工单！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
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
                if (editWin.ShowDialogCentered() == true)
                {
                    rbModeRunbooks.IsChecked = true;
                    await LoadArticlesAsync();
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("KnowledgeBaseWindow.BtnConvertToSop_Click", ex);
                MessageBox.Show("工单沉淀为手册失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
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
