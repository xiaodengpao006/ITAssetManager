using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormTransfer : Form
    {
        private string swNo;

        public FormTransfer(string targetSwNo)
        {
            InitializeComponent();
            this.swNo = targetSwNo;
            this.Text = $"设备转移办理 - [{swNo}]";
            this.StartPosition = FormStartPosition.CenterParent;
        }

        private void FormTransfer_Load(object sender, EventArgs e)
        {
            // 加载当前设备信息，作为“转出方”信息
            string sql = "SELECT SW_No, Host_Name, Owner_Chinese_Name, Department FROM Assets_Master WHERE SW_No = @swNo";
            DataTable dt = SqlHelper.ExecuteTable(sql, new SqlParameter("@swNo", swNo));

            if (dt.Rows.Count > 0)
            {
                DataRow row = dt.Rows[0];
                txtSWNo.Text = row["SW_No"]?.ToString();
                txtHostName.Text = row["Host_Name"]?.ToString();
                txtFromOwner.Text = row["Owner_Chinese_Name"]?.ToString();
                txtFromDept.Text = row["Department"]?.ToString();
            }
        }

        private void btnSubmit_Click(object sender, EventArgs e)
        {
            string toOwner = txtToOwner.Text.Trim();
            string toDept = cmbToDept.Text.Trim();

            if (string.IsNullOrEmpty(toOwner))
            {
                MessageBox.Show("请输入接收人姓名！", "提示");
                return;
            }

            // 1. 插入转移记录表 Assets_Transfer_Logs
            string insertLogSql = @"
                INSERT INTO Assets_Transfer_Logs 
                (SW_No, Host_Name, From_Owner, From_EmpNo, From_Dept, From_Date, To_Owner, To_EmpNo, To_Title, To_Dept, To_Date, Remark)
                VALUES 
                (@swNo, @hostName, @fromOwner, @fromEmpNo, @fromDept, @fromDate, @toOwner, @toEmpNo, @toTitle, @toDept, @toDate, @remark)";

            SqlParameter[] transferParams = new SqlParameter[]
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

            // 2. 更新主表 Assets_Master 的责任人和部门
            string updateMasterSql = @"
                UPDATE Assets_Master 
                SET Owner_Chinese_Name = @toOwner, 
                    Department = @toDept, 
                    UpdatedAt = GETDATE() 
                WHERE SW_No = @swNo";

            SqlParameter[] masterParams = new SqlParameter[]
            {
                new SqlParameter("@toOwner", toOwner),
                new SqlParameter("@toDept", toDept),
                new SqlParameter("@swNo", swNo)
            };

            try
            {
                // 执行转移记录插入
                SqlHelper.ExecuteNonQuery(insertLogSql, transferParams);

                // 更新设备主表最新归属人
                SqlHelper.ExecuteNonQuery(updateMasterSql, masterParams);

                // 写入审计日志 Asset_Logs
                string logDetails = $"【设备转移】转出人:[{txtFromOwner.Text}]({txtFromDept.Text}) -> 接收人:[{toOwner}]({toDept})";
                SqlHelper.WriteLog(swNo, "设备转移", logDetails, CurrentUser.RealName ?? "Admin");

                MessageBox.Show("设备转移办理成功！", "成功");
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("转移办理失败：" + ex.Message, "系统错误");
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void label2_Click(object sender, EventArgs e)
        {

        }
    }
}