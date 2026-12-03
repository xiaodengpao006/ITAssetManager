using System;
using System.ComponentModel;

namespace ITAssetManager
{
    /// <summary>
    /// IT 资产运行风险与异常预警排查项目
    /// </summary>
    public class AssetAnomalyItem
    {
        [DisplayName("资产编号")]
        public string SwNo { get; set; } = string.Empty;

        [DisplayName("资产名称")]
        public string AssetName { get; set; } = string.Empty;

        [DisplayName("主机名")]
        public string HostName { get; set; } = string.Empty;

        [DisplayName("使用人")]
        public string OwnerName { get; set; } = string.Empty;

        [DisplayName("部门")]
        public string Department { get; set; } = string.Empty;

        [DisplayName("厂区")]
        public string Site { get; set; } = string.Empty;

        [DisplayName("设备类型")]
        public string DeviceType { get; set; } = string.Empty;

        [DisplayName("品牌型号")]
        public string Model { get; set; } = string.Empty;

        [DisplayName("配置概要")]
        public string HardwareSpec { get; set; } = string.Empty;

        [DisplayName("IP地址")]
        public string IPAddress { get; set; } = string.Empty;

        [DisplayName("异常类别")]
        public string AnomalyCategory { get; set; } = string.Empty; // 长久离线/疑似闲置 / 维保临期预警 / 频繁报修老弱机 / 低配卡顿在用机 / 无责任人悬空

        [DisplayName("风险等级")]
        public string RiskLevel { get; set; } = "警告"; // 高危 / 警告 / 关注

        [DisplayName("风险成因")]
        public string RiskDescription { get; set; } = string.Empty;

        [DisplayName("建议处置措施")]
        public string SuggestedAction { get; set; } = string.Empty;

        [DisplayName("最后活动时间")]
        public DateTime? LastActiveTime { get; set; }

        [Browsable(false)]
        public string BadgeBg => RiskLevel switch
        {
            "高危" => "#25EF4444",
            "警告" => "#25F59E0B",
            _ => "#253B82F6"
        };

        [Browsable(false)]
        public string BadgeFg => RiskLevel switch
        {
            "高危" => "#EF4444",
            "警告" => "#F59E0B",
            _ => "#3B82F6"
        };
    }
}
