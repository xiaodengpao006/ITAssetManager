using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace ITAssetManager
{
    /// <summary>
    /// 企业自动化分类规则 (对应 Classification_Rules 表)
    /// </summary>
    public class ClassificationRule
    {
        [DisplayName("规则ID")]
        public int RuleId { get; set; }

        [DisplayName("规则名称")]
        public string RuleName { get; set; } = string.Empty;

        [DisplayName("优先级")]
        public int Priority { get; set; } = 100;

        [DisplayName("已启用")]
        public bool IsEnabled { get; set; } = true;

        [DisplayName("说明描述")]
        public string Description { get; set; } = string.Empty;

        // ---------- 条件匹配组合 (AND 关系，留空表示不限制) ----------

        [DisplayName("IP/网段CIDR")]
        public string? SubnetCidr { get; set; }

        [DisplayName("厂商正则")]
        public string? ManufacturerPattern { get; set; }

        [DisplayName("型号正则")]
        public string? ModelPattern { get; set; }

        [DisplayName("主机名正则")]
        public string? HostnamePattern { get; set; }

        [DisplayName("MAC/OUI前缀")]
        public string? MacOuiPattern { get; set; }

        [DisplayName("开放端口")]
        public string? PortsPattern { get; set; }

        [DisplayName("机箱代码")]
        public string? ChassisTypesPattern { get; set; }

        [DisplayName("SNMP/Web特征")]
        public string? SnmpDescrPattern { get; set; }

        // ---------- 执行决策动作 (触发后赋予的资产属性) ----------

        [DisplayName("目标设备类型")]
        public string? TargetDeviceType { get; set; }

        [DisplayName("目标网络模式")]
        public string? TargetNetworkMode { get; set; }

        [DisplayName("是否虚拟机")]
        public bool? TargetIsVirtual { get; set; }

        [DisplayName("虚拟化平台")]
        public string? TargetVirtualPlatform { get; set; }

        [DisplayName("置信度")]
        public int Confidence { get; set; } = 95;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        /// <summary>UI 界面徽章摘要</summary>
        public string ActionSummary
        {
            get
            {
                var list = new List<string>();
                if (!string.IsNullOrEmpty(TargetDeviceType)) list.Add($"类型:{TargetDeviceType}");
                if (!string.IsNullOrEmpty(TargetNetworkMode)) list.Add($"网络:{TargetNetworkMode}");
                if (TargetIsVirtual == true) list.Add($"虚机:{TargetVirtualPlatform ?? "VM"}");
                return string.Join(" | ", list);
            }
        }
    }

    /// <summary>
    /// IPAM 网段与安全区域空间映射规则 (对应 Subnet_Zone_Rules 表)
    /// </summary>
    public class SubnetZoneRule
    {
        [DisplayName("网段ID")]
        public int SubnetId { get; set; }

        [DisplayName("网段 CIDR")]
        public string SubnetCidr { get; set; } = string.Empty;

        [DisplayName("区域名称")]
        public string ZoneName { get; set; } = string.Empty;

        [DisplayName("所属厂区")]
        public string Site { get; set; } = string.Empty;

        [DisplayName("所属部门")]
        public string Dept { get; set; } = string.Empty;

        [DisplayName("网络属性")]
        public string NetworkMode { get; set; } = "办公网在线";

        [DisplayName("默认设备类型")]
        public string DefaultDeviceType { get; set; } = "台式电脑";

        [DisplayName("安全等级")]
        public string SecurityLevel { get; set; } = "受限隔离";

        [DisplayName("备注")]
        public string Remark { get; set; } = string.Empty;

        [DisplayName("已启用")]
        public bool IsEnabled { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    /// <summary>
    /// 自动化分类试运行 (Dry-Run) 结果集
    /// </summary>
    public class ClassificationDryRunResult
    {
        public int TotalEvaluated { get; set; }
        public int MatchedCount { get; set; }
        public int ChangedCount { get; set; }
        public int UnchangedCount => TotalEvaluated - ChangedCount;
        public int VirtualCount { get; set; }
        public int IndustrialCount { get; set; }
        public int ShadowItCount { get; set; }

        public List<ClassificationChangeItem> Changes { get; set; } = new();
    }

    /// <summary>
    /// 资产分类变更模拟条目
    /// </summary>
    public class ClassificationChangeItem
    {
        public string SwNo { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string IPAddress { get; set; } = string.Empty;
        public string MacAddress { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string Dept { get; set; } = string.Empty;

        public string OldDeviceType { get; set; } = string.Empty;
        public string NewDeviceType { get; set; } = string.Empty;

        public string OldNetworkMode { get; set; } = string.Empty;
        public string NewNetworkMode { get; set; } = string.Empty;

        public bool OldIsVirtual { get; set; }
        public bool NewIsVirtual { get; set; }

        public string OldPlatform { get; set; } = "物理机";
        public string NewPlatform { get; set; } = "物理机";

        public string MatchedRuleName { get; set; } = "默认未匹配";
        public int Confidence { get; set; } = 100;

        public bool HasChanged =>
            OldDeviceType != NewDeviceType ||
            OldNetworkMode != NewNetworkMode ||
            OldIsVirtual != NewIsVirtual ||
            OldPlatform != NewPlatform;

        public string ChangeSummary
        {
            get
            {
                if (!HasChanged) return "无变动 (保持当前)";
                var diffs = new List<string>();
                if (OldDeviceType != NewDeviceType) diffs.Add($"类型:[{OldDeviceType}]→[{NewDeviceType}]");
                if (OldNetworkMode != NewNetworkMode) diffs.Add($"模式:[{OldNetworkMode}]→[{NewNetworkMode}]");
                if (OldIsVirtual != NewIsVirtual) diffs.Add($"虚机:[{OldIsVirtual}]→[{NewIsVirtual}]");
                return string.Join("; ", diffs);
            }
        }
    }
}
