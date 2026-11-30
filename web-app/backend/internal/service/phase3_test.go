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
