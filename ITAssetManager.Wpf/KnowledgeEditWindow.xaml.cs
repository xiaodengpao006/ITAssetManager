using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    public partial class KnowledgeEditWindow : Window
    {
        private readonly KnowledgeBaseRepository _repository = new();
        private readonly KnowledgeArticle _article;
        private readonly ObservableCollection<KnowledgeStepItem> _steps = new();
        private readonly ObservableCollection<KnowledgeAttachmentItem> _attachments = new();
        private readonly List<(string FileName, byte[] Data)> _newAttachments = new();
        private KnowledgeStepItem? _currentStep;
        private bool _isBindingStep = false;

        public KnowledgeEditWindow() : this(null) { }

        public KnowledgeEditWindow(KnowledgeArticle? article)
        {
            InitializeComponent();
            _article = article ?? new KnowledgeArticle();

            // 监听窗口 Ctrl+V 快捷键快速截屏粘贴
            PreviewKeyDown += KnowledgeEditWindow_PreviewKeyDown;

            Loaded += KnowledgeEditWindow_Loaded;
        }

        private async void KnowledgeEditWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (_article.ArticleId > 0)
            {
                Title = "编辑实战手册";
                lblHeaderTitle.Text = $"编辑手册：{_article.Title}";
                txtTitle.Text = _article.Title;
                SetCategorySelection(_article.Category);
                txtTargetEnv.Text = _article.TargetEnvironment;
                txtKeywords.Text = _article.Keywords;
                txtSummary.Text = _article.Summary;

                foreach (var step in _article.Steps)
                {
                    _steps.Add(step);
                }

                try
                {
                    var atts = await _repository.GetAttachmentsAsync(_article.ArticleId);
                    foreach (var a in atts)
                    {
                        _attachments.Add(a);
                    }
                }
                catch { }
            }
            else
            {
                Title = "新建实战手册";
                lblHeaderTitle.Text = "新建 IT 运维实战手册 (SOP / Runbook)";
                // 默认初始化 1 个步骤
                _steps.Add(new KnowledgeStepItem
                {
                    StepNo = 1,
                    Title = "步骤 1：操作准备与环境确认",
                    Description = "请在此描述第一步的核心操作要求、前置依赖或配置路径。"
                });
            }

            lstSteps.ItemsSource = _steps;
            lstAttachments.ItemsSource = _attachments;
            if (_steps.Count > 0)
            {
                lstSteps.SelectedIndex = 0;
            }
        }

        private void KnowledgeEditWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // 当按下 Ctrl+V 且剪贴板含有图像时，智能拦截并粘贴为步骤截图
            if (e.Key == Key.V && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if (Clipboard.ContainsImage() && _currentStep != null)
                {
                    BtnPasteImage_Click(sender, e);
                    e.Handled = true;
                }
            }
        }

        private void SetCategorySelection(string cat)
        {
            foreach (ComboBoxItem item in cbCategory.Items)
            {
                if (string.Equals(item.Content?.ToString(), cat, StringComparison.OrdinalIgnoreCase))
                {
                    item.IsSelected = true;
                    return;
                }
            }
        }

        private void LstSteps_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // 切换前先持久化上一步在界面编辑的数据
            SaveCurrentStepFromUi();

            if (lstSteps.SelectedItem is KnowledgeStepItem step)
            {
                _currentStep = step;
                BindStepToUi(step);
            }
            else
            {
                _currentStep = null;
                pnlStepDetail.IsEnabled = false;
            }
        }

        private void BindStepToUi(KnowledgeStepItem step)
        {
            _isBindingStep = true;
            try
            {
                pnlStepDetail.IsEnabled = true;
                txtStepTitle.Text = step.Title;
                txtStepDesc.Text = step.Description;
                txtStepCommand.Text = step.Command;
                txtStepWarning.Text = step.WarningNotice;

                UpdateStepImagePreview(step.ImageBase64);
            }
            finally
            {
                _isBindingStep = false;
            }
        }

        private void SaveCurrentStepFromUi()
        {
            if (_currentStep == null || _isBindingStep) return;

            _currentStep.Title = txtStepTitle.Text.Trim();
            _currentStep.Description = txtStepDesc.Text.Trim();
            _currentStep.Command = txtStepCommand.Text.Trim();
            _currentStep.WarningNotice = txtStepWarning.Text.Trim();
        }

        private void TxtStepTitle_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isBindingStep || _currentStep == null) return;
            _currentStep.Title = txtStepTitle.Text.Trim();
            // 触发列表项微小刷新
            lstSteps.Items.Refresh();
        }

        private void UpdateStepImagePreview(string? base64)
        {
            if (string.IsNullOrWhiteSpace(base64))
            {
                imgStepThumb.Source = null;
                pnlImagePlaceholder.Visibility = Visibility.Visible;
            }
            else
            {
                var bmp = KnowledgeImageHelper.LoadBitmapFromBase64(base64);
                imgStepThumb.Source = bmp;
                pnlImagePlaceholder.Visibility = bmp == null ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void BtnAddStep_Click(object sender, RoutedEventArgs e)
        {
            SaveCurrentStepFromUi();
            int newNo = _steps.Count + 1;
            var newStep = new KnowledgeStepItem
            {
                StepNo = newNo,
                Title = $"步骤 {newNo}：新操作步骤"
            };
            _steps.Add(newStep);
            lstSteps.SelectedItem = newStep;
            txtStepTitle.Focus();
            txtStepTitle.SelectAll();
        }

        private void BtnDeleteStep_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep == null) return;

            if (_steps.Count <= 1)
            {
                MessageBox.Show("实战手册至少需要保留 1 个操作步骤！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int index = _steps.IndexOf(_currentStep);
            _steps.Remove(_currentStep);
            RenumberSteps();

            int nextIndex = Math.Min(index, _steps.Count - 1);
            if (nextIndex >= 0)
            {
                lstSteps.SelectedIndex = nextIndex;
            }
        }

        private void BtnMoveUpStep_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep == null) return;
            int idx = _steps.IndexOf(_currentStep);
            if (idx <= 0) return;

            SaveCurrentStepFromUi();
            _steps.Move(idx, idx - 1);
            RenumberSteps();
            lstSteps.SelectedItem = _currentStep;
        }

        private void BtnMoveDownStep_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep == null) return;
            int idx = _steps.IndexOf(_currentStep);
            if (idx < 0 || idx >= _steps.Count - 1) return;

            SaveCurrentStepFromUi();
            _steps.Move(idx, idx + 1);
            RenumberSteps();
            lstSteps.SelectedItem = _currentStep;
        }

        private void RenumberSteps()
        {
            for (int i = 0; i < _steps.Count; i++)
            {
                _steps[i].StepNo = i + 1;
            }
            lstSteps.Items.Refresh();
        }

        private void BtnPasteImage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep == null)
            {
                MessageBox.Show("请先选择要添加截图的步骤！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (KnowledgeImageHelper.TryGetImageFromClipboard(out string? base64, out string? error))
            {
                _currentStep.ImageBase64 = base64!;
                UpdateStepImagePreview(base64);
                lstSteps.Items.Refresh();
                lblSaveStatus.Text = "剪贴板截图已成功导入当前步骤！";
            }
            else
            {
                MessageBox.Show(error, "截图读取提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnSelectImage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep == null) return;

            var ofd = new OpenFileDialog
            {
                Title = "选择操作截图或指引图片",
                Filter = "图片文件 (*.png;*.jpg;*.jpeg;*.bmp;*.webp)|*.png;*.jpg;*.jpeg;*.bmp;*.webp"
            };

            if (ofd.ShowDialog(this) == true)
            {
                if (KnowledgeImageHelper.TryLoadImageFromFile(ofd.FileName, out string? base64, out string? error))
                {
                    _currentStep.ImageBase64 = base64!;
                    UpdateStepImagePreview(base64);
                    lstSteps.Items.Refresh();
                    lblSaveStatus.Text = $"已成功加载图片：{Path.GetFileName(ofd.FileName)}";
                }
                else
                {
                    MessageBox.Show(error, "导入失败", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnAnnotateImage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep == null || string.IsNullOrWhiteSpace(_currentStep.ImageBase64))
            {
                MessageBox.Show("当前步骤尚未添加任何截图，请先粘贴或选择一张截图后再进行标注！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var annotator = new KnowledgeImageAnnotatorWindow(_currentStep.ImageBase64);
            if (annotator.ShowDialogCentered(this) == true && !string.IsNullOrWhiteSpace(annotator.ResultBase64))
            {
                _currentStep.ImageBase64 = annotator.ResultBase64;
                UpdateStepImagePreview(annotator.ResultBase64);
                lstSteps.Items.Refresh();
                lblSaveStatus.Text = "步骤配图标注已更新！";
            }
        }

        private void BtnAddAttachment_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new OpenFileDialog
            {
                Title = "选择离线运维脚本或配置工具包",
                Filter = "常用脚本与配置 (*.reg;*.bat;*.cmd;*.ps1;*.zip;*.7z;*.inf;*.txt;*.cfg;*.json)|*.reg;*.bat;*.cmd;*.ps1;*.zip;*.7z;*.inf;*.txt;*.cfg;*.json|所有文件 (*.*)|*.*"
            };

            if (ofd.ShowDialog(this) == true)
            {
                var fi = new FileInfo(ofd.FileName);
                if (fi.Length > 20 * 1024 * 1024)
                {
                    MessageBox.Show("单个附件大小不能超过 20MB！", "文件超限", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                byte[] bytes = File.ReadAllBytes(ofd.FileName);
                var att = new KnowledgeAttachmentItem
                {
                    FileName = fi.Name,
                    FileSize = fi.Length,
                    UploadedBy = CurrentUser.RealName ?? "系统管理员",
                    UploadedAt = DateTime.Now
                };
                _attachments.Add(att);
                _newAttachments.Add((fi.Name, bytes));
                lblSaveStatus.Text = $"已添加附件：{fi.Name}";
            }
        }

        private async void BtnDeleteAttachment_Click(object sender, RoutedEventArgs e)
        {
            if (lstAttachments.SelectedItem is not KnowledgeAttachmentItem att)
            {
                MessageBox.Show("请先在列表中选中要删除的附件！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                if (att.AttachmentId > 0)
                {
                    await _repository.DeleteAttachmentAsync(att.AttachmentId);
                }
                else
                {
                    _newAttachments.RemoveAll(x => x.FileName == att.FileName);
                }
                _attachments.Remove(att);
                lblSaveStatus.Text = $"已移除附件：{att.FileName}";
            }
            catch (Exception ex)
            {
                AppLogger.Error("KnowledgeEditWindow.BtnDeleteAttachment_Click", ex);
                MessageBox.Show("删除附件失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnViewImage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep == null || string.IsNullOrWhiteSpace(_currentStep.ImageBase64))
            {
                MessageBox.Show("当前步骤尚未添加任何截图！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var viewer = new KnowledgeImageViewerWindow(_currentStep.ImageBase64, $"【步骤 {_currentStep.StepNo}】{_currentStep.Title}");
            viewer.ShowDialogCentered(this);
        }

        private void BtnRemoveImage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStep == null || string.IsNullOrWhiteSpace(_currentStep.ImageBase64)) return;

            var res = MessageBox.Show("确定要清空当前步骤的截图配图吗？", "确认移除", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (res == MessageBoxResult.Yes)
            {
                _currentStep.ImageBase64 = string.Empty;
                UpdateStepImagePreview(null);
                lstSteps.Items.Refresh();
                lblSaveStatus.Text = "已移除当前步骤截图";
            }
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string title = txtTitle.Text.Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                MessageBox.Show("手册标题不能为空，请先填写标题！", "校验提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtTitle.Focus();
                return;
            }

            SaveCurrentStepFromUi();

            _article.Title = title;
            _article.Category = (cbCategory.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "系统部署";
            _article.TargetEnvironment = txtTargetEnv.Text.Trim();
            _article.Keywords = txtKeywords.Text.Trim();
            _article.Summary = txtSummary.Text.Trim();
            _article.Author = CurrentUser.RealName ?? "系统管理员";
            _article.Steps = _steps.ToList();

            try
            {
                lblSaveStatus.Text = "正在保存实战手册...";
                int artId = await _repository.SaveArticleAsync(_article);

                // 保存新上传的附件包
                foreach (var item in _newAttachments)
                {
                    try
                    {
                        await _repository.SaveAttachmentAsync(artId, item.FileName, item.Data, CurrentUser.RealName ?? "系统管理员");
                    }
                    catch (Exception attEx)
                    {
                        AppLogger.Warn($"保存附件失败: {attEx.Message}");
                    }
                }

                MessageBox.Show("IT 运维实战手册保存成功！已安全同步入知识库。", "保存完成",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                lblSaveStatus.Text = "保存发生错误";
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
