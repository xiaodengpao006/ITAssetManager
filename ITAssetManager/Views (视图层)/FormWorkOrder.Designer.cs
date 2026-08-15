namespace ITAssetManager
{
    partial class FormWorkOrder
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
            txtSWNo = new TextBox();
            txtRequester = new TextBox();
            cmbCategory = new ComboBox();
            chkIsResolved = new CheckBox();
            txtSymptom = new TextBox();
            txtSolution = new TextBox();
            txtKeywords = new TextBox();
            btnSave = new Button();
            label1 = new Label();
            label2 = new Label();
            label3 = new Label();
            label4 = new Label();
            label5 = new Label();
            lblPageTitle = new Label();
            pnlCard = new Panel();
            tlpCard = new TableLayoutPanel();
            lblSectionAsset = new Label();
            lblKeywords = new Label();
            pnlCard.SuspendLayout();
            tlpCard.SuspendLayout();
            SuspendLayout();
            // 
            // lblPageTitle
            // 
            lblPageTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPageTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblPageTitle.Location = new Point(16, 12);
            lblPageTitle.Name = "lblPageTitle";
            lblPageTitle.Size = new Size(300, 32);
            lblPageTitle.TabIndex = 13;
            lblPageTitle.Text = "维修工单";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(tlpCard);
            pnlCard.Location = new Point(16, 52);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(728, 460);
            pnlCard.TabIndex = 14;
            // 
            // tlpCard
            // 
            tlpCard.ColumnCount = 3;
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            tlpCard.Controls.Add(lblSectionAsset, 0, 0);
            tlpCard.Controls.Add(chkIsResolved, 1, 2);
            tlpCard.Controls.Add(txtSymptom, 0, 4);
            tlpCard.Controls.Add(txtSolution, 0, 6);
            tlpCard.Controls.Add(label4, 0, 3);
            tlpCard.Controls.Add(label5, 0, 5);
            tlpCard.Dock = DockStyle.Fill;
            tlpCard.Location = new Point(40, 40);
            tlpCard.Margin = new Padding(40, 40, 40, 20);
            tlpCard.Name = "tlpCard";
            tlpCard.RowCount = 7;
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
            tlpCard.Size = new Size(648, 400);
            tlpCard.TabIndex = 17;
            tlpCard.SetColumnSpan(lblSectionAsset, 3);
            tlpCard.SetColumnSpan(txtSymptom, 3);
            tlpCard.SetColumnSpan(txtSolution, 3);
            tlpCard.SetColumnSpan(label4, 3);
            tlpCard.SetColumnSpan(label5, 3);
            // 
            // lblSectionAsset
            // 
            lblSectionAsset.Dock = DockStyle.Fill;
            lblSectionAsset.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSectionAsset.ForeColor = Color.FromArgb(15, 23, 42);
            lblSectionAsset.Name = "lblSectionAsset";
            lblSectionAsset.Size = new Size(648, 30);
            lblSectionAsset.TabIndex = 15;
            lblSectionAsset.Text = "资产信息";
            lblSectionAsset.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label1
            // 
            label1.AutoSize = false;
            label1.Dock = DockStyle.Top;
            label1.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.FromArgb(15, 23, 42);
            label1.Height = 20;
            label1.Name = "label1";
            label1.TabIndex = 8;
            label1.Text = "资产编号";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSWNo
            // 
            txtSWNo.Dock = DockStyle.Fill;
            txtSWNo.Name = "txtSWNo";
            txtSWNo.TabIndex = 0;
            // 
            // label2
            // 
            label2.AutoSize = false;
            label2.Dock = DockStyle.Top;
            label2.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Height = 20;
            label2.Name = "label2";
            label2.TabIndex = 9;
            label2.Text = "报修人";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtRequester
            // 
            txtRequester.Dock = DockStyle.Fill;
            txtRequester.Name = "txtRequester";
            txtRequester.TabIndex = 1;
            // 
            // label3
            // 
            label3.AutoSize = false;
            label3.Dock = DockStyle.Top;
            label3.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label3.ForeColor = Color.FromArgb(15, 23, 42);
            label3.Height = 20;
            label3.Name = "label3";
            label3.TabIndex = 10;
            label3.Text = "故障分类";
            label3.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbCategory
            // 
            cmbCategory.Dock = DockStyle.Fill;
            cmbCategory.FormattingEnabled = true;
            cmbCategory.Name = "cmbCategory";
            cmbCategory.TabIndex = 2;
            // 
            // lblKeywords
            // 
            lblKeywords.AutoSize = false;
            lblKeywords.Dock = DockStyle.Top;
            lblKeywords.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblKeywords.ForeColor = Color.FromArgb(15, 23, 42);
            lblKeywords.Height = 20;
            lblKeywords.Name = "lblKeywords";
            lblKeywords.TabIndex = 16;
            lblKeywords.Text = "关键词";
            lblKeywords.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtKeywords
            // 
            txtKeywords.Dock = DockStyle.Fill;
            txtKeywords.Name = "txtKeywords";
            txtKeywords.TabIndex = 6;
            // 
            // chkIsResolved
            // 
            chkIsResolved.Anchor = AnchorStyles.Left;
            chkIsResolved.AutoSize = true;
            chkIsResolved.Location = new Point(3, 14);
            chkIsResolved.Name = "chkIsResolved";
            chkIsResolved.Size = new Size(106, 20);
            chkIsResolved.TabIndex = 3;
            chkIsResolved.Text = "已成功解决";
            chkIsResolved.UseVisualStyleBackColor = true;
            // 
            // label4
            // 
            label4.Dock = DockStyle.Fill;
            label4.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            label4.ForeColor = Color.FromArgb(15, 23, 42);
            label4.Name = "label4";
            label4.Size = new Size(648, 30);
            label4.TabIndex = 11;
            label4.Text = "故障现象";
            label4.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSymptom
            // 
            txtSymptom.Dock = DockStyle.Fill;
            txtSymptom.Multiline = true;
            txtSymptom.Name = "txtSymptom";
            txtSymptom.TabIndex = 4;
            // 
            // label5
            // 
            label5.Dock = DockStyle.Fill;
            label5.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            label5.ForeColor = Color.FromArgb(15, 23, 42);
            label5.Name = "label5";
            label5.Size = new Size(648, 30);
            label5.TabIndex = 12;
            label5.Text = "解决方案";
            label5.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSolution
            // 
            txtSolution.Dock = DockStyle.Fill;
            txtSolution.Multiline = true;
            txtSolution.Name = "txtSolution";
            txtSolution.TabIndex = 5;
            // 
            // btnSave
            // 
            btnSave.Location = new Point(330, 536);
            btnSave.Name = "btnSave";
            btnSave.Size = new Size(100, 40);
            btnSave.TabIndex = 7;
            btnSave.Text = "保存工单";
            btnSave.UseVisualStyleBackColor = true;
            btnSave.Click += btnSave_Click;
            // 
            // 字段单元格（标签在上、输入在下，加入表格各单元）
            // 
            Panel cell_swNo = new Panel();
            cell_swNo.Dock = DockStyle.Fill;
            cell_swNo.Margin = new Padding(0, 0, 12, 0);
            cell_swNo.Controls.Add(txtSWNo);
            cell_swNo.Controls.Add(label1);
            tlpCard.Controls.Add(cell_swNo, 0, 1);

            Panel cell_requester = new Panel();
            cell_requester.Dock = DockStyle.Fill;
            cell_requester.Margin = new Padding(0, 0, 12, 0);
            cell_requester.Controls.Add(txtRequester);
            cell_requester.Controls.Add(label2);
            tlpCard.Controls.Add(cell_requester, 1, 1);

            Panel cell_category = new Panel();
            cell_category.Dock = DockStyle.Fill;
            cell_category.Margin = new Padding(0);
            cell_category.Controls.Add(cmbCategory);
            cell_category.Controls.Add(label3);
            tlpCard.Controls.Add(cell_category, 2, 1);

            Panel cell_keywords = new Panel();
            cell_keywords.Dock = DockStyle.Fill;
            cell_keywords.Margin = new Padding(0, 0, 12, 0);
            cell_keywords.Controls.Add(txtKeywords);
            cell_keywords.Controls.Add(lblKeywords);
            tlpCard.Controls.Add(cell_keywords, 0, 2);
            // 
            // FormWorkOrder
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(760, 600);
            Controls.Add(btnSave);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "FormWorkOrder";
            Text = "维修工单";
            ZoomScaleRect = new Rectangle(15, 15, 760, 600);
            Load += FormWorkOrder_Load;
            pnlCard.ResumeLayout(false);
            tlpCard.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private TextBox txtSWNo;
        private TextBox txtRequester;
        private ComboBox cmbCategory;
        private CheckBox chkIsResolved;
        private TextBox txtSymptom;
        private TextBox txtSolution;
        private TextBox txtKeywords;
        private Button btnSave;
        private Label label1;
        private Label label2;
        private Label label3;
        private Label label4;
        private Label label5;
        private Label lblPageTitle;
        private Panel pnlCard;
        private TableLayoutPanel tlpCard;
        private Label lblSectionAsset;
        private Label lblKeywords;
    }
}