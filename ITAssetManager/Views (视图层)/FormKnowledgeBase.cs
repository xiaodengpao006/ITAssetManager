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

        private void FormKnowledgeBase_Load(object sender, EventArgs e)
        {
            // 🌟 注入美化
            UITheme.ApplyTheme(this);

            if (!CurrentUser.IsAdmin)
            {
                删除此记录ToolStripMenuItem.Visible = false;
            }

            SearchKnowledge("");
        }

        private void SearchKnowledge(string keyword)
        {
            string sql = @"
                SELECT 
                    Ticket_ID AS '工单号', 
                    Repair_Date AS '维修日期', 
                    Issue_Category AS '分类', 
                    SW_No AS '关联资产', 
                    Requester AS '报修人', 
                    Symptom AS '故障现象', 
                    Solution AS '解决方案', 
                    Keywords AS '关键字标签',
                    CASE WHEN Is_Resolved = 1 THEN '已解决' ELSE '待跟进' END AS '状态',
                    Handler AS '处理人'
                FROM IT_Troubleshooting_Logs
                WHERE 1=1";

            List<SqlParameter> paramList = new List<SqlParameter>();

            if (!string.IsNullOrEmpty(keyword))
            {
                sql += " AND (Symptom LIKE @key OR Solution LIKE @key OR Keywords LIKE @key OR Issue_Category LIKE @key)";
                paramList.Add(new SqlParameter("@key", "%" + keyword + "%"));
            }

            sql += " ORDER BY Ticket_ID DESC";

            try
            {
                DataTable dt = SqlHelper.ExecuteTable(sql, paramList.ToArray());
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

        private void btnSearch_Click(object sender, EventArgs e)
        {
            SearchKnowledge(txtSearchKey.Text.Trim());
        }

        private void dgvKnowledge_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvKnowledge.CurrentRow != null)
            {
                txtDetailSymptom.Text = dgvKnowledge.CurrentRow.Cells["故障现象"].Value?.ToString() ?? "";
                txtDetailSolution.Text = dgvKnowledge.CurrentRow.Cells["解决方案"].Value?.ToString() ?? "";
            }
        }

        private void btnAddWorkOrder_Click(object sender, EventArgs e)
        {
            FormWorkOrder orderForm = new FormWorkOrder();
            if (orderForm.ShowDialog() == DialogResult.OK)
            {
                SearchKnowledge(txtSearchKey.Text.Trim());
            }
        }

        private void txtSearchKey_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                SearchKnowledge(txtSearchKey.Text.Trim());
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

        private void 删除此记录ToolStripMenuItem_Click(object sender, EventArgs e)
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
                string deleteSql = "DELETE FROM IT_Troubleshooting_Logs WHERE Ticket_ID = @id";
                SqlHelper.ExecuteNonQuery(deleteSql, new SqlParameter("@id", ticketId));

                MessageBox.Show("记录删除成功！", "提示");
                SearchKnowledge(txtSearchKey.Text.Trim());
            }
        }
    }
}