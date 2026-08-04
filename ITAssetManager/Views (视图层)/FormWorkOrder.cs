using Microsoft.Data.SqlClient;
using Sunny.UI;
using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormWorkOrder : UIForm
    {
        private string defaultSwNo;

        public FormWorkOrder(string swNo = "")
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 11]

            this.defaultSwNo = swNo;
            this.Text = "IT 维修工单登记";
            this.StartPosition = FormStartPosition.CenterParent;
        }

        private void FormWorkOrder_Load(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(defaultSwNo))
            {
                txtSWNo.Text = defaultSwNo;
            }

            if (cmbCategory.Items.Count == 0)
            {
                cmbCategory.Items.AddRange(new string[] { "软件报错", "硬件故障", "网络连接", "系统蓝屏", "打印机/外设", "账号权限", "其他" });
                cmbCategory.SelectedIndex = 0;
            }
        }

        private async void btnSave_Click(object sender, EventArgs e)
        {
            string requester = txtRequester.Text.Trim();
            string symptom = txtSymptom.Text.Trim();

            if (string.IsNullOrEmpty(requester) || string.IsNullOrEmpty(symptom))
            {
                MessageBox.Show("【报修人】和【故障现象】为必填项！", "提示");
                return;
            }

            btnSave.Enabled = false;

            string sql = @"
                INSERT INTO IT_Troubleshooting_Logs 
                (SW_No, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords, Handler)
                VALUES 
                (@swNo, @requester, @category, @symptom, @isResolved, @solution, @keywords, @handler)";

            SqlParameter[] parameters = new SqlParameter[]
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

            try
            {
                int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(sql, parameters));
                if (rows > 0)
                {
                    if (!string.IsNullOrEmpty(txtSWNo.Text.Trim()))
                    {
                        string sw = txtSWNo.Text.Trim();
                        string logText = $"报修人:[{requester}]，现象:[{symptom}]，解决状态:[{(chkIsResolved.Checked ? "已解决" : "待跟进")}]";
                        string operatorName = CurrentUser.RealName ?? "IT运维";
                        await Task.Run(() => SqlHelper.WriteLog(sw, "设备维修", logText, operatorName));
                    }

                    MessageBox.Show("维修工单录入成功！知识库已更新。", "成功");
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("工单保存失败：" + ex.Message, "错误");
            }
            finally
            {
                btnSave.Enabled = true;
            }
        }
    }
}