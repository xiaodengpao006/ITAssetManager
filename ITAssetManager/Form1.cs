using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
        }

        private void LoadData()
        {
            try
            {
                // 🌟 核心修改：重新编排 SQL 列顺序！最常看的字段放在最前面
                string sql = @"
    SELECT 
        SW_No AS '资产编号', 
        Owner_Chinese_Name AS '责任人', 
        Department AS '使用部门', 
        Host_Name AS '主机名', 
        STATUS AS '状态', 
        Device_Type AS '设备类型', 
        Site AS '厂区', 
        Brand AS '品牌', 
        Model AS '型号',
        [Host_SN] AS '序列号', 
        Processor AS '处理器', 
        RAM AS '内存', 
        Hard_disk AS '硬盘', 
        OS AS '操作系统', 
        Antivirus AS '防毒软件', 
        Buy_Date AS '购买日期', 
        UpdatedAt AS '最后修改时间'
    FROM Assets_Master 
    WHERE 1=1";

                List<SqlParameter> paramList = new List<SqlParameter>();

                // 厂区筛选
                if (cmbSiteFilter.SelectedIndex > 0 && !string.IsNullOrEmpty(cmbSiteFilter.Text))
                {
                    sql += " AND Site = @site";
                    paramList.Add(new SqlParameter("@site", cmbSiteFilter.Text));
                }

                // 部门筛选
                if (cmbDeptFilter.SelectedIndex > 0 && !string.IsNullOrEmpty(cmbDeptFilter.Text))
                {
                    sql += " AND Department = @dept";
                    paramList.Add(new SqlParameter("@dept", cmbDeptFilter.Text));
                }

                // 设备类型筛选
                if (cmbTypeFilter.SelectedIndex > 0 && !string.IsNullOrEmpty(cmbTypeFilter.Text))
                {
                    sql += " AND Device_Type = @devType";
                    paramList.Add(new SqlParameter("@devType", cmbTypeFilter.Text));
                }

                // 状态筛选
                if (cmbStatusFilter.SelectedIndex > 0 && !string.IsNullOrEmpty(cmbStatusFilter.Text))
                {
                    sql += " AND STATUS = @status";
                    paramList.Add(new SqlParameter("@status", cmbStatusFilter.Text));
                }
                else if (chkShowRetired != null && chkShowRetired.Checked == false)
                {
                    sql += " AND STATUS != 'Retired'";
                }

                // 责任人关键字查询
                string searchKey = textBox1.Text.Trim();
                if (!string.IsNullOrEmpty(searchKey) && searchKey != "输入责任人姓名")
                {
                    sql += " AND Owner_Chinese_Name LIKE @name";
                    paramList.Add(new SqlParameter("@name", "%" + searchKey + "%"));
                }

                DataTable dt = SqlHelper.ExecuteTable(sql, paramList.ToArray());
                dataGridView1.DataSource = dt;

                // 自动缩紧无用空白列
                dataGridView1.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.DisplayedCells);

                // 🌟 扩充后的状态高亮染色
                foreach (DataGridViewRow row in dataGridView1.Rows)
                {
                    if (row.IsNewRow) continue;
                    var statusValue = row.Cells["状态"].Value;
                    if (statusValue != null && statusValue != DBNull.Value)
                    {
                        string status = statusValue.ToString();
                        if (status == "Retired" || status == "报废")
                        {
                            row.DefaultCellStyle.BackColor = Color.FromArgb(255, 230, 230); // 浅红
                            row.DefaultCellStyle.ForeColor = Color.Gray;
                        }
                        else if (status == "In Stock" || status == "闲置" || status == "库存")
                        {
                            row.DefaultCellStyle.BackColor = Color.FromArgb(255, 250, 205); // 浅黄 (库存/闲置)
                            row.DefaultCellStyle.ForeColor = Color.Black;
                        }
                        else if (status == "In Use" || status == "在使用")
                        {
                            row.DefaultCellStyle.BackColor = Color.FromArgb(235, 247, 235); // 浅绿 (在使用)
                            row.DefaultCellStyle.ForeColor = Color.Black;
                        }
                        else if (status == "In Repair" || status == "维修中" || status == "借出")
                        {
                            row.DefaultCellStyle.BackColor = Color.FromArgb(255, 224, 178); // 浅橙 (维修/借出)
                            row.DefaultCellStyle.ForeColor = Color.Black;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("查询失败：" + ex.Message, "报错");
            }

            UpdateKpiCards(); // 同步刷新 KPI 卡片
        }

        private void button1_Click(object sender, EventArgs e)
        {
            LoadData();
        }

        private void 输入责任人姓名_Click(object sender, EventArgs e)
        {

        }

        private void button2_Click(object sender, EventArgs e)
        {
            string searchKeyword = textBox1.Text.Trim();

            if (string.IsNullOrEmpty(searchKeyword))
            {
                MessageBox.Show("请输入你要搜索的责任人名字哦！", "提示");
                return;
            }

            try
            {
                string sql = @"
                SELECT 
                    SW_No AS '资产编号', 
                    Site AS '厂区', 
                    Device_Type AS '设备类型', 
                    Brand AS '品牌', 
                    [Host_SN] AS '序列号', 
                    Processor AS '处理器', 
                    RAM AS '内存', 
                    Hard_disk AS '硬盘', 
                    OS AS '操作系统', 
                    Buy_Date AS '购买日期',
                    Owner_Chinese_Name AS '责任人', 
                    STATUS AS '状态' 
                FROM Assets_Master 
                WHERE Owner_Chinese_Name LIKE @name";

                DataTable dt = SqlHelper.ExecuteTable(sql, new SqlParameter("@name", "%" + searchKeyword + "%"));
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

        private void dataGridView1_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            int scrollPosition = dataGridView1.FirstDisplayedScrollingRowIndex;
            int currentRowIndex = e.RowIndex;

            string swNo = dataGridView1.Rows[e.RowIndex].Cells["资产编号"].Value.ToString();
            Form3 editForm = new Form3(swNo);
            editForm.ShowDialog();

            LoadData();

            if (dataGridView1.Rows.Count > 0)
            {
                if (currentRowIndex < dataGridView1.Rows.Count)
                {
                    if (scrollPosition >= 0 && scrollPosition < dataGridView1.Rows.Count)
                    {
                        dataGridView1.FirstDisplayedScrollingRowIndex = scrollPosition;
                    }

                    dataGridView1.ClearSelection();
                    dataGridView1.Rows[currentRowIndex].Selected = true;
                    dataGridView1.CurrentCell = dataGridView1.Rows[currentRowIndex].Cells[0];
                }
            }
        }

        private void button3_Click(object sender, EventArgs e)
        {
            Form2 addForm = new Form2();
            addForm.ShowDialog();
            LoadData();
        }

        private void 编辑此设备ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null) return;

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value.ToString();
            Form3 editForm = new Form3(swNo);
            editForm.ShowDialog();
            LoadData();
        }

        private void 一键报废ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null)
            {
                MessageBox.Show("请先选中一台你要报废的设备！", "提示");
                return;
            }

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value.ToString();
            string owner = dataGridView1.CurrentRow.Cells["责任人"].Value.ToString();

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

                    int rows = SqlHelper.ExecuteNonQuery(sql, param);
                    if (rows > 0)
                    {
                        SqlHelper.WriteLog(swNo, "设备报废", "管理员办理设备报废操作", CurrentUser.RealName ?? "IT管理员");
                        MessageBox.Show("操作成功！该设备已标记为报废。", "成功");
                        LoadData();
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

        private void chkShowRetired_CheckedChanged(object sender, EventArgs e)
        {
            LoadData();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            // 🌟 【黑科技】一行代码开启 DataGridView 双缓冲
            Type dgvType = dataGridView1.GetType();
            System.Reflection.PropertyInfo pi = dgvType.GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            pi.SetValue(dataGridView1, true, null);

            // 🌟 1. 标题栏显示当前登录人
            this.Text = $"BGX IT 资产管理系统 - 当前登录：{CurrentUser.RealName} ({CurrentUser.Role})";

            // 🌟 2. 初始化筛选下拉框
            InitFilterCombos();

            // 🌟 3. 权限控制：只有 Admin 管理员能看到“账号管理”按钮
            btnUserMgmt.Visible = CurrentUser.IsAdmin;

            if (!CurrentUser.IsAdmin)
            {
                button3.Enabled = false; // 普通用户禁用新增
                编辑此设备ToolStripMenuItem.Visible = false;
                一键报废ToolStripMenuItem.Visible = false;
            }

            // 🌟 4. 统一加载一次数据
            LoadData();
        }

        private void dataGridView1_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {

        }

        private void UpdateKpiCards()
        {
            // 🌟 支持同时统计在用、库存/闲置、维修/借出、报废
            string sql = @"
        SELECT 
            COUNT(*) AS Total,
            ISNULL(SUM(CASE WHEN STATUS IN ('In Use', '在使用') THEN 1 ELSE 0 END), 0) AS InUseCount,
            ISNULL(SUM(CASE WHEN STATUS IN ('In Stock', '闲置', '库存') THEN 1 ELSE 0 END), 0) AS InStockCount,
            ISNULL(SUM(CASE WHEN STATUS IN ('Retired', '报废') THEN 1 ELSE 0 END), 0) AS RetiredCount
        FROM Assets_Master";

            try
            {
                DataTable dt = SqlHelper.ExecuteTable(sql);

                if (dt.Rows.Count > 0)
                {
                    DataRow row = dt.Rows[0];
                    lblTotal.Text = $"💻 资产总量：{row["Total"]}";
                    lblInUse.Text = $"✅ 在用：{row["InUseCount"]}";
                    lblInStock.Text = $"📦 库存/闲置：{row["InStockCount"]}"; // 更改 Label 显示，更明确
                    lblRetired.Text = $"❌ 报废：{row["RetiredCount"]}";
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

        private void 办理设备转移ToolStripMenuItem_Click(object sender, EventArgs e)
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
                LoadData();
            }
        }

        private void btnBatchImport_Click(object sender, EventArgs e)
        {
            FormImport importForm = new FormImport();
            if (importForm.ShowDialog() == DialogResult.OK)
            {
                LoadData();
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
            cmbDeptFilter.Items.Add("ICT");
            cmbDeptFilter.Items.Add("HR");
            cmbDeptFilter.Items.Add("FIN");
            cmbDeptFilter.SelectedIndex = 0;

            cmbTypeFilter.Items.Clear();
            cmbTypeFilter.Items.Add("全部类型");
            cmbTypeFilter.Items.Add("Desktop");
            cmbTypeFilter.Items.Add("Laptop");
            cmbTypeFilter.Items.Add("Server");
            cmbTypeFilter.SelectedIndex = 0;

            // 🌟 扩充下拉框里的状态选项，方便精准筛选
            cmbStatusFilter.Items.Clear();
            cmbStatusFilter.Items.Add("全部状态");
            cmbStatusFilter.Items.Add("In Use");     // 在用
            cmbStatusFilter.Items.Add("In Stock");   // 库存/闲置
            cmbStatusFilter.Items.Add("In Repair");  // 维修中
            cmbStatusFilter.Items.Add("Borrowed");   // 借出
            cmbStatusFilter.Items.Add("Retired");    // 报废
            cmbStatusFilter.SelectedIndex = 0;
        }

        private void FilterCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            LoadData();
        }

        private void btnResetFilter_Click(object sender, EventArgs e)
        {
            cmbSiteFilter.SelectedIndex = 0;
            cmbDeptFilter.SelectedIndex = 0;
            cmbTypeFilter.SelectedIndex = 0;
            cmbStatusFilter.SelectedIndex = 0;
            textBox1.Clear();

            LoadData();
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
    }
}