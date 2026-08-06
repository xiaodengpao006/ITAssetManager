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
            ((System.ComponentModel.ISupportInitialize)picLabelPreview).BeginInit();
            SuspendLayout();
            // 
            // picLabelPreview
            // 
            picLabelPreview.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            picLabelPreview.Location = new Point(150, 77);
            picLabelPreview.Name = "picLabelPreview";
            picLabelPreview.Size = new Size(510, 261);
            picLabelPreview.TabIndex = 0;
            picLabelPreview.TabStop = false;
            // 
            // btnSaveImage
            // 
            btnSaveImage.Anchor = AnchorStyles.Bottom;
            btnSaveImage.Location = new Point(150, 369);
            btnSaveImage.Name = "btnSaveImage";
            btnSaveImage.Size = new Size(172, 31);
            btnSaveImage.TabIndex = 1;
            btnSaveImage.Text = "保存为图片 (PNG)";
            btnSaveImage.UseVisualStyleBackColor = true;
            btnSaveImage.Click += btnSaveImage_Click;
            // 
            // btnPrint
            // 
            btnPrint.Anchor = AnchorStyles.Bottom;
            btnPrint.Location = new Point(540, 369);
            btnPrint.Name = "btnPrint";
            btnPrint.Size = new Size(120, 31);
            btnPrint.TabIndex = 2;
            btnPrint.Text = "打印标签";
            btnPrint.UseVisualStyleBackColor = true;
            btnPrint.Click += btnPrint_Click;
            // 
            // btnCopy
            // 
            btnCopy.Location = new Point(382, 369);
            btnCopy.Name = "btnCopy";
            btnCopy.Size = new Size(100, 31);
            btnCopy.TabIndex = 3;
            btnCopy.Text = "复制图片";
            btnCopy.UseVisualStyleBackColor = true;
            btnCopy.Click += btnCopy_Click;
            // 
            // FormQrCode
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(800, 450);
            Controls.Add(btnCopy);
            Controls.Add(btnPrint);
            Controls.Add(btnSaveImage);
            Controls.Add(picLabelPreview);
            Name = "FormQrCode";
            Text = "FormQrCode";
            Load += FormQrCode_Load;
            ((System.ComponentModel.ISupportInitialize)picLabelPreview).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private PictureBox picLabelPreview;
        private Button btnSaveImage;
        private Button btnPrint;
        private Button btnCopy;
    }
}