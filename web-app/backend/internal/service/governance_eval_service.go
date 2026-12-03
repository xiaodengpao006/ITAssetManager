// 本文件实现 4 个纯内存可单测的企业级智能评估引擎：
// 1. EvaluateAssetAnomalies：多维资产风险与数据异常预警
// 2. EvaluateOsMigration：Windows 11 升级就绪度与置换预算测算
// 3. MatchIdleAssetForDemand：闲置/备用池智能利旧匹配
// 4. SimulateClassificationDryRun：CMDB 分类规则 + IPAM 网段规则仿真试跑
package service

import (
	"fmt"
	"math"
	"net"
	"regexp"
	"strconv"
	"strings"
	"time"

	"itassetmanager-web/internal/model"
)

// ramGbRegex 同时兼容 "16 GB"、"16GB"、"8G" 等常见台账内存写法。
var ramGbRegex = regexp.MustCompile(`(?i)(\d+)\s*GB?`)
var intelCoreGenRegex = regexp.MustCompile(`(?i)i[3579]-(\d{4,5})`)

// EvaluateAssetAnomalies 对全量在管资产执行 6 维真实风险巡检，绝不伪造随机告警。
func EvaluateAssetAnomalies(assets []model.Asset) []model.AssetAnomalyRecord {
	anomalies := []model.AssetAnomalyRecord{}
	now := time.Now()

	// 统计重复 BIOS 序列号
	snCountMap := make(map[string]int)
	for _, assetItem := range assets {
		normalizedSN := strings.ToUpper(strings.TrimSpace(assetItem.HostSN))
		if normalizedSN != "" && normalizedSN != "TO BE FILLED BY O.E.M." && normalizedSN != "DEFAULT STRING" {
			snCountMap[normalizedSN]++
		}
	}

	for _, assetItem := range assets {
		if assetItem.Status == "报废" || assetItem.Status == "Retired" {
			continue
		}

		// 1. SSD SMART 实测剩余寿命过低
		if assetItem.SsdRemainingLifePercent != nil && *assetItem.SsdRemainingLifePercent <= 30 {
			severity := "中危"
			if *assetItem.SsdRemainingLifePercent <= 15 {
				severity = "高危"
			}
			anomalies = append(anomalies, model.AssetAnomalyRecord{
				SwNo:        assetItem.SwNo,
				OwnerName:   assetItem.OwnerName,
				Department:  assetItem.Department,
				Site:        assetItem.Site,
				DeviceType:  assetItem.DeviceType,
				Severity:    severity,
				Category:    "硬件寿命",
				Description: fmt.Sprintf("Agent 实测 SSD 剩余健康寿命仅 %d%%，存在随时掉盘数据丢失风险", *assetItem.SsdRemainingLifePercent),
				Suggestion:  "立即通知使用人备份关键数据并安排更换固态硬盘",
			})
		}

		// 2. 近 30 天蓝屏/BugCheck 频繁
		if assetItem.BsodCount30d != nil && *assetItem.BsodCount30d >= 3 {
			anomalies = append(anomalies, model.AssetAnomalyRecord{
				SwNo:        assetItem.SwNo,
				OwnerName:   assetItem.OwnerName,
				Department:  assetItem.Department,
				Site:        assetItem.Site,
				DeviceType:  assetItem.DeviceType,
				Severity:    "高危",
				Category:    "蓝屏故障",
				Description: fmt.Sprintf("近 30 天累计记录 %d 次 Windows 蓝屏异常重启 (Event ID 1001)", *assetItem.BsodCount30d),
				Suggestion:  "派发 ITSM 报修工单排查内存条、显卡驱动或主板隐患",
			})
		}

		// 3. 14 天高频主使用人与台账责任人不符
		primaryUser := strings.TrimSpace(assetItem.PrimaryUser14d)
		registeredOwner := strings.TrimSpace(assetItem.OwnerName)
		if primaryUser != "" && registeredOwner != "" && !strings.EqualFold(primaryUser, registeredOwner) {
			anomalies = append(anomalies, model.AssetAnomalyRecord{
				SwNo:        assetItem.SwNo,
				OwnerName:   assetItem.OwnerName,
				Department:  assetItem.Department,
				Site:        assetItem.Site,
				DeviceType:  assetItem.DeviceType,
				Severity:    "中危",
				Category:    "责任归属",
				Description: fmt.Sprintf("台账登记领用人【%s】，但 Agent 实测近 14 天主登录用户为【%s】", registeredOwner, primaryUser),
				Suggestion:  "核实是否存在私下转借未登记，并在台账办理设备转移",
			})
		}

		// 4. 在用资产缺少责任人登记
		if assetItem.Status == "在用" && registeredOwner == "" && !isNetworkDeviceType(assetItem.DeviceType) {
			anomalies = append(anomalies, model.AssetAnomalyRecord{
				SwNo:        assetItem.SwNo,
				OwnerName:   "未登记",
				Department:  assetItem.Department,
				Site:        assetItem.Site,
				DeviceType:  assetItem.DeviceType,
				Severity:    "中危",
				Category:    "责任归属",
				Description: "资产状态为【在用】，但台账未登记责任人姓名",
				Suggestion:  "结合 AD 域或现场盘点补齐实际使用人",
			})
		}

		// 5. 序列号重复冲突
		normalizedSN := strings.ToUpper(strings.TrimSpace(assetItem.HostSN))
		if normalizedSN != "" && snCountMap[normalizedSN] > 1 {
			anomalies = append(anomalies, model.AssetAnomalyRecord{
				SwNo:        assetItem.SwNo,
				OwnerName:   assetItem.OwnerName,
				Department:  assetItem.Department,
				Site:        assetItem.Site,
				DeviceType:  assetItem.DeviceType,
				Severity:    "高危",
				Category:    "序列号重复",
				Description: fmt.Sprintf("序列号 [%s] 在台账中重复出现 %d 次，疑似重复入库", normalizedSN, snCountMap[normalizedSN]),
				Suggestion:  "核对实物后合并或软删除重复台账记录",
			})
		}

		// 6. 超期服役（> 5 年）
		if buyDate, err := time.Parse("2006-01-02", assetItem.BuyDate); err == nil {
			ageYears := now.Sub(buyDate).Hours() / (24 * 365.25)
			if ageYears >= 5.0 {
				anomalies = append(anomalies, model.AssetAnomalyRecord{
					SwNo:        assetItem.SwNo,
					OwnerName:   assetItem.OwnerName,
					Department:  assetItem.Department,
					Site:        assetItem.Site,
					DeviceType:  assetItem.DeviceType,
					Severity:    "提示",
					Category:    "超期服役",
					Description: fmt.Sprintf("设备已服役 %.1f 年（购置于 %s），超出 5 年标准折旧周期", ageYears, assetItem.BuyDate),
					Suggestion:  "纳入下年度 IT 预算更新换代计划",
				})
			}
		}
	}
	return anomalies
}

// EvaluateOsMigration 评估计算终端的 Windows 11 升级兼容度与标准置换预算（按 4,500 元/台测算）。
func EvaluateOsMigration(assets []model.Asset) ([]model.OsMigrationItem, map[string]any) {
	const unitReplaceBudget = 4500.0
	items := []model.OsMigrationItem{}
	now := time.Now()

	win11Count, win10Upgradable, win10Replace, legacyCount := 0, 0, 0, 0

	for _, assetItem := range assets {
		if assetItem.Status == "报废" || assetItem.Status == "Retired" || isNetworkDeviceType(assetItem.DeviceType) {
			continue
		}
		if isNonDesktopWorkstation(assetItem.DeviceType, assetItem.OS) {
			continue
		}

		ageYears := 0.0
		if buyDate, err := time.Parse("2006-01-02", assetItem.BuyDate); err == nil {
			ageYears = math.Max(0, math.Round((now.Sub(buyDate).Hours()/(24*365.25))*10)/10)
		}

		osLower := strings.ToLower(assetItem.OS)
		ramGB := ParseRamGB(assetItem.RAM)
		cpuGen := ParseIntelCpuGen(assetItem.Processor)

		var readiness, advice string
		needReplace := false

		switch {
		case strings.Contains(osLower, "windows 11") || strings.Contains(osLower, "win11"):
			readiness = "Windows 11 已合规"
			advice = "已运行 Windows 11，维持常规安全补丁更新即可"
			win11Count++
		case strings.Contains(osLower, "windows 7") || strings.Contains(osLower, "windows 8") || strings.Contains(osLower, "xp") || strings.Contains(osLower, "2008"):
			readiness = "旧版系统 (已停更超期)"
			advice = "系统已终止官方安全支持，存在高危漏洞风险，建议立即整机淘汰置换"
			needReplace = true
			legacyCount++
		default:
			// 默认按 Windows 10 或未采集 OS 评估：8 代酷睿及以上（或非老旧型号）且内存 >= 8GB 可就地升级
			hardwareReady := (cpuGen == 0 || cpuGen >= 8) && (ramGB == 0 || ramGB >= 8)
			if hardwareReady && ageYears < 5.5 {
				readiness = "Win10 (满足要求，可就地升级)"
				advice = "硬件满足 Win11 要求，建议规划分批次原地升级至 Windows 11"
				win10Upgradable++
			} else {
				readiness = "Win10 (硬件不满足，建议置换)"
				advice = "CPU 代际偏老或内存不足 8GB，建议纳入整机更新换代预算"
				needReplace = true
				win10Replace++
			}
		}

		cost := 0.0
		if needReplace {
			cost = unitReplaceBudget
		}

		items = append(items, model.OsMigrationItem{
			SwNo:          assetItem.SwNo,
			OwnerName:     assetItem.OwnerName,
			Department:    assetItem.Department,
			Site:          assetItem.Site,
			HostName:      assetItem.HostName,
			OS:            assetItem.OS,
			Processor:     assetItem.Processor,
			RAM:           assetItem.RAM,
			AgeYears:      ageYears,
			Readiness:     readiness,
			Advice:        advice,
			NeedReplace:   needReplace,
			EstimatedCost: cost,
		})
	}

	kpi := map[string]any{
		"total":           len(items),
		"win11Compliant":  win11Count,
		"win10Upgradable": win10Upgradable,
		"win10Replace":    win10Replace,
		"legacyEol":       legacyCount,
		"estimatedBudget": float64(win10Replace+legacyCount) * unitReplaceBudget,
	}
	return items, kpi
}

// MatchIdleAssetForDemand 在闲置/备用池中按设备类型与最低内存要求匹配性价比最高的可调拨设备。
func MatchIdleAssetForDemand(idleAssets []model.Asset, req model.ReutilizationMatchRequest) model.ReutilizationMatchResult {
	var bestCandidate *model.Asset
	bestScore := -1

	for index := range idleAssets {
		candidate := &idleAssets[index]
		if req.DeviceType != "" && req.DeviceType != "不限类型" && !strings.Contains(candidate.DeviceType, req.DeviceType) {
			continue
		}
		ramGB := ParseRamGB(candidate.RAM)
		if req.MinRamGB > 0 && ramGB < req.MinRamGB {
			continue
		}

		// 评分：优先内存满足且接近需求、其次有 SSD、其次较新
		score := 60
		if ramGB >= 16 {
			score += 25
		} else if ramGB >= 8 {
			score += 15
		}
		if strings.Contains(strings.ToUpper(candidate.HardDisk+candidate.DiskType), "SSD") || strings.Contains(strings.ToUpper(candidate.HardDisk+candidate.DiskType), "NVME") {
			score += 10
		}
		if candidate.Status == "闲置" {
			score += 5
		}

		if score > bestScore {
			bestScore = score
			bestCandidate = candidate
		}
	}

	if bestCandidate == nil {
		return model.ReutilizationMatchResult{
			Found:    false,
			Headline: "当前闲置/备用库存中暂无满足该配置要求的设备，建议按流程发起新购申请。",
		}
	}

	savings := 4800.0
	if bestCandidate.BuyPrice != nil && *bestCandidate.BuyPrice > 0 {
		savings = *bestCandidate.BuyPrice * 0.75
	}

	return model.ReutilizationMatchResult{
		Found:            true,
		RecommendedAsset: bestCandidate,
		MatchScore:       bestScore,
		EstimatedSavings: math.Round(savings),
		Headline: fmt.Sprintf("推荐优先调拨：%s（%s %s / %s / %s），预计为公司节约新购支出约 ¥%.0f 元",
			bestCandidate.SwNo, bestCandidate.Brand, bestCandidate.Model, bestCandidate.Processor, bestCandidate.RAM, savings),
	}
}

// SimulateClassificationDryRun 仿真试跑分类规则与 IPAM 网段策略，返回拟变更列表（不修改数据库）。
// 评估顺序与原 C# AssetClassificationEngine 严格对齐：
// 1. 先按 IPAM 子网策略判定基础网络模式（生产网隔离具备最高隔离优先级）；
// 2. 再按 Priority 升序使用 AND 逻辑匹配分类规则（所有非空条件必须同时满足）；
// 3. 保留未变动的字段，仅输出真实存在变更的差异项。
func SimulateClassificationDryRun(
	assets []model.Asset,
	rules []model.ClassificationRule,
	subnets []model.SubnetZoneRule,
) []model.ClassificationDryRunDiff {
	diffs := []model.ClassificationDryRunDiff{}

	for _, assetItem := range assets {
		if assetItem.Status == "报废" || assetItem.Status == "Retired" {
			continue
		}

		proposedType := assetItem.DeviceType
		proposedMode := assetItem.NetworkMode
		matchedRuleName := ""
		matchedConfidence := 0
		matchedSubnetMode := ""

		// 1. 先评估 IPAM 网段安全策略
		primaryIP := net.ParseIP(extractPrimaryIP(assetItem.IPAddress))
		if primaryIP != nil {
			for _, subnet := range subnets {
				if !subnet.IsEnabled {
					continue
				}
				if _, ipNet, err := net.ParseCIDR(strings.TrimSpace(subnet.SubnetCIDR)); err == nil && ipNet.Contains(primaryIP) {
					if subnet.NetworkMode != "" {
						proposedMode = subnet.NetworkMode
						matchedSubnetMode = subnet.NetworkMode
					}
					matchedRuleName = "网段策略: " + subnet.ZoneName
					matchedConfidence = 92
					break
				}
			}
		}

		// 2. 按 Priority 升序匹配分类规则（严格 AND 关系）
		for _, rule := range rules {
			if !rule.IsEnabled {
				continue
			}
			if ruleMatchesAsset(rule, assetItem) {
				if rule.TargetDeviceType != "" {
					proposedType = rule.TargetDeviceType
				}
				if rule.TargetNetworkMode != "" {
					// 物理隔离红线：若设备已处于「生产网隔离」子网，不允许普通办公规则覆盖为「办公网在线」
					if matchedSubnetMode != "生产网隔离" || rule.TargetNetworkMode == "生产网隔离" {
						proposedMode = rule.TargetNetworkMode
					}
				}
				matchedRuleName = rule.RuleName
				matchedConfidence = rule.Confidence
				break
			}
		}

		if matchedRuleName == "" {
			continue
		}
		if proposedType == assetItem.DeviceType && proposedMode == assetItem.NetworkMode {
			continue
		}

		changes := []string{}
		if proposedType != assetItem.DeviceType {
			changes = append(changes, fmt.Sprintf("类型: %s → %s", assetItem.DeviceType, proposedType))
		}
		if proposedMode != assetItem.NetworkMode {
			changes = append(changes, fmt.Sprintf("网络模式: %s → %s", assetItem.NetworkMode, proposedMode))
		}

		diffs = append(diffs, model.ClassificationDryRunDiff{
			SwNo:            assetItem.SwNo,
			HostName:        assetItem.HostName,
			IPAddress:       assetItem.IPAddress,
			OldDeviceType:   assetItem.DeviceType,
			NewDeviceType:   proposedType,
			OldNetworkMode:  assetItem.NetworkMode,
			NewNetworkMode:  proposedMode,
			MatchedRuleName: matchedRuleName,
			Confidence:      matchedConfidence,
			ChangeSummary:   strings.Join(changes, "；"),
		})
	}
	return diffs
}

// ruleMatchesAsset 使用严格 AND 逻辑检验资产是否同时满足分类规则的全部非空条件，
// 与原 C# AssetClassificationEngine.IsRuleMatch 语义完全一致，防止仅凭厂商名误判所有电脑。
func ruleMatchesAsset(rule model.ClassificationRule, assetItem model.Asset) bool {
	hasAnyCondition := false

	// 仅依赖实时探测端口的规则在离线台账仿真中无端口上下文，直接跳过避免误判
	if strings.TrimSpace(rule.PortsPattern) != "" {
		return false
	}

	// 纯 SNMP 规则（无厂商/型号条件）在离线台账仿真中无 SNMP 上下文，直接跳过
	if strings.TrimSpace(rule.SnmpDescrPattern) != "" &&
		strings.TrimSpace(rule.ManufacturerPattern) == "" &&
		strings.TrimSpace(rule.ModelPattern) == "" {
		return false
	}

	if cidr := strings.TrimSpace(rule.SubnetCIDR); cidr != "" {
		hasAnyCondition = true
		primaryIP := net.ParseIP(extractPrimaryIP(assetItem.IPAddress))
		if primaryIP == nil {
			return false
		}
		_, ipNet, parseErr := net.ParseCIDR(cidr)
		if parseErr != nil || !ipNet.Contains(primaryIP) {
			return false
		}
	}

	if mfgPattern := strings.TrimSpace(rule.ManufacturerPattern); mfgPattern != "" {
		hasAnyCondition = true
		combinedBrandModel := strings.TrimSpace(assetItem.Brand + " " + assetItem.Model)
		if !matchPatternIgnoreCase(mfgPattern, assetItem.Brand) && !matchPatternIgnoreCase(mfgPattern, combinedBrandModel) {
			return false
		}
	}

	// 防误判护栏：ThinkPad / IdeaPad 属于笔记本电脑型号，禁止被含 "Pad" 子串的平板规则误判为平板电脑
	if strings.Contains(rule.TargetDeviceType, "平板") {
		lowerModel := strings.ToLower(assetItem.Model)
		if strings.Contains(lowerModel, "thinkpad") || strings.Contains(lowerModel, "ideapad") {
			return false
		}
	}

	if modelPattern := strings.TrimSpace(rule.ModelPattern); modelPattern != "" {
		hasAnyCondition = true
		if !matchPatternIgnoreCase(modelPattern, assetItem.Model) {
			return false
		}
	}

	if hostPattern := strings.TrimSpace(rule.HostnamePattern); hostPattern != "" {
		hasAnyCondition = true
		if !matchPatternIgnoreCase(hostPattern, assetItem.HostName) {
			return false
		}
	}

	if ouiPattern := strings.TrimSpace(rule.MacOuiPattern); ouiPattern != "" {
		hasAnyCondition = true
		if !matchMacOuiPrefix(assetItem.MacAddress, ouiPattern) {
			return false
		}
	}

	if chassisPattern := strings.TrimSpace(rule.ChassisTypesPattern); chassisPattern != "" {
		hasAnyCondition = true
		if !matchGuessedChassisType(assetItem.DeviceType, chassisPattern) {
			return false
		}
	}

	return hasAnyCondition
}

// matchMacOuiPrefix 校验 MAC 地址是否命中竖线/逗号分隔的 OUI 前缀清单。
func matchMacOuiPrefix(rawMacAddress, ouiPattern string) bool {
	normalizedMac := strings.ToUpper(strings.ReplaceAll(strings.TrimSpace(rawMacAddress), "-", ":"))
	if normalizedMac == "" {
		return false
	}
	for _, token := range strings.FieldsFunc(ouiPattern, func(r rune) bool { return r == '|' || r == ',' || r == ';' }) {
		cleanPrefix := strings.ToUpper(strings.ReplaceAll(strings.TrimSpace(token), "-", ":"))
		if cleanPrefix != "" && strings.HasPrefix(normalizedMac, cleanPrefix) {
			return true
		}
	}
	return false
}

// matchGuessedChassisType 依据资产现有设备类型映射常见 SMBIOS 机箱码（与 C# GuessChassisTypes 对齐）。
func matchGuessedChassisType(deviceType, chassisPattern string) bool {
	var guessedCodes []string
	switch {
	case strings.Contains(deviceType, "笔记本"):
		guessedCodes = []string{"8", "9", "10", "14"}
	case strings.Contains(deviceType, "台式"):
		guessedCodes = []string{"3", "4", "5", "6", "7"}
	case strings.Contains(deviceType, "平板"):
		guessedCodes = []string{"11", "30", "31", "32"}
	case strings.Contains(deviceType, "服务器"):
		guessedCodes = []string{"17", "23", "28"}
	default:
		return false
	}
	allowedSet := make(map[string]bool)
	for _, code := range strings.FieldsFunc(chassisPattern, func(r rune) bool { return r == '|' || r == ',' || r == ';' }) {
		if trimmed := strings.TrimSpace(code); trimmed != "" {
			allowedSet[trimmed] = true
		}
	}
	for _, code := range guessedCodes {
		if allowedSet[code] {
			return true
		}
	}
	return false
}

// isNonDesktopWorkstation 判断设备是否属于不参与 Windows 11 桌面迁移评估的外设、服务器或非 Windows 系统。
func isNonDesktopWorkstation(deviceType, osName string) bool {
	nonDesktopKeywords := []string{"显示器", "手机", "平板", "服务器", "虚拟机", "工控机", "安防", "监控"}
	for _, kw := range nonDesktopKeywords {
		if strings.Contains(deviceType, kw) {
			return true
		}
	}
	osLower := strings.ToLower(strings.TrimSpace(osName))
	nonDesktopOSKeywords := []string{
		"windows server", "server 20", "linux", "ubuntu", "centos",
		"debian", "redhat", "rocky", "macos", "mac os", "os x",
		"esxi", "vmware", "android", "ios", "harmonyos",
	}
	for _, kw := range nonDesktopOSKeywords {
		if strings.Contains(osLower, kw) {
			return true
		}
	}
	return false
}

func matchPatternIgnoreCase(pattern, targetText string) bool {
	if strings.TrimSpace(targetText) == "" {
		return false
	}
	compiled, err := regexp.Compile("(?i)" + pattern)
	if err != nil {
		return strings.Contains(strings.ToLower(targetText), strings.ToLower(pattern))
	}
	return compiled.MatchString(targetText)
}

func ParseRamGB(ramText string) int {
	if matches := ramGbRegex.FindStringSubmatch(ramText); len(matches) == 2 {
		if gb, err := strconv.Atoi(matches[1]); err == nil {
			return gb
		}
	}
	return 0
}

// ParseIntelCpuGen 从处理器字符串提取 Intel 酷睿代际：
// - 5 位型号（如 i5-12400 / i7-13700）：前两位即代际（10~14 代）；
// - 4 位型号且以 10~19 开头（如 i5-1135G7 / i5-1240P / i5-1335U 移动版）：前两位即代际；
// - 其余 4 位型号（如 i5-7200U / i5-8250U）：第 1 位即代际（2~9 代）。
func ParseIntelCpuGen(cpuText string) int {
	if matches := intelCoreGenRegex.FindStringSubmatch(cpuText); len(matches) == 2 {
		modelNum := matches[1]
		if len(modelNum) == 5 {
			if gen, err := strconv.Atoi(modelNum[:2]); err == nil {
				return gen
			}
		} else if len(modelNum) == 4 {
			if strings.HasPrefix(modelNum, "1") {
				if gen, err := strconv.Atoi(modelNum[:2]); err == nil {
					return gen
				}
			}
			if gen, err := strconv.Atoi(modelNum[:1]); err == nil {
				return gen
			}
		}
	}
	return 0
}

func isNetworkDeviceType(deviceType string) bool {
	for _, netType := range model.NetworkDeviceTypes {
		if strings.EqualFold(deviceType, netType) {
			return true
		}
	}
	return false
}
