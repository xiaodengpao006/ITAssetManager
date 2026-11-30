// 本文件定义 Phase 3 七大高级模块（扫描、授权、取证、预警、迁移、盘活、分类）的数据模型。
package model

import "time"

// ==================== 1. 局域网主动扫描 ====================

// SubnetScanRequest 表示前端发起网段扫描的参数。
type SubnetScanRequest struct {
	TargetRange string `json:"targetRange" binding:"required"` // 支持 CIDR（如 10.190.48.0/24）或起止区间（如 10.190.48.1-50）
	Concurrency int    `json:"concurrency"`                    // 并发协程数（默认 32，最大 64）
}

// DiscoveredHostResult 表示扫描发现的单台存活设备。
type DiscoveredHostResult struct {
	IPAddress         string `json:"ipAddress"`
	HostName          string `json:"hostName"`
	LatencyMs         int    `json:"latencyMs"`
	OpenPorts         string `json:"openPorts"`
	GuessedDeviceType string `json:"guessedDeviceType"`
	MatchedSwNo       string `json:"matchedSwNo"`
	IsKnownAsset      bool   `json:"isKnownAsset"`
}

// ==================== 2. 软件与授权合规 ====================

// SoftwareAggregateItem 表示全网聚合后的单款软件安装统计。
type SoftwareAggregateItem struct {
	DisplayName   string `db:"Display_Name" json:"displayName"`
	Publisher     string `db:"Publisher" json:"publisher"`
	InstallCount  int    `db:"Install_Count" json:"installCount"`
	MatchedPolicy string `db:"-" json:"matchedPolicy"`
	PolicyType    string `db:"-" json:"policyType"` // Blacklist | License | Normal
	RiskLevel     string `db:"-" json:"riskLevel"`
	MaxSeats      int    `db:"-" json:"maxSeats"`
	IsOverSeated  bool   `db:"-" json:"isOverSeated"`
}

// SoftwarePolicy 对应 dbo.Software_Policies 合规黑名单与商业授权策略表。
type SoftwarePolicy struct {
	PolicyID        int        `db:"Policy_Id" json:"policyId"`
	SoftwarePattern string     `db:"Software_Pattern" json:"softwarePattern"`
	PolicyType      string     `db:"Policy_Type" json:"policyType"` // Blacklist | License
	MaxSeats        int        `db:"Max_Seats" json:"maxSeats"`
	RiskLevel       string     `db:"Risk_Level" json:"riskLevel"`
	Remark          string     `db:"Remark" json:"remark"`
	UpdatedAt       *time.Time `db:"Updated_At" json:"updatedAt"`
}

// SoftwareLicenseRecord 对应 dbo.Software_Licenses 商业许可证台账。
type SoftwareLicenseRecord struct {
	LicenseID    int     `db:"License_Id" json:"licenseId"`
	SoftwareName string  `db:"Software_Name" json:"softwareName"`
	Publisher    string  `db:"Publisher" json:"publisher"`
	LicenseType  string  `db:"License_Type" json:"licenseType"`
	TotalSeats   int     `db:"Total_Seats" json:"totalSeats"`
	PurchaseCost float64 `db:"Purchase_Cost" json:"purchaseCost"`
}

// ==================== 3. USB 移动介质防泄密取证 ====================

// UsbAuditLog 对应 dbo.Asset_Usb_Logs 联查白名单状态。
type UsbAuditLog struct {
	LogID          int        `db:"Log_ID" json:"logId"`
	SwNo           string     `db:"SW_No" json:"swNo"`
	HostName       string     `db:"Host_Name" json:"hostName"`
	DeviceName     string     `db:"Device_Name" json:"deviceName"`
	DeviceSerial   string     `db:"Device_Serial" json:"deviceSerial"`
	VendorID       string     `db:"Vendor_ID" json:"vendorId"`
	DriveLetter    string     `db:"Drive_Letter" json:"driveLetter"`
	VolumeLabel    string     `db:"Volume_Label" json:"volumeLabel"`
	FirstConnected *time.Time `db:"First_Connected" json:"firstConnected"`
	LastConnected  *time.Time `db:"Last_Connected" json:"lastConnected"`
	LastUser       string     `db:"Last_User" json:"lastUser"`
	IsAuthorized   bool       `db:"Is_Authorized" json:"isAuthorized"`
}

// AuthorizedUsbDevice 对应 dbo.Authorized_Usb_Devices 企业受信 U 盘白名单。
type AuthorizedUsbDevice struct {
	ID            int        `db:"ID" json:"id"`
	DeviceSerial  string     `db:"Device_Serial" json:"deviceSerial"`
	DeviceName    string     `db:"Device_Name" json:"deviceName"`
	Capacity      string     `db:"Capacity" json:"capacity"`
	AssignedTo    string     `db:"Assigned_To" json:"assignedTo"`
	Department    string     `db:"Department" json:"department"`
	SecurityLevel string     `db:"Security_Level" json:"securityLevel"`
	Operator      string     `db:"Operator" json:"operator"`
	Remark        string     `db:"Remark" json:"remark"`
	CreatedAt     *time.Time `db:"Created_At" json:"createdAt"`
}

// ==================== 4. 风险与异常预警 ====================

// AssetAnomalyRecord 表示引擎评估出的一条真实资产风险或数据异常。
type AssetAnomalyRecord struct {
	SwNo        string `json:"swNo"`
	OwnerName   string `json:"ownerName"`
	Department  string `json:"department"`
	Site        string `json:"site"`
	DeviceType  string `json:"deviceType"`
	Severity    string `json:"severity"` // 高危 | 中危 | 提示
	Category    string `json:"category"` // 硬件寿命 | 蓝屏故障 | 责任归属 | 序列号重复 | 超期服役 | 长期失联
	Description string `json:"description"`
	Suggestion  string `json:"suggestion"`
}

// ==================== 5. Win11 OS 迁移评估 ====================

// OsMigrationItem 表示单台终端的 Windows 11 升级就绪度评估结果。
type OsMigrationItem struct {
	SwNo           string  `json:"swNo"`
	OwnerName      string  `json:"ownerName"`
	Department     string  `json:"department"`
	Site           string  `json:"site"`
	HostName       string  `json:"hostName"`
	OS             string  `json:"os"`
	Processor      string  `json:"processor"`
	RAM            string  `json:"ram"`
	AgeYears       float64 `json:"ageYears"`
	Readiness      string  `json:"readiness"` // Windows 11 已合规 | Win10 (可就地升级) | Win10 (建议硬件置换) | 旧版系统 (已停更超期)
	Advice         string  `json:"advice"`
	NeedReplace    bool    `json:"needReplace"`
	EstimatedCost  float64 `json:"estimatedCost"`
}

// ==================== 6. 闲置资产盘活匹配 ====================

// ReutilizationMatchRequest 表示业务申请调拨的配置需求。
type ReutilizationMatchRequest struct {
	ApplicantName string `json:"applicantName"`
	Department    string `json:"department"`
	DeviceType    string `json:"deviceType"`
	MinRamGB      int    `json:"minRamGb"`
}

// ReutilizationMatchResult 表示智能推荐出的最佳闲置利旧设备。
type ReutilizationMatchResult struct {
	Found            bool    `json:"found"`
	RecommendedAsset *Asset  `json:"recommendedAsset"`
	MatchScore       int     `json:"matchScore"`
	EstimatedSavings float64 `json:"estimatedSavings"`
	Headline         string  `json:"headline"`
}

// ==================== 7. CMDB 自动分类与 IPAM 网段规则 ====================

// ClassificationRule 对应 dbo.Classification_Rules 分类规则表。
type ClassificationRule struct {
	RuleID              int    `db:"Rule_Id" json:"ruleId"`
	RuleName            string `db:"Rule_Name" json:"ruleName"`
	Priority            int    `db:"Priority" json:"priority"`
	IsEnabled           bool   `db:"Is_Enabled" json:"isEnabled"`
	Description         string `db:"Description" json:"description"`
	SubnetCIDR          string `db:"Subnet_Cidr" json:"subnetCidr"`
	ManufacturerPattern string `db:"Manufacturer_Pattern" json:"manufacturerPattern"`
	ModelPattern        string `db:"Model_Pattern" json:"modelPattern"`
	HostnamePattern     string `db:"Hostname_Pattern" json:"hostnamePattern"`
	MacOuiPattern       string `db:"Mac_Oui_Pattern" json:"macOuiPattern"`
	PortsPattern        string `db:"Ports_Pattern" json:"portsPattern"`
	ChassisTypesPattern string `db:"Chassis_Types_Pattern" json:"chassisTypesPattern"`
	SnmpDescrPattern    string `db:"Snmp_Descr_Pattern" json:"snmpDescrPattern"`
	TargetDeviceType    string `db:"Target_Device_Type" json:"targetDeviceType"`
	TargetNetworkMode   string `db:"Target_Network_Mode" json:"targetNetworkMode"`
	Confidence          int    `db:"Confidence" json:"confidence"`
}

// SubnetZoneRule 对应 dbo.Subnet_Zone_Rules IPAM 网段安全策略表。
type SubnetZoneRule struct {
	SubnetID          int    `db:"Subnet_Id" json:"subnetId"`
	SubnetCIDR        string `db:"Subnet_Cidr" json:"subnetCidr"`
	ZoneName          string `db:"Zone_Name" json:"zoneName"`
	Site              string `db:"Site" json:"site"`
	Department        string `db:"Dept" json:"department"`
	NetworkMode       string `db:"Network_Mode" json:"networkMode"`
	DefaultDeviceType string `db:"Default_Device_Type" json:"defaultDeviceType"`
	SecurityLevel     string `db:"Security_Level" json:"securityLevel"`
	Remark            string `db:"Remark" json:"remark"`
	IsEnabled         bool   `db:"Is_Enabled" json:"isEnabled"`
}

// ClassificationDryRunDiff 表示分类仿真试跑中发现的单条差异提案。
type ClassificationDryRunDiff struct {
	SwNo              string `json:"swNo"`
	HostName          string `json:"hostName"`
	IPAddress         string `json:"ipAddress"`
	OldDeviceType     string `json:"oldDeviceType"`
	NewDeviceType     string `json:"newDeviceType"`
	OldNetworkMode    string `json:"oldNetworkMode"`
	NewNetworkMode    string `json:"newNetworkMode"`
	MatchedRuleName   string `json:"matchedRuleName"`
	Confidence        int    `json:"confidence"`
	ChangeSummary     string `json:"changeSummary"`
}
