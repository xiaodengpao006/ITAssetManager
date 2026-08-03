using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormWorkOrder : Form
    {
        private string defaultSwNo;
        private int ticketId = 0; // 🌟 核心控制变量：0 代表“新增模式”，>0 代表“修改模式”

        // 🌟 构造函数 1：新增工单模式
        public FormWorkOrder(string swNo = "")
        {
            InitializeComponent();
            this.defaultSwNo = swNo;
            this.ticketId = 0;
            this.Text = "IT 维修工单登记 (新增)";
            this.StartPosition = FormStartPosition.CenterParent;
        }

        // 🌟 构造函数 2：修改工单模式 (传入要修改的 Ticket_ID)
        public FormWorkOrder(int editTicketId)
        {
            InitializeComponent();
            this.ticketId = editTicketId;
            this.Text = $"修改维修工单 - [工单号: {editTicketId}]";
            this.StartPosition = FormStartPosition.CenterParent;
        }

        private void FormWorkOrder_Load(object sender, EventArgs e)
        {
            // 1. 初始化故障分类选项
            if (cmbCategory.Items.Count == 0)
            {
                cmbCategory.Items.AddRange(new string[] { "软件报错", "硬件故障", "网络连接", "系统蓝屏", "打印机/外设", "账号权限", "其他" });
                cmbCategory.SelectedIndex = 0;
            }

            // 2. 判断模式：如果是“修改模式”，将数据库中的旧数据拉取并自动填入文本框
            if (ticketId > 0)
            {
                LoadExistingData();
            }
            else if (!string.IsNullOrEmpty(defaultSwNo))
            {
                txtSWNo.Text = defaultSwNo;
            }
        }

        // 🌟 读取已有数据并预填表格
        private void LoadExistingData()
        {
            string sql = "SELECT SW_No, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords FROM IT_Troubleshooting_Logs WHERE Ticket_ID = @id";
            DataTable dt = SqlHelper.ExecuteTable(sql, new SqlParameter("@id", ticketId));

            if (dt != null && dt.Rows.Count > 0)
            {
                DataRow row = dt.Rows[0];
                txtSWNo.Text = row["SW_No"]?.ToString() ?? "";
                txtRequester.Text = row["Requester"]?.ToString() ?? "";
                cmbCategory.Text = row["Issue_Category"]?.ToString() ?? "其他";
                txtSymptom.Text = row["Symptom"]?.ToString() ?? "";
                chkIsResolved.Checked = Convert.ToBoolean(row["Is_Resolved"] == DBNull.Value ? false : row["Is_Resolved"]);
                txtSolution.Text = row["Solution"]?.ToString() ?? "";
                txtKeywords.Text = row["Keywords"]?.ToString() ?? "";
            }
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            string requester = txtRequester.Text.Trim();
            string symptom = txtSymptom.Text.Trim();

            if (string.IsNullOrEmpty(requester) || string.IsNullOrEmpty(symptom))
            {
                MessageBox.Show("【报修人】和【故障现象】为必填项！", "提示");
                return;
            }

            try
            {
                if (ticketId == 0)
                {
                    // 🌟 1. 新增数据分支 (INSERT)
                    string insertSql = @"
                        INSERT INTO IT_Troubleshooting_Logs 
                        (SW_No, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords, Handler)
                        VALUES 
                        (@swNo, @requester, @category, @symptom, @isResolved, @solution, @keywords, @handler)";

                    SqlParameter[] insertParams = new SqlParameter[]
                    {
                        new SqlParameter("@swNo", string.IsNullOrEmpty(txtSWNo.Text) ? (object)DBNull.Value : txtSWNo.Text.Trim()),
                        new SqlParameter("@requester", requester),
                        new SqlParameter("@category", cmbCategory.Text),
                        new SqlParameter("@symptom", symptom),
                        new SqlParameter("@isResolved", chkIsResolved.Checked ? 1 : 0),
                        new SqlParameter("@solution", txtSolution.Text.Trim()),
                        new SqlParameter("@keywords", txtKeywords.Text.Trim()),
                        new SqlParameter("@handler", CurrentUser.RealName ?? "IT运维")
                    };

                    SqlHelper.ExecuteNonQuery(insertSql, insertParams);

                    // 写入资产历史日志
                    if (!string.IsNullOrEmpty(txtSWNo.Text.Trim()))
                    {
                        SqlHelper.WriteLog(txtSWNo.Text.Trim(), "设备维修", $"报修人:[{requester}]，现象:[{symptom}]", CurrentUser.RealName ?? "IT运维");
                    }

                    MessageBox.Show("工单录入成功！", "成功");
                }
                else
                {
                    // 🌟 2. 修改数据分支 (UPDATE)
                    string updateSql = @"
                        UPDATE IT_Troubleshooting_Logs 
                        SET SW_No = @swNo,
                            Requester = @requester,
                            Issue_Category = @category,
                            Symptom = @symptom,
                            Is_Resolved = @isResolved,
                            Solution = @solution,
                            Keywords = @keywords
                        WHERE Ticket_ID = @id";

                    SqlParameter[] updateParams = new SqlParameter[]
                    {
                        new SqlParameter("@swNo", string.IsNullOrEmpty(txtSWNo.Text) ? (object)DBNull.Value : txtSWNo.Text.Trim()),
                        new SqlParameter("@requester", requester),
                        new SqlParameter("@category", cmbCategory.Text),
                        new SqlParameter("@symptom", symptom),
                        new SqlParameter("@isResolved", chkIsResolved.Checked ? 1 : 0),
                        new SqlParameter("@solution", txtSolution.Text.Trim()),
                        new SqlParameter("@keywords", txtKeywords.Text.Trim()),
                        new SqlParameter("@id", ticketId)
                    };

                    SqlHelper.ExecuteNonQuery(updateSql, updateParams);
                    MessageBox.Show("工单修改成功！知识库已更新。", "成功");
                }

                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("操作失败：" + ex.Message, "报错");
            }
        }
    }
}