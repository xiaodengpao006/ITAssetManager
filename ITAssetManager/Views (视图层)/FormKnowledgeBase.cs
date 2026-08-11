using Microsoft.Data.SqlClient;
using Sunny.UI;
using System;
using System.Collections.Generic;
using System.Data;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormKnowledgeBase : UIForm
    {
        public FormKnowledgeBase()
        {
            InitializeComponent();
            this.Text = "IT 运维故障与解决方案知识库";
            this.StartPosition = FormStartPosition.CenterParent;
            this.Width = 1000;
            this.Height = 650;
        }

        private readonly KnowledgeBaseRepository _kbRepository = new KnowledgeBaseRepository();

        private async void FormKnowledgeBase_Load(object sender, EventArgs e)
        {
            // 🌟 注入美化
            UITheme.ApplyTheme(this);

            if (!CurrentUser.IsAdmin)
            {
                删除此记录ToolStripMenuItem.Visible = false;
            }

            await SearchKnowledgeAsync("");
        }

        private async Task SearchKnowledgeAsync(string keyword)
        {
            try
            {
                DataTable dt = await _kbRepository.GetKnowledgeAsync(keyword);
                dgvKnowledge.DataSource = dt;

                if (dgvKnowledge.Columns.Count > 0)
                {
                    if (dgvKnowledge.Columns.Contains("故障现象")) dgvKnowledge.Columns["故障现象"].Width = 200;
                    if (dgvKnowledge.Columns.Contains("解决方案")) dgvKnowledge.Columns["解决方案"].Width = 250;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("知识库查询失败：" + ex.Message, "报错");
            }
        }

        private async void btnSearch_Click(object sender, EventArgs e)
        {
            await SearchKnowledgeAsync(txtSearchKey.Text.Trim());
        }

        private void dgvKnowledge_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvKnowledge.CurrentRow != null)
            {
                txtDetailSymptom.Text = dgvKnowledge.CurrentRow.Cells["故障现象"].Value?.ToString() ?? "";
                txtDetailSolution.Text = dgvKnowledge.CurrentRow.Cells["解决方案"].Value?.ToString() ?? "";
            }
        }

        private async void btnAddWorkOrder_Click(object sender, EventArgs e)
        {
            FormWorkOrder orderForm = new FormWorkOrder();
            if (orderForm.ShowDialog() == DialogResult.OK)
            {
                await SearchKnowledgeAsync(txtSearchKey.Text.Trim());
            }
        }

        private async void txtSearchKey_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                await SearchKnowledgeAsync(txtSearchKey.Text.Trim());
                e.SuppressKeyPress = true;
            }
        }

        private void dgvKnowledge_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                dgvKnowledge.ClearSelection();
                dgvKnowledge.Rows[e.RowIndex].Selected = true;
                dgvKnowledge.CurrentCell = dgvKnowledge.Rows[e.RowIndex].Cells[0];
            }
        }

        private async void 删除此记录ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dgvKnowledge.CurrentRow == null) return;

            string ticketId = dgvKnowledge.CurrentRow.Cells["工单号"].Value.ToString();
            string symptom = dgvKnowledge.CurrentRow.Cells["故障现象"].Value.ToString();

            DialogResult result = MessageBox.Show($"确定要删除工单号【{ticketId}】的维修记录吗？\n现象：{symptom}",
                                                  "删除确认",
                                                  MessageBoxButtons.YesNo,
                                                  MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                bool success = await _kbRepository.DeleteKnowledgeAsync(ticketId);
                if (success)
                {
                    MessageBox.Show("记录删除成功！", "提示");
                    await SearchKnowledgeAsync(txtSearchKey.Text.Trim());
                }
            }
        }
    }
}