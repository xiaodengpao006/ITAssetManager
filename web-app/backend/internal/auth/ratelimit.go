package auth

import (
	"fmt"
	"strings"
	"sync"
	"time"
)

// loginAttemptRecord 记录单个「来源 IP + 登录账号」的近期失败次数与锁定截止时间。
type loginAttemptRecord struct {
	failureCount  int
	windowStarted time.Time
	lockedUntil   time.Time
	lastTouched   time.Time
}

// LoginRateLimiter 是纯内存并发安全的登录防暴力破解限流器。
// 规则：在统计窗口内（默认 5 分钟）连续登录失败达到阈值（默认 10 次）时，临时锁定该来源 IP + 账号（默认 10 分钟）。
type LoginRateLimiter struct {
	mutex          sync.Mutex
	maxFailures    int
	windowDuration time.Duration
	lockDuration   time.Duration
	attemptMap     map[string]*loginAttemptRecord
}

// NewLoginRateLimiter 创建一个登录防爆破限流器实例。
func NewLoginRateLimiter(maxFailures int, windowDuration, lockDuration time.Duration) *LoginRateLimiter {
	if maxFailures <= 0 {
		maxFailures = 10
	}
	if windowDuration <= 0 {
		windowDuration = 5 * time.Minute
	}
	if lockDuration <= 0 {
		lockDuration = 10 * time.Minute
	}
	return &LoginRateLimiter{
		maxFailures:    maxFailures,
		windowDuration: windowDuration,
		lockDuration:   lockDuration,
		attemptMap:     make(map[string]*loginAttemptRecord),
	}
}

func buildLoginLimitKey(clientIP, username string) string {
	return strings.TrimSpace(clientIP) + "|" + strings.ToLower(strings.TrimSpace(username))
}

// CheckAllowed 在校验密码前检查该 IP + 账号是否正处于临时锁定状态。
// 若已锁定，返回剩余锁定秒数与提示消息。
func (limiter *LoginRateLimiter) CheckAllowed(clientIP, username string) (allowed bool, remainingSeconds int, hintMessage string) {
	limiter.mutex.Lock()
	defer limiter.mutex.Unlock()

	now := time.Now()
	limitKey := buildLoginLimitKey(clientIP, username)
	record, exists := limiter.attemptMap[limitKey]
	if !exists {
		return true, 0, ""
	}
	if now.Before(record.lockedUntil) {
		remaining := int(time.Until(record.lockedUntil).Seconds()) + 1
		return false, remaining, fmt.Sprintf("登录失败次数过多，该账号已临时锁定，请 %d 秒后重试", remaining)
	}
	// 锁定已过期则允许再次尝试并清理旧计数
	if !record.lockedUntil.IsZero() && now.After(record.lockedUntil) {
		delete(limiter.attemptMap, limitKey)
	}
	return true, 0, ""
}

// RecordFailure 记录一次密码错误；达到失败阈值后立即触发临时锁定。
func (limiter *LoginRateLimiter) RecordFailure(clientIP, username string) {
	limiter.mutex.Lock()
	defer limiter.mutex.Unlock()

	now := time.Now()
	limiter.pruneStaleRecordsLocked(now)

	limitKey := buildLoginLimitKey(clientIP, username)
	record, exists := limiter.attemptMap[limitKey]
	if !exists || now.Sub(record.windowStarted) > limiter.windowDuration {
		limiter.attemptMap[limitKey] = &loginAttemptRecord{
			failureCount:  1,
			windowStarted: now,
			lastTouched:   now,
		}
		return
	}

	record.failureCount++
	record.lastTouched = now
	if record.failureCount >= limiter.maxFailures {
		record.lockedUntil = now.Add(limiter.lockDuration)
	}
}

// RecordSuccess 登录成功后清空该 IP + 账号的失败计数。
func (limiter *LoginRateLimiter) RecordSuccess(clientIP, username string) {
	limiter.mutex.Lock()
	defer limiter.mutex.Unlock()
	delete(limiter.attemptMap, buildLoginLimitKey(clientIP, username))
}

// pruneStaleRecordsLocked 在记录数较多时惰性清理过期条目，防止长时间运行内存缓慢增长。
func (limiter *LoginRateLimiter) pruneStaleRecordsLocked(now time.Time) {
	if len(limiter.attemptMap) < 500 {
		return
	}
	staleCutoff := now.Add(-limiter.lockDuration - limiter.windowDuration)
	for key, rec := range limiter.attemptMap {
		if rec.lastTouched.Before(staleCutoff) && now.After(rec.lockedUntil) {
			delete(limiter.attemptMap, key)
		}
	}
}
