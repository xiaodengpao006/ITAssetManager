package auth

import (
	"crypto/subtle"
	"errors"
	"net/http"
	"strings"
	"time"

	"github.com/gin-gonic/gin"
	"github.com/golang-jwt/jwt/v5"
)

// ContextUserKey 是在 Gin 请求上下文中存放当前登录用户声明的键名。
const ContextUserKey = "auth_user"

// Claims 定义写入 JWT 令牌的用户身份与权限载荷。
type Claims struct {
	UserID       int    `json:"uid"`
	Username     string `json:"username"`
	RealName     string `json:"realName"`
	Role         string `json:"role"`
	AssignedSite string `json:"assignedSite"`
	jwt.RegisteredClaims
}

// IsAdmin 判断用户是否具备最高管理权限（SuperAdmin / Admin / System）。
func (claims *Claims) IsAdmin() bool {
	return strings.EqualFold(claims.Role, "Admin") ||
		strings.EqualFold(claims.Role, "SuperAdmin") ||
		strings.EqualFold(claims.Role, "System")
}

// IsSiteAdmin 判断用户是否为单厂区管理员。
func (claims *Claims) IsSiteAdmin() bool {
	return strings.EqualFold(claims.Role, "SiteAdmin")
}

// IsHelpdesk 判断用户是否为服务台运维人员。
func (claims *Claims) IsHelpdesk() bool {
	return strings.EqualFold(claims.Role, "Helpdesk")
}

// CanEditAssets 判断用户是否允许新增、编辑、流转资产。
func (claims *Claims) CanEditAssets() bool {
	return claims.IsAdmin() || claims.IsSiteAdmin() || claims.IsHelpdesk()
}

// CanDeleteAssets 判断用户是否允许永久删除回收站资产。
func (claims *Claims) CanDeleteAssets() bool {
	return claims.IsAdmin()
}

// CanManageSystem 判断用户是否允许管理账号与系统配置。
func (claims *Claims) CanManageSystem() bool {
	return claims.IsAdmin()
}

// ScopedSite 返回厂区管理员受限的数据厂区；返回空字符串表示可查看全部厂区。
func (claims *Claims) ScopedSite() string {
	if claims.IsSiteAdmin() {
		trimmedSite := strings.TrimSpace(claims.AssignedSite)
		if trimmedSite != "" && trimmedSite != "全部" {
			return trimmedSite
		}
	}
	return ""
}

// DisplayOperator 返回写入审计日志的操作人姓名（优先使用真实姓名）。
func (claims *Claims) DisplayOperator() string {
	if strings.TrimSpace(claims.RealName) != "" {
		return strings.TrimSpace(claims.RealName)
	}
	return claims.Username
}

// TokenManager 封装 JWT 的签发（Issue）与验签解析（Parse）。
type TokenManager struct {
	signingSecret  []byte
	tokenLifetime  time.Duration
}

// NewTokenManager 创建一个 JWT 令牌管理器。
func NewTokenManager(signingSecret string, expireHours int) *TokenManager {
	return &TokenManager{
		signingSecret: []byte(signingSecret),
		tokenLifetime: time.Duration(expireHours) * time.Hour,
	}
}

// Issue 根据用户信息签发 HS256 JWT 字符串，并返回过期时间。
func (manager *TokenManager) Issue(
	userID int,
	username string,
	realName string,
	role string,
	assignedSite string,
) (string, time.Time, error) {
	issuedAt := time.Now()
	expiresAt := issuedAt.Add(manager.tokenLifetime)

	claims := Claims{
		UserID:       userID,
		Username:     username,
		RealName:     realName,
		Role:         role,
		AssignedSite: assignedSite,
		RegisteredClaims: jwt.RegisteredClaims{
			Subject:   username,
			IssuedAt:  jwt.NewNumericDate(issuedAt),
			ExpiresAt: jwt.NewNumericDate(expiresAt),
			Issuer:    "ITAssetManager.Web",
		},
	}

	jwtToken := jwt.NewWithClaims(jwt.SigningMethodHS256, claims)
	signedToken, signErr := jwtToken.SignedString(manager.signingSecret)
	return signedToken, expiresAt, signErr
}

// Parse 验证 JWT 签名和有效期，并返回解析后的用户 Claims。
func (manager *TokenManager) Parse(rawToken string) (*Claims, error) {
	parsedToken, parseErr := jwt.ParseWithClaims(rawToken, &Claims{}, func(token *jwt.Token) (any, error) {
		// 强制检查签名算法，防止算法替换漏洞
		if _, isHMAC := token.Method.(*jwt.SigningMethodHMAC); !isHMAC {
			return nil, errors.New("不支持的 JWT 签名算法")
		}
		return manager.signingSecret, nil
	})
	if parseErr != nil {
		return nil, parseErr
	}
	claims, isValidClaims := parsedToken.Claims.(*Claims)
	if !isValidClaims || !parsedToken.Valid {
		return nil, errors.New("令牌载荷无效")
	}
	return claims, nil
}

// RequireAuth 是 Gin 中间件：校验请求头 Authorization: Bearer <JWT>（或查询参数 access_token）。
func RequireAuth(tokenManager *TokenManager) gin.HandlerFunc {
	return func(ginCtx *gin.Context) {
		rawToken := ""
		authHeader := strings.TrimSpace(ginCtx.GetHeader("Authorization"))
		if strings.HasPrefix(strings.ToLower(authHeader), "bearer ") {
			rawToken = strings.TrimSpace(authHeader[7:])
		} else if queryToken := strings.TrimSpace(ginCtx.Query("access_token")); queryToken != "" {
			rawToken = queryToken
		}

		if rawToken == "" {
			ginCtx.AbortWithStatusJSON(http.StatusUnauthorized, gin.H{"error": "未登录或令牌缺失"})
			return
		}

		claims, parseErr := tokenManager.Parse(rawToken)
		if parseErr != nil {
			ginCtx.AbortWithStatusJSON(http.StatusUnauthorized, gin.H{"error": "登录状态已失效，请重新登录"})
			return
		}

		ginCtx.Set(ContextUserKey, claims)
		ginCtx.Next()
	}
}

// RequireCanEdit 是 Gin 中间件：要求用户具备资产编辑权限（Admin / SiteAdmin / Helpdesk）。
func RequireCanEdit() gin.HandlerFunc {
	return func(ginCtx *gin.Context) {
		currentUser := CurrentUser(ginCtx)
		if currentUser == nil || !currentUser.CanEditAssets() {
			ginCtx.AbortWithStatusJSON(http.StatusForbidden, gin.H{"error": "权限不足：需要资产管理或服务台权限"})
			return
		}
		ginCtx.Next()
	}
}

// RequireAdmin 是 Gin 中间件：要求用户具备系统管理员权限。
func RequireAdmin() gin.HandlerFunc {
	return func(ginCtx *gin.Context) {
		currentUser := CurrentUser(ginCtx)
		if currentUser == nil || !currentUser.IsAdmin() {
			ginCtx.AbortWithStatusJSON(http.StatusForbidden, gin.H{"error": "权限不足：需要系统管理员权限"})
			return
		}
		ginCtx.Next()
	}
}

// RequireAgentToken 是 Gin 中间件：校验 Agent 终端上报使用的共享令牌（X-Agent-Token 或 ?token=）。
func RequireAgentToken(expectedToken string) gin.HandlerFunc {
	return func(ginCtx *gin.Context) {
		if expectedToken == "" {
			ginCtx.Next()
			return
		}
		providedToken := ginCtx.GetHeader("X-Agent-Token")
		if providedToken == "" {
			providedToken = ginCtx.Query("token")
		}
		if subtle.ConstantTimeCompare([]byte(providedToken), []byte(expectedToken)) != 1 {
			ginCtx.AbortWithStatusJSON(http.StatusUnauthorized, gin.H{"error": "令牌无效"})
			return
		}
		ginCtx.Next()
	}
}

// CurrentUser 从 Gin 请求上下文中取出已认证的用户信息。
func CurrentUser(ginCtx *gin.Context) *Claims {
	if value, exists := ginCtx.Get(ContextUserKey); exists {
		if claims, ok := value.(*Claims); ok {
			return claims
		}
	}
	return nil
}
