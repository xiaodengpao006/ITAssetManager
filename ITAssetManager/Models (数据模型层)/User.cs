using System.ComponentModel;

namespace ITAssetManager
{
    /// <summary>
    /// 系统用户实体类 (POCO)
    /// </summary>
    public class User
    {
        [DisplayName("用户ID")]
        public int UserId { get; set; }

        [DisplayName("登录账号")]
        public string Username { get; set; } = string.Empty;

        [Browsable(false)] // 不在 DataGridView 中渲染密码列
        public string Password { get; set; } = string.Empty;

        [DisplayName("真实姓名")]
        public string RealName { get; set; } = string.Empty;

        [DisplayName("角色权限")]
        public string Role { get; set; } = string.Empty;

        [Browsable(false)]
        public bool IsAdmin => Role == "Admin";
    }
}