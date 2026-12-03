using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace ITAssetManager.Wpf
{
    public partial class HardwareAuditDialog : Window
    {
        public string TicketNo { get; private set; } = string.Empty;
        public string Approver { get; private set; } = string.Empty;
        public string Reason { get; private set; } = string.Empty;

        public HardwareAuditDialog(List<MachineDiscoveryResult> downgradeList)
        {
            InitializeComponent();
            dgvDowngrades.ItemsSource = downgradeList;
            txtTicketNo.Focus();
        }

        private void BtnConfirmAudit_Click(object sender, RoutedEventArgs e)
        {
            string ticket = txtTicketNo.Text.Trim();
            string approver = txtApprover.Text.Trim();
            string reason = txtReason.Text.Trim();

            if (string.IsNullOrWhiteSpace(ticket))
            {
                MessageBox.Show("请输入合规的 ITSM 工单编号！", "验证失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtTicketNo.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(approver))
            {
                MessageBox.Show("请输入核准审批主管姓名！", "验证失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtApprover.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                MessageBox.Show("请输入减配处置事由或合规说明！", "验证失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtReason.Focus();
                return;
            }

            TicketNo = ticket;
            Approver = approver;
            Reason = reason;

            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
