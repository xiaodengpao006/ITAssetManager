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
            tlpCard = new TableLayoutPanel();
            lblSection = new Label();
            lblReqSWNo = new Label();
            lblReqOwner = new Label();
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
            lblPageTitle.TabIndex = 34;
            lblPageTitle.Text = "新增设备";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(tlpCard);
            pnlCard.Location = new Point(16, 78);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(668, 520);
            pnlCard.TabIndex = 35;
            // 
            // tlpCard
            // 
            tlpCard.ColumnCount = 2;
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpCard.Controls.Add(lblSection, 0, 0);
            tlpCard.Dock = DockStyle.Fill;
            tlpCard.Location = new Point(40, 40);
            tlpCard.Margin = new Padding(40, 40, 40, 16);
            tlpCard.Name = "tlpCard";
            tlpCard.RowCount = 9;
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.Size = new Size(588, 464);
            tlpCard.TabIndex = 36;
            tlpCard.SetColumnSpan(lblSection, 2);
            // 
            // lblSection
            // 
            lblSection.Dock = DockStyle.Fill;
            lblSection.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSection.ForeColor = Color.FromArgb(15, 23, 42);
            lblSection.Name = "lblSection";
            lblSection.Size = new Size(588, 30);
            lblSection.TabIndex = 37;
            lblSection.Text = "设备信息";
            lblSection.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSWNo
            // 
            lblSWNo.AutoSize = false;
            lblSWNo.Dock = DockStyle.Top;
            lblSWNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblSWNo.ForeColor = Color.FromArgb(15, 23, 42);
            lblSWNo.Height = 20;
            lblSWNo.Name = "lblSWNo";
            lblSWNo.TabIndex = 0;
            lblSWNo.Text = "资产编号";
            lblSWNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblReqSWNo
            // 
            lblReqSWNo.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            lblReqSWNo.AutoSize = false;
            lblReqSWNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblReqSWNo.ForeColor = Color.FromArgb(220, 38, 38);
            lblReqSWNo.Location = new Point(96, 1);
            lblReqSWNo.Name = "lblReqSWNo";
            lblReqSWNo.Size = new Size(12, 18);
            lblReqSWNo.TabIndex = 38;
            lblReqSWNo.Text = "*";
            lblReqSWNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSWNo
            // 
            txtSWNo.Dock = DockStyle.Fill;
            txtSWNo.Name = "txtSWNo";
            txtSWNo.TabIndex = 1;
            // 
            // lblSite
            // 
            lblSite.AutoSize = false;
            lblSite.Dock = DockStyle.Top;
            lblSite.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblSite.ForeColor = Color.FromArgb(15, 23, 42);
            lblSite.Height = 20;
            lblSite.Name = "lblSite";
            lblSite.TabIndex = 2;
            lblSite.Text = "厂区";
            lblSite.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbSite
            // 
            cmbSite.Dock = DockStyle.Fill;
            cmbSite.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbSite.FormattingEnabled = true;
            cmbSite.Items.AddRange(new object[] { "BGX", "TRP", "BPS" });
            cmbSite.Name = "cmbSite";
            cmbSite.TabIndex = 3;
            // 
            // lblDept
            // 
            lblDept.AutoSize = false;
            lblDept.Dock = DockStyle.Top;
            lblDept.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblDept.ForeColor = Color.FromArgb(15, 23, 42);
            lblDept.Height = 20;
            lblDept.Name = "lblDept";
            lblDept.TabIndex = 4;
            lblDept.Text = "使用部门";
            lblDept.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbDept
            // 
            cmbDept.Dock = DockStyle.Fill;
            cmbDept.FormattingEnabled = true;
            cmbDept.Name = "cmbDept";
            cmbDept.TabIndex = 5;
            // 
            // lblDeviceType
            // 
            lblDeviceType.AutoSize = false;
            lblDeviceType.Dock = DockStyle.Top;
            lblDeviceType.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblDeviceType.ForeColor = Color.FromArgb(15, 23, 42);
            lblDeviceType.Height = 20;
            lblDeviceType.Name = "lblDeviceType";
            lblDeviceType.TabIndex = 6;
            lblDeviceType.Text = "设备类型";
            lblDeviceType.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbDeviceType
            // 
            cmbDeviceType.Dock = DockStyle.Fill;
            cmbDeviceType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDeviceType.FormattingEnabled = true;
            cmbDeviceType.Items.AddRange(new object[] { "Desktop", "Laptop", "Monitor", "Server" });
            cmbDeviceType.Name = "cmbDeviceType";
            cmbDeviceType.TabIndex = 7;
            // 
            // lblBrand
            // 
            lblBrand.AutoSize = false;
            lblBrand.Dock = DockStyle.Top;
            lblBrand.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblBrand.ForeColor = Color.FromArgb(15, 23, 42);
            lblBrand.Height = 20;
            lblBrand.Name = "lblBrand";
            lblBrand.TabIndex = 8;
            lblBrand.Text = "品牌";
            lblBrand.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtBrand
            // 
            txtBrand.Dock = DockStyle.Fill;
            txtBrand.Name = "txtBrand";
            txtBrand.TabIndex = 9;
            // 
            // lblModel
            // 
            lblModel.AutoSize = false;
            lblModel.Dock = DockStyle.Top;
            lblModel.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblModel.ForeColor = Color.FromArgb(15, 23, 42);
            lblModel.Height = 20;
            lblModel.Name = "lblModel";
            lblModel.TabIndex = 10;
            lblModel.Text = "型号";
            lblModel.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtModel
            // 
            txtModel.Dock = DockStyle.Fill;
            txtModel.Name = "txtModel";
            txtModel.TabIndex = 11;
            // 
            // lblOwner
            // 
            lblOwner.AutoSize = false;
            lblOwner.Dock = DockStyle.Top;
            lblOwner.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblOwner.ForeColor = Color.FromArgb(15, 23, 42);
            lblOwner.Height = 20;
            lblOwner.Name = "lblOwner";
            lblOwner.TabIndex = 12;
            lblOwner.Text = "姓名";
            lblOwner.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblReqOwner
            // 
            lblReqOwner.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            lblReqOwner.AutoSize = false;
            lblReqOwner.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblReqOwner.ForeColor = Color.FromArgb(220, 38, 38);
            lblReqOwner.Location = new Point(70, 1);
            lblReqOwner.Name = "lblReqOwner";
            lblReqOwner.Size = new Size(12, 18);
            lblReqOwner.TabIndex = 39;
            lblReqOwner.Text = "*";
            lblReqOwner.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtOwnerCN
            // 
            txtOwnerCN.Dock = DockStyle.Fill;
            txtOwnerCN.Name = "txtOwnerCN";
            txtOwnerCN.TabIndex = 13;
            // 
            // lblSN
            // 
            lblSN.AutoSize = false;
            lblSN.Dock = DockStyle.Top;
            lblSN.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblSN.ForeColor = Color.FromArgb(15, 23, 42);
            lblSN.Height = 20;
            lblSN.Name = "lblSN";
            lblSN.TabIndex = 14;
            lblSN.Text = "序列号/SN码";
            lblSN.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtHostSN
            // 
            txtHostSN.Dock = DockStyle.Fill;
            txtHostSN.Name = "txtHostSN";
            txtHostSN.TabIndex = 15;
            // 
            // lblHostName
            // 
            lblHostName.AutoSize = false;
            lblHostName.Dock = DockStyle.Top;
            lblHostName.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblHostName.ForeColor = Color.FromArgb(15, 23, 42);
            lblHostName.Height = 20;
            lblHostName.Name = "lblHostName";
            lblHostName.TabIndex = 16;
            lblHostName.Text = "主机名";
            lblHostName.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtHostName
            // 
            txtHostName.Dock = DockStyle.Fill;
            txtHostName.Name = "txtHostName";
            txtHostName.TabIndex = 17;
            // 
            // lblCPU
            // 
            lblCPU.AutoSize = false;
            lblCPU.Dock = DockStyle.Top;
            lblCPU.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblCPU.ForeColor = Color.FromArgb(15, 23, 42);
            lblCPU.Height = 20;
            lblCPU.Name = "lblCPU";
            lblCPU.TabIndex = 18;
            lblCPU.Text = "处理器";
            lblCPU.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtCPU
            // 
            txtCPU.Dock = DockStyle.Fill;
            txtCPU.Name = "txtCPU";
            txtCPU.TabIndex = 19;
            // 
            // lblRAM
            // 
            lblRAM.AutoSize = false;
            lblRAM.Dock = DockStyle.Top;
            lblRAM.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblRAM.ForeColor = Color.FromArgb(15, 23, 42);
            lblRAM.Height = 20;
            lblRAM.Name = "lblRAM";
            lblRAM.TabIndex = 20;
            lblRAM.Text = "内存";
            lblRAM.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtRAM
            // 
            txtRAM.Dock = DockStyle.Fill;
            txtRAM.Name = "txtRAM";
            txtRAM.TabIndex = 21;
            // 
            // lblDisk
            // 
            lblDisk.AutoSize = false;
            lblDisk.Dock = DockStyle.Top;
            lblDisk.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblDisk.ForeColor = Color.FromArgb(15, 23, 42);
            lblDisk.Height = 20;
            lblDisk.Name = "lblDisk";
            lblDisk.TabIndex = 22;
            lblDisk.Text = "硬盘";
            lblDisk.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtDisk
            // 
            txtDisk.Dock = DockStyle.Fill;
            txtDisk.Name = "txtDisk";
            txtDisk.TabIndex = 23;
            // 
            // lblOS
            // 
            lblOS.AutoSize = false;
            lblOS.Dock = DockStyle.Top;
            lblOS.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblOS.ForeColor = Color.FromArgb(15, 23, 42);
            lblOS.Height = 20;
            lblOS.Name = "lblOS";
            lblOS.TabIndex = 24;
            lblOS.Text = "操作系统";
            lblOS.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtOS
            // 
            txtOS.Dock = DockStyle.Fill;
            txtOS.Name = "txtOS";
            txtOS.TabIndex = 25;
            // 
            // lblAntivirus
            // 
            lblAntivirus.AutoSize = false;
            lblAntivirus.Dock = DockStyle.Top;
            lblAntivirus.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblAntivirus.ForeColor = Color.FromArgb(15, 23, 42);
            lblAntivirus.Height = 20;
            lblAntivirus.Name = "lblAntivirus";
            lblAntivirus.TabIndex = 26;
            lblAntivirus.Text = "防毒软件";
            lblAntivirus.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbAntivirus
            // 
            cmbAntivirus.Dock = DockStyle.Fill;
            cmbAntivirus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbAntivirus.FormattingEnabled = true;
            cmbAntivirus.Items.AddRange(new object[] { "ESET", "CheckPoint" });
            cmbAntivirus.Name = "cmbAntivirus";
            cmbAntivirus.TabIndex = 27;
            // 
            // lblBuyDate
            // 
            lblBuyDate.AutoSize = false;
            lblBuyDate.Dock = DockStyle.Top;
            lblBuyDate.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblBuyDate.ForeColor = Color.FromArgb(15, 23, 42);
            lblBuyDate.Height = 20;
            lblBuyDate.Name = "lblBuyDate";
            lblBuyDate.TabIndex = 28;
            lblBuyDate.Text = "购买日期";
            lblBuyDate.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dateTimePicker1
            // 
            dateTimePicker1.Dock = DockStyle.Fill;
            dateTimePicker1.Name = "dateTimePicker1";
            dateTimePicker1.TabIndex = 29;
            // 
            // lblStatus
            // 
            lblStatus.AutoSize = false;
            lblStatus.Dock = DockStyle.Top;
            lblStatus.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblStatus.ForeColor = Color.FromArgb(15, 23, 42);
            lblStatus.Height = 20;
            lblStatus.Name = "lblStatus";
            lblStatus.TabIndex = 30;
            lblStatus.Text = "当前状态";
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbStatus
            // 
            cmbStatus.Dock = DockStyle.Fill;
            cmbStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatus.FormattingEnabled = true;
            cmbStatus.Items.AddRange(new object[] { "In Stock", "In Use", "Spare", "In Repair", "Retired" });
            cmbStatus.Name = "cmbStatus";
            cmbStatus.TabIndex = 31;
            cmbStatus.SelectedIndex = 0;
            // 
            // 字段单元格（标签在上、输入在下，加入表格各单元）
            // 
            Panel cell_swNo = new Panel();
            cell_swNo.Dock = DockStyle.Fill;
            cell_swNo.Margin = new Padding(0, 0, 12, 0);
            cell_swNo.Controls.Add(txtSWNo);
            cell_swNo.Controls.Add(lblReqSWNo);
            cell_swNo.Controls.Add(lblSWNo);
            tlpCard.Controls.Add(cell_swNo, 0, 1);

            Panel cell_site = new Panel();
            cell_site.Dock = DockStyle.Fill;
            cell_site.Margin = new Padding(0);
            cell_site.Controls.Add(cmbSite);
            cell_site.Controls.Add(lblSite);
            tlpCard.Controls.Add(cell_site, 1, 1);

            Panel cell_dept = new Panel();
            cell_dept.Dock = DockStyle.Fill;
            cell_dept.Margin = new Padding(0, 0, 12, 0);
            cell_dept.Controls.Add(cmbDept);
            cell_dept.Controls.Add(lblDept);
            tlpCard.Controls.Add(cell_dept, 0, 2);

            Panel cell_deviceType = new Panel();
            cell_deviceType.Dock = DockStyle.Fill;
            cell_deviceType.Margin = new Padding(0);
            cell_deviceType.Controls.Add(cmbDeviceType);
            cell_deviceType.Controls.Add(lblDeviceType);
            tlpCard.Controls.Add(cell_deviceType, 1, 2);

            Panel cell_brand = new Panel();
            cell_brand.Dock = DockStyle.Fill;
            cell_brand.Margin = new Padding(0, 0, 12, 0);
            cell_brand.Controls.Add(txtBrand);
            cell_brand.Controls.Add(lblBrand);
            tlpCard.Controls.Add(cell_brand, 0, 3);

            Panel cell_model = new Panel();
            cell_model.Dock = DockStyle.Fill;
            cell_model.Margin = new Padding(0);
            cell_model.Controls.Add(txtModel);
            cell_model.Controls.Add(lblModel);
            tlpCard.Controls.Add(cell_model, 1, 3);

            Panel cell_owner = new Panel();
            cell_owner.Dock = DockStyle.Fill;
            cell_owner.Margin = new Padding(0, 0, 12, 0);
            cell_owner.Controls.Add(txtOwnerCN);
            cell_owner.Controls.Add(lblReqOwner);
            cell_owner.Controls.Add(lblOwner);
            tlpCard.Controls.Add(cell_owner, 0, 4);

            Panel cell_sn = new Panel();
            cell_sn.Dock = DockStyle.Fill;
            cell_sn.Margin = new Padding(0);
            cell_sn.Controls.Add(txtHostSN);
            cell_sn.Controls.Add(lblSN);
            tlpCard.Controls.Add(cell_sn, 1, 4);

            Panel cell_hostName = new Panel();
            cell_hostName.Dock = DockStyle.Fill;
            cell_hostName.Margin = new Padding(0, 0, 12, 0);
            cell_hostName.Controls.Add(txtHostName);
            cell_hostName.Controls.Add(lblHostName);
            tlpCard.Controls.Add(cell_hostName, 0, 5);

            Panel cell_cpu = new Panel();
            cell_cpu.Dock = DockStyle.Fill;
            cell_cpu.Margin = new Padding(0);
            cell_cpu.Controls.Add(txtCPU);
            cell_cpu.Controls.Add(lblCPU);
            tlpCard.Controls.Add(cell_cpu, 1, 5);

            Panel cell_ram = new Panel();
            cell_ram.Dock = DockStyle.Fill;
            cell_ram.Margin = new Padding(0, 0, 12, 0);
            cell_ram.Controls.Add(txtRAM);
            cell_ram.Controls.Add(lblRAM);
            tlpCard.Controls.Add(cell_ram, 0, 6);

            Panel cell_disk = new Panel();
            cell_disk.Dock = DockStyle.Fill;
            cell_disk.Margin = new Padding(0);
            cell_disk.Controls.Add(txtDisk);
            cell_disk.Controls.Add(lblDisk);
            tlpCard.Controls.Add(cell_disk, 1, 6);

            Panel cell_os = new Panel();
            cell_os.Dock = DockStyle.Fill;
            cell_os.Margin = new Padding(0, 0, 12, 0);
            cell_os.Controls.Add(txtOS);
            cell_os.Controls.Add(lblOS);
            tlpCard.Controls.Add(cell_os, 0, 7);

            Panel cell_antivirus = new Panel();
            cell_antivirus.Dock = DockStyle.Fill;
            cell_antivirus.Margin = new Padding(0);
            cell_antivirus.Controls.Add(cmbAntivirus);
            cell_antivirus.Controls.Add(lblAntivirus);
            tlpCard.Controls.Add(cell_antivirus, 1, 7);

            Panel cell_buyDate = new Panel();
            cell_buyDate.Dock = DockStyle.Fill;
            cell_buyDate.Margin = new Padding(0, 0, 12, 0);
            cell_buyDate.Controls.Add(dateTimePicker1);
            cell_buyDate.Controls.Add(lblBuyDate);
            tlpCard.Controls.Add(cell_buyDate, 0, 8);

            Panel cell_status = new Panel();
            cell_status.Dock = DockStyle.Fill;
            cell_status.Margin = new Padding(0);
            cell_status.Controls.Add(cmbStatus);
            cell_status.Controls.Add(lblStatus);
            tlpCard.Controls.Add(cell_status, 1, 8);
            // 
            // button1
            // 
            button1.Location = new Point(290, 633);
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
            lblTip.Location = new Point(40, 606);
            lblTip.Name = "lblTip";
            lblTip.Size = new Size(220, 17);
            lblTip.TabIndex = 33;
            lblTip.Text = "带 * 的为必填项：资产编号、姓名";
            // 
            // Form2
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(700, 690);
            Controls.Add(button1);
            Controls.Add(lblTip);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "Form2";
            StartPosition = FormStartPosition.CenterParent;
            Text = "新增设备";
            ZoomScaleRect = new Rectangle(15, 15, 700, 690);
            Load += Form2_Load;
            pnlCard.ResumeLayout(false);
            tlpCard.ResumeLayout(false);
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
        private TableLayoutPanel tlpCard;
        private Label lblSection;
        private Label lblReqSWNo;
        private Label lblReqOwner;
    }
}
