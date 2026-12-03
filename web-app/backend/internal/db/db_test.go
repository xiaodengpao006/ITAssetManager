package db

import (
	"strings"
	"testing"
)

func TestNormalizeSQLServerDSN(t *testing.T) {
	ado := "Server=10.190.48.10,1433;Database=ITAssetDb;User Id=sa;Password=P@ss#123;TrustServerCertificate=True;"
	got := NormalizeSQLServerDSN(ado)
	if !strings.HasPrefix(got, "sqlserver://sa:") || !strings.Contains(got, "@10.190.48.10:1433") || !strings.Contains(got, "database=ITAssetDb") {
		t.Fatalf("unexpected normalized DSN: %s", got)
	}

	trusted := `Server=.\SQLEXPRESS;Initial Catalog=ITAssetDb;Trusted_Connection=True;`
	gotTrusted := NormalizeSQLServerDSN(trusted)
	if !strings.HasPrefix(gotTrusted, "sqlserver://127.0.0.1/SQLEXPRESS") {
		t.Fatalf("unexpected trusted named-instance DSN: %s", gotTrusted)
	}

	rawURL := "sqlserver://sa:123@localhost:1433?database=ITAssetDb"
	if NormalizeSQLServerDSN(rawURL) != rawURL {
		t.Fatalf("expected sqlserver:// URL to pass through unchanged")
	}

	// 验证 Encrypt=True;TrustServerCertificate=True 保留加密且不被误降级为 encrypt=disable
	encryptedSelfSigned := "Server=10.190.48.10,1433;Database=ITAssetDb;User Id=sa;Password=Secret123;Encrypt=True;TrustServerCertificate=True;"
	gotEncrypted := NormalizeSQLServerDSN(encryptedSelfSigned)
	if !strings.Contains(gotEncrypted, "encrypt=true") || !strings.Contains(gotEncrypted, "TrustServerCertificate=true") {
		t.Fatalf("expected encrypt=true and TrustServerCertificate=true, got: %s", gotEncrypted)
	}
	if strings.Contains(gotEncrypted, "encrypt=disable") {
		t.Fatalf("unexpected encrypt=disable when Encrypt=True was requested: %s", gotEncrypted)
	}

	// 验证 Encrypt=False 才关闭加密
	plainConn := "Server=10.190.48.10,1433;Database=ITAssetDb;User Id=sa;Password=Secret123;Encrypt=False;"
	gotPlain := NormalizeSQLServerDSN(plainConn)
	if !strings.Contains(gotPlain, "encrypt=disable") {
		t.Fatalf("expected encrypt=disable for Encrypt=False, got: %s", gotPlain)
	}
}
