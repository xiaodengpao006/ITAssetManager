namespace ITAssetManager
{
    partial class Form3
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
            cmbStatus = new ComboBox();
            label18 = new Label();
            label17 = new Label();
            dateTimePicker1 = new DateTimePicker();
            label16 = new Label();
            cmbAntivirus = new ComboBox();
            txtOS = new TextBox();
            label15 = new Label();
            txtHostName = new TextBox();
            label14 = new Label();
            txtDisk = new TextBox();
            label3 = new Label();
            txtRAM = new TextBox();
            label13 = new Label();
            txtCPU = new TextBox();
            label12 = new Label();
            txtHostSN = new TextBox();
            label11 = new Label();
            txtModel = new TextBox();
            label10 = new Label();
            label9 = new Label();
            cmbDeviceType = new ComboBox();
            textBox6 = new TextBox();
            textBox5 = new TextBox();
            label8 = new Label();
            label7 = new Label();
            label6 = new Label();
            cmbDepartment = new ComboBox();
            label5 = new Label();
            cmbSite = new ComboBox();
            button1 = new Button();
            txtOwnerCN = new TextBox();
            txtBrand = new TextBox();
            txtSWNo = new TextBox();
            label4 = new Label();
            label2 = new Label();
            label1 = new Label();
            lblPageTitle = new Label();
            pnlCard = new Panel();
            tlpCard = new TableLayoutPanel();
            lblSection = new Label();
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
            lblPageTitle.TabIndex = 76;
            lblPageTitle.Text = "编辑设备";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(tlpCard);
            pnlCard.Location = new Point(16, 78);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(828, 460);
            pnlCard.TabIndex = 77;
            // 
            // tlpCard
            // 
            tlpCard.ColumnCount = 3;
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            tlpCard.Controls.Add(lblSection, 0, 0);
            tlpCard.Dock = DockStyle.Fill;
            tlpCard.Location = new Point(40, 40);
            tlpCard.Margin = new Padding(40, 40, 40, 20);
            tlpCard.Name = "tlpCard";
            tlpCard.RowCount = 7;
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.Size = new Size(748, 400);
            tlpCard.TabIndex = 78;
            tlpCard.SetColumnSpan(lblSection, 3);
            // 
            // lblSection
            // 
            lblSection.Dock = DockStyle.Fill;
            lblSection.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSection.ForeColor = Color.FromArgb(15, 23, 42);
            lblSection.Name = "lblSection";
            lblSection.Size = new Size(748, 30);
            lblSection.TabIndex = 79;
            lblSection.Text = "设备信息";
            lblSection.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label1
            // 
            label1.AutoSize = false;
            label1.Dock = DockStyle.Top;
            label1.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.FromArgb(15, 23, 42);
            label1.Height = 20;
            label1.Name = "label1";
            label1.TabIndex = 39;
            label1.Text = "资产编号";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSWNo
            // 
            txtSWNo.Dock = DockStyle.Fill;
            txtSWNo.Name = "txtSWNo";
            txtSWNo.ReadOnly = true;
            txtSWNo.TabIndex = 42;
            // 
            // label7
            // 
            label7.AutoSize = false;
            label7.Dock = DockStyle.Top;
            label7.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label7.ForeColor = Color.FromArgb(15, 23, 42);
            label7.Height = 20;
            label7.Name = "label7";
            label7.TabIndex = 50;
            label7.Text = "使用者中文名";
            label7.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // textBox5
            // 
            textBox5.Dock = DockStyle.Fill;
            textBox5.Name = "textBox5";
            textBox5.TabIndex = 52;
            // 
            // label8
            // 
            label8.AutoSize = false;
            label8.Dock = DockStyle.Top;
            label8.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label8.ForeColor = Color.FromArgb(15, 23, 42);
            label8.Height = 20;
            label8.Name = "label8";
            label8.TabIndex = 51;
            label8.Text = "使用者英文名";
            label8.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // textBox6
            // 
            textBox6.Dock = DockStyle.Fill;
            textBox6.Name = "textBox6";
            textBox6.TabIndex = 53;
            // 
            // label5
            // 
            label5.AutoSize = false;
            label5.Dock = DockStyle.Top;
            label5.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label5.ForeColor = Color.FromArgb(15, 23, 42);
            label5.Height = 20;
            label5.Name = "label5";
            label5.TabIndex = 47;
            label5.Text = "厂区";
            label5.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbSite
            // 
            cmbSite.Dock = DockStyle.Fill;
            cmbSite.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbSite.FormattingEnabled = true;
            cmbSite.Items.AddRange(new object[] { "BGX", "TRP", "BPS" });
            cmbSite.Name = "cmbSite";
            cmbSite.TabIndex = 46;
            // 
            // label6
            // 
            label6.AutoSize = false;
            label6.Dock = DockStyle.Top;
            label6.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label6.ForeColor = Color.FromArgb(15, 23, 42);
            label6.Height = 20;
            label6.Name = "label6";
            label6.TabIndex = 49;
            label6.Text = "使用部门";
            label6.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbDepartment
            // 
            cmbDepartment.Dock = DockStyle.Fill;
            cmbDepartment.FormattingEnabled = true;
            cmbDepartment.Name = "cmbDepartment";
            cmbDepartment.TabIndex = 48;
            // 
            // label9
            // 
            label9.AutoSize = false;
            label9.Dock = DockStyle.Top;
            label9.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label9.ForeColor = Color.FromArgb(15, 23, 42);
            label9.Height = 20;
            label9.Name = "label9";
            label9.TabIndex = 55;
            label9.Text = "设备类型";
            label9.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbDeviceType
            // 
            cmbDeviceType.Dock = DockStyle.Fill;
            cmbDeviceType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDeviceType.FormattingEnabled = true;
            cmbDeviceType.Items.AddRange(new object[] { "Desktop", "Laptop", "Monitor", "Server" });
            cmbDeviceType.Name = "cmbDeviceType";
            cmbDeviceType.TabIndex = 54;
            // 
            // label2
            // 
            label2.AutoSize = false;
            label2.Dock = DockStyle.Top;
            label2.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Height = 20;
            label2.Name = "label2";
            label2.TabIndex = 40;
            label2.Text = "品牌";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtBrand
            // 
            txtBrand.Dock = DockStyle.Fill;
            txtBrand.Name = "txtBrand";
            txtBrand.TabIndex = 43;
            // 
            // label10
            // 
            label10.AutoSize = false;
            label10.Dock = DockStyle.Top;
            label10.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label10.ForeColor = Color.FromArgb(15, 23, 42);
            label10.Height = 20;
            label10.Name = "label10";
            label10.TabIndex = 56;
            label10.Text = "型号";
            label10.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtModel
            // 
            txtModel.Dock = DockStyle.Fill;
            txtModel.Name = "txtModel";
            txtModel.TabIndex = 57;
            // 
            // label11
            // 
            label11.AutoSize = false;
            label11.Dock = DockStyle.Top;
            label11.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label11.ForeColor = Color.FromArgb(15, 23, 42);
            label11.Height = 20;
            label11.Name = "label11";
            label11.TabIndex = 58;
            label11.Text = "序列号/SN码";
            label11.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtHostSN
            // 
            txtHostSN.Dock = DockStyle.Fill;
            txtHostSN.Name = "txtHostSN";
            txtHostSN.TabIndex = 59;
            // 
            // label14
            // 
            label14.AutoSize = false;
            label14.Dock = DockStyle.Top;
            label14.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label14.ForeColor = Color.FromArgb(15, 23, 42);
            label14.Height = 20;
            label14.Name = "label14";
            label14.TabIndex = 66;
            label14.Text = "主机名";
            label14.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtHostName
            // 
            txtHostName.Dock = DockStyle.Fill;
            txtHostName.Name = "txtHostName";
            txtHostName.TabIndex = 67;
            // 
            // label12
            // 
            label12.AutoSize = false;
            label12.Dock = DockStyle.Top;
            label12.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label12.ForeColor = Color.FromArgb(15, 23, 42);
            label12.Height = 20;
            label12.Name = "label12";
            label12.TabIndex = 60;
            label12.Text = "处理器";
            label12.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtCPU
            // 
            txtCPU.Dock = DockStyle.Fill;
            txtCPU.Name = "txtCPU";
            txtCPU.TabIndex = 61;
            // 
            // label13
            // 
            label13.AutoSize = false;
            label13.Dock = DockStyle.Top;
            label13.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label13.ForeColor = Color.FromArgb(15, 23, 42);
            label13.Height = 20;
            label13.Name = "label13";
            label13.TabIndex = 62;
            label13.Text = "内存";
            label13.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtRAM
            // 
            txtRAM.Dock = DockStyle.Fill;
            txtRAM.Name = "txtRAM";
            txtRAM.TabIndex = 63;
            // 
            // label3
            // 
            label3.AutoSize = false;
            label3.Dock = DockStyle.Top;
            label3.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label3.ForeColor = Color.FromArgb(15, 23, 42);
            label3.Height = 20;
            label3.Name = "label3";
            label3.TabIndex = 64;
            label3.Text = "硬盘";
            label3.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtDisk
            // 
            txtDisk.Dock = DockStyle.Fill;
            txtDisk.Name = "txtDisk";
            txtDisk.TabIndex = 65;
            // 
            // label15
            // 
            label15.AutoSize = false;
            label15.Dock = DockStyle.Top;
            label15.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label15.ForeColor = Color.FromArgb(15, 23, 42);
            label15.Height = 20;
            label15.Name = "label15";
            label15.TabIndex = 68;
            label15.Text = "操作系统";
            label15.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtOS
            // 
            txtOS.Dock = DockStyle.Fill;
            txtOS.Name = "txtOS";
            txtOS.TabIndex = 69;
            // 
            // label16
            // 
            label16.AutoSize = false;
            label16.Dock = DockStyle.Top;
            label16.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label16.ForeColor = Color.FromArgb(15, 23, 42);
            label16.Height = 20;
            label16.Name = "label16";
            label16.TabIndex = 71;
            label16.Text = "防毒软件";
            label16.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbAntivirus
            // 
            cmbAntivirus.Dock = DockStyle.Fill;
            cmbAntivirus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbAntivirus.FormattingEnabled = true;
            cmbAntivirus.Items.AddRange(new object[] { "ESET", "CheckPoint" });
            cmbAntivirus.Name = "cmbAntivirus";
            cmbAntivirus.TabIndex = 70;
            // 
            // label17
            // 
            label17.AutoSize = false;
            label17.Dock = DockStyle.Top;
            label17.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label17.ForeColor = Color.FromArgb(15, 23, 42);
            label17.Height = 20;
            label17.Name = "label17";
            label17.TabIndex = 73;
            label17.Text = "购买日期";
            label17.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dateTimePicker1
            // 
            dateTimePicker1.Dock = DockStyle.Fill;
            dateTimePicker1.Name = "dateTimePicker1";
            dateTimePicker1.TabIndex = 72;
            // 
            // label18
            // 
            label18.AutoSize = false;
            label18.Dock = DockStyle.Top;
            label18.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label18.ForeColor = Color.FromArgb(15, 23, 42);
            label18.Height = 20;
            label18.Name = "label18";
            label18.TabIndex = 74;
            label18.Text = "当前状态";
            label18.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbStatus
            // 
            cmbStatus.Dock = DockStyle.Fill;
            cmbStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatus.FormattingEnabled = true;
            cmbStatus.Items.AddRange(new object[] { "In Use", "Retired", "In Stock" });
            cmbStatus.Name = "cmbStatus";
            cmbStatus.TabIndex = 75;
            // 
            // label4
            // 
            label4.AutoSize = false;
            label4.Dock = DockStyle.Top;
            label4.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label4.ForeColor = Color.FromArgb(15, 23, 42);
            label4.Height = 20;
            label4.Name = "label4";
            label4.TabIndex = 41;
            label4.Text = "姓名";
            label4.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtOwnerCN
            // 
            txtOwnerCN.Dock = DockStyle.Fill;
            txtOwnerCN.Name = "txtOwnerCN";
            txtOwnerCN.TabIndex = 44;
            // 
            // button1
            // 
            button1.Location = new Point(370, 558);
            button1.Name = "button1";
            button1.Size = new Size(120, 40);
            button1.TabIndex = 45;
            button1.Text = "确认修改";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // 字段单元格（标签在上、输入在下，加入表格各单元）
            // 
            Panel cell_swNo = new Panel();
            cell_swNo.Dock = DockStyle.Fill;
            cell_swNo.Margin = new Padding(0, 0, 12, 0);
            cell_swNo.Controls.Add(txtSWNo);
            cell_swNo.Controls.Add(label1);
            tlpCard.Controls.Add(cell_swNo, 0, 1);

            Panel cell_userEn = new Panel();
            cell_userEn.Dock = DockStyle.Fill;
            cell_userEn.Margin = new Padding(0, 0, 12, 0);
            cell_userEn.Controls.Add(textBox5);
            cell_userEn.Controls.Add(label7);
            tlpCard.Controls.Add(cell_userEn, 1, 1);

            Panel cell_userCn = new Panel();
            cell_userCn.Dock = DockStyle.Fill;
            cell_userCn.Margin = new Padding(0);
            cell_userCn.Controls.Add(textBox6);
            cell_userCn.Controls.Add(label8);
            tlpCard.Controls.Add(cell_userCn, 2, 1);

            Panel cell_site = new Panel();
            cell_site.Dock = DockStyle.Fill;
            cell_site.Margin = new Padding(0, 0, 12, 0);
            cell_site.Controls.Add(cmbSite);
            cell_site.Controls.Add(label5);
            tlpCard.Controls.Add(cell_site, 0, 2);

            Panel cell_dept = new Panel();
            cell_dept.Dock = DockStyle.Fill;
            cell_dept.Margin = new Padding(0, 0, 12, 0);
            cell_dept.Controls.Add(cmbDepartment);
            cell_dept.Controls.Add(label6);
            tlpCard.Controls.Add(cell_dept, 1, 2);

            Panel cell_devType = new Panel();
            cell_devType.Dock = DockStyle.Fill;
            cell_devType.Margin = new Padding(0);
            cell_devType.Controls.Add(cmbDeviceType);
            cell_devType.Controls.Add(label9);
            tlpCard.Controls.Add(cell_devType, 2, 2);

            Panel cell_brand = new Panel();
            cell_brand.Dock = DockStyle.Fill;
            cell_brand.Margin = new Padding(0, 0, 12, 0);
            cell_brand.Controls.Add(txtBrand);
            cell_brand.Controls.Add(label2);
            tlpCard.Controls.Add(cell_brand, 0, 3);

            Panel cell_model = new Panel();
            cell_model.Dock = DockStyle.Fill;
            cell_model.Margin = new Padding(0, 0, 12, 0);
            cell_model.Controls.Add(txtModel);
            cell_model.Controls.Add(label10);
            tlpCard.Controls.Add(cell_model, 1, 3);

            Panel cell_sn = new Panel();
            cell_sn.Dock = DockStyle.Fill;
            cell_sn.Margin = new Padding(0);
            cell_sn.Controls.Add(txtHostSN);
            cell_sn.Controls.Add(label11);
            tlpCard.Controls.Add(cell_sn, 2, 3);

            Panel cell_hostName = new Panel();
            cell_hostName.Dock = DockStyle.Fill;
            cell_hostName.Margin = new Padding(0, 0, 12, 0);
            cell_hostName.Controls.Add(txtHostName);
            cell_hostName.Controls.Add(label14);
            tlpCard.Controls.Add(cell_hostName, 0, 4);

            Panel cell_cpu = new Panel();
            cell_cpu.Dock = DockStyle.Fill;
            cell_cpu.Margin = new Padding(0, 0, 12, 0);
            cell_cpu.Controls.Add(txtCPU);
            cell_cpu.Controls.Add(label12);
            tlpCard.Controls.Add(cell_cpu, 1, 4);

            Panel cell_ram = new Panel();
            cell_ram.Dock = DockStyle.Fill;
            cell_ram.Margin = new Padding(0);
            cell_ram.Controls.Add(txtRAM);
            cell_ram.Controls.Add(label13);
            tlpCard.Controls.Add(cell_ram, 2, 4);

            Panel cell_disk = new Panel();
            cell_disk.Dock = DockStyle.Fill;
            cell_disk.Margin = new Padding(0, 0, 12, 0);
            cell_disk.Controls.Add(txtDisk);
            cell_disk.Controls.Add(label3);
            tlpCard.Controls.Add(cell_disk, 0, 5);

            Panel cell_os = new Panel();
            cell_os.Dock = DockStyle.Fill;
            cell_os.Margin = new Padding(0, 0, 12, 0);
            cell_os.Controls.Add(txtOS);
            cell_os.Controls.Add(label15);
            tlpCard.Controls.Add(cell_os, 1, 5);

            Panel cell_antivirus = new Panel();
            cell_antivirus.Dock = DockStyle.Fill;
            cell_antivirus.Margin = new Padding(0);
            cell_antivirus.Controls.Add(cmbAntivirus);
            cell_antivirus.Controls.Add(label16);
            tlpCard.Controls.Add(cell_antivirus, 2, 5);

            Panel cell_buyDate = new Panel();
            cell_buyDate.Dock = DockStyle.Fill;
            cell_buyDate.Margin = new Padding(0, 0, 12, 0);
            cell_buyDate.Controls.Add(dateTimePicker1);
            cell_buyDate.Controls.Add(label17);
            tlpCard.Controls.Add(cell_buyDate, 0, 6);

            Panel cell_status = new Panel();
            cell_status.Dock = DockStyle.Fill;
            cell_status.Margin = new Padding(0, 0, 12, 0);
            cell_status.Controls.Add(cmbStatus);
            cell_status.Controls.Add(label18);
            tlpCard.Controls.Add(cell_status, 1, 6);

            Panel cell_owner = new Panel();
            cell_owner.Dock = DockStyle.Fill;
            cell_owner.Margin = new Padding(0);
            cell_owner.Controls.Add(txtOwnerCN);
            cell_owner.Controls.Add(label4);
            tlpCard.Controls.Add(cell_owner, 2, 6);
            // 
            // Form3
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(860, 616);
            Controls.Add(button1);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "Form3";
            Text = "编辑设备";
            ZoomScaleRect = new Rectangle(15, 15, 860, 616);
            Load += Form3_Load;
            pnlCard.ResumeLayout(false);
            tlpCard.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private ComboBox cmbStatus;
        private Label label18;
        private Label label17;
        private DateTimePicker dateTimePicker1;
        private Label label16;
        private ComboBox cmbAntivirus;
        private TextBox txtOS;
        private Label label15;
        private TextBox txtHostName;
        private Label label14;
        private TextBox txtDisk;
        private Label label3;
        private TextBox txtRAM;
        private Label label13;
        private TextBox txtCPU;
        private Label label12;
        private TextBox txtHostSN;
        private Label label11;
        private TextBox txtModel;
        private Label label10;
        private Label label9;
        private ComboBox cmbDeviceType;
        private TextBox textBox6;
        private TextBox textBox5;
        private Label label8;
        private Label label7;
        private Label label6;
        private ComboBox cmbDepartment;
        private Label label5;
        private ComboBox cmbSite;
        private Button button1;
        private TextBox txtOwnerCN;
        private TextBox txtBrand;
        private TextBox txtSWNo;
        private Label label4;
        private Label label2;
        private Label label1;
        private Label lblPageTitle;
        private Panel pnlCard;
        private TableLayoutPanel tlpCard;
        private Label lblSection;
    }
}
