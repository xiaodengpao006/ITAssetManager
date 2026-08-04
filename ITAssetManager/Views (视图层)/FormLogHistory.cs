using Microsoft.Data.SqlClient;
using Sunny.UI;
using System;
using System.Data;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormLogHistory : UIForm
    {
        private string currentSwNo = "";

        // 构造函数：接收 Form1 传过来的资产编号
        public FormLogHistory(string swNo)
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 4]

            this.currentSwNo = swNo;
            this.Text = $"资产 [{swNo}] 的历史变更履历";
            this.StartPosition = FormStartPosition.CenterParent; // 居中弹出
            this.Width = 800; // 窗口宽一点，方便看清变动文字
            this.Height = 400;
        }

        private void FormLogHistory_Load(object sender, EventArgs e)
        {
            LoadLogs();
        }

        private void LoadLogs()
        {
            // 🌟 使用 SqlHelper 按时间倒序查出这台设备的所有日志
            string sql = @"
                SELECT 
                    Log_Time AS '操作时间', 
                    Action_Type AS '操作类型', 
                    Operator AS '操作人', 
                    Change_Details AS '详细变更内容'
                FROM Asset_Logs 
                WHERE SW_No = @swNo 
                ORDER BY Log_Time DESC";

            DataTable dt = SqlHelper.ExecuteTable(sql, new SqlParameter("@swNo", currentSwNo));

            dgvLogs.DataSource = dt;

            // 自动调整列宽，让变动详情列占满剩余空间
            if (dgvLogs.Columns.Count > 0)
            {
                dgvLogs.Columns["详细变更内容"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            }
        }
    }
}