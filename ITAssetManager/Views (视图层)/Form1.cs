using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class Form1 : Form
    {
        // 实例化仓储层
        private readonly AssetRepository _assetRepository = new AssetRepository();

        public Form1()
        {
            InitializeComponent();
        }

        // 🌟 改造1：全异步的数据加载方法，彻底告别界面卡顿
        private async Task LoadDataAsync()
        {
            try
            {
                // 1. 查询开始，禁用搜索按钮，防止重复点击
                button1.Enabled = false;
                button2.Enabled = false;

                dataGridView1.SuspendLayout();

                // 获取 UI 控件参数
                string site = cmbSiteFilter.SelectedIndex > 0 ? cmbSiteFilter.Text : "";
                string dept = cmbDeptFilter.SelectedIndex > 0 ? cmbDeptFilter.Text : "";
                string type = cmbTypeFilter.SelectedIndex > 0 ? cmbTypeFilter.Text : "";
                string status = cmbStatusFilter.SelectedIndex > 0 ? cmbStatusFilter.Text : "";
                bool? showRetired = chkShowRetired?.Checked;
                string searchKey = textBox1.Text.Trim();

                // 🌟 重新加上这一行：定义 dt 并从后台获取数据
                DataTable dt = await Task.Run(() =>
                    _assetRepository.GetFilteredAssets(site, dept, type, status, showRetired, searchKey)
                );

                // 绑定数据到表格
                dataGridView1.DataSource = dt;
                dataGridView1.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.DisplayedCells);
            }
            catch (Exception ex)
            {
                MessageBox.Show("查询失败：" + ex.Message, "报错");
            }
            finally
            {
                dataGridView1.ResumeLayout();

                // 2. 无论成功还是失败，最后都重新启用按钮
                button1.Enabled = true;
                button2.Enabled = true;
            }

            await UpdateKpiCardsAsync();
        }

        // 🌟 改造2：原生高性能事件，只给屏幕能看到的行染色
        private void dataGridView1_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (dataGridView1.Columns[e.ColumnIndex].Name == "状态" && e.Value != null)
            {
                string status = e.Value.ToString();
                DataGridViewCellStyle style = e.CellStyle;

                if (status == "Retired" || status == "报废")
                {
                    style.BackColor = Color.FromArgb(255, 230, 230); // 浅红
                    style.ForeColor = Color.Gray;
                }
                else if (status == "In Stock" || status == "闲置" || status == "库存")
                {
                    style.BackColor = Color.FromArgb(255, 250, 205); // 浅黄
                    style.ForeColor = Color.Black;
                }
                else if (status == "In Use" || status == "在使用")
                {
                    style.BackColor = Color.FromArgb(235, 247, 235); // 浅绿
                    style.ForeColor = Color.Black;
                }
                else if (status == "Spare" || status == "备用")
                {
                    style.BackColor = Color.FromArgb(220, 240, 255); // 浅蓝
                    style.ForeColor = Color.Black;
                }
                else if (status == "In Repair" || status == "维修中" || status == "借出")
                {
                    style.BackColor = Color.FromArgb(255, 224, 178); // 浅橙
                    style.ForeColor = Color.Black;
                }
            }
        }

        // 保持原有的智能定位逻辑，已升级为异步
        private async Task ReloadAndRestorePositionAsync()
        {
            if (dataGridView1.CurrentRow == null)
            {
                await LoadDataAsync();
                return;
            }

            string targetSwNo = dataGridView1.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";
            DataGridViewColumn sortedColumn = dataGridView1.SortedColumn;
            System.Windows.Forms.SortOrder sortOrder = dataGridView1.SortOrder;

            await LoadDataAsync();

            if (sortedColumn != null && sortOrder != System.Windows.Forms.SortOrder.None)
            {
                System.ComponentModel.ListSortDirection direction = (sortOrder == System.Windows.Forms.SortOrder.Ascending)
                    ? System.ComponentModel.ListSortDirection.Ascending
                    : System.ComponentModel.ListSortDirection.Descending;

                dataGridView1.Sort(dataGridView1.Columns[sortedColumn.Name], direction);
            }

            if (!string.IsNullOrEmpty(targetSwNo))
            {
                foreach (DataGridViewRow row in dataGridView1.Rows)
                {
                    if (row.Cells["资产编号"].Value?.ToString() == targetSwNo)
                    {
                        dataGridView1.ClearSelection();
                        row.Selected = true;
                        dataGridView1.CurrentCell = row.Cells[0];

                        if (row.Index >= 0 && row.Index < dataGridView1.Rows.Count)
                        {
                            dataGridView1.FirstDisplayedScrollingRowIndex = row.Index;
                        }
                        break;
                    }
                }
            }
        }

        private async void button1_Click(object sender, EventArgs e)
        {
            await LoadDataAsync();
        }

        private void 输入姓名_Click(object sender, EventArgs e)
        {
        }

        private async void textBox1_KeyDown(object sender, KeyEventArgs e)
        {
            // 监听回车键
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true; // 阻止系统的“叮~”一声报错提示音
                await LoadDataAsync();     // 直接触发查询
            }
        }

        private async void button2_Click(object sender, EventArgs e)
        {
            string searchKeyword = textBox1.Text.Trim();

            if (string.IsNullOrEmpty(searchKeyword))
            {
                MessageBox.Show("请输入你要搜索的名字哦！", "提示");
                return;
            }

            try
            {
                // 使用 Repository 异步查询
                DataTable dt = await Task.Run(() => _assetRepository.GetAssetsByName(searchKeyword));
                dataGridView1.DataSource = dt;

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show($"没有找到关于【{searchKeyword}】的设备记录。", "查询结果");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("查询出错啦：" + ex.Message, "系统提示");
            }
        }

        private async void button3_Click(object sender, EventArgs e)
        {
            Form2 addForm = new Form2();
            addForm.ShowDialog();
            await LoadDataAsync();
        }

        private async void 编辑此设备ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null) return;

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value.ToString();
            Form3 editForm = new Form3(swNo);
            editForm.ShowDialog();

            await ReloadAndRestorePositionAsync();
        }

        private async void dataGridView1_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            string swNo = dataGridView1.Rows[e.RowIndex].Cells["资产编号"].Value.ToString();
            Form3 editForm = new Form3(swNo);
            editForm.ShowDialog();

            await ReloadAndRestorePositionAsync();
        }

        private async void 一键报废ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null)
            {
                MessageBox.Show("请先选中一台你要报废的设备！", "提示");
                return;
            }

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value.ToString();
            string owner = dataGridView1.CurrentRow.Cells["姓名"].Value.ToString();

            DialogResult result = MessageBox.Show($"你确定要将【{owner}】名下的设备【{swNo}】作废吗？",
                                                  "报废确认",
                                                  MessageBoxButtons.YesNo,
                                                  MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                try
                {
                    string sql = "UPDATE Assets_Master SET STATUS = 'Retired' WHERE SW_No = @swNo";
                    SqlParameter param = new SqlParameter("@swNo", swNo);

                    int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(sql, param));
                    if (rows > 0)
                    {
                        await Task.Run(() => SqlHelper.WriteLog(swNo, "设备报废", "管理员办理设备报废操作", CurrentUser.RealName ?? "IT管理员"));
                        MessageBox.Show("操作成功！该设备已标记为报废。", "成功");
                        await LoadDataAsync();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("状态更新失败：" + ex.Message, "系统错误");
                }
            }
        }

        private void contextMenuStrip1_Opening(object sender, System.ComponentModel.CancelEventArgs e)
        {
        }

        private void button4_Click(object sender, EventArgs e)
        {
            if (dataGridView1.Rows.Count == 0)
            {
                MessageBox.Show("当前表格中没有数据可以导出！", "提示");
                return;
            }

            SaveFileDialog sfd = new SaveFileDialog();
            sfd.Filter = "CSV 表格文件 (*.csv)|*.csv";
            sfd.FileName = "IT资产台账导出_" + DateTime.Now.ToString("yyyyMMdd");

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    using (System.IO.StreamWriter sw = new System.IO.StreamWriter(sfd.FileName, false, System.Text.Encoding.UTF8))
                    {
                        string headers = "";
                        for (int i = 0; i < dataGridView1.Columns.Count; i++)
                        {
                            headers += dataGridView1.Columns[i].HeaderText + ",";
                        }
                        sw.WriteLine(headers.TrimEnd(','));

                        for (int i = 0; i < dataGridView1.Rows.Count; i++)
                        {
                            if (dataGridView1.Rows[i].IsNewRow) continue;

                            string rowData = "";
                            for (int j = 0; j < dataGridView1.Columns.Count; j++)
                            {
                                string cellValue = dataGridView1.Rows[i].Cells[j].Value?.ToString() ?? "";
                                cellValue = cellValue.Replace(",", "，");
                                rowData += cellValue + ",";
                            }
                            sw.WriteLine(rowData.TrimEnd(','));
                        }
                    }

                    MessageBox.Show("数据导出成功！快去双击打开看看吧！", "成功");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败！请确保你想覆盖的 Excel 文件没有被处于打开状态。\n错误信息：" + ex.Message, "系统错误");
                }
            }
        }

        private async void chkShowRetired_CheckedChanged(object sender, EventArgs e)
        {
            await LoadDataAsync();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            this.KeyPreview = true;
            this.KeyDown += Form1_KeyDown;

            // 绑定按需染色事件
            this.dataGridView1.CellFormatting += new DataGridViewCellFormattingEventHandler(this.dataGridView1_CellFormatting);

            // 开启双缓冲
            Type dgvType = dataGridView1.GetType();
            System.Reflection.PropertyInfo pi = dgvType.GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            pi.SetValue(dataGridView1, true, null);

            this.Text = $"BGX IT 资产管理系统 - 当前登录：{CurrentUser.RealName} ({CurrentUser.Role})";

            InitFilterCombos();
            InitModernUI(); // 初始化美化界面

            btnUserMgmt.Visible = CurrentUser.IsAdmin;
            if (!CurrentUser.IsAdmin)
            {
                button3.Enabled = false;
                编辑此设备ToolStripMenuItem.Visible = false;
                一键报废ToolStripMenuItem.Visible = false;
            }

            this.textBox1.KeyDown += new KeyEventHandler(this.textBox1_KeyDown);
        }

        // 🌟 新增：窗口正式显示出来后，再开始加载数据
        private async void Form1_Shown(object sender, EventArgs e)
        {
            await LoadDataAsync();
        }

        private void Form1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F5)
            {
                btnResetFilter_Click(sender, e);
            }
        }

        private void dataGridView1_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
        }

        private async Task UpdateKpiCardsAsync()
        {
            try
            {
                DataTable dt = await Task.Run(() => _assetRepository.GetKpiStatistics());

                if (dt.Rows.Count > 0)
                {
                    DataRow row = dt.Rows[0];

                    // 采用更精简的字样，强化关键数字
                    lblTotal.Text = $"💻 资产总量：{row["Total"]} 台";
                    lblInUse.Text = $"✅ 在用：{row["InUseCount"]} ";
                    lblInStock.Text = $"📦 闲置：{row["InStockCount"]} ";

                    if (lblSpare != null)
                    {
                        lblSpare.Text = $"🛠️ 备用：{row["SpareCount"]} ";
                    }

                    lblRetired.Text = $"❌ 报废：{row["RetiredCount"]} ";
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("KPI 统计失败：" + ex.Message);
            }
        }

        private void dataGridView1_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                dataGridView1.ClearSelection();
                dataGridView1.Rows[e.RowIndex].Selected = true;
                dataGridView1.CurrentCell = dataGridView1.Rows[e.RowIndex].Cells[0];
            }
        }

        private void 查看变更履历ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null)
            {
                MessageBox.Show("请先选中一台设备！", "提示");
                return;
            }

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value.ToString();
            FormLogHistory logForm = new FormLogHistory(swNo);
            logForm.ShowDialog();
        }

        private async void 办理设备转移ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null)
            {
                MessageBox.Show("请先选中需要转移的设备！", "提示");
                return;
            }

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value.ToString();

            FormTransfer transferForm = new FormTransfer(swNo);
            if (transferForm.ShowDialog() == DialogResult.OK)
            {
                await LoadDataAsync();
            }
        }

        private async void btnBatchImport_Click(object sender, EventArgs e)
        {
            FormImport importForm = new FormImport();
            if (importForm.ShowDialog() == DialogResult.OK)
            {
                await LoadDataAsync();
            }
        }

        private void InitFilterCombos()
        {
            cmbSiteFilter.Items.Clear();
            cmbSiteFilter.Items.Add("全部厂区");
            cmbSiteFilter.Items.Add("BGX");
            cmbSiteFilter.SelectedIndex = 0;

            cmbDeptFilter.Items.Clear();
            cmbDeptFilter.Items.Add("全部部门");
            string[] depts = new string[] {
            "ADM", "Buyer", "CS", "Customs", "EHS", "Facility", "HR", "ICT", "ME",
            "MJ-PROD", "PC-PROD", "PMC", "PROD", "Production", "QA", "Shopping", "SMT", "Sourcing", "WH"};
            cmbDeptFilter.Items.AddRange(depts);
            cmbDeptFilter.SelectedIndex = 0;

            cmbTypeFilter.Items.Clear();
            cmbTypeFilter.Items.Add("全部类型");
            cmbTypeFilter.Items.Add("Desktop");
            cmbTypeFilter.Items.Add("Laptop");
            cmbTypeFilter.Items.Add("Server");
            cmbTypeFilter.SelectedIndex = 0;

            cmbStatusFilter.Items.Clear();
            cmbStatusFilter.Items.Add("全部状态");
            cmbStatusFilter.Items.Add("In Use");
            cmbStatusFilter.Items.Add("In Stock");
            cmbStatusFilter.Items.Add("Spare");
            cmbStatusFilter.Items.Add("In Repair");
            cmbStatusFilter.Items.Add("Borrowed");
            cmbStatusFilter.Items.Add("Retired");
            cmbStatusFilter.SelectedIndex = 0;
        }

        private async void FilterCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            await LoadDataAsync();
        }

        private async void btnResetFilter_Click(object sender, EventArgs e)
        {
            cmbSiteFilter.SelectedIndex = 0;
            cmbDeptFilter.SelectedIndex = 0;
            cmbTypeFilter.SelectedIndex = 0;
            cmbStatusFilter.SelectedIndex = 0;
            textBox1.Clear();

            await LoadDataAsync();
        }

        private void btnChangePwd_Click_1(object sender, EventArgs e)
        {
            FormChangePassword pwdForm = new FormChangePassword();
            pwdForm.ShowDialog();
        }

        private void btnUserMgmt_Click(object sender, EventArgs e)
        {
            FormUserManagement userForm = new FormUserManagement();
            userForm.ShowDialog();
        }

        private void 打印导出资产标签ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null)
            {
                MessageBox.Show("请先选中一台设备！", "提示");
                return;
            }

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value.ToString();

            FormQrCode qrForm = new FormQrCode(swNo);
            qrForm.ShowDialog();
        }

        private void btnKnowledgeBase_Click_1(object sender, EventArgs e)
        {
            FormKnowledgeBase kbForm = new FormKnowledgeBase();
            kbForm.ShowDialog();
        }

        private void 登记设备报修ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null) return;
            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value.ToString();

            FormWorkOrder orderForm = new FormWorkOrder(swNo);
            orderForm.ShowDialog();
        }

        private void btnInventoryMgmt_Click(object sender, EventArgs e)
        {
            FormInventory invForm = new FormInventory();
            invForm.ShowDialog();
        }

        private void InitModernUI()
        {
            // 1. 全局字体优化 (替换默认的宋体)
            this.Font = new Font("微软雅黑", 9.5F, FontStyle.Regular);

            // 2. 表格基础设置：去边框、改白底
            dataGridView1.BackgroundColor = Color.White;
            dataGridView1.BorderStyle = BorderStyle.None;

            // 3. 隐藏最左侧无用的空白列 (Row Headers)
            dataGridView1.RowHeadersVisible = false;

            // 4. 网格线弱化：改为浅灰色的单横线，看起来更像现代 Web 表格
            dataGridView1.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dataGridView1.GridColor = Color.FromArgb(230, 230, 230);

            // 5. 行高加宽，让数据透气
            dataGridView1.RowTemplate.Height = 35;

            // 6. 禁用默认列头样式，启用自定义现代化列头
            dataGridView1.EnableHeadersVisualStyles = false;
            dataGridView1.ColumnHeadersHeight = 40;
            dataGridView1.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            // 设计列头样式
            DataGridViewCellStyle headerStyle = new DataGridViewCellStyle();
            headerStyle.BackColor = Color.FromArgb(245, 247, 250); // 浅蓝灰背景
            headerStyle.ForeColor = Color.FromArgb(51, 51, 51); // 深灰字体
            headerStyle.Font = new Font("微软雅黑", 10F, FontStyle.Bold); // 列头加粗
            headerStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            dataGridView1.ColumnHeadersDefaultCellStyle = headerStyle;

            // 7. 单元格文本样式优化
            dataGridView1.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0, 120, 215); // 经典 Win10 蓝
            dataGridView1.DefaultCellStyle.SelectionForeColor = Color.White;
            dataGridView1.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dataGridView1.DefaultCellStyle.Padding = new Padding(8, 0, 0, 0); // 增加左侧内边距，文字不再死死贴边

            // ... 你之前写的 DataGridView 美化代码保持不变

            // 🌟 在末尾加上这一句，瞬间美化所有按钮
            ApplyButtonStyles();
        }

        private void ApplyButtonStyles()
        {
            // 1. 设置主按钮（高亮科技蓝）
            SetPrimaryButton(button3, Color.FromArgb(0, 120, 215));   // 新增设备
            SetPrimaryButton(button1, Color.FromArgb(0, 120, 215));   // 一键查询

            // 2. 设置次要按钮（白底灰色边框，鼠标悬停手势）
            SetSecondaryButton(button4);            // 导出报表
            SetSecondaryButton(btnBatchImport);     // 批量导入
            SetSecondaryButton(btnKnowledgeBase);    // 故障知识
            SetSecondaryButton(btnResetFilter);     // 重置筛选
            SetSecondaryButton(btnInventoryMgmt);   // 资产盘点
            SetSecondaryButton(btnUserMgmt);        // 账号管理
            SetSecondaryButton(btnChangePwd);       // 修改密码
        }

        // 主按钮样式封装
        private void SetPrimaryButton(Button btn, Color bg)
        {
            if (btn == null) return;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0; // 去掉生硬的 3D 边框
            btn.BackColor = bg;
            btn.ForeColor = Color.White; // 白字
            btn.Font = new Font("微软雅黑", 9.5F, FontStyle.Bold);
            btn.Cursor = Cursors.Hand; // 鼠标移上去变成手势
        }

        // 次要按钮样式封装
        private void SetSecondaryButton(Button btn)
        {
            if (btn == null) return;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderColor = Color.FromArgb(200, 200, 200); // 细灰边框
            btn.FlatAppearance.BorderSize = 1;
            btn.BackColor = Color.White;
            btn.ForeColor = Color.FromArgb(51, 51, 51);
            btn.Font = new Font("微软雅黑", 9F, FontStyle.Regular);
            btn.Cursor = Cursors.Hand;
        }

    }
}