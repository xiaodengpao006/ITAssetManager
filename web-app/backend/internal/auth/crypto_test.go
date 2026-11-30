package auth

import (
	"testing"
	"time"
)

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

func TestLoginRateLimiterLockoutAndReset(t *testing.T) {
	limiter := NewLoginRateLimiter(3, 5*time.Minute, 2*time.Minute)
	for i := 0; i < 3; i++ {
		if ok, _, _ := limiter.CheckAllowed("10.0.0.1", "admin"); !ok {
			t.Fatalf("expected attempt %d to be allowed before reaching threshold", i+1)
		}
		limiter.RecordFailure("10.0.0.1", "admin")
	}
	if ok, sec, _ := limiter.CheckAllowed("10.0.0.1", "admin"); ok || sec <= 0 {
		t.Fatalf("expected account to be locked after 3 failures, got ok=%v sec=%d", ok, sec)
	}
	// 其他账号或 IP 不受影响
	if ok, _, _ := limiter.CheckAllowed("10.0.0.2", "admin"); !ok {
		t.Fatalf("expected different IP to remain allowed")
	}
	// 登录成功清空锁定
	limiter.RecordSuccess("10.0.0.1", "admin")
	if ok, _, _ := limiter.CheckAllowed("10.0.0.1", "admin"); !ok {
		t.Fatalf("expected account to be unlocked after RecordSuccess")
	}
}
