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
            label1 = new Label();
            label2 = new Label();
            label4 = new Label();
            txtSWNo = new TextBox();
            textBox2 = new TextBox();
            txtOwnerCN = new TextBox();
            button1 = new Button();
            cmbSite = new ComboBox();
            label5 = new Label();
            comboBox2 = new ComboBox();
            label6 = new Label();
            label7 = new Label();
            label8 = new Label();
            textBox5 = new TextBox();
            textBox6 = new TextBox();
            cmbDeviceType = new ComboBox();
            label9 = new Label();
            textBox7 = new TextBox();
            label10 = new Label();
            txtHostSN = new TextBox();
            label11 = new Label();
            txtCPU = new TextBox();
            label12 = new Label();
            txtRAM = new TextBox();
            label13 = new Label();
            txtDisk = new TextBox();
            label3 = new Label();
            textBox11 = new TextBox();
            label14 = new Label();
            txtOS = new TextBox();
            label15 = new Label();
            label16 = new Label();
            comboBox4 = new ComboBox();
            dateTimePicker1 = new DateTimePicker();
            label17 = new Label();
            label18 = new Label();
            cmbStatus = new ComboBox();
            SuspendLayout();
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(79, 103);
            label1.Name = "label1";
            label1.Size = new Size(59, 17);
            label1.TabIndex = 0;
            label1.Text = "资产编号:";
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(318, 155);
            label2.Name = "label2";
            label2.Size = new Size(35, 17);
            label2.TabIndex = 1;
            label2.Text = "品牌:";
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Location = new Point(521, 314);
            label4.Name = "label4";
            label4.Size = new Size(71, 17);
            label4.TabIndex = 3;
            label4.Text = "责任人姓名:";
            // 
            // txtSWNo
            // 
            txtSWNo.Location = new Point(144, 100);
            txtSWNo.Name = "txtSWNo";
            txtSWNo.Size = new Size(123, 23);
            txtSWNo.TabIndex = 4;
            txtSWNo.TextChanged += textBox1_TextChanged;
            // 
            // textBox2
            // 
            textBox2.Location = new Point(359, 152);
            textBox2.Name = "textBox2";
            textBox2.Size = new Size(121, 23);
            textBox2.TabIndex = 5;
            // 
            // txtOwnerCN
            // 
            txtOwnerCN.Location = new Point(598, 311);
            txtOwnerCN.Name = "txtOwnerCN";
            txtOwnerCN.Size = new Size(100, 23);
            txtOwnerCN.TabIndex = 7;
            // 
            // button1
            // 
            button1.Location = new Point(359, 369);
            button1.Name = "button1";
            button1.Size = new Size(75, 23);
            button1.TabIndex = 8;
            button1.Text = "确认保存";
            button1.UseVisualStyleBackColor = true;
            button1.Click += button1_Click;
            // 
            // cmbSite
            // 
            cmbSite.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbSite.FormattingEnabled = true;
            cmbSite.Items.AddRange(new object[] { "BGX", "TRP", "BPS" });
            cmbSite.Location = new Point(359, 99);
            cmbSite.Name = "cmbSite";
            cmbSite.Size = new Size(121, 25);
            cmbSite.TabIndex = 9;
            // 
            // label5
            // 
            label5.AutoSize = true;
            label5.Location = new Point(318, 102);
            label5.Name = "label5";
            label5.Size = new Size(35, 17);
            label5.TabIndex = 10;
            label5.Text = "厂区:";
            // 
            // comboBox2
            // 
            comboBox2.FormattingEnabled = true;
            comboBox2.Location = new Point(598, 100);
            comboBox2.Name = "comboBox2";
            comboBox2.Size = new Size(121, 25);
            comboBox2.TabIndex = 11;
            // 
            // label6
            // 
            label6.AutoSize = true;
            label6.Location = new Point(533, 103);
            label6.Name = "label6";
            label6.Size = new Size(59, 17);
            label6.TabIndex = 12;
            label6.Text = "使用部门:";
            label6.Click += label6_Click;
            // 
            // label7
            // 
            label7.AutoSize = true;
            label7.Location = new Point(76, 53);
            label7.Name = "label7";
            label7.Size = new Size(83, 17);
            label7.TabIndex = 13;
            label7.Text = "使用者中文名:";
            label7.Click += label7_Click;
            // 
            // label8
            // 
            label8.AutoSize = true;
            label8.Location = new Point(291, 53);
            label8.Name = "label8";
            label8.Size = new Size(83, 17);
            label8.TabIndex = 14;
            label8.Text = "使用者英文名:";
            // 
            // textBox5
            // 
            textBox5.Location = new Point(165, 50);
            textBox5.Name = "textBox5";
            textBox5.Size = new Size(100, 23);
            textBox5.TabIndex = 15;
            textBox5.TextChanged += textBox5_TextChanged;
            // 
            // textBox6
            // 
            textBox6.Location = new Point(380, 50);
            textBox6.Name = "textBox6";
            textBox6.Size = new Size(100, 23);
            textBox6.TabIndex = 16;
            // 
            // cmbDeviceType
            // 
            cmbDeviceType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDeviceType.FormattingEnabled = true;
            cmbDeviceType.Items.AddRange(new object[] { "Desktop", "Laptop", "Monitor", "Server" });
            cmbDeviceType.Location = new Point(146, 153);
            cmbDeviceType.Name = "cmbDeviceType";
            cmbDeviceType.Size = new Size(121, 25);
            cmbDeviceType.TabIndex = 17;
            // 
            // label9
            // 
            label9.AutoSize = true;
            label9.Location = new Point(81, 156);
            label9.Name = "label9";
            label9.Size = new Size(59, 17);
            label9.TabIndex = 18;
            label9.Text = "设备类型:";
            label9.Click += label9_Click;
            // 
            // textBox7
            // 
            textBox7.Location = new Point(598, 156);
            textBox7.Name = "textBox7";
            textBox7.Size = new Size(121, 23);
            textBox7.TabIndex = 20;
            // 
            // label10
            // 
            label10.AutoSize = true;
            label10.Location = new Point(557, 159);
            label10.Name = "label10";
            label10.Size = new Size(35, 17);
            label10.TabIndex = 19;
            label10.Text = "型号:";
            label10.Click += label10_Click;
            // 
            // txtHostSN
            // 
            txtHostSN.Location = new Point(598, 53);
            txtHostSN.Name = "txtHostSN";
            txtHostSN.Size = new Size(121, 23);
            txtHostSN.TabIndex = 22;
            // 
            // label11
            // 
            label11.AutoSize = true;
            label11.Location = new Point(511, 56);
            label11.Name = "label11";
            label11.Size = new Size(81, 17);
            label11.TabIndex = 21;
            label11.Text = "序列号/SN码:";
            // 
            // txtCPU
            // 
            txtCPU.Location = new Point(144, 199);
            txtCPU.Name = "txtCPU";
            txtCPU.Size = new Size(121, 23);
            txtCPU.TabIndex = 24;
            // 
            // label12
            // 
            label12.AutoSize = true;
            label12.Location = new Point(91, 202);
            label12.Name = "label12";
            label12.Size = new Size(47, 17);
            label12.TabIndex = 23;
            label12.Text = "处理器:";
            // 
            // txtRAM
            // 
            txtRAM.Location = new Point(359, 202);
            txtRAM.Name = "txtRAM";
            txtRAM.Size = new Size(121, 23);
            txtRAM.TabIndex = 26;
            // 
            // label13
            // 
            label13.AutoSize = true;
            label13.Location = new Point(318, 205);
            label13.Name = "label13";
            label13.Size = new Size(35, 17);
            label13.TabIndex = 25;
            label13.Text = "内存:";
            // 
            // txtDisk
            // 
            txtDisk.Location = new Point(598, 205);
            txtDisk.Name = "txtDisk";
            txtDisk.Size = new Size(121, 23);
            txtDisk.TabIndex = 28;
            txtDisk.TextChanged += textBox3_TextChanged;
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(557, 208);
            label3.Name = "label3";
            label3.Size = new Size(35, 17);
            label3.TabIndex = 27;
            label3.Text = "硬盘:";
            // 
            // textBox11
            // 
            textBox11.Location = new Point(144, 253);
            textBox11.Name = "textBox11";
            textBox11.Size = new Size(121, 23);
            textBox11.TabIndex = 30;
            // 
            // label14
            // 
            label14.AutoSize = true;
            label14.Location = new Point(91, 256);
            label14.Name = "label14";
            label14.Size = new Size(47, 17);
            label14.TabIndex = 29;
            label14.Text = "主机名:";
            // 
            // txtOS
            // 
            txtOS.Location = new Point(359, 253);
            txtOS.Name = "txtOS";
            txtOS.Size = new Size(121, 23);
            txtOS.TabIndex = 32;
            txtOS.TextChanged += textBox12_TextChanged;
            // 
            // label15
            // 
            label15.AutoSize = true;
            label15.Location = new Point(294, 256);
            label15.Name = "label15";
            label15.Size = new Size(59, 17);
            label15.TabIndex = 31;
            label15.Text = "操作系统:";
            // 
            // label16
            // 
            label16.AutoSize = true;
            label16.Location = new Point(533, 259);
            label16.Name = "label16";
            label16.Size = new Size(59, 17);
            label16.TabIndex = 34;
            label16.Text = "防毒软件:";
            // 
            // comboBox4
            // 
            comboBox4.DropDownStyle = ComboBoxStyle.DropDownList;
            comboBox4.FormattingEnabled = true;
            comboBox4.Items.AddRange(new object[] { "ESET", "CheckPoint" });
            comboBox4.Location = new Point(598, 256);
            comboBox4.Name = "comboBox4";
            comboBox4.Size = new Size(121, 25);
            comboBox4.TabIndex = 33;
            // 
            // dateTimePicker1
            // 
            dateTimePicker1.Location = new Point(146, 306);
            dateTimePicker1.Name = "dateTimePicker1";
            dateTimePicker1.Size = new Size(130, 23);
            dateTimePicker1.TabIndex = 35;
            dateTimePicker1.ValueChanged += dateTimePicker1_ValueChanged;
            // 
            // label17
            // 
            label17.AutoSize = true;
            label17.Location = new Point(81, 311);
            label17.Name = "label17";
            label17.Size = new Size(59, 17);
            label17.TabIndex = 36;
            label17.Text = "购买日期:";
            // 
            // label18
            // 
            label18.AutoSize = true;
            label18.Location = new Point(294, 311);
            label18.Name = "label18";
            label18.Size = new Size(59, 17);
            label18.TabIndex = 37;
            label18.Text = "当前状态:";
            // 
            // cmbStatus
            // 
            cmbStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatus.FormattingEnabled = true;
            cmbStatus.Items.AddRange(new object[] { "In Use", "Retired", "In Stock" });
            cmbStatus.Location = new Point(359, 308);
            cmbStatus.Name = "cmbStatus";
            cmbStatus.Size = new Size(121, 25);
            cmbStatus.TabIndex = 38;
            // 
            // Form2
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(cmbStatus);
            Controls.Add(label18);
            Controls.Add(label17);
            Controls.Add(dateTimePicker1);
            Controls.Add(label16);
            Controls.Add(comboBox4);
            Controls.Add(txtOS);
            Controls.Add(label15);
            Controls.Add(textBox11);
            Controls.Add(label14);
            Controls.Add(txtDisk);
            Controls.Add(label3);
            Controls.Add(txtRAM);
            Controls.Add(label13);
            Controls.Add(txtCPU);
            Controls.Add(label12);
            Controls.Add(txtHostSN);
            Controls.Add(label11);
            Controls.Add(textBox7);
            Controls.Add(label10);
            Controls.Add(label9);
            Controls.Add(cmbDeviceType);
            Controls.Add(textBox6);
            Controls.Add(textBox5);
            Controls.Add(label8);
            Controls.Add(label7);
            Controls.Add(label6);
            Controls.Add(comboBox2);
            Controls.Add(label5);
            Controls.Add(cmbSite);
            Controls.Add(button1);
            Controls.Add(txtOwnerCN);
            Controls.Add(textBox2);
            Controls.Add(txtSWNo);
            Controls.Add(label4);
            Controls.Add(label2);
            Controls.Add(label1);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Name = "Form2";
            Text = "添加设备";
            Load += Form2_Load;
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label label1;
        private Label label2;
        private Label label4;
        private TextBox txtSWNo;
        private TextBox textBox2;
        private TextBox txtOwnerCN;
        private Button button1;
        private ComboBox cmbSite;
        private Label label5;
        private ComboBox comboBox2;
        private Label label6;
        private Label label7;
        private Label label8;
        private TextBox textBox5;
        private TextBox textBox6;
        private ComboBox cmbDeviceType;
        private Label label9;
        private TextBox textBox7;
        private Label label10;
        private TextBox txtHostSN;
        private Label label11;
        private TextBox txtCPU;
        private Label label12;
        private TextBox txtRAM;
        private Label label13;
        private TextBox txtDisk;
        private Label label3;
        private TextBox textBox11;
        private Label label14;
        private TextBox txtOS;
        private Label label15;
        private Label label16;
        private ComboBox comboBox4;
        private DateTimePicker dateTimePicker1;
        private Label label17;
        private Label label18;
        private ComboBox cmbStatus;
    }
}