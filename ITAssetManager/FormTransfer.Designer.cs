namespace ITAssetManager
{
    partial class FormTransfer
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
            txtHostName = new TextBox();
            txtFromOwner = new TextBox();
            txtFromEmpNo = new TextBox();
            txtFromDept = new TextBox();
            txtToOwner = new TextBox();
            txtToEmpNo = new TextBox();
            txtToTitle = new TextBox();
            cmbToDept = new TextBox();
            txtRemark = new TextBox();
            btnSubmit = new Button();
            btnCancel = new Button();
            dtpFromDate = new DateTimePicker();
            dtpToDate = new DateTimePicker();
            label1 = new Label();
            label2 = new Label();
            SuspendLayout();
            // 
            // txtSWNo
            // 
            txtSWNo.Location = new Point(80, 72);
            txtSWNo.Name = "txtSWNo";
            txtSWNo.Size = new Size(100, 23);
            txtSWNo.TabIndex = 0;
            txtSWNo.Text = "电脑编号";
            // 
            // txtHostName
            // 
            txtHostName.Location = new Point(336, 72);
            txtHostName.Name = "txtHostName";
            txtHostName.Size = new Size(100, 23);
            txtHostName.TabIndex = 1;
            txtHostName.Text = "电脑名";
            // 
            // txtFromOwner
            // 
            txtFromOwner.Location = new Point(578, 72);
            txtFromOwner.Name = "txtFromOwner";
            txtFromOwner.Size = new Size(100, 23);
            txtFromOwner.TabIndex = 2;
            txtFromOwner.Text = "转出人姓名";
            // 
            // txtFromEmpNo
            // 
            txtFromEmpNo.Location = new Point(336, 132);
            txtFromEmpNo.Name = "txtFromEmpNo";
            txtFromEmpNo.Size = new Size(100, 23);
            txtFromEmpNo.TabIndex = 4;
            txtFromEmpNo.Text = "转出人工号";
            // 
            // txtFromDept
            // 
            txtFromDept.Location = new Point(80, 132);
            txtFromDept.Name = "txtFromDept";
            txtFromDept.Size = new Size(100, 23);
            txtFromDept.TabIndex = 5;
            txtFromDept.Text = "转出人部门";
            // 
            // txtToOwner
            // 
            txtToOwner.Location = new Point(80, 244);
            txtToOwner.Name = "txtToOwner";
            txtToOwner.Size = new Size(100, 23);
            txtToOwner.TabIndex = 6;
            txtToOwner.Text = "接收人姓名";
            // 
            // txtToEmpNo
            // 
            txtToEmpNo.Location = new Point(336, 244);
            txtToEmpNo.Name = "txtToEmpNo";
            txtToEmpNo.Size = new Size(100, 23);
            txtToEmpNo.TabIndex = 7;
            txtToEmpNo.Text = "接收人工号";
            // 
            // txtToTitle
            // 
            txtToTitle.Location = new Point(578, 244);
            txtToTitle.Name = "txtToTitle";
            txtToTitle.Size = new Size(100, 23);
            txtToTitle.TabIndex = 8;
            txtToTitle.Text = "职务/职称";
            // 
            // cmbToDept
            // 
            cmbToDept.Location = new Point(80, 301);
            cmbToDept.Name = "cmbToDept";
            cmbToDept.Size = new Size(100, 23);
            cmbToDept.TabIndex = 9;
            cmbToDept.Text = "接收人部门";
            // 
            // txtRemark
            // 
            txtRemark.Location = new Point(336, 301);
            txtRemark.Name = "txtRemark";
            txtRemark.Size = new Size(100, 23);
            txtRemark.TabIndex = 10;
            txtRemark.Text = "备注";
            // 
            // btnSubmit
            // 
            btnSubmit.Location = new Point(225, 387);
            btnSubmit.Name = "btnSubmit";
            btnSubmit.Size = new Size(75, 23);
            btnSubmit.TabIndex = 12;
            btnSubmit.Text = "确定";
            btnSubmit.UseVisualStyleBackColor = true;
            btnSubmit.Click += btnSubmit_Click;
            // 
            // btnCancel
            // 
            btnCancel.Location = new Point(474, 387);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new Size(75, 23);
            btnCancel.TabIndex = 13;
            btnCancel.Text = "取消";
            btnCancel.UseVisualStyleBackColor = true;
            btnCancel.Click += btnCancel_Click;
            // 
            // dtpFromDate
            // 
            dtpFromDate.Location = new Point(578, 132);
            dtpFromDate.Name = "dtpFromDate";
            dtpFromDate.Size = new Size(114, 23);
            dtpFromDate.TabIndex = 14;
            // 
            // dtpToDate
            // 
            dtpToDate.Location = new Point(578, 301);
            dtpToDate.Name = "dtpToDate";
            dtpToDate.Size = new Size(114, 23);
            dtpToDate.TabIndex = 15;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(516, 135);
            label1.Name = "label1";
            label1.Size = new Size(56, 17);
            label1.TabIndex = 16;
            label1.Text = "转出日期";
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(516, 304);
            label2.Name = "label2";
            label2.Size = new Size(56, 17);
            label2.TabIndex = 17;
            label2.Text = "接收日期";
            label2.Click += label2_Click;
            // 
            // FormTransfer
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(label2);
            Controls.Add(label1);
            Controls.Add(dtpToDate);
            Controls.Add(dtpFromDate);
            Controls.Add(btnCancel);
            Controls.Add(btnSubmit);
            Controls.Add(txtRemark);
            Controls.Add(cmbToDept);
            Controls.Add(txtToTitle);
            Controls.Add(txtToEmpNo);
            Controls.Add(txtToOwner);
            Controls.Add(txtFromDept);
            Controls.Add(txtFromEmpNo);
            Controls.Add(txtFromOwner);
            Controls.Add(txtHostName);
            Controls.Add(txtSWNo);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Name = "FormTransfer";
            Text = "FormTransfer";
            Load += FormTransfer_Load;
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private System.Windows.Forms.TextBox txtSWNo;
        private System.Windows.Forms.TextBox txtHostName;
        private System.Windows.Forms.TextBox txtFromOwner;
        private System.Windows.Forms.TextBox txtFromEmpNo;
        private System.Windows.Forms.TextBox txtFromDept;
        private System.Windows.Forms.TextBox txtToOwner;
        private System.Windows.Forms.TextBox txtToEmpNo;
        private System.Windows.Forms.TextBox txtToTitle;
        private System.Windows.Forms.TextBox cmbToDept;
        private System.Windows.Forms.TextBox txtRemark;
        private System.Windows.Forms.Button btnSubmit;       // 🌟 修正1：将 button1 改为 btnSubmit
        private System.Windows.Forms.Button btnCancel;
        private System.Windows.Forms.DateTimePicker dtpFromDate; // 🌟 修正2：删掉了上面多余的 TextBox dtpFromDate
        private System.Windows.Forms.DateTimePicker dtpToDate;
        private Label label1;
        private Label label2;
    }
}