namespace ITAssetManager
{
    public static class CurrentUser
    {
        public static string Username { get; set; } = string.Empty;  // 账号
        public static string RealName { get; set; } = string.Empty;  // 真实姓名（记录日志用）
        public static string Role { get; set; } = string.Empty;      // 角色：SuperAdmin / Admin / SiteAdmin / Helpdesk / Auditor / User
        public static string AssignedSite { get; set; } = "全部";   // 管辖厂区（如 '全部' / 'BGX' / 'TRP' / 'BPS'）

        // 管理员判定（SuperAdmin / Admin / System）
        public static bool IsAdmin => string.Equals(Role, "Admin", System.StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(Role, "SuperAdmin", System.StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(Role, "System", System.StringComparison.OrdinalIgnoreCase);

        // 厂区管理员
        public static bool IsSiteAdmin => string.Equals(Role, "SiteAdmin", System.StringComparison.OrdinalIgnoreCase);

        // 服务台运维
        public static bool IsHelpdesk => string.Equals(Role, "Helpdesk", System.StringComparison.OrdinalIgnoreCase);

        // 财务/安全审计员（只读）
        public static bool IsAuditor => string.Equals(Role, "Auditor", System.StringComparison.OrdinalIgnoreCase);

        // 资产编辑与流转权限（管理员、厂区管理员、服务台均可操作）
        public static bool CanEditAssets => IsAdmin || IsSiteAdmin || IsHelpdesk;

        // 资产彻底删除权限（仅超级管理员与系统管理员可用）
        public static bool CanDeleteAssets => IsAdmin;

        // 系统配置管理权限（用户管理、字典管理等）
        public static bool CanManageSystem => IsAdmin;

        // 管辖厂区限定（若为 SiteAdmin 且非全部，返回绑定的厂区名，其余角色返回空表示看全量）
        public static string ScopedSite => (IsSiteAdmin && !string.IsNullOrWhiteSpace(AssignedSite) && AssignedSite != "全部")
            ? AssignedSite
            : string.Empty;

        /// <summary>
        /// 仓储层/数据层操作级权限强校验：非管理员调用时抛出 UnauthorizedAccessException
        /// </summary>
        public static void EnsureAdmin(string actionName = "此操作")
        {
            if (!string.IsNullOrEmpty(Role) && !IsAdmin)
            {
                throw new System.UnauthorizedAccessException($"权限不足：{actionName}需要系统管理员权限。");
            }
        }

        public static void EnsureCanEdit(string actionName = "此操作")
        {
            if (!string.IsNullOrEmpty(Role) && !CanEditAssets)
            {
                throw new System.UnauthorizedAccessException($"权限不足：{actionName}需要资产管理或服务台权限。");
            }
        }
    }
}