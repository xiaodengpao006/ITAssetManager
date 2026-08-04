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
            ((System.ComponentModel.ISupportInitialize)dgvUsers).BeginInit();
            SuspendLayout();
            // 
            // dgvUsers
            // 
            dgvUsers.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvUsers.Location = new Point(0, 0);
            dgvUsers.Name = "dgvUsers";
            dgvUsers.Size = new Size(666, 449);
            dgvUsers.TabIndex = 0;
            // 
            // txtUsername
            // 
            txtUsername.Location = new Point(683, 67);
            txtUsername.Name = "txtUsername";
            txtUsername.Size = new Size(100, 23);
            txtUsername.TabIndex = 1;
            // 
            // txtPassword
            // 
            txtPassword.Location = new Point(683, 128);
            txtPassword.Name = "txtPassword";
            txtPassword.Size = new Size(100, 23);
            txtPassword.TabIndex = 2;
            // 
            // txtRealName
            // 
            txtRealName.Location = new Point(683, 192);
            txtRealName.Name = "txtRealName";
            txtRealName.Size = new Size(100, 23);
            txtRealName.TabIndex = 3;
            // 
            // cmbRole
            // 
            cmbRole.FormattingEnabled = true;
            cmbRole.Location = new Point(683, 256);
            cmbRole.Name = "cmbRole";
            cmbRole.Size = new Size(100, 25);
            cmbRole.TabIndex = 4;
            // 
            // btnAddUser
            // 
            btnAddUser.Location = new Point(713, 297);
            btnAddUser.Name = "btnAddUser";
            btnAddUser.Size = new Size(75, 23);
            btnAddUser.TabIndex = 5;
            btnAddUser.Text = "新增用户";
            btnAddUser.UseVisualStyleBackColor = true;
            btnAddUser.Click += btnAddUser_Click;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(683, 47);
            label1.Name = "label1";
            label1.Size = new Size(32, 17);
            label1.TabIndex = 8;
            label1.Text = "账号";
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(683, 108);
            label2.Name = "label2";
            label2.Size = new Size(56, 17);
            label2.TabIndex = 9;
            label2.Text = "初始密码";
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(683, 172);
            label3.Name = "label3";
            label3.Size = new Size(56, 17);
            label3.TabIndex = 10;
            label3.Text = "真实姓名";
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Location = new Point(683, 236);
            label4.Name = "label4";
            label4.Size = new Size(68, 17);
            label4.TabIndex = 11;
            label4.Text = "角色下拉框";
            // 
            // btnResetPwd
            // 
            btnResetPwd.Location = new Point(672, 365);
            btnResetPwd.Name = "btnResetPwd";
            btnResetPwd.Size = new Size(116, 35);
            btnResetPwd.TabIndex = 12;
            btnResetPwd.Text = "重置选中用户密码";
            btnResetPwd.UseVisualStyleBackColor = true;
            btnResetPwd.Click += btnResetPwd_Click;
            // 
            // btnDeleteUser
            // 
            btnDeleteUser.Location = new Point(672, 406);
            btnDeleteUser.Name = "btnDeleteUser";
            btnDeleteUser.Size = new Size(116, 32);
            btnDeleteUser.TabIndex = 13;
            btnDeleteUser.Text = "删除选中用户";
            btnDeleteUser.UseVisualStyleBackColor = true;
            btnDeleteUser.Click += btnDeleteUser_Click;
            // 
            // FormUserManagement
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(800, 450);
            Controls.Add(btnDeleteUser);
            Controls.Add(btnResetPwd);
            Controls.Add(label4);
            Controls.Add(label3);
            Controls.Add(label2);
            Controls.Add(label1);
            Controls.Add(btnAddUser);
            Controls.Add(cmbRole);
            Controls.Add(txtRealName);
            Controls.Add(txtPassword);
            Controls.Add(txtUsername);
            Controls.Add(dgvUsers);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Name = "FormUserManagement";
            Text = "FormUserManagement";
            Load += FormUserManagement_Load;
            ((System.ComponentModel.ISupportInitialize)dgvUsers).EndInit();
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
    }
}