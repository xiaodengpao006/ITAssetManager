using System.Text.Json;
using ITAssetManager;

namespace ITAssetManager.Server.Services
{
    /// <summary>
    /// Agent 上报入库规则：
    /// 1) 反序列化采集 JSON（与 MachineDiscoveryResult 对齐）；
    /// 2) 原始 JSON 落 Agent_Reports 暂存表（审计与重放）；
    /// 3) 台账已有机器（序列号 → 主机名匹配）→ 自动刷新动态字段 + Agent 心跳；
    /// 4) 新机器 → 仅留暂存表，待 WPF Agent 控制台人工审核入台账（防脏数据污染台账）。
    /// </summary>
    public class AgentReportService
    {
        private readonly AgentReportRepository _reportRepository = new AgentReportRepository();
        private readonly AssetRepository _assetRepository = new AssetRepository();

        /// <summary>处理一条 Agent 上报，返回是否受理与结果描述</summary>
        public async Task<(bool Ok, string Message)> HandleReportAsync(string payload, string sourceIp)
        {
            MachineDiscoveryResult? result;
            try
            {
                result = JsonSerializer.Deserialize<MachineDiscoveryResult>(payload);
            }
            catch (JsonException ex)
            {
                return (false, "JSON 解析失败：" + ex.Message);
            }

            if (result == null || !result.Success)
            {
                return (false, "非采集成功的上报结果，已拒绝。");
            }

            // 1) 原始 JSON 落暂存表（即使后续匹配失败也不丢数据）
            await _reportRepository.InsertReportAsync(
                result.HostName, result.HostSN, result.IPAddress, payload, sourceIp);

            // 2) 按机器身份匹配台账：序列号优先，其次主机名（与采集入库同一优先级）
            Asset? existing = await _assetRepository.GetAssetByHostKeyAsync(result.HostName, result.HostSN);
            if (existing == null)
            {
                return (true, $"新机器 {result.HostName} 已登记，待人工审核入库。");
            }

            // 3) 已知资产：刷新动态字段（IP/MAC/硬盘类型/显示器/电池/开机时间/硬盘序列号/显卡/内存与硬盘精细规格/实机遥测）
            await _assetRepository.UpdateDiscoveryExtrasAsync(
                existing.SwNo, result.IPAddress, result.MacAddress, result.DiskInterfaceType,
                result.Monitor, result.BatteryHealth, result.LastBootTime, "Agent",
                result.DiskSerials, result.VideoController,
                result.MemoryType, result.MemoryDetail, result.MemorySlots, result.DiskModel,
                result.SsdRemainingLifePercent, result.BsodCount30d, result.PrimaryUser14d);

            // 使用人有变化时同步台账责任人姓名（Agent 每次登录都能拿到最新登录用户）
            if (!string.IsNullOrWhiteSpace(result.OwnerName) &&
                !string.Equals(result.OwnerName, existing.OwnerName, StringComparison.Ordinal))
            {
                await _assetRepository.UpdateOwnerAsync(existing.SwNo, result.OwnerName, "Agent");
                await SqlHelper.WriteLogAsync(existing.SwNo, "Agent 刷新",
                    $"使用人变化 [{existing.OwnerName}] → [{result.OwnerName}]（IP:{result.IPAddress}）", "Agent");
            }

            // 4) Agent 心跳：台账“最近上报时间” + 网络心跳（Agent 上报即证明设备真实在线，纳入状态机失联判定权威口径）
            await _reportRepository.TouchAssetAgentSeenAsync(existing.SwNo);
            await _assetRepository.TouchAssetNetworkSeenAsync(existing.SwNo);

            // 4.1) 状态机联动（与手动采集入库路径对齐）：通电自愈激活 / 报废非法复活拦截
            try
            {
                await AssetStatusAutomationEngine.Instance.OnDeviceOnlineDiscoveredAsync(
                    existing.SwNo, existing.Status, result.IPAddress,
                    result.OwnerName ?? existing.OwnerName, "Agent");
            }
            catch (Exception ex)
            {
                // 状态联动失败不阻断 Agent 上报主流程
                Console.WriteLine("Agent 上报状态机联动异常: " + ex.Message);
            }

            // 5) 同步已安装软件与生成变更流水（新装/卸载履历）
            SoftwareRepository softRepo = new SoftwareRepository();
            if (result.Software != null && result.Software.Count > 0)
            {
                await softRepo.SyncSoftwareAsync(existing.SwNo, result.Software);
            }

            // 6) 同步系统补丁与终端安全健康度
            if (result.Hotfixes != null && result.Hotfixes.Count > 0)
            {
                await softRepo.SyncHotfixesAsync(existing.SwNo, result.Hotfixes);
            }

            if (result.SecurityHealth != null && !string.IsNullOrWhiteSpace(result.SecurityHealth.AntivirusProduct))
            {
                await softRepo.SyncSecurityHealthAsync(existing.SwNo, result.SecurityHealth);
            }

            return (true, $"已知资产 {existing.SwNo} 已刷新。");
        }
    }
}
