using Sunny.UI;
using System;
using System.Data;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormLogHistory : UIForm
    {
        private string currentSwNo = "";
        private readonly AssetRepository _assetRepository = new AssetRepository();

        // 构造函数：接收 Form1 传过来的资产编号
        public FormLogHistory(string swNo)
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 4]

            this.currentSwNo = swNo;
            this.Text = $"资产 [{swNo}] 的历史变更履历";
            this.StartPosition = FormStartPosition.CenterParent; // 居中弹出
        }

        private void FormLogHistory_Load(object sender, EventArgs e)
        {
            LoadLogs();
        }

        private void LoadLogs()
        {
            // 🌟 使用仓储层按时间倒序查出这台设备的所有日志
            DataTable dt = _assetRepository.GetAssetLogs(currentSwNo);

            dgvLogs.DataSource = dt;

            // 自动调整列宽，让变动详情列占满剩余空间
            if (dgvLogs.Columns.Count > 0)
            {
                dgvLogs.Columns["详细变更内容"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            }
        }
    }
}