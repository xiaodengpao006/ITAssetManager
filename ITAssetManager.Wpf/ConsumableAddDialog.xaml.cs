using System;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    public partial class ConsumableAddDialog : Window
    {
        public Consumable? ResultConsumable { get; private set; }

        public ConsumableAddDialog()
        {
            InitializeComponent();
            Loaded += (_, _) =>
            {
                txtName.Focus();
                txtName.SelectAll();
            };
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string name = txtName.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("耗材名称不能为空！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtName.Focus();
                return;
            }

            string cat = (cboCategory.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "其它耗材";
            string model = txtModel.Text.Trim();
            string unit = string.IsNullOrWhiteSpace(cboUnit.Text) ? "个" : cboUnit.Text.Trim();

            if (!int.TryParse(txtSafeStock.Text.Trim(), out int safeStock) || safeStock < 0)
            {
                safeStock = 5;
            }

            decimal? unitPrice = null;
            if (decimal.TryParse(txtUnitPrice.Text.Trim(), out decimal price) && price >= 0)
            {
                unitPrice = price;
            }

            string location = txtLocation.Text.Trim();
            string supplier = txtSupplier.Text.Trim();

            ResultConsumable = new Consumable
            {
                Name = name,
                Category = cat,
                Model = model,
                Unit = unit,
                CurrentStock = 0,
                SafeStock = safeStock,
                UnitPrice = unitPrice,
                Location = location,
                Supplier = supplier,
                Remark = string.Empty
            };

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
