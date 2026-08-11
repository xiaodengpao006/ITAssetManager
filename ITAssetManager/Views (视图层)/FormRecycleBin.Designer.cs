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
            ((System.ComponentModel.ISupportInitialize)dataGridView1).BeginInit();
            SuspendLayout();
            // 
            // dataGridView1
            // 
            dataGridView1.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dataGridView1.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView1.Location = new Point(12, 76);
            dataGridView1.Name = "dataGridView1";
            dataGridView1.Size = new Size(736, 320);
            dataGridView1.TabIndex = 0;
            // 
            // btnRestore
            // 
            btnRestore.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnRestore.Location = new Point(440, 416);
            btnRestore.Name = "btnRestore";
            btnRestore.Size = new Size(90, 34);
            btnRestore.TabIndex = 3;
            btnRestore.Text = "恢复选中";
            btnRestore.UseVisualStyleBackColor = true;
            btnRestore.Click += btnRestore_Click;
            // 
            // btnPurge
            // 
            btnPurge.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnPurge.Location = new Point(540, 416);
            btnPurge.Name = "btnPurge";
            btnPurge.Size = new Size(90, 34);
            btnPurge.TabIndex = 4;
            btnPurge.Text = "彻底删除";
            btnPurge.UseVisualStyleBackColor = true;
            btnPurge.Click += btnPurge_Click;
            // 
            // btnRefresh
            // 
            btnRefresh.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnRefresh.Location = new Point(340, 416);
            btnRefresh.Name = "btnRefresh";
            btnRefresh.Size = new Size(90, 34);
            btnRefresh.TabIndex = 2;
            btnRefresh.Text = "刷新";
            btnRefresh.UseVisualStyleBackColor = true;
            btnRefresh.Click += btnRefresh_Click;
            // 
            // btnClose
            // 
            btnClose.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnClose.Location = new Point(658, 416);
            btnClose.Name = "btnClose";
            btnClose.Size = new Size(90, 34);
            btnClose.TabIndex = 5;
            btnClose.Text = "关闭";
            btnClose.UseVisualStyleBackColor = true;
            btnClose.Click += btnClose_Click;
            // 
            // lblTitle
            // 
            lblTitle.AutoSize = true;
            lblTitle.Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblTitle.Location = new Point(12, 42);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new Size(164, 26);
            lblTitle.TabIndex = 1;
            lblTitle.Text = "回收站（软删除）";
            // 
            // FormRecycleBin
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(760, 466);
            Controls.Add(btnClose);
            Controls.Add(btnPurge);
            Controls.Add(btnRestore);
            Controls.Add(btnRefresh);
            Controls.Add(lblTitle);
            Controls.Add(dataGridView1);
            Name = "FormRecycleBin";
            Text = "回收站";
            ZoomScaleRect = new Rectangle(15, 15, 760, 466);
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
    }
}
