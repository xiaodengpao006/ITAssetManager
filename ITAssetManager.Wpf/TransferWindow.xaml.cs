using System.Data;
using System.Windows;
using ITAssetManager;
using Microsoft.Data.SqlClient;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 设备转移办理：加载原设备信息，填写接收信息后调用仓储事务完成转移并写日志。
    /// </summary>
    public partial class TransferWindow : Window
    {
        private readonly string _swNo;
        private readonly AssetRepository _assetRepository = new AssetRepository();
        private readonly DictRepository _dictRepository = new DictRepository();

        public TransferWindow(string targetSwNo)
        {
            InitializeComponent();
            _swNo = targetSwNo;
            Title = $"设备转移办理 - [{targetSwNo}]";
            lblTitle.Text = $"设备转移办理 - [{targetSwNo}]";
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // 接收部门下拉：字典 + 库中历史部门合并
                List<string> depts = new List<string>();
                depts.AddRange(await _dictRepository.GetItemsAsync(DictRepository.TypeDepartment));
                try
                {
                    DataTable dt = await _assetRepository.GetDistinctOptionsAsync("Department");
                    foreach (DataRow row in dt.Rows)
                    {
                        string? v = row["OptionValue"]?.ToString();
                        if (!string.IsNullOrEmpty(v) && !depts.Contains(v)) depts.Add(v);
                    }
                }
                catch { }
                cmbToDept.ItemsSource = depts.ToArray();

                // 默认日期为今天
                dpFromDate.SelectedDate = DateTime.Today;
                dpToDate.SelectedDate = DateTime.Today;

                // 加载原设备信息
                string sql = "SELECT SW_No, Host_Name, Owner_Chinese_Name, Department FROM Assets_Master WHERE SW_No = @swNo";
                DataTable info = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@swNo", _swNo));

                if (info != null && info.Rows.Count > 0)
                {
                    DataRow row = info.Rows[0];
                    txtSWNo.Text = row["SW_No"]?.ToString() ?? "";
                    txtHostName.Text = row["Host_Name"]?.ToString() ?? "";
                    txtFromOwner.Text = row["Owner_Chinese_Name"]?.ToString() ?? "";
                    txtFromDept.Text = row["Department"]?.ToString() ?? "";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载资产信息失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnSubmit_Click(object sender, RoutedEventArgs e)
        {
            string toOwner = txtToOwner.Text.Trim();
            string toDept = cmbToDept.Text.Trim();

            if (string.IsNullOrEmpty(toOwner))
            {
                MessageBox.Show("请输入接收人姓名！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnSubmit.IsEnabled = false;

            try
            {
                bool success = await _assetRepository.TransferAssetAsync(
                    swNo: txtSWNo.Text,
                    hostName: txtHostName.Text,
                    fromOwner: txtFromOwner.Text,
                    fromEmpNo: txtFromEmpNo.Text.Trim(),
                    fromDept: txtFromDept.Text,
                    fromDate: dpFromDate.SelectedDate ?? DateTime.Today,
                    toOwner: toOwner,
                    toEmpNo: txtToEmpNo.Text.Trim(),
                    toTitle: txtToTitle.Text.Trim(),
                    toDept: toDept,
                    toDate: dpToDate.SelectedDate ?? DateTime.Today,
                    remark: txtRemark.Text.Trim(),
                    operatorName: CurrentUser.RealName ?? "Admin"
                );

                if (success)
                {
                    MessageBox.Show("设备转移办理成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    DialogResult = true;
                    Close();
                }
                else
                {
                    MessageBox.Show("转移办理失败：资产不存在、已删除或已【报废】，本次转移未生效。", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("转移办理失败（事务已安全回滚）：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSubmit.IsEnabled = true;
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
