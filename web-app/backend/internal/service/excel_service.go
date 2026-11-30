package service

import (
	"bytes"
	"fmt"

	"github.com/xuri/excelize/v2"

	"itassetmanager-web/internal/model"
)

// ExportAssetsExcel 使用 excelize 在内存中生成带样式、首行冻结与自动筛选的 .xlsx 字节流。
func ExportAssetsExcel(assetList []model.Asset) ([]byte, error) {
	workbook := excelize.NewFile()
	defer func() { _ = workbook.Close() }()

	const sheetName = "IT资产台账"
	workbook.SetSheetName("Sheet1", sheetName)

	columnHeaders := []string{
		"资产编号", "厂区", "使用部门", "设备类型", "资产状态", "责任人",
		"主机名", "序列号", "品牌", "型号", "处理器", "内存",
		"硬盘", "操作系统", "IP地址", "MAC地址", "网络状态", "网络模式",
		"购买日期", "采购原值", "SSD剩余寿命(%)", "近30天蓝屏", "14天主使用人", "备注",
	}

	headerCellStyle, _ := workbook.NewStyle(&excelize.Style{
		Font:      &excelize.Font{Bold: true, Color: "#FFFFFF", Size: 10, Family: "Microsoft YaHei UI"},
		Fill:      excelize.Fill{Type: "pattern", Color: []string{"#1D4ED8"}, Pattern: 1},
		Alignment: &excelize.Alignment{Horizontal: "center", Vertical: "center"},
	})

	// 写入第 1 行表头
	for colIndex, headerTitle := range columnHeaders {
		cellCoordinate, _ := excelize.CoordinatesToCellName(colIndex+1, 1)
		_ = workbook.SetCellValue(sheetName, cellCoordinate, headerTitle)
		_ = workbook.SetCellStyle(sheetName, cellCoordinate, cellCoordinate, headerCellStyle)
	}
	_ = workbook.SetRowHeight(sheetName, 1, 24)

	// 逐行写入资产记录（Excel 行号从 2 开始）
	for rowOffset, assetItem := range assetList {
		excelRowNumber := rowOffset + 2

		ssdLifeText := ""
		if assetItem.SsdRemainingLifePercent != nil {
			ssdLifeText = fmt.Sprintf("%d%%", *assetItem.SsdRemainingLifePercent)
		}
		bsodCellValue := any("")
		if assetItem.BsodCount30d != nil {
			bsodCellValue = *assetItem.BsodCount30d
		}
		buyPriceCellValue := any("")
		if assetItem.BuyPrice != nil {
			buyPriceCellValue = *assetItem.BuyPrice
		}

		rowValues := []any{
			assetItem.SwNo, assetItem.Site, assetItem.Department, assetItem.DeviceType, assetItem.Status, assetItem.OwnerName,
			assetItem.HostName, assetItem.HostSN, assetItem.Brand, assetItem.Model, assetItem.Processor, assetItem.RAM,
			assetItem.HardDisk, assetItem.OS, assetItem.IPAddress, assetItem.MacAddress, assetItem.NetStatus, assetItem.NetworkMode,
			assetItem.BuyDate, buyPriceCellValue, ssdLifeText, bsodCellValue, assetItem.PrimaryUser14d, assetItem.Remark,
		}
		for colIndex, cellValue := range rowValues {
			cellCoordinate, _ := excelize.CoordinatesToCellName(colIndex+1, excelRowNumber)
			_ = workbook.SetCellValue(sheetName, cellCoordinate, cellValue)
		}
	}

	// 设置舒适的默认列宽、首行冻结与自动筛选器
	_ = workbook.SetColWidth(sheetName, "A", "A", 16)
	_ = workbook.SetColWidth(sheetName, "B", "F", 14)
	_ = workbook.SetColWidth(sheetName, "G", "N", 20)
	_ = workbook.SetColWidth(sheetName, "O", "X", 16)

	_ = workbook.SetPanes(sheetName, &excelize.Panes{
		Freeze:      true,
		Split:       false,
		XSplit:      0,
		YSplit:      1,
		TopLeftCell: "A2",
		ActivePane:  "bottomLeft",
	})

	lastColumnName, _ := excelize.ColumnNumberToName(len(columnHeaders))
	_ = workbook.AutoFilter(sheetName, fmt.Sprintf("A1:%s%d", lastColumnName, len(assetList)+1), nil)

	var outputBuffer bytes.Buffer
	if writeErr := workbook.Write(&outputBuffer); writeErr != nil {
		return nil, writeErr
	}
	return outputBuffer.Bytes(), nil
}
