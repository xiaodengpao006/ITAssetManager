namespace ITAssetManager
{
    partial class FormImport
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
            btnSelectFile = new Button();
            btnDownloadTemplate = new Button();
            btnImport = new Button();
            lblFilePath = new Label();
            dgvPreview = new DataGridView();
            lblPageTitle = new Label();
            lblSectionFile = new Label();
            lblSectionPreview = new Label();
            lblResult = new Label();
            ((System.ComponentModel.ISupportInitialize)dgvPreview).BeginInit();
            SuspendLayout();
            // 
            // lblPageTitle
            // 
            lblPageTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPageTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblPageTitle.Location = new Point(16, 40);
            lblPageTitle.Name = "lblPageTitle";
            lblPageTitle.Size = new Size(300, 32);
            lblPageTitle.TabIndex = 6;
            lblPageTitle.Text = "批量导入";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSectionFile
            // 
            lblSectionFile.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSectionFile.ForeColor = Color.FromArgb(15, 23, 42);
            lblSectionFile.Location = new Point(16, 78);
            lblSectionFile.Name = "lblSectionFile";
            lblSectionFile.Size = new Size(200, 24);
            lblSectionFile.TabIndex = 7;
            lblSectionFile.Text = "1. 选择文件";
            lblSectionFile.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // btnSelectFile
            // 
            btnSelectFile.Location = new Point(16, 110);
            btnSelectFile.Name = "btnSelectFile";
            btnSelectFile.Size = new Size(150, 36);
            btnSelectFile.TabIndex = 1;
            btnSelectFile.Text = "选择 CSV 文件";
            btnSelectFile.UseVisualStyleBackColor = true;
            btnSelectFile.Click += btnSelectFile_Click;
            // 
            // btnDownloadTemplate
            // 
            btnDownloadTemplate.Location = new Point(178, 110);
            btnDownloadTemplate.Name = "btnDownloadTemplate";
            btnDownloadTemplate.Size = new Size(120, 36);
            btnDownloadTemplate.TabIndex = 2;
            btnDownloadTemplate.Text = "下载模板";
            btnDownloadTemplate.UseVisualStyleBackColor = true;
            btnDownloadTemplate.Click += btnDownloadTemplate_Click;
            // 
            // lblFilePath
            // 
            lblFilePath.AutoSize = false;
            lblFilePath.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblFilePath.ForeColor = Color.FromArgb(71, 85, 105);
            lblFilePath.Location = new Point(310, 118);
            lblFilePath.Name = "lblFilePath";
            lblFilePath.Size = new Size(534, 20);
            lblFilePath.TabIndex = 4;
            lblFilePath.Text = "尚未选择文件";
            lblFilePath.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSectionPreview
            // 
            lblSectionPreview.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSectionPreview.ForeColor = Color.FromArgb(15, 23, 42);
            lblSectionPreview.Location = new Point(16, 166);
            lblSectionPreview.Name = "lblSectionPreview";
            lblSectionPreview.Size = new Size(200, 24);
            lblSectionPreview.TabIndex = 8;
            lblSectionPreview.Text = "2. 数据预览";
            lblSectionPreview.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dgvPreview
            // 
            dgvPreview.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvPreview.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvPreview.Location = new Point(16, 198);
            dgvPreview.Name = "dgvPreview";
            dgvPreview.Size = new Size(828, 300);
            dgvPreview.TabIndex = 5;
            dgvPreview.CellContentClick += dgvPreview_CellContentClick;
            // 
            // lblResult
            // 
            lblResult.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            lblResult.AutoSize = false;
            lblResult.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblResult.ForeColor = Color.FromArgb(71, 85, 105);
            lblResult.Location = new Point(16, 516);
            lblResult.Name = "lblResult";
            lblResult.Size = new Size(600, 20);
            lblResult.TabIndex = 9;
            lblResult.Text = "请先选择 CSV 文件";
            lblResult.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // btnImport
            // 
            btnImport.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnImport.Enabled = false;
            btnImport.Location = new Point(700, 518);
            btnImport.Name = "btnImport";
            btnImport.Size = new Size(144, 40);
            btnImport.TabIndex = 3;
            btnImport.Text = "确认批量导入";
            btnImport.UseVisualStyleBackColor = true;
            btnImport.Click += btnImport_Click;
            // 
            // FormImport
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(860, 586);
            Controls.Add(btnImport);
            Controls.Add(lblResult);
            Controls.Add(dgvPreview);
            Controls.Add(lblSectionPreview);
            Controls.Add(lblFilePath);
            Controls.Add(btnDownloadTemplate);
            Controls.Add(btnSelectFile);
            Controls.Add(lblSectionFile);
            Controls.Add(lblPageTitle);
            Name = "FormImport";
            Text = "批量导入";
            ZoomScaleRect = new Rectangle(15, 15, 860, 586);
            ((System.ComponentModel.ISupportInitialize)dgvPreview).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion
        private Button btnSelectFile;
        private Button btnDownloadTemplate;
        private Button btnImport;
        private Label lblFilePath;
        private DataGridView dgvPreview;
        private Label lblPageTitle;
        private Label lblSectionFile;
        private Label lblSectionPreview;
        private Label lblResult;
    }
}