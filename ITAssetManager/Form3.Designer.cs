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
            SuspendLayout();
            // 
            // cmbStatus
            // 
            cmbStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatus.FormattingEnabled = true;
            cmbStatus.Items.AddRange(new object[] { "In Use", "Retired", "In Stock" });
            cmbStatus.Location = new Point(362, 312);
            cmbStatus.Name = "cmbStatus";
            cmbStatus.Size = new Size(121, 25);
            cmbStatus.TabIndex = 75;
            // 
            // label18
            // 
            label18.AutoSize = true;
            label18.Location = new Point(297, 315);
            label18.Name = "label18";
            label18.Size = new Size(59, 17);
            label18.TabIndex = 74;
            label18.Text = "当前状态:";
            // 
            // label17
            // 
            label17.AutoSize = true;
            label17.Location = new Point(84, 315);
            label17.Name = "label17";
            label17.Size = new Size(59, 17);
            label17.TabIndex = 73;
            label17.Text = "购买日期:";
            // 
            // dateTimePicker1
            // 
            dateTimePicker1.Location = new Point(149, 310);
            dateTimePicker1.Name = "dateTimePicker1";
            dateTimePicker1.Size = new Size(130, 23);
            dateTimePicker1.TabIndex = 72;
            // 
            // label16
            // 
            label16.AutoSize = true;
            label16.Location = new Point(536, 263);
            label16.Name = "label16";
            label16.Size = new Size(59, 17);
            label16.TabIndex = 71;
            label16.Text = "防毒软件:";
            // 
            // cmbAntivirus
            // 
            cmbAntivirus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbAntivirus.FormattingEnabled = true;
            cmbAntivirus.Items.AddRange(new object[] { "ESET", "CheckPoint" });
            cmbAntivirus.Location = new Point(601, 260);
            cmbAntivirus.Name = "cmbAntivirus";
            cmbAntivirus.Size = new Size(121, 25);
            cmbAntivirus.TabIndex = 70;
            // 
            // txtOS
            // 
            txtOS.Location = new Point(362, 257);
            txtOS.Name = "txtOS";
            txtOS.Size = new Size(121, 23);
            txtOS.TabIndex = 69;
            // 
            // label15
            // 
            label15.AutoSize = true;
            label15.Location = new Point(297, 260);
            label15.Name = "label15";
            label15.Size = new Size(59, 17);
            label15.TabIndex = 68;
            label15.Text = "操作系统:";
            // 
            // txtHostName
            // 
            txtHostName.Location = new Point(147, 257);
            txtHostName.Name = "txtHostName";
            txtHostName.Size = new Size(121, 23);
            txtHostName.TabIndex = 67;
            // 
            // label14
            // 
            label14.AutoSize = true;
            label14.Location = new Point(94, 260);
            label14.Name = "label14";
            label14.Size = new Size(47, 17);
            label14.TabIndex = 66;
            label14.Text = "主机名:";
            // 
            // txtDisk
            // 
            txtDisk.Location = new Point(601, 209);
            txtDisk.Name = "txtDisk";
            txtDisk.Size = new Size(121, 23);
            txtDisk.TabIndex = 65;
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(560, 212);
            label3.Name = "label3";
            label3.Size = new Size(35, 17);
            label3.TabIndex = 64;
            label3.Text = "硬盘:";
            // 
            // txtRAM
            // 
            txtRAM.Location = new Point(362, 206);
            txtRAM.Name = "txtRAM";
            txtRAM.Size = new Size(121, 23);
            txtRAM.TabIndex = 63;
            // 
            // label13
            // 
            label13.AutoSize = true;
            label13.Location = new Point(321, 209);
            label13.Name = "label13";
            label13.Size = new Size(35, 17);
            label13.TabIndex = 62;
            label13.Text = "内存:";
            // 
            // txtCPU
            // 
            txtCPU.Location = new Point(147, 203);
            txtCPU.Name = "txtCPU";
            txtCPU.Size = new Size(121, 23);
            txtCPU.TabIndex = 61;
            // 
            // label12
            // 
            label12.AutoSize = true;
            label12.Location = new Point(94, 206);
            label12.Name = "label12";
            label12.Size = new Size(47, 17);
            label12.TabIndex = 60;
            label12.Text = "处理器:";
            // 
            // txtHostSN
            // 
            txtHostSN.Location = new Point(601, 57);
            txtHostSN.Name = "txtHostSN";
            txtHostSN.Size = new Size(121, 23);
            txtHostSN.TabIndex = 59;
            // 
            // label11
            // 
            label11.AutoSize = true;
            label11.Location = new Point(514, 60);
            label11.Name = "label11";
            label11.Size = new Size(81, 17);
            label11.TabIndex = 58;
            label11.Text = "序列号/SN码:";
            // 
            // txtModel
            // 
            txtModel.Location = new Point(601, 160);
            txtModel.Name = "txtModel";
            txtModel.Size = new Size(121, 23);
            txtModel.TabIndex = 57;
            // 
            // label10
            // 
            label10.AutoSize = true;
            label10.Location = new Point(560, 163);
            label10.Name = "label10";
            label10.Size = new Size(35, 17);
            label10.TabIndex = 56;
            label10.Text = "型号:";
            // 
            // label9
            // 
            label9.AutoSize = true;
            label9.Location = new Point(84, 160);
            label9.Name = "label9";
            label9.Size = new Size(59, 17);
            label9.TabIndex = 55;
            label9.Text = "设备类型:";
            // 
            // cmbDeviceType
            // 
            cmbDeviceType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDeviceType.FormattingEnabled = true;
            cmbDeviceType.Items.AddRange(new object[] { "Desktop", "Laptop", "Monitor", "Server" });
            cmbDeviceType.Location = new Point(149, 157);
            cmbDeviceType.Name = "cmbDeviceType";
            cmbDeviceType.Size = new Size(121, 25);
            cmbDeviceType.TabIndex = 54;
            // 
            // textBox6
            // 
            textBox6.Location = new Point(383, 54);
            textBox6.Name = "textBox6";
            textBox6.Size = new Size(100, 23);
            textBox6.TabIndex = 53;
            // 
            // textBox5
            // 
            textBox5.Location = new Point(168, 54);
            textBox5.Name = "textBox5";
            textBox5.Size = new Size(100, 23);
            textBox5.TabIndex = 52;
            // 
            // label8
            // 
            label8.AutoSize = true;
            label8.Location = new Point(294, 57);
            label8.Name = "label8";
            label8.Size = new Size(83, 17);
            label8.TabIndex = 51;
            label8.Text = "使用者英文名:";
            // 
            // label7
            // 
            label7.AutoSize = true;
            label7.Location = new Point(79, 57);
            label7.Name = "label7";
            label7.Size = new Size(83, 17);
            label7.TabIndex = 50;
            label7.Text = "使用者中文名:";
            // 
            // label6
            // 
            label6.AutoSize = true;
            label6.Location = new Point(536, 107);
            label6.Name = "label6";
            label6.Size = new Size(59, 17);
            label6.TabIndex = 49;
            label6.Text = "使用部门:";
            // 
            // cmbDepartment
            // 
            cmbDepartment.FormattingEnabled = true;
            cmbDepartment.Location = new Point(601, 104);
            cmbDepartment.Name = "cmbDepartment";
            cmbDepartment.Size = new Size(121, 25);
            cmbDepartment.TabIndex = 48;
            // 
            // label5
            // 
            label5.AutoSize = true;
            label5.Location = new Point(321, 106);
            label5.Name = "label5";
            label5.Size = new Size(35, 17);
            label5.TabIndex = 47;
            label5.Text = "厂区:";
            // 
            // cmbSite
            // 
            cmbSite.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbSite.FormattingEnabled = true;
            cmbSite.Items.AddRange(new object[] { "BGX", "TRP", "BPS" });
            cmbSite.Location = new Point(362, 103);
            cmbSite.Name = "cmbSite";
            cmbSite.Size = new Size(121, 25);
            cmbSite.TabIndex = 46;
            // 
            // button1
            // 
            button1.Location = new Point(362, 373);
            button1.Name = "button1";
            button1.Size = new Size(75, 23);
            button1.TabIndex = 45;
            button1.Text = "确认修改";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // txtOwnerCN
            // 
            txtOwnerCN.Location = new Point(601, 315);
            txtOwnerCN.Name = "txtOwnerCN";
            txtOwnerCN.Size = new Size(100, 23);
            txtOwnerCN.TabIndex = 44;
            // 
            // txtBrand
            // 
            txtBrand.Location = new Point(362, 156);
            txtBrand.Name = "txtBrand";
            txtBrand.Size = new Size(121, 23);
            txtBrand.TabIndex = 43;
            // 
            // txtSWNo
            // 
            txtSWNo.Location = new Point(147, 104);
            txtSWNo.Name = "txtSWNo";
            txtSWNo.ReadOnly = true;
            txtSWNo.Size = new Size(123, 23);
            txtSWNo.TabIndex = 42;
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Location = new Point(524, 318);
            label4.Name = "label4";
            label4.Size = new Size(71, 17);
            label4.TabIndex = 41;
            label4.Text = "责任人姓名:";
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(321, 159);
            label2.Name = "label2";
            label2.Size = new Size(35, 17);
            label2.TabIndex = 40;
            label2.Text = "品牌:";
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(82, 107);
            label1.Name = "label1";
            label1.Size = new Size(59, 17);
            label1.TabIndex = 39;
            label1.Text = "资产编号:";
            // 
            // Form3
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(cmbStatus);
            Controls.Add(label18);
            Controls.Add(label17);
            Controls.Add(dateTimePicker1);
            Controls.Add(label16);
            Controls.Add(cmbAntivirus);
            Controls.Add(txtOS);
            Controls.Add(label15);
            Controls.Add(txtHostName);
            Controls.Add(label14);
            Controls.Add(txtDisk);
            Controls.Add(label3);
            Controls.Add(txtRAM);
            Controls.Add(label13);
            Controls.Add(txtCPU);
            Controls.Add(label12);
            Controls.Add(txtHostSN);
            Controls.Add(label11);
            Controls.Add(txtModel);
            Controls.Add(label10);
            Controls.Add(label9);
            Controls.Add(cmbDeviceType);
            Controls.Add(textBox6);
            Controls.Add(textBox5);
            Controls.Add(label8);
            Controls.Add(label7);
            Controls.Add(label6);
            Controls.Add(cmbDepartment);
            Controls.Add(label5);
            Controls.Add(cmbSite);
            Controls.Add(button1);
            Controls.Add(txtOwnerCN);
            Controls.Add(txtBrand);
            Controls.Add(txtSWNo);
            Controls.Add(label4);
            Controls.Add(label2);
            Controls.Add(label1);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Name = "Form3";
            Text = "编辑设备信息";
            Load += Form3_Load;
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
    }
}