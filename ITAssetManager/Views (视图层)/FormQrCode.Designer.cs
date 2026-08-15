namespace ITAssetManager
{
    partial class FormQrCode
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
            picLabelPreview = new PictureBox();
            btnSaveImage = new Button();
            btnPrint = new Button();
            btnCopy = new Button();
            lblPageTitle = new Label();
            pnlCard = new Panel();
            ((System.ComponentModel.ISupportInitialize)picLabelPreview).BeginInit();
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
            lblPageTitle.TabIndex = 4;
            lblPageTitle.Text = "资产标签预览";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlCard
            // 
            pnlCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(picLabelPreview);
            pnlCard.Location = new Point(16, 52);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(648, 376);
            pnlCard.TabIndex = 5;
            // 
            // picLabelPreview
            // 
            picLabelPreview.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            picLabelPreview.Location = new Point(24, 24);
            picLabelPreview.Name = "picLabelPreview";
            picLabelPreview.Size = new Size(600, 328);
            picLabelPreview.TabIndex = 0;
            picLabelPreview.TabStop = false;
            // 
            // btnSaveImage
            // 
            btnSaveImage.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnSaveImage.Location = new Point(24, 440);
            btnSaveImage.Name = "btnSaveImage";
            btnSaveImage.Size = new Size(160, 40);
            btnSaveImage.TabIndex = 1;
            btnSaveImage.Text = "保存为图片 (PNG)";
            btnSaveImage.UseVisualStyleBackColor = true;
            btnSaveImage.Click += btnSaveImage_Click;
            // 
            // btnPrint
            // 
            btnPrint.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnPrint.Location = new Point(534, 440);
            btnPrint.Name = "btnPrint";
            btnPrint.Size = new Size(130, 40);
            btnPrint.TabIndex = 2;
            btnPrint.Text = "打印标签";
            btnPrint.UseVisualStyleBackColor = true;
            btnPrint.Click += btnPrint_Click;
            // 
            // btnCopy
            // 
            btnCopy.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnCopy.Location = new Point(196, 440);
            btnCopy.Name = "btnCopy";
            btnCopy.Size = new Size(110, 40);
            btnCopy.TabIndex = 3;
            btnCopy.Text = "复制图片";
            btnCopy.UseVisualStyleBackColor = true;
            btnCopy.Click += btnCopy_Click;
            // 
            // FormQrCode
            // 
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(680, 500);
            Controls.Add(btnCopy);
            Controls.Add(btnPrint);
            Controls.Add(btnSaveImage);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "FormQrCode";
            Text = "资产标签预览";
            Load += FormQrCode_Load;
            ((System.ComponentModel.ISupportInitialize)picLabelPreview).EndInit();
            pnlCard.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private PictureBox picLabelPreview;
        private Button btnSaveImage;
        private Button btnPrint;
        private Button btnCopy;
        private Label lblPageTitle;
        private Panel pnlCard;
    }
}