namespace ITAssetManager
{
    partial class FormLogin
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
            pnlBrand = new Panel();
            lblLogo = new Label();
            lblTitle = new Label();
            lblSubtitle = new Label();
            lblCopyright = new Label();
            lblWelcome = new Label();
            lblWelcomeSub = new Label();
            lblAccount = new Label();
            txtUsername = new TextBox();
            lblPwd = new Label();
            txtPassword = new TextBox();
            btnLogin = new Button();
            btnCancel = new Button();
            pnlBrand.SuspendLayout();
            SuspendLayout();
            // 
            // pnlBrand
            // 
            pnlBrand.BackColor = Color.FromArgb(79, 70, 229);
            pnlBrand.Controls.Add(lblCopyright);
            pnlBrand.Controls.Add(lblSubtitle);
            pnlBrand.Controls.Add(lblTitle);
            pnlBrand.Controls.Add(lblLogo);
            pnlBrand.Location = new Point(0, 0);
            pnlBrand.Name = "pnlBrand";
            pnlBrand.Size = new Size(520, 600);
            pnlBrand.TabIndex = 0;
            // 
            // lblLogo
            // 
            lblLogo.AutoSize = false;
            lblLogo.Font = new Font("Segoe UI Emoji", 60F, FontStyle.Regular, GraphicsUnit.Point, 0);
            lblLogo.ForeColor = Color.White;
            lblLogo.Location = new Point(190, 130);
            lblLogo.Name = "lblLogo";
            lblLogo.Size = new Size(140, 110);
            lblLogo.TabIndex = 0;
            lblLogo.Text = "💻";
            lblLogo.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lblTitle
            // 
            lblTitle.AutoSize = true;
            lblTitle.Font = new Font("Microsoft YaHei UI", 24F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblTitle.ForeColor = Color.White;
            lblTitle.Location = new Point(110, 280);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new Size(300, 42);
            lblTitle.TabIndex = 1;
            lblTitle.Text = "BGX IT 资产管理系统";
            // 
            // lblSubtitle
            // 
            lblSubtitle.AutoSize = true;
            lblSubtitle.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblSubtitle.ForeColor = Color.FromArgb(226, 232, 240);
            lblSubtitle.Location = new Point(150, 335);
            lblSubtitle.Name = "lblSubtitle";
            lblSubtitle.Size = new Size(224, 21);
            lblSubtitle.TabIndex = 2;
            lblSubtitle.Text = "企业 IT 资产智能管理平台";
            // 
            // lblCopyright
            // 
            lblCopyright.AutoSize = false;
            lblCopyright.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblCopyright.ForeColor = Color.FromArgb(165, 180, 252);
            lblCopyright.Location = new Point(0, 552);
            lblCopyright.Name = "lblCopyright";
            lblCopyright.Size = new Size(520, 24);
            lblCopyright.TabIndex = 3;
            lblCopyright.Text = "© 2026 BGX IT 资产管理平台";
            lblCopyright.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lblWelcome
            // 
            lblWelcome.AutoSize = true;
            lblWelcome.Font = new Font("Microsoft YaHei UI", 22F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblWelcome.ForeColor = Color.FromArgb(15, 23, 42);
            lblWelcome.Location = new Point(590, 120);
            lblWelcome.Name = "lblWelcome";
            lblWelcome.Size = new Size(132, 40);
            lblWelcome.TabIndex = 4;
            lblWelcome.Text = "欢迎登录";
            // 
            // lblWelcomeSub
            // 
            lblWelcomeSub.AutoSize = true;
            lblWelcomeSub.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblWelcomeSub.ForeColor = Color.FromArgb(100, 116, 139);
            lblWelcomeSub.Location = new Point(590, 172);
            lblWelcomeSub.Name = "lblWelcomeSub";
            lblWelcomeSub.Size = new Size(264, 20);
            lblWelcomeSub.TabIndex = 5;
            lblWelcomeSub.Text = "请输入账号和密码，开始您的资产管理工作";
            // 
            // lblAccount
            // 
            lblAccount.AutoSize = true;
            lblAccount.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblAccount.ForeColor = Color.FromArgb(15, 23, 42);
            lblAccount.Location = new Point(590, 230);
            lblAccount.Name = "lblAccount";
            lblAccount.Size = new Size(60, 20);
            lblAccount.TabIndex = 6;
            lblAccount.Text = "👤 账号";
            // 
            // txtUsername
            // 
            txtUsername.BorderStyle = BorderStyle.FixedSingle;
            txtUsername.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular, GraphicsUnit.Point, 134);
            txtUsername.Location = new Point(590, 258);
            txtUsername.Name = "txtUsername";
            txtUsername.Size = new Size(340, 27);
            txtUsername.TabIndex = 7;
            // 
            // lblPwd
            // 
            lblPwd.AutoSize = true;
            lblPwd.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPwd.ForeColor = Color.FromArgb(15, 23, 42);
            lblPwd.Location = new Point(590, 322);
            lblPwd.Name = "lblPwd";
            lblPwd.Size = new Size(60, 20);
            lblPwd.TabIndex = 8;
            lblPwd.Text = "🔒 密码";
            // 
            // txtPassword
            // 
            txtPassword.BorderStyle = BorderStyle.FixedSingle;
            txtPassword.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular, GraphicsUnit.Point, 134);
            txtPassword.Location = new Point(590, 350);
            txtPassword.Name = "txtPassword";
            txtPassword.PasswordChar = '*';
            txtPassword.Size = new Size(340, 27);
            txtPassword.TabIndex = 9;
            // 
            // btnLogin
            // 
            btnLogin.BackColor = Color.FromArgb(79, 70, 229);
            btnLogin.FlatStyle = FlatStyle.Flat;
            btnLogin.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            btnLogin.ForeColor = Color.White;
            btnLogin.Location = new Point(590, 420);
            btnLogin.Name = "btnLogin";
            btnLogin.Size = new Size(340, 44);
            btnLogin.TabIndex = 10;
            btnLogin.Text = "🔐 登录";
            btnLogin.UseVisualStyleBackColor = false;
            btnLogin.Click += btnLogin_Click;
            // 
            // btnCancel
            // 
            btnCancel.BackColor = Color.White;
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(226, 232, 240);
            btnCancel.FlatStyle = FlatStyle.Flat;
            btnCancel.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            btnCancel.ForeColor = Color.FromArgb(15, 23, 42);
            btnCancel.Location = new Point(590, 478);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new Size(340, 42);
            btnCancel.TabIndex = 11;
            btnCancel.Text = "取 消";
            btnCancel.UseVisualStyleBackColor = false;
            btnCancel.Click += btnCancel_Click;
            // 
            // FormLogin
            // 
            AcceptButton = btnLogin;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(248, 250, 252);
            CancelButton = btnCancel;
            ClientSize = new Size(960, 600);
            Controls.Add(btnCancel);
            Controls.Add(btnLogin);
            Controls.Add(txtPassword);
            Controls.Add(lblPwd);
            Controls.Add(txtUsername);
            Controls.Add(lblAccount);
            Controls.Add(lblWelcomeSub);
            Controls.Add(lblWelcome);
            Controls.Add(pnlBrand);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FormLogin";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "BGX IT 资产管理系统 - 系统登录";
            pnlBrand.ResumeLayout(false);
            pnlBrand.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Panel pnlBrand;
        private Label lblLogo;
        private Label lblTitle;
        private Label lblSubtitle;
        private Label lblCopyright;
        private Label lblWelcome;
        private Label lblWelcomeSub;
        private Label lblAccount;
        private TextBox txtUsername;
        private Label lblPwd;
        private TextBox txtPassword;
        private Button btnLogin;
        private Button btnCancel;
    }
}
