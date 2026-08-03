namespace ITAssetManager
{
    public static class CurrentUser
    {
        public static string Username { get; set; }  // 账号
        public static string RealName { get; set; }  // 真实姓名（记录日志用）
        public static string Role { get; set; }      // 角色：Admin 或 User

        // 判断当前登录的是否为管理员
        public static bool IsAdmin => Role == "Admin";
    }
}