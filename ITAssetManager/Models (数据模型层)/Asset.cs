using System;
using System.ComponentModel;

namespace ITAssetManager
{
    /// <summary>
    /// 资产主表实体类 (POCO)
    /// </summary>
    public class Asset
    {
        [DisplayName("资产编号")]
        public string SwNo { get; set; } = string.Empty;

        [DisplayName("厂区")]
        public string Site { get; set; } = string.Empty;

        [DisplayName("使用部门")]
        public string Department { get; set; } = string.Empty;

        [DisplayName("设备类型")]
        public string DeviceType { get; set; } = string.Empty;

        [DisplayName("品牌")]
        public string Brand { get; set; } = string.Empty;

        [DisplayName("型号")]
        public string Model { get; set; } = string.Empty;

        [DisplayName("序列号")]
        public string HostSN { get; set; } = string.Empty;

        [DisplayName("主机名")]
        public string HostName { get; set; } = string.Empty;

        [DisplayName("处理器")]
        public string Processor { get; set; } = string.Empty;

        [DisplayName("内存")]
        public string RAM { get; set; } = string.Empty;

        [DisplayName("硬盘")]
        public string HardDisk { get; set; } = string.Empty;

        [DisplayName("操作系统")]
        public string OS { get; set; } = string.Empty;

        [DisplayName("防毒软件")]
        public string Antivirus { get; set; } = string.Empty;

        [DisplayName("姓名")]
        public string OwnerName { get; set; } = string.Empty;

        [DisplayName("状态")]
        public string Status { get; set; } = string.Empty;

        [DisplayName("购买日期")]
        public string BuyDate { get; set; } = string.Empty;

        [DisplayName("最后修改时间")]
        public DateTime? UpdatedAt { get; set; }

        [Browsable(false)]
        public int IsDeleted { get; set; }

        [Browsable(false)]
        public DateTime? DeletedAt { get; set; }

        [Browsable(false)]
        public string DeviceTag => $"【{DeviceType} {Model} | 主机名:{HostName}】";
    }
}