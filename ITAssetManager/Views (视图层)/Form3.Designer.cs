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
            lblSection = new Label();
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
            lblPageTitle.TabIndex = 76;
            lblPageTitle.Text = "编辑设备";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(lblSection);
            pnlCard.Controls.Add(cmbStatus);
            pnlCard.Controls.Add(label18);
            pnlCard.Controls.Add(label17);
            pnlCard.Controls.Add(dateTimePicker1);
            pnlCard.Controls.Add(label16);
            pnlCard.Controls.Add(cmbAntivirus);
            pnlCard.Controls.Add(txtOS);
            pnlCard.Controls.Add(label15);
            pnlCard.Controls.Add(txtHostName);
            pnlCard.Controls.Add(label14);
            pnlCard.Controls.Add(txtDisk);
            pnlCard.Controls.Add(label3);
            pnlCard.Controls.Add(txtRAM);
            pnlCard.Controls.Add(label13);
            pnlCard.Controls.Add(txtCPU);
            pnlCard.Controls.Add(label12);
            pnlCard.Controls.Add(txtHostSN);
            pnlCard.Controls.Add(label11);
            pnlCard.Controls.Add(txtModel);
            pnlCard.Controls.Add(label10);
            pnlCard.Controls.Add(label9);
            pnlCard.Controls.Add(cmbDeviceType);
            pnlCard.Controls.Add(textBox6);
            pnlCard.Controls.Add(textBox5);
            pnlCard.Controls.Add(label8);
            pnlCard.Controls.Add(label7);
            pnlCard.Controls.Add(label6);
            pnlCard.Controls.Add(cmbDepartment);
            pnlCard.Controls.Add(label5);
            pnlCard.Controls.Add(cmbSite);
            pnlCard.Controls.Add(txtOwnerCN);
            pnlCard.Controls.Add(txtBrand);
            pnlCard.Controls.Add(txtSWNo);
            pnlCard.Controls.Add(label4);
            pnlCard.Controls.Add(label2);
            pnlCard.Controls.Add(label1);
            pnlCard.Location = new Point(16, 52);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(828, 460);
            pnlCard.TabIndex = 77;
            // 
            // lblSection
            // 
            lblSection.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSection.ForeColor = Color.FromArgb(15, 23, 42);
            lblSection.Location = new Point(40, 10);
            lblSection.Name = "lblSection";
            lblSection.Size = new Size(160, 24);
            lblSection.TabIndex = 78;
            lblSection.Text = "设备信息";
            lblSection.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbStatus
            // 
            cmbStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatus.FormattingEnabled = true;
            cmbStatus.Items.AddRange(new object[] { "In Use", "Retired", "In Stock" });
            cmbStatus.Location = new Point(310, 416);
            cmbStatus.Name = "cmbStatus";
            cmbStatus.Size = new Size(230, 30);
            cmbStatus.TabIndex = 75;
            // 
            // label18
            // 
            label18.AutoSize = false;
            label18.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label18.ForeColor = Color.FromArgb(15, 23, 42);
            label18.Location = new Point(310, 388);
            label18.Name = "label18";
            label18.Size = new Size(90, 22);
            label18.TabIndex = 74;
            label18.Text = "当前状态";
            label18.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label17
            // 
            label17.AutoSize = false;
            label17.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label17.ForeColor = Color.FromArgb(15, 23, 42);
            label17.Location = new Point(40, 388);
            label17.Name = "label17";
            label17.Size = new Size(90, 22);
            label17.TabIndex = 73;
            label17.Text = "购买日期";
            label17.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dateTimePicker1
            // 
            dateTimePicker1.Location = new Point(40, 416);
            dateTimePicker1.Name = "dateTimePicker1";
            dateTimePicker1.Size = new Size(230, 30);
            dateTimePicker1.TabIndex = 72;
            // 
            // label16
            // 
            label16.AutoSize = false;
            label16.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label16.ForeColor = Color.FromArgb(15, 23, 42);
            label16.Location = new Point(580, 320);
            label16.Name = "label16";
            label16.Size = new Size(90, 22);
            label16.TabIndex = 71;
            label16.Text = "防毒软件";
            label16.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbAntivirus
            // 
            cmbAntivirus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbAntivirus.FormattingEnabled = true;
            cmbAntivirus.Items.AddRange(new object[] { "ESET", "CheckPoint" });
            cmbAntivirus.Location = new Point(580, 348);
            cmbAntivirus.Name = "cmbAntivirus";
            cmbAntivirus.Size = new Size(230, 30);
            cmbAntivirus.TabIndex = 70;
            // 
            // txtOS
            // 
            txtOS.Location = new Point(310, 348);
            txtOS.Name = "txtOS";
            txtOS.Size = new Size(230, 30);
            txtOS.TabIndex = 69;
            // 
            // label15
            // 
            label15.AutoSize = false;
            label15.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label15.ForeColor = Color.FromArgb(15, 23, 42);
            label15.Location = new Point(310, 320);
            label15.Name = "label15";
            label15.Size = new Size(90, 22);
            label15.TabIndex = 68;
            label15.Text = "操作系统";
            label15.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtHostName
            // 
            txtHostName.Location = new Point(40, 280);
            txtHostName.Name = "txtHostName";
            txtHostName.Size = new Size(230, 30);
            txtHostName.TabIndex = 67;
            // 
            // label14
            // 
            label14.AutoSize = false;
            label14.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label14.ForeColor = Color.FromArgb(15, 23, 42);
            label14.Location = new Point(40, 252);
            label14.Name = "label14";
            label14.Size = new Size(90, 22);
            label14.TabIndex = 66;
            label14.Text = "主机名";
            label14.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtDisk
            // 
            txtDisk.Location = new Point(40, 348);
            txtDisk.Name = "txtDisk";
            txtDisk.Size = new Size(230, 30);
            txtDisk.TabIndex = 65;
            // 
            // label3
            // 
            label3.AutoSize = false;
            label3.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label3.ForeColor = Color.FromArgb(15, 23, 42);
            label3.Location = new Point(40, 320);
            label3.Name = "label3";
            label3.Size = new Size(90, 22);
            label3.TabIndex = 64;
            label3.Text = "硬盘";
            label3.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtRAM
            // 
            txtRAM.Location = new Point(580, 280);
            txtRAM.Name = "txtRAM";
            txtRAM.Size = new Size(230, 30);
            txtRAM.TabIndex = 63;
            // 
            // label13
            // 
            label13.AutoSize = false;
            label13.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label13.ForeColor = Color.FromArgb(15, 23, 42);
            label13.Location = new Point(580, 252);
            label13.Name = "label13";
            label13.Size = new Size(90, 22);
            label13.TabIndex = 62;
            label13.Text = "内存";
            label13.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtCPU
            // 
            txtCPU.Location = new Point(310, 280);
            txtCPU.Name = "txtCPU";
            txtCPU.Size = new Size(230, 30);
            txtCPU.TabIndex = 61;
            // 
            // label12
            // 
            label12.AutoSize = false;
            label12.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label12.ForeColor = Color.FromArgb(15, 23, 42);
            label12.Location = new Point(310, 252);
            label12.Name = "label12";
            label12.Size = new Size(90, 22);
            label12.TabIndex = 60;
            label12.Text = "处理器";
            label12.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtHostSN
            // 
            txtHostSN.Location = new Point(580, 212);
            txtHostSN.Name = "txtHostSN";
            txtHostSN.Size = new Size(230, 30);
            txtHostSN.TabIndex = 59;
            // 
            // label11
            // 
            label11.AutoSize = false;
            label11.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label11.ForeColor = Color.FromArgb(15, 23, 42);
            label11.Location = new Point(580, 184);
            label11.Name = "label11";
            label11.Size = new Size(90, 22);
            label11.TabIndex = 58;
            label11.Text = "序列号/SN码";
            label11.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtModel
            // 
            txtModel.Location = new Point(310, 212);
            txtModel.Name = "txtModel";
            txtModel.Size = new Size(230, 30);
            txtModel.TabIndex = 57;
            // 
            // label10
            // 
            label10.AutoSize = false;
            label10.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label10.ForeColor = Color.FromArgb(15, 23, 42);
            label10.Location = new Point(310, 184);
            label10.Name = "label10";
            label10.Size = new Size(90, 22);
            label10.TabIndex = 56;
            label10.Text = "型号";
            label10.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label9
            // 
            label9.AutoSize = false;
            label9.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label9.ForeColor = Color.FromArgb(15, 23, 42);
            label9.Location = new Point(580, 116);
            label9.Name = "label9";
            label9.Size = new Size(90, 22);
            label9.TabIndex = 55;
            label9.Text = "设备类型";
            label9.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbDeviceType
            // 
            cmbDeviceType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDeviceType.FormattingEnabled = true;
            cmbDeviceType.Items.AddRange(new object[] { "Desktop", "Laptop", "Monitor", "Server" });
            cmbDeviceType.Location = new Point(580, 144);
            cmbDeviceType.Name = "cmbDeviceType";
            cmbDeviceType.Size = new Size(230, 30);
            cmbDeviceType.TabIndex = 54;
            // 
            // textBox6
            // 
            textBox6.Location = new Point(580, 76);
            textBox6.Name = "textBox6";
            textBox6.Size = new Size(230, 30);
            textBox6.TabIndex = 53;
            // 
            // textBox5
            // 
            textBox5.Location = new Point(310, 76);
            textBox5.Name = "textBox5";
            textBox5.Size = new Size(230, 30);
            textBox5.TabIndex = 52;
            // 
            // label8
            // 
            label8.AutoSize = false;
            label8.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label8.ForeColor = Color.FromArgb(15, 23, 42);
            label8.Location = new Point(580, 48);
            label8.Name = "label8";
            label8.Size = new Size(90, 22);
            label8.TabIndex = 51;
            label8.Text = "使用者英文名";
            label8.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label7
            // 
            label7.AutoSize = false;
            label7.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label7.ForeColor = Color.FromArgb(15, 23, 42);
            label7.Location = new Point(310, 48);
            label7.Name = "label7";
            label7.Size = new Size(90, 22);
            label7.TabIndex = 50;
            label7.Text = "使用者中文名";
            label7.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label6
            // 
            label6.AutoSize = false;
            label6.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label6.ForeColor = Color.FromArgb(15, 23, 42);
            label6.Location = new Point(310, 116);
            label6.Name = "label6";
            label6.Size = new Size(90, 22);
            label6.TabIndex = 49;
            label6.Text = "使用部门";
            label6.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbDepartment
            // 
            cmbDepartment.FormattingEnabled = true;
            cmbDepartment.Location = new Point(310, 144);
            cmbDepartment.Name = "cmbDepartment";
            cmbDepartment.Size = new Size(230, 30);
            cmbDepartment.TabIndex = 48;
            // 
            // label5
            // 
            label5.AutoSize = false;
            label5.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label5.ForeColor = Color.FromArgb(15, 23, 42);
            label5.Location = new Point(40, 116);
            label5.Name = "label5";
            label5.Size = new Size(90, 22);
            label5.TabIndex = 47;
            label5.Text = "厂区";
            label5.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbSite
            // 
            cmbSite.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbSite.FormattingEnabled = true;
            cmbSite.Items.AddRange(new object[] { "BGX", "TRP", "BPS" });
            cmbSite.Location = new Point(40, 144);
            cmbSite.Name = "cmbSite";
            cmbSite.Size = new Size(230, 30);
            cmbSite.TabIndex = 46;
            // 
            // button1
            // 
            button1.Location = new Point(370, 532);
            button1.Name = "button1";
            button1.Size = new Size(120, 40);
            button1.TabIndex = 45;
            button1.Text = "确认修改";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // txtOwnerCN
            // 
            txtOwnerCN.Location = new Point(580, 416);
            txtOwnerCN.Name = "txtOwnerCN";
            txtOwnerCN.Size = new Size(230, 30);
            txtOwnerCN.TabIndex = 44;
            // 
            // txtBrand
            // 
            txtBrand.Location = new Point(40, 212);
            txtBrand.Name = "txtBrand";
            txtBrand.Size = new Size(230, 30);
            txtBrand.TabIndex = 43;
            // 
            // txtSWNo
            // 
            txtSWNo.Location = new Point(40, 76);
            txtSWNo.Name = "txtSWNo";
            txtSWNo.ReadOnly = true;
            txtSWNo.Size = new Size(230, 30);
            txtSWNo.TabIndex = 42;
            // 
            // label4
            // 
            label4.AutoSize = false;
            label4.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label4.ForeColor = Color.FromArgb(15, 23, 42);
            label4.Location = new Point(580, 388);
            label4.Name = "label4";
            label4.Size = new Size(90, 22);
            label4.TabIndex = 41;
            label4.Text = "姓名";
            label4.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label2
            // 
            label2.AutoSize = false;
            label2.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Location = new Point(40, 184);
            label2.Name = "label2";
            label2.Size = new Size(90, 22);
            label2.TabIndex = 40;
            label2.Text = "品牌";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label1
            // 
            label1.AutoSize = false;
            label1.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.FromArgb(15, 23, 42);
            label1.Location = new Point(40, 48);
            label1.Name = "label1";
            label1.Size = new Size(90, 22);
            label1.TabIndex = 39;
            label1.Text = "资产编号";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // Form3
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(860, 590);
            Controls.Add(button1);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "Form3";
            Text = "编辑设备";
            ZoomScaleRect = new Rectangle(15, 15, 860, 590);
            Load += Form3_Load;
            pnlCard.ResumeLayout(false);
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
        private Label lblSection;
    }
}