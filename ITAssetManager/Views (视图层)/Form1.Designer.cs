namespace ITAssetManager
{
    partial class Form1
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            button1 = new Button();
            dataGridView1 = new DataGridView();
            contextMenuStrip1 = new ContextMenuStrip(components);
            一键报废ToolStripMenuItem = new ToolStripMenuItem();
            编辑此设备ToolStripMenuItem = new ToolStripMenuItem();
            toolStripMenuItem1 = new ToolStripMenuItem();
            办理设备转移ToolStripMenuItem = new ToolStripMenuItem();
            打印导出资产标签ToolStripMenuItem = new ToolStripMenuItem();
            登记设备报修ToolStripMenuItem = new ToolStripMenuItem();
            复制设备信息ToolStripMenuItem = new ToolStripMenuItem();
            删除此设备ToolStripMenuItem = new ToolStripMenuItem();
            textBox1 = new TextBox();
            button2 = new Button();
            button3 = new Button();
            button4 = new Button();
            chkShowRetired = new CheckBox();
            lblTotal = new Label();
            lblInUse = new Label();
            lblInStock = new Label();
            lblRetired = new Label();
            btnBatchImport = new Button();
            cmbSiteFilter = new ComboBox();
            cmbDeptFilter = new ComboBox();
            cmbTypeFilter = new ComboBox();
            cmbStatusFilter = new ComboBox();
            btnResetFilter = new Button();
            btnChangePwd = new Button();
            btnUserMgmt = new Button();
            btnKnowledgeBase = new Button();
            btnInventoryMgmt = new Button();
            lblSpare = new Label();
            pnlCardTotal = new Panel();
            pnlCardInUse = new Panel();
            pnlCardInStock = new Panel();
            pnlCardSpare = new Panel();
            pnlCardRetired = new Panel();
            statusStrip1 = new StatusStrip();
            lblStatusInfo = new ToolStripStatusLabel();
            btnDashboard = new Button();
            btnRecycleBin = new Button();
            ((System.ComponentModel.ISupportInitialize)dataGridView1).BeginInit();
            contextMenuStrip1.SuspendLayout();
            statusStrip1.SuspendLayout();
            SuspendLayout();
            // 
            // button1
            // 
            button1.Anchor = AnchorStyles.Bottom;
            button1.Location = new Point(359, 483);
            button1.Name = "button1";
            button1.Size = new Size(105, 34);
            button1.TabIndex = 0;
            button1.Text = "🔍 一键查询";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // dataGridView1
            // 
            dataGridView1.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dataGridView1.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView1.ContextMenuStrip = contextMenuStrip1;
            dataGridView1.Location = new Point(1, 90);
            dataGridView1.Name = "dataGridView1";
            dataGridView1.Size = new Size(1071, 393);
            dataGridView1.TabIndex = 1;
            dataGridView1.CellContentClick += dataGridView1_CellContentClick;
            dataGridView1.CellDoubleClick += dataGridView1_CellDoubleClick;
            dataGridView1.CellMouseDown += dataGridView1_CellMouseDown;
            // 
            // contextMenuStrip1
            // 
            contextMenuStrip1.Items.AddRange(new ToolStripItem[] { 一键报废ToolStripMenuItem, 编辑此设备ToolStripMenuItem, 复制设备信息ToolStripMenuItem, toolStripMenuItem1, 办理设备转移ToolStripMenuItem, 打印导出资产标签ToolStripMenuItem, 登记设备报修ToolStripMenuItem, 删除此设备ToolStripMenuItem });
            contextMenuStrip1.Name = "contextMenuStrip1";
            contextMenuStrip1.Size = new Size(178, 180);
            contextMenuStrip1.Text = "一键报废  ";
            contextMenuStrip1.Opening += contextMenuStrip1_Opening;
            // 
            // 一键报废ToolStripMenuItem
            // 
            一键报废ToolStripMenuItem.Name = "一键报废ToolStripMenuItem";
            一键报废ToolStripMenuItem.Size = new Size(177, 22);
            一键报废ToolStripMenuItem.Text = "📉 一键报废";
            一键报废ToolStripMenuItem.Click += 一键报废ToolStripMenuItem_Click;
            // 
            // 编辑此设备ToolStripMenuItem
            // 
            编辑此设备ToolStripMenuItem.Name = "编辑此设备ToolStripMenuItem";
            编辑此设备ToolStripMenuItem.Size = new Size(177, 22);
            编辑此设备ToolStripMenuItem.Text = "✏️ 编辑此设备";
            编辑此设备ToolStripMenuItem.Click += 编辑此设备ToolStripMenuItem_Click;
            // 
            // toolStripMenuItem1
            // 
            toolStripMenuItem1.Name = "toolStripMenuItem1";
            toolStripMenuItem1.Size = new Size(177, 22);
            toolStripMenuItem1.Text = "📜 查看变更履历";
            toolStripMenuItem1.Click += 查看变更履历ToolStripMenuItem_Click;
            // 
            // 办理设备转移ToolStripMenuItem
            // 
            办理设备转移ToolStripMenuItem.Name = "办理设备转移ToolStripMenuItem";
            办理设备转移ToolStripMenuItem.Size = new Size(177, 22);
            办理设备转移ToolStripMenuItem.Text = "🔄 办理设备转移";
            办理设备转移ToolStripMenuItem.Click += 办理设备转移ToolStripMenuItem_Click;
            // 
            // 打印导出资产标签ToolStripMenuItem
            // 
            打印导出资产标签ToolStripMenuItem.Name = "打印导出资产标签ToolStripMenuItem";
            打印导出资产标签ToolStripMenuItem.Size = new Size(177, 22);
            打印导出资产标签ToolStripMenuItem.Text = "🏷️ 打印/导出资产标签";
            打印导出资产标签ToolStripMenuItem.Click += 打印导出资产标签ToolStripMenuItem_Click;
            // 
            // 登记设备报修ToolStripMenuItem
            // 
            登记设备报修ToolStripMenuItem.Name = "登记设备报修ToolStripMenuItem";
            登记设备报修ToolStripMenuItem.Size = new Size(177, 22);
            登记设备报修ToolStripMenuItem.Text = "🔧 登记设备报修";
            登记设备报修ToolStripMenuItem.Click += 登记设备报修ToolStripMenuItem_Click;
            // 
            // 复制设备信息ToolStripMenuItem
            // 
            复制设备信息ToolStripMenuItem.Name = "复制设备信息ToolStripMenuItem";
            复制设备信息ToolStripMenuItem.Size = new Size(177, 22);
            复制设备信息ToolStripMenuItem.Text = "📋 复制设备信息";
            复制设备信息ToolStripMenuItem.Click += 复制设备信息ToolStripMenuItem_Click;
            // 
            // 删除此设备ToolStripMenuItem
            // 
            删除此设备ToolStripMenuItem.Name = "删除此设备ToolStripMenuItem";
            删除此设备ToolStripMenuItem.Size = new Size(177, 22);
            删除此设备ToolStripMenuItem.Text = "🗑️ 删除（移入回收站）";
            删除此设备ToolStripMenuItem.Click += 删除此设备ToolStripMenuItem_Click;
            // 
            // textBox1
            // 
            textBox1.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            textBox1.Location = new Point(972, 51);
            textBox1.Name = "textBox1";
            textBox1.Size = new Size(100, 26);
            textBox1.TabIndex = 2;
            // 
            // button2
            // 
            button2.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            button2.Location = new Point(1083, 40);
            button2.Name = "button2";
            button2.Size = new Size(88, 44);
            button2.TabIndex = 4;
            button2.Text = "🔎 搜索";
            button2.UseVisualStyleBackColor = true;
            button2.Click += button2_Click;
            // 
            // button3
            // 
            button3.Anchor = AnchorStyles.Bottom;
            button3.Location = new Point(720, 483);
            button3.Name = "button3";
            button3.Size = new Size(99, 34);
            button3.TabIndex = 5;
            button3.Text = "➕ 新增设备";
            button3.UseVisualStyleBackColor = true;
            button3.Click += button3_Click;
            // 
            // button4
            // 
            button4.Anchor = AnchorStyles.Bottom;
            button4.Location = new Point(830, 483);
            button4.Name = "button4";
            button4.Size = new Size(109, 34);
            button4.TabIndex = 6;
            button4.Text = "📥 导出报表";
            button4.UseVisualStyleBackColor = true;
            button4.Click += button4_Click;
            // 
            // chkShowRetired
            // 
            chkShowRetired.Anchor = AnchorStyles.Bottom;
            chkShowRetired.AutoSize = true;
            chkShowRetired.Location = new Point(470, 491);
            chkShowRetired.Name = "chkShowRetired";
            chkShowRetired.Size = new Size(138, 20);
            chkShowRetired.TabIndex = 7;
            chkShowRetired.Text = "包含已报废设备";
            chkShowRetired.UseVisualStyleBackColor = true;
            chkShowRetired.CheckedChanged += chkShowRetired_CheckedChanged;
            // 
            // lblTotal
            // 
            lblTotal.AutoSize = false;
            lblTotal.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblTotal.Location = new Point(12, 11);
            lblTotal.Name = "lblTotal";
            lblTotal.Size = new Size(160, 23);
            lblTotal.TabIndex = 8;
            lblTotal.Text = "总资产：0";
            lblTotal.TextAlign = ContentAlignment.MiddleLeft;
            lblTotal.Cursor = Cursors.Hand;
            lblTotal.Click += lblTotal_Click;
            // 
            // lblInUse
            // 
            lblInUse.AutoSize = false;
            lblInUse.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblInUse.Location = new Point(12, 11);
            lblInUse.Name = "lblInUse";
            lblInUse.Size = new Size(160, 23);
            lblInUse.TabIndex = 9;
            lblInUse.Text = "在用：0";
            lblInUse.TextAlign = ContentAlignment.MiddleLeft;
            lblInUse.Cursor = Cursors.Hand;
            lblInUse.Click += lblInUse_Click;
            // 
            // lblInStock
            // 
            lblInStock.AutoSize = false;
            lblInStock.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblInStock.Location = new Point(12, 11);
            lblInStock.Name = "lblInStock";
            lblInStock.Size = new Size(160, 23);
            lblInStock.TabIndex = 10;
            lblInStock.Text = "闲置：0";
            lblInStock.TextAlign = ContentAlignment.MiddleLeft;
            lblInStock.Cursor = Cursors.Hand;
            lblInStock.Click += lblInStock_Click;
            // 
            // lblRetired
            // 
            lblRetired.AutoSize = false;
            lblRetired.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblRetired.Location = new Point(12, 11);
            lblRetired.Name = "lblRetired";
            lblRetired.Size = new Size(160, 23);
            lblRetired.TabIndex = 11;
            lblRetired.Text = "已报废：0";
            lblRetired.TextAlign = ContentAlignment.MiddleLeft;
            lblRetired.Cursor = Cursors.Hand;
            lblRetired.Click += lblRetired_Click;
            // 
            // btnBatchImport
            // 
            btnBatchImport.Anchor = AnchorStyles.Bottom;
            btnBatchImport.Location = new Point(950, 483);
            btnBatchImport.Name = "btnBatchImport";
            btnBatchImport.Size = new Size(104, 34);
            btnBatchImport.TabIndex = 12;
            btnBatchImport.Text = "📤 批量导入";
            btnBatchImport.UseVisualStyleBackColor = true;
            btnBatchImport.Click += btnBatchImport_Click;
            // 
            // cmbSiteFilter
            // 
            cmbSiteFilter.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            cmbSiteFilter.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbSiteFilter.FormattingEnabled = true;
            cmbSiteFilter.Location = new Point(1083, 90);
            cmbSiteFilter.Name = "cmbSiteFilter";
            cmbSiteFilter.Size = new Size(88, 24);
            cmbSiteFilter.TabIndex = 13;
            cmbSiteFilter.SelectedIndexChanged += FilterCombo_SelectedIndexChanged;
            // 
            // cmbDeptFilter
            // 
            cmbDeptFilter.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            cmbDeptFilter.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDeptFilter.FormattingEnabled = true;
            cmbDeptFilter.Location = new Point(1083, 121);
            cmbDeptFilter.Name = "cmbDeptFilter";
            cmbDeptFilter.Size = new Size(88, 24);
            cmbDeptFilter.TabIndex = 14;
            cmbDeptFilter.SelectedIndexChanged += FilterCombo_SelectedIndexChanged;
            // 
            // cmbTypeFilter
            // 
            cmbTypeFilter.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            cmbTypeFilter.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbTypeFilter.FormattingEnabled = true;
            cmbTypeFilter.Location = new Point(1083, 152);
            cmbTypeFilter.Name = "cmbTypeFilter";
            cmbTypeFilter.Size = new Size(88, 24);
            cmbTypeFilter.TabIndex = 15;
            cmbTypeFilter.SelectedIndexChanged += FilterCombo_SelectedIndexChanged;
            // 
            // cmbStatusFilter
            // 
            cmbStatusFilter.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            cmbStatusFilter.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatusFilter.FormattingEnabled = true;
            cmbStatusFilter.Location = new Point(1083, 183);
            cmbStatusFilter.Name = "cmbStatusFilter";
            cmbStatusFilter.Size = new Size(88, 24);
            cmbStatusFilter.TabIndex = 16;
            cmbStatusFilter.SelectedIndexChanged += FilterCombo_SelectedIndexChanged;
            // 
            // btnResetFilter
            // 
            btnResetFilter.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnResetFilter.Location = new Point(1083, 213);
            btnResetFilter.Name = "btnResetFilter";
            btnResetFilter.Size = new Size(88, 31);
            btnResetFilter.TabIndex = 17;
            btnResetFilter.Text = "🔄 重置筛选";
            btnResetFilter.UseVisualStyleBackColor = true;
            btnResetFilter.Click += btnResetFilter_Click;
            // 
            // btnChangePwd
            // 
            btnChangePwd.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnChangePwd.Location = new Point(1083, 430);
            btnChangePwd.Name = "btnChangePwd";
            btnChangePwd.Size = new Size(88, 33);
            btnChangePwd.TabIndex = 18;
            btnChangePwd.Text = "🔒 修改密码";
            btnChangePwd.UseVisualStyleBackColor = true;
            btnChangePwd.Click += btnChangePwd_Click_1;
            // 
            // btnUserMgmt
            // 
            btnUserMgmt.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnUserMgmt.Location = new Point(1083, 394);
            btnUserMgmt.Name = "btnUserMgmt";
            btnUserMgmt.Size = new Size(88, 30);
            btnUserMgmt.TabIndex = 19;
            btnUserMgmt.Text = "👤 账号管理";
            btnUserMgmt.UseVisualStyleBackColor = true;
            btnUserMgmt.Click += btnUserMgmt_Click;
            // 
            // btnKnowledgeBase
            // 
            btnKnowledgeBase.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnKnowledgeBase.Location = new Point(1083, 358);
            btnKnowledgeBase.Name = "btnKnowledgeBase";
            btnKnowledgeBase.Size = new Size(101, 34);
            btnKnowledgeBase.TabIndex = 20;
            btnKnowledgeBase.Text = "📘 故障知识库";
            btnKnowledgeBase.UseVisualStyleBackColor = true;
            btnKnowledgeBase.Click += btnKnowledgeBase_Click_1;
            // 
            // btnInventoryMgmt
            // 
            btnInventoryMgmt.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnInventoryMgmt.Location = new Point(1083, 322);
            btnInventoryMgmt.Name = "btnInventoryMgmt";
            btnInventoryMgmt.Size = new Size(88, 32);
            btnInventoryMgmt.TabIndex = 21;
            btnInventoryMgmt.Text = "📋 资产盘点";
            btnInventoryMgmt.UseVisualStyleBackColor = true;
            btnInventoryMgmt.Click += btnInventoryMgmt_Click;
            // 
            // lblSpare
            // 
            lblSpare.AutoSize = false;
            lblSpare.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSpare.Location = new Point(12, 11);
            lblSpare.Name = "lblSpare";
            lblSpare.Size = new Size(160, 23);
            lblSpare.TabIndex = 22;
            lblSpare.Text = "备用：0";
            lblSpare.TextAlign = ContentAlignment.MiddleLeft;
            lblSpare.Cursor = Cursors.Hand;
            lblSpare.Click += lblSpare_Click;
            // 
            // pnlCardTotal
            // 
            pnlCardTotal.BackColor = Color.FromArgb(238, 242, 255);
            pnlCardTotal.Location = new Point(10, 38);
            pnlCardTotal.Name = "pnlCardTotal";
            pnlCardTotal.Size = new Size(180, 45);
            pnlCardTotal.TabIndex = 26;
            // 
            // pnlCardInUse
            // 
            pnlCardInUse.BackColor = Color.FromArgb(236, 253, 245);
            pnlCardInUse.Location = new Point(200, 38);
            pnlCardInUse.Name = "pnlCardInUse";
            pnlCardInUse.Size = new Size(180, 45);
            pnlCardInUse.TabIndex = 27;
            // 
            // pnlCardInStock
            // 
            pnlCardInStock.BackColor = Color.FromArgb(254, 243, 199);
            pnlCardInStock.Location = new Point(390, 38);
            pnlCardInStock.Name = "pnlCardInStock";
            pnlCardInStock.Size = new Size(180, 45);
            pnlCardInStock.TabIndex = 28;
            // 
            // pnlCardSpare
            // 
            pnlCardSpare.BackColor = Color.FromArgb(239, 246, 255);
            pnlCardSpare.Location = new Point(580, 38);
            pnlCardSpare.Name = "pnlCardSpare";
            pnlCardSpare.Size = new Size(180, 45);
            pnlCardSpare.TabIndex = 29;
            // 
            // pnlCardRetired
            // 
            pnlCardRetired.BackColor = Color.FromArgb(255, 228, 230);
            pnlCardRetired.Location = new Point(770, 38);
            pnlCardRetired.Name = "pnlCardRetired";
            pnlCardRetired.Size = new Size(180, 45);
            pnlCardRetired.TabIndex = 30;
            // 
            // statusStrip1
            // 
            statusStrip1.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            statusStrip1.BackColor = Color.FromArgb(248, 250, 252);
            statusStrip1.Items.AddRange(new ToolStripItem[] { lblStatusInfo });
            statusStrip1.Location = new Point(0, 526);
            statusStrip1.Name = "statusStrip1";
            statusStrip1.Size = new Size(1183, 22);
            statusStrip1.TabIndex = 23;
            statusStrip1.Text = "statusStrip1";
            // 
            // lblStatusInfo
            // 
            lblStatusInfo.ForeColor = Color.FromArgb(100, 116, 139);
            lblStatusInfo.Name = "lblStatusInfo";
            lblStatusInfo.Size = new Size(39, 17);
            lblStatusInfo.Text = "就绪";
            // 
            // btnDashboard
            // 
            btnDashboard.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnDashboard.Location = new Point(1083, 250);
            btnDashboard.Name = "btnDashboard";
            btnDashboard.Size = new Size(88, 32);
            btnDashboard.TabIndex = 24;
            btnDashboard.Text = "📊 图表分析";
            btnDashboard.UseVisualStyleBackColor = true;
            btnDashboard.Click += btnDashboard_Click;
            // 
            // btnRecycleBin
            // 
            btnRecycleBin.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnRecycleBin.Location = new Point(1083, 286);
            btnRecycleBin.Name = "btnRecycleBin";
            btnRecycleBin.Size = new Size(88, 32);
            btnRecycleBin.TabIndex = 25;
            btnRecycleBin.Text = "🗑️ 回收站";
            btnRecycleBin.UseVisualStyleBackColor = true;
            btnRecycleBin.Click += btnRecycleBin_Click;
            // 
            // Form1
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(1183, 548);
            pnlCardTotal.Controls.Add(lblTotal);
            pnlCardInUse.Controls.Add(lblInUse);
            pnlCardInStock.Controls.Add(lblInStock);
            pnlCardSpare.Controls.Add(lblSpare);
            pnlCardRetired.Controls.Add(lblRetired);
            Controls.Add(statusStrip1);
            Controls.Add(btnInventoryMgmt);
            Controls.Add(btnRecycleBin);
            Controls.Add(btnDashboard);
            Controls.Add(btnKnowledgeBase);
            Controls.Add(btnUserMgmt);
            Controls.Add(btnChangePwd);
            Controls.Add(btnResetFilter);
            Controls.Add(cmbStatusFilter);
            Controls.Add(cmbTypeFilter);
            Controls.Add(cmbDeptFilter);
            Controls.Add(cmbSiteFilter);
            Controls.Add(btnBatchImport);
            Controls.Add(pnlCardRetired);
            Controls.Add(pnlCardSpare);
            Controls.Add(pnlCardInStock);
            Controls.Add(pnlCardInUse);
            Controls.Add(pnlCardTotal);
            Controls.Add(chkShowRetired);
            Controls.Add(button4);
            Controls.Add(button3);
            Controls.Add(button2);
            Controls.Add(textBox1);
            Controls.Add(dataGridView1);
            Controls.Add(button1);
            Name = "Form1";
            Text = "BGXIT资产管理";
            ZoomScaleRect = new Rectangle(15, 15, 1149, 531);
            Load += Form1_Load;
            FormClosing += Form1_FormClosing;
            ((System.ComponentModel.ISupportInitialize)dataGridView1).EndInit();
            contextMenuStrip1.ResumeLayout(false);
            statusStrip1.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Button button1;
        private DataGridView dataGridView1;
        private TextBox textBox1;
        private Button button2;
        private Button button3;
        private ContextMenuStrip contextMenuStrip1;
        private ToolStripMenuItem 一键报废ToolStripMenuItem;
        private ToolStripMenuItem 编辑此设备ToolStripMenuItem;
        private Button button4;
        private CheckBox chkShowRetired;
        private Label lblTotal;
        private Label lblInUse;
        private Label lblInStock;
        private Label lblRetired;
        private ToolStripMenuItem toolStripMenuItem1;
        private ToolStripMenuItem 办理设备转移ToolStripMenuItem;
        private Button btnBatchImport;
        private ComboBox cmbSiteFilter;
        private ComboBox cmbDeptFilter;
        private ComboBox cmbTypeFilter;
        private ComboBox cmbStatusFilter;
        private Button btnResetFilter;
        private Button btnChangePwd;
        private Button btnUserMgmt;
        private ToolStripMenuItem 打印导出资产标签ToolStripMenuItem;
        private Button btnKnowledgeBase;
        private ToolStripMenuItem 登记设备报修ToolStripMenuItem;
        private Button btnInventoryMgmt;
        private Label lblSpare;
        private StatusStrip statusStrip1;
        private ToolStripStatusLabel lblStatusInfo;
        private Button btnDashboard;
        private Button btnRecycleBin;
        private ToolStripMenuItem 复制设备信息ToolStripMenuItem;
        private ToolStripMenuItem 删除此设备ToolStripMenuItem;
        private Panel pnlCardTotal;
        private Panel pnlCardInUse;
        private Panel pnlCardInStock;
        private Panel pnlCardSpare;
        private Panel pnlCardRetired;
    }
}
