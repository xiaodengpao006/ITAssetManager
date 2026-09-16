using System.Collections.Generic;
using System.Data;
using System.Text;
using System.Windows;
using System.Windows.Input;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 运维故障知识库（迁移自 FormKnowledgeBase）。
    /// 搜索 → 列表 → 选中行在下方显示 故障现象/解决方案 详情 + 相似历史工单推荐方案；
    /// 管理员可右键删除记录；可跳转登记报修。
    /// </summary>
    public partial class KnowledgeBaseWindow : Window
    {
        private readonly KnowledgeBaseRepository _kbRepository = new();

        /// <summary>当前加载的全部知识库记录（用于相似度匹配）</summary>
        private List<KnowledgeRecord> _allRecords = new();

        public KnowledgeBaseWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);

            if (!CurrentUser.IsAdmin)
            {
                miDelete.Visibility = Visibility.Collapsed;
            }
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await SearchKnowledgeAsync("");
        }

        private async Task SearchKnowledgeAsync(string keyword)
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

                // 全部记录缓存，用于相似工单推荐
                _allRecords = list;

                dgvKnowledge.ItemsSource = list;
                lblStatus.Text = $"共 {list.Count} 条记录";
                ClearDetail();
                lstRecommend.ItemsSource = null;
            }
            catch (Exception ex)
            {
                MessageBox.Show("知识库查询失败：" + ex.Message, "报错",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DgvKnowledge_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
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

        /// <summary>
        /// 相似工单推荐：用"字符二元组(bigram)"相似度（Jaccard 系数）
        /// 把当前记录的故障现象/解决方案与其余记录比对，取最相似的几条展示解决方案。
        /// </summary>
        private void ShowSimilarRecommendations(KnowledgeRecord current)
        {
            List<string> results = new();

            foreach (KnowledgeRecord other in _allRecords)
            {
                if (other.TicketId == current.TicketId) continue; // 排除自身

                // 加权相似度：现象对现象 0.6 + 现象对方案 0.2 + 方案对方案 0.2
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
            // 行文本形如：【工单 X】相似度 85% | 分类 | 方案：…（不含中文逗号），
            // 直接取「相似度 」与「%」之间的数字，避免被工单号中的数字污染。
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
            await SearchKnowledgeAsync(txtSearchKey.Text.Trim());
        }

        private async void TxtSearchKey_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await SearchKnowledgeAsync(txtSearchKey.Text.Trim());
            }
        }

        private async void BtnAddWorkOrder_Click(object sender, RoutedEventArgs e)
        {
            WorkOrderWindow orderWin = new WorkOrderWindow();
            if (orderWin.ShowDialogCentered() == true)
            {
                await SearchKnowledgeAsync(txtSearchKey.Text.Trim());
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
                    await SearchKnowledgeAsync(txtSearchKey.Text.Trim());
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("删除失败：" + ex.Message, "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    /// <summary>知识库记录行模型（与查询结果的列一一对应）</summary>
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
