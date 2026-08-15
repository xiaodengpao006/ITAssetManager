namespace ITAssetManager
{
    partial class FormUserManagement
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
            dgvUsers = new DataGridView();
            txtUsername = new TextBox();
            txtPassword = new TextBox();
            txtRealName = new TextBox();
            cmbRole = new ComboBox();
            btnAddUser = new Button();
            label1 = new Label();
            label2 = new Label();
            label3 = new Label();
            label4 = new Label();
            btnResetPwd = new Button();
            btnDeleteUser = new Button();
            lblPageTitle = new Label();
            pnlCard = new Panel();
            ((System.ComponentModel.ISupportInitialize)dgvUsers).BeginInit();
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
            lblPageTitle.TabIndex = 14;
            lblPageTitle.Text = "用户管理";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dgvUsers
            // 
            dgvUsers.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            dgvUsers.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvUsers.Location = new Point(16, 52);
            dgvUsers.Name = "dgvUsers";
            dgvUsers.Size = new Size(540, 456);
            dgvUsers.TabIndex = 0;
            // 
            // pnlCard
            // 
            pnlCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(btnDeleteUser);
            pnlCard.Controls.Add(btnResetPwd);
            pnlCard.Controls.Add(btnAddUser);
            pnlCard.Controls.Add(cmbRole);
            pnlCard.Controls.Add(txtRealName);
            pnlCard.Controls.Add(txtPassword);
            pnlCard.Controls.Add(txtUsername);
            pnlCard.Controls.Add(label4);
            pnlCard.Controls.Add(label3);
            pnlCard.Controls.Add(label2);
            pnlCard.Controls.Add(label1);
            pnlCard.Location = new Point(572, 52);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(212, 476);
            pnlCard.TabIndex = 15;
            // 
            // label1
            // 
            label1.AutoSize = false;
            label1.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.FromArgb(15, 23, 42);
            label1.Location = new Point(24, 24);
            label1.Name = "label1";
            label1.Size = new Size(164, 22);
            label1.TabIndex = 8;
            label1.Text = "账号";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtUsername
            // 
            txtUsername.Location = new Point(24, 48);
            txtUsername.Name = "txtUsername";
            txtUsername.Size = new Size(164, 30);
            txtUsername.TabIndex = 1;
            // 
            // label2
            // 
            label2.AutoSize = false;
            label2.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Location = new Point(24, 90);
            label2.Name = "label2";
            label2.Size = new Size(164, 22);
            label2.TabIndex = 9;
            label2.Text = "初始密码";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtPassword
            // 
            txtPassword.Location = new Point(24, 114);
            txtPassword.Name = "txtPassword";
            txtPassword.Size = new Size(164, 30);
            txtPassword.TabIndex = 2;
            // 
            // label3
            // 
            label3.AutoSize = false;
            label3.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label3.ForeColor = Color.FromArgb(15, 23, 42);
            label3.Location = new Point(24, 156);
            label3.Name = "label3";
            label3.Size = new Size(164, 22);
            label3.TabIndex = 10;
            label3.Text = "真实姓名";
            label3.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtRealName
            // 
            txtRealName.Location = new Point(24, 180);
            txtRealName.Name = "txtRealName";
            txtRealName.Size = new Size(164, 30);
            txtRealName.TabIndex = 3;
            // 
            // label4
            // 
            label4.AutoSize = false;
            label4.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label4.ForeColor = Color.FromArgb(15, 23, 42);
            label4.Location = new Point(24, 222);
            label4.Name = "label4";
            label4.Size = new Size(164, 22);
            label4.TabIndex = 11;
            label4.Text = "角色";
            label4.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbRole
            // 
            cmbRole.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRole.FormattingEnabled = true;
            cmbRole.Location = new Point(24, 246);
            cmbRole.Name = "cmbRole";
            cmbRole.Size = new Size(164, 30);
            cmbRole.TabIndex = 4;
            // 
            // btnAddUser
            // 
            btnAddUser.Location = new Point(24, 300);
            btnAddUser.Name = "btnAddUser";
            btnAddUser.Size = new Size(164, 40);
            btnAddUser.TabIndex = 5;
            btnAddUser.Text = "新增用户";
            btnAddUser.UseVisualStyleBackColor = true;
            btnAddUser.Click += btnAddUser_Click;
            // 
            // btnResetPwd
            // 
            btnResetPwd.Location = new Point(24, 360);
            btnResetPwd.Name = "btnResetPwd";
            btnResetPwd.Size = new Size(164, 40);
            btnResetPwd.TabIndex = 12;
            btnResetPwd.Text = "重置选中用户密码";
            btnResetPwd.UseVisualStyleBackColor = true;
            btnResetPwd.Click += btnResetPwd_Click;
            // 
            // btnDeleteUser
            // 
            btnDeleteUser.Location = new Point(24, 416);
            btnDeleteUser.Name = "btnDeleteUser";
            btnDeleteUser.Size = new Size(164, 40);
            btnDeleteUser.TabIndex = 13;
            btnDeleteUser.Text = "删除选中用户";
            btnDeleteUser.UseVisualStyleBackColor = true;
            btnDeleteUser.Click += btnDeleteUser_Click;
            // 
            // FormUserManagement
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(800, 544);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Controls.Add(dgvUsers);
            Name = "FormUserManagement";
            Text = "系统用户与权限管理中心 (Admin 专属)";
            ZoomScaleRect = new Rectangle(15, 15, 800, 544);
            Load += FormUserManagement_Load;
            ((System.ComponentModel.ISupportInitialize)dgvUsers).EndInit();
            pnlCard.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private DataGridView dgvUsers;
        private TextBox txtUsername;
        private TextBox txtPassword;
        private TextBox txtRealName;
        private ComboBox cmbRole;
        private Button btnAddUser;
        private Label label1;
        private Label label2;
        private Label label3;
        private Label label4;
        private Button btnResetPwd;
        private Button btnDeleteUser;
        private Label lblPageTitle;
        private Panel pnlCard;
    }
}