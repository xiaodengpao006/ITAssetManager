using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace ITAssetManager
{
    /// <summary>
    /// 资产分类输入上下文（用于在采集阶段直接进行分类判决）
    /// </summary>
    public class AssetClassificationContext
    {
        public string HostName { get; set; } = string.Empty;
        public string IPAddress { get; set; } = string.Empty;
        public string MacAddress { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public ushort[]? ChassisTypes { get; set; }
        public HashSet<int>? OpenPorts { get; set; }
        public string SnmpDescr { get; set; } = string.Empty;
        public string WebTitle { get; set; } = string.Empty;
        public string ExistingDept { get; set; } = string.Empty;
        public string ExistingDeviceType { get; set; } = string.Empty;
    }

    /// <summary>
    /// 自动化分类判定决策结果
    /// </summary>
    public class ClassificationDecision
    {
        public string DeviceType { get; set; } = "台式电脑";
        public string NetworkMode { get; set; } = "办公网在线";
        public bool IsVirtual { get; set; }
        public string VirtualPlatform { get; set; } = "物理机";
        public int Confidence { get; set; } = 95;
        public string MatchedRuleName { get; set; } = "默认基线规则";
        public string? MatchedSubnetZone { get; set; }
    }

    /// <summary>
    /// 全球 IT 经理级企业资产自动化分类与 IPAM 网段联动决策引擎
    /// </summary>
    public static class AssetClassificationEngine
    {
        /// <summary>
        /// 基于存量 Asset 实体进行规则推断评决（供台账批量重分类与试运行 Dry-Run 调用）
        /// </summary>
        public static ClassificationDecision Evaluate(
            Asset asset,
            List<ClassificationRule> rules,
            List<SubnetZoneRule>? subnets = null)
        {
            var ctx = new AssetClassificationContext
            {
                HostName = asset.HostName ?? "",
                IPAddress = asset.IPAddress ?? "",
                MacAddress = asset.MacAddress ?? "",
                Manufacturer = asset.Brand ?? "",
                Model = asset.Model ?? "",
                ExistingDept = asset.Department ?? "",
                ExistingDeviceType = asset.DeviceType ?? "",
                ChassisTypes = GuessChassisTypes(asset.DeviceType)
            };

            return Evaluate(ctx, rules, subnets);
        }

        /// <summary>
        /// 基于探测上下文进行全量规则匹配判决
        /// </summary>
        public static ClassificationDecision Evaluate(
            AssetClassificationContext ctx,
            List<ClassificationRule> rules,
            List<SubnetZoneRule>? subnets = null)
        {
            var decision = new ClassificationDecision();

            // 1. IPAM 网段与安全区域先行判定
            SubnetZoneRule? matchedSubnet = null;
            if (!string.IsNullOrWhiteSpace(ctx.IPAddress) && subnets != null && subnets.Count > 0)
            {
                foreach (var s in subnets.Where(s => s.IsEnabled))
                {
                    if (IsInSubnet(ctx.IPAddress, s.SubnetCidr))
                    {
                        matchedSubnet = s;
                        decision.MatchedSubnetZone = s.ZoneName;
                        decision.NetworkMode = s.NetworkMode;
                        if (!string.IsNullOrEmpty(s.DefaultDeviceType))
                        {
                            decision.DeviceType = s.DefaultDeviceType;
                        }
                        break;
                    }
                }
            }

            // 2. 规则库多维优先匹配 (按 Priority 顺序求值)
            bool ruleMatched = false;
            foreach (var r in rules.Where(r => r.IsEnabled).OrderBy(r => r.Priority))
            {
                if (IsRuleMatch(ctx, r))
                {
                    ruleMatched = true;
                    decision.MatchedRuleName = r.RuleName;
                    decision.Confidence = r.Confidence;

                    if (!string.IsNullOrEmpty(r.TargetDeviceType))
                    {
                        decision.DeviceType = r.TargetDeviceType;
                    }

                    if (!string.IsNullOrEmpty(r.TargetNetworkMode))
                    {
                        // 若所在子网已明确指定为“生产网隔离”（如车间制造专网/工控专网），优先遵循空间物理隔离属性，防止车间网内设备被强制标记为办公网在线
                        if (matchedSubnet == null || matchedSubnet.NetworkMode != "生产网隔离" || r.TargetNetworkMode == "生产网隔离")
                        {
                            decision.NetworkMode = r.TargetNetworkMode;
                        }
                    }

                    if (r.TargetIsVirtual.HasValue)
                    {
                        decision.IsVirtual = r.TargetIsVirtual.Value;
                        decision.VirtualPlatform = r.TargetVirtualPlatform ?? (decision.IsVirtual ? "VM" : "物理机");
                    }
                    break;
                }
            }

            // 自动继承车间生产隔离：若设备所在部门属于车间生产/工程/品质/仓储等，且所在子网未明确指定为其它模式，自动派生网络模式为「生产网隔离」
            if (string.IsNullOrEmpty(decision.NetworkMode) || decision.NetworkMode == "办公网在线")
            {
                if (AssetStatusRepository.IsProductionDepartment(ctx.ExistingDept))
                {
                    decision.NetworkMode = "生产网隔离";
                }
            }

            // 3. 兜底策略与置信度校准
            if (!ruleMatched)
            {
                if (matchedSubnet != null)
                {
                    decision.MatchedRuleName = $"[IPAM网段映射] {matchedSubnet.ZoneName}";
                    decision.Confidence = 85;
                }
                else
                {
                    // 资产防护红线：若原始分类已为服务器/存储/网络设备，未匹配新规则时坚决保留原始分类，严禁降级为台式电脑
                    if (!string.IsNullOrWhiteSpace(ctx.ExistingDeviceType) &&
                        (ctx.ExistingDeviceType.Contains("服务") || ctx.ExistingDeviceType.Contains("网络") || ctx.ExistingDeviceType.Contains("存储")))
                    {
                        decision.DeviceType = ctx.ExistingDeviceType;
                        decision.MatchedRuleName = $"未匹配规则 (保持原有{ctx.ExistingDeviceType})";
                        decision.Confidence = 75;
                    }
                    else
                    {
                        decision.MatchedRuleName = "未匹配规则 (保持默认)";
                        decision.Confidence = 60;
                    }
                }
            }

            return decision;
        }

        /// <summary>
        /// 检验上下文是否满足指定分类规则的所有限制条件（AND 关系）
        /// </summary>
        public static bool IsRuleMatch(AssetClassificationContext ctx, ClassificationRule r)
        {
            // A. 网段限制
            if (!string.IsNullOrWhiteSpace(r.SubnetCidr))
            {
                if (!IsInSubnet(ctx.IPAddress, r.SubnetCidr)) return false;
            }

            // B. 厂商正则 (若 Brand 字段缺失，自动从 Model 复合推断厂商特征)
            if (!string.IsNullOrWhiteSpace(r.ManufacturerPattern))
            {
                string combined = $"{ctx.Manufacturer} {ctx.Model}".Trim();
                if (!RegexMatch(ctx.Manufacturer, r.ManufacturerPattern) && !RegexMatch(combined, r.ManufacturerPattern)) 
                    return false;
            }

            // C. 型号正则
            if (!string.IsNullOrWhiteSpace(r.ModelPattern))
            {
                if (!RegexMatch(ctx.Model, r.ModelPattern)) return false;
            }

            // D. 主机名正则
            if (!string.IsNullOrWhiteSpace(r.HostnamePattern))
            {
                if (!RegexMatch(ctx.HostName, r.HostnamePattern)) return false;
            }

            // E. MAC / OUI 前缀
            if (!string.IsNullOrWhiteSpace(r.MacOuiPattern))
            {
                if (!MacOuiMatch(ctx.MacAddress, r.MacOuiPattern)) return false;
            }

            // F. 开放端口
            if (!string.IsNullOrWhiteSpace(r.PortsPattern))
            {
                if (ctx.OpenPorts == null || !PortsMatch(ctx.OpenPorts, r.PortsPattern)) return false;
            }

            // G. 机箱类型 (ChassisTypes)
            if (!string.IsNullOrWhiteSpace(r.ChassisTypesPattern))
            {
                if (ctx.ChassisTypes == null || !ChassisMatch(ctx.ChassisTypes, r.ChassisTypesPattern)) return false;
            }

            // H. SNMP/Web 特征 (当规则设定了 SNMP 正则时，若上下文中采集到了 SNMP/Web，需验证匹配；若纯凭型号已精准匹配且无 SNMP 遥测，允许放行)
            if (!string.IsNullOrWhiteSpace(r.SnmpDescrPattern))
            {
                string combined = $"{ctx.SnmpDescr} {ctx.WebTitle}".Trim();
                if (!string.IsNullOrWhiteSpace(combined))
                {
                    if (!RegexMatch(combined, r.SnmpDescrPattern)) return false;
                }
                else if (string.IsNullOrWhiteSpace(r.ModelPattern) && string.IsNullOrWhiteSpace(r.ManufacturerPattern))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool RegexMatch(string input, string pattern)
        {
            if (string.IsNullOrWhiteSpace(input)) return false;
            try
            {
                return Regex.IsMatch(input, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            catch { return false; }
        }

        private static bool MacOuiMatch(string mac, string ouiPattern)
        {
            if (string.IsNullOrWhiteSpace(mac)) return false;
            string cleanMac = mac.Replace("-", ":").ToUpperInvariant();
            var list = ouiPattern.Split(new[] { '|', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var p in list)
            {
                string cleanPattern = p.Trim().Replace("-", ":").ToUpperInvariant();
                if (cleanMac.StartsWith(cleanPattern)) return true;
            }
            return false;
        }

        private static bool PortsMatch(HashSet<int> openPorts, string portsPattern)
        {
            var list = portsPattern.Split(new[] { '|', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var p in list)
            {
                if (int.TryParse(p.Trim(), out int portNum) && openPorts.Contains(portNum))
                    return true;
            }
            return false;
        }

        private static bool ChassisMatch(ushort[] chassisTypes, string pattern)
        {
            var list = pattern.Split(new[] { '|', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            var targetTypes = new HashSet<ushort>();
            foreach (var item in list)
            {
                if (ushort.TryParse(item.Trim(), out ushort val)) targetTypes.Add(val);
            }

            return chassisTypes.Any(t => targetTypes.Contains(t));
        }

        /// <summary>
        /// 判断 IPv4 是否属于指定 CIDR 网段（如 10.190.48.0/24）
        /// </summary>
        public static bool IsInSubnet(string ipAddress, string cidr)
        {
            if (string.IsNullOrWhiteSpace(ipAddress) || string.IsNullOrWhiteSpace(cidr)) return false;
            try
            {
                if (!IPAddress.TryParse(ipAddress.Trim(), out var ip)) return false;
                var parts = cidr.Trim().Split('/');
                if (parts.Length != 2) return false;
                if (!IPAddress.TryParse(parts[0], out var netIp)) return false;
                if (!int.TryParse(parts[1], out var prefixLength) || prefixLength < 0 || prefixLength > 32) return false;

                var ipBytes = ip.GetAddressBytes();
                var netBytes = netIp.GetAddressBytes();
                if (ipBytes.Length != 4 || netBytes.Length != 4) return false;

                uint ipInt = ((uint)ipBytes[0] << 24) | ((uint)ipBytes[1] << 16) | ((uint)ipBytes[2] << 8) | (uint)ipBytes[3];
                uint netInt = ((uint)netBytes[0] << 24) | ((uint)netBytes[1] << 16) | ((uint)netBytes[2] << 8) | (uint)netBytes[3];
                uint mask = prefixLength == 0 ? 0 : 0xFFFFFFFF << (32 - prefixLength);

                return (ipInt & mask) == (netInt & mask);
            }
            catch { return false; }
        }

        private static ushort[]? GuessChassisTypes(string? deviceType)
        {
            if (string.IsNullOrEmpty(deviceType)) return null;
            if (deviceType.Contains("笔记本")) return new ushort[] { 9, 10, 14 };
            if (deviceType.Contains("平板") || deviceType.Contains("Pad", StringComparison.OrdinalIgnoreCase) || deviceType.Contains("Tablet", StringComparison.OrdinalIgnoreCase))
                return new ushort[] { 30, 11, 31, 32 };
            if (deviceType.Contains("手机") || deviceType.Contains("PDA", StringComparison.OrdinalIgnoreCase) || deviceType.Contains("手持"))
                return new ushort[] { 11 };
            if (deviceType.Contains("一体")) return new ushort[] { 13 };
            if (deviceType.Contains("服务器") || deviceType.Contains("存储") || deviceType.Contains("NAS", StringComparison.OrdinalIgnoreCase)) return new ushort[] { 23, 17, 28 };
            if (deviceType.Contains("工控") || deviceType.Contains("IPC", StringComparison.OrdinalIgnoreCase)) return new ushort[] { 24, 3 };
            if (deviceType.Contains("台式") || deviceType.Contains("Desktop", StringComparison.OrdinalIgnoreCase)) return new ushort[] { 3, 4, 6, 7 };
            return null; // 对未知或特殊类型返回 null，坚决杜绝兜底为台式机 3 导致的全局误判
        }
    }
}
