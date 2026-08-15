namespace ITAssetManager
{
    partial class Form2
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
            lblSWNo = new Label();
            txtSWNo = new TextBox();
            lblSite = new Label();
            cmbSite = new ComboBox();
            lblDept = new Label();
            cmbDept = new ComboBox();
            lblDeviceType = new Label();
            cmbDeviceType = new ComboBox();
            lblBrand = new Label();
            txtBrand = new TextBox();
            lblModel = new Label();
            txtModel = new TextBox();
            lblOwner = new Label();
            txtOwnerCN = new TextBox();
            lblSN = new Label();
            txtHostSN = new TextBox();
            lblHostName = new Label();
            txtHostName = new TextBox();
            lblCPU = new Label();
            txtCPU = new TextBox();
            lblRAM = new Label();
            txtRAM = new TextBox();
            lblDisk = new Label();
            txtDisk = new TextBox();
            lblOS = new Label();
            txtOS = new TextBox();
            lblAntivirus = new Label();
            cmbAntivirus = new ComboBox();
            lblBuyDate = new Label();
            dateTimePicker1 = new DateTimePicker();
            lblStatus = new Label();
            cmbStatus = new ComboBox();
            button1 = new Button();
            lblTip = new Label();
            lblPageTitle = new Label();
            pnlCard = new Panel();
            lblSection = new Label();
            lblReqSWNo = new Label();
            lblReqOwner = new Label();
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
            lblPageTitle.TabIndex = 34;
            lblPageTitle.Text = "新增设备";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(lblReqOwner);
            pnlCard.Controls.Add(lblReqSWNo);
            pnlCard.Controls.Add(lblSection);
            pnlCard.Controls.Add(lblStatus);
            pnlCard.Controls.Add(cmbStatus);
            pnlCard.Controls.Add(lblBuyDate);
            pnlCard.Controls.Add(dateTimePicker1);
            pnlCard.Controls.Add(lblAntivirus);
            pnlCard.Controls.Add(cmbAntivirus);
            pnlCard.Controls.Add(lblOS);
            pnlCard.Controls.Add(txtOS);
            pnlCard.Controls.Add(lblDisk);
            pnlCard.Controls.Add(txtDisk);
            pnlCard.Controls.Add(lblRAM);
            pnlCard.Controls.Add(txtRAM);
            pnlCard.Controls.Add(lblCPU);
            pnlCard.Controls.Add(txtCPU);
            pnlCard.Controls.Add(lblHostName);
            pnlCard.Controls.Add(txtHostName);
            pnlCard.Controls.Add(lblSN);
            pnlCard.Controls.Add(txtHostSN);
            pnlCard.Controls.Add(lblOwner);
            pnlCard.Controls.Add(txtOwnerCN);
            pnlCard.Controls.Add(lblModel);
            pnlCard.Controls.Add(txtModel);
            pnlCard.Controls.Add(lblBrand);
            pnlCard.Controls.Add(txtBrand);
            pnlCard.Controls.Add(lblDeviceType);
            pnlCard.Controls.Add(cmbDeviceType);
            pnlCard.Controls.Add(lblDept);
            pnlCard.Controls.Add(cmbDept);
            pnlCard.Controls.Add(lblSite);
            pnlCard.Controls.Add(cmbSite);
            pnlCard.Controls.Add(lblSWNo);
            pnlCard.Controls.Add(txtSWNo);
            pnlCard.Location = new Point(16, 52);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(668, 496);
            pnlCard.TabIndex = 35;
            // 
            // lblSection
            // 
            lblSection.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSection.ForeColor = Color.FromArgb(15, 23, 42);
            lblSection.Location = new Point(40, 10);
            lblSection.Name = "lblSection";
            lblSection.Size = new Size(160, 24);
            lblSection.TabIndex = 36;
            lblSection.Text = "设备信息";
            lblSection.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSWNo
            // 
            lblSWNo.AutoSize = false;
            lblSWNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblSWNo.ForeColor = Color.FromArgb(15, 23, 42);
            lblSWNo.Location = new Point(40, 44);
            lblSWNo.Name = "lblSWNo";
            lblSWNo.Size = new Size(90, 22);
            lblSWNo.TabIndex = 0;
            lblSWNo.Text = "资产编号";
            lblSWNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblReqSWNo
            // 
            lblReqSWNo.AutoSize = false;
            lblReqSWNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblReqSWNo.ForeColor = Color.FromArgb(220, 38, 38);
            lblReqSWNo.Location = new Point(96, 44);
            lblReqSWNo.Name = "lblReqSWNo";
            lblReqSWNo.Size = new Size(12, 22);
            lblReqSWNo.TabIndex = 37;
            lblReqSWNo.Text = "*";
            lblReqSWNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSWNo
            // 
            txtSWNo.Location = new Point(40, 72);
            txtSWNo.Name = "txtSWNo";
            txtSWNo.Size = new Size(260, 30);
            txtSWNo.TabIndex = 1;
            // 
            // lblSite
            // 
            lblSite.AutoSize = false;
            lblSite.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblSite.ForeColor = Color.FromArgb(15, 23, 42);
            lblSite.Location = new Point(360, 44);
            lblSite.Name = "lblSite";
            lblSite.Size = new Size(90, 22);
            lblSite.TabIndex = 2;
            lblSite.Text = "厂区";
            lblSite.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbSite
            // 
            cmbSite.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbSite.FormattingEnabled = true;
            cmbSite.Items.AddRange(new object[] { "BGX", "TRP", "BPS" });
            cmbSite.Location = new Point(360, 72);
            cmbSite.Name = "cmbSite";
            cmbSite.Size = new Size(260, 30);
            cmbSite.TabIndex = 3;
            // 
            // lblDept
            // 
            lblDept.AutoSize = false;
            lblDept.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblDept.ForeColor = Color.FromArgb(15, 23, 42);
            lblDept.Location = new Point(40, 98);
            lblDept.Name = "lblDept";
            lblDept.Size = new Size(90, 22);
            lblDept.TabIndex = 4;
            lblDept.Text = "使用部门";
            lblDept.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbDept
            // 
            cmbDept.FormattingEnabled = true;
            cmbDept.Location = new Point(40, 126);
            cmbDept.Name = "cmbDept";
            cmbDept.Size = new Size(260, 30);
            cmbDept.TabIndex = 5;
            // 
            // lblDeviceType
            // 
            lblDeviceType.AutoSize = false;
            lblDeviceType.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblDeviceType.ForeColor = Color.FromArgb(15, 23, 42);
            lblDeviceType.Location = new Point(360, 98);
            lblDeviceType.Name = "lblDeviceType";
            lblDeviceType.Size = new Size(90, 22);
            lblDeviceType.TabIndex = 6;
            lblDeviceType.Text = "设备类型";
            lblDeviceType.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbDeviceType
            // 
            cmbDeviceType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDeviceType.FormattingEnabled = true;
            cmbDeviceType.Items.AddRange(new object[] { "Desktop", "Laptop", "Monitor", "Server" });
            cmbDeviceType.Location = new Point(360, 126);
            cmbDeviceType.Name = "cmbDeviceType";
            cmbDeviceType.Size = new Size(260, 30);
            cmbDeviceType.TabIndex = 7;
            // 
            // lblBrand
            // 
            lblBrand.AutoSize = false;
            lblBrand.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblBrand.ForeColor = Color.FromArgb(15, 23, 42);
            lblBrand.Location = new Point(40, 152);
            lblBrand.Name = "lblBrand";
            lblBrand.Size = new Size(90, 22);
            lblBrand.TabIndex = 8;
            lblBrand.Text = "品牌";
            lblBrand.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtBrand
            // 
            txtBrand.Location = new Point(40, 180);
            txtBrand.Name = "txtBrand";
            txtBrand.Size = new Size(260, 30);
            txtBrand.TabIndex = 9;
            // 
            // lblModel
            // 
            lblModel.AutoSize = false;
            lblModel.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblModel.ForeColor = Color.FromArgb(15, 23, 42);
            lblModel.Location = new Point(360, 152);
            lblModel.Name = "lblModel";
            lblModel.Size = new Size(90, 22);
            lblModel.TabIndex = 10;
            lblModel.Text = "型号";
            lblModel.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtModel
            // 
            txtModel.Location = new Point(360, 180);
            txtModel.Name = "txtModel";
            txtModel.Size = new Size(260, 30);
            txtModel.TabIndex = 11;
            // 
            // lblOwner
            // 
            lblOwner.AutoSize = false;
            lblOwner.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblOwner.ForeColor = Color.FromArgb(15, 23, 42);
            lblOwner.Location = new Point(40, 206);
            lblOwner.Name = "lblOwner";
            lblOwner.Size = new Size(90, 22);
            lblOwner.TabIndex = 12;
            lblOwner.Text = "姓名";
            lblOwner.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblReqOwner
            // 
            lblReqOwner.AutoSize = false;
            lblReqOwner.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblReqOwner.ForeColor = Color.FromArgb(220, 38, 38);
            lblReqOwner.Location = new Point(70, 206);
            lblReqOwner.Name = "lblReqOwner";
            lblReqOwner.Size = new Size(12, 22);
            lblReqOwner.TabIndex = 38;
            lblReqOwner.Text = "*";
            lblReqOwner.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtOwnerCN
            // 
            txtOwnerCN.Location = new Point(40, 234);
            txtOwnerCN.Name = "txtOwnerCN";
            txtOwnerCN.Size = new Size(260, 30);
            txtOwnerCN.TabIndex = 13;
            // 
            // lblSN
            // 
            lblSN.AutoSize = false;
            lblSN.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblSN.ForeColor = Color.FromArgb(15, 23, 42);
            lblSN.Location = new Point(360, 206);
            lblSN.Name = "lblSN";
            lblSN.Size = new Size(90, 22);
            lblSN.TabIndex = 14;
            lblSN.Text = "序列号/SN码";
            lblSN.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtHostSN
            // 
            txtHostSN.Location = new Point(360, 234);
            txtHostSN.Name = "txtHostSN";
            txtHostSN.Size = new Size(260, 30);
            txtHostSN.TabIndex = 15;
            // 
            // lblHostName
            // 
            lblHostName.AutoSize = false;
            lblHostName.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblHostName.ForeColor = Color.FromArgb(15, 23, 42);
            lblHostName.Location = new Point(40, 260);
            lblHostName.Name = "lblHostName";
            lblHostName.Size = new Size(90, 22);
            lblHostName.TabIndex = 16;
            lblHostName.Text = "主机名";
            lblHostName.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtHostName
            // 
            txtHostName.Location = new Point(40, 288);
            txtHostName.Name = "txtHostName";
            txtHostName.Size = new Size(260, 30);
            txtHostName.TabIndex = 17;
            // 
            // lblCPU
            // 
            lblCPU.AutoSize = false;
            lblCPU.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblCPU.ForeColor = Color.FromArgb(15, 23, 42);
            lblCPU.Location = new Point(360, 260);
            lblCPU.Name = "lblCPU";
            lblCPU.Size = new Size(90, 22);
            lblCPU.TabIndex = 18;
            lblCPU.Text = "处理器";
            lblCPU.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtCPU
            // 
            txtCPU.Location = new Point(360, 288);
            txtCPU.Name = "txtCPU";
            txtCPU.Size = new Size(260, 30);
            txtCPU.TabIndex = 19;
            // 
            // lblRAM
            // 
            lblRAM.AutoSize = false;
            lblRAM.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblRAM.ForeColor = Color.FromArgb(15, 23, 42);
            lblRAM.Location = new Point(40, 314);
            lblRAM.Name = "lblRAM";
            lblRAM.Size = new Size(90, 22);
            lblRAM.TabIndex = 20;
            lblRAM.Text = "内存";
            lblRAM.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtRAM
            // 
            txtRAM.Location = new Point(40, 342);
            txtRAM.Name = "txtRAM";
            txtRAM.Size = new Size(260, 30);
            txtRAM.TabIndex = 21;
            // 
            // lblDisk
            // 
            lblDisk.AutoSize = false;
            lblDisk.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblDisk.ForeColor = Color.FromArgb(15, 23, 42);
            lblDisk.Location = new Point(360, 314);
            lblDisk.Name = "lblDisk";
            lblDisk.Size = new Size(90, 22);
            lblDisk.TabIndex = 22;
            lblDisk.Text = "硬盘";
            lblDisk.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtDisk
            // 
            txtDisk.Location = new Point(360, 342);
            txtDisk.Name = "txtDisk";
            txtDisk.Size = new Size(260, 30);
            txtDisk.TabIndex = 23;
            // 
            // lblOS
            // 
            lblOS.AutoSize = false;
            lblOS.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblOS.ForeColor = Color.FromArgb(15, 23, 42);
            lblOS.Location = new Point(40, 368);
            lblOS.Name = "lblOS";
            lblOS.Size = new Size(90, 22);
            lblOS.TabIndex = 24;
            lblOS.Text = "操作系统";
            lblOS.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtOS
            // 
            txtOS.Location = new Point(40, 396);
            txtOS.Name = "txtOS";
            txtOS.Size = new Size(260, 30);
            txtOS.TabIndex = 25;
            // 
            // lblAntivirus
            // 
            lblAntivirus.AutoSize = false;
            lblAntivirus.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblAntivirus.ForeColor = Color.FromArgb(15, 23, 42);
            lblAntivirus.Location = new Point(360, 368);
            lblAntivirus.Name = "lblAntivirus";
            lblAntivirus.Size = new Size(90, 22);
            lblAntivirus.TabIndex = 26;
            lblAntivirus.Text = "防毒软件";
            lblAntivirus.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbAntivirus
            // 
            cmbAntivirus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbAntivirus.FormattingEnabled = true;
            cmbAntivirus.Items.AddRange(new object[] { "ESET", "CheckPoint" });
            cmbAntivirus.Location = new Point(360, 396);
            cmbAntivirus.Name = "cmbAntivirus";
            cmbAntivirus.Size = new Size(260, 30);
            cmbAntivirus.TabIndex = 27;
            // 
            // lblBuyDate
            // 
            lblBuyDate.AutoSize = false;
            lblBuyDate.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblBuyDate.ForeColor = Color.FromArgb(15, 23, 42);
            lblBuyDate.Location = new Point(40, 422);
            lblBuyDate.Name = "lblBuyDate";
            lblBuyDate.Size = new Size(90, 22);
            lblBuyDate.TabIndex = 28;
            lblBuyDate.Text = "购买日期";
            lblBuyDate.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dateTimePicker1
            // 
            dateTimePicker1.Location = new Point(40, 450);
            dateTimePicker1.Name = "dateTimePicker1";
            dateTimePicker1.Size = new Size(260, 30);
            dateTimePicker1.TabIndex = 29;
            // 
            // lblStatus
            // 
            lblStatus.AutoSize = false;
            lblStatus.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblStatus.ForeColor = Color.FromArgb(15, 23, 42);
            lblStatus.Location = new Point(360, 422);
            lblStatus.Name = "lblStatus";
            lblStatus.Size = new Size(90, 22);
            lblStatus.TabIndex = 30;
            lblStatus.Text = "当前状态";
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbStatus
            // 
            cmbStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatus.FormattingEnabled = true;
            cmbStatus.Items.AddRange(new object[] { "In Stock", "In Use", "Spare", "In Repair", "Retired" });
            cmbStatus.Location = new Point(360, 450);
            cmbStatus.Name = "cmbStatus";
            cmbStatus.Size = new Size(260, 30);
            cmbStatus.TabIndex = 31;
            cmbStatus.SelectedIndex = 0;
            // 
            // button1
            // 
            button1.Location = new Point(290, 596);
            button1.Name = "button1";
            button1.Size = new Size(120, 40);
            button1.TabIndex = 32;
            button1.Text = "确认保存";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // lblTip
            // 
            lblTip.AutoSize = true;
            lblTip.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblTip.ForeColor = Color.FromArgb(100, 116, 139);
            lblTip.Location = new Point(40, 566);
            lblTip.Name = "lblTip";
            lblTip.Size = new Size(220, 17);
            lblTip.TabIndex = 33;
            lblTip.Text = "带 * 的为必填项：资产编号、姓名";
            // 
            // Form2
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(700, 640);
            Controls.Add(button1);
            Controls.Add(lblTip);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "Form2";
            StartPosition = FormStartPosition.CenterParent;
            Text = "新增设备";
            ZoomScaleRect = new Rectangle(15, 15, 700, 640);
            Load += Form2_Load;
            pnlCard.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label lblSWNo;
        private TextBox txtSWNo;
        private Label lblSite;
        private ComboBox cmbSite;
        private Label lblDept;
        private ComboBox cmbDept;
        private Label lblDeviceType;
        private ComboBox cmbDeviceType;
        private Label lblBrand;
        private TextBox txtBrand;
        private Label lblModel;
        private TextBox txtModel;
        private Label lblOwner;
        private TextBox txtOwnerCN;
        private Label lblSN;
        private TextBox txtHostSN;
        private Label lblHostName;
        private TextBox txtHostName;
        private Label lblCPU;
        private TextBox txtCPU;
        private Label lblRAM;
        private TextBox txtRAM;
        private Label lblDisk;
        private TextBox txtDisk;
        private Label lblOS;
        private TextBox txtOS;
        private Label lblAntivirus;
        private ComboBox cmbAntivirus;
        private Label lblBuyDate;
        private DateTimePicker dateTimePicker1;
        private Label lblStatus;
        private ComboBox cmbStatus;
        private Button button1;
        private Label lblTip;
        private Label lblPageTitle;
        private Panel pnlCard;
        private Label lblSection;
        private Label lblReqSWNo;
        private Label lblReqOwner;
    }
}