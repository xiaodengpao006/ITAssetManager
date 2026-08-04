using Microsoft.Data.SqlClient;
using System.Data;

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
                string sql = @"
            SELECT 
                SW_No AS '资产编号', Site AS '厂区', Department AS '使用部门', 
                Device_Type AS '设备类型', Brand AS '品牌', Model AS '型号',
                [Host_SN] AS '序列号', Host_Name AS '主机名', Processor AS '处理器', 
                RAM AS '内存', Hard_disk AS '硬盘', OS AS '操作系统', 
                Antivirus AS '防毒软件', Buy_Date AS '购买日期', 
                Owner_Chinese_Name AS '责任人', STATUS AS '状态', UpdatedAt AS '最后修改时间'
            FROM Assets_Master 
            WHERE 1=1";

                List<SqlParameter> paramList = new List<SqlParameter>();

                // 🌟 1. 动态拼接：厂区筛选
                if (cmbSiteFilter.SelectedIndex > 0 && !string.IsNullOrEmpty(cmbSiteFilter.Text))
                {
                    sql += " AND Site = @site";
                    paramList.Add(new SqlParameter("@site", cmbSiteFilter.Text));
                }

                // 🌟 2. 动态拼接：部门筛选
                if (cmbDeptFilter.SelectedIndex > 0 && !string.IsNullOrEmpty(cmbDeptFilter.Text))
                {
                    sql += " AND Department = @dept";
                    paramList.Add(new SqlParameter("@dept", cmbDeptFilter.Text));
                }

                // 🌟 3. 动态拼接：设备类型筛选
                if (cmbTypeFilter.SelectedIndex > 0 && !string.IsNullOrEmpty(cmbTypeFilter.Text))
                {
                    sql += " AND Device_Type = @devType";
                    paramList.Add(new SqlParameter("@devType", cmbTypeFilter.Text));
                }

                // 🌟 4. 动态拼接：状态筛选
                if (cmbStatusFilter.SelectedIndex > 0 && !string.IsNullOrEmpty(cmbStatusFilter.Text))
                {
                    sql += " AND STATUS = @status";
                    paramList.Add(new SqlParameter("@status", cmbStatusFilter.Text));
                }
                else if (chkShowRetired != null && chkShowRetired.Checked == false)
                {
                    // 如果没有选特定状态，且没勾选“显示报废”，默认隐藏报废设备
                    sql += " AND STATUS != 'Retired'";
                }

                // 🌟 5. 动态拼接：责任人关键字查询
                string searchKey = textBox1.Text.Trim();
                if (!string.IsNullOrEmpty(searchKey) && searchKey != "输入责任人姓名")
                {
                    sql += " AND Owner_Chinese_Name LIKE @name";
                    paramList.Add(new SqlParameter("@name", "%" + searchKey + "%"));
                }

                // 执行条件查询并绑定
                DataTable dt = SqlHelper.ExecuteTable(sql, paramList.ToArray());
                dataGridView1.DataSource = dt;
            }
            catch (Exception ex)
            {
                MessageBox.Show("查询失败：" + ex.Message, "报错");
            }

            UpdateKpiCards(); // 同步刷新 KPI 卡片
        }

        // 2. 原本的“一键查询”按钮，现在里面的代码变得非常清爽，只需要喊一声 LoadData 即可
        private void button1_Click(object sender, EventArgs e)
        {
            LoadData();
        }
        private void 输入责任人姓名_Click(object sender, EventArgs e)
        {

        }

        private void button2_Click(object sender, EventArgs e)
        {
            // 1. 获取你在文本框里输入的字，Trim() 用来去掉前后不小心敲进去的空格
            string searchKeyword = textBox1.Text.Trim();

            // 如果什么都没输就点了搜索，给个温柔的提示
            if (string.IsNullOrEmpty(searchKeyword))
            {
                MessageBox.Show("请输入你要搜索的责任人名字哦！", "提示");
                return; // 结束执行，不往下走了
            }

            // 2. 你的数据库连接（记得保留 TrustServerCertificate=True 解决安全拦截）
            string connStr = "Server=127.0.0.1;Database=ITAssetDb;User Id=sa;Password=shangxiN3043;TrustServerCertificate=True;";

            try
            {
                using (SqlConnection conn = new SqlConnection(connStr))
                {
                    conn.Open();

                    // 3. 编写带参数的查询 SQL
                    // 这里我们用 LIKE，它是 SQL 里的“模糊查询”神器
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

                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    {
                        // 【核心技巧】：给关键字前后加上 "%"，代表模糊匹配。
                        // 比如你输入 "Kevin"，它能把 "Kevin Man" 准确找出来。
                        cmd.Parameters.AddWithValue("@name", "%" + searchKeyword + "%");

                        // 把带有参数的 SqlCommand 交给数据适配器 SqlDataAdapter
                        using (SqlDataAdapter adapter = new SqlDataAdapter(cmd))
                        {
                            DataTable dt = new DataTable();
                            adapter.Fill(dt);

                            // 4. 把查询到的新数据，覆盖绑定到表格里
                            dataGridView1.DataSource = dt;

                            // 如果没搜到数据，给个弹窗反馈
                            if (dt.Rows.Count == 0)
                            {
                                MessageBox.Show($"没有找到关于【{searchKeyword}】的设备记录。", "查询结果");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("查询出错啦：" + ex.Message, "系统提示");
            }
        }

        private void dataGridView1_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            // 防呆设计：如果双击的是表头，直接返回
            if (e.RowIndex < 0) return;

            // 🌟 1. 核心记忆：记录修改前“当前选中的行”和“滚动条所在的位置”
            int scrollPosition = dataGridView1.FirstDisplayedScrollingRowIndex;
            int currentRowIndex = e.RowIndex;

            // 2. 获取资产编号，打开 Form3 修改界面
            string swNo = dataGridView1.Rows[e.RowIndex].Cells["资产编号"].Value.ToString();
            Form3 editForm = new Form3(swNo);
            editForm.ShowDialog();

            // 3. 刷新数据库最新数据
            LoadData();

            // 🌟 4. 瞬间无缝还原：把滚动条和选中光标放回原位！
            if (dataGridView1.Rows.Count > 0)
            {
                // 确保行索引没有越界
                if (currentRowIndex < dataGridView1.Rows.Count)
                {
                    // 还原滚动条位置（保持视野不变）
                    if (scrollPosition >= 0 && scrollPosition < dataGridView1.Rows.Count)
                    {
                        dataGridView1.FirstDisplayedScrollingRowIndex = scrollPosition;
                    }

                    // 还原选中状态和焦点单元格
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

            // 💡 重点在这里：ShowDialog 具有阻塞特性。
            // 等到 Form2 录入完毕并关闭后，代码才会继续往下走。
            // 此时立刻调用刷新方法，就能把刚存进数据库的新鲜数据展示出来！
            LoadData();
        }


        private void 编辑此设备ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // 确保真的选中了一行
            if (dataGridView1.CurrentRow == null) return;

            // 获取当前选中行的资产编号（这就好比取到了快递单号）
            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value.ToString();

            // 🌟 重点来了：我们召唤 Form3 时，把编号 swNo 当做参数“塞”进去！
            // (注意：这里现在会报个红色的错，别慌，我们第二步就去解决它)
            Form3 editForm = new Form3(swNo);
            editForm.ShowDialog();

            // 等编辑窗口关闭后，立刻自动刷新主界面的表格
            LoadData();
        }

        private void 一键报废ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            {
                // 1. 检查用户是不是真的选中了一行数据
                if (dataGridView1.CurrentRow == null)
                {
                    MessageBox.Show("请先选中一台你要报废的设备！", "提示");
                    return;
                }

                // 2. 获取当前选中行的资产编号和责任人（用于弹窗提示）
                string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value.ToString();
                string owner = dataGridView1.CurrentRow.Cells["责任人"].Value.ToString();

                // 3. 安全起见，做一个确认弹窗（防止手抖误点）
                DialogResult result = MessageBox.Show($"你确定要将【{owner}】名下的设备【{swNo}】作废吗？",
                                                      "报废确认",
                                                      MessageBoxButtons.YesNo,
                                                      MessageBoxIcon.Warning);

                // 如果用户点击了“是”，才去执行数据库修改
                if (result == DialogResult.Yes)
                {
                    string connStr = "Server=127.0.0.1;Database=ITAssetDb;User Id=sa;Password=shangxiN3043;TrustServerCertificate=True;";
                    try
                    {
                        using (SqlConnection conn = new SqlConnection(connStr))
                        {
                            conn.Open();
                            // 编写 UPDATE 语句
                            string sql = "UPDATE Assets_Master SET STATUS = 'Retired' WHERE SW_No = @swNo";

                            using (SqlCommand cmd = new SqlCommand(sql, conn))
                            {
                                cmd.Parameters.AddWithValue("@swNo", swNo);

                                int rows = cmd.ExecuteNonQuery();
                                if (rows > 0)
                                {
                                    MessageBox.Show("操作成功！该设备已标记为报废。", "成功");

                                    // 🌟 重点：调用你刚才写好的刷新方法，让表格立刻显示最新状态！
                                    LoadData();
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("状态更新失败：" + ex.Message, "系统错误");
                    }
                }
            }

        }

        private void contextMenuStrip1_Opening(object sender, System.ComponentModel.CancelEventArgs e)
        {

        }

        private void button4_Click(object sender, EventArgs e) // 这里的名字可能跟你的不一样，填在对应的大括号里即可
        {
            // 1. 先检查表格里有没有数据，总不能导出一个空文件
            if (dataGridView1.Rows.Count == 0)
            {
                MessageBox.Show("当前表格中没有数据可以导出！", "提示");
                return;
            }

            // 2. 召唤系统的“另存为”弹窗
            SaveFileDialog sfd = new SaveFileDialog();
            sfd.Filter = "CSV 表格文件 (*.csv)|*.csv";
            // 自动生成一个带有当天日期的默认文件名，显得非常专业
            sfd.FileName = "IT资产台账导出_" + DateTime.Now.ToString("yyyyMMdd");

            // 如果用户点击了弹窗里的“保存”按钮
            if (sfd.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    // 3. 使用 StreamWriter 写文件。UTF8 编码非常关键，否则导出的中文（如人名、厂区）会乱码！
                    using (System.IO.StreamWriter sw = new System.IO.StreamWriter(sfd.FileName, false, System.Text.Encoding.UTF8))
                    {
                        // -- A. 提取并写入表头 --
                        string headers = "";
                        for (int i = 0; i < dataGridView1.Columns.Count; i++)
                        {
                            headers += dataGridView1.Columns[i].HeaderText + ",";
                        }
                        // 去掉最后多余的一个逗号，并写入第一行
                        sw.WriteLine(headers.TrimEnd(','));

                        // -- B. 循环提取并写入每一行的数据 --
                        for (int i = 0; i < dataGridView1.Rows.Count; i++)
                        {
                            // 忽略 DataGridView 最下面自动生成的那一行空白行
                            if (dataGridView1.Rows[i].IsNewRow) continue;

                            string rowData = "";
                            for (int j = 0; j < dataGridView1.Columns.Count; j++)
                            {
                                // 提取单元格内容，如果是空的就替换成空字符串
                                string cellValue = dataGridView1.Rows[i].Cells[j].Value?.ToString() ?? "";

                                // 核心细节：CSV 是靠英文逗号分列的，如果用户录入数据时带了英文逗号，会把表格撑破。
                                // 我们需要把数据里的英文逗号替换成中文逗号。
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
            LoadData(); // 状态一变，立刻重新查数据库
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            // 🌟 【黑科技】一行代码开启 DataGridView 双缓冲，瞬间消除滚动卡顿与闪烁！
            Type dgvType = dataGridView1.GetType();
            System.Reflection.PropertyInfo pi = dgvType.GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            pi.SetValue(dataGridView1, true, null);

            // 🌟 1. 标题栏显示当前登录人
            this.Text = $"BGX IT 资产管理系统 - 当前登录：{CurrentUser.RealName} ({CurrentUser.Role})";

            // 🌟 2. 权限控制：如果是普通用户 (User)，屏蔽/隐藏敏感操作按钮

            InitFilterCombos(); // 🌟 初始化筛选下拉框
            LoadData();

            this.Text = $"BGX IT 资产管理系统 - 当前登录：{CurrentUser.RealName} ({CurrentUser.Role})";

            InitFilterCombos();

            // 🌟 权限控制：只有 Admin 管理员能看到“账号管理”按钮
            btnUserMgmt.Visible = CurrentUser.IsAdmin;

            if (!CurrentUser.IsAdmin)
            {
                button3.Enabled = false; // 普通用户禁用新增
                编辑此设备ToolStripMenuItem.Visible = false;
                一键报废ToolStripMenuItem.Visible = false;
            }

            LoadData();

            if (!CurrentUser.IsAdmin)
            {
                button3.Enabled = false; // 禁用新增按钮

                // 屏蔽右键菜单里的编辑和报废选项
                编辑此设备ToolStripMenuItem.Visible = false;
                一键报废ToolStripMenuItem.Visible = false;
            }

            // 加载数据
            LoadData();
        }

        private void dataGridView1_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {

        }

        private void dataGridView1_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            // 防呆设计：忽略表头和无效行
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

            // 🌟 核心优化：只在绘制【第 0 列】时给整行染色一次！
            // 避免 16 个单元格重复给整行设置 16 次颜色的无用功
            if (e.ColumnIndex == 0)
            {
                var statusValue = dataGridView1.Rows[e.RowIndex].Cells["状态"].Value;

                if (statusValue != null && statusValue != DBNull.Value)
                {
                    string status = statusValue.ToString();

                    // 根据状态给【整行】染色
                    if (status == "Retired")
                    {
                        dataGridView1.Rows[e.RowIndex].DefaultCellStyle.BackColor = System.Drawing.Color.FromArgb(255, 230, 230);
                        dataGridView1.Rows[e.RowIndex].DefaultCellStyle.ForeColor = System.Drawing.Color.Gray;
                    }
                    else if (status == "In Stock" || status == "闲置")
                    {
                        dataGridView1.Rows[e.RowIndex].DefaultCellStyle.BackColor = System.Drawing.Color.FromArgb(255, 250, 205);
                        dataGridView1.Rows[e.RowIndex].DefaultCellStyle.ForeColor = System.Drawing.Color.Black;
                    }
                    else if (status == "In Use" || status == "在使用")
                    {
                        dataGridView1.Rows[e.RowIndex].DefaultCellStyle.BackColor = System.Drawing.Color.FromArgb(235, 247, 235);
                        dataGridView1.Rows[e.RowIndex].DefaultCellStyle.ForeColor = System.Drawing.Color.Black;
                    }
                }
            }
        }

        private void UpdateKpiCards()
        {
            // 利用 SQL 的条件聚合语句（CASE WHEN），一次性查出 4 个指标，速度极快！
            string sql = @"
        SELECT 
            COUNT(*) AS Total,
            ISNULL(SUM(CASE WHEN STATUS = 'In Use' OR STATUS = '在使用' THEN 1 ELSE 0 END), 0) AS InUseCount,
            ISNULL(SUM(CASE WHEN STATUS = 'In Stock' OR STATUS = '闲置' THEN 1 ELSE 0 END), 0) AS InStockCount,
            ISNULL(SUM(CASE WHEN STATUS = 'Retired' THEN 1 ELSE 0 END), 0) AS RetiredCount
        FROM Assets_Master";

            try
            {
                // 🌟 借助我们的 SqlHelper 一句代码搞定查询
                DataTable dt = SqlHelper.ExecuteTable(sql);

                if (dt.Rows.Count > 0)
                {
                    DataRow row = dt.Rows[0];
                    lblTotal.Text = $"💻 资产总量：{row["Total"]}";
                    lblInUse.Text = $"✅ 在用：{row["InUseCount"]}";
                    lblInStock.Text = $"📦 闲置：{row["InStockCount"]}";
                    lblRetired.Text = $"❌ 报废：{row["RetiredCount"]}";
                }
            }
            catch (Exception ex)
            {
                // 统计报错时不影响主程序，仅静默或输出
                Console.WriteLine("KPI 统计失败：" + ex.Message);
            }
        }

        // 🌟 1. 右键点击单元格时，自动定位并高亮选中当前鼠标所在的整行
        private void dataGridView1_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                dataGridView1.ClearSelection();
                dataGridView1.Rows[e.RowIndex].Selected = true;
                dataGridView1.CurrentCell = dataGridView1.Rows[e.RowIndex].Cells[0];
            }
        }

        // 🌟 2. 右键菜单【查看变更履历】点击事件
        private void 查看变更履历ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null)
            {
                MessageBox.Show("请先选中一台设备！", "提示");
                return;
            }

            // 获取当前选中行的资产编号
            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value.ToString();

            // 弹出履历历史小窗口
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
                // 转移成功后自动刷新主界面表格与 KPI
                LoadData();
            }
        }

        private void btnBatchImport_Click(object sender, EventArgs e)
        {
            FormImport importForm = new FormImport();
            if (importForm.ShowDialog() == DialogResult.OK)
            {
                // 导入成功后自动刷新主表和 KPI
                LoadData();
            }
        }

        // 🌟 动态加载/初始化筛选下拉框选项
        private void InitFilterCombos()
        {
            // 1. 厂区下拉框选项
            cmbSiteFilter.Items.Clear();
            cmbSiteFilter.Items.Add("全部厂区");
            cmbSiteFilter.Items.Add("BGX");
            cmbSiteFilter.SelectedIndex = 0; // 默认选中“全部”

            // 2. 部门下拉框选项
            cmbDeptFilter.Items.Clear();
            cmbDeptFilter.Items.Add("全部部门");
            cmbDeptFilter.Items.Add("ICT");
            cmbDeptFilter.Items.Add("HR");
            cmbDeptFilter.Items.Add("FIN");
            cmbDeptFilter.SelectedIndex = 0;

            // 3. 设备类型下拉框选项
            cmbTypeFilter.Items.Clear();
            cmbTypeFilter.Items.Add("全部类型");
            cmbTypeFilter.Items.Add("Desktop");
            cmbTypeFilter.Items.Add("Laptop");
            cmbTypeFilter.Items.Add("Server");
            cmbTypeFilter.SelectedIndex = 0;

            // 4. 状态下拉框选项
            cmbStatusFilter.Items.Clear();
            cmbStatusFilter.Items.Add("全部状态");
            cmbStatusFilter.Items.Add("In Use");
            cmbStatusFilter.Items.Add("In Stock");
            cmbStatusFilter.Items.Add("Retired");
            cmbStatusFilter.SelectedIndex = 0;
        }

        // 🌟 1. 当任意下拉框切换选择时，自动触发重新查询
        private void FilterCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            LoadData();
        }

        // 🌟 2. 重置筛选按钮点击事件
        private void btnResetFilter_Click(object sender, EventArgs e)
        {
            cmbSiteFilter.SelectedIndex = 0;
            cmbDeptFilter.SelectedIndex = 0;
            cmbTypeFilter.SelectedIndex = 0;
            cmbStatusFilter.SelectedIndex = 0;
            textBox1.Clear();

            LoadData(); // 恢复完整查看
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
