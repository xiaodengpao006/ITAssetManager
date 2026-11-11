using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
namespace ITAssetManager
{
    /// <summary>
    /// 生产网与物理隔离设备绿色免安装巡检采集服务 (全球IT经理级离线资产治理架构)
    /// 功能：
    /// 1. 生成 U 盘随插即用绿色采集脚本（零安装、零依赖、纯原生 PowerShell/WMI 采集）
    /// 2. 批量解析并导入离线巡检 JSON 资产数据包，自动对账入库并刷新最后现场实物核验打卡
    /// </summary>
    public class OfflineAssetCollectorService
    {
        private readonly AssetRepository _assetRepository;

        public OfflineAssetCollectorService(AssetRepository? assetRepository = null)
        {
            _assetRepository = assetRepository ?? new AssetRepository();
        }

        /// <summary>
        /// 生成免安装 U 盘离线采集工具包脚本 (ITAsset_Collector.bat / collector.ps1)
        /// 支持在无网、隔离车间、工控机上双击运行，采集结果自动落盘在 U 盘 Audit_Results 目录
        /// </summary>
        public string GenerateOfflineCollectorScript()
        {
            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine("title 企业 IT 资产离线巡检绿色采集工具");
            sb.AppendLine("echo ===================================================================");
            sb.AppendLine("echo         企业 IT 资产与物理隔离工控机 - 离线合规巡检采集器");
            sb.AppendLine("echo ===================================================================");
            sb.AppendLine("echo [1/3] 正在探测本地硬件、出厂序列号与操作系统基线...");
            sb.AppendLine("");
            sb.AppendLine("set \"OUTDIR=%~dp0Audit_Results\"");
            sb.AppendLine("if not exist \"%OUTDIR%\" mkdir \"%OUTDIR%\"");
            sb.AppendLine("");
            sb.AppendLine("powershell.exe -NoProfile -ExecutionPolicy Bypass -Command \"& {");
            sb.AppendLine("  $cs = Get-CimInstance Win32_ComputerSystem;");
            sb.AppendLine("  $bios = Get-CimInstance Win32_BIOS;");
            sb.AppendLine("  $cpu = Get-CimInstance Win32_Processor | Select-Object -First 1;");
            sb.AppendLine("  $os = Get-CimInstance Win32_OperatingSystem;");
            sb.AppendLine("  $ram = [math]::Round(((Get-CimInstance Win32_PhysicalMemory | Measure-Object -Property Capacity -Sum).Sum / 1GB), 1);");
            sb.AppendLine("  $disks = (Get-CimInstance Win32_DiskDrive | ForEach-Object { $_.Model + ' (' + [math]::Round($_.Size/1GB) + 'GB)' }) -join '; ';");
            sb.AppendLine("  $sn = if ($bios.SerialNumber) { $bios.SerialNumber.Trim() } else { 'UNKNOWN-SN' };");
            sb.AppendLine("  $hostName = $env:COMPUTERNAME;");
            sb.AppendLine("  $ips = (Get-CimInstance Win32_NetworkAdapterConfiguration | Where-Object { $_.IPEnabled } | ForEach-Object { $_.IPAddress[0] }) -join '; ';");
            sb.AppendLine("  $macs = (Get-CimInstance Win32_NetworkAdapterConfiguration | Where-Object { $_.IPEnabled -and $_.MACAddress } | ForEach-Object { $_.MACAddress }) -join '; ';");
            sb.AppendLine("  $gpu = (Get-CimInstance Win32_VideoController | ForEach-Object { $_.Name }) -join '; ';");
            sb.AppendLine("");
            sb.AppendLine("  $data = [PSCustomObject]@{");
            sb.AppendLine("    CollectorVersion = '2.0-AirGapped';");
            sb.AppendLine("    CollectedAt = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss');");
            sb.AppendLine("    HostName = $hostName;");
            sb.AppendLine("    HostSN = $sn;");
            sb.AppendLine("    Brand = $cs.Manufacturer;");
            sb.AppendLine("    Model = $cs.Model;");
            sb.AppendLine("    Processor = $cpu.Name;");
            sb.AppendLine("    RAM = ($ram.ToString() + ' GB');");
            sb.AppendLine("    HardDisk = $disks;");
            sb.AppendLine("    OS = $os.Caption;");
            sb.AppendLine("    IPAddress = $ips;");
            sb.AppendLine("    MacAddress = $macs;");
            sb.AppendLine("    VideoController = $gpu;");
            sb.AppendLine("    NetworkMode = '生产网隔离';");
            sb.AppendLine("  };");
            sb.AppendLine("");
            sb.AppendLine("  $fileName = $hostName + '_' + $sn + '.asset.json';");
            sb.AppendLine("  $outPath = Join-Path $env:OUTDIR $fileName;");
            sb.AppendLine("  $data | ConvertTo-Json -Depth 3 | Set-Content -Path $outPath -Encoding UTF8;");
            sb.AppendLine("  Write-Host '[2/3] 采集成功！已生成离线核验证书包：' $fileName -ForegroundColor Green;");
            sb.AppendLine("}\"");
            sb.AppendLine("");
            sb.AppendLine("echo [3/3] 完成！请将 U 盘带回 IT 服务台导入本系统完成现场核验打卡。");
            sb.AppendLine("timeout /t 3 >nul");
            return sb.ToString();
        }

        /// <summary>
        /// 导出离线采集器套装到指定目录（通常为工程师的 U 盘根目录）
        /// </summary>
        public void ExportCollectorPackage(string targetDirectory)
        {
            Directory.CreateDirectory(targetDirectory);
            string scriptPath = Path.Combine(targetDirectory, "【双击采集生产网电脑】ITAsset_Collector.bat");
            File.WriteAllText(scriptPath, GenerateOfflineCollectorScript(), Encoding.GetEncoding(936)); // ANSI/GBK compatible BAT

            string resultsDir = Path.Combine(targetDirectory, "Audit_Results");
            Directory.CreateDirectory(resultsDir);

            string readmePath = Path.Combine(targetDirectory, "使用说明.txt");
            string readme = "【企业 IT 资产离线采集工具说明】\r\n\r\n" +
                            "1. 本工具用于生产网车间、物理隔离工控机、测试台架等无法联网设备的现场资产核验。\r\n" +
                            "2. 将本 U 盘插入目标电脑，双击运行【【双击采集生产网电脑】ITAsset_Collector.bat】即可，采集耗时约 2 秒。\r\n" +
                            "3. 采集完成后，结果将自动保存在 Audit_Results 文件夹内。\r\n" +
                            "4. 将 U 盘带回管理端，在资产系统主台账点击【数据工具 -> 导入离线资产采集包】即可一键入库并刷新现场核验打卡。";
            File.WriteAllText(readmePath, readme, Encoding.UTF8);
        }

        /// <summary>
        /// 导入单个离线巡检 JSON 数据包并完成台账对账与现场核验打卡
        /// </summary>
        public async Task<(bool Success, string Message)> ImportOfflinePackageAsync(string jsonFilePath, string operatorName)
        {
            if (!File.Exists(jsonFilePath))
                return (false, "文件不存在：" + jsonFilePath);

            try
            {
                string json = await File.ReadAllTextAsync(jsonFilePath);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                string hostSn = root.TryGetProperty("HostSN", out var pSn) ? pSn.GetString() ?? "" : "";
                string hostName = root.TryGetProperty("HostName", out var pName) ? pName.GetString() ?? "" : "";
                string mac = root.TryGetProperty("MacAddress", out var pMac) ? pMac.GetString() ?? "" : "";
                string brand = root.TryGetProperty("Brand", out var pBrand) ? pBrand.GetString() ?? "" : "";
                string model = root.TryGetProperty("Model", out var pModel) ? pModel.GetString() ?? "" : "";
                string cpu = root.TryGetProperty("Processor", out var pCpu) ? pCpu.GetString() ?? "" : "";
                string ram = root.TryGetProperty("RAM", out var pRam) ? pRam.GetString() ?? "" : "";
                string disk = root.TryGetProperty("HardDisk", out var pDisk) ? pDisk.GetString() ?? "" : "";
                string os = root.TryGetProperty("OS", out var pOs) ? pOs.GetString() ?? "" : "";
                string ip = root.TryGetProperty("IPAddress", out var pIp) ? pIp.GetString() ?? "" : "";
                string gpu = root.TryGetProperty("VideoController", out var pGpu) ? pGpu.GetString() ?? "" : "";

                // 按序列号或主机名匹配存量台账
                var existing = await _assetRepository.GetAssetByHostKeyAsync(hostName, hostSn, mac);

                if (existing != null)
                {
                    // 存量设备：更新硬件配置、模式置为生产网隔离、打卡现场核验
                    existing.Processor = !string.IsNullOrWhiteSpace(cpu) ? cpu : existing.Processor;
                    existing.RAM = !string.IsNullOrWhiteSpace(ram) ? ram : existing.RAM;
                    existing.HardDisk = !string.IsNullOrWhiteSpace(disk) ? disk : existing.HardDisk;
                    existing.OS = !string.IsNullOrWhiteSpace(os) ? os : existing.OS;
                    existing.IPAddress = !string.IsNullOrWhiteSpace(ip) ? ip : existing.IPAddress;
                    existing.VideoController = !string.IsNullOrWhiteSpace(gpu) ? gpu : existing.VideoController;
                    existing.NetworkMode = "生产网隔离";
                    existing.LastAuditDate = DateTime.Now;
                    existing.AuditOperator = operatorName;

                    await _assetRepository.UpdateAssetAsync(existing,
                        $"【离线现场核验打卡】通过 U 盘采集包对账核实，模式确认【生产网隔离】，硬件配置已同步刷新",
                        operatorName);

                    // 显式更新核验日期
                    await _assetRepository.BatchMarkAuditedAsync(new System.Collections.Generic.List<string> { existing.SwNo }, operatorName, "U盘离线采集核验");

                    return (true, $"已成功对账匹配资产【{existing.SwNo}】({existing.OwnerName})，已标记为【生产网隔离】并完成现场核验打卡！");
                }
                else
                {
                    // 新设备录入
                    string newSw = "SW-PRD-" + DateTime.Now.ToString("yyMMddHHmm");
                    var newAsset = new Asset
                    {
                        SwNo = newSw,
                        HostName = hostName,
                        HostSN = hostSn,
                        Brand = brand,
                        Model = model,
                        Processor = cpu,
                        RAM = ram,
                        HardDisk = disk,
                        OS = os,
                        IPAddress = ip,
                        MacAddress = mac,
                        VideoController = gpu,
                        Status = "在用",
                        Department = "生产车间",
                        OwnerName = "车间机台公用",
                        DeviceType = "工控机",
                        NetworkMode = "生产网隔离",
                        LastAuditDate = DateTime.Now,
                        AuditOperator = operatorName
                    };

                    await _assetRepository.AddAssetAsync(newAsset, operatorName);
                    return (true, $"检测到未录入的新工控设备，已自动登记为生产网隔离资产【{newSw}】({hostName}) 并完成建档打卡！");
                }
            }
            catch (Exception ex)
            {
                return (false, "解析导入失败：" + ex.Message);
            }
        }
    }
}
