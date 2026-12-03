using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 全网非电脑设备综合智能体检与 Zabbix 触发器告警引擎：
    /// 涵盖打印机耗材极低、卡纸缺纸、交换机端口错包、端口高负载、设备失联及意外重启等指标检测，
    /// 自动输出整网健康评分（0-100）并打通一键生成报修工单。
    /// </summary>
    public static class NetworkAuditService
    {
        /// <summary>
        /// 执行全网非电脑设备并发智能体检
        /// </summary>
        public static async Task<NetworkAuditReport> RunAuditAsync(
            List<NetworkDeviceTarget>? devices,
            CancellationToken ct = default)
        {
            var report = new NetworkAuditReport
            {
                TotalDevices = devices?.Count ?? 0,
                AuditTime = DateTime.Now
            };

            if (devices == null || devices.Count == 0)
            {
                report.HealthScore = 100;
                return report;
            }

            var alerts = new List<NetworkAuditItem>();
            using var semaphore = new SemaphoreSlim(8);

            var tasks = devices.Select(async item =>
            {
                await semaphore.WaitAsync(ct);
                try
                {
                    ct.ThrowIfCancellationRequested();

                    // 维护中的设备跳过告警体检，避免维护窗口触发误报
                    if (string.Equals(item.NetStatus, NetStatus.Maintenance, StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }

                    string ip = NetworkDiagnosticsService.FirstIp(item.IpAddress);
                    if (string.IsNullOrEmpty(ip))
                    {
                        lock (alerts)
                        {
                            alerts.Add(new NetworkAuditItem
                            {
                                SwNo = item.SwNo,
                                DeviceName = item.AssetName,
                                DeviceType = item.DeviceType,
                                Location = item.LocationDisplay,
                                Severity = "常规提示",
                                Category = "信息缺失",
                                Description = "未登记管理 IP 地址，系统无法执行实时 SNMP 智能巡检与链路发现。",
                                CanCreateWorkOrder = false
                            });
                        }
                        return;
                    }

                    string snmpCommunity = string.IsNullOrWhiteSpace(item.SnmpCommunity) ? "public" : item.SnmpCommunity;
                    int snmpPort = item.SnmpPort > 0 ? item.SnmpPort : 161;

                    // 1. 连通性基础检测（已知离线设备直接记录告警，否则执行实时 Ping 与端口检测）
                    bool isOffline = item.NetStatus == "离线";
                    if (!isOffline)
                    {
                        var pingResult = await NetworkDiagnosticsService.CheckAsync(ip, new[] { 80, 443, 22 }, ct);
                        isOffline = (pingResult.Status == "离线");
                    }

                    if (isOffline)
                    {
                        lock (alerts)
                        {
                            alerts.Add(new NetworkAuditItem
                            {
                                SwNo = item.SwNo,
                                DeviceName = item.AssetName,
                                DeviceType = item.DeviceType,
                                IpAddress = ip,
                                Location = item.LocationDisplay,
                                Severity = "高危故障",
                                Category = "通信失联",
                                Description = $"设备持续离线失联（ICMP Ping 与常见服务端口均无响应），可能已断电或网络中断！",
                                CanCreateWorkOrder = true
                            });
                        }
                        return;
                    }

                    // 2. 打印机专属 Zabbix 触发器
                    if (item.DeviceType.Contains("打印") || item.AssetName.Contains("打印"))
                    {
                        var pData = await PrinterSnmpService.QueryPrinterAsync(ip, snmpCommunity, snmpPort, 2000, ct);
                        if (pData.Success)
                        {
                            // 硬件告警检测 (卡纸/缺纸)
                            foreach (var a in pData.Alerts)
                            {
                                bool isCritical = a.Contains("卡纸") || a.Contains("门");
                                lock (alerts)
                                {
                                    alerts.Add(new NetworkAuditItem
                                    {
                                        SwNo = item.SwNo,
                                        DeviceName = item.AssetName,
                                        DeviceType = item.DeviceType,
                                        IpAddress = ip,
                                        Location = item.LocationDisplay,
                                        Severity = isCritical ? "高危故障" : "中危预警",
                                        Category = "硬件故障",
                                        Description = $"打印机硬件告警：{a}（当前屏幕提示：{pData.ScreenText}）",
                                        CanCreateWorkOrder = true
                                    });
                                }
                            }

                            // 耗材余量告警（区分消耗型碳粉与回收型废粉仓，避免空废粉盒误报 0% 耗尽）
                            foreach (var s in pData.Supplies)
                            {
                                if (s.IsEmpty)
                                {
                                    lock (alerts)
                                    {
                                        alerts.Add(new NetworkAuditItem
                                        {
                                            SwNo = item.SwNo,
                                            DeviceName = item.AssetName,
                                            DeviceType = item.DeviceType,
                                            IpAddress = ip,
                                            Location = item.LocationDisplay,
                                            Severity = "高危故障",
                                            Category = "耗材告警",
                                            Description = s.IsReceptacle
                                                ? $"废粉仓已满：[{s.Name}] 已达 100%，请立即清理或更换！"
                                                : $"耗材耗尽：[{s.Name}] 当前余量 0%，请立即更换！",
                                            CanCreateWorkOrder = true
                                        });
                                    }
                                }
                                else if (s.IsLow)
                                {
                                    lock (alerts)
                                    {
                                        alerts.Add(new NetworkAuditItem
                                        {
                                            SwNo = item.SwNo,
                                            DeviceName = item.AssetName,
                                            DeviceType = item.DeviceType,
                                            IpAddress = ip,
                                            Location = item.LocationDisplay,
                                            Severity = "中危预警",
                                            Category = "耗材告警",
                                            Description = s.IsReceptacle
                                                ? $"废粉仓将满预警：[{s.Name}] 已使用 {s.Percent}%，请提前备料更换。"
                                                : $"耗材低余量预警：[{s.Name}] 仅剩 {s.Percent}%，请提前采购备料。",
                                            CanCreateWorkOrder = true
                                        });
                                    }
                                }
                            }
                        }
                    }

                    // 3. 交换机/路由器专属 Zabbix 触发器
                    if (item.DeviceType.Contains("交换") || item.DeviceType.Contains("路由") || item.AssetName.Contains("交换") || item.AssetName.Contains("路由"))
                    {
                        var swData = await SwitchSnmpService.QuerySwitchAsync(ip, snmpCommunity, snmpPort, 2500, ct);
                        if (swData.Success)
                        {
                            // 端口利用率高负载报警 (>85%)
                            if (swData.TotalPorts > 0 && swData.PortUtilization >= 85.0)
                            {
                                lock (alerts)
                                {
                                    alerts.Add(new NetworkAuditItem
                                    {
                                        SwNo = item.SwNo,
                                        DeviceName = item.AssetName,
                                        DeviceType = item.DeviceType,
                                        IpAddress = ip,
                                        Location = item.LocationDisplay,
                                        Severity = "中危预警",
                                        Category = "容量告急",
                                        Description = $"交换机网口利用率过高（{swData.PortUtilizationDisplay}），空闲端口仅剩 {swData.DownPorts} 口，建议规划扩容。",
                                        CanCreateWorkOrder = false
                                    });
                                }
                            }

                            // 物理端口错包检查
                            var errorPorts = swData.Ports.Where(p => p.InErrors > 50 || p.OutErrors > 50).ToList();
                            if (errorPorts.Count > 0)
                            {
                                string portNames = string.Join("、", errorPorts.Take(3).Select(p => $"{p.PortName}(错包:{p.InErrors + p.OutErrors})"));
                                lock (alerts)
                                {
                                    alerts.Add(new NetworkAuditItem
                                    {
                                        SwNo = item.SwNo,
                                        DeviceName = item.AssetName,
                                        DeviceType = item.DeviceType,
                                        IpAddress = ip,
                                        Location = item.LocationDisplay,
                                        Severity = "中危预警",
                                        Category = "端口异常",
                                        Description = $"发现 {errorPorts.Count} 个物理网口发生收发错包（{portNames}），可能存在物理网线老化、虚接或电磁干扰！",
                                        CanCreateWorkOrder = true
                                    });
                                }
                            }
                        }
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    lock (alerts)
                    {
                        alerts.Add(new NetworkAuditItem
                        {
                            SwNo = item.SwNo,
                            DeviceName = item.AssetName,
                            DeviceType = item.DeviceType,
                            IpAddress = item.IpAddress,
                            Location = item.LocationDisplay,
                            Severity = "常规提示",
                            Category = "检测受阻",
                            Description = $"智能巡检过程捕获到异常：{ex.Message}",
                            CanCreateWorkOrder = false
                        });
                    }
                }
                finally
                {
                    semaphore.Release();
                }
            });

            await Task.WhenAll(tasks);

            // 4. 计算整网健康分与统计指标
            int deductions = 0;
            foreach (var a in alerts)
            {
                if (a.Severity == "高危故障") deductions += 15;
                else if (a.Severity == "中危预警") deductions += 5;
                else deductions += 1;
            }

            report.HealthScore = Math.Max(0, 100 - deductions);
            report.Alerts = alerts.OrderBy(a => a.Severity == "高危故障" ? 0 : (a.Severity == "中危预警" ? 1 : 2)).ToList();

            var troubledSwNos = alerts.Where(a => a.Severity != "常规提示").Select(a => a.SwNo).Distinct().ToHashSet();
            var criticalSwNos = alerts.Where(a => a.Severity == "高危故障").Select(a => a.SwNo).Distinct().ToHashSet();

            report.CriticalDevices = criticalSwNos.Count;
            report.WarningDevices = troubledSwNos.Count - report.CriticalDevices;
            report.HealthyDevices = Math.Max(0, report.TotalDevices - troubledSwNos.Count);

            return report;
        }
    }
}
