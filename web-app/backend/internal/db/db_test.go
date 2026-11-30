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
}
