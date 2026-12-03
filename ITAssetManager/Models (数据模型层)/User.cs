using System;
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
        public string Role { get; set; } = "User";

        [DisplayName("管辖厂区")]
        public string AssignedSite { get; set; } = "全部";

        [Browsable(false)]
        public string AssignedSiteDisplay => string.IsNullOrWhiteSpace(AssignedSite) || AssignedSite == "全部" ? "全部厂区 (不限)" : AssignedSite;

        [Browsable(false)]
        public bool IsAdmin => Role == "Admin" || Role == "SuperAdmin";

        [Browsable(false)]
        public bool IsCurrentLoggedInUser => string.Equals(Username, CurrentUser.Username, StringComparison.OrdinalIgnoreCase);

        [Browsable(false)]
        public string RoleBadgeText => Role switch
        {
            "SuperAdmin" => "超级管理员 (SuperAdmin)",
            "Admin" => "系统管理员 (Admin)",
            "SiteAdmin" => $"厂区管理员 ({AssignedSite})",
            "Helpdesk" => "运维服务台 (Helpdesk)",
            "Auditor" => "审计专员 (Auditor)",
            _ => "标准用户 (User)"
        };

        [Browsable(false)]
        public string RoleBg => Role switch
        {
            "SuperAdmin" => "#207C3AED",
            "Admin" => "#202563EB",
            "SiteAdmin" => "#200284C7",
            "Helpdesk" => "#20059669",
            "Auditor" => "#20D97706",
            _ => "#2064748B"
        };

        [Browsable(false)]
        public string RoleFg => Role switch
        {
            "SuperAdmin" => "#7C3AED",
            "Admin" => "#2563EB",
            "SiteAdmin" => "#0284C7",
            "Helpdesk" => "#059669",
            "Auditor" => "#D97706",
            _ => "#64748B"
        };
    }
}