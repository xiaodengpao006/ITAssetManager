// package db 负责 SQL Server 连接串格式标准化与数据库连接池初始化。
package db

import (
	"context"
	"fmt"
	"net/url"
	"strings"
	"time"

	"github.com/jmoiron/sqlx"
	// 匿名导入（前缀 _）用于执行驱动包的 init()，向 database/sql 注册 "sqlserver" 驱动
	_ "github.com/microsoft/go-mssqldb"
)

// NormalizeSQLServerDSN 将标准 sqlserver:// URL 或传统 C# ADO.NET 连接串
// （如 "Server=127.0.0.1,1433;Database=ITAssetDb;User Id=sa;Password=xxx;"）
// 统一转换为 go-mssqldb 驱动可识别的 DSN URL。
func NormalizeSQLServerDSN(rawConnectionString string) string {
	trimmed := strings.TrimSpace(rawConnectionString)
	if trimmed == "" {
		return ""
	}
	if strings.HasPrefix(strings.ToLower(trimmed), "sqlserver://") {
		return trimmed
	}

	// 将分号分隔的 ADO.NET 键值对解析到 map 中
	connOptions := make(map[string]string)
	for _, segment := range strings.Split(trimmed, ";") {
		segment = strings.TrimSpace(segment)
		if segment == "" {
			continue
		}
		equalIndex := strings.Index(segment, "=")
		if equalIndex <= 0 {
			continue
		}
		optionKey := strings.ToLower(strings.TrimSpace(segment[:equalIndex]))
		optionVal := strings.TrimSpace(segment[equalIndex+1:])
		connOptions[optionKey] = optionVal
	}

	rawServer := firstNonEmptyString(connOptions["server"], connOptions["data source"], connOptions["addr"], connOptions["address"], "127.0.0.1")
	databaseName := firstNonEmptyString(connOptions["database"], connOptions["initial catalog"], "ITAssetDb")
	username := firstNonEmptyString(connOptions["user id"], connOptions["uid"], connOptions["user"])
	password := firstNonEmptyString(connOptions["password"], connOptions["pwd"])

	// 判断是否启用 Windows 域集成认证（SSPI / Trusted_Connection）
	useTrustedAuth := strings.EqualFold(connOptions["trusted_connection"], "true") ||
		strings.EqualFold(connOptions["trusted_connection"], "yes") ||
		strings.EqualFold(connOptions["integrated security"], "true") ||
		strings.EqualFold(connOptions["integrated security"], "sspi")

	// 解析 SQL Server 特有的 "主机,端口" 和 "主机\实例名" 语法
	hostAddress := rawServer
	portNumber := ""
	instanceName := ""
	if strings.Contains(rawServer, ",") {
		parts := strings.SplitN(rawServer, ",", 2)
		hostAddress = strings.TrimSpace(parts[0])
		portNumber = strings.TrimSpace(parts[1])
	}
	if strings.Contains(hostAddress, `\`) {
		parts := strings.SplitN(hostAddress, `\`, 2)
		hostAddress = strings.TrimSpace(parts[0])
		instanceName = strings.TrimSpace(parts[1])
	}
	if hostAddress == "." || strings.EqualFold(hostAddress, "(local)") {
		hostAddress = "127.0.0.1"
	}

	queryParams := url.Values{}
	queryParams.Set("database", databaseName)
	queryParams.Set("app name", "ITAssetManager.Web.Go")

	// 兼容内网未部署受信任 TLS 证书的 SQL Server 实例：
	// 仅当显式设置 Encrypt=False/No 时关闭加密；当 TrustServerCertificate=True 且未禁用加密时保留加密并跳过自签校验。
	encryptSetting := strings.ToLower(strings.TrimSpace(connOptions["encrypt"]))
	if encryptSetting == "false" || encryptSetting == "no" || encryptSetting == "disable" {
		queryParams.Set("encrypt", "disable")
	} else if encryptSetting == "true" || encryptSetting == "yes" {
		queryParams.Set("encrypt", "true")
	}
	if strings.EqualFold(connOptions["trustservercertificate"], "true") {
		queryParams.Set("TrustServerCertificate", "true")
	}

	dsnURL := &url.URL{
		Scheme: "sqlserver",
		Host:   hostAddress,
	}
	if portNumber != "" {
		dsnURL.Host = fmt.Sprintf("%s:%s", hostAddress, portNumber)
	}
	if instanceName != "" {
		dsnURL.Path = "/" + instanceName
	}
	if !useTrustedAuth && username != "" {
		dsnURL.User = url.UserPassword(username, password)
	}
	dsnURL.RawQuery = queryParams.Encode()
	return dsnURL.String()
}

func firstNonEmptyString(candidates ...string) string {
	for _, candidate := range candidates {
		if strings.TrimSpace(candidate) != "" {
			return strings.TrimSpace(candidate)
		}
	}
	return ""
}

// Open 建立并预热 SQL Server 连接池，返回全局可并发复用的 *sqlx.DB 对象。
func Open(rawDSN string, maxOpenConns, maxIdleConns int) (*sqlx.DB, error) {
	normalizedDSN := NormalizeSQLServerDSN(rawDSN)
	if normalizedDSN == "" {
		return nil, fmt.Errorf("未配置数据库连接串（请设置 config.yaml 的 database.dsn 或放置 DbConnStr.local.txt）")
	}

	databasePool, openErr := sqlx.Open("sqlserver", normalizedDSN)
	if openErr != nil {
		return nil, openErr
	}
	databasePool.SetMaxOpenConns(maxOpenConns)
	databasePool.SetMaxIdleConns(maxIdleConns)
	databasePool.SetConnMaxLifetime(30 * time.Minute)
	databasePool.SetConnMaxIdleTime(5 * time.Minute)

	// 启动前执行 5 秒超时连通性探测，尽早暴露网络或凭据问题
	pingCtx, cancelPing := context.WithTimeout(context.Background(), 5*time.Second)
	defer cancelPing()
	if pingErr := databasePool.PingContext(pingCtx); pingErr != nil {
		_ = databasePool.Close()
		return nil, fmt.Errorf("连接 SQL Server 失败: %w", pingErr)
	}
	return databasePool, nil
}
