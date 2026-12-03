package config

import "testing"

// TestLoadExplicitConfigMissingError 验证显式传入不存在的 -config 文件路径时返回错误，而非静默回退默认密钥。
func TestLoadExplicitConfigMissingError(t *testing.T) {
	_, loadErr := Load("nonexistent_explicit_config_9999.yaml")
	if loadErr == nil {
		t.Fatalf("expected error when explicit -config file does not exist, got nil")
	}
}
