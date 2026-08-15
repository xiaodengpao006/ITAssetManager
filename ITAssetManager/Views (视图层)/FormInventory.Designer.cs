namespace ITAssetManager
{
    partial class FormInventory
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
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
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            cmbTasks = new ComboBox();
            btnCreateTask = new Button();
            btnFinishTask = new Button();
            lblInventoried = new TextBox();
            lblTaskTotal = new TextBox();
            lblPending = new TextBox();
            btnExportReport = new Button();
            dgvInventory = new DataGridView();
            contextMenuStrip1 = new ContextMenuStrip(components);
            一键修正责任人部门ToolStripMenuItem = new ToolStripMenuItem();
            标记为疑丢失异常ToolStripMenuItem = new ToolStripMenuItem();
            重置为待盘点ToolStripMenuItem = new ToolStripMenuItem();
            从本次盘点中剔除ToolStripMenuItem = new ToolStripMenuItem();
            txtScanInput = new TextBox();
            btnDeleteTask = new Button();
            lblPageTitle = new Label();
            lblScanTitle = new Label();
            lblTaskSection = new Label();
            ((System.ComponentModel.ISupportInitialize)dgvInventory).BeginInit();
            contextMenuStrip1.SuspendLayout();
            SuspendLayout();
            // 
            // lblPageTitle
            // 
            lblPageTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPageTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblPageTitle.Location = new Point(16, 40);
            lblPageTitle.Name = "lblPageTitle";
            lblPageTitle.Size = new Size(300, 32);
            lblPageTitle.TabIndex = 16;
            lblPageTitle.Text = "盘点管理";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblScanTitle
            // 
            lblScanTitle.AutoSize = false;
            lblScanTitle.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblScanTitle.ForeColor = Color.FromArgb(100, 116, 139);
            lblScanTitle.Location = new Point(16, 74);
            lblScanTitle.Name = "lblScanTitle";
            lblScanTitle.Size = new Size(200, 22);
            lblScanTitle.TabIndex = 17;
            lblScanTitle.Text = "扫码盘点（回车确认）";
            lblScanTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtScanInput
            // 
            txtScanInput.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            txtScanInput.Font = new Font("Microsoft YaHei UI", 14.25F, FontStyle.Regular, GraphicsUnit.Point, 134);
            txtScanInput.Location = new Point(16, 102);
            txtScanInput.Name = "txtScanInput";
            txtScanInput.PlaceholderText = "请对准二维码扫码或输入资产编号后按回车";
            txtScanInput.Size = new Size(560, 44);
            txtScanInput.TabIndex = 14;
            // 
            // lblTaskSection
            // 
            lblTaskSection.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblTaskSection.AutoSize = false;
            lblTaskSection.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblTaskSection.ForeColor = Color.FromArgb(100, 116, 139);
            lblTaskSection.Location = new Point(700, 74);
            lblTaskSection.Name = "lblTaskSection";
            lblTaskSection.Size = new Size(200, 22);
            lblTaskSection.TabIndex = 18;
            lblTaskSection.Text = "当前盘点批次";
            lblTaskSection.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbTasks
            // 
            cmbTasks.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            cmbTasks.FormattingEnabled = true;
            cmbTasks.Location = new Point(700, 102);
            cmbTasks.Name = "cmbTasks";
            cmbTasks.Size = new Size(260, 30);
            cmbTasks.TabIndex = 0;
            cmbTasks.SelectedIndexChanged += cmbTasks_SelectedIndexChanged;
            // 
            // btnCreateTask
            // 
            btnCreateTask.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCreateTask.Location = new Point(970, 102);
            btnCreateTask.Name = "btnCreateTask";
            btnCreateTask.Size = new Size(114, 40);
            btnCreateTask.TabIndex = 1;
            btnCreateTask.Text = "发起新批次";
            btnCreateTask.UseVisualStyleBackColor = true;
            btnCreateTask.Click += btnCreateTask_Click;
            // 
            // btnDeleteTask
            // 
            btnDeleteTask.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnDeleteTask.Location = new Point(970, 148);
            btnDeleteTask.Name = "btnDeleteTask";
            btnDeleteTask.Size = new Size(114, 40);
            btnDeleteTask.TabIndex = 15;
            btnDeleteTask.Text = "删除整个批次";
            btnDeleteTask.UseVisualStyleBackColor = true;
            btnDeleteTask.Click += btnDeleteTask_Click;
            // 
            // lblTaskTotal
            // 
            lblTaskTotal.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            lblTaskTotal.BorderStyle = BorderStyle.None;
            lblTaskTotal.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblTaskTotal.ForeColor = Color.FromArgb(79, 70, 229);
            lblTaskTotal.Location = new Point(16, 158);
            lblTaskTotal.Name = "lblTaskTotal";
            lblTaskTotal.ReadOnly = true;
            lblTaskTotal.Size = new Size(160, 26);
            lblTaskTotal.TabIndex = 8;
            lblTaskTotal.Text = "应盘总量：0";
            // 
            // lblInventoried
            // 
            lblInventoried.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            lblInventoried.BorderStyle = BorderStyle.None;
            lblInventoried.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblInventoried.ForeColor = Color.FromArgb(4, 120, 87);
            lblInventoried.Location = new Point(186, 158);
            lblInventoried.Name = "lblInventoried";
            lblInventoried.ReadOnly = true;
            lblInventoried.Size = new Size(160, 26);
            lblInventoried.TabIndex = 7;
            lblInventoried.Text = "已盘点：0";
            // 
            // lblPending
            // 
            lblPending.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            lblPending.BorderStyle = BorderStyle.None;
            lblPending.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPending.ForeColor = Color.FromArgb(180, 83, 9);
            lblPending.Location = new Point(356, 158);
            lblPending.Name = "lblPending";
            lblPending.ReadOnly = true;
            lblPending.Size = new Size(160, 26);
            lblPending.TabIndex = 9;
            lblPending.Text = "待盘点：0";
            // 
            // dgvInventory
            // 
            dgvInventory.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvInventory.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvInventory.ContextMenuStrip = contextMenuStrip1;
            dgvInventory.Location = new Point(16, 190);
            dgvInventory.Name = "dgvInventory";
            dgvInventory.Size = new Size(1068, 420);
            dgvInventory.TabIndex = 13;
            dgvInventory.CellFormatting += dgvInventory_CellFormatting;
            dgvInventory.CellMouseDown += dgvInventory_CellMouseDown;
            // 
            // contextMenuStrip1
            // 
            contextMenuStrip1.Items.AddRange(new ToolStripItem[] { 一键修正责任人部门ToolStripMenuItem, 标记为疑丢失异常ToolStripMenuItem, 重置为待盘点ToolStripMenuItem, 从本次盘点中剔除ToolStripMenuItem });
            contextMenuStrip1.Name = "contextMenuStrip1";
            contextMenuStrip1.Size = new Size(178, 92);
            // 
            // 一键修正责任人部门ToolStripMenuItem
            // 
            一键修正责任人部门ToolStripMenuItem.Name = "一键修正责任人部门ToolStripMenuItem";
            一键修正责任人部门ToolStripMenuItem.Size = new Size(177, 22);
            一键修正责任人部门ToolStripMenuItem.Text = "修正责任人与部门";
            一键修正责任人部门ToolStripMenuItem.Click += 一键修正责任人部门ToolStripMenuItem_Click;
            // 
            // 标记为疑丢失异常ToolStripMenuItem
            // 
            标记为疑丢失异常ToolStripMenuItem.Name = "标记为疑丢失异常ToolStripMenuItem";
            标记为疑丢失异常ToolStripMenuItem.Size = new Size(177, 22);
            标记为疑丢失异常ToolStripMenuItem.Text = "标记为疑丢失/异常";
            标记为疑丢失异常ToolStripMenuItem.Click += 标记为疑丢失异常ToolStripMenuItem_Click;
            // 
            // 重置为待盘点ToolStripMenuItem
            // 
            重置为待盘点ToolStripMenuItem.Name = "重置为待盘点ToolStripMenuItem";
            重置为待盘点ToolStripMenuItem.Size = new Size(177, 22);
            重置为待盘点ToolStripMenuItem.Text = "重置为待盘点";
            重置为待盘点ToolStripMenuItem.Click += 重置为待盘点ToolStripMenuItem_Click;
            // 
            // 从本次盘点中剔除ToolStripMenuItem
            // 
            从本次盘点中剔除ToolStripMenuItem.Name = "从本次盘点中剔除ToolStripMenuItem";
            从本次盘点中剔除ToolStripMenuItem.Size = new Size(177, 22);
            从本次盘点中剔除ToolStripMenuItem.Text = "从本次盘点中剔除";
            从本次盘点中剔除ToolStripMenuItem.Click += 从本次盘点剔除ToolStripMenuItem_Click;
            // 
            // btnFinishTask
            // 
            btnFinishTask.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnFinishTask.Location = new Point(860, 622);
            btnFinishTask.Name = "btnFinishTask";
            btnFinishTask.Size = new Size(120, 40);
            btnFinishTask.TabIndex = 2;
            btnFinishTask.Text = "结束当前盘点";
            btnFinishTask.UseVisualStyleBackColor = true;
            btnFinishTask.Click += btnFinishTask_Click;
            // 
            // btnExportReport
            // 
            btnExportReport.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnExportReport.Location = new Point(16, 622);
            btnExportReport.Name = "btnExportReport";
            btnExportReport.Size = new Size(160, 40);
            btnExportReport.TabIndex = 11;
            btnExportReport.Text = "导出盘点分析报告";
            btnExportReport.UseVisualStyleBackColor = true;
            btnExportReport.Click += btnExportReport_Click;
            // 
            // FormInventory
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(1100, 674);
            Controls.Add(btnDeleteTask);
            Controls.Add(txtScanInput);
            Controls.Add(dgvInventory);
            Controls.Add(btnExportReport);
            Controls.Add(lblPending);
            Controls.Add(lblTaskTotal);
            Controls.Add(lblInventoried);
            Controls.Add(btnFinishTask);
            Controls.Add(btnCreateTask);
            Controls.Add(cmbTasks);
            Controls.Add(lblTaskSection);
            Controls.Add(lblScanTitle);
            Controls.Add(lblPageTitle);
            Name = "FormInventory";
            Text = "IT 资产盘点管理中心";
            ZoomScaleRect = new Rectangle(15, 15, 1100, 674);
            Load += FormInventory_Load;
            KeyDown += txtScanInput_KeyDown;
            ((System.ComponentModel.ISupportInitialize)dgvInventory).EndInit();
            contextMenuStrip1.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private ComboBox cmbTasks;
        private Button btnCreateTask;
        private Button btnFinishTask;
        private TextBox lblInventoried;
        private TextBox lblTaskTotal;
        private TextBox lblPending;
        private Button btnExportReport;
        private DataGridView dgvInventory;
        private TextBox txtScanInput;
        private ContextMenuStrip contextMenuStrip1;
        private ToolStripMenuItem 一键修正责任人部门ToolStripMenuItem;
        private ToolStripMenuItem 标记为疑丢失异常ToolStripMenuItem;
        private Button btnDeleteTask;
        private ToolStripMenuItem 重置为待盘点ToolStripMenuItem;
        private ToolStripMenuItem 从本次盘点中剔除ToolStripMenuItem;
        private Label lblPageTitle;
        private Label lblScanTitle;
        private Label lblTaskSection;
    }
}