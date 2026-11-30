package auth

import "testing"

func TestPBKDF2HashAndVerify(t *testing.T) {
	hash, err := HashPassword("Admin@2026!")
	if err != nil {
		t.Fatalf("HashPassword failed: %v", err)
	}
	if ok, upgrade := VerifyPassword("Admin@2026!", hash); !ok || upgrade {
		t.Fatalf("expected valid hash match without upgrade, got ok=%v upgrade=%v", ok, upgrade)
	}
	if ok, _ := VerifyPassword("WrongPass", hash); ok {
		t.Fatalf("expected wrong password to fail")
	}

	// Legacy plaintext compatibility
	if ok, upgrade := VerifyPassword("legacy123", "legacy123"); !ok || !upgrade {
		t.Fatalf("expected legacy plaintext match with upgrade flag")
	}
}

func TestJWTAndRBACScope(t *testing.T) {
	tm := NewTokenManager("unit-test-secret-32-bytes-long!!", 4)
	tok, _, err := tm.Issue(7, "site_mgr", "张工", "SiteAdmin", "BGX")
	if err != nil {
		t.Fatalf("Issue failed: %v", err)
	}
	claims, err := tm.Parse(tok)
	if err != nil {
		t.Fatalf("Parse failed: %v", err)
	}
	if claims.Username != "site_mgr" || !claims.CanEditAssets() || claims.IsAdmin() {
		t.Fatalf("unexpected role flags: %+v", claims)
	}
	if claims.ScopedSite() != "BGX" {
		t.Fatalf("expected scoped site BGX, got %q", claims.ScopedSite())
	}
}
