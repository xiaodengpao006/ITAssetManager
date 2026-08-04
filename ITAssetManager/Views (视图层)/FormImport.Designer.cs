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
            btnSelectFile.Anchor = AnchorStyles.None;
            btnSelectFile.Location = new Point(135, 384);
            btnSelectFile.Name = "btnSelectFile";
            btnSelectFile.Size = new Size(75, 23);
            btnSelectFile.TabIndex = 1;
            btnSelectFile.Text = "选择 CSV 文件";
            btnSelectFile.UseVisualStyleBackColor = true;
            btnSelectFile.Click += btnSelectFile_Click;
            // 
            // btnDownloadTemplate
            // 
            btnDownloadTemplate.Anchor = AnchorStyles.None;
            btnDownloadTemplate.Location = new Point(348, 384);
            btnDownloadTemplate.Name = "btnDownloadTemplate";
            btnDownloadTemplate.Size = new Size(75, 23);
            btnDownloadTemplate.TabIndex = 2;
            btnDownloadTemplate.Text = "下载模板";
            btnDownloadTemplate.UseVisualStyleBackColor = true;
            btnDownloadTemplate.Click += btnDownloadTemplate_Click;
            // 
            // btnImport
            // 
            btnImport.Anchor = AnchorStyles.None;
            btnImport.Enabled = false;
            btnImport.Location = new Point(562, 384);
            btnImport.Name = "btnImport";
            btnImport.Size = new Size(75, 23);
            btnImport.TabIndex = 3;
            btnImport.Text = "确认批量导入";
            btnImport.UseVisualStyleBackColor = true;
            btnImport.Click += btnImport_Click;
            // 
            // lblFilePath
            // 
            lblFilePath.Anchor = AnchorStyles.None;
            lblFilePath.AutoSize = true;
            lblFilePath.Location = new Point(643, 390);
            lblFilePath.Name = "lblFilePath";
            lblFilePath.Size = new Size(43, 17);
            lblFilePath.TabIndex = 4;
            lblFilePath.Text = "label1";
            // 
            // dgvPreview
            // 
            dgvPreview.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            dgvPreview.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvPreview.Location = new Point(1, 1);
            dgvPreview.Name = "dgvPreview";
            dgvPreview.Size = new Size(858, 377);
            dgvPreview.TabIndex = 5;
            dgvPreview.CellContentClick += dgvPreview_CellContentClick;
            // 
            // FormImport
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(860, 419);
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