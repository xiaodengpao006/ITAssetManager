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
            lblPageTitle.TabIndex = 8;
            lblPageTitle.Text = "修改密码";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(lblSection);
            pnlCard.Controls.Add(label3);
            pnlCard.Controls.Add(label2);
            pnlCard.Controls.Add(label1);
            pnlCard.Controls.Add(txtConfirmPassword);
            pnlCard.Controls.Add(txtNewPassword);
            pnlCard.Controls.Add(txtOldPassword);
            pnlCard.Location = new Point(16, 56);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(448, 300);
            pnlCard.TabIndex = 9;
            // 
            // lblSection
            // 
            lblSection.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSection.ForeColor = Color.FromArgb(15, 23, 42);
            lblSection.Location = new Point(40, 12);
            lblSection.Name = "lblSection";
            lblSection.Size = new Size(160, 24);
            lblSection.TabIndex = 10;
            lblSection.Text = "账户安全";
            lblSection.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtOldPassword
            // 
            txtOldPassword.Location = new Point(40, 84);
            txtOldPassword.Name = "txtOldPassword";
            txtOldPassword.PasswordChar = '*';
            txtOldPassword.Size = new Size(360, 32);
            txtOldPassword.TabIndex = 0;
            // 
            // txtNewPassword
            // 
            txtNewPassword.Location = new Point(40, 164);
            txtNewPassword.Name = "txtNewPassword";
            txtNewPassword.PasswordChar = '*';
            txtNewPassword.Size = new Size(360, 32);
            txtNewPassword.TabIndex = 1;
            // 
            // txtConfirmPassword
            // 
            txtConfirmPassword.Location = new Point(40, 244);
            txtConfirmPassword.Name = "txtConfirmPassword";
            txtConfirmPassword.PasswordChar = '*';
            txtConfirmPassword.Size = new Size(360, 32);
            txtConfirmPassword.TabIndex = 2;
            // 
            // btnSave
            // 
            btnSave.Location = new Point(168, 380);
            btnSave.Name = "btnSave";
            btnSave.Size = new Size(110, 40);
            btnSave.TabIndex = 3;
            btnSave.Text = "保存修改";
            btnSave.UseVisualStyleBackColor = true;
            btnSave.Click += btnSave_Click;
            // 
            // btnCancel
            // 
            btnCancel.Location = new Point(292, 380);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new Size(96, 40);
            btnCancel.TabIndex = 4;
            btnCancel.Text = "取消";
            btnCancel.UseVisualStyleBackColor = true;
            btnCancel.Click += btnCancel_Click;
            // 
            // label1
            // 
            label1.AutoSize = false;
            label1.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.FromArgb(15, 23, 42);
            label1.Location = new Point(40, 56);
            label1.Name = "label1";
            label1.Size = new Size(90, 22);
            label1.TabIndex = 5;
            label1.Text = "旧密码";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label2
            // 
            label2.AutoSize = false;
            label2.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Location = new Point(40, 136);
            label2.Name = "label2";
            label2.Size = new Size(90, 22);
            label2.TabIndex = 6;
            label2.Text = "新密码";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label3
            // 
            label3.AutoSize = false;
            label3.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label3.ForeColor = Color.FromArgb(15, 23, 42);
            label3.Location = new Point(40, 216);
            label3.Name = "label3";
            label3.Size = new Size(90, 22);
            label3.TabIndex = 7;
            label3.Text = "确认新密码";
            label3.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // FormChangePassword
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(480, 460);
            Controls.Add(btnCancel);
            Controls.Add(btnSave);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "FormChangePassword";
            Text = "修改密码";
            ZoomScaleRect = new Rectangle(15, 15, 480, 460);
            Load += FormChangePassword_Load;
            pnlCard.ResumeLayout(false);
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
        private Label lblSection;
    }
}