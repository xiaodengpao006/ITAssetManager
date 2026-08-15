namespace ITAssetManager
{
    partial class FormKnowledgeBase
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
            txtSearchKey = new TextBox();
            btnSearch = new Button();
            btnAddWorkOrder = new Button();
            dgvKnowledge = new DataGridView();
            contextMenuStrip1 = new ContextMenuStrip(components);
            编辑更新此记录ToolStripMenuItem = new ToolStripMenuItem();
            删除此记录ToolStripMenuItem = new ToolStripMenuItem();
            txtDetailSymptom = new TextBox();
            txtDetailSolution = new TextBox();
            label1 = new Label();
            label2 = new Label();
            lblPageTitle = new Label();
            ((System.ComponentModel.ISupportInitialize)dgvKnowledge).BeginInit();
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
            lblPageTitle.TabIndex = 8;
            lblPageTitle.Text = "维修知识库";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSearchKey
            // 
            txtSearchKey.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            txtSearchKey.Location = new Point(16, 78);
            txtSearchKey.Multiline = true;
            txtSearchKey.Name = "txtSearchKey";
            txtSearchKey.PlaceholderText = "输入关键字、现象或解决方案，如：蓝屏 AHCI";
            txtSearchKey.Size = new Size(560, 32);
            txtSearchKey.TabIndex = 0;
            txtSearchKey.KeyDown += txtSearchKey_KeyDown;
            // 
            // btnSearch
            // 
            btnSearch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnSearch.Location = new Point(692, 78);
            btnSearch.Name = "btnSearch";
            btnSearch.Size = new Size(90, 32);
            btnSearch.TabIndex = 1;
            btnSearch.Text = "搜索";
            btnSearch.UseVisualStyleBackColor = true;
            btnSearch.Click += btnSearch_Click;
            // 
            // btnAddWorkOrder
            // 
            btnAddWorkOrder.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnAddWorkOrder.Location = new Point(988, 78);
            btnAddWorkOrder.Name = "btnAddWorkOrder";
            btnAddWorkOrder.Size = new Size(90, 32);
            btnAddWorkOrder.TabIndex = 2;
            btnAddWorkOrder.Text = "新增维修记录";
            btnAddWorkOrder.UseVisualStyleBackColor = true;
            btnAddWorkOrder.Click += btnAddWorkOrder_Click;
            // 
            // dgvKnowledge
            // 
            dgvKnowledge.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            dgvKnowledge.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvKnowledge.ContextMenuStrip = contextMenuStrip1;
            dgvKnowledge.Location = new Point(16, 122);
            dgvKnowledge.Name = "dgvKnowledge";
            dgvKnowledge.Size = new Size(1062, 180);
            dgvKnowledge.TabIndex = 3;
            dgvKnowledge.CellMouseDown += dgvKnowledge_CellMouseDown;
            dgvKnowledge.SelectionChanged += dgvKnowledge_SelectionChanged;
            // 
            // contextMenuStrip1
            // 
            contextMenuStrip1.Items.AddRange(new ToolStripItem[] { 编辑更新此记录ToolStripMenuItem, 删除此记录ToolStripMenuItem });
            contextMenuStrip1.Name = "contextMenuStrip1";
            contextMenuStrip1.Size = new Size(166, 48);
            // 
            // 编辑更新此记录ToolStripMenuItem
            // 
            编辑更新此记录ToolStripMenuItem.Name = "编辑更新此记录ToolStripMenuItem";
            编辑更新此记录ToolStripMenuItem.Size = new Size(165, 22);
            编辑更新此记录ToolStripMenuItem.Text = "编辑/更新此记录";
            编辑更新此记录ToolStripMenuItem.Click += btnAddWorkOrder_Click;
            // 
            // 删除此记录ToolStripMenuItem
            // 
            删除此记录ToolStripMenuItem.Name = "删除此记录ToolStripMenuItem";
            删除此记录ToolStripMenuItem.Size = new Size(165, 22);
            删除此记录ToolStripMenuItem.Text = "删除此记录";
            删除此记录ToolStripMenuItem.Click += 删除此记录ToolStripMenuItem_Click;
            // 
            // label1
            // 
            label1.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.FromArgb(15, 23, 42);
            label1.Location = new Point(16, 314);
            label1.Name = "label1";
            label1.Size = new Size(160, 24);
            label1.TabIndex = 6;
            label1.Text = "故障现象";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtDetailSymptom
            // 
            txtDetailSymptom.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            txtDetailSymptom.Location = new Point(16, 344);
            txtDetailSymptom.Multiline = true;
            txtDetailSymptom.Name = "txtDetailSymptom";
            txtDetailSymptom.ReadOnly = true;
            txtDetailSymptom.Size = new Size(1062, 90);
            txtDetailSymptom.TabIndex = 4;
            // 
            // label2
            // 
            label2.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Location = new Point(16, 446);
            label2.Name = "label2";
            label2.Size = new Size(160, 24);
            label2.TabIndex = 7;
            label2.Text = "解决方案";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtDetailSolution
            // 
            txtDetailSolution.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            txtDetailSolution.Location = new Point(16, 476);
            txtDetailSolution.Multiline = true;
            txtDetailSolution.Name = "txtDetailSolution";
            txtDetailSolution.ReadOnly = true;
            txtDetailSolution.Size = new Size(1062, 130);
            txtDetailSolution.TabIndex = 5;
            // 
            // FormKnowledgeBase
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(1094, 626);
            Controls.Add(lblPageTitle);
            Controls.Add(label2);
            Controls.Add(label1);
            Controls.Add(txtDetailSolution);
            Controls.Add(txtDetailSymptom);
            Controls.Add(dgvKnowledge);
            Controls.Add(btnAddWorkOrder);
            Controls.Add(btnSearch);
            Controls.Add(txtSearchKey);
            Name = "FormKnowledgeBase";
            Text = "IT 运维故障与解决方案知识库";
            ZoomScaleRect = new Rectangle(15, 15, 1094, 626);
            Load += FormKnowledgeBase_Load;
            ((System.ComponentModel.ISupportInitialize)dgvKnowledge).EndInit();
            contextMenuStrip1.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private TextBox txtSearchKey;
        private Button btnSearch;
        private Button btnAddWorkOrder;
        private DataGridView dgvKnowledge;
        private TextBox txtDetailSymptom;
        private TextBox txtDetailSolution;
        private Label label1;
        private Label label2;
        private Label lblPageTitle;
        private ContextMenuStrip contextMenuStrip1;
        private ToolStripMenuItem 编辑更新此记录ToolStripMenuItem;
        private ToolStripMenuItem 删除此记录ToolStripMenuItem;
    }
}