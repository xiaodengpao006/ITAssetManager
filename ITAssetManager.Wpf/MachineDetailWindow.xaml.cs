using System.Windows;
using System.Windows.Controls;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 单台采集结果详情（P2-A2）：全字段展示 + 失败分类/原因 + 台账比对 + 软件清单入口。
    /// 失败行也能打开，便于在结果表格之外直接查看失败详情。
    /// </summary>
    public partial class MachineDetailWindow : Window
    {
        private readonly MachineDiscoveryResult _result;

        public MachineDetailWindow(MachineDiscoveryResult result)
        {
            InitializeComponent();
            _result = result;
            Title = $"采集详情 - {result.Host}";
            lblTitle.Text = $"{result.Host}";
            FillFields();
        }

        private void FillFields()
        {
            lblStatus.Text = _result.Success ? "状态：成功" : $"状态：失败（{_result.FailureCategory}）";
            if (_result.Success)
            {
                lblCompare.Text = string.IsNullOrWhiteSpace(_result.CompareResult) ? "台账比对：—" : "台账比对：" + _result.CompareResult;
            }
            else
            {
                lblCompare.Text = string.IsNullOrWhiteSpace(_result.ErrorMessage) ? "失败原因：—" : "失败原因：" + _result.ErrorMessage;
            }

            AddField("资产编号", _result.SwNo);
            AddField("设备类型", _result.DeviceType);
            AddField("品牌", _result.Brand);
            AddField("型号", _result.Model);
            AddField("序列号", _result.HostSN);
            AddField("主机名", _result.HostName);
            AddField("IP 地址", _result.IPAddress);
            AddField("MAC 地址", _result.MacAddress);
            AddField("CPU", _result.Processor);
            AddField("内存", _result.RAM);
            AddField("硬盘", _result.HardDisk);
            AddField("硬盘类型", _result.DiskInterfaceType);
            AddField("操作系统", _result.OS);
            AddField("防毒软件", _result.Antivirus);
            AddField("显示器", _result.Monitor);
            AddField("电池健康", _result.BatteryHealth);
            AddField("上次开机", _result.LastBootTime);
            AddField("负责人", _result.OwnerName);
            AddField("软件数量", _result.SoftwareCount.ToString());
            if (!_result.Success)
            {
                AddField("失败分类", _result.FailureCategory);
                AddField("失败原因", _result.ErrorMessage);
            }

            btnSoftware.IsEnabled = _result.Software.Count > 0;
            lblSoftwareCount.Text = _result.Software.Count > 0
                ? $"共 {_result.Software.Count} 项"
                : (_result.Success ? "未采集软件清单（完整模式才会采集）" : "采集失败，无软件数据");
        }

        /// <summary>追加一行 标签:值（值允许换行，超长不截断）</summary>
        private void AddField(string label, string value)
        {
            FieldsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            int row = FieldsGrid.RowDefinitions.Count - 1;

            TextBlock labelBlock = new TextBlock
            {
                Text = label,
                Margin = new Thickness(0, 4, 10, 4),
                VerticalAlignment = VerticalAlignment.Top,
                Foreground = (System.Windows.Media.Brush)FindResource("MutedTextBrush")
            };
            labelBlock.SetValue(Grid.RowProperty, row);
            labelBlock.SetValue(Grid.ColumnProperty, 0);
            FieldsGrid.Children.Add(labelBlock);

            TextBlock valueBlock = new TextBlock
            {
                Text = string.IsNullOrEmpty(value) ? "—" : value,
                Margin = new Thickness(0, 4, 0, 4),
                TextWrapping = TextWrapping.Wrap,
                Foreground = (System.Windows.Media.Brush)FindResource("TextBrush")
            };
            valueBlock.SetValue(Grid.RowProperty, row);
            valueBlock.SetValue(Grid.ColumnProperty, 1);
            FieldsGrid.Children.Add(valueBlock);
        }

        private void BtnSoftware_Click(object sender, RoutedEventArgs e)
        {
            new SoftwareListWindow(_result.SwNo, _result.Software).ShowDialogCentered(this);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
