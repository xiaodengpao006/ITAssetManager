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
        private readonly InventoryRepository _inventoryRepository = new InventoryRepository();
        private int currentTaskId = 0;
        private bool isCurrentTaskFinished = false; // 当前任务是否已归档

        public FormInventory()
        {
            InitializeComponent();
            this.Text = "IT 资产盘点管理中心";
            this.StartPosition = FormStartPosition.CenterParent;
        }

        private async void FormInventory_Load(object sender, EventArgs e)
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

            await LoadTasksComboAsync();
        }

        // 🌟 1. 加载所有盘点任务列表到下拉框
        private async Task LoadTasksComboAsync()
        {
            cmbTasks.Items.Clear();
            DataTable dt = await _inventoryRepository.GetTasksAsync();

            if (dt != null && dt.Rows.Count > 0)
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
        private async void cmbTasks_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbTasks.SelectedItem == null) return;

            string selectedText = cmbTasks.SelectedItem.ToString() ?? "";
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

            await LoadInventoryDataAsync();
            if (!isCurrentTaskFinished) txtScanInput.Focus();
        }

        // 🌟 2. 发起新的盘点批次
        private async void btnCreateTask_Click(object sender, EventArgs e)
        {
            string taskName = Microsoft.VisualBasic.Interaction.InputBox("请输入新的盘点任务名称：", "发起新盘点", $"{DateTime.Now:yyyy年MM月} IT资产大盘点");

            if (string.IsNullOrEmpty(taskName.Trim())) return;

            btnCreateTask.Enabled = false;

            try
            {
                int newTaskId = await _inventoryRepository.CreateTaskAsync(
                    taskName.Trim(),
                    CurrentUser.RealName ?? "IT管理员"
                );

                if (newTaskId > 0)
                {
                    UIMessageBox.ShowSuccess($"盘点任务【{taskName}】发起成功！已载入待盘点资产。");
                    await LoadTasksComboAsync();
                }
            }
            catch (Exception ex)
            {
                UIMessageBox.ShowError("发起新盘点失败：" + ex.Message);
            }
            finally
            {
                btnCreateTask.Enabled = true;
            }
        }

        // 🌟 3. 加载盘点明细数据并刷新 KPI 看板
        private async Task LoadInventoryDataAsync()
        {
            if (currentTaskId == 0) return;

            DataTable dt = await _inventoryRepository.GetInventoryDetailsAsync(currentTaskId);
            dgvInventory.DataSource = dt;

            if (dt != null)
            {
                int total = dt.Rows.Count;
                int inventoried = dt.Select("盘点状态 = '已盘点'").Length;
                int pending = total - inventoried;

                lblTaskTotal.Text = $"应盘总量：{total}";
                lblInventoried.Text = $"已盘点：{inventoried}";
                lblPending.Text = $"待盘点：{pending}";
            }
        }

        // 🌟 4. 核心：扫码/回车录入 (含盘盈自动补录逻辑)
        private async void txtScanInput_KeyDown(object? sender, KeyEventArgs e)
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

                bool exists = await _inventoryRepository.IsAssetInTaskAsync(currentTaskId, swNo);

                // 🌟【盘盈处理】：如果不在列表中，询问是否快捷补录加入
                if (!exists)
                {
                    SystemSounds.Exclamation.Play();
                    if (UIMessageBox.ShowAsk($"资产【{swNo}】不在本次预设清单中。\n\n是否作为【盘盈资产】直接补录并标记为已盘点？"))
                    {
                        await _inventoryRepository.AddProfitAssetAsync(
                            currentTaskId,
                            swNo,
                            CurrentUser.RealName ?? "IT运维"
                        );
                        await LoadInventoryDataAsync();
                    }
                    return;
                }

                bool success = await _inventoryRepository.MarkInventoriedAsync(
                    currentTaskId,
                    swNo,
                    CurrentUser.RealName ?? "IT运维"
                );

                if (success)
                {
                    SystemSounds.Asterisk.Play();
                    await LoadInventoryDataAsync();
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
                string status = statusValue.ToString() ?? "";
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
        private async void 重置为待盘点ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dgvInventory.CurrentRow == null || isCurrentTaskFinished) return;

            string swNo = dgvInventory.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";

            bool success = await _inventoryRepository.ResetToPendingAsync(currentTaskId, swNo);
            if (success)
            {
                await LoadInventoryDataAsync();
            }
        }

        // 🌟 7. 右键菜单：【从本次盘点中剔除 / 删除单条明细】
        private async void 从本次盘点剔除ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dgvInventory.CurrentRow == null || isCurrentTaskFinished) return;

            string swNo = dgvInventory.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";

            if (UIMessageBox.ShowAsk($"确定要将设备【{swNo}】从本次盘点清单中彻底剔除吗？"))
            {
                bool success = await _inventoryRepository.RemoveDetailAsync(currentTaskId, swNo);
                if (success)
                {
                    UIMessageBox.ShowSuccess($"设备【{swNo}】已从清单中剔除！");
                    await LoadInventoryDataAsync();
                }
            }
        }

        // 🌟 8.【新增功能】彻底删除整批盘点任务
        private async void btnDeleteTask_Click(object sender, EventArgs e)
        {
            if (currentTaskId == 0) return;

            if (UIMessageBox.ShowAsk($"⚠️ 警告：确定要删除当前的整个盘点批次（Task_ID: {currentTaskId}）及其所有明细吗？删除后不可恢复！"))
            {
                bool success = await _inventoryRepository.DeleteTaskBatchAsync(currentTaskId);
                if (success)
                {
                    UIMessageBox.ShowSuccess("该盘点任务已彻底删除！");
                    await LoadTasksComboAsync();
                }
            }
        }

        // 🌟 9. 右键修正责任人部门
        private async void 一键修正责任人部门ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dgvInventory.CurrentRow == null || isCurrentTaskFinished) return;

            string swNo = dgvInventory.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";
            string oldOwner = dgvInventory.CurrentRow.Cells["姓名"].Value?.ToString() ?? "";

            string newOwner = Microsoft.VisualBasic.Interaction.InputBox($"正在为设备【{swNo}】修正责任人：", "修正资产归属", oldOwner);
            if (string.IsNullOrEmpty(newOwner.Trim()) || newOwner == oldOwner) return;

            string newDept = Microsoft.VisualBasic.Interaction.InputBox($"请输入【{newOwner}】所在的新部门：", "修正使用部门", "ICT");

            bool success = await _inventoryRepository.CorrectOwnerAndDeptAsync(
                swNo,
                newOwner.Trim(),
                string.IsNullOrEmpty(newDept) ? "未分配" : newDept.Trim(),
                CurrentUser.RealName ?? "IT运维"
            );

            if (success)
            {
                UIMessageBox.ShowSuccess("资产责任人与部门已修正！");
                await LoadInventoryDataAsync();
            }
        }

        // 🌟 10. 标记为疑丢失/异常
        private async void 标记为疑丢失异常ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dgvInventory.CurrentRow == null || isCurrentTaskFinished) return;

            string swNo = dgvInventory.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";

            if (UIMessageBox.ShowAsk($"确定要将设备【{swNo}】标记为【疑丢失/异常】吗？"))
            {
                bool success = await _inventoryRepository.MarkMissingAsync(
                    currentTaskId,
                    swNo,
                    CurrentUser.RealName ?? "IT运维"
                );

                if (success)
                {
                    await LoadInventoryDataAsync();
                }
            }
        }

        private async void btnFinishTask_Click(object sender, EventArgs e)
        {
            if (currentTaskId == 0) return;

            if (UIMessageBox.ShowAsk("确定要归档结束当前盘点任务吗？归档后将不能继续扫码盘点。"))
            {
                bool success = await _inventoryRepository.FinishTaskAsync(currentTaskId);
                if (success)
                {
                    UIMessageBox.ShowSuccess("盘点任务已成功归档！");
                    await LoadTasksComboAsync();
                }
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
            DialogHelper.PrepareSave(sfd);

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                DialogHelper.Remember(sfd);
                try
                {
                    using (var sw = new System.IO.StreamWriter(sfd.FileName, false, CsvUtils.Utf8Bom))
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