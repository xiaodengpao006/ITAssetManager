using Microsoft.Data.SqlClient;
using Sunny.UI;
using System;
using System.Data;
using System.Drawing;
using System.Media;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormInventory : UIForm
    {
        private int currentTaskId = 0;
        private bool isCurrentTaskFinished = false; // 当前任务是否已归档

        public FormInventory()
        {
            InitializeComponent();
            this.Text = "IT 资产盘点管理中心";
            this.StartPosition = FormStartPosition.CenterParent;
            this.Width = 1100;
            this.Height = 700;
        }

        private void FormInventory_Load(object sender, EventArgs e)
        {
            UITheme.ApplyTheme(this);

            if (!CurrentUser.IsAdmin)
            {
                btnCreateTask.Enabled = false;
                btnFinishTask.Enabled = false;
                if (btnDeleteTask != null) btnDeleteTask.Enabled = false;
            }

            // 绑定回车事件，确保扫码畅通
            txtScanInput.KeyDown -= txtScanInput_KeyDown;
            txtScanInput.KeyDown += txtScanInput_KeyDown;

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
            else
            {
                currentTaskId = 0;
                dgvInventory.DataSource = null;
            }
        }

        // 下拉框切换任务
        private void cmbTasks_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbTasks.SelectedItem == null) return;

            string selectedText = cmbTasks.SelectedItem.ToString();
            currentTaskId = Convert.ToInt32(selectedText.Split('-')[0].Trim());

            // 判断任务是否已归档
            isCurrentTaskFinished = selectedText.Contains("[已完成]");

            if (isCurrentTaskFinished)
            {
                txtScanInput.Enabled = false;
                txtScanInput.Text = ""; // 归档批次锁定输入框
            }
            else
            {
                txtScanInput.Enabled = true;
                txtScanInput.Text = "";
            }

            LoadInventoryData();
            if (!isCurrentTaskFinished) txtScanInput.Focus();
        }

        // 🌟 2. 发起新的盘点批次
        private void btnCreateTask_Click(object sender, EventArgs e)
        {
            string taskName = Microsoft.VisualBasic.Interaction.InputBox("请输入新的盘点任务名称：", "发起新盘点", $"{DateTime.Now:yyyy年MM月} IT资产大盘点");

            if (string.IsNullOrEmpty(taskName.Trim())) return;

            string insertTaskSql = "INSERT INTO Inventory_Tasks (Task_Name, Created_By) VALUES (@name, @user); SELECT SCOPE_IDENTITY();";
            SqlParameter[] taskParams = new SqlParameter[]
            {
                new SqlParameter("@name", taskName.Trim()),
                new SqlParameter("@user", CurrentUser.RealName ?? "IT管理员")
            };

            DataTable dtResult = SqlHelper.ExecuteTable(insertTaskSql, taskParams);
            int newTaskId = Convert.ToInt32(dtResult.Rows[0][0]);

            // 快照装载全库未报废资产
            string insertDetailsSql = @"
                INSERT INTO Inventory_Details (Task_ID, SW_No, Scan_Status)
                SELECT @taskId, SW_No, '待盘点' 
                FROM Assets_Master 
                WHERE STATUS != 'Retired'";

            SqlHelper.ExecuteNonQuery(insertDetailsSql, new SqlParameter("@taskId", newTaskId));

            UIMessageBox.ShowSuccess($"盘点任务【{taskName}】发起成功！已载入待盘点资产。");
            LoadTasksCombo();
        }

        // 🌟 3. 加载盘点明细数据并刷新 KPI 看板
        private void LoadInventoryData()
        {
            if (currentTaskId == 0) return;

            string sql = @"
        SELECT 
        d.Detail_ID AS '明细ID',
        d.SW_No AS '资产编号',
        ISNULL(a.Owner_Chinese_Name, '未知/未登记') AS '姓名',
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

            // 刷新统计看板
            int total = dt.Rows.Count;
            int inventoried = dt.Select("盘点状态 = '已盘点'").Length;
            int pending = total - inventoried;

            lblTaskTotal.Text = $"💻 应盘总量：{total}";
            lblInventoried.Text = $"✅ 已盘点：{inventoried}";
            lblPending.Text = $"⏳ 待盘点：{pending}";
        }

        // 🌟 4. 核心：扫码/回车录入 (含盘盈自动补录逻辑)
        private void txtScanInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true; // 消除“叮”声

                if (isCurrentTaskFinished)
                {
                    SystemSounds.Hand.Play();
                    UIMessageBox.ShowWarning("当前盘点批次已归档结束，无法继续扫码！");
                    txtScanInput.Clear();
                    return;
                }

                string swNo = txtScanInput.Text.Trim();
                txtScanInput.Clear();

                if (string.IsNullOrEmpty(swNo) || currentTaskId == 0) return;

                // 检查设备是否在当前盘点列表中
                string checkSql = "SELECT COUNT(*) FROM Inventory_Details WHERE Task_ID = @taskId AND SW_No = @swNo";
                SqlParameter[] checkParams = new SqlParameter[]
                {
                    new SqlParameter("@taskId", currentTaskId),
                    new SqlParameter("@swNo", swNo)
                };

                DataTable dtCheck = SqlHelper.ExecuteTable(checkSql, checkParams);

                // 🌟【盘盈处理】：如果不在列表中，询问是否快捷补录加入
                if (Convert.ToInt32(dtCheck.Rows[0][0]) == 0)
                {
                    SystemSounds.Exclamation.Play();
                    if (UIMessageBox.ShowAsk($"资产【{swNo}】不在本次预设清单中。\n\n是否作为【盘盈资产】直接补录并标记为已盘点？"))
                    {
                        string addProfitSql = "INSERT INTO Inventory_Details (Task_ID, SW_No, Scan_Status, Scan_Time, Operator) VALUES (@taskId, @swNo, '已盘点', GETDATE(), @operator)";
                        SqlParameter[] profitParams = new SqlParameter[]
                        {
                            new SqlParameter("@taskId", currentTaskId),
                            new SqlParameter("@swNo", swNo),
                            new SqlParameter("@operator", CurrentUser.RealName ?? "IT运维")
                        };
                        SqlHelper.ExecuteNonQuery(addProfitSql, profitParams);
                        LoadInventoryData();
                    }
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
                    SystemSounds.Asterisk.Play();
                    LoadInventoryData();
                }
            }
        }

        // 🌟 5. 表格行渲染高亮
        private void dgvInventory_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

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
                    dgvInventory.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.FromArgb(255, 220, 220);
                    dgvInventory.Rows[e.RowIndex].DefaultCellStyle.ForeColor = Color.Red;
                }
            }
        }

        // 🌟 6. 右键菜单：【重置 / 撤销为待盘点】
        private void 重置为待盘点ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dgvInventory.CurrentRow == null || isCurrentTaskFinished) return;

            string swNo = dgvInventory.CurrentRow.Cells["资产编号"].Value.ToString();

            string updateSql = "UPDATE Inventory_Details SET Scan_Status = '待盘点', Scan_Time = NULL, Operator = NULL WHERE Task_ID = @taskId AND SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@taskId", currentTaskId),
                new SqlParameter("@swNo", swNo)
            };

            SqlHelper.ExecuteNonQuery(updateSql, parameters);
            LoadInventoryData();
        }

        // 🌟 7. 右键菜单：【从本次盘点中剔除 / 删除单条明细】
        private void 从本次盘点剔除ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dgvInventory.CurrentRow == null || isCurrentTaskFinished) return;

            string swNo = dgvInventory.CurrentRow.Cells["资产编号"].Value.ToString();

            if (UIMessageBox.ShowAsk($"确定要将设备【{swNo}】从本次盘点清单中彻底剔除吗？"))
            {
                string deleteSql = "DELETE FROM Inventory_Details WHERE Task_ID = @taskId AND SW_No = @swNo";
                SqlParameter[] parameters = new SqlParameter[]
                {
                    new SqlParameter("@taskId", currentTaskId),
                    new SqlParameter("@swNo", swNo)
                };

                SqlHelper.ExecuteNonQuery(deleteSql, parameters);
                UIMessageBox.ShowSuccess($"设备【{swNo}】已从清单中剔除！");
                LoadInventoryData();
            }
        }

        // 🌟 8.【新增功能】彻底删除整批盘点任务
        private void btnDeleteTask_Click(object sender, EventArgs e)
        {
            if (currentTaskId == 0) return;

            if (UIMessageBox.ShowAsk($"⚠️ 警告：确定要删除当前的整个盘点批次（Task_ID: {currentTaskId}）及其所有明细吗？删除后不可恢复！"))
            {
                // 先删明细，再删主任务
                string deleteDetailsSql = "DELETE FROM Inventory_Details WHERE Task_ID = @taskId";
                string deleteTaskSql = "DELETE FROM Inventory_Tasks WHERE Task_ID = @taskId";

                SqlParameter param = new SqlParameter("@taskId", currentTaskId);
                SqlHelper.ExecuteNonQuery(deleteDetailsSql, param);
                SqlHelper.ExecuteNonQuery(deleteTaskSql, new SqlParameter("@taskId", currentTaskId));

                UIMessageBox.ShowSuccess("该盘点任务已彻底删除！");
                LoadTasksCombo();
            }
        }

        // 🌟 9. 右键修正责任人部门
        private void 一键修正责任人部门ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dgvInventory.CurrentRow == null || isCurrentTaskFinished) return;

            string swNo = dgvInventory.CurrentRow.Cells["资产编号"].Value.ToString();
            string oldOwner = dgvInventory.CurrentRow.Cells["姓名"].Value?.ToString() ?? "";

            string newOwner = Microsoft.VisualBasic.Interaction.InputBox($"正在为设备【{swNo}】修正责任人：", "修正资产归属", oldOwner);
            if (string.IsNullOrEmpty(newOwner.Trim()) || newOwner == oldOwner) return;

            string newDept = Microsoft.VisualBasic.Interaction.InputBox($"请输入【{newOwner}】所在的新部门：", "修正使用部门", "ICT");

            string updateSql = "UPDATE Assets_Master SET Owner_Chinese_Name = @owner, Department = @dept WHERE SW_No = @swNo";
            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@owner", newOwner.Trim()),
                new SqlParameter("@dept", string.IsNullOrEmpty(newDept) ? "未分配" : newDept.Trim()),
                new SqlParameter("@swNo", swNo)
            };

            SqlHelper.ExecuteNonQuery(updateSql, parameters);
            SqlHelper.WriteLog(swNo, "盘点修正", $"盘点修正责任人为:[{newOwner}]，部门:[{newDept}]", CurrentUser.RealName ?? "IT运维");

            UIMessageBox.ShowSuccess("资产责任人与部门已修正！");
            LoadInventoryData();
        }

        // 🌟 10. 标记为疑丢失/异常
        private void 标记为疑丢失异常ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dgvInventory.CurrentRow == null || isCurrentTaskFinished) return;

            string swNo = dgvInventory.CurrentRow.Cells["资产编号"].Value.ToString();

            if (UIMessageBox.ShowAsk($"确定要将设备【{swNo}】标记为【疑丢失/异常】吗？"))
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

        private void btnFinishTask_Click(object sender, EventArgs e)
        {
            if (currentTaskId == 0) return;

            if (UIMessageBox.ShowAsk("确定要归档结束当前盘点任务吗？归档后将不能继续扫码盘点。"))
            {
                string updateSql = "UPDATE Inventory_Tasks SET STATUS = '已完成' WHERE Task_ID = @taskId";
                SqlHelper.ExecuteNonQuery(updateSql, new SqlParameter("@taskId", currentTaskId));

                UIMessageBox.ShowSuccess("盘点任务已成功归档！");
                LoadTasksCombo();
            }
        }

        private void dgvInventory_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                dgvInventory.ClearSelection();
                dgvInventory.Rows[e.RowIndex].Selected = true;
                dgvInventory.CurrentCell = dgvInventory.Rows[e.RowIndex].Cells[0];
            }
        }

        private void btnExportReport_Click(object sender, EventArgs e)
        {
            if (dgvInventory.Rows.Count == 0)
            {
                UIMessageBox.ShowWarning("当前无盘点数据可供导出！");
                return;
            }

            SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "CSV 文件 (*.csv)|*.csv",
                FileName = $"IT资产盘点报告_Task{currentTaskId}_{DateTime.Now:yyyyMMdd}.csv"
            };

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    using (var sw = new System.IO.StreamWriter(sfd.FileName, false, System.Text.Encoding.UTF8))
                    {
                        string headers = "";
                        for (int i = 0; i < dgvInventory.Columns.Count; i++)
                        {
                            headers += dgvInventory.Columns[i].HeaderText + ",";
                        }
                        sw.WriteLine(headers.TrimEnd(','));

                        for (int i = 0; i < dgvInventory.Rows.Count; i++)
                        {
                            if (dgvInventory.Rows[i].IsNewRow) continue;
                            string rowData = "";
                            for (int j = 0; j < dgvInventory.Columns.Count; j++)
                            {
                                string val = dgvInventory.Rows[i].Cells[j].Value?.ToString() ?? "";
                                rowData += val.Replace(",", "，") + ",";
                            }
                            sw.WriteLine(rowData.TrimEnd(','));
                        }
                    }
                    UIMessageBox.ShowSuccess("盘点分析报告导出成功！");
                }
                catch (Exception ex)
                {
                    UIMessageBox.ShowError("导出失败，原因：" + ex.Message);
                }
            }
        }
    }
}