using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace ITAssetManager
{
    public partial class FormInventory : Form
    {
        private int currentTaskId = 0;

        public FormInventory()
        {
            InitializeComponent();
            this.Text = "IT 资产盘点管理中心";
            this.StartPosition = FormStartPosition.CenterParent;
            this.Width = 1050;
            this.Height = 680;
        }

        private void FormInventory_Load(object sender, EventArgs e)
        {
            // 🌟 权限拦截：非管理员无法发起新盘点或结束当前盘点
            if (!CurrentUser.IsAdmin)
            {
                btnCreateTask.Enabled = false;
                btnFinishTask.Enabled = false;
            }

            LoadTasksCombo();
        }

        // 🌟 1. 加载所有盘点任务列表到下拉框
        private void LoadTasksCombo()
        {
            cmbTasks.Items.Clear();
            string sql = "SELECT Task_ID, Task_Name, STATUS FROM Inventory_Tasks ORDER BY Task_ID DESC";
            DataTable dt = SqlHelper.ExecuteTable(sql);

            if (dt.Rows.Count > 0)
            {
                foreach (DataRow row in dt.Rows)
                {
                    cmbTasks.Items.Add($"{row["Task_ID"]} - {row["Task_Name"]} [{row["STATUS"]}]");
                }
                cmbTasks.SelectedIndex = 0; // 默认选中最新任务
            }

        }

        // 下拉框切换选中任务时，加载该任务的盘点明细
        private void cmbTasks_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbTasks.SelectedItem == null) return;

            string selectedText = cmbTasks.SelectedItem.ToString();
            currentTaskId = Convert.ToInt32(selectedText.Split('-')[0].Trim());

            LoadInventoryData();
            txtScanInput.Focus(); // 保持焦点在扫码框
        }

        // 🌟 2. 发起新的盘点批次
        private void btnCreateTask_Click(object sender, EventArgs e)
        {
            string taskName = Microsoft.VisualBasic.Interaction.InputBox("请输入新的盘点任务名称：", "发起新盘点", $"{DateTime.Now:yyyy年MM月} IT资产大盘点");

            if (string.IsNullOrEmpty(taskName.Trim())) return;

            // A. 创建盘点主任务
            string insertTaskSql = "INSERT INTO Inventory_Tasks (Task_Name, Created_By) VALUES (@name, @user); SELECT SCOPE_IDENTITY();";
            SqlParameter[] taskParams = new SqlParameter[]
            {
                new SqlParameter("@name", taskName.Trim()),
                new SqlParameter("@user", CurrentUser.RealName ?? "IT管理员")
            };

            DataTable dtResult = SqlHelper.ExecuteTable(insertTaskSql, taskParams);
            int newTaskId = Convert.ToInt32(dtResult.Rows[0][0]);

            // B. 自动将当前全库未报废的资产快照装载进盘点明细表 Inventory_Details
            string insertDetailsSql = @"
                INSERT INTO Inventory_Details (Task_ID, SW_No, Scan_Status)
                SELECT @taskId, SW_No, '待盘点' 
                FROM Assets_Master 
                WHERE STATUS != 'Retired'";

            SqlHelper.ExecuteNonQuery(insertDetailsSql, new SqlParameter("@taskId", newTaskId));

            MessageBox.Show($"盘点任务【{taskName}】发起成功！已装载待盘点资产。", "提示");
            LoadTasksCombo();
        }

        // 🌟 3. 加载盘点明细数据并更新看板
        private void LoadInventoryData()
        {
            if (currentTaskId == 0) return;

            string sql = @"
        SELECT 
        d.Detail_ID AS '明细ID',
        d.SW_No AS '资产编号',
        ISNULL(a.Owner_Chinese_Name, '未知/已作废') AS '责任人',
        ISNULL(a.Department, '未知部门') AS '使用部门',
        ISNULL(a.Device_Type, '未知类型') AS '设备类型',
        ISNULL(a.Model, '未知型号') AS '型号',
        d.Scan_Status AS '盘点状态',
        d.Scan_Time AS '盘点时间',
        d.Operator AS '盘点人'
        FROM Inventory_Details d
        LEFT JOIN Assets_Master a ON d.SW_No = a.SW_No
        WHERE d.Task_ID = @taskId
        ORDER BY CASE WHEN d.Scan_Status = '已盘点' THEN 0 WHEN d.Scan_Status = '疑丢失' THEN 1 ELSE 2 END, d.Scan_Time DESC";

            DataTable dt = SqlHelper.ExecuteTable(sql, new SqlParameter("@taskId", currentTaskId));
            dgvInventory.DataSource = dt;

            // 统计看板 KPI
            int total = dt.Rows.Count;
            int inventoried = dt.Select("盘点状态 = '已盘点'").Length;
            int pending = total - inventoried;

            lblTaskTotal.Text = $"💻 应盘总量：{total}";
            lblInventoried.Text = $"✅ 已盘点：{inventoried}";
            lblPending.Text = $"⏳ 待盘点：{pending}";
        }

        // 🌟 4. 扫码枪/手动回车触发盘点录入 (核心体验)
        private void txtScanInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                string swNo = txtScanInput.Text.Trim();
                txtScanInput.Clear();
                e.SuppressKeyPress = true; // 消除“叮”按键声

                if (string.IsNullOrEmpty(swNo) || currentTaskId == 0) return;

                // 检查该编号是否在当前盘点任务列表中
                string checkSql = "SELECT COUNT(*) FROM Inventory_Details WHERE Task_ID = @taskId AND SW_No = @swNo";
                SqlParameter[] checkParams = new SqlParameter[]
                {
                    new SqlParameter("@taskId", currentTaskId),
                    new SqlParameter("@swNo", swNo)
                };

                DataTable dtCheck = SqlHelper.ExecuteTable(checkSql, checkParams);

                if (Convert.ToInt32(dtCheck.Rows[0][0]) == 0)
                {
                    MessageBox.Show($"警告：资产编号【{swNo}】不在本次盘点清单中（可能是新增未登记资产或报废资产）！", "盘盈预警", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // 更新盘点状态为已盘点
                string updateSql = @"
                    UPDATE Inventory_Details 
                    SET Scan_Status = '已盘点', Scan_Time = GETDATE(), Operator = @operator 
                    WHERE Task_ID = @taskId AND SW_No = @swNo";

                SqlParameter[] updateParams = new SqlParameter[]
                {
                    new SqlParameter("@taskId", currentTaskId),
                    new SqlParameter("@swNo", swNo),
                    new SqlParameter("@operator", CurrentUser.RealName ?? "IT运维")
                };

                int rows = SqlHelper.ExecuteNonQuery(updateSql, updateParams);
                if (rows > 0)
                {
                    LoadInventoryData(); // 刷新数据与看板
                }
            }
        }

        // 🌟 5. 表格行背景色高亮（已盘点=浅绿，待盘点=浅黄）
        private void dgvInventory_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

            if (e.ColumnIndex == 0)
            {
                var statusValue = dgvInventory.Rows[e.RowIndex].Cells["盘点状态"].Value;
                if (statusValue != null)
                {
                    string status = statusValue.ToString();
                    if (status == "已盘点")
                    {
                        dgvInventory.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(230, 245, 230);
                    }
                    else if (status == "待盘点")
                    {
                        dgvInventory.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(255, 250, 210);
                    }
                    else if (status == "疑丢失")
                    {
                        dgvInventory.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(255, 220, 220); // 浅红色
                        dgvInventory.Rows[e.RowIndex].DefaultCellStyle.ForeColor = Color.Red;
                    }
                }
            }
        }

        // 🌟 6. 结束当前盘点任务
        private void btnFinishTask_Click(object sender, EventArgs e)
        {
            if (currentTaskId == 0) return;

            DialogResult result = MessageBox.Show("确定要归档结束当前盘点任务吗？归档后将不能继续扫码盘点。", "确认结束", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (result == DialogResult.Yes)
            {
                string updateSql = "UPDATE Inventory_Tasks SET STATUS = '已完成' WHERE Task_ID = @taskId";
                SqlHelper.ExecuteNonQuery(updateSql, new SqlParameter("@taskId", currentTaskId));

                MessageBox.Show("盘点任务已归档！", "提示");
                LoadTasksCombo();
            }
        }

        // 🌟 1. 右键悬停时高亮选中当前行
        private void dgvInventory_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                dgvInventory.ClearSelection();
                dgvInventory.Rows[e.RowIndex].Selected = true;
                dgvInventory.CurrentCell = dgvInventory.Rows[e.RowIndex].Cells[0];
            }
        }

        // 🌟 2. 右键菜单【一键修正责任人/部门】
        private void 一键修正责任人部门ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dgvInventory.CurrentRow == null) return;

            string swNo = dgvInventory.CurrentRow.Cells["资产编号"].Value.ToString();
            string oldOwner = dgvInventory.CurrentRow.Cells["责任人"].Value?.ToString() ?? "";

            // 弹出快捷输入框
            string newOwner = Microsoft.VisualBasic.Interaction.InputBox($"正在为设备【{swNo}】修正责任人：", "修正资产归属", oldOwner);
            if (string.IsNullOrEmpty(newOwner.Trim()) || newOwner == oldOwner) return;

            string newDept = Microsoft.VisualBasic.Interaction.InputBox($"请输入【{newOwner}】所在的新部门：", "修正使用部门", "ICT");

            // 更新主资产表 Assets_Master
            string updateSql = "UPDATE Assets_Master SET Owner_Chinese_Name = @owner, Department = @dept WHERE SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
        new SqlParameter("@owner", newOwner.Trim()),
        new SqlParameter("@dept", string.IsNullOrEmpty(newDept) ? "未分配" : newDept.Trim()),
        new SqlParameter("@swNo", swNo)
            };

            SqlHelper.ExecuteNonQuery(updateSql, parameters);

            // 记录一条历史日志
            SqlHelper.WriteLog(swNo, "盘点修正", $"盘点过程中修正责任人为:[{newOwner}]，部门:[{newDept}]", CurrentUser.RealName ?? "IT运维");

            MessageBox.Show("资产责任人与部门已修正！", "提示");
            LoadInventoryData(); // 刷新盘点界面
        }

        // 🌟 3. 右键菜单【标记为疑丢失/异常】
        private void 标记为疑丢失异常ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dgvInventory.CurrentRow == null) return;

            string swNo = dgvInventory.CurrentRow.Cells["资产编号"].Value.ToString();

            DialogResult result = MessageBox.Show($"确定要将设备【{swNo}】标记为【疑丢失/异常】吗？", "异常标记", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                string updateSql = "UPDATE Inventory_Details SET Scan_Status = '疑丢失', Scan_Time = GETDATE(), Operator = @operator WHERE Task_ID = @taskId AND SW_No = @swNo";
                SqlParameter[] parameters = new SqlParameter[]
                {
            new SqlParameter("@operator", CurrentUser.RealName ?? "IT运维"),
            new SqlParameter("@taskId", currentTaskId),
            new SqlParameter("@swNo", swNo)
                };

                SqlHelper.ExecuteNonQuery(updateSql, parameters);
                LoadInventoryData();
            }

        }
    }
}