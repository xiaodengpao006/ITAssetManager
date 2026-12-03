package service

import (
	"testing"

	"itassetmanager-web/internal/model"
)

func TestExpandTargetIPRange(t *testing.T) {
	cidrIPs, err := ExpandTargetIPRange("10.190.48.0/29")
	if err != nil || len(cidrIPs) != 6 {
		t.Fatalf("expected 6 host IPs in /29, got len=%d err=%v", len(cidrIPs), err)
	}

	rangeIPs, err := ExpandTargetIPRange("10.190.48.10-15")
	if err != nil || len(rangeIPs) != 6 || rangeIPs[0] != "10.190.48.10" || rangeIPs[5] != "10.190.48.15" {
		t.Fatalf("unexpected range expansion: %v err=%v", rangeIPs, err)
	}

	if _, err := ExpandTargetIPRange("10.0.0.0/16"); err == nil {
		t.Fatalf("expected /16 to be rejected by safety cap")
	}

	// 验证 /31 点对点链路返回全部 2 个地址
	p2pIPs, err := ExpandTargetIPRange("10.190.48.0/31")
	if err != nil || len(p2pIPs) != 2 || p2pIPs[0] != "10.190.48.0" || p2pIPs[1] != "10.190.48.1" {
		t.Fatalf("expected 2 IPs for /31, got %v err=%v", p2pIPs, err)
	}

	// 验证 IPv4 数值比较保证 .2 排在 .10 前面
	if ipv4ToUint32("10.190.48.2") >= ipv4ToUint32("10.190.48.10") {
		t.Fatalf("expected 10.190.48.2 < 10.190.48.10 numerically")
	}
}

func TestInferDeviceTypeByPorts(t *testing.T) {
	if got := InferDeviceTypeByPorts([]int{80, 9100}); got != "打印机" {
		t.Fatalf("expected 打印机 for port 9100, got %s", got)
	}
	if got := InferDeviceTypeByPorts([]int{445, 3389}); got != "台式电脑" {
		t.Fatalf("expected 台式电脑 for 445/3389, got %s", got)
	}
}

func TestGovernanceEvaluationEngines(t *testing.T) {
	lowSsd := 12
	highBsod := 4
	price := 6000.0
	assets := []model.Asset{
		{
			SwNo:                    "SW-1001",
			Status:                  "在用",
			DeviceType:              "笔记本电脑",
			OwnerName:               "张三",
			PrimaryUser14d:          "李四",
			OS:                      "Windows 10 Pro",
			Processor:               "Intel Core i5-7200U",
			RAM:                     "8 GB",
			BuyDate:                 "2019-01-01",
			SsdRemainingLifePercent: &lowSsd,
			BsodCount30d:            &highBsod,
		},
		{
			SwNo:       "SW-2002",
			Status:     "闲置",
			DeviceType: "笔记本电脑",
			Brand:      "ThinkPad",
			Model:      "T14",
			RAM:        "16 GB",
			HardDisk:   "512 GB NVMe SSD",
			BuyPrice:   &price,
			IPAddress:  "10.190.60.15",
		},
	}

	anomalies := EvaluateAssetAnomalies(assets)
	if len(anomalies) < 3 {
		t.Fatalf("expected at least 3 anomalies (SSD/BSOD/Owner/Age), got %d", len(anomalies))
	}

	migItems, migKpi := EvaluateOsMigration(assets)
	if len(migItems) != 2 || migKpi["win10Replace"].(int) < 1 {
		t.Fatalf("unexpected migration evaluation: items=%d kpi=%+v", len(migItems), migKpi)
	}

	matchRes := MatchIdleAssetForDemand([]model.Asset{assets[1]}, model.ReutilizationMatchRequest{
		DeviceType: "笔记本",
		MinRamGB:   16,
	})
	if !matchRes.Found || matchRes.RecommendedAsset.SwNo != "SW-2002" {
		t.Fatalf("expected SW-2002 match, got %+v", matchRes)
	}

	diffs := SimulateClassificationDryRun(
		[]model.Asset{assets[1]},
		nil,
		[]model.SubnetZoneRule{{SubnetCIDR: "10.190.60.0/24", ZoneName: "MES制造网", NetworkMode: "生产网隔离", IsEnabled: true}},
	)
	if len(diffs) != 1 || diffs[0].NewNetworkMode != "生产网隔离" {
		t.Fatalf("expected subnet dry-run diff to 生产网隔离, got %+v", diffs)
	}
}

// TestClassificationRulesStrictAND 验证 BUG-01 修复：分类规则必须采用严格 AND 逻辑，防止品牌匹配误改判所有电脑。
func TestClassificationRulesStrictAND(t *testing.T) {
	rules := []model.ClassificationRule{
		{
			RuleName:            "移动智能平板与手持终端",
			Priority:            25,
			IsEnabled:           true,
			ManufacturerPattern: "Apple|Lenovo|Huawei|联想",
			ModelPattern:        "iPad|Pad|Tab|MatePad",
			TargetDeviceType:    "平板电脑",
			TargetNetworkMode:   "办公网在线",
			Confidence:          99,
		},
		{
			RuleName:            "物理机架式服务器",
			Priority:            80,
			IsEnabled:           true,
			ManufacturerPattern: "Dell|HP|Lenovo",
			ModelPattern:        "PowerEdge|ProLiant|ThinkSystem",
			TargetDeviceType:    "机架服务器",
			Confidence:          95,
		},
	}

	testAssets := []model.Asset{
		{SwNo: "PC-01", Status: "在用", DeviceType: "笔记本电脑", Brand: "Lenovo", Model: "ThinkPad T14", NetworkMode: "办公网在线"},
		{SwNo: "PC-02", Status: "在用", DeviceType: "台式电脑", Brand: "Dell", Model: "OptiPlex 7090", NetworkMode: "办公网在线"},
		{SwNo: "PAD-01", Status: "在用", DeviceType: "台式电脑", Brand: "Lenovo", Model: "Xiaoxin Pad Pro", NetworkMode: "办公网在线"},
		{SwNo: "SRV-01", Status: "在用", DeviceType: "台式电脑", Brand: "Dell", Model: "PowerEdge R750", NetworkMode: "办公网在线"},
	}

	diffs := SimulateClassificationDryRun(testAssets, rules, nil)
	if len(diffs) != 2 {
		t.Fatalf("expected exactly 2 diffs (PAD-01 and SRV-01), got %d: %+v", len(diffs), diffs)
	}
	for _, diffItem := range diffs {
		if diffItem.SwNo == "PC-01" || diffItem.SwNo == "PC-02" {
			t.Fatalf("normal PC %s must NOT be misclassified: %+v", diffItem.SwNo, diffItem)
		}
	}
}

// TestOsMigrationExcludesServersAndParsesShortRam 验证 BUG-13 修复：排除服务器与 Linux/macOS，同时支持 "8G" 内存简写。
func TestOsMigrationExcludesServersAndParsesShortRam(t *testing.T) {
	if got := ParseRamGB("8G"); got != 8 {
		t.Fatalf("expected ParseRamGB(\"8G\") == 8, got %d", got)
	}
	if got := ParseRamGB("16 GB"); got != 16 {
		t.Fatalf("expected ParseRamGB(\"16 GB\") == 16, got %d", got)
	}

	assets := []model.Asset{
		{SwNo: "SRV-01", Status: "在用", DeviceType: "服务器", OS: "Windows Server 2019", RAM: "64G"},
		{SwNo: "LIN-01", Status: "在用", DeviceType: "台式电脑", OS: "Ubuntu 22.04 LTS", RAM: "16G"},
		{SwNo: "MAC-01", Status: "在用", DeviceType: "笔记本电脑", OS: "macOS Sonoma", RAM: "16G"},
		{SwNo: "WIN-01", Status: "在用", DeviceType: "笔记本电脑", OS: "Windows 10 Pro", Processor: "Intel Core i5-1240P", RAM: "16G", BuyDate: "2024-01-01"},
	}
	items, _ := EvaluateOsMigration(assets)
	if len(items) != 1 || items[0].SwNo != "WIN-01" || items[0].NeedReplace {
		t.Fatalf("expected only WIN-01 upgradable desktop, got %+v", items)
	}
}

// TestWindowsPingParserAndHostSafety 验证 BUG-08 修复：GBK 中文延迟解析、无 TTL 不可达拦截与命令选项注入防护。
func TestWindowsPingParserAndHostSafety(t *testing.T) {
	// 模拟中文 Windows GBK 字节输出（不含合法 UTF-8 "时间"，仅依赖纯 ASCII "=3ms TTL=64"）
	gbkLikeReply := []byte("Reply from 10.190.48.1: bytes=32 \xca\xb1\xbc\xe4=3ms TTL=64\r\n")
	reachable, latencyMs := ParseWindowsPingOutput(gbkLikeReply)
	if !reachable || latencyMs != 3 {
		t.Fatalf("expected reachable=true latency=3, got reachable=%v latency=%d", reachable, latencyMs)
	}

	// 模拟网关返回 "Destination host unreachable"（无 TTL=），必须判为不可达
	unreachableReply := []byte("Reply from 10.190.48.254: Destination host unreachable.\r\n")
	if reachable, _ := ParseWindowsPingOutput(unreachableReply); reachable {
		t.Fatalf("expected host unreachable reply without TTL= to be marked offline")
	}

	// 禁止 "-" 或 "/" 前缀被 ping.exe 解释为参数
	if IsSafeProbeHost("-t") || IsSafeProbeHost("/?") || !IsSafeProbeHost("10.190.48.1") || !IsSafeProbeHost("pc-01.corp.local") {
		t.Fatalf("unexpected IsSafeProbeHost validation results")
	}
}
