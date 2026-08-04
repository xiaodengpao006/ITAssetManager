using Microsoft.Data.SqlClient;
using Sunny.UI;
using System;
using System.Data;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormTransfer : UIForm
    {
        private string swNo;

        public FormTransfer(string targetSwNo)
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 16]

            this.swNo = targetSwNo;
            this.Text = $"设备转移办理 - [{swNo}]";
            this.StartPosition = FormStartPosition.CenterParent;
        }

        private async void FormTransfer_Load(object sender, EventArgs e)
        {
            try
            {
                string sql = "SELECT SW_No, Host_Name, Owner_Chinese_Name, Department FROM Assets_Master WHERE SW_No = @swNo";
                DataTable dt = await Task.Run(() => SqlHelper.ExecuteTable(sql, new SqlParameter("@swNo", swNo)));

                if (dt != null && dt.Rows.Count > 0)
                {
                    DataRow row = dt.Rows[0];
                    txtSWNo.Text = row["SW_No"]?.ToString();
                    txtHostName.Text = row["Host_Name"]?.ToString();
                    txtFromOwner.Text = row["Owner_Chinese_Name"]?.ToString();
                    txtFromDept.Text = row["Department"]?.ToString();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载资产信息失败：" + ex.Message, "错误");
            }
        }

        private async void btnSubmit_Click(object sender, EventArgs e)
        {
            string toOwner = txtToOwner.Text.Trim();
            string toDept = cmbToDept.Text.Trim();

            if (string.IsNullOrEmpty(toOwner))
            {
                MessageBox.Show("请输入接收人姓名！", "提示");
                return;
            }

            btnSubmit.Enabled = false;

            // 🌟 核心优化：使用 SQL 事务（BEGIN TRANSACTION ... COMMIT TRANSACTION）包裹两条语句，确保要么全部成功，要么全部撤销
            string batchSql = @"
                BEGIN TRANSACTION;
                BEGIN TRY
                    -- 1. 插入转移日志
                    INSERT INTO Assets_Transfer_Logs 
                    (SW_No, Host_Name, From_Owner, From_EmpNo, From_Dept, From_Date, To_Owner, To_EmpNo, To_Title, To_Dept, To_Date, Remark)
                    VALUES 
                    (@swNo, @hostName, @fromOwner, @fromEmpNo, @fromDept, @fromDate, @toOwner, @toEmpNo, @toTitle, @toDept, @toDate, @remark);

                    -- 2. 更新主表归属人
                    UPDATE Assets_Master 
                    SET Owner_Chinese_Name = @toOwner, 
                        Department = @toDept, 
                        UpdatedAt = GETDATE() 
                    WHERE SW_No = @swNo;

                    COMMIT TRANSACTION;
                END TRY
                BEGIN CATCH
                    ROLLBACK TRANSACTION;
                    THROW;
                END CATCH;";

            SqlParameter[] parameters = new SqlParameter[]
            {
                new SqlParameter("@swNo", txtSWNo.Text),
                new SqlParameter("@hostName", txtHostName.Text),
                new SqlParameter("@fromOwner", txtFromOwner.Text),
                new SqlParameter("@fromEmpNo", txtFromEmpNo.Text.Trim()),
                new SqlParameter("@fromDept", txtFromDept.Text),
                new SqlParameter("@fromDate", dtpFromDate.Value),
                new SqlParameter("@toOwner", toOwner),
                new SqlParameter("@toEmpNo", txtToEmpNo.Text.Trim()),
                new SqlParameter("@toTitle", txtToTitle.Text.Trim()),
                new SqlParameter("@toDept", toDept),
                new SqlParameter("@toDate", dtpToDate.Value),
                new SqlParameter("@remark", txtRemark.Text.Trim())
            };

            try
            {
                int rows = await Task.Run(() => SqlHelper.ExecuteNonQuery(batchSql, parameters));

                // 写入全流程审计日志 Asset_Logs
                string logDetails = $"【设备转移】转出人:[{txtFromOwner.Text}]({txtFromDept.Text}) -> 接收人:[{toOwner}]({toDept})";
                string operatorName = CurrentUser.RealName ?? "Admin";
                await Task.Run(() => SqlHelper.WriteLog(swNo, "设备转移", logDetails, operatorName));

                MessageBox.Show("设备转移办理成功！", "成功");
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("转移办理失败（事务已安全回滚）：" + ex.Message, "系统错误");
            }
            finally
            {
                btnSubmit.Enabled = true;
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}