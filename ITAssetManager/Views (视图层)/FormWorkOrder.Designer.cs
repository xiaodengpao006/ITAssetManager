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
            lblSectionAsset = new Label();
            lblKeywords = new Label();
            pnlCard.SuspendLayout();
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
            pnlCard.Controls.Add(lblKeywords);
            pnlCard.Controls.Add(lblSectionAsset);
            pnlCard.Controls.Add(label5);
            pnlCard.Controls.Add(label4);
            pnlCard.Controls.Add(label3);
            pnlCard.Controls.Add(label2);
            pnlCard.Controls.Add(label1);
            pnlCard.Controls.Add(txtKeywords);
            pnlCard.Controls.Add(txtSolution);
            pnlCard.Controls.Add(txtSymptom);
            pnlCard.Controls.Add(chkIsResolved);
            pnlCard.Controls.Add(cmbCategory);
            pnlCard.Controls.Add(txtRequester);
            pnlCard.Controls.Add(txtSWNo);
            pnlCard.Location = new Point(16, 52);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(728, 460);
            pnlCard.TabIndex = 14;
            // 
            // lblSectionAsset
            // 
            lblSectionAsset.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSectionAsset.ForeColor = Color.FromArgb(15, 23, 42);
            lblSectionAsset.Location = new Point(40, 10);
            lblSectionAsset.Name = "lblSectionAsset";
            lblSectionAsset.Size = new Size(160, 24);
            lblSectionAsset.TabIndex = 15;
            lblSectionAsset.Text = "资产信息";
            lblSectionAsset.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSWNo
            // 
            txtSWNo.Location = new Point(40, 76);
            txtSWNo.Name = "txtSWNo";
            txtSWNo.Size = new Size(200, 30);
            txtSWNo.TabIndex = 0;
            // 
            // txtRequester
            // 
            txtRequester.Location = new Point(260, 76);
            txtRequester.Name = "txtRequester";
            txtRequester.Size = new Size(200, 30);
            txtRequester.TabIndex = 1;
            // 
            // cmbCategory
            // 
            cmbCategory.FormattingEnabled = true;
            cmbCategory.Location = new Point(480, 76);
            cmbCategory.Name = "cmbCategory";
            cmbCategory.Size = new Size(200, 30);
            cmbCategory.TabIndex = 2;
            // 
            // chkIsResolved
            // 
            chkIsResolved.AutoSize = true;
            chkIsResolved.Location = new Point(260, 120);
            chkIsResolved.Name = "chkIsResolved";
            chkIsResolved.Size = new Size(106, 20);
            chkIsResolved.TabIndex = 3;
            chkIsResolved.Text = "已成功解决";
            chkIsResolved.UseVisualStyleBackColor = true;
            // 
            // lblKeywords
            // 
            lblKeywords.AutoSize = false;
            lblKeywords.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblKeywords.ForeColor = Color.FromArgb(15, 23, 42);
            lblKeywords.Location = new Point(40, 116);
            lblKeywords.Name = "lblKeywords";
            lblKeywords.Size = new Size(90, 22);
            lblKeywords.TabIndex = 16;
            lblKeywords.Text = "关键词";
            lblKeywords.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtKeywords
            // 
            txtKeywords.Location = new Point(40, 144);
            txtKeywords.Name = "txtKeywords";
            txtKeywords.Size = new Size(200, 30);
            txtKeywords.TabIndex = 6;
            // 
            // txtSymptom
            // 
            txtSymptom.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            txtSymptom.Location = new Point(40, 208);
            txtSymptom.Multiline = true;
            txtSymptom.Name = "txtSymptom";
            txtSymptom.Size = new Size(648, 66);
            txtSymptom.TabIndex = 4;
            // 
            // txtSolution
            // 
            txtSolution.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            txtSolution.Location = new Point(40, 318);
            txtSolution.Multiline = true;
            txtSolution.Name = "txtSolution";
            txtSolution.Size = new Size(648, 66);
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
            // label1
            // 
            label1.AutoSize = false;
            label1.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.FromArgb(15, 23, 42);
            label1.Location = new Point(40, 48);
            label1.Name = "label1";
            label1.Size = new Size(90, 22);
            label1.TabIndex = 8;
            label1.Text = "资产编号";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label2
            // 
            label2.AutoSize = false;
            label2.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Location = new Point(260, 48);
            label2.Name = "label2";
            label2.Size = new Size(90, 22);
            label2.TabIndex = 9;
            label2.Text = "报修人";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label3
            // 
            label3.AutoSize = false;
            label3.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label3.ForeColor = Color.FromArgb(15, 23, 42);
            label3.Location = new Point(480, 48);
            label3.Name = "label3";
            label3.Size = new Size(90, 22);
            label3.TabIndex = 10;
            label3.Text = "故障分类";
            label3.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label4
            // 
            label4.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            label4.ForeColor = Color.FromArgb(15, 23, 42);
            label4.Location = new Point(40, 180);
            label4.Name = "label4";
            label4.Size = new Size(160, 24);
            label4.TabIndex = 11;
            label4.Text = "故障现象";
            label4.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label5
            // 
            label5.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            label5.ForeColor = Color.FromArgb(15, 23, 42);
            label5.Location = new Point(40, 290);
            label5.Name = "label5";
            label5.Size = new Size(160, 24);
            label5.TabIndex = 12;
            label5.Text = "解决方案";
            label5.TextAlign = ContentAlignment.MiddleLeft;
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
        private Label lblSectionAsset;
        private Label lblKeywords;
    }
}