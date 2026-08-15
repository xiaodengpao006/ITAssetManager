namespace ITAssetManager
{
    partial class FormLogHistory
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
            dgvLogs = new DataGridView();
            lblPageTitle = new Label();
            ((System.ComponentModel.ISupportInitialize)dgvLogs).BeginInit();
            SuspendLayout();
            // 
            // lblPageTitle
            // 
            lblPageTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPageTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblPageTitle.Location = new Point(16, 40);
            lblPageTitle.Name = "lblPageTitle";
            lblPageTitle.Size = new Size(400, 32);
            lblPageTitle.TabIndex = 1;
            lblPageTitle.Text = "变更日志";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dgvLogs
            // 
            dgvLogs.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvLogs.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvLogs.Location = new Point(16, 78);
            dgvLogs.Name = "dgvLogs";
            dgvLogs.Size = new Size(768, 476);
            dgvLogs.TabIndex = 0;
            // 
            // FormLogHistory
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(800, 570);
            Controls.Add(lblPageTitle);
            Controls.Add(dgvLogs);
            Name = "FormLogHistory";
            Text = "资产变更履历";
            ZoomScaleRect = new Rectangle(15, 15, 800, 570);
            Load += FormLogHistory_Load;
            ((System.ComponentModel.ISupportInitialize)dgvLogs).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private DataGridView dgvLogs;
        private Label lblPageTitle;
    }
}