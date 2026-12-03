using System;
using System.ComponentModel;

namespace ITAssetManager
{
    /// <summary>
    /// 网络设备配置文件版本实体类 (POCO)
    /// </summary>
    public class NetworkDeviceConfig
    {
        [DisplayName("配置ID")]
        public int ConfigId { get; set; }

        [DisplayName("设备资产编号")]
        public string SwNo { get; set; } = string.Empty;

        [DisplayName("设备IP")]
        public string IPAddress { get; set; } = string.Empty;

        [Browsable(false)]
        public string DeviceIp { get => IPAddress; set => IPAddress = value; }

        [DisplayName("配置类型")]
        public string ConfigType { get; set; } = "running-config"; // running-config / startup-config / routing-table

        [DisplayName("版本标签")]
        public string VersionTag { get; set; } = string.Empty;

        [Browsable(false)]
        public string VersionLabel { get => VersionTag; set => VersionTag = value; }

        [DisplayName("配置文本")]
        public string ConfigText { get; set; } = string.Empty;

        [DisplayName("文件校验哈希")]
        public string FileHash { get; set; } = string.Empty;

        [Browsable(false)]
        public string ConfigHash { get => FileHash; set => FileHash = value; }

        [DisplayName("备份时间")]
        public DateTime BackupTime { get; set; } = DateTime.Now;

        [DisplayName("操作人")]
        public string Operator { get; set; } = string.Empty;

        [DisplayName("备注说明")]
        public string Remark { get; set; } = string.Empty;

        [Browsable(false)]
        public int LineCount => string.IsNullOrEmpty(ConfigText) ? 0 : ConfigText.Split('\n').Length;

        [Browsable(false)]
        public string SizeDisplay
        {
            get
            {
                if (string.IsNullOrEmpty(ConfigText)) return "0 B";
                int bytes = System.Text.Encoding.UTF8.GetByteCount(ConfigText);
                return bytes < 1024 ? $"{bytes} B" : $"{bytes / 1024.0:F1} KB";
            }
        }
    }
}
