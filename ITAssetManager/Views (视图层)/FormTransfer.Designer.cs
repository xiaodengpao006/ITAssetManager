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
            tlpCard = new TableLayoutPanel();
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
            tlpCard.SuspendLayout();
            SuspendLayout();
            // 
            // lblPageTitle
            // 
            lblPageTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPageTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblPageTitle.Location = new Point(16, 40);
            lblPageTitle.Name = "lblPageTitle";
            lblPageTitle.Size = new Size(300, 32);
            lblPageTitle.TabIndex = 18;
            lblPageTitle.Text = "设备转移";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(tlpCard);
            pnlCard.Location = new Point(16, 78);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(668, 520);
            pnlCard.TabIndex = 19;
            // 
            // tlpCard
            // 
            tlpCard.ColumnCount = 2;
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpCard.Controls.Add(lblSectionFrom, 0, 0);
            tlpCard.Controls.Add(lblSectionTo, 0, 4);
            tlpCard.Dock = DockStyle.Fill;
            tlpCard.Location = new Point(40, 40);
            tlpCard.Margin = new Padding(40, 40, 40, 16);
            tlpCard.Name = "tlpCard";
            tlpCard.RowCount = 9;
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.Size = new Size(588, 464);
            tlpCard.TabIndex = 32;
            tlpCard.SetColumnSpan(lblSectionFrom, 2);
            tlpCard.SetColumnSpan(lblSectionTo, 2);
            // 
            // lblSectionFrom
            // 
            lblSectionFrom.Dock = DockStyle.Fill;
            lblSectionFrom.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSectionFrom.ForeColor = Color.FromArgb(15, 23, 42);
            lblSectionFrom.Name = "lblSectionFrom";
            lblSectionFrom.Size = new Size(588, 30);
            lblSectionFrom.TabIndex = 20;
            lblSectionFrom.Text = "转出信息";
            lblSectionFrom.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSectionTo
            // 
            lblSectionTo.Dock = DockStyle.Fill;
            lblSectionTo.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSectionTo.ForeColor = Color.FromArgb(15, 23, 42);
            lblSectionTo.Name = "lblSectionTo";
            lblSectionTo.Size = new Size(588, 30);
            lblSectionTo.TabIndex = 21;
            lblSectionTo.Text = "接收信息";
            lblSectionTo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSWNo
            // 
            lblSWNo.AutoSize = false;
            lblSWNo.Dock = DockStyle.Top;
            lblSWNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblSWNo.ForeColor = Color.FromArgb(15, 23, 42);
            lblSWNo.Height = 20;
            lblSWNo.Name = "lblSWNo";
            lblSWNo.TabIndex = 22;
            lblSWNo.Text = "资产编号";
            lblSWNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSWNo
            // 
            txtSWNo.Dock = DockStyle.Fill;
            txtSWNo.Name = "txtSWNo";
            txtSWNo.TabIndex = 0;
            // 
            // lblHostName
            // 
            lblHostName.AutoSize = false;
            lblHostName.Dock = DockStyle.Top;
            lblHostName.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblHostName.ForeColor = Color.FromArgb(15, 23, 42);
            lblHostName.Height = 20;
            lblHostName.Name = "lblHostName";
            lblHostName.TabIndex = 23;
            lblHostName.Text = "电脑名";
            lblHostName.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtHostName
            // 
            txtHostName.Dock = DockStyle.Fill;
            txtHostName.Name = "txtHostName";
            txtHostName.TabIndex = 1;
            // 
            // lblFromOwner
            // 
            lblFromOwner.AutoSize = false;
            lblFromOwner.Dock = DockStyle.Top;
            lblFromOwner.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblFromOwner.ForeColor = Color.FromArgb(15, 23, 42);
            lblFromOwner.Height = 20;
            lblFromOwner.Name = "lblFromOwner";
            lblFromOwner.TabIndex = 24;
            lblFromOwner.Text = "转出人姓名";
            lblFromOwner.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtFromOwner
            // 
            txtFromOwner.Dock = DockStyle.Fill;
            txtFromOwner.Name = "txtFromOwner";
            txtFromOwner.TabIndex = 2;
            // 
            // lblFromEmpNo
            // 
            lblFromEmpNo.AutoSize = false;
            lblFromEmpNo.Dock = DockStyle.Top;
            lblFromEmpNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblFromEmpNo.ForeColor = Color.FromArgb(15, 23, 42);
            lblFromEmpNo.Height = 20;
            lblFromEmpNo.Name = "lblFromEmpNo";
            lblFromEmpNo.TabIndex = 25;
            lblFromEmpNo.Text = "转出人工号";
            lblFromEmpNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtFromEmpNo
            // 
            txtFromEmpNo.Dock = DockStyle.Fill;
            txtFromEmpNo.Name = "txtFromEmpNo";
            txtFromEmpNo.TabIndex = 4;
            // 
            // lblFromDept
            // 
            lblFromDept.AutoSize = false;
            lblFromDept.Dock = DockStyle.Top;
            lblFromDept.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblFromDept.ForeColor = Color.FromArgb(15, 23, 42);
            lblFromDept.Height = 20;
            lblFromDept.Name = "lblFromDept";
            lblFromDept.TabIndex = 26;
            lblFromDept.Text = "转出人部门";
            lblFromDept.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtFromDept
            // 
            txtFromDept.Dock = DockStyle.Fill;
            txtFromDept.Name = "txtFromDept";
            txtFromDept.TabIndex = 5;
            // 
            // label1
            // 
            label1.AutoSize = false;
            label1.Dock = DockStyle.Top;
            label1.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.FromArgb(15, 23, 42);
            label1.Height = 20;
            label1.Name = "label1";
            label1.TabIndex = 16;
            label1.Text = "转出日期";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dtpFromDate
            // 
            dtpFromDate.Dock = DockStyle.Fill;
            dtpFromDate.Name = "dtpFromDate";
            dtpFromDate.TabIndex = 14;
            // 
            // lblToOwner
            // 
            lblToOwner.AutoSize = false;
            lblToOwner.Dock = DockStyle.Top;
            lblToOwner.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblToOwner.ForeColor = Color.FromArgb(15, 23, 42);
            lblToOwner.Height = 20;
            lblToOwner.Name = "lblToOwner";
            lblToOwner.TabIndex = 27;
            lblToOwner.Text = "接收人姓名";
            lblToOwner.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtToOwner
            // 
            txtToOwner.Dock = DockStyle.Fill;
            txtToOwner.Name = "txtToOwner";
            txtToOwner.TabIndex = 6;
            // 
            // lblToEmpNo
            // 
            lblToEmpNo.AutoSize = false;
            lblToEmpNo.Dock = DockStyle.Top;
            lblToEmpNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblToEmpNo.ForeColor = Color.FromArgb(15, 23, 42);
            lblToEmpNo.Height = 20;
            lblToEmpNo.Name = "lblToEmpNo";
            lblToEmpNo.TabIndex = 28;
            lblToEmpNo.Text = "接收人工号";
            lblToEmpNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtToEmpNo
            // 
            txtToEmpNo.Dock = DockStyle.Fill;
            txtToEmpNo.Name = "txtToEmpNo";
            txtToEmpNo.TabIndex = 7;
            // 
            // lblToTitle
            // 
            lblToTitle.AutoSize = false;
            lblToTitle.Dock = DockStyle.Top;
            lblToTitle.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblToTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblToTitle.Height = 20;
            lblToTitle.Name = "lblToTitle";
            lblToTitle.TabIndex = 29;
            lblToTitle.Text = "职务/职称";
            lblToTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtToTitle
            // 
            txtToTitle.Dock = DockStyle.Fill;
            txtToTitle.Name = "txtToTitle";
            txtToTitle.TabIndex = 8;
            // 
            // lblToDept
            // 
            lblToDept.AutoSize = false;
            lblToDept.Dock = DockStyle.Top;
            lblToDept.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblToDept.ForeColor = Color.FromArgb(15, 23, 42);
            lblToDept.Height = 20;
            lblToDept.Name = "lblToDept";
            lblToDept.TabIndex = 30;
            lblToDept.Text = "接收人部门";
            lblToDept.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbToDept
            // 
            cmbToDept.Dock = DockStyle.Fill;
            cmbToDept.Name = "cmbToDept";
            cmbToDept.TabIndex = 9;
            // 
            // lblRemark
            // 
            lblRemark.AutoSize = false;
            lblRemark.Dock = DockStyle.Top;
            lblRemark.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblRemark.ForeColor = Color.FromArgb(15, 23, 42);
            lblRemark.Height = 20;
            lblRemark.Name = "lblRemark";
            lblRemark.TabIndex = 31;
            lblRemark.Text = "备注";
            lblRemark.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtRemark
            // 
            txtRemark.Dock = DockStyle.Fill;
            txtRemark.Multiline = true;
            txtRemark.Name = "txtRemark";
            txtRemark.TabIndex = 10;
            // 
            // label2
            // 
            label2.AutoSize = false;
            label2.Dock = DockStyle.Top;
            label2.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Height = 20;
            label2.Name = "label2";
            label2.TabIndex = 17;
            label2.Text = "接收日期";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dtpToDate
            // 
            dtpToDate.Dock = DockStyle.Fill;
            dtpToDate.Name = "dtpToDate";
            dtpToDate.TabIndex = 15;
            // 
            // btnSubmit
            // 
            btnSubmit.Location = new Point(245, 610);
            btnSubmit.Name = "btnSubmit";
            btnSubmit.Size = new Size(100, 40);
            btnSubmit.TabIndex = 12;
            btnSubmit.Text = "确定";
            btnSubmit.UseVisualStyleBackColor = true;
            btnSubmit.Click += btnSubmit_Click;
            // 
            // btnCancel
            // 
            btnCancel.Location = new Point(365, 610);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new Size(90, 40);
            btnCancel.TabIndex = 13;
            btnCancel.Text = "取消";
            btnCancel.UseVisualStyleBackColor = true;
            btnCancel.Click += btnCancel_Click;
            // 
            // 字段单元格（标签在上、输入在下，加入表格各单元）
            // 
            Panel cell_swNo = new Panel();
            cell_swNo.Dock = DockStyle.Fill;
            cell_swNo.Margin = new Padding(0, 0, 12, 0);
            cell_swNo.Controls.Add(txtSWNo);
            cell_swNo.Controls.Add(lblSWNo);
            tlpCard.Controls.Add(cell_swNo, 0, 1);

            Panel cell_hostName = new Panel();
            cell_hostName.Dock = DockStyle.Fill;
            cell_hostName.Margin = new Padding(0);
            cell_hostName.Controls.Add(txtHostName);
            cell_hostName.Controls.Add(lblHostName);
            tlpCard.Controls.Add(cell_hostName, 1, 1);

            Panel cell_fromOwner = new Panel();
            cell_fromOwner.Dock = DockStyle.Fill;
            cell_fromOwner.Margin = new Padding(0, 0, 12, 0);
            cell_fromOwner.Controls.Add(txtFromOwner);
            cell_fromOwner.Controls.Add(lblFromOwner);
            tlpCard.Controls.Add(cell_fromOwner, 0, 2);

            Panel cell_fromEmpNo = new Panel();
            cell_fromEmpNo.Dock = DockStyle.Fill;
            cell_fromEmpNo.Margin = new Padding(0);
            cell_fromEmpNo.Controls.Add(txtFromEmpNo);
            cell_fromEmpNo.Controls.Add(lblFromEmpNo);
            tlpCard.Controls.Add(cell_fromEmpNo, 1, 2);

            Panel cell_fromDept = new Panel();
            cell_fromDept.Dock = DockStyle.Fill;
            cell_fromDept.Margin = new Padding(0, 0, 12, 0);
            cell_fromDept.Controls.Add(txtFromDept);
            cell_fromDept.Controls.Add(lblFromDept);
            tlpCard.Controls.Add(cell_fromDept, 0, 3);

            Panel cell_fromDate = new Panel();
            cell_fromDate.Dock = DockStyle.Fill;
            cell_fromDate.Margin = new Padding(0);
            cell_fromDate.Controls.Add(dtpFromDate);
            cell_fromDate.Controls.Add(label1);
            tlpCard.Controls.Add(cell_fromDate, 1, 3);

            Panel cell_toOwner = new Panel();
            cell_toOwner.Dock = DockStyle.Fill;
            cell_toOwner.Margin = new Padding(0, 0, 12, 0);
            cell_toOwner.Controls.Add(txtToOwner);
            cell_toOwner.Controls.Add(lblToOwner);
            tlpCard.Controls.Add(cell_toOwner, 0, 5);

            Panel cell_toEmpNo = new Panel();
            cell_toEmpNo.Dock = DockStyle.Fill;
            cell_toEmpNo.Margin = new Padding(0);
            cell_toEmpNo.Controls.Add(txtToEmpNo);
            cell_toEmpNo.Controls.Add(lblToEmpNo);
            tlpCard.Controls.Add(cell_toEmpNo, 1, 5);

            Panel cell_toTitle = new Panel();
            cell_toTitle.Dock = DockStyle.Fill;
            cell_toTitle.Margin = new Padding(0, 0, 12, 0);
            cell_toTitle.Controls.Add(txtToTitle);
            cell_toTitle.Controls.Add(lblToTitle);
            tlpCard.Controls.Add(cell_toTitle, 0, 6);

            Panel cell_toDept = new Panel();
            cell_toDept.Dock = DockStyle.Fill;
            cell_toDept.Margin = new Padding(0);
            cell_toDept.Controls.Add(cmbToDept);
            cell_toDept.Controls.Add(lblToDept);
            tlpCard.Controls.Add(cell_toDept, 1, 6);

            Panel cell_remark = new Panel();
            cell_remark.Dock = DockStyle.Fill;
            cell_remark.Margin = new Padding(0);
            cell_remark.Controls.Add(txtRemark);
            cell_remark.Controls.Add(lblRemark);
            tlpCard.Controls.Add(cell_remark, 0, 7);
            tlpCard.SetColumnSpan(cell_remark, 2);

            Panel cell_toDate = new Panel();
            cell_toDate.Dock = DockStyle.Fill;
            cell_toDate.Margin = new Padding(0);
            cell_toDate.Controls.Add(dtpToDate);
            cell_toDate.Controls.Add(label2);
            tlpCard.Controls.Add(cell_toDate, 0, 8);
            // 
            // FormTransfer
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(700, 666);
            Controls.Add(btnCancel);
            Controls.Add(btnSubmit);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "FormTransfer";
            Text = "设备转移";
            ZoomScaleRect = new Rectangle(15, 15, 700, 666);
            Load += FormTransfer_Load;
            pnlCard.ResumeLayout(false);
            tlpCard.ResumeLayout(false);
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
        private TableLayoutPanel tlpCard;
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