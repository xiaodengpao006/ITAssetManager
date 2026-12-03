package service

import (
	"bytes"
	"errors"
	"fmt"
	"strconv"
	"strings"

	"github.com/xuri/excelize/v2"

	"itassetmanager-web/internal/model"
)

// sanitizeExcelCellValue 防止 CSV/Excel 公式注入漏洞：
// 对以 "="、"+"、"-"、"@"、Tab 或回车开头的字符串单元格前置单引号 "'"，使其在 Excel 中按纯文本显示。
func sanitizeExcelCellValue(rawValue any) any {
	textVal, isString := rawValue.(string)
	if !isString || textVal == "" {
		return rawValue
	}
	switch textVal[0] {
	case '=', '+', '-', '@', '\t', '\r':
		return "'" + textVal
	default:
		return textVal
	}
}

// ExportAssetsExcel 使用 excelize 在内存中生成带样式、公式注入防护、首行冻结与自动筛选的 .xlsx 字节流。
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
			_ = workbook.SetCellValue(sheetName, cellCoordinate, sanitizeExcelCellValue(cellValue))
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

// GenerateAssetImportTemplate 生成标准资产批量导入 Excel 模板（含示范数据行）。
func GenerateAssetImportTemplate() ([]byte, error) {
	workbook := excelize.NewFile()
	defer func() { _ = workbook.Close() }()

	const sheetName = "资产导入模板"
	workbook.SetSheetName("Sheet1", sheetName)

	headers := []string{
		"资产编号*", "厂区", "使用部门", "设备类型", "资产状态", "责任人",
		"主机名", "序列号", "品牌", "型号", "处理器", "内存",
		"硬盘", "操作系统", "IP地址", "MAC地址", "购买日期(YYYY-MM-DD)", "采购原值",
		"保修期", "供应商", "网络模式", "备注",
	}
	sampleRow := []any{
		"SW-2026001", "BGX", "信息部", "笔记本电脑", "在用", "张三",
		"CNBGX-NB001", "PF3X9988", "Lenovo", "ThinkPad T14 Gen4", "Intel Core i5-1340P", "16 GB",
		"512 GB NVMe SSD", "Windows 11 Pro", "10.190.52.88", "AA:BB:CC:11:22:33", "2026-03-15", 6299.0,
		"2029-03-15", "联想商用直销", "办公网在线", "示例行，导入前请覆盖或删除",
	}

	headerStyle, _ := workbook.NewStyle(&excelize.Style{
		Font:      &excelize.Font{Bold: true, Color: "#FFFFFF", Size: 10, Family: "Microsoft YaHei UI"},
		Fill:      excelize.Fill{Type: "pattern", Color: []string{"#0F766E"}, Pattern: 1},
		Alignment: &excelize.Alignment{Horizontal: "center", Vertical: "center"},
	})

	for colIdx, title := range headers {
		coord, _ := excelize.CoordinatesToCellName(colIdx+1, 1)
		_ = workbook.SetCellValue(sheetName, coord, title)
		_ = workbook.SetCellStyle(sheetName, coord, coord, headerStyle)
	}
	for colIdx, val := range sampleRow {
		coord, _ := excelize.CoordinatesToCellName(colIdx+1, 2)
		_ = workbook.SetCellValue(sheetName, coord, val)
	}
	_ = workbook.SetRowHeight(sheetName, 1, 24)
	_ = workbook.SetColWidth(sheetName, "A", "V", 18)

	var outBuf bytes.Buffer
	if err := workbook.Write(&outBuf); err != nil {
		return nil, err
	}
	return outBuf.Bytes(), nil
}

// ParseAssetsExcelImport 解析用户上传的 .xlsx 文件，按表头自动映射列顺序并输出解析后的资产切片与行级告警。
func ParseAssetsExcelImport(fileBytes []byte) ([]model.Asset, []string, error) {
	workbook, openErr := excelize.OpenReader(bytes.NewReader(fileBytes))
	if openErr != nil {
		return nil, nil, fmt.Errorf("无法读取 Excel 文件（请确认格式为 .xlsx）: %w", openErr)
	}
	defer func() { _ = workbook.Close() }()

	sheetList := workbook.GetSheetList()
	if len(sheetList) == 0 {
		return nil, nil, errors.New("Excel 文件不含工作表")
	}

	rawRows, rowsErr := workbook.GetRows(sheetList[0])
	if rowsErr != nil {
		return nil, nil, fmt.Errorf("读取工作表数据失败: %w", rowsErr)
	}
	if len(rawRows) < 2 {
		return nil, nil, errors.New("Excel 中没有可导入的数据行（至少包含表头行与 1 行数据）")
	}

	// 按规范化表头名建立列索引映射（同时兼容中文表头与英文字段名）
	colIndexByField := make(map[string]int)
	for colIdx, rawHeader := range rawRows[0] {
		fieldKey := resolveImportHeaderField(rawHeader)
		if fieldKey != "" {
			colIndexByField[fieldKey] = colIdx
		}
	}
	if _, hasSwNo := colIndexByField["swNo"]; !hasSwNo {
		return nil, nil, errors.New("未识别到必需的「资产编号」列（请使用标准模板表头）")
	}

	parsedAssets := make([]model.Asset, 0, len(rawRows)-1)
	warnings := []string{}
	seenSwNo := make(map[string]bool)

	getCell := func(row []string, fieldKey string) string {
		colIdx, exists := colIndexByField[fieldKey]
		if !exists || colIdx >= len(row) {
			return ""
		}
		return strings.TrimSpace(row[colIdx])
	}

	for rowIdx := 1; rowIdx < len(rawRows); rowIdx++ {
		row := rawRows[rowIdx]
		swNo := getCell(row, "swNo")
		if swNo == "" {
			continue
		}
		upperSwNo := strings.ToUpper(swNo)
		if seenSwNo[upperSwNo] {
			warnings = append(warnings, fmt.Sprintf("第 %d 行资产编号 [%s] 在文件内重复，已跳过后续重复行", rowIdx+1, swNo))
			continue
		}
		seenSwNo[upperSwNo] = true

		var buyPricePtr *float64
		if rawPrice := strings.ReplaceAll(strings.TrimPrefix(getCell(row, "buyPrice"), "¥"), ",", ""); rawPrice != "" {
			if parsedPrice, convErr := strconv.ParseFloat(strings.TrimSpace(rawPrice), 64); convErr == nil {
				buyPricePtr = &parsedPrice
			} else {
				warnings = append(warnings, fmt.Sprintf("第 %d 行 [%s] 采购原值 \"%s\" 格式无法识别，已留空", rowIdx+1, swNo, rawPrice))
			}
		}

		parsedAssets = append(parsedAssets, model.Asset{
			SwNo:        swNo,
			Site:        getCell(row, "site"),
			Department:  getCell(row, "department"),
			DeviceType:  getCell(row, "deviceType"),
			Status:      getCell(row, "status"),
			OwnerName:   getCell(row, "ownerName"),
			HostName:    getCell(row, "hostName"),
			HostSN:      getCell(row, "hostSN"),
			Brand:       getCell(row, "brand"),
			Model:       getCell(row, "model"),
			Processor:   getCell(row, "processor"),
			RAM:         getCell(row, "ram"),
			HardDisk:    getCell(row, "hardDisk"),
			OS:          getCell(row, "os"),
			IPAddress:   getCell(row, "ipAddress"),
			MacAddress:  getCell(row, "macAddress"),
			BuyDate:     getCell(row, "buyDate"),
			BuyPrice:    buyPricePtr,
			Warranty:    getCell(row, "warranty"),
			Vendor:      getCell(row, "vendor"),
			NetworkMode: getCell(row, "networkMode"),
			Remark:      getCell(row, "remark"),
		})
	}

	if len(parsedAssets) == 0 {
		return nil, warnings, errors.New("未解析到任何有效资产编号数据行")
	}
	return parsedAssets, warnings, nil
}

func resolveImportHeaderField(rawHeader string) string {
	normalized := strings.ToLower(strings.TrimSpace(strings.TrimRight(rawHeader, "*")))
	normalized = strings.ReplaceAll(normalized, " ", "")
	switch {
	case normalized == "资产编号" || normalized == "sw_no" || normalized == "swno":
		return "swNo"
	case normalized == "厂区" || normalized == "site":
		return "site"
	case normalized == "使用部门" || normalized == "部门" || normalized == "department":
		return "department"
	case normalized == "设备类型" || normalized == "类型" || normalized == "device_type" || normalized == "devicetype":
		return "deviceType"
	case normalized == "资产状态" || normalized == "状态" || normalized == "status":
		return "status"
	case normalized == "责任人" || normalized == "姓名" || normalized == "领用人" || normalized == "owner" || normalized == "ownername":
		return "ownerName"
	case normalized == "主机名" || normalized == "host_name" || normalized == "hostname":
		return "hostName"
	case normalized == "序列号" || normalized == "sn" || normalized == "host_sn" || normalized == "hostsn":
		return "hostSN"
	case normalized == "品牌" || normalized == "brand":
		return "brand"
	case normalized == "型号" || normalized == "model":
		return "model"
	case normalized == "处理器" || normalized == "cpu" || normalized == "processor":
		return "processor"
	case normalized == "内存" || normalized == "ram":
		return "ram"
	case normalized == "硬盘" || normalized == "hard_disk" || normalized == "harddisk":
		return "hardDisk"
	case normalized == "操作系统" || normalized == "os":
		return "os"
	case normalized == "ip地址" || normalized == "ip" || normalized == "ip_address" || normalized == "ipaddress":
		return "ipAddress"
	case normalized == "mac地址" || normalized == "mac" || normalized == "mac_address" || normalized == "macaddress":
		return "macAddress"
	case strings.HasPrefix(normalized, "购买日期") || normalized == "buy_date" || normalized == "buydate":
		return "buyDate"
	case normalized == "采购原值" || normalized == "价格" || normalized == "buy_price" || normalized == "buyprice":
		return "buyPrice"
	case normalized == "保修期" || normalized == "维保" || normalized == "warranty":
		return "warranty"
	case normalized == "供应商" || normalized == "vendor":
		return "vendor"
	case normalized == "网络模式" || normalized == "network_mode" || normalized == "networkmode":
		return "networkMode"
	case normalized == "备注" || normalized == "remark":
		return "remark"
	default:
		return ""
	}
}
