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
            ((System.ComponentModel.ISupportInitialize)dgvPreview).BeginInit();
            SuspendLayout();
            // 
            // btnSelectFile
            // 
            btnSelectFile.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnSelectFile.Location = new Point(317, 516);
            btnSelectFile.Name = "btnSelectFile";
            btnSelectFile.Size = new Size(75, 23);
            btnSelectFile.TabIndex = 1;
            btnSelectFile.Text = "选择 CSV 文件";
            btnSelectFile.UseVisualStyleBackColor = true;
            btnSelectFile.Click += btnSelectFile_Click;
            // 
            // btnDownloadTemplate
            // 
            btnDownloadTemplate.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnDownloadTemplate.Location = new Point(530, 516);
            btnDownloadTemplate.Name = "btnDownloadTemplate";
            btnDownloadTemplate.Size = new Size(75, 23);
            btnDownloadTemplate.TabIndex = 2;
            btnDownloadTemplate.Text = "下载模板";
            btnDownloadTemplate.UseVisualStyleBackColor = true;
            btnDownloadTemplate.Click += btnDownloadTemplate_Click;
            // 
            // btnImport
            // 
            btnImport.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnImport.Enabled = false;
            btnImport.Location = new Point(744, 516);
            btnImport.Name = "btnImport";
            btnImport.Size = new Size(75, 23);
            btnImport.TabIndex = 3;
            btnImport.Text = "确认批量导入";
            btnImport.UseVisualStyleBackColor = true;
            btnImport.Click += btnImport_Click;
            // 
            // lblFilePath
            // 
            lblFilePath.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            lblFilePath.AutoSize = true;
            lblFilePath.Location = new Point(825, 522);
            lblFilePath.Name = "lblFilePath";
            lblFilePath.Size = new Size(43, 17);
            lblFilePath.TabIndex = 4;
            lblFilePath.Text = "label1";
            // 
            // dgvPreview
            // 
            dgvPreview.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            dgvPreview.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvPreview.Location = new Point(-2, 1);
            dgvPreview.Name = "dgvPreview";
            dgvPreview.Size = new Size(1076, 492);
            dgvPreview.TabIndex = 5;
            dgvPreview.CellContentClick += dgvPreview_CellContentClick;
            // 
            // FormImport
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1076, 554);
            Controls.Add(dgvPreview);
            Controls.Add(lblFilePath);
            Controls.Add(btnImport);
            Controls.Add(btnDownloadTemplate);
            Controls.Add(btnSelectFile);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Name = "FormImport";
            Text = "FormImport";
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
    }
}