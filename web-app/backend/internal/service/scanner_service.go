// 本文件实现基于 Go 高并发协程池的局域网 CIDR / IP 区间主动发现扫描引擎。
package service

import (
	"context"
	"encoding/binary"
	"errors"
	"fmt"
	"net"
	"sort"
	"strconv"
	"strings"
	"sync"
	"time"

	"itassetmanager-web/internal/model"
)

const maxScanHostCount = 512

// ExpandTargetIPRange 解析单 IP、CIDR（如 10.190.48.0/24）或区间（如 10.190.48.1-50 / 10.190.48.1-10.190.48.50）。
// 为防止误扫 /8 超大网段拖垮内网，强制限制单次最多展开 512 个 IPv4 地址。
func ExpandTargetIPRange(rawRange string) ([]string, error) {
	trimmed := strings.TrimSpace(rawRange)
	if trimmed == "" {
		return nil, errors.New("请输入目标网段或 IP 区间")
	}

	// 1. 标准 CIDR 写法：10.190.48.0/24
	if strings.Contains(trimmed, "/") {
		_, ipNet, parseErr := net.ParseCIDR(trimmed)
		if parseErr != nil {
			return nil, fmt.Errorf("CIDR 网段格式无效: %w", parseErr)
		}
		ipv4 := ipNet.IP.To4()
		if ipv4 == nil {
			return nil, errors.New("当前仅支持 IPv4 CIDR 扫描")
		}
		ones, bits := ipNet.Mask.Size()
		hostCount := 1 << (bits - ones)
		if hostCount > maxScanHostCount+2 {
			return nil, fmt.Errorf("单次扫描上限为 %d 个地址，请缩小子网掩码（例如 /24）", maxScanHostCount)
		}
		startUint := binary.BigEndian.Uint32(ipv4)
		ipList := make([]string, 0, hostCount)
		for offset := 1; offset < hostCount-1 && len(ipList) < maxScanHostCount; offset++ {
			ipBytes := make([]byte, 4)
			binary.BigEndian.PutUint32(ipBytes, startUint+uint32(offset))
			ipList = append(ipList, net.IP(ipBytes).String())
		}
		if len(ipList) == 0 {
			ipList = append(ipList, ipv4.String())
		}
		return ipList, nil
	}

	// 2. 起止区间写法：10.190.48.1-50 或 10.190.48.1-10.190.48.50
	if strings.Contains(trimmed, "-") {
		parts := strings.SplitN(trimmed, "-", 2)
		startIP := net.ParseIP(strings.TrimSpace(parts[0])).To4()
		if startIP == nil {
			return nil, errors.New("起始 IPv4 地址格式无效")
		}
		endPart := strings.TrimSpace(parts[1])
		var endIP net.IP
		if strings.Contains(endPart, ".") {
			endIP = net.ParseIP(endPart).To4()
		} else {
			lastOctet, convErr := strconv.Atoi(endPart)
			if convErr == nil && lastOctet >= 0 && lastOctet <= 255 {
				endIP = net.IPv4(startIP[0], startIP[1], startIP[2], byte(lastOctet)).To4()
			}
		}
		if endIP == nil {
			return nil, errors.New("结束 IPv4 地址格式无效")
		}
		startNum := binary.BigEndian.Uint32(startIP)
		endNum := binary.BigEndian.Uint32(endIP)
		if endNum < startNum {
			return nil, errors.New("结束 IP 不能小于起始 IP")
		}
		if int(endNum-startNum)+1 > maxScanHostCount {
			return nil, fmt.Errorf("单次扫描区间不能超过 %d 个 IP", maxScanHostCount)
		}
		ipList := make([]string, 0, int(endNum-startNum)+1)
		for cur := startNum; cur <= endNum; cur++ {
			ipBytes := make([]byte, 4)
			binary.BigEndian.PutUint32(ipBytes, cur)
			ipList = append(ipList, net.IP(ipBytes).String())
		}
		return ipList, nil
	}

	// 3. 单个 IPv4 地址
	singleIP := net.ParseIP(trimmed).To4()
	if singleIP == nil {
		return nil, errors.New("无法识别的 IPv4 地址、CIDR 或区间格式")
	}
	return []string{singleIP.String()}, nil
}

// ScanSubnetConcurrent 使用受控并发协程池扫描全部目标 IP，返回所有在线存活设备并推断设备类型。
func ScanSubnetConcurrent(
	parentCtx context.Context,
	targetIPs []string,
	concurrency int,
	knownIPToSwNo map[string]string,
) []model.DiscoveredHostResult {
	if concurrency <= 0 {
		concurrency = 32
	}
	if concurrency > 64 {
		concurrency = 64
	}

	// 快速扫描重点端口集合
	scanPorts := []int{9100, 445, 3389, 5985, 22, 80, 443}
	semaphore := make(chan struct{}, concurrency)
	var waitGroup sync.WaitGroup
	var resultMutex sync.Mutex
	discoveredList := make([]model.DiscoveredHostResult, 0)

	for _, candidateIP := range targetIPs {
		waitGroup.Add(1)
		go func(ipAddr string) {
			defer waitGroup.Done()
			semaphore <- struct{}{}
			defer func() { <-semaphore }()

			openPorts := []int{}
			bestLatencyMs := 9999

			for _, portNum := range scanPorts {
				startTime := time.Now()
				dialer := net.Dialer{Timeout: 260 * time.Millisecond}
				conn, err := dialer.DialContext(parentCtx, "tcp", net.JoinHostPort(ipAddr, strconv.Itoa(portNum)))
				if err == nil {
					_ = conn.Close()
					ms := int(time.Since(startTime).Milliseconds())
					if ms < 1 {
						ms = 1
					}
					if ms < bestLatencyMs {
						bestLatencyMs = ms
					}
					openPorts = append(openPorts, portNum)
				}
			}

			if len(openPorts) == 0 {
				return
			}

			// 反查内网 DNS 主机名（设置短超时避免无 PTR 记录时阻塞）
			hostName := ""
			dnsCtx, cancelDNS := context.WithTimeout(parentCtx, 350*time.Millisecond)
			if names, err := net.DefaultResolver.LookupAddr(dnsCtx, ipAddr); err == nil && len(names) > 0 {
				hostName = strings.TrimRight(names[0], ".")
			}
			cancelDNS()

			portStrings := make([]string, 0, len(openPorts))
			for _, p := range openPorts {
				portStrings = append(portStrings, strconv.Itoa(p))
			}

			matchedSwNo := knownIPToSwNo[ipAddr]
			resultMutex.Lock()
			discoveredList = append(discoveredList, model.DiscoveredHostResult{
				IPAddress:         ipAddr,
				HostName:          hostName,
				LatencyMs:         bestLatencyMs,
				OpenPorts:         strings.Join(portStrings, ", "),
				GuessedDeviceType: InferDeviceTypeByPorts(openPorts),
				MatchedSwNo:       matchedSwNo,
				IsKnownAsset:      matchedSwNo != "",
			})
			resultMutex.Unlock()
		}(candidateIP)
	}
	waitGroup.Wait()

	sort.Slice(discoveredList, func(i, j int) bool {
		return discoveredList[i].IPAddress < discoveredList[j].IPAddress
	})
	return discoveredList
}

// InferDeviceTypeByPorts 根据开放端口组合启发式推断设备类别。
func InferDeviceTypeByPorts(openPorts []int) string {
	portSet := make(map[int]bool, len(openPorts))
	for _, portNum := range openPorts {
		portSet[portNum] = true
	}
	if portSet[9100] {
		return "打印机"
	}
	if portSet[3389] || portSet[445] || portSet[5985] {
		return "台式电脑"
	}
	if portSet[22] && !portSet[445] {
		return "交换机"
	}
	if portSet[80] || portSet[443] {
		return "路由器"
	}
	return "网络设备"
}
