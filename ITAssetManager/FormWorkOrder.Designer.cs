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
            SuspendLayout();
            // 
            // txtSWNo
            // 
            txtSWNo.Location = new Point(102, 87);
            txtSWNo.Name = "txtSWNo";
            txtSWNo.Size = new Size(100, 23);
            txtSWNo.TabIndex = 0;
            // 
            // txtRequester
            // 
            txtRequester.Location = new Point(284, 87);
            txtRequester.Name = "txtRequester";
            txtRequester.Size = new Size(100, 23);
            txtRequester.TabIndex = 1;
            // 
            // cmbCategory
            // 
            cmbCategory.FormattingEnabled = true;
            cmbCategory.Location = new Point(461, 88);
            cmbCategory.Name = "cmbCategory";
            cmbCategory.Size = new Size(121, 25);
            cmbCategory.TabIndex = 2;
            // 
            // chkIsResolved
            // 
            chkIsResolved.AutoSize = true;
            chkIsResolved.Location = new Point(633, 89);
            chkIsResolved.Name = "chkIsResolved";
            chkIsResolved.Size = new Size(87, 21);
            chkIsResolved.TabIndex = 3;
            chkIsResolved.Text = "已成功解决";
            chkIsResolved.UseVisualStyleBackColor = true;
            // 
            // txtSymptom
            // 
            txtSymptom.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            txtSymptom.Location = new Point(49, 160);
            txtSymptom.Multiline = true;
            txtSymptom.Name = "txtSymptom";
            txtSymptom.Size = new Size(722, 93);
            txtSymptom.TabIndex = 4;
            // 
            // txtSolution
            // 
            txtSolution.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            txtSolution.Location = new Point(49, 291);
            txtSolution.Multiline = true;
            txtSolution.Name = "txtSolution";
            txtSolution.Size = new Size(722, 92);
            txtSolution.TabIndex = 5;
            // 
            // txtKeywords
            // 
            txtKeywords.Location = new Point(632, 48);
            txtKeywords.Name = "txtKeywords";
            txtKeywords.Size = new Size(100, 23);
            txtKeywords.TabIndex = 6;
            // 
            // btnSave
            // 
            btnSave.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            btnSave.Location = new Point(401, 400);
            btnSave.Name = "btnSave";
            btnSave.Size = new Size(75, 23);
            btnSave.TabIndex = 7;
            btnSave.Text = "保存工单";
            btnSave.UseVisualStyleBackColor = true;
            btnSave.Click += btnSave_Click;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(40, 90);
            label1.Name = "label1";
            label1.Size = new Size(56, 17);
            label1.TabIndex = 8;
            label1.Text = "资产编号";
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(235, 91);
            label2.Name = "label2";
            label2.Size = new Size(44, 17);
            label2.TabIndex = 9;
            label2.Text = "报修人";
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(423, 91);
            label3.Name = "label3";
            label3.Size = new Size(32, 17);
            label3.TabIndex = 10;
            label3.Text = "故障";
            // 
            // label4
            // 
            label4.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            label4.AutoSize = true;
            label4.Location = new Point(49, 140);
            label4.Name = "label4";
            label4.Size = new Size(56, 17);
            label4.TabIndex = 11;
            label4.Text = "故障现象";
            // 
            // label5
            // 
            label5.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            label5.AutoSize = true;
            label5.Location = new Point(49, 271);
            label5.Name = "label5";
            label5.Size = new Size(56, 17);
            label5.TabIndex = 12;
            label5.Text = "解决方案";
            // 
            // FormWorkOrder
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(label5);
            Controls.Add(label4);
            Controls.Add(label3);
            Controls.Add(label2);
            Controls.Add(label1);
            Controls.Add(btnSave);
            Controls.Add(txtKeywords);
            Controls.Add(txtSolution);
            Controls.Add(txtSymptom);
            Controls.Add(chkIsResolved);
            Controls.Add(cmbCategory);
            Controls.Add(txtRequester);
            Controls.Add(txtSWNo);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Name = "FormWorkOrder";
            Text = "FormWorkOrder";
            Load += FormWorkOrder_Load;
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
    }
}