using System;
using System.Windows;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 维修工单登记对话框：支持粘性页眉/页脚、权限校验、字段长度防截断与资产状态机联动。
    /// </summary>
    public partial class WorkOrderWindow : Window
    {
        private readonly string _defaultSwNo;
        private readonly WorkOrderRepository _workOrderRepository = new();

        /// <summary>可传入资产编号预填（如从资产右键/详情进入报修）</summary>
        public WorkOrderWindow(string swNo = "")
        {
            InitializeComponent();
            _defaultSwNo = swNo ?? string.Empty;

            cmbCategory.ItemsSource = new[]
            {
                "软件报错", "硬件故障", "网络连接", "系统蓝屏",
                "打印机/外设", "账号权限", "其他"
            };
            cmbCategory.SelectedIndex = 0;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_defaultSwNo))
            {
                txtSWNo.Text = _defaultSwNo.Trim();
                txtSWNo.IsReadOnly = true;
                txtSWNo.Opacity = 0.82;
                txtRequester.Focus();
            }
            else
            {
                txtSWNo.Focus();
            }
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("登记维修工单需要资产编辑权限，当前账号无权操作。", "权限不足",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string requester = txtRequester.Text.Trim();
            string symptom = txtSymptom.Text.Trim();

            if (string.IsNullOrEmpty(requester) || string.IsNullOrEmpty(symptom))
            {
                MessageBox.Show("【报修人】和【故障现象】为必填项！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnSave.IsEnabled = false;
            btnSave.Content = "提交中...";

            try
            {
                bool isResolved = chkIsResolved.IsChecked == true;
                string handler = !string.IsNullOrWhiteSpace(CurrentUser.RealName)
                    ? CurrentUser.RealName
                    : (!string.IsNullOrWhiteSpace(CurrentUser.Username) ? CurrentUser.Username : "IT运维");

                bool success = await _workOrderRepository.AddWorkOrderAsync(
                    swNo: txtSWNo.Text.Trim(),
                    requester: requester,
                    category: cmbCategory.Text,
                    symptom: symptom,
                    isResolved: isResolved,
                    solution: txtSolution.Text.Trim(),
                    keywords: txtKeywords.Text.Trim(),
                    handler: handler
                );

                if (success)
                {
                    string msg = isResolved
                        ? "维修工单已登记并直接闭环归档！"
                        : "维修工单已登记提交，相关在役资产已联动更新为「维修中」。";
                    MessageBox.Show(msg, "提交成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    DialogResult = true;
                    Close();
                }
                else
                {
                    MessageBox.Show("工单保存失败，请检查数据库连接或字段内容后重试。", "保存失败",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(ex.Message, "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show("工单保存失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSave.IsEnabled = true;
                btnSave.Content = "提交工单";
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
