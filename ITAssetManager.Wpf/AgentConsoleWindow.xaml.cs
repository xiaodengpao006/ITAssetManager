using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;
using Microsoft.Win32;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// Agent 采集控制台：查看 GPO 登录脚本触发的本地 Agent 上报记录；
    /// 已知资产由接收服务自动刷新（状态列展示），新机器勾选后一键入台账；
    /// 并可一键生成 GPO 部署包（登录脚本 + Agent + 配置 + 部署说明）。
    /// </summary>
    public partial class AgentConsoleWindow : Window
    {
        private readonly AgentReportRepository _reportRepository = new AgentReportRepository();
        private readonly AssetRepository _assetRepository = new AssetRepository();

        private List<AgentReport> _reports = new List<AgentReport>();

        public AgentConsoleWindow()
        {
            InitializeComponent();
            Loaded += async (_, _) => await LoadAsync();
        }

        // ==================== 加载 / 过滤 ====================

        private async Task LoadAsync()
        {
            lblStatus.Text = "正在加载…";
            try
            {
                _reports = await _reportRepository.GetRecentReportsAsync(300);

                // 台账匹配状态解析：同一机器身份只查一次库（按 序列号|主机名 缓存）
                Dictionary<string, string?> cache = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                foreach (AgentReport report in _reports.Where(r => !r.Ingested))
                {
                    string key = report.HostSN + "|" + report.HostName;
                    if (!cache.TryGetValue(key, out string? swNo))
                    {
                        swNo = await _reportRepository.GetKnownSwNoByHostKeyAsync(report.HostSN, report.HostName);
                        cache[key] = swNo;
                    }
                    report.MatchedSwNo = swNo ?? string.Empty;
                }

                ApplyFilter();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "加载失败：" + ex.Message;
            }
        }

        private void ApplyFilter()
        {
            // “仅待入库”= 未入库且台账中尚无此机器（可勾选入库的记录）
            IEnumerable<AgentReport> view = cmbFilter.SelectedIndex == 1
                ? _reports.Where(r => r.CanIngest)
                : _reports;

            List<AgentReport> list = view.ToList();
            dgvReports.ItemsSource = list;

            int pending = _reports.Count(r => r.CanIngest);
            int known = _reports.Count(r => !r.CanIngest);
            int distinctHosts = _reports.Select(r => r.HostSN).Where(sn => !string.IsNullOrEmpty(sn)).Distinct().Count();
            if (lblKpiTotal != null) lblKpiTotal.Text = _reports.Count.ToString();
            if (lblKpiPending != null) lblKpiPending.Text = pending.ToString();
            if (lblKpiKnown != null) lblKpiKnown.Text = known.ToString();
            if (lblKpiDistinct != null) lblKpiDistinct.Text = distinctHosts.ToString();

            lblStatus.Text = $"共 {_reports.Count} 条上报 · 待入库新机器 {pending} 台" +
                             (pending > 0 ? "（勾选后点“一键入库”）" : string.Empty);
        }

        private void CmbFilter_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (dgvReports != null && _reports.Count > 0) ApplyFilter();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            btnRefresh.IsEnabled = false;
            try { await LoadAsync(); }
            finally { btnRefresh.IsEnabled = true; }
        }

        // ==================== 入台账 ====================

        private async void BtnIngest_Click(object sender, RoutedEventArgs e)
        {
            List<AgentReport> selected = dgvReports.ItemsSource is IEnumerable<AgentReport> view
                ? view.Where(r => r.IsSelected && r.CanIngest).ToList()
                : new List<AgentReport>();

            if (selected.Count == 0)
            {
                MessageBox.Show("请至少勾选一条“待入库”的上报记录。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnIngest.IsEnabled = false;
            int added = 0, failed = 0;
            try
            {
                foreach (AgentReport report in selected)
                {
                    try
                    {
                        MachineDiscoveryResult? result = JsonSerializer.Deserialize<MachineDiscoveryResult>(report.Payload);
                        if (result == null || !result.Success) { failed++; continue; }

                        // 资产编号默认取主机名（与采集入库同一口径）；与台账编号冲突时追加后缀
                        string swNo = await ResolveUniqueSwNoAsync(
                            string.IsNullOrWhiteSpace(result.SwNo) ? result.HostName : result.SwNo);

                        // 字段映射与 AssetDiscoveryWindow 采集入库保持完全一致（同一入库通道）
                        bool ok = await _assetRepository.AddAssetWithSoftwareAsync(new Asset
                        {
                            SwNo = swNo,
                            Site = txtSite.Text.Trim(),
                            Department = string.Empty,
                            DeviceType = result.DeviceType,
                            Brand = result.Brand,
                            Model = result.Model,
                            OwnerName = result.OwnerName,
                            HostSN = result.HostSN,
                            HostName = result.HostName,
                            Processor = result.Processor,
                            RAM = result.RAM,
                            HardDisk = result.HardDisk,
                            OS = result.OS,
                            Antivirus = result.Antivirus,
                            IPAddress = result.IPAddress,
                            MacAddress = result.MacAddress,
                            DiskType = result.DiskInterfaceType,
                            DiskModel = result.DiskModel,
                            MemoryType = result.MemoryType,
                            MemorySlots = result.MemorySlots,
                            MemoryDetail = result.MemoryDetail,
                            Monitor = result.Monitor,
                            Battery = result.BatteryHealth,
                            LastBoot = result.LastBootTime,
                            DiskSerials = result.DiskSerials,
                            VideoController = result.VideoController,
                            InTune = result.InTune,
                            Automox = result.Automox,
                            AutomoxRemark = result.AutomoxRemark,
                            CanupgradeToWin11 = result.CanupgradeToWin11,
                            UpgradeToWin11Remark = result.UpgradeToWin11Remark,
                            BuyDate = string.Empty,
                            // 新采集设备默认「闲置」：与采集窗口/网络扫描入库默认口径一致
                            Status = AssetStatus.InStock
                        }, result.Software, CurrentUser.RealName ?? "Admin");

                        if (!ok) { failed++; continue; }

                        await _reportRepository.MarkIngestedAsync(report.ReportId, CurrentUser.RealName ?? "Admin");
                        await _reportRepository.TouchAssetAgentSeenAsync(swNo);
                        added++;
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        MessageBox.Show($"入库失败 {report.HostName}：{ex.Message}", "Agent 入库",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
            finally
            {
                btnIngest.IsEnabled = true;
                await LoadAsync();
                MessageBox.Show($"Agent 上报入库完成：新增 {added} · 失败 {failed}", "Agent 入库",
                    MessageBoxButton.OK, failed > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
            }
        }

        /// <summary>资产编号去重：已存在则追加 -A2/-A3…（SW_No 列宽 20，超长时截断主机名部分）</summary>
        private async Task<string> ResolveUniqueSwNoAsync(string swNo)
        {
            swNo = (swNo ?? string.Empty).Trim();
            if (swNo.Length == 0) swNo = "AGENT-" + DateTime.Now.ToString("HHmmss");
            if (swNo.Length > 20) swNo = swNo.Substring(0, 20);

            if (!await _assetRepository.IsSwNoExistsAsync(swNo)) return swNo;

            for (int i = 2; i <= 99; i++)
            {
                string suffix = "-A" + i;
                string candidate = swNo.Length + suffix.Length > 20
                    ? swNo.Substring(0, 20 - suffix.Length) + suffix
                    : swNo + suffix;
                if (!await _assetRepository.IsSwNoExistsAsync(candidate)) return candidate;
            }

            return swNo;
        }

        // ==================== GPO 部署包生成 ====================

        private void BtnDeploy_Click(object sender, RoutedEventArgs e)
        {
            AgentDeployOptionsWindow dialog = new AgentDeployOptionsWindow();
            if (dialog.ShowDialogCentered() != true) return;

            OpenFolderDialog folderDialog = new OpenFolderDialog
            {
                Title = "选择部署包输出目录（生成后整体拷贝到域共享）"
            };
            if (folderDialog.ShowDialog() != true) return;

            try
            {
                GenerateDeployPackage(folderDialog.FolderName, dialog.Options, out List<string> messages);
                MessageBox.Show(string.Join("\n", messages), "GPO 部署包",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("生成失败：" + ex.Message, "GPO 部署包",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 生成 GPO 部署包：ITAssetCollect.bat（模仿 CNBYG.bat：挂盘 → 本地运行 Agent → 卸盘）
        /// + agent.json 兜底配置 + 部署说明 + 拷贝已发布的 ITAssetAgent.exe。
        /// bat 以 UTF-8 BOM 写出并内置 chcp 65001，保证中文注释不乱码。
        /// </summary>
        private static void GenerateDeployPackage(string folder, AgentDeployOptions options, out List<string> messages)
        {
            Directory.CreateDirectory(folder);
            messages = new List<string>();
            Encoding utf8Bom = new UTF8Encoding(true);

            // 1) 登录脚本：挂载共享 → 本地运行 Agent（本地 WMI 采集，不受防火墙/DCOM/UAC 远程限制）→ 卸载
            string bat = $@"@echo off
chcp 65001 >nul
rem ============================================================
rem  IT 资产采集登录脚本（GPO：用户配置 → Windows 设置 → 脚本 → 登录）
rem  流程：挂载共享盘 → 本机运行采集 Agent → 卸载共享盘
rem  Agent 在客户端本地运行，读取本机 WMI/注册表无需远程权限。
rem ============================================================
setlocal
set ""SHARE={options.ShareUnc}""
set ""DRIVE={options.DriveLetter}""
set ""API={options.ApiUrl}""
set ""TOKEN={options.Token}""
set ""MODE={options.Mode}""

net use %DRIVE% ""%SHARE%"" >nul 2>&1
if errorlevel 1 goto :end

start """" /min /wait ""%DRIVE%\ITAssetAgent.exe"" --api %API% --token %TOKEN% --mode %MODE%

net use %DRIVE% /delete /y >nul 2>&1

:end
endlocal
exit /b 0
";
            File.WriteAllText(Path.Combine(folder, "ITAssetCollect.bat"), bat, utf8Bom);
            messages.Add("已生成 ITAssetCollect.bat（登录脚本）");

            // 2) 兜底配置：脚本未带参数直接运行 exe 时读取（与 exe 放同一共享目录）
            string agentJson = JsonSerializer.Serialize(new Dictionary<string, string>
            {
                ["ApiBaseUrl"] = options.ApiUrl,
                ["Token"] = options.Token,
                ["Mode"] = options.Mode
            }, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(Path.Combine(folder, "agent.json"), agentJson, utf8Bom);
            messages.Add("已生成 agent.json（Agent 兜底配置）");

            // 3) 部署说明
            string readme = $@"IT 资产采集 Agent 部署说明（GPO 登录脚本模式）
=============================================

一、共享文件夹
  1. 在文件服务器创建共享（本包默认：{options.ShareUnc}）。
  2. 共享权限：Domain Users 读取；NTFS 权限同样只读，防止客户端篡改 Agent。
  3. 将本目录下的 ITAssetAgent.exe、agent.json 拷贝到共享根目录。

二、接收服务
  1. 在服务器部署 ITAssetManager.Server（程序目录放 DbConnStr.local.txt 连接串）。
  2. 确认 appsettings.json 的 AgentToken 与本包脚本令牌一致。
  3. 服务器防火墙放行入站 TCP {options.ApiUrl.Split(':').Last()}。

三、域控 GPO 配置
  1. 打开 组策略管理 → 选择目标 OU → 创建/编辑 GPO。
  2. 用户配置 → 策略 → Windows 设置 → 脚本(登录/注销) → 登录。
  3. 添加脚本：将 ITAssetCollect.bat 复制到显示的脚本目录后选择。
  4. 策略生效后，用户下次登录即自动采集上报（静默最小化运行）。

四、验证
  1. 客户端：%LOCALAPPDATA%\ITAssetAgent\agent.log 查看采集日志。
  2. 主控端：WPF 主界面 → Agent 采集 控制台查看上报记录。

五、令牌更换
  同步修改：appsettings.json 的 AgentToken、共享中的 agent.json、登录脚本 TOKEN 变量。
";
            File.WriteAllText(Path.Combine(folder, "部署说明.txt"), readme, utf8Bom);
            messages.Add("已生成 部署说明.txt");

            // 4) 拷贝已发布的 Agent exe（未发布则提示，不阻断脚本生成）
            if (!string.IsNullOrWhiteSpace(options.AgentExePath) && File.Exists(options.AgentExePath))
            {
                File.Copy(options.AgentExePath, Path.Combine(folder, "ITAssetAgent.exe"), true);
                messages.Add("已拷贝 ITAssetAgent.exe");
            }
            else
            {
                messages.Add("注意：未找到已发布的 ITAssetAgent.exe，请先执行发布：\n" +
                             "dotnet publish ITAssetManager.Agent -c Release /p:PublishProfile=AgentFolder");
            }

            messages.Insert(0, "输出目录：" + folder);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();
    }
}
