// package auth 负责密码加盐哈希、JWT 会话签发与 HTTP 权限校验中间件。
package auth

import (
	"crypto/rand"
	"crypto/sha256"
	"crypto/subtle"
	"encoding/base64"
	"fmt"
	"strings"

	"golang.org/x/crypto/pbkdf2"
)

const (
	// HashPrefix 与原有 C# CryptoHelper.HashPrefix 完全一致，确保历史账号可直接登录 Web 端。
	HashPrefix            = "PBKDF2$"
	pbkdf2IterationCount  = 100_000
	passwordSaltByteSize  = 16
	derivedHashByteSize   = 32
)

// HashPassword 使用 PBKDF2-HMAC-SHA256 对明文密码加盐哈希。
// 返回格式："PBKDF2$<Base64盐>$<Base64哈希>"。
func HashPassword(plainPassword string) (string, error) {
	randomSalt := make([]byte, passwordSaltByteSize)
	if _, err := rand.Read(randomSalt); err != nil {
		return "", err
	}
	derivedKey := pbkdf2.Key(
		[]byte(plainPassword),
		randomSalt,
		pbkdf2IterationCount,
		derivedHashByteSize,
		sha256.New,
	)
	return fmt.Sprintf("%s%s$%s",
		HashPrefix,
		base64.StdEncoding.EncodeToString(randomSalt),
		base64.StdEncoding.EncodeToString(derivedKey),
	), nil
}

// VerifyPassword 校验明文密码是否匹配数据库存储值。
// 返回两个布尔值：
// 1. isMatched：密码是否正确；
// 2. needsHashUpgrade：若旧库仍存有明文密码且匹配成功，返回 true，提示调用方升级为哈希存储。
func VerifyPassword(plainPassword, storedPassword string) (isMatched bool, needsHashUpgrade bool) {
	if storedPassword == "" {
		return false, false
	}

	if strings.HasPrefix(storedPassword, HashPrefix) {
		segments := strings.Split(storedPassword, "$")
		if len(segments) != 3 {
			return false, false
		}
		saltBytes, saltErr := base64.StdEncoding.DecodeString(segments[1])
		if saltErr != nil {
			return false, false
		}
		expectedHash, hashErr := base64.StdEncoding.DecodeString(segments[2])
		if hashErr != nil || len(expectedHash) == 0 {
			return false, false
		}
		actualHash := pbkdf2.Key(
			[]byte(plainPassword),
			saltBytes,
			pbkdf2IterationCount,
			len(expectedHash),
			sha256.New,
		)
		// 使用恒定时间比较函数，防御时序侧信道攻击
		return subtle.ConstantTimeCompare(actualHash, expectedHash) == 1, false
	}

	// 兼容旧版明文密码
	matchedLegacy := subtle.ConstantTimeCompare([]byte(plainPassword), []byte(storedPassword)) == 1
	return matchedLegacy, matchedLegacy
}

// GenerateTemporaryPassword 生成 12 位易读随机临时密码（剔除易混淆字符 O/0/I/l/1）。
func GenerateTemporaryPassword() string {
	const allowedChars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789!@#$"
	randomBytes := make([]byte, 12)
	_, _ = rand.Read(randomBytes)

	passwordChars := make([]byte, 12)
	for index := range passwordChars {
		passwordChars[index] = allowedChars[int(randomBytes[index])%len(allowedChars)]
	}
	return string(passwordChars)
}
