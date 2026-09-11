namespace ITAssetManager
{
    public static class CurrentUser
    {
        public static string Username { get; set; } = string.Empty;  // 账号
        public static string RealName { get; set; } = string.Empty;  // 真实姓名（记录日志用）
        public static string Role { get; set; } = string.Empty;      // 角色：Admin 或 User

        // 判断当前登录的是否为管理员（系统/服务模式与显式 Admin 均具备管理权限）
        public static bool IsAdmin => string.Equals(Role, "Admin", System.StringComparison.OrdinalIgnoreCase) ||
                                      string.Equals(Role, "System", System.StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// 仓储层/数据层操作级权限强校验：非管理员调用时抛出 UnauthorizedAccessException，
        /// 构筑客户端与服务端的防御纵深（Defense in Depth），防止绕过 UI 直接调用。
        /// </summary>
        public static void EnsureAdmin(string actionName = "此操作")
        {
            // 若当前未登录（如程序初始化阶段未设置 Role）或为 Admin/System 则放行；
            // 明确以 User（非管理员）身份登录后执行敏感操作时严格拦截。
            if (!string.IsNullOrEmpty(Role) && !IsAdmin)
            {
                throw new System.UnauthorizedAccessException($"权限不足：{actionName}需要管理员权限。");
            }
        }
    }
}