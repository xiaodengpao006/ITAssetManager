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
            lblPageTitle = new Label();
            pnlCard = new Panel();
            lblSectionFrom = new Label();
            lblSectionTo = new Label();
            lblSWNo = new Label();
            lblHostName = new Label();
            lblFromOwner = new Label();
            lblFromEmpNo = new Label();
            lblFromDept = new Label();
            lblToOwner = new Label();
            lblToEmpNo = new Label();
            lblToTitle = new Label();
            lblToDept = new Label();
            lblRemark = new Label();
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
            lblPageTitle.TabIndex = 18;
            lblPageTitle.Text = "设备转移";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(lblRemark);
            pnlCard.Controls.Add(lblToDept);
            pnlCard.Controls.Add(lblToTitle);
            pnlCard.Controls.Add(lblToEmpNo);
            pnlCard.Controls.Add(lblToOwner);
            pnlCard.Controls.Add(lblFromDept);
            pnlCard.Controls.Add(lblFromEmpNo);
            pnlCard.Controls.Add(lblFromOwner);
            pnlCard.Controls.Add(lblHostName);
            pnlCard.Controls.Add(lblSWNo);
            pnlCard.Controls.Add(lblSectionTo);
            pnlCard.Controls.Add(lblSectionFrom);
            pnlCard.Controls.Add(label2);
            pnlCard.Controls.Add(label1);
            pnlCard.Controls.Add(dtpToDate);
            pnlCard.Controls.Add(dtpFromDate);
            pnlCard.Controls.Add(txtRemark);
            pnlCard.Controls.Add(cmbToDept);
            pnlCard.Controls.Add(txtToTitle);
            pnlCard.Controls.Add(txtToEmpNo);
            pnlCard.Controls.Add(txtToOwner);
            pnlCard.Controls.Add(txtFromDept);
            pnlCard.Controls.Add(txtFromEmpNo);
            pnlCard.Controls.Add(txtFromOwner);
            pnlCard.Controls.Add(txtHostName);
            pnlCard.Controls.Add(txtSWNo);
            pnlCard.Location = new Point(16, 52);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(668, 520);
            pnlCard.TabIndex = 19;
            // 
            // lblSectionFrom
            // 
            lblSectionFrom.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSectionFrom.ForeColor = Color.FromArgb(15, 23, 42);
            lblSectionFrom.Location = new Point(40, 10);
            lblSectionFrom.Name = "lblSectionFrom";
            lblSectionFrom.Size = new Size(160, 24);
            lblSectionFrom.TabIndex = 20;
            lblSectionFrom.Text = "转出信息";
            lblSectionFrom.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSectionTo
            // 
            lblSectionTo.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSectionTo.ForeColor = Color.FromArgb(15, 23, 42);
            lblSectionTo.Location = new Point(40, 256);
            lblSectionTo.Name = "lblSectionTo";
            lblSectionTo.Size = new Size(160, 24);
            lblSectionTo.TabIndex = 21;
            lblSectionTo.Text = "接收信息";
            lblSectionTo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSWNo
            // 
            lblSWNo.AutoSize = false;
            lblSWNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblSWNo.ForeColor = Color.FromArgb(15, 23, 42);
            lblSWNo.Location = new Point(40, 48);
            lblSWNo.Name = "lblSWNo";
            lblSWNo.Size = new Size(90, 22);
            lblSWNo.TabIndex = 22;
            lblSWNo.Text = "资产编号";
            lblSWNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSWNo
            // 
            txtSWNo.Location = new Point(40, 76);
            txtSWNo.Name = "txtSWNo";
            txtSWNo.Size = new Size(260, 30);
            txtSWNo.TabIndex = 0;
            // 
            // lblHostName
            // 
            lblHostName.AutoSize = false;
            lblHostName.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblHostName.ForeColor = Color.FromArgb(15, 23, 42);
            lblHostName.Location = new Point(360, 48);
            lblHostName.Name = "lblHostName";
            lblHostName.Size = new Size(90, 22);
            lblHostName.TabIndex = 23;
            lblHostName.Text = "电脑名";
            lblHostName.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtHostName
            // 
            txtHostName.Location = new Point(360, 76);
            txtHostName.Name = "txtHostName";
            txtHostName.Size = new Size(260, 30);
            txtHostName.TabIndex = 1;
            // 
            // lblFromOwner
            // 
            lblFromOwner.AutoSize = false;
            lblFromOwner.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblFromOwner.ForeColor = Color.FromArgb(15, 23, 42);
            lblFromOwner.Location = new Point(40, 116);
            lblFromOwner.Name = "lblFromOwner";
            lblFromOwner.Size = new Size(90, 22);
            lblFromOwner.TabIndex = 24;
            lblFromOwner.Text = "转出人姓名";
            lblFromOwner.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtFromOwner
            // 
            txtFromOwner.Location = new Point(40, 144);
            txtFromOwner.Name = "txtFromOwner";
            txtFromOwner.Size = new Size(260, 30);
            txtFromOwner.TabIndex = 2;
            // 
            // lblFromEmpNo
            // 
            lblFromEmpNo.AutoSize = false;
            lblFromEmpNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblFromEmpNo.ForeColor = Color.FromArgb(15, 23, 42);
            lblFromEmpNo.Location = new Point(360, 116);
            lblFromEmpNo.Name = "lblFromEmpNo";
            lblFromEmpNo.Size = new Size(90, 22);
            lblFromEmpNo.TabIndex = 25;
            lblFromEmpNo.Text = "转出人工号";
            lblFromEmpNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtFromEmpNo
            // 
            txtFromEmpNo.Location = new Point(360, 144);
            txtFromEmpNo.Name = "txtFromEmpNo";
            txtFromEmpNo.Size = new Size(260, 30);
            txtFromEmpNo.TabIndex = 4;
            // 
            // lblFromDept
            // 
            lblFromDept.AutoSize = false;
            lblFromDept.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblFromDept.ForeColor = Color.FromArgb(15, 23, 42);
            lblFromDept.Location = new Point(40, 184);
            lblFromDept.Name = "lblFromDept";
            lblFromDept.Size = new Size(90, 22);
            lblFromDept.TabIndex = 26;
            lblFromDept.Text = "转出人部门";
            lblFromDept.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtFromDept
            // 
            txtFromDept.Location = new Point(40, 212);
            txtFromDept.Name = "txtFromDept";
            txtFromDept.Size = new Size(260, 30);
            txtFromDept.TabIndex = 5;
            // 
            // label1
            // 
            label1.AutoSize = false;
            label1.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.FromArgb(15, 23, 42);
            label1.Location = new Point(360, 184);
            label1.Name = "label1";
            label1.Size = new Size(90, 22);
            label1.TabIndex = 16;
            label1.Text = "转出日期";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dtpFromDate
            // 
            dtpFromDate.Location = new Point(360, 212);
            dtpFromDate.Name = "dtpFromDate";
            dtpFromDate.Size = new Size(260, 30);
            dtpFromDate.TabIndex = 14;
            // 
            // lblToOwner
            // 
            lblToOwner.AutoSize = false;
            lblToOwner.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblToOwner.ForeColor = Color.FromArgb(15, 23, 42);
            lblToOwner.Location = new Point(40, 288);
            lblToOwner.Name = "lblToOwner";
            lblToOwner.Size = new Size(90, 22);
            lblToOwner.TabIndex = 27;
            lblToOwner.Text = "接收人姓名";
            lblToOwner.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtToOwner
            // 
            txtToOwner.Location = new Point(40, 316);
            txtToOwner.Name = "txtToOwner";
            txtToOwner.Size = new Size(260, 30);
            txtToOwner.TabIndex = 6;
            // 
            // lblToEmpNo
            // 
            lblToEmpNo.AutoSize = false;
            lblToEmpNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblToEmpNo.ForeColor = Color.FromArgb(15, 23, 42);
            lblToEmpNo.Location = new Point(360, 288);
            lblToEmpNo.Name = "lblToEmpNo";
            lblToEmpNo.Size = new Size(90, 22);
            lblToEmpNo.TabIndex = 28;
            lblToEmpNo.Text = "接收人工号";
            lblToEmpNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtToEmpNo
            // 
            txtToEmpNo.Location = new Point(360, 316);
            txtToEmpNo.Name = "txtToEmpNo";
            txtToEmpNo.Size = new Size(260, 30);
            txtToEmpNo.TabIndex = 7;
            // 
            // lblToTitle
            // 
            lblToTitle.AutoSize = false;
            lblToTitle.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblToTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblToTitle.Location = new Point(40, 356);
            lblToTitle.Name = "lblToTitle";
            lblToTitle.Size = new Size(90, 22);
            lblToTitle.TabIndex = 29;
            lblToTitle.Text = "职务/职称";
            lblToTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtToTitle
            // 
            txtToTitle.Location = new Point(40, 384);
            txtToTitle.Name = "txtToTitle";
            txtToTitle.Size = new Size(260, 30);
            txtToTitle.TabIndex = 8;
            // 
            // lblToDept
            // 
            lblToDept.AutoSize = false;
            lblToDept.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblToDept.ForeColor = Color.FromArgb(15, 23, 42);
            lblToDept.Location = new Point(360, 356);
            lblToDept.Name = "lblToDept";
            lblToDept.Size = new Size(90, 22);
            lblToDept.TabIndex = 30;
            lblToDept.Text = "接收人部门";
            lblToDept.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbToDept
            // 
            cmbToDept.Location = new Point(360, 384);
            cmbToDept.Name = "cmbToDept";
            cmbToDept.Size = new Size(260, 30);
            cmbToDept.TabIndex = 9;
            // 
            // lblRemark
            // 
            lblRemark.AutoSize = false;
            lblRemark.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblRemark.ForeColor = Color.FromArgb(15, 23, 42);
            lblRemark.Location = new Point(40, 424);
            lblRemark.Name = "lblRemark";
            lblRemark.Size = new Size(90, 22);
            lblRemark.TabIndex = 31;
            lblRemark.Text = "备注";
            lblRemark.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtRemark
            // 
            txtRemark.Location = new Point(40, 452);
            txtRemark.Multiline = true;
            txtRemark.Name = "txtRemark";
            txtRemark.Size = new Size(260, 60);
            txtRemark.TabIndex = 10;
            // 
            // label2
            // 
            label2.AutoSize = false;
            label2.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Location = new Point(360, 424);
            label2.Name = "label2";
            label2.Size = new Size(90, 22);
            label2.TabIndex = 17;
            label2.Text = "接收日期";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dtpToDate
            // 
            dtpToDate.Location = new Point(360, 452);
            dtpToDate.Name = "dtpToDate";
            dtpToDate.Size = new Size(260, 30);
            dtpToDate.TabIndex = 15;
            // 
            // btnSubmit
            // 
            btnSubmit.Location = new Point(245, 584);
            btnSubmit.Name = "btnSubmit";
            btnSubmit.Size = new Size(100, 40);
            btnSubmit.TabIndex = 12;
            btnSubmit.Text = "确定";
            btnSubmit.UseVisualStyleBackColor = true;
            btnSubmit.Click += btnSubmit_Click;
            // 
            // btnCancel
            // 
            btnCancel.Location = new Point(365, 584);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new Size(90, 40);
            btnCancel.TabIndex = 13;
            btnCancel.Text = "取消";
            btnCancel.UseVisualStyleBackColor = true;
            btnCancel.Click += btnCancel_Click;
            // 
            // FormTransfer
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(700, 640);
            Controls.Add(btnCancel);
            Controls.Add(btnSubmit);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "FormTransfer";
            Text = "设备转移";
            ZoomScaleRect = new Rectangle(15, 15, 700, 640);
            Load += FormTransfer_Load;
            pnlCard.ResumeLayout(false);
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
        private System.Windows.Forms.Button btnSubmit;
        private System.Windows.Forms.Button btnCancel;
        private System.Windows.Forms.DateTimePicker dtpFromDate;
        private System.Windows.Forms.DateTimePicker dtpToDate;
        private Label label1;
        private Label label2;
        private Label lblPageTitle;
        private Panel pnlCard;
        private Label lblSectionFrom;
        private Label lblSectionTo;
        private Label lblSWNo;
        private Label lblHostName;
        private Label lblFromOwner;
        private Label lblFromEmpNo;
        private Label lblFromDept;
        private Label lblToOwner;
        private Label lblToEmpNo;
        private Label lblToTitle;
        private Label lblToDept;
        private Label lblRemark;
    }
}