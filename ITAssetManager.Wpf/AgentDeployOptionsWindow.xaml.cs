using System.IO;
using System.Windows;
using ITAssetManager;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>GPO 部署包生成参数（对话框确认后的结果）</summary>
    public class AgentDeployOptions
    {
        public string ShareUnc { get; set; } = string.Empty;
        public string DriveLetter { get; set; } = "P:";
        public string ApiUrl { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
        public string Mode { get; set; } = AssetDiscoveryService.CollectModeStandard;
        public string AgentExePath { get; set; } = string.Empty;
    }

    /// <summary>
    /// GPO 部署包参数对话框：共享 UNC / 盘符 / API 地址 / 令牌 / 采集模式 / Agent 可执行文件路径。
    /// </summary>
    public partial class AgentDeployOptionsWindow : Window
    {
        public AgentDeployOptions Options { get; } = new AgentDeployOptions();

        public AgentDeployOptionsWindow()
        {
            InitializeComponent();

            foreach (string mode in AssetDiscoveryService.CollectModes)
            {
                cmbMode.Items.Add(mode);
            }
            cmbMode.SelectedItem = AssetDiscoveryService.CollectModeStandard;

            // 默认值：优先程序同级 Agent 目录，其次开发期 release\Agent 目录
            txtShare.Text = Options.ShareUnc;
            txtDrive.Text = Options.DriveLetter;
            string bundledAgent = Path.Combine(AppContext.BaseDirectory, "Agent", "ITAssetAgent.exe");
            string devAgent = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "release", "Agent", "ITAssetAgent.exe");
            string defaultAgentPath = File.Exists(bundledAgent) ? bundledAgent : (File.Exists(devAgent) ? devAgent : bundledAgent);
            try { txtExePath.Text = Path.GetFullPath(defaultAgentPath); } catch { txtExePath.Text = defaultAgentPath; }
        }

        private void BtnBrowse_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Filter = "ITAssetAgent.exe|ITAssetAgent.exe|可执行文件 (*.exe)|*.exe",
                Title = "选择已发布的 ITAssetAgent.exe"
            };
            if (dialog.ShowDialog(this) == true)
            {
                txtExePath.Text = dialog.FileName;
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            string share = txtShare.Text.Trim().TrimEnd('\\');
            string drive = txtDrive.Text.Trim();
            string api = txtApi.Text.Trim().TrimEnd('/');
            string token = txtToken.Text.Trim();
            string mode = cmbMode.SelectedItem?.ToString() ?? AssetDiscoveryService.CollectModeStandard;

            if (string.IsNullOrWhiteSpace(share) || !share.StartsWith("\\\\"))
            {
                MessageBox.Show("共享文件夹必须以 \\\\ 开头（UNC 路径），如 \\\\10.190.51.55\\ITAssetShare",
                    "参数错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(drive) || drive.Length < 2 || drive[1] != ':')
            {
                MessageBox.Show("盘符格式应为 单字母+冒号，如 P:", "参数错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(api) || !api.StartsWith("http"))
            {
                MessageBox.Show("请填写接收服务 API 地址，如 http://10.190.51.10:5188",
                    "参数错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(token))
            {
                MessageBox.Show("请填写上报令牌（与接收服务 appsettings.json 的 AgentToken 一致）。",
                    "参数错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Options.ShareUnc = share;
            Options.DriveLetter = drive;
            Options.ApiUrl = api;
            Options.Token = token;
            Options.Mode = mode;
            Options.AgentExePath = txtExePath.Text.Trim();
            DialogResult = true;
        }
    }
}
