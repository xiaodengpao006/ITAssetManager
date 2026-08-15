namespace ITAssetManager
{
    partial class FormRecycleBin
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            dataGridView1 = new DataGridView();
            btnRestore = new Button();
            btnPurge = new Button();
            btnRefresh = new Button();
            btnClose = new Button();
            lblTitle = new Label();
            lblHint = new Label();
            ((System.ComponentModel.ISupportInitialize)dataGridView1).BeginInit();
            SuspendLayout();
            // 
            // dataGridView1
            // 
            dataGridView1.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dataGridView1.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView1.Location = new Point(16, 52);
            dataGridView1.Name = "dataGridView1";
            dataGridView1.Size = new Size(728, 340);
            dataGridView1.TabIndex = 0;
            // 
            // btnRestore
            // 
            btnRestore.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnRestore.Location = new Point(414, 416);
            btnRestore.Name = "btnRestore";
            btnRestore.Size = new Size(110, 40);
            btnRestore.TabIndex = 3;
            btnRestore.Text = "恢复选中";
            btnRestore.UseVisualStyleBackColor = true;
            btnRestore.Click += btnRestore_Click;
            // 
            // btnPurge
            // 
            btnPurge.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnPurge.Location = new Point(534, 416);
            btnPurge.Name = "btnPurge";
            btnPurge.Size = new Size(110, 40);
            btnPurge.TabIndex = 4;
            btnPurge.Text = "彻底删除";
            btnPurge.UseVisualStyleBackColor = true;
            btnPurge.Click += btnPurge_Click;
            // 
            // btnRefresh
            // 
            btnRefresh.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnRefresh.Location = new Point(24, 416);
            btnRefresh.Name = "btnRefresh";
            btnRefresh.Size = new Size(100, 40);
            btnRefresh.TabIndex = 2;
            btnRefresh.Text = "刷新";
            btnRefresh.UseVisualStyleBackColor = true;
            btnRefresh.Click += btnRefresh_Click;
            // 
            // btnClose
            // 
            btnClose.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnClose.Location = new Point(654, 416);
            btnClose.Name = "btnClose";
            btnClose.Size = new Size(90, 40);
            btnClose.TabIndex = 5;
            btnClose.Text = "关闭";
            btnClose.UseVisualStyleBackColor = true;
            btnClose.Click += btnClose_Click;
            // 
            // lblTitle
            // 
            lblTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblTitle.Location = new Point(16, 12);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new Size(300, 32);
            lblTitle.TabIndex = 1;
            lblTitle.Text = "回收站";
            lblTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblHint
            // 
            lblHint.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            lblHint.AutoSize = false;
            lblHint.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblHint.ForeColor = Color.FromArgb(100, 116, 139);
            lblHint.Location = new Point(140, 424);
            lblHint.Name = "lblHint";
            lblHint.Size = new Size(240, 20);
            lblHint.TabIndex = 6;
            lblHint.Text = "已删除设备可在此恢复或彻底删除";
            lblHint.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // FormRecycleBin
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(760, 470);
            Controls.Add(lblHint);
            Controls.Add(btnClose);
            Controls.Add(btnPurge);
            Controls.Add(btnRestore);
            Controls.Add(btnRefresh);
            Controls.Add(lblTitle);
            Controls.Add(dataGridView1);
            Name = "FormRecycleBin";
            Text = "回收站";
            ZoomScaleRect = new Rectangle(15, 15, 760, 470);
            Load += FormRecycleBin_Load;
            ((System.ComponentModel.ISupportInitialize)dataGridView1).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private DataGridView dataGridView1;
        private Button btnRestore;
        private Button btnPurge;
        private Button btnRefresh;
        private Button btnClose;
        private Label lblTitle;
        private Label lblHint;
    }
}