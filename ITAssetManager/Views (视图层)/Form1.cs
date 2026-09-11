using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Sunny.UI; // 1. 引入 SunnyUI 命名空间

namespace ITAssetManager
{
    public partial class Form1 : UIForm
    {
        // 实例化仓储层
        private readonly AssetRepository _assetRepository = new AssetRepository();

        // 列宽/排序记忆是否已应用（避免刷新时覆盖用户手动调整）
        private bool _gridSettingsApplied;

        // 加载版本号：防止快速切换筛选时旧查询结果覆盖新结果
        private int _loadVersion;

        public Form1()
        {
            InitializeComponent();

            // this.Style = UIStyle.Green;
        }

        // 🌟 改造1：全异步的数据加载方法，彻底告别界面卡顿
        private async Task LoadDataAsync()
        {
            int version = ++_loadVersion;
            try
            {
                button1.Enabled = false;
                button2.Enabled = false;
                lblStatusInfo.Text = "正在加载数据...";

                dataGridView1.SuspendLayout();

                var p = GetCurrentFilterParams();

                // 🌟 改为接收 List<Asset> 强类型集合
                List<Asset> assetList = await _assetRepository.GetFilteredAssetListAsync(
                    p.Site, p.Dept, p.Type, p.Status, p.ShowRetired, p.SearchKey
                );

                if (version != _loadVersion) return;

                dataGridView1.DataSource = assetList;

                if (!_gridSettingsApplied)
                {
                    if (!ApplySavedGridSettings())
                    {
                        ConfigureGridColumns();
                    }
                    _gridSettingsApplied = true;
                }

                lblStatusInfo.Text = $"共 {assetList.Count} 条记录";
            }
            catch (Exception ex)
            {
                MessageBox.Show("查询失败：" + ex.Message, "报错");
                lblStatusInfo.Text = "查询失败";
            }
            finally
            {
                dataGridView1.ResumeLayout();

                button1.Enabled = true;
                button2.Enabled = true;
            }

            await UpdateKpiCardsAsync();
        }

        // 🌟 提取当前筛选参数（列表加载与导出共用，保证口径一致）
        private (string Site, string Dept, string Type, string Status, bool? ShowRetired, string SearchKey) GetCurrentFilterParams()
        {
            string site = cmbSiteFilter.SelectedIndex > 0 ? cmbSiteFilter.Text : "";
            string dept = cmbDeptFilter.SelectedIndex > 0 ? cmbDeptFilter.Text : "";
            string type = cmbTypeFilter.SelectedIndex > 0 ? cmbTypeFilter.Text : "";
            string status = cmbStatusFilter.SelectedIndex > 0 ? cmbStatusFilter.Text : "";
            bool? showRetired = chkShowRetired?.Checked;
            string searchKey = textBox1.Text.Trim();
            return (site, dept, type, status, showRetired, searchKey);
        }

        // 🌟 改造2：原生高性能事件，只给屏幕能看到的行染色
        private void dataGridView1_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (dataGridView1.Columns[e.ColumnIndex].Name == "状态" && e.Value != null)
            {
                string status = e.Value.ToString() ?? "";
                DataGridViewCellStyle style = e.CellStyle;

                if (status == "Retired" || status == "报废")
                {
                    style.BackColor = UITheme.StatusRetiredBg;
                    style.ForeColor = UITheme.StatusRetiredFg;
                }
                else if (status == "In Stock" || status == "闲置" || status == "库存")
                {
                    style.BackColor = UITheme.StatusInStockBg;
                    style.ForeColor = UITheme.StatusInStockFg;
                }
                else if (status == "In Use" || status == "在使用")
                {
                    style.BackColor = UITheme.StatusInUseBg;
                    style.ForeColor = UITheme.StatusInUseFg;
                }
                else if (status == "Spare" || status == "备用")
                {
                    style.BackColor = UITheme.StatusSpareBg;
                    style.ForeColor = UITheme.StatusSpareFg;
                }
                else if (status == "In Repair" || status == "维修中" || status == "借出")
                {
                    style.BackColor = UITheme.StatusRepairBg;
                    style.ForeColor = UITheme.StatusRepairFg;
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
            DataGridViewColumn? sortedColumn = dataGridView1.SortedColumn;
            System.Windows.Forms.SortOrder sortOrder = dataGridView1.SortOrder;

            await LoadDataAsync();

            if (sortedColumn != null && sortOrder != System.Windows.Forms.SortOrder.None)
            {
                System.ComponentModel.ListSortDirection direction = (sortOrder == System.Windows.Forms.SortOrder.Ascending)
                    ? System.ComponentModel.ListSortDirection.Ascending
                    : System.ComponentModel.ListSortDirection.Descending;

                dataGridView1.Sort(dataGridView1.Columns[sortedColumn.Name]!, direction);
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

        private async void textBox1_KeyDown(object? sender, KeyEventArgs e)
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

            int version = ++_loadVersion;
            try
            {
                // 使用 Repository 异步查询
                DataTable dt = await Task.Run(() => _assetRepository.GetAssetsByName(searchKeyword));

                // 期间又发起了更新加载则丢弃过期结果，避免旧搜索结果覆盖新筛选
                if (version != _loadVersion) return;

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

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";
            Form3 editForm = new Form3(swNo);
            editForm.ShowDialog();

            await ReloadAndRestorePositionAsync();
        }

        private async void dataGridView1_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            string swNo = dataGridView1.Rows[e.RowIndex].Cells["资产编号"].Value?.ToString() ?? "";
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

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";
            string owner = dataGridView1.CurrentRow.Cells["姓名"].Value?.ToString() ?? "";

            DialogResult result = MessageBox.Show($"你确定要将【{owner}】名下的设备【{swNo}】作废吗？",
                                                  "报废确认",
                                                  MessageBoxButtons.YesNo,
                                                  MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                try
                {
                    bool success = await _assetRepository.RetireAssetAsync(swNo, CurrentUser.RealName ?? "IT管理员");
                    if (success)
                    {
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

        private async void button4_Click(object sender, EventArgs e)
        {
            try
            {
                lblStatusInfo.Text = "正在导出...";

                // 🌟 按当前筛选/搜索条件重新查询，导出的是全量结果而非仅当前页
                var p = GetCurrentFilterParams();
                DataTable dt = await Task.Run(() =>
                    _assetRepository.GetFilteredAssets(p.Site, p.Dept, p.Type, p.Status, p.ShowRetired, p.SearchKey)
                );

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show("当前筛选条件下没有数据可以导出！", "提示");
                    return;
                }

                SaveFileDialog sfd = new SaveFileDialog();
                sfd.Filter = "CSV 表格文件 (*.csv)|*.csv";
                sfd.FileName = "IT资产台账导出_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                DialogHelper.PrepareSave(sfd);

                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    DialogHelper.Remember(sfd);
                    using (System.IO.StreamWriter sw = new System.IO.StreamWriter(sfd.FileName, false, CsvUtils.Utf8Bom))
                    {
                        string headers = "";
                        for (int i = 0; i < dt.Columns.Count; i++)
                        {
                            headers += CsvEscape(dt.Columns[i].ColumnName) + ",";
                        }
                        sw.WriteLine(headers.TrimEnd(','));

                        foreach (DataRow row in dt.Rows)
                        {
                            string rowData = "";
                            for (int j = 0; j < dt.Columns.Count; j++)
                            {
                                object raw = row[j];
                                string cellValue = raw == null || raw == DBNull.Value ? "" : raw.ToString() ?? "";
                                rowData += CsvEscape(cellValue) + ",";
                            }
                            sw.WriteLine(rowData.TrimEnd(','));
                        }
                    }

                    MessageBox.Show($"数据导出成功！共导出 {dt.Rows.Count} 条。快去双击打开看看吧！", "成功");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("导出失败！请确保你想覆盖的 Excel 文件没有被处于打开状态。\n错误信息：" + ex.Message, "系统错误");
            }
            finally
            {
                lblStatusInfo.Text = "就绪";
            }
        }

        // 🌟 CSV 单元格转义：RFC4180 引号包裹 + 防 Excel 公式注入
        private static string CsvEscape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";

            if (value[0] == '=' || value[0] == '+' || value[0] == '-' || value[0] == '@')
            {
                value = "'" + value;
            }

            if (value.Contains(",") || value.Contains("\"") || value.Contains("\n") || value.Contains("\r"))
            {
                value = "\"" + value.Replace("\"", "\"\"") + "\"";
            }

            return value;
        }

        private async void chkShowRetired_CheckedChanged(object sender, EventArgs e)
        {
            await LoadDataAsync();
        }

        private async void Form1_Load(object sender, EventArgs e)
        {
            this.KeyPreview = true;
            this.KeyDown += Form1_KeyDown;

            // 绑定按需染色事件
            this.dataGridView1.CellFormatting += new DataGridViewCellFormattingEventHandler(this.dataGridView1_CellFormatting);

            this.Text = $"BGX IT 资产管理系统 - 当前登录：{CurrentUser.RealName} ({CurrentUser.Role})";

            InitModernUI(); // 初始化美化界面

            btnUserMgmt.Visible = CurrentUser.IsAdmin;
            if (!CurrentUser.IsAdmin)
            {
                button3.Enabled = false;
                编辑此设备ToolStripMenuItem.Visible = false;
                一键报废ToolStripMenuItem.Visible = false;
                删除此设备ToolStripMenuItem.Visible = false;
                btnRecycleBin.Enabled = false;
            }

            this.textBox1.KeyDown += new KeyEventHandler(this.textBox1_KeyDown);

            WireKpiCards();

            // 🌟 筛选下拉改为从数据库动态加载真实部门/厂区/类型/状态
            await InitFilterCombosAsync();
        }

        // 🌟 KPI 卡片：圆角 + 整卡可点击联动筛选
        private void WireKpiCards()
        {
            WireKpiCard(pnlCardTotal, lblTotal_Click);
            WireKpiCard(pnlCardInUse, lblInUse_Click);
            WireKpiCard(pnlCardInStock, lblInStock_Click);
            WireKpiCard(pnlCardSpare, lblSpare_Click);
            WireKpiCard(pnlCardRetired, lblRetired_Click);
        }

        private void WireKpiCard(Panel card, EventHandler clickHandler)
        {
            if (card == null) return;
            UITheme.RoundedCorners(card, 10);
            card.Cursor = Cursors.Hand;
            card.Click += clickHandler;
        }

        // 🌟 新增：窗口正式显示出来后，再开始加载数据
        private async void Form1_Shown(object sender, EventArgs e)
        {
            // 自动迁移数据库结构（补齐回收站所需列）
            if (!_assetRepository.EnsureSchema())
            {
                MessageBox.Show("数据库结构迁移失败，回收站功能可能不可用，请检查数据库连接与权限。\n" +
                    "需手动执行：ALTER TABLE Assets_Master ADD IsDeleted INT NOT NULL DEFAULT(0), DeletedAt DATETIME NULL",
                    "数据库迁移失败");
            }

            await LoadDataAsync();
        }

        private void Form1_KeyDown(object? sender, KeyEventArgs e)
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

                    // 强化关键数据数字，提升一眼可读性
                    lblTotal.Text = $"总资产：{row["Total"]} 台";
                    lblInUse.ForeColor = Color.FromArgb(0, 150, 136); // 深翡翠绿
                    lblInUse.Text = $"在用：{row["InUseCount"]} 台";

                    lblInStock.ForeColor = Color.FromArgb(230, 140, 0); // 深暖黄
                    lblInStock.Text = $"闲置：{row["InStockCount"]} 台";

                    if (lblSpare != null)
                    {
                        lblSpare.ForeColor = Color.FromArgb(0, 120, 215); // 主科技蓝
                        lblSpare.Text = $"备用：{row["SpareCount"]} 台";
                    }

                    lblRetired.ForeColor = Color.FromArgb(180, 50, 50); // 警示红
                    lblRetired.Text = $"报废：{row["RetiredCount"]} 台";
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("KPI 统计失败：" + ex.Message);
                lblStatusInfo.Text = "KPI 统计失败";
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

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";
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

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";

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

        /// <summary>
        /// 🌟 筛选下拉改为从数据库动态加载真实值（解决部门列表硬编码且不完整的问题）
        /// 加载失败时回退到内置兜底选项，保证界面可用
        /// </summary>
        private async Task InitFilterCombosAsync()
        {
            cmbSiteFilter.Items.Clear();
            cmbDeptFilter.Items.Clear();
            cmbTypeFilter.Items.Clear();
            cmbStatusFilter.Items.Clear();

            cmbSiteFilter.Items.Add("全部厂区");
            cmbDeptFilter.Items.Add("全部部门");
            cmbTypeFilter.Items.Add("全部类型");
            cmbStatusFilter.Items.Add("全部状态");

            // 先选中“全部”，即使异步加载期间 Shown 触发查询也能拿到有效值
            cmbSiteFilter.SelectedIndex = 0;
            cmbDeptFilter.SelectedIndex = 0;
            cmbTypeFilter.SelectedIndex = 0;
            cmbStatusFilter.SelectedIndex = 0;

            try
            {
                DataTable sites = await Task.Run(() => _assetRepository.GetDistinctOptions("Site"));
                foreach (DataRow row in sites.Rows)
                {
                    cmbSiteFilter.Items.Add(row["OptionValue"].ToString()!);
                }

                DataTable depts = await Task.Run(() => _assetRepository.GetDistinctOptions("Department"));
                foreach (DataRow row in depts.Rows)
                {
                    cmbDeptFilter.Items.Add(row["OptionValue"].ToString()!);
                }

                DataTable types = await Task.Run(() => _assetRepository.GetDistinctOptions("Device_Type"));
                foreach (DataRow row in types.Rows)
                {
                    cmbTypeFilter.Items.Add(row["OptionValue"].ToString()!);
                }

                DataTable statuses = await Task.Run(() => _assetRepository.GetDistinctOptions("STATUS"));
                foreach (DataRow row in statuses.Rows)
                {
                    cmbStatusFilter.Items.Add(row["OptionValue"].ToString()!);
                }
            }
            catch (Exception ex)
            {
                // 数据库不可用时回退到常用选项
                cmbSiteFilter.Items.Add("BGX");
                cmbDeptFilter.Items.AddRange(new string[] { "ADM", "ICT", "ME", "PROD", "QA", "WH" });
                cmbTypeFilter.Items.AddRange(new string[] { "Desktop", "Laptop", "Server" });
                cmbStatusFilter.Items.AddRange(new string[] { "In Use", "In Stock", "Spare", "In Repair", "Borrowed", "Retired" });
                lblStatusInfo.Text = $"筛选选项加载失败({ex.Message})，已使用默认选项";
            }
        }

        private async void FilterCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            await LoadDataAsync();
        }

        private async void btnResetFilter_Click(object? sender, EventArgs e)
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

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";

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
            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";

            FormWorkOrder orderForm = new FormWorkOrder(swNo);
            orderForm.ShowDialog();
        }

        private void btnInventoryMgmt_Click(object sender, EventArgs e)
        {
            FormInventory invForm = new FormInventory();
            invForm.ShowDialog();
        }

        // 🌟 KPI 卡片联动筛选：点击卡片自动切换到对应状态（赋值会触发下拉框事件自动加载，避免重复加载）
        private async void lblTotal_Click(object? sender, EventArgs e)
        {
            if (cmbStatusFilter.SelectedIndex == 0)
            {
                await LoadDataAsync();
                return;
            }
            cmbStatusFilter.SelectedIndex = 0; // 全部状态
        }

        private async void lblInUse_Click(object? sender, EventArgs e)
        {
            if (IsStatusSelected("In Use")) { await LoadDataAsync(); return; }
            SetStatusFilter("In Use", "在使用");
        }

        private async void lblInStock_Click(object? sender, EventArgs e)
        {
            if (IsStatusSelected("In Stock")) { await LoadDataAsync(); return; }
            SetStatusFilter("In Stock", "库存", "闲置");
        }

        private async void lblSpare_Click(object? sender, EventArgs e)
        {
            if (IsStatusSelected("Spare")) { await LoadDataAsync(); return; }
            SetStatusFilter("Spare", "备用");
        }

        private async void lblRetired_Click(object? sender, EventArgs e)
        {
            if (IsStatusSelected("Retired")) { await LoadDataAsync(); return; }
            SetStatusFilter("Retired", "报废");
        }

        /// <summary>
        /// 判断当前状态下拉框是否已选中给定的状态值（英文或中文别名均算命中）
        /// </summary>
        private bool IsStatusSelected(params string[] aliases)
        {
            string current = cmbStatusFilter.SelectedItem as string ?? "";
            foreach (string alias in aliases)
            {
                if (string.Equals(current.Trim(), alias.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>
        /// 按下拉框中实际存在的项设置状态筛选；找不到匹配项则回退到"全部状态"，
        /// 避免 SelectedItem 赋一个不在 Items 列表中的值而抛出 ArgumentException。
        /// </summary>
        private void SetStatusFilter(params string[] aliases)
        {
            foreach (object item in cmbStatusFilter.Items)
            {
                string text = item.ToString()?.Trim() ?? "";
                foreach (string alias in aliases)
                {
                    if (string.Equals(text, alias.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        cmbStatusFilter.SelectedItem = item; // 赋值会触发下拉框事件自动加载
                        return;
                    }
                }
            }

            // 未找到匹配项：回退到全部状态
            cmbStatusFilter.SelectedIndex = 0;
        }

        // 🌟 右键菜单：复制选中设备信息到剪贴板
        private void 复制设备信息ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null)
            {
                MessageBox.Show("请先选中一台设备！", "提示");
                return;
            }

            StringBuilder sb = new StringBuilder();
            foreach (DataGridViewColumn col in dataGridView1.Columns)
            {
                string value = dataGridView1.CurrentRow.Cells[col.Name].Value?.ToString() ?? "";
                sb.AppendLine($"{col.HeaderText}：{value}");
            }

            Clipboard.SetText(sb.ToString().TrimEnd());
            MessageBox.Show("设备信息已复制到剪贴板！", "成功");
        }

        // 🌟 软删除：把设备移入回收站（不物理删除）
        private async void 删除此设备ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null)
            {
                MessageBox.Show("请先选中要删除的设备！", "提示");
                return;
            }

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";
            string owner = dataGridView1.CurrentRow.Cells["姓名"].Value?.ToString() ?? "";

            DialogResult result = MessageBox.Show($"确定要将【{owner}】的设备【{swNo}】移入回收站吗？\n" +
                                                  "移入回收站后设备将不再显示在资产列表中，可在回收站中恢复或彻底删除。",
                                                  "移入回收站",
                                                  MessageBoxButtons.YesNo,
                                                  MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                try
                {
                    int rows = await Task.Run(() => _assetRepository.SoftDeleteAsset(swNo));
                    if (rows > 0)
                    {
                        await Task.Run(() => SqlHelper.WriteLog(swNo, "删除设备", "设备移入回收站", CurrentUser.RealName ?? "IT管理员"));
                        MessageBox.Show("操作成功！该设备已移入回收站。", "成功");
                        await LoadDataAsync();
                    }
                    else
                    {
                        MessageBox.Show("操作失败，可能设备已被删除。", "提示");
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("删除失败：" + ex.Message, "系统错误");
                }
            }
        }

        // 🌟 打开图表分析
        private void btnDashboard_Click(object sender, EventArgs e)
        {
            FormDashboard dashForm = new FormDashboard();
            dashForm.ShowDialog();
        }

        // 🌟 打开回收站，关闭后刷新列表与 KPI
        private async void btnRecycleBin_Click(object sender, EventArgs e)
        {
            FormRecycleBin binForm = new FormRecycleBin();
            binForm.ShowDialog();
            await LoadDataAsync();
        }

        // 🌟 窗体关闭时保存列宽/排序记忆
        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            SaveGridSettings();
        }

        private void SaveGridSettings()
        {
            try
            {
                GridSettings gs = new GridSettings();
                foreach (DataGridViewColumn col in dataGridView1.Columns)
                {
                    gs.Columns.Add(new GridColumnSetting { Name = col.Name, Width = col.Width, Visible = col.Visible });
                }

                if (dataGridView1.SortedColumn != null)
                {
                    gs.SortColumn = dataGridView1.SortedColumn.Name;
                    gs.SortOrder = dataGridView1.SortOrder == System.Windows.Forms.SortOrder.Descending
                        ? "Descending"
                        : "Ascending";
                }

                GridSettingsHelper.Save(gs);
            }
            catch
            {
                // 保存失败不影响退出
            }
        }

        private bool ApplySavedGridSettings()
        {
            try
            {
                GridSettings gs = GridSettingsHelper.Load();
                if (gs == null || gs.Columns == null || gs.Columns.Count == 0) return false;

                foreach (GridColumnSetting col in gs.Columns)
                {
                    if (dataGridView1.Columns.Contains(col.Name))
                    {
                        dataGridView1.Columns[col.Name]!.Width = Math.Max(30, col.Width);
                        dataGridView1.Columns[col.Name]!.Visible = col.Visible;
                    }
                }

                if (!string.IsNullOrEmpty(gs.SortColumn) && dataGridView1.Columns.Contains(gs.SortColumn))
                {
                    System.ComponentModel.ListSortDirection dir =
                        gs.SortOrder == "Descending"
                            ? System.ComponentModel.ListSortDirection.Descending
                            : System.ComponentModel.ListSortDirection.Ascending;

                    dataGridView1.Sort(dataGridView1.Columns[gs.SortColumn]!, dir);
                }

                return true;
            }
            catch
            {
                // 还原失败不阻断
                return false;
            }
        }

        /// <summary>
        /// 首次加载（无已保存的列设置）时的默认列布局：
        /// 给核心列分配合适宽度并自动铺满剩余空间，次要技术列默认隐藏，让界面更清爽。
        /// </summary>
        private void ConfigureGridColumns()
        {
            if (dataGridView1.Columns.Count == 0) return;

            // 核心常驻列的默认宽度
            var widths = new Dictionary<string, int>
            {
                { "资产编号", 120 },
                { "姓名", 80 },
                { "使用部门", 100 },
                { "主机名", 110 },
                { "状态", 90 },
                { "设备类型", 90 },
                { "厂区", 70 },
                { "品牌", 90 },
                { "型号", 120 },
                { "购买日期", 95 }
            };

            // 次要技术细节列默认隐藏，需要时可在表头右键（AutoResize）或编辑界面查看
            var hiddenByDefault = new HashSet<string>
            {
                "序列号", "处理器", "内存", "硬盘", "操作系统", "防毒软件", "最后修改时间"
            };

            foreach (DataGridViewColumn col in dataGridView1.Columns)
            {
                if (hiddenByDefault.Contains(col.Name))
                {
                    col.Visible = false;
                    continue;
                }

                if (widths.TryGetValue(col.Name, out int w))
                {
                    col.Width = w;
                }
                else
                {
                    col.MinimumWidth = 40;
                }
            }

            // 让最后一列铺满剩余宽度，避免右侧留大片空白
            foreach (DataGridViewColumn col in dataGridView1.Columns)
            {
                if (col.Visible)
                {
                    col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                }
            }

            if (dataGridView1.Columns.Count > 0)
            {
                dataGridView1.Columns[dataGridView1.Columns.Count - 1].AutoSizeMode =
                    DataGridViewAutoSizeColumnMode.Fill;
            }
        }

        private void InitModernUI()
        {
            // 🌟 一键应用全局主题（包含背景、表格、所有按钮的美化）
            UITheme.ApplyTheme(this);
        }

    }
}