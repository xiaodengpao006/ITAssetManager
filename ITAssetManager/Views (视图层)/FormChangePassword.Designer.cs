namespace ITAssetManager
{
    partial class FormChangePassword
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
            txtOldPassword = new TextBox();
            txtNewPassword = new TextBox();
            txtConfirmPassword = new TextBox();
            btnSave = new Button();
            btnCancel = new Button();
            label1 = new Label();
            label2 = new Label();
            label3 = new Label();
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
            lblPageTitle.TabIndex = 8;
            lblPageTitle.Text = "修改密码";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(tlpCard);
            pnlCard.Location = new Point(16, 82);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(448, 300);
            pnlCard.TabIndex = 9;
            // 
            // tlpCard
            // 
            tlpCard.ColumnCount = 1;
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpCard.Controls.Add(lblSection, 0, 0);
            tlpCard.Dock = DockStyle.Fill;
            tlpCard.Location = new Point(40, 40);
            tlpCard.Margin = new Padding(40, 40, 40, 20);
            tlpCard.Name = "tlpCard";
            tlpCard.RowCount = 4;
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.Size = new Size(368, 240);
            tlpCard.TabIndex = 11;
            // 
            // lblSection
            // 
            lblSection.Dock = DockStyle.Fill;
            lblSection.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSection.ForeColor = Color.FromArgb(15, 23, 42);
            lblSection.Name = "lblSection";
            lblSection.Size = new Size(368, 30);
            lblSection.TabIndex = 10;
            lblSection.Text = "账户安全";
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
            label1.TabIndex = 5;
            label1.Text = "旧密码";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtOldPassword
            // 
            txtOldPassword.Dock = DockStyle.Fill;
            txtOldPassword.Name = "txtOldPassword";
            txtOldPassword.PasswordChar = '*';
            txtOldPassword.TabIndex = 0;
            // 
            // label2
            // 
            label2.AutoSize = false;
            label2.Dock = DockStyle.Top;
            label2.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Height = 20;
            label2.Name = "label2";
            label2.TabIndex = 6;
            label2.Text = "新密码";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtNewPassword
            // 
            txtNewPassword.Dock = DockStyle.Fill;
            txtNewPassword.Name = "txtNewPassword";
            txtNewPassword.PasswordChar = '*';
            txtNewPassword.TabIndex = 1;
            // 
            // label3
            // 
            label3.AutoSize = false;
            label3.Dock = DockStyle.Top;
            label3.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label3.ForeColor = Color.FromArgb(15, 23, 42);
            label3.Height = 20;
            label3.Name = "label3";
            label3.TabIndex = 7;
            label3.Text = "确认新密码";
            label3.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtConfirmPassword
            // 
            txtConfirmPassword.Dock = DockStyle.Fill;
            txtConfirmPassword.Name = "txtConfirmPassword";
            txtConfirmPassword.PasswordChar = '*';
            txtConfirmPassword.TabIndex = 2;
            // 
            // btnSave
            // 
            btnSave.Location = new Point(168, 406);
            btnSave.Name = "btnSave";
            btnSave.Size = new Size(110, 40);
            btnSave.TabIndex = 3;
            btnSave.Text = "保存修改";
            btnSave.UseVisualStyleBackColor = true;
            btnSave.Click += btnSave_Click;
            // 
            // btnCancel
            // 
            btnCancel.Location = new Point(292, 406);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new Size(96, 40);
            btnCancel.TabIndex = 4;
            btnCancel.Text = "取消";
            btnCancel.UseVisualStyleBackColor = true;
            btnCancel.Click += btnCancel_Click;
            // 
            // 字段单元格（标签在上、输入在下，加入表格各单元）
            // 
            Panel cell_old = new Panel();
            cell_old.Dock = DockStyle.Fill;
            cell_old.Margin = new Padding(0);
            cell_old.Controls.Add(txtOldPassword);
            cell_old.Controls.Add(label1);
            tlpCard.Controls.Add(cell_old, 0, 1);

            Panel cell_new = new Panel();
            cell_new.Dock = DockStyle.Fill;
            cell_new.Margin = new Padding(0);
            cell_new.Controls.Add(txtNewPassword);
            cell_new.Controls.Add(label2);
            tlpCard.Controls.Add(cell_new, 0, 2);

            Panel cell_confirm = new Panel();
            cell_confirm.Dock = DockStyle.Fill;
            cell_confirm.Margin = new Padding(0);
            cell_confirm.Controls.Add(txtConfirmPassword);
            cell_confirm.Controls.Add(label3);
            tlpCard.Controls.Add(cell_confirm, 0, 3);
            // 
            // FormChangePassword
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(480, 486);
            Controls.Add(btnCancel);
            Controls.Add(btnSave);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "FormChangePassword";
            Text = "修改密码";
            ZoomScaleRect = new Rectangle(15, 15, 480, 486);
            Load += FormChangePassword_Load;
            pnlCard.ResumeLayout(false);
            tlpCard.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private TextBox txtOldPassword;
        private TextBox txtNewPassword;
        private TextBox txtConfirmPassword;
        private Button btnSave;
        private Button btnCancel;
        private Label label1;
        private Label label2;
        private Label label3;
        private Label lblPageTitle;
        private Panel pnlCard;
        private TableLayoutPanel tlpCard;
        private Label lblSection;
    }
}