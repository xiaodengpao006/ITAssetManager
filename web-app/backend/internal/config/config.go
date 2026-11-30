// package config 负责加载和合并服务配置（YAML 文件、环境变量、历史连接串文件）。
package config

import (
	"fmt"
	"os"
	"path/filepath"
	"strings"

	"gopkg.in/yaml.v3"
)

// ServerConfig 定义 HTTP/HTTPS 监听端口、前端热更目录与跨域白名单。
type ServerConfig struct {
	WebAddr          string   `yaml:"web_addr"`
	TLSEnabled       bool     `yaml:"tls_enabled"`
	TLSCertFile      string   `yaml:"tls_cert_file"`
	TLSKeyFile       string   `yaml:"tls_key_file"`
	AgentAddr        string   `yaml:"agent_addr"`
	ExternalWebDir   string   `yaml:"external_web_dir"`
	CORSAllowOrigins []string `yaml:"cors_allow_origins"`
}

// DatabaseConfig 定义 SQL Server 连接字符串与连接池上限参数。
type DatabaseConfig struct {
	DSN              string `yaml:"dsn"`
	FallbackConnFile string `yaml:"fallback_conn_file"`
	MaxOpenConns     int    `yaml:"max_open_conns"`
	MaxIdleConns     int    `yaml:"max_idle_conns"`
}

// SecurityConfig 定义 JWT 用户会话密钥与 Agent 机器上报令牌。
type SecurityConfig struct {
	JWTSecret      string `yaml:"jwt_secret"`
	JWTExpireHours int    `yaml:"jwt_expire_hours"`
	AgentToken     string `yaml:"agent_token"`
}

// ServiceConfig 定义注册 Windows 系统服务时使用的名称和描述。
type ServiceConfig struct {
	Name        string `yaml:"name"`
	DisplayName string `yaml:"display_name"`
	Description string `yaml:"description"`
}

// LoggingConfig 定义持久化日志目录与按天保留周期（Windows 服务后台运行必备）。
type LoggingConfig struct {
	Dir        string `yaml:"dir"`
	RetainDays int    `yaml:"retain_days"`
}

// SchedulerConfig 定义 Go 后台无人值守定时巡检任务开关与执行周期。
type SchedulerConfig struct {
	Enabled                 bool `yaml:"enabled"`
	OpsProbeIntervalMinutes int  `yaml:"ops_probe_interval_minutes"`
	FSMScanIntervalHours    int  `yaml:"fsm_scan_interval_hours"`
	AutoMonthlySnapshot     bool `yaml:"auto_monthly_snapshot"`
}

// Config 是应用程序根配置结构体。
// BaseDir 字段带有 yaml:"-" 标签，表示仅在运行时记录配置文件所在目录，不参与 YAML 读写。
type Config struct {
	Server    ServerConfig    `yaml:"server"`
	Database  DatabaseConfig  `yaml:"database"`
	Security  SecurityConfig  `yaml:"security"`
	Service   ServiceConfig   `yaml:"service"`
	Logging   LoggingConfig   `yaml:"logging"`
	Scheduler SchedulerConfig `yaml:"scheduler"`
	BaseDir   string          `yaml:"-"`
}

// DefaultJWTSecret 是示例默认 JWT 密钥；生产部署必须在 config.yaml 或环境变量中替换。
const DefaultJWTSecret = "Replace-With-32Byte-Random-Secret-Key-2026!"

// Default 返回一套安全的默认配置，避免配置文件缺失部分字段时出现零值异常。
func Default() *Config {
	return &Config{
		Server: ServerConfig{
			WebAddr:          ":8080",
			AgentAddr:        ":5188",
			ExternalWebDir:   "web",
			CORSAllowOrigins: []string{"http://localhost:5173", "http://127.0.0.1:5173"},
		},
		Database: DatabaseConfig{
			FallbackConnFile: "DbConnStr.local.txt",
			MaxOpenConns:     50,
			MaxIdleConns:     10,
		},
		Security: SecurityConfig{
			JWTSecret:      DefaultJWTSecret,
			JWTExpireHours: 12,
			AgentToken:     "ChangeMe-ITAsset-Agent-2026",
		},
		Service: ServiceConfig{
			Name:        "ITAssetWebService",
			DisplayName: "ITAssetManager Web Server (Go+Vue3)",
			Description: "IT 资产全生命周期管理 Web 服务与 Agent 上报接收中心",
		},
		Logging: LoggingConfig{
			Dir:        "logs",
			RetainDays: 14,
		},
		Scheduler: SchedulerConfig{
			Enabled:                 true,
			OpsProbeIntervalMinutes: 5,
			FSMScanIntervalHours:    24,
			AutoMonthlySnapshot:     true,
		},
	}
}

// Load 读取配置文件并合并环境变量。
// 若显式传入 -config 路径但无法读取，直接返回错误以防止误用默认弱密钥启动。
// 若数据库 DSN 留空，自动按顺序查找同目录或发布目录中的 DbConnStr.local.txt。
func Load(explicitConfigPath string) (*Config, error) {
	appConfig := Default()

	executablePath, _ := os.Executable()
	executableDir := filepath.Dir(executablePath)
	workingDir, _ := os.Getwd()
	appConfig.BaseDir = executableDir

	trimmedExplicitPath := strings.TrimSpace(explicitConfigPath)
	if trimmedExplicitPath != "" {
		rawBytes, readErr := os.ReadFile(trimmedExplicitPath)
		if readErr != nil {
			return nil, fmt.Errorf("读取指定配置文件 %s 失败: %w", trimmedExplicitPath, readErr)
		}
		if unmarshalErr := yaml.Unmarshal(rawBytes, appConfig); unmarshalErr != nil {
			return nil, fmt.Errorf("解析配置文件 %s 失败: %w", trimmedExplicitPath, unmarshalErr)
		}
		appConfig.BaseDir = filepath.Dir(trimmedExplicitPath)
	} else {
		candidatePaths := []string{
			filepath.Join(workingDir, "config.yaml"),
			filepath.Join(executableDir, "config.yaml"),
		}
		for _, filePath := range candidatePaths {
			rawBytes, readErr := os.ReadFile(filePath)
			if readErr == nil {
				if unmarshalErr := yaml.Unmarshal(rawBytes, appConfig); unmarshalErr != nil {
					return nil, fmt.Errorf("解析配置文件 %s 失败: %w", filePath, unmarshalErr)
				}
				appConfig.BaseDir = filepath.Dir(filePath)
				break
			}
		}
	}

	// 允许使用环境变量覆盖配置项（适合 Windows 系统服务或容器环境注入敏感密钥）
	if envWebAddr := strings.TrimSpace(os.Getenv("ITASSET_WEB_ADDR")); envWebAddr != "" {
		appConfig.Server.WebAddr = envWebAddr
	}
	if envAgentAddr := strings.TrimSpace(os.Getenv("ITASSET_AGENT_ADDR")); envAgentAddr != "" {
		appConfig.Server.AgentAddr = envAgentAddr
	}
	if envDatabaseDSN := strings.TrimSpace(os.Getenv("ITASSET_DB_DSN")); envDatabaseDSN != "" {
		appConfig.Database.DSN = envDatabaseDSN
	}
	if envJWTSecret := strings.TrimSpace(os.Getenv("ITASSET_JWT_SECRET")); envJWTSecret != "" {
		appConfig.Security.JWTSecret = envJWTSecret
	}
	if envAgentToken := strings.TrimSpace(os.Getenv("ITASSET_AGENT_TOKEN")); envAgentToken != "" {
		appConfig.Security.AgentToken = envAgentToken
	}

	// 若未配置 database.dsn，尝试自动复用历史 WPF / Server 目录的 DbConnStr.local.txt
	if strings.TrimSpace(appConfig.Database.DSN) == "" && appConfig.Database.FallbackConnFile != "" {
		fallbackPaths := []string{
			filepath.Join(appConfig.BaseDir, appConfig.Database.FallbackConnFile),
			filepath.Join(workingDir, appConfig.Database.FallbackConnFile),
			filepath.Join(executableDir, appConfig.Database.FallbackConnFile),
			filepath.Join(workingDir, "..", "..", "release", "Server", appConfig.Database.FallbackConnFile),
			filepath.Join(workingDir, "..", "..", "release", "Wpf", appConfig.Database.FallbackConnFile),
		}
		for _, fallbackPath := range fallbackPaths {
			if rawText, err := os.ReadFile(fallbackPath); err == nil {
				connectionLine := strings.TrimSpace(string(rawText))
				if connectionLine != "" {
					appConfig.Database.DSN = connectionLine
					break
				}
			}
		}
	}

	// 参数下限兜底，防止错误配置导致连接池或令牌立即过期
	if appConfig.Database.MaxOpenConns <= 0 {
		appConfig.Database.MaxOpenConns = 50
	}
	if appConfig.Database.MaxIdleConns <= 0 {
		appConfig.Database.MaxIdleConns = 10
	}
	if appConfig.Security.JWTExpireHours <= 0 {
		appConfig.Security.JWTExpireHours = 12
	}

	return appConfig, nil
}
