using System;
using System.Text;
using System.Windows;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 企业 AD 域 GPO 集中放行指引窗口：为域管理员提供组策略配置流程与一键 PowerShell 部署脚本
    /// </summary>
    public partial class AdGpoGuideWindow : Window
    {
        private const string GpoPowerShellScript =
@"# =====================================================================
# 企业 AD 域控一键配置 WMI / 远程注册表 GPO 策略脚本
# 执行环境：域控制器 (Domain Controller)，以管理员身份运行 PowerShell
# =====================================================================

Import-Module GroupPolicy
Import-Module ActiveDirectory

$GpoName = ""GPO_ITAM_RemoteManage""

# 1. 检查或创建 GPO
$gpo = Get-GPO -Name $GpoName -ErrorAction SilentlyContinue
if (-not $gpo) {
    Write-Host ""[1/3] 正在创建组策略: $GpoName ..."" -ForegroundColor Cyan
    $gpo = New-GPO -Name $GpoName -Comment ""IT资产管理系统: 集中放行客户端 WMI、RPC 与远程注册表""
    # 链接到域根节点（或指定目标 OU 路径）
    $domainDN = (Get-ADDomain).DistinguishedName
    New-GPLink -Name $GpoName -Target $domainDN -Enforced Yes
    Write-Host ""已将组策略链接至全域: $domainDN"" -ForegroundColor Green
} else {
    Write-Host ""[1/3] 组策略 $GpoName 已存在。"" -ForegroundColor Yellow
}

# 2. 通过注册表策略项配置 Remote Registry 服务自启动
Write-Host ""[2/3] 配置 Remote Registry 服务启动类型为自动..."" -ForegroundColor Cyan
Set-GPRegistryValue -Name $GpoName -Key ""HKLM\System\CurrentControlSet\Services\RemoteRegistry"" -ValueName ""Start"" -Type DWord -Value 2

# 3. 提示在组策略管理器中启用预定义防火墙规则
Write-Host ""[3/3] 提示：请在 gpmc.msc 中编辑该策略的高级防火墙入站规则："" -ForegroundColor Cyan
Write-Host ""  - 计算机配置 -> 策略 -> Windows 设置 -> 安全设置 -> 高级安全 Windows Defender 防火墙""
Write-Host ""  - 入站规则 -> 新建规则 -> 预定义 -> 勾选【Windows 管理规范 (WMI)】与【文件和打印机共享】""
Write-Host """"
Write-Host ""全域配置完成！客户端电脑在开机或 90 分钟内自动应用，单机测试可运行 gpupdate /force"" -ForegroundColor Green
";

        public AdGpoGuideWindow()
        {
            InitializeComponent();
            txtPsScript.Text = GpoPowerShellScript;
        }

        private void BtnCopyPs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(txtPsScript.Text);
                MessageBox.Show("PowerShell 域控脚本已复制到剪贴板！\n可在域控制器（DC）的管理员 PowerShell 窗口中粘贴执行。",
                    "复制成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("复制失败: " + ex.Message, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
