// package repository 负责与 SQL Server 数据库表交互，封装所有参数化 SQL 查询与写入。
package repository

import (
	"context"
	"database/sql"
	"errors"
	"strings"

	"github.com/jmoiron/sqlx"

	"itassetmanager-web/internal/model"
)

// UserRepository 封装 dbo.Users 表的用户查询、创建、改密与删除操作。
type UserRepository struct {
	database *sqlx.DB
}

// NewUserRepository 创建用户仓储实例。
func NewUserRepository(database *sqlx.DB) *UserRepository {
	return &UserRepository{database: database}
}

// FindByUsername 按登录账号查询单个用户记录（包含密码哈希，仅用于登录和改密校验）。
// 若记录不存在，返回 (nil, nil)，不视为数据库故障。
func (repo *UserRepository) FindByUsername(ctx context.Context, username string) (*model.User, error) {
	const querySQL = `
SELECT TOP 1
    User_ID,
    ISNULL(Username, N'') AS Username,
    ISNULL(Password, N'') AS Password,
    ISNULL(Real_Name, N'') AS Real_Name,
    ISNULL(Role, N'User') AS Role,
    ISNULL(Assigned_Site, N'全部') AS Assigned_Site
FROM dbo.Users
WHERE Username = @username`

	var foundUser model.User
	queryErr := repo.database.GetContext(ctx, &foundUser, querySQL, sql.Named("username", strings.TrimSpace(username)))
	if errors.Is(queryErr, sql.ErrNoRows) {
		return nil, nil
	}
	if queryErr != nil {
		return nil, queryErr
	}
	return &foundUser, nil
}

// List 返回全部用户列表（不查询 Password 列，杜绝密码哈希泄露）。
func (repo *UserRepository) List(ctx context.Context) ([]model.User, error) {
	const querySQL = `
SELECT
    User_ID,
    ISNULL(Username, N'') AS Username,
    ISNULL(Real_Name, N'') AS Real_Name,
    ISNULL(Role, N'User') AS Role,
    ISNULL(Assigned_Site, N'全部') AS Assigned_Site
FROM dbo.Users
ORDER BY User_ID DESC`

	var userList []model.User
	if queryErr := repo.database.SelectContext(ctx, &userList, querySQL); queryErr != nil {
		return nil, queryErr
	}
	if userList == nil {
		userList = []model.User{}
	}
	return userList, nil
}

// Create 新增系统用户记录（passwordHash 必须已由 auth.HashPassword 加密）。
func (repo *UserRepository) Create(
	ctx context.Context,
	username string,
	passwordHash string,
	realName string,
	role string,
	assignedSite string,
) error {
	if strings.TrimSpace(assignedSite) == "" {
		assignedSite = "全部"
	}
	const insertSQL = `
INSERT INTO dbo.Users (Username, Password, Real_Name, Role, Assigned_Site)
VALUES (@username, @password, @realName, @role, @assignedSite)`
	_, execErr := repo.database.ExecContext(ctx, insertSQL,
		sql.Named("username", strings.TrimSpace(username)),
		sql.Named("password", passwordHash),
		sql.Named("realName", strings.TrimSpace(realName)),
		sql.Named("role", strings.TrimSpace(role)),
		sql.Named("assignedSite", strings.TrimSpace(assignedSite)),
	)
	return execErr
}

// UpdateRoleAndSite 修改指定用户的真实姓名、RBAC 角色与管辖厂区。
func (repo *UserRepository) UpdateRoleAndSite(
	ctx context.Context,
	username string,
	realName string,
	role string,
	assignedSite string,
) error {
	if strings.TrimSpace(assignedSite) == "" {
		assignedSite = "全部"
	}
	const updateSQL = `
UPDATE dbo.Users
SET Real_Name = @realName, Role = @role, Assigned_Site = @assignedSite
WHERE Username = @username`
	execResult, execErr := repo.database.ExecContext(ctx, updateSQL,
		sql.Named("realName", strings.TrimSpace(realName)),
		sql.Named("role", strings.TrimSpace(role)),
		sql.Named("assignedSite", strings.TrimSpace(assignedSite)),
		sql.Named("username", strings.TrimSpace(username)),
	)
	if execErr != nil {
		return execErr
	}
	affectedRows, _ := execResult.RowsAffected()
	if affectedRows == 0 {
		return sql.ErrNoRows
	}
	return nil
}

// UpdatePassword 更新指定用户的 PBKDF2 密码哈希。
func (repo *UserRepository) UpdatePassword(ctx context.Context, username, passwordHash string) error {
	const updateSQL = `UPDATE dbo.Users SET Password = @hash WHERE Username = @username`
	execResult, execErr := repo.database.ExecContext(ctx, updateSQL,
		sql.Named("hash", passwordHash),
		sql.Named("username", strings.TrimSpace(username)),
	)
	if execErr != nil {
		return execErr
	}
	affectedRows, _ := execResult.RowsAffected()
	if affectedRows == 0 {
		return sql.ErrNoRows
	}
	return nil
}

// Delete 按账号永久删除用户记录。
func (repo *UserRepository) Delete(ctx context.Context, username string) error {
	const deleteSQL = `DELETE FROM dbo.Users WHERE Username = @username`
	execResult, execErr := repo.database.ExecContext(ctx, deleteSQL, sql.Named("username", strings.TrimSpace(username)))
	if execErr != nil {
		return execErr
	}
	affectedRows, _ := execResult.RowsAffected()
	if affectedRows == 0 {
		return sql.ErrNoRows
	}
	return nil
}
