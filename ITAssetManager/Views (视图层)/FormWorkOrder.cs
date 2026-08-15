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
            UITheme.StyleCard(pnlCard); // 白色圆角卡片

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

        private readonly WorkOrderRepository _workOrderRepository = new WorkOrderRepository();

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

            try
            {
                bool success = await _workOrderRepository.AddWorkOrderAsync(
                    swNo: txtSWNo.Text.Trim(),
                    requester: requester,
                    category: cmbCategory.Text,
                    symptom: symptom,
                    isResolved: chkIsResolved.Checked,
                    solution: txtSolution.Text.Trim(),
                    keywords: txtKeywords.Text.Trim(),
                    handler: CurrentUser.RealName ?? "IT运维"
                );

                if (success)
                {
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