// package service 存放跨仓储或无状态业务领域服务（如网络连通探测、Excel 导出）。
package service

import (
	"bytes"
	"context"
	"fmt"
	"net"
	"os/exec"
	"regexp"
	"strconv"
	"strings"
	"sync"
	"time"
)

// ProbeResult 表示单台设备的实时网络连通性探测结果。
type ProbeResult struct {
	Target    string `json:"target"`
	Online    bool   `json:"online"`
	NetStatus string `json:"netStatus"`
	LatencyMs *int   `json:"latencyMs"`
	OpenPorts string `json:"openPorts"`
}

// commonProbePorts 覆盖常见办公终端、网络设备与打印机管理端口。
var commonProbePorts = []int{80, 443, 22, 3389, 445, 9100, 161}

// pingOutputTimeRegex 使用纯 ASCII 匹配延迟数字（如 "=2ms"、"<1ms"），
// 兼容英文 UTF-8 与中文 GBK 编码下的 Windows ping.exe 输出。
var pingOutputTimeRegex = regexp.MustCompile(`(?i)[=<]\s*(\d+)\s*ms`)

// safeHostRegex 限制探测目标为合法 IP 或域名字符，防止前导 "-" / "/" 被 ping.exe 解释为参数。
var safeHostRegex = regexp.MustCompile(`^[A-Za-z0-9][A-Za-z0-9.:-]{0,252}$`)

// ParseWindowsPingOutput 解析 Windows ping.exe 原始字节输出。
// 必须同时包含 "TTL=" 才判定主机真正可达，防止网关返回 "无法访问目标主机"（退出码仍为 0）造成误报。
func ParseWindowsPingOutput(rawOutput []byte) (isReachable bool, latencyMs int) {
	if !bytes.Contains(bytes.ToUpper(rawOutput), []byte("TTL=")) {
		return false, 0
	}
	latencyMs = 1
	if matches := pingOutputTimeRegex.FindSubmatch(rawOutput); len(matches) == 2 {
		if parsedMs, parseErr := strconv.Atoi(string(matches[1])); parseErr == nil {
			if parsedMs < 1 {
				parsedMs = 1
			}
			latencyMs = parsedMs
		}
	}
	return true, latencyMs
}

// IsSafeProbeHost 检查探测目标是否安全（禁止 "-" / "/" 开头及非法字符）。
func IsSafeProbeHost(targetHost string) bool {
	return safeHostRegex.MatchString(targetHost)
}

// ProbeHost 对目标主机执行“并发 TCP 常见端口探测 + Windows 原生 ICMP Ping 兜底”。
// 说明：Go 使用 goroutine + sync.WaitGroup 同时探测多个端口，比串行检测快 6~7 倍。
func ProbeHost(parentCtx context.Context, rawTarget string) ProbeResult {
	primaryTarget := extractPrimaryIP(rawTarget)
	if primaryTarget == "" || !IsSafeProbeHost(primaryTarget) {
		return ProbeResult{Target: rawTarget, Online: false, NetStatus: "未知"}
	}

	var openPortLabels []string
	var bestLatencyMs *int
	var resultMutex sync.Mutex    // 互斥锁：保护多个并发协程对共享切片和变量的写入
	var portWaitGroup sync.WaitGroup // 等待组：等待全部端口探测协程结束

	for _, portNumber := range commonProbePorts {
		portWaitGroup.Add(1)
		go func(targetPort int) {
			defer portWaitGroup.Done()

			dialStart := time.Now()
			tcpDialer := net.Dialer{Timeout: 650 * time.Millisecond}
			tcpConn, dialErr := tcpDialer.DialContext(parentCtx, "tcp", net.JoinHostPort(primaryTarget, strconv.Itoa(targetPort)))
			if dialErr == nil {
				_ = tcpConn.Close()
				elapsedMs := int(time.Since(dialStart).Milliseconds())
				if elapsedMs < 1 {
					elapsedMs = 1
				}

				resultMutex.Lock()
				openPortLabels = append(openPortLabels, fmt.Sprintf("%d:开放", targetPort))
				if bestLatencyMs == nil || elapsedMs < *bestLatencyMs {
					latencyCopy := elapsedMs
					bestLatencyMs = &latencyCopy
				}
				resultMutex.Unlock()
			}
		}(portNumber)
	}
	portWaitGroup.Wait()

	if len(openPortLabels) > 0 {
		return ProbeResult{
			Target:    primaryTarget,
			Online:    true,
			NetStatus: "在线",
			LatencyMs: bestLatencyMs,
			OpenPorts: strings.Join(openPortLabels, ";"),
		}
	}

	// TCP 端口均不可达时，回退调用 Windows 原生 ping.exe（无需管理员 RAW Socket 权限）
	pingCtx, cancelPing := context.WithTimeout(parentCtx, 1800*time.Millisecond)
	defer cancelPing()

	pingCommand := exec.CommandContext(pingCtx, "ping", "-n", "1", "-w", "900", primaryTarget)
	pingOutput, pingErr := pingCommand.CombinedOutput()
	if pingErr == nil {
		if reachable, latencyMs := ParseWindowsPingOutput(pingOutput); reachable {
			return ProbeResult{
				Target:    primaryTarget,
				Online:    true,
				NetStatus: "在线",
				LatencyMs: &latencyMs,
				OpenPorts: "ICMP:通",
			}
		}
	}

	return ProbeResult{
		Target:    primaryTarget,
		Online:    false,
		NetStatus: "离线",
		OpenPorts: "",
	}
}

// extractPrimaryIP 从多网卡分号拼接的 IP 字段中取出第一个有效 IP/主机名。
func extractPrimaryIP(rawAddress string) string {
	trimmed := strings.TrimSpace(rawAddress)
	if trimmed == "" {
		return ""
	}
	for _, separator := range []string{";", ",", "/", " "} {
		if strings.Contains(trimmed, separator) {
			for _, part := range strings.Split(trimmed, separator) {
				if cleanPart := strings.TrimSpace(part); cleanPart != "" {
					return cleanPart
				}
			}
		}
	}
	return trimmed
}
