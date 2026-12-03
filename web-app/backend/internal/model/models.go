// package model 定义数据库表记录与前后端 JSON 交互的数据结构（Struct）。
// 说明：Go 使用反引号结构体标签（Struct Tag）控制序列化映射：
//   - `db:"列名"` 告诉 sqlx 将 SQL 查询列映射到该字段；
//   - `json:"字段名"` 告诉 encoding/json 在 API 中输出或读取的 JSON 字段名（"-" 表示永不输出到 JSON）。
package model

import "time"

// 系统规范常量，与原 C# AssetConstants.cs 保持 100% 一致。
var (
	AllAssetStatuses = []string{"在用", "闲置", "备用", "维修中", "借出", "报废"}
	AllDeviceTypes   = []string{
		"台式电脑", "笔记本电脑", "显示器", "服务器",
		"安卓手机", "苹果手机", "平板电脑",
		"路由器", "交换机", "打印机", "防火墙", "无线AP", "网络存储",
	}
	NetworkDeviceTypes = []string{"路由器", "交换机", "打印机", "防火墙", "无线AP", "网络存储"}
	AllUserRoles       = []string{"SuperAdmin", "Admin", "SiteAdmin", "Helpdesk", "Auditor", "User"}
)

// User 对应 dbo.Users 表。Password 使用 json:"-" 防止意外序列化到 HTTP 响应中。
type User struct {
	UserID       int    `db:"User_ID" json:"userId"`
	Username     string `db:"Username" json:"username"`
	Password     string `db:"Password" json:"-"`
	RealName     string `db:"Real_Name" json:"realName"`
	Role         string `db:"Role" json:"role"`
	AssignedSite string `db:"Assigned_Site" json:"assignedSite"`
}

// Asset 对应 dbo.Assets_Master 资产主表。
// 说明：可能为 NULL 的数值/时间列在 Go 中使用指针类型（如 *float64、*int、*time.Time），nil 表示数据库 NULL。
type Asset struct {
	SwNo                    string     `db:"SW_No" json:"swNo"`
	Site                    string     `db:"Site" json:"site"`
	Department              string     `db:"Department" json:"department"`
	DeviceType              string     `db:"Device_Type" json:"deviceType"`
	Status                  string     `db:"Status" json:"status"`
	OwnerName               string     `db:"Owner_Chinese_Name" json:"ownerName"`
	HostName                string     `db:"Host_Name" json:"hostName"`
	HostSN                  string     `db:"Host_SN" json:"hostSN"`
	Brand                   string     `db:"Brand" json:"brand"`
	Model                   string     `db:"Model" json:"model"`
	Processor               string     `db:"Processor" json:"processor"`
	RAM                     string     `db:"RAM" json:"ram"`
	MemoryType              string     `db:"Memory_Type" json:"memoryType"`
	MemoryDetail            string     `db:"Memory_Detail" json:"memoryDetail"`
	MemorySlots             string     `db:"Memory_Slots" json:"memorySlots"`
	HardDisk                string     `db:"Hard_disk" json:"hardDisk"`
	DiskType                string     `db:"Disk_Type" json:"diskType"`
	DiskModel               string     `db:"Disk_Model" json:"diskModel"`
	DiskSerials             string     `db:"Disk_Serials" json:"diskSerials"`
	VideoController         string     `db:"Video_Controller" json:"videoController"`
	Monitor                 string     `db:"Monitor" json:"monitor"`
	Battery                 string     `db:"Battery" json:"battery"`
	LastBoot                string     `db:"Last_Boot" json:"lastBoot"`
	OS                      string     `db:"OS" json:"os"`
	Antivirus               string     `db:"Antivirus" json:"antivirus"`
	BuyDate                 string     `db:"Buy_Date" json:"buyDate"`
	BuyPrice                *float64   `db:"Buy_Price" json:"buyPrice"`
	Warranty                string     `db:"Warranty" json:"warranty"`
	WarrantyLevel           string     `db:"Warranty_Level" json:"warrantyLevel"`
	Vendor                  string     `db:"Vendor" json:"vendor"`
	PoNumber                string     `db:"PO_Number" json:"poNumber"`
	InvoiceNo               string     `db:"Invoice_No" json:"invoiceNo"`
	Remark                  string     `db:"Remark" json:"remark"`
	AssetName               string     `db:"Asset_Name" json:"assetName"`
	IPAddress               string     `db:"IP_Address" json:"ipAddress"`
	MacAddress              string     `db:"MAC_Address" json:"macAddress"`
	Floor                   string     `db:"Floor" json:"floor"`
	Cabinet                 string     `db:"Cabinet" json:"cabinet"`
	VLAN                    string     `db:"VLAN" json:"vlan"`
	Gateway                 string     `db:"Gateway" json:"gateway"`
	NetStatus               string     `db:"Net_Status" json:"netStatus"`
	PingLatency             *int       `db:"Ping_Latency" json:"pingLatency"`
	LastCheckTime           *time.Time `db:"Last_Check_Time" json:"lastCheckTime"`
	NetworkMode             string     `db:"Network_Mode" json:"networkMode"`
	InTune                  string     `db:"InTune" json:"inTune"`
	Automox                 string     `db:"Automox" json:"automox"`
	CanUpgradeToWin11       string     `db:"CanupgradeToWin11" json:"canUpgradeToWin11"`
	HardwareIntegrityRate   int        `db:"Hardware_Integrity_Rate" json:"hardwareIntegrityRate"`
	SsdRemainingLifePercent *int       `db:"Ssd_Wear_Life" json:"ssdRemainingLifePercent"`
	BsodCount30d            *int       `db:"Bsod_Count_30d" json:"bsodCount30d"`
	PrimaryUser14d          string     `db:"Primary_User_14d" json:"primaryUser14d"`
	LastNetworkSeen         *time.Time `db:"Last_Network_Seen" json:"lastNetworkSeen"`
	AgentLastSeen           *time.Time `db:"Agent_LastSeen" json:"agentLastSeen"`
	UpdatedAt               *time.Time `db:"UpdatedAt" json:"updatedAt"`
	DeletedAt               *time.Time `db:"DeletedAt" json:"deletedAt"`
}

// AssetLog 对应 dbo.Asset_Logs 资产变更履历表。
type AssetLog struct {
	LogID         int        `db:"Log_ID" json:"logId"`
	SwNo          string     `db:"SW_No" json:"swNo"`
	ActionType    string     `db:"Action_Type" json:"actionType"`
	ChangeDetails string     `db:"Change_Details" json:"changeDetails"`
	Operator      string     `db:"Operator" json:"operator"`
	LogTime       *time.Time `db:"Log_Time" json:"logTime"`
}

// AssetFilter 封装资产分页与多条件筛选参数。
type AssetFilter struct {
	Site        string
	Department  string
	DeviceType  string
	Status      string
	NetStatus   string
	NetworkMode string
	Search      string
	ShowRetired bool
	OnlyNetwork bool
	Page        int
	PageSize    int
	SortBy      string
	SortDesc    bool
}

// PagedAssets 表示分页查询返回体。
type PagedAssets struct {
	Items    []Asset `json:"items"`
	Total    int     `json:"total"`
	Page     int     `json:"page"`
	PageSize int     `json:"pageSize"`
}

// AssetKpiSummary 表示终端台账与大盘的聚合指标。
type AssetKpiSummary struct {
	Total       int `json:"total"`
	InUse       int `json:"inUse"`
	Idle        int `json:"idle"`
	Spare       int `json:"spare"`
	InRepair    int `json:"inRepair"`
	Borrowed    int `json:"borrowed"`
	Retired     int `json:"retired"`
	OnlineAgent int `json:"onlineAgent"`
	RiskHealth  int `json:"riskHealth"`
}

// NetworkKpiSummary 表示网络设施工作台的在线率指标。
type NetworkKpiSummary struct {
	Total      int     `json:"total"`
	Online     int     `json:"online"`
	Offline    int     `json:"offline"`
	Abnormal   int     `json:"abnormal"`
	OnlineRate float64 `json:"onlineRate"`
}

// TransferRequest 表示办理设备转移接口的请求载荷。
type TransferRequest struct {
	ToOwner  string `json:"toOwner" binding:"required"`
	ToEmpNo  string `json:"toEmpNo"`
	ToTitle  string `json:"toTitle"`
	ToDept   string `json:"toDept"`
	ToSite   string `json:"toSite"`
	ToStatus string `json:"toStatus"`
	Remark   string `json:"remark"`
}

// AgentReport 对应 dbo.Agent_Reports 探针上报记录表。
type AgentReport struct {
	ReportID    int64      `db:"Report_ID" json:"reportId"`
	HostName    string     `db:"Host_Name" json:"hostName"`
	HostSN      string     `db:"Host_SN" json:"hostSN"`
	IPAddress   string     `db:"Ip_Address" json:"ipAddress"`
	Payload     string     `db:"Payload" json:"payload,omitempty"`
	SourceIP    string     `db:"Source_IP" json:"sourceIp"`
	ReceivedAt  time.Time  `db:"Received_At" json:"receivedAt"`
	Ingested    bool       `db:"Ingested" json:"ingested"`
	IngestedAt  *time.Time `db:"Ingested_At" json:"ingestedAt"`
	IngestedBy  string     `db:"Ingested_By" json:"ingestedBy"`
	MatchedSwNo string     `db:"Matched_SW_No" json:"matchedSwNo"`
	StatusText  string     `json:"statusText"`
	CanIngest   bool       `json:"canIngest"`
}

// AgentKpiSummary 表示探针控制台顶部 KPI 数据。
type AgentKpiSummary struct {
	TotalReports  int `json:"totalReports"`
	PendingCount  int `json:"pendingCount"`
	IngestedCount int `json:"ingestedCount"`
	DistinctHosts int `json:"distinctHosts"`
}

// AgentSoftwareItem 对应 C# SoftwareInfo，用于接收 ITAssetAgent.exe 上报的终端已装软件清单。
type AgentSoftwareItem struct {
	DisplayName    string `json:"DisplayName"`
	DisplayVersion string `json:"DisplayVersion"`
	Publisher      string `json:"Publisher"`
}

// AgentUsbRecord 对应 C# UsbHistoryRecord，用于接收 ITAssetAgent.exe 上报的移动存储插拔痕迹。
type AgentUsbRecord struct {
	DeviceName     string `json:"DeviceName"`
	DeviceSerial   string `json:"DeviceSerial"`
	VendorID       string `json:"VendorId"`
	DriveLetter    string `json:"DriveLetter"`
	VolumeLabel    string `json:"VolumeLabel"`
	FirstConnected string `json:"FirstConnected"`
	LastConnected  string `json:"LastConnected"`
	LastUser       string `json:"LastUser"`
}

// AssetSoftwareItem 对应 dbo.Assets_Software 表，供单机资产详情抽屉展示已装软件清单。
type AssetSoftwareItem struct {
	SoftwareID     int    `db:"Software_ID" json:"softwareId"`
	SwNo           string `db:"SW_No" json:"swNo"`
	DisplayName    string `db:"Display_Name" json:"displayName"`
	DisplayVersion string `db:"Display_Version" json:"displayVersion"`
	Publisher      string `db:"Publisher" json:"publisher"`
}

// MachineDiscoveryPayload 与现有 C# ITAssetAgent.exe 上报的 MachineDiscoveryResult JSON 结构完全对齐。
type MachineDiscoveryPayload struct {
	Host                    string              `json:"Host"`
	SwNo                    string              `json:"SwNo"`
	Site                    string              `json:"Site"`
	DeviceType              string              `json:"DeviceType"`
	Brand                   string              `json:"Brand"`
	Model                   string              `json:"Model"`
	HostSN                  string              `json:"HostSN"`
	HostName                string              `json:"HostName"`
	Processor               string              `json:"Processor"`
	RAM                     string              `json:"RAM"`
	MemoryType              string              `json:"MemoryType"`
	MemoryDetail            string              `json:"MemoryDetail"`
	MemorySlots             string              `json:"MemorySlots"`
	HardDisk                string              `json:"HardDisk"`
	DiskInterfaceType       string              `json:"DiskInterfaceType"`
	DiskModel               string              `json:"DiskModel"`
	DiskSerials             string              `json:"DiskSerials"`
	VideoController         string              `json:"VideoController"`
	OS                      string              `json:"OS"`
	Antivirus               string              `json:"Antivirus"`
	OwnerName               string              `json:"OwnerName"`
	AdDisplayName           string              `json:"AdDisplayName"`
	AdDepartment            string              `json:"AdDepartment"`
	IPAddress               string              `json:"IPAddress"`
	MacAddress              string              `json:"MacAddress"`
	Monitor                 string              `json:"Monitor"`
	BatteryHealth           string              `json:"BatteryHealth"`
	LastBootTime            string              `json:"LastBootTime"`
	SsdRemainingLifePercent *int                `json:"SsdRemainingLifePercent"`
	BsodCount30d            *int                `json:"BsodCount30d"`
	PrimaryUser14d          string              `json:"PrimaryUser14d"`
	Software                []AgentSoftwareItem `json:"Software"`
	UsbHistories            []AgentUsbRecord    `json:"UsbHistories"`
}

// AssetImportResult 表示 Excel 批量导入（试跑预览或正式入库）的汇总结果。
type AssetImportResult struct {
	DryRun      bool     `json:"dryRun"`
	TotalRows   int      `json:"totalRows"`
	Created     int      `json:"created"`
	Updated     int      `json:"updated"`
	Skipped     int      `json:"skipped"`
	Warnings    []string `json:"warnings"`
	PreviewRows []Asset  `json:"previewRows,omitempty"`
	Message     string   `json:"message"`
}

// NameCount 是分组统计图表（如厂区、部门、类型分布）通用的名称-数量对。
type NameCount struct {
	Name  string `db:"Name" json:"name"`
	Count int    `db:"Cnt" json:"count"`
}

// DashboardData 汇总大盘接口一次性返回的全部指标与图表数据。
type DashboardData struct {
	KPI           AssetKpiSummary   `json:"kpi"`
	TotalBuyValue float64           `json:"totalBuyValue"`
	NetworkKPI    NetworkKpiSummary `json:"networkKpi"`
	BySite        []NameCount       `json:"bySite"`
	ByDepartment  []NameCount       `json:"byDepartment"`
	ByDeviceType  []NameCount       `json:"byDeviceType"`
	ByStatus      []NameCount       `json:"byStatus"`
	RecentLogs    []AssetLog        `json:"recentLogs"`
}

// MetaOptions 汇总前端筛选器与表单所需的枚举和动态下拉项。
type MetaOptions struct {
	Sites       []string `json:"sites"`
	Departments []string `json:"departments"`
	DeviceTypes []string `json:"deviceTypes"`
	Statuses    []string `json:"statuses"`
	Brands      []string `json:"brands"`
	Roles       []string `json:"roles"`
}
