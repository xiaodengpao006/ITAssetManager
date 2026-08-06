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
            ((System.ComponentModel.ISupportInitialize)dgvInventory).BeginInit();
            contextMenuStrip1.SuspendLayout();
            SuspendLayout();
            // 
            // cmbTasks
            // 
            cmbTasks.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            cmbTasks.FormattingEnabled = true;
            cmbTasks.Location = new Point(648, 38);
            cmbTasks.Name = "cmbTasks";
            cmbTasks.Size = new Size(250, 24);
            cmbTasks.TabIndex = 0;
            cmbTasks.Click += cmbTasks_SelectedIndexChanged;
            // 
            // btnCreateTask
            // 
            btnCreateTask.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCreateTask.Location = new Point(921, 38);
            btnCreateTask.Name = "btnCreateTask";
            btnCreateTask.Size = new Size(133, 33);
            btnCreateTask.TabIndex = 1;
            btnCreateTask.Text = "+ 发起新盘点批次";
            btnCreateTask.UseVisualStyleBackColor = true;
            btnCreateTask.Click += btnCreateTask_Click;
            // 
            // btnFinishTask
            // 
            btnFinishTask.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnFinishTask.Location = new Point(939, 462);
            btnFinishTask.Name = "btnFinishTask";
            btnFinishTask.Size = new Size(105, 32);
            btnFinishTask.TabIndex = 2;
            btnFinishTask.Text = "结束当前盘点";
            btnFinishTask.UseVisualStyleBackColor = true;
            btnFinishTask.Click += btnFinishTask_Click;
            // 
            // lblInventoried
            // 
            lblInventoried.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            lblInventoried.Location = new Point(455, 95);
            lblInventoried.Name = "lblInventoried";
            lblInventoried.Size = new Size(133, 26);
            lblInventoried.TabIndex = 7;
            lblInventoried.Text = "已盘点：0";
            // 
            // lblTaskTotal
            // 
            lblTaskTotal.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            lblTaskTotal.Location = new Point(233, 95);
            lblTaskTotal.Name = "lblTaskTotal";
            lblTaskTotal.Size = new Size(143, 26);
            lblTaskTotal.TabIndex = 8;
            lblTaskTotal.Text = "应盘总量：0";
            // 
            // lblPending
            // 
            lblPending.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            lblPending.Location = new Point(648, 95);
            lblPending.Name = "lblPending";
            lblPending.Size = new Size(144, 26);
            lblPending.TabIndex = 9;
            lblPending.Text = "待盘点：0";
            // 
            // btnExportReport
            // 
            btnExportReport.Anchor = AnchorStyles.Bottom;
            btnExportReport.Location = new Point(469, 462);
            btnExportReport.Name = "btnExportReport";
            btnExportReport.Size = new Size(153, 32);
            btnExportReport.TabIndex = 11;
            btnExportReport.Text = "导出盘点分析报告";
            btnExportReport.UseVisualStyleBackColor = true;
            btnExportReport.Click += btnExportReport_Click;
            // 
            // dgvInventory
            // 
            dgvInventory.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            dgvInventory.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvInventory.ContextMenuStrip = contextMenuStrip1;
            dgvInventory.Location = new Point(2, 124);
            dgvInventory.Name = "dgvInventory";
            dgvInventory.Size = new Size(1064, 332);
            dgvInventory.TabIndex = 13;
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
            // txtScanInput
            // 
            txtScanInput.Anchor = AnchorStyles.Left;
            txtScanInput.Font = new Font("Microsoft YaHei UI", 14.25F, FontStyle.Regular, GraphicsUnit.Point, 134);
            txtScanInput.Location = new Point(14, 57);
            txtScanInput.Name = "txtScanInput";
            txtScanInput.Size = new Size(461, 32);
            txtScanInput.TabIndex = 14;
            txtScanInput.Text = "提示: 请对准二维码扫码或输入资产编号后按回车";
            // 
            // btnDeleteTask
            // 
            btnDeleteTask.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnDeleteTask.Location = new Point(921, 77);
            btnDeleteTask.Name = "btnDeleteTask";
            btnDeleteTask.Size = new Size(133, 31);
            btnDeleteTask.TabIndex = 15;
            btnDeleteTask.Text = "删除整个盘点批次";
            btnDeleteTask.UseVisualStyleBackColor = true;
            btnDeleteTask.Click += btnDeleteTask_Click;
            // 
            // FormInventory
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(1066, 509);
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
            Name = "FormInventory";
            Text = "FormInventory";
            ZoomScaleRect = new Rectangle(15, 15, 1066, 509);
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
        private Label label1;
        private Label label2;
        private Label label3;
        private TextBox lblInventoried;
        private TextBox lblTaskTotal;
        private TextBox lblPending;
        private DataGridView dataGridView1;
        private Button btnExportReport;
        private DataGridView dgvInventory;
        private TextBox txtScanInput;
        private ContextMenuStrip contextMenuStrip1;
        private ToolStripMenuItem 一键修正责任人部门ToolStripMenuItem;
        private ToolStripMenuItem 标记为疑丢失异常ToolStripMenuItem;
        private Button btnDeleteTask;
        private ToolStripMenuItem 重置为待盘点ToolStripMenuItem;
        private ToolStripMenuItem 从本次盘点中剔除ToolStripMenuItem;
    }
}