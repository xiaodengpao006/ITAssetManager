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

func TestExcelFormulaSanitizationAndImportRoundTrip(t *testing.T) {
	// 1. 验证公式注入转义
	if got := sanitizeExcelCellValue("=CMD|' /C calc'!A0"); got != "'=CMD|' /C calc'!A0" {
		t.Fatalf("expected formula cell to be prefixed with single quote, got %v", got)
	}
	if got := sanitizeExcelCellValue("正常文本"); got != "正常文本" {
		t.Fatalf("normal string should remain unchanged, got %v", got)
	}

	// 2. 验证导入模板生成与解析回环
	templateBytes, genErr := GenerateAssetImportTemplate()
	if genErr != nil {
		t.Fatalf("GenerateAssetImportTemplate failed: %v", genErr)
	}
	parsedAssets, warnings, parseErr := ParseAssetsExcelImport(templateBytes)
	if parseErr != nil {
		t.Fatalf("ParseAssetsExcelImport failed: %v (warnings=%v)", parseErr, warnings)
	}
	if len(parsedAssets) != 1 || parsedAssets[0].SwNo != "SW-2026001" || parsedAssets[0].BuyDate != "2026-03-15" {
		t.Fatalf("unexpected parsed template assets: %+v", parsedAssets)
	}
}
