using System.Windows;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 维修工单登记（迁移自 FormWorkOrder）。
    /// 录入报修信息后调用 WorkOrderRepository 落库，并联动资产变更履历。
    /// </summary>
    public partial class WorkOrderWindow : Window
    {
        private readonly string _defaultSwNo;
        private readonly WorkOrderRepository _workOrderRepository = new();

        /// <summary>可传入资产编号预填（如从资产右键/详情进入报修）</summary>
        public WorkOrderWindow(string swNo = "")
        {
            InitializeComponent();
            _defaultSwNo = swNo;

            cmbCategory.ItemsSource = new[]
            {
                "软件报错", "硬件故障", "网络连接", "系统蓝屏",
                "打印机/外设", "账号权限", "其他"
            };
            cmbCategory.SelectedIndex = 0;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_defaultSwNo))
            {
                txtSWNo.Text = _defaultSwNo;
                txtSWNo.IsReadOnly = true;
            }
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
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
                bool success = await _workOrderRepository.AddWorkOrderAsync(
                    swNo: txtSWNo.Text.Trim(),
                    requester: requester,
                    category: cmbCategory.Text,
                    symptom: symptom,
                    isResolved: chkIsResolved.IsChecked == true,
                    solution: txtSolution.Text.Trim(),
                    keywords: txtKeywords.Text.Trim(),
                    handler: CurrentUser.RealName ?? "IT运维"
                );

                if (success)
                {
                    MessageBox.Show("维修工单录入成功！知识库已更新。", "成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    DialogResult = true;
                    Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("工单保存失败：" + ex.Message, "错误",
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
