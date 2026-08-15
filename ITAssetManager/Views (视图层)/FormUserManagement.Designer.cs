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
            tlpCard = new TableLayoutPanel();
            ((System.ComponentModel.ISupportInitialize)dgvUsers).BeginInit();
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
            lblPageTitle.TabIndex = 14;
            lblPageTitle.Text = "用户管理";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dgvUsers
            // 
            dgvUsers.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            dgvUsers.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvUsers.Location = new Point(16, 78);
            dgvUsers.Name = "dgvUsers";
            dgvUsers.Size = new Size(540, 456);
            dgvUsers.TabIndex = 0;
            // 
            // pnlCard
            // 
            pnlCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(tlpCard);
            pnlCard.Location = new Point(572, 78);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(212, 476);
            pnlCard.TabIndex = 15;
            // 
            // tlpCard
            // 
            tlpCard.ColumnCount = 1;
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpCard.Controls.Add(btnAddUser, 0, 5);
            tlpCard.Controls.Add(btnResetPwd, 0, 6);
            tlpCard.Controls.Add(btnDeleteUser, 0, 7);
            tlpCard.Dock = DockStyle.Fill;
            tlpCard.Location = new Point(20, 20);
            tlpCard.Margin = new Padding(20, 20, 20, 20);
            tlpCard.Name = "tlpCard";
            tlpCard.RowCount = 8;
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            tlpCard.Size = new Size(172, 436);
            tlpCard.TabIndex = 16;
            // 
            // label1
            // 
            label1.AutoSize = false;
            label1.Dock = DockStyle.Top;
            label1.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.FromArgb(15, 23, 42);
            label1.Height = 20;
            label1.Name = "label1";
            label1.TabIndex = 8;
            label1.Text = "账号";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtUsername
            // 
            txtUsername.Dock = DockStyle.Fill;
            txtUsername.Name = "txtUsername";
            txtUsername.TabIndex = 1;
            // 
            // label2
            // 
            label2.AutoSize = false;
            label2.Dock = DockStyle.Top;
            label2.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Height = 20;
            label2.Name = "label2";
            label2.TabIndex = 9;
            label2.Text = "初始密码";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtPassword
            // 
            txtPassword.Dock = DockStyle.Fill;
            txtPassword.Name = "txtPassword";
            txtPassword.TabIndex = 2;
            // 
            // label3
            // 
            label3.AutoSize = false;
            label3.Dock = DockStyle.Top;
            label3.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label3.ForeColor = Color.FromArgb(15, 23, 42);
            label3.Height = 20;
            label3.Name = "label3";
            label3.TabIndex = 10;
            label3.Text = "真实姓名";
            label3.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtRealName
            // 
            txtRealName.Dock = DockStyle.Fill;
            txtRealName.Name = "txtRealName";
            txtRealName.TabIndex = 3;
            // 
            // label4
            // 
            label4.AutoSize = false;
            label4.Dock = DockStyle.Top;
            label4.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label4.ForeColor = Color.FromArgb(15, 23, 42);
            label4.Height = 20;
            label4.Name = "label4";
            label4.TabIndex = 11;
            label4.Text = "角色";
            label4.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbRole
            // 
            cmbRole.Dock = DockStyle.Fill;
            cmbRole.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRole.FormattingEnabled = true;
            cmbRole.Name = "cmbRole";
            cmbRole.TabIndex = 4;
            // 
            // btnAddUser
            // 
            btnAddUser.Dock = DockStyle.Fill;
            btnAddUser.Margin = new Padding(0, 8, 0, 8);
            btnAddUser.Name = "btnAddUser";
            btnAddUser.TabIndex = 5;
            btnAddUser.Text = "新增用户";
            btnAddUser.UseVisualStyleBackColor = true;
            btnAddUser.Click += btnAddUser_Click;
            // 
            // btnResetPwd
            // 
            btnResetPwd.Dock = DockStyle.Fill;
            btnResetPwd.Margin = new Padding(0, 8, 0, 8);
            btnResetPwd.Name = "btnResetPwd";
            btnResetPwd.TabIndex = 12;
            btnResetPwd.Text = "重置选中用户密码";
            btnResetPwd.UseVisualStyleBackColor = true;
            btnResetPwd.Click += btnResetPwd_Click;
            // 
            // btnDeleteUser
            // 
            btnDeleteUser.Dock = DockStyle.Fill;
            btnDeleteUser.Margin = new Padding(0, 8, 0, 8);
            btnDeleteUser.Name = "btnDeleteUser";
            btnDeleteUser.TabIndex = 13;
            btnDeleteUser.Text = "删除选中用户";
            btnDeleteUser.UseVisualStyleBackColor = true;
            btnDeleteUser.Click += btnDeleteUser_Click;
            // 
            // 字段单元格（标签在上、输入在下，加入表格各单元）
            // 
            Panel cell_username = new Panel();
            cell_username.Dock = DockStyle.Fill;
            cell_username.Margin = new Padding(0);
            cell_username.Controls.Add(txtUsername);
            cell_username.Controls.Add(label1);
            tlpCard.Controls.Add(cell_username, 0, 0);

            Panel cell_password = new Panel();
            cell_password.Dock = DockStyle.Fill;
            cell_password.Margin = new Padding(0);
            cell_password.Controls.Add(txtPassword);
            cell_password.Controls.Add(label2);
            tlpCard.Controls.Add(cell_password, 0, 1);

            Panel cell_realname = new Panel();
            cell_realname.Dock = DockStyle.Fill;
            cell_realname.Margin = new Padding(0);
            cell_realname.Controls.Add(txtRealName);
            cell_realname.Controls.Add(label3);
            tlpCard.Controls.Add(cell_realname, 0, 2);

            Panel cell_role = new Panel();
            cell_role.Dock = DockStyle.Fill;
            cell_role.Margin = new Padding(0);
            cell_role.Controls.Add(cmbRole);
            cell_role.Controls.Add(label4);
            tlpCard.Controls.Add(cell_role, 0, 3);
            // 
            // FormUserManagement
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(800, 570);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Controls.Add(dgvUsers);
            Name = "FormUserManagement";
            Text = "系统用户与权限管理中心 (Admin 专属)";
            ZoomScaleRect = new Rectangle(15, 15, 800, 570);
            Load += FormUserManagement_Load;
            ((System.ComponentModel.ISupportInitialize)dgvUsers).EndInit();
            pnlCard.ResumeLayout(false);
            tlpCard.ResumeLayout(false);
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
        private TableLayoutPanel tlpCard;
    }
}