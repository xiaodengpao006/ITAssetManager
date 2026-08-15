namespace ITAssetManager
{
    partial class FormDashboard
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
            chartStatus = new System.Windows.Forms.DataVisualization.Charting.Chart();
            lblCardTotal = new Label();
            lblCardInUse = new Label();
            lblCardInStock = new Label();
            lblCardRetired = new Label();
            lblAnalyze = new Label();
            cmbAnalyze = new ComboBox();
            lblChartType = new Label();
            cmbChartType = new ComboBox();
            btnRefresh = new Button();
            btnClose = new Button();
            lblPageTitle = new Label();
            ((System.ComponentModel.ISupportInitialize)chartStatus).BeginInit();
            SuspendLayout();
            // 
            // lblPageTitle
            // 
            lblPageTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPageTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblPageTitle.Location = new Point(20, 12);
            lblPageTitle.Name = "lblPageTitle";
            lblPageTitle.Size = new Size(300, 32);
            lblPageTitle.TabIndex = 11;
            lblPageTitle.Text = "资产数据分析";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // chartStatus
            // 
            chartStatus.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            chartStatus.Location = new Point(20, 136);
            chartStatus.Name = "chartStatus";
            chartStatus.Size = new Size(880, 376);
            chartStatus.TabIndex = 0;
            chartStatus.Text = "chartStatus";
            // 
            // lblCardTotal
            // 
            lblCardTotal.BackColor = Color.FromArgb(238, 242, 255);
            lblCardTotal.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblCardTotal.ForeColor = Color.FromArgb(79, 70, 229);
            lblCardTotal.Location = new Point(20, 52);
            lblCardTotal.Name = "lblCardTotal";
            lblCardTotal.Size = new Size(180, 48);
            lblCardTotal.TabIndex = 1;
            lblCardTotal.Text = "总资产：0 台";
            lblCardTotal.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lblCardInUse
            // 
            lblCardInUse.BackColor = Color.FromArgb(236, 253, 245);
            lblCardInUse.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblCardInUse.ForeColor = Color.FromArgb(4, 120, 87);
            lblCardInUse.Location = new Point(215, 52);
            lblCardInUse.Name = "lblCardInUse";
            lblCardInUse.Size = new Size(180, 48);
            lblCardInUse.TabIndex = 2;
            lblCardInUse.Text = "在用：0 台";
            lblCardInUse.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lblCardInStock
            // 
            lblCardInStock.BackColor = Color.FromArgb(254, 243, 199);
            lblCardInStock.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblCardInStock.ForeColor = Color.FromArgb(180, 83, 9);
            lblCardInStock.Location = new Point(410, 52);
            lblCardInStock.Name = "lblCardInStock";
            lblCardInStock.Size = new Size(180, 48);
            lblCardInStock.TabIndex = 3;
            lblCardInStock.Text = "闲置：0 台";
            lblCardInStock.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lblCardRetired
            // 
            lblCardRetired.BackColor = Color.FromArgb(255, 228, 230);
            lblCardRetired.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblCardRetired.ForeColor = Color.FromArgb(190, 18, 60);
            lblCardRetired.Location = new Point(605, 52);
            lblCardRetired.Name = "lblCardRetired";
            lblCardRetired.Size = new Size(180, 48);
            lblCardRetired.TabIndex = 4;
            lblCardRetired.Text = "报废：0 台";
            lblCardRetired.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lblAnalyze
            // 
            lblAnalyze.AutoSize = false;
            lblAnalyze.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblAnalyze.ForeColor = Color.FromArgb(100, 116, 139);
            lblAnalyze.Location = new Point(20, 106);
            lblAnalyze.Name = "lblAnalyze";
            lblAnalyze.Size = new Size(74, 22);
            lblAnalyze.TabIndex = 5;
            lblAnalyze.Text = "分析维度";
            lblAnalyze.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbAnalyze
            // 
            cmbAnalyze.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbAnalyze.FormattingEnabled = true;
            cmbAnalyze.Items.AddRange(new object[] { "状态", "部门", "类型", "厂区" });
            cmbAnalyze.Location = new Point(95, 104);
            cmbAnalyze.Name = "cmbAnalyze";
            cmbAnalyze.Size = new Size(95, 30);
            cmbAnalyze.TabIndex = 6;
            cmbAnalyze.SelectedIndexChanged += cmbAnalyze_SelectedIndexChanged;
            // 
            // lblChartType
            // 
            lblChartType.AutoSize = false;
            lblChartType.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblChartType.ForeColor = Color.FromArgb(100, 116, 139);
            lblChartType.Location = new Point(205, 106);
            lblChartType.Name = "lblChartType";
            lblChartType.Size = new Size(74, 22);
            lblChartType.TabIndex = 7;
            lblChartType.Text = "图表类型";
            lblChartType.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbChartType
            // 
            cmbChartType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbChartType.FormattingEnabled = true;
            cmbChartType.Items.AddRange(new object[] { "饼图", "柱状图" });
            cmbChartType.Location = new Point(280, 104);
            cmbChartType.Name = "cmbChartType";
            cmbChartType.Size = new Size(95, 30);
            cmbChartType.TabIndex = 8;
            cmbChartType.SelectedIndexChanged += cmbChartType_SelectedIndexChanged;
            // 
            // btnRefresh
            // 
            btnRefresh.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnRefresh.Location = new Point(700, 528);
            btnRefresh.Name = "btnRefresh";
            btnRefresh.Size = new Size(100, 40);
            btnRefresh.TabIndex = 9;
            btnRefresh.Text = "刷新数据";
            btnRefresh.UseVisualStyleBackColor = true;
            btnRefresh.Click += btnRefresh_Click;
            // 
            // btnClose
            // 
            btnClose.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnClose.Location = new Point(814, 528);
            btnClose.Name = "btnClose";
            btnClose.Size = new Size(90, 40);
            btnClose.TabIndex = 10;
            btnClose.Text = "关闭";
            btnClose.UseVisualStyleBackColor = true;
            btnClose.Click += btnClose_Click;
            // 
            // FormDashboard
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(920, 580);
            Controls.Add(btnClose);
            Controls.Add(btnRefresh);
            Controls.Add(cmbChartType);
            Controls.Add(lblChartType);
            Controls.Add(cmbAnalyze);
            Controls.Add(lblAnalyze);
            Controls.Add(lblCardRetired);
            Controls.Add(lblCardInStock);
            Controls.Add(lblCardInUse);
            Controls.Add(lblCardTotal);
            Controls.Add(chartStatus);
            Controls.Add(lblPageTitle);
            Name = "FormDashboard";
            Text = "BGX 资产数据分析";
            ZoomScaleRect = new Rectangle(15, 15, 920, 580);
            Load += FormDashboard_Load;
            ((System.ComponentModel.ISupportInitialize)chartStatus).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private System.Windows.Forms.DataVisualization.Charting.Chart chartStatus;
        private Label lblCardTotal;
        private Label lblCardInUse;
        private Label lblCardInStock;
        private Label lblCardRetired;
        private Label lblAnalyze;
        private ComboBox cmbAnalyze;
        private Label lblChartType;
        private ComboBox cmbChartType;
        private Button btnRefresh;
        private Button btnClose;
        private Label lblPageTitle;
    }
}
