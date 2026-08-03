using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormKnowledgeBase : Form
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
            SearchKnowledge(""); // 默认加载最近的历史记录
        }

        // 🌟 核心智能检索逻辑（支持多词模糊匹配）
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
                // 支持针对“故障现象”、“解决方案”、“关键字标签”进行全方位模糊搜寻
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
                    dgvKnowledge.Columns["故障现象"].Width = 200;
                    dgvKnowledge.Columns["解决方案"].Width = 250;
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

        // 点击表格任意行，在下方显示详细的现象与解决方案
        private void dgvKnowledge_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvKnowledge.CurrentRow != null)
            {
                txtDetailSymptom.Text = dgvKnowledge.CurrentRow.Cells["故障现象"].Value?.ToString() ?? "";
                txtDetailSolution.Text = dgvKnowledge.CurrentRow.Cells["解决方案"].Value?.ToString() ?? "";
            }
        }

        // 在知识库界面也可以直接点击“新增维修记录”
        private void btnAddWorkOrder_Click(object sender, EventArgs e)
        {
            FormWorkOrder orderForm = new FormWorkOrder();
            if (orderForm.ShowDialog() == DialogResult.OK)
            {
                SearchKnowledge(txtSearchKey.Text.Trim()); // 刷新列表
            }
        }

        private void txtSearchKey_KeyDown(object sender, KeyEventArgs e)
        {
            // 如果按下的是回车键 (Enter)，自动触发搜索
            if (e.KeyCode == Keys.Enter)
            {
                SearchKnowledge(txtSearchKey.Text.Trim());
                // 消除回车按键的“叮”提示音
                e.SuppressKeyPress = true;
            }
        }

        // 🌟 1. 右键点击表格单元格时，自动高亮选中当前行
        private void dgvKnowledge_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                dgvKnowledge.ClearSelection();
                dgvKnowledge.Rows[e.RowIndex].Selected = true;
                dgvKnowledge.CurrentCell = dgvKnowledge.Rows[e.RowIndex].Cells[0];
            }
        }

        // 🌟 2. 右键菜单【删除此记录】点击事件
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
                SearchKnowledge(txtSearchKey.Text.Trim()); // 刷新表格
            }
        }

        // 🌟 右键菜单【编辑/更新此记录】点击事件
        private void 编辑更新此记录ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dgvKnowledge.CurrentRow == null) return;

            // 1. 获取当前选中行的工单号 Ticket_ID
            int ticketId = Convert.ToInt32(dgvKnowledge.CurrentRow.Cells["工单号"].Value);

            // 2. 召唤编辑模式的 FormWorkOrder 并将 ticketId 传入
            FormWorkOrder editForm = new FormWorkOrder(ticketId);
            if (editForm.ShowDialog() == DialogResult.OK)
            {
                // 3. 编辑完成后，刷新知识库表格
                SearchKnowledge(txtSearchKey.Text.Trim());
            }
        }
    }
}