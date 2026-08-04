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
            ((System.ComponentModel.ISupportInitialize)dgvKnowledge).BeginInit();
            contextMenuStrip1.SuspendLayout();
            SuspendLayout();
            // 
            // txtSearchKey
            // 
            txtSearchKey.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            txtSearchKey.Location = new Point(574, 22);
            txtSearchKey.Multiline = true;
            txtSearchKey.Name = "txtSearchKey";
            txtSearchKey.Size = new Size(305, 23);
            txtSearchKey.TabIndex = 0;
            txtSearchKey.Text = "提示: 输入关键字、现象或解决方案，如: 蓝屏 AHCI";
            txtSearchKey.KeyDown += txtSearchKey_KeyDown;
            // 
            // btnSearch
            // 
            btnSearch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnSearch.Location = new Point(885, 22);
            btnSearch.Name = "btnSearch";
            btnSearch.Size = new Size(75, 23);
            btnSearch.TabIndex = 1;
            btnSearch.Text = "搜索";
            btnSearch.UseVisualStyleBackColor = true;
            btnSearch.Click += btnSearch_Click;
            // 
            // btnAddWorkOrder
            // 
            btnAddWorkOrder.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnAddWorkOrder.Location = new Point(975, 22);
            btnAddWorkOrder.Name = "btnAddWorkOrder";
            btnAddWorkOrder.Size = new Size(107, 23);
            btnAddWorkOrder.TabIndex = 2;
            btnAddWorkOrder.Text = "+ 新增维修记录";
            btnAddWorkOrder.UseVisualStyleBackColor = true;
            btnAddWorkOrder.Click += btnAddWorkOrder_Click;
            // 
            // dgvKnowledge
            // 
            dgvKnowledge.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            dgvKnowledge.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvKnowledge.ContextMenuStrip = contextMenuStrip1;
            dgvKnowledge.Location = new Point(12, 62);
            dgvKnowledge.Name = "dgvKnowledge";
            dgvKnowledge.Size = new Size(1070, 188);
            dgvKnowledge.TabIndex = 3;
            dgvKnowledge.CellMouseDown += dgvKnowledge_CellMouseDown;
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
            // txtDetailSymptom
            // 
            txtDetailSymptom.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            txtDetailSymptom.Location = new Point(12, 282);
            txtDetailSymptom.Multiline = true;
            txtDetailSymptom.Name = "txtDetailSymptom";
            txtDetailSymptom.ReadOnly = true;
            txtDetailSymptom.Size = new Size(1070, 88);
            txtDetailSymptom.TabIndex = 4;
            // 
            // txtDetailSolution
            // 
            txtDetailSolution.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            txtDetailSolution.Location = new Point(12, 393);
            txtDetailSolution.Multiline = true;
            txtDetailSolution.Name = "txtDetailSolution";
            txtDetailSolution.ReadOnly = true;
            txtDetailSolution.Size = new Size(1070, 102);
            txtDetailSolution.TabIndex = 5;
            // 
            // label1
            // 
            label1.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            label1.AutoSize = true;
            label1.Location = new Point(12, 262);
            label1.Name = "label1";
            label1.Size = new Size(56, 17);
            label1.TabIndex = 6;
            label1.Text = "故障现象";
            // 
            // label2
            // 
            label2.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            label2.AutoSize = true;
            label2.Location = new Point(12, 373);
            label2.Name = "label2";
            label2.Size = new Size(56, 17);
            label2.TabIndex = 7;
            label2.Text = "解决方案";
            // 
            // FormKnowledgeBase
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1094, 507);
            Controls.Add(label2);
            Controls.Add(label1);
            Controls.Add(txtDetailSolution);
            Controls.Add(txtDetailSymptom);
            Controls.Add(dgvKnowledge);
            Controls.Add(btnAddWorkOrder);
            Controls.Add(btnSearch);
            Controls.Add(txtSearchKey);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Name = "FormKnowledgeBase";
            Text = "FormKnowledgeBase";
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
        private ContextMenuStrip contextMenuStrip1;
        private ToolStripMenuItem 编辑更新此记录ToolStripMenuItem;
        private ToolStripMenuItem 删除此记录ToolStripMenuItem;
    }
}