package service

import (
	"testing"

	"itassetmanager-web/internal/model"
)

func TestExportAssetsExcel(t *testing.T) {
	ssd := 88
	bsod := 0
	price := 5200.0
	data, err := ExportAssetsExcel([]model.Asset{
		{
			SwNo:                    "SW-0001",
			Site:                    "BGX",
			Department:              "信息部",
			DeviceType:              "笔记本电脑",
			Status:                  "在用",
			OwnerName:               "张三",
			HostName:                "CNBGX001",
			BuyPrice:                &price,
			SsdRemainingLifePercent: &ssd,
			BsodCount30d:            &bsod,
		},
	})
	if err != nil {
		t.Fatalf("ExportAssetsExcel failed: %v", err)
	}
	// XLSX is a ZIP archive starting with PK\x03\x04
	if len(data) < 100 || data[0] != 'P' || data[1] != 'K' {
		t.Fatalf("expected valid xlsx zip header, got %d bytes", len(data))
	}
}
