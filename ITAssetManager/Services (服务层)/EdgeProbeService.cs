using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 分布式边缘探针网络协调服务 (Edge Probe Network Orchestration Service)
    /// 解决痛点：
    /// 1. 突破下一代防火墙（NGFW）跨网段阻断，由常驻内网的轻量探针就近内网嗅探；
    /// 2. 7x24 小时后台自治，定时扫描并上传边缘遥测数据；
    /// 3. 中央调度中心统一下发巡检策略与网段。
    /// </summary>
    public class EdgeProbeService
    {
        private readonly EdgeProbeRepository _probeRepo;
        private readonly AssetRepository _assetRepo;

        public EdgeProbeService(EdgeProbeRepository? probeRepo = null, AssetRepository? assetRepo = null)
        {
            _probeRepo = probeRepo ?? new EdgeProbeRepository();
            _assetRepo = assetRepo ?? new AssetRepository();
        }

        /// <summary>
        /// 获取全网活跃探针节点状态
        /// </summary>
        public async Task<List<EdgeProbeNode>> GetProbeNodesAsync()
        {
            return await _probeRepo.GetAllProbesAsync();
        }

        /// <summary>
        /// 接收探针心跳报告
        /// </summary>
        public async Task<bool> RecordProbeHeartbeatAsync(EdgeProbeHeartbeatPayload payload)
        {
            if (string.IsNullOrWhiteSpace(payload.ProbeId)) return false;
            return await _probeRepo.UpsertHeartbeatAsync(payload);
        }

        /// <summary>
        /// 接收探针边缘巡检遥测数据并自动合流资产
        /// </summary>
        public async Task<(int Total, int NewCount, int UpdatedCount)> IngestProbeTelemetryAsync(EdgeProbeTelemetryPayload telemetry)
        {
            if (telemetry == null || telemetry.DiscoveredHosts == null || telemetry.DiscoveredHosts.Count == 0)
                return (0, 0, 0);

            int newCount = 0;
            int updatedCount = 0;

            foreach (var host in telemetry.DiscoveredHosts)
            {
                try
                {
                    var existing = await _assetRepo.GetAssetByHostKeyAsync(host.HostName, host.HostSN, host.MacAddress);
                    if (existing != null)
                    {
                        // 刷新 IP 与 在网状态
                        if (!string.IsNullOrWhiteSpace(host.IPAddress)) existing.IPAddress = host.IPAddress;
                        if (!string.IsNullOrWhiteSpace(host.OS)) existing.OS = host.OS;
                        await _assetRepo.UpdateAssetAsync(existing, $"【边缘探针】来自探针[{telemetry.ProbeId}]的周期巡检自动更新", "EdgeProbeDaemon");

                        // 探针遥测证明设备在线：刷新网络心跳并触发状态机联动（与手动采集/Agent 路径对齐）
                        await _assetRepo.TouchAssetNetworkSeenAsync(existing.SwNo);
                        try
                        {
                            await AssetStatusAutomationEngine.Instance.OnDeviceOnlineDiscoveredAsync(
                                existing.SwNo, existing.Status, host.IPAddress,
                                existing.OwnerName, "EdgeProbeDaemon");
                        }
                        catch (Exception ex)
                        {
                            AppLogger.Warn("EdgeProbeService 状态机联动异常", ex);
                        }
                        updatedCount++;
                    }
                    else
                    {
                        // 发现新接入设备：附加 4 位随机十六进制后缀消除同秒多设备主键冲突
                        string newSw = $"SW-EDGE-{DateTime.Now:yyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
                        var newAsset = new Asset
                        {
                            SwNo = newSw,
                            HostName = host.HostName,
                            HostSN = host.HostSN,
                            Brand = host.Brand,
                            Model = host.Model,
                            Processor = host.Processor,
                            RAM = host.RAM,
                            HardDisk = host.HardDisk,
                            OS = host.OS,
                            IPAddress = host.IPAddress,
                            MacAddress = host.MacAddress,
                            Status = "在用",
                            Department = "边缘探针发现",
                            OwnerName = "自动捕获设备",
                            DeviceType = !string.IsNullOrWhiteSpace(host.DeviceType) ? host.DeviceType : "台式机",
                            NetworkMode = "生产网隔离"
                        };
                        await _assetRepo.AddAssetAsync(newAsset, "EdgeProbeDaemon");
                        newCount++;
                    }
                }
                catch
                {
                    // 容错单台跳过
                }
            }

            return (telemetry.DiscoveredHosts.Count, newCount, updatedCount);
        }

        /// <summary>
        /// 向指定边缘探针分发扫描任务
        /// </summary>
        public async Task<int> DispatchScanTaskAsync(string probeId, string subnet, string mode)
        {
            return await _probeRepo.CreateTaskAsync(probeId, subnet, mode);
        }
    }
}
