using System;

namespace ITAssetManager
{
    public static class AssetStatus
    {
        /// <summary>在用</summary>
        public const string InUse = "在用";

        /// <summary>闲置（含库存）</summary>
        public const string InStock = "闲置";

        /// <summary>备用</summary>
        public const string Spare = "备用";

        /// <summary>维修中</summary>
        public const string InRepair = "维修中";

        /// <summary>借出</summary>
        public const string Borrowed = "借出";

        /// <summary>报废</summary>
        public const string Retired = "报废";

        /// <summary>全部规范资产状态</summary>
        public static readonly string[] All = { InUse, InStock, Spare, InRepair, Borrowed, Retired };

        /// <summary>
        /// 旧英文状态 → 规范中文值的启动迁移映射（幂等）。
        /// 存量库中的英文状态值由 EnsureSchemaAsync / EnsureDictAsync 一次性映射为中文；
        /// KPI 统计、筛选、行染色均已兼容中英双语，迁移后全链路自动生效。
        /// </summary>
        public static readonly (string Old, string New)[] LegacyMappings =
        {
            ("In Use", "在用"),
            ("In Stock", "闲置"),
            ("Spare", "备用"),
            ("In Repair", "维修中"),
            ("Borrowed", "借出"),
            ("Retired", "报废")
        };
    }

    /// <summary>
    /// 设备类型规范值（中文统一口径）。新增/编辑窗体下拉、主窗体筛选、批量导入模板均以此为准。
    /// 旧库中遗留的英文值（Desktop/Laptop/Monitor/Server）由 EnsureSchemaAsync 启动时一次性映射。
    /// </summary>
    public static class AssetDeviceTypes
    {
        /// <summary>台式电脑</summary>
        public const string Desktop = "台式电脑";

        /// <summary>笔记本电脑</summary>
        public const string Laptop = "笔记本电脑";

        /// <summary>服务器</summary>
        public const string Server = "服务器";

        /// <summary>显示器</summary>
        public const string Monitor = "显示器";

        /// <summary>交换机（网络扫描入库默认类型）</summary>
        public const string Switch = "交换机";

        /// <summary>全部规范设备类型（新增/编辑下拉顺序）</summary>
        public static readonly string[] All =
        {
            "台式电脑", "笔记本电脑", "显示器", "服务器",
            "安卓手机", "苹果手机", "平板电脑",
            "路由器", "交换机", "打印机", "防火墙", "无线AP", "网络存储"
        };

        /// <summary>需要 名称/IP地址/楼层 字段的网络设备类型</summary>
        public static readonly string[] NetworkTypes =
        {
            "路由器", "交换机", "打印机", "防火墙", "无线AP", "网络存储"
        };

        /// <summary>旧英文/历史值 → 规范中文值的启动迁移映射</summary>
        public static readonly (string Old, string New)[] LegacyMappings =
        {
            ("Desktop", "台式电脑"),
            ("Laptop", "笔记本电脑"),
            ("Monitor", "显示器"),
            ("Server", "服务器"),
            ("Tablet", "平板电脑"),
            ("Phone", "手机")
        };    }

    /// <summary>
    /// 网络运行状态（与资产状态 STATUS 彻底分离）：
    /// 资产状态描述生命周期（在用/闲置/…/报废），网络状态描述实时可达性（在线/离线/…）。
    /// 两者并存于 Assets_Master：STATUS + Net_Status 两列，互不干扰。
    /// </summary>
    public static class NetStatus
    {
        /// <summary>在线</summary>
        public const string Online = "在线";

        /// <summary>离线</summary>
        public const string Offline = "离线";

        /// <summary>异常（在线但检测项不达标，如部分端口关闭）</summary>
        public const string Abnormal = "异常";

        /// <summary>维护中（人工置位，跳过检测告警）</summary>
        public const string Maintenance = "维护中";

        /// <summary>未知（从未检测，Net_Status 为 NULL 时按未知统计）</summary>
        public const string Unknown = "未知";

        /// <summary>全部规范网络状态（筛选下拉与统计口径共用）</summary>
        public static readonly string[] All = { Online, Offline, Abnormal, Maintenance, Unknown };
    }
}
