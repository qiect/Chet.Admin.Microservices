namespace Chet.Admin.Identity.Application.Configuration;

/// <summary>
/// 对应 appsettings 的 AppSettings 节点（密码策略、验证码、登录锁定）。
/// </summary>
public sealed class IdentitySecurityOptions
{
    public const string SectionName = "AppSettings";

    public PasswordPolicyOptions PasswordPolicy { get; set; } = new();

    public CaptchaOptions Captcha { get; set; } = new();

    public LoginLockoutOptions LoginLockout { get; set; } = new();
}

public sealed class PasswordPolicyOptions
{
    public int ExpirationDays { get; set; } = 90;

    public int MinLength { get; set; } = 6;

    public bool RequireUppercase { get; set; }

    public bool RequireLowercase { get; set; }

    public bool RequireDigit { get; set; }

    public bool RequireSpecialChar { get; set; }
}

public sealed class CaptchaOptions
{
    public bool Enabled { get; set; } = true;
}

public sealed class LoginLockoutOptions
{
    public int MaxFailCount { get; set; } = 5;

    public int LockMinutes { get; set; } = 15;

    /// <summary>按 IP 维度的失败阈值（在窗口内累计），防止攻击者恶意锁定任意已知账号。</summary>
    public int MaxFailCountPerIp { get; set; } = 20;

    /// <summary>IP 失败计数窗口（分钟）。</summary>
    public int IpWindowMinutes { get; set; } = 10;

    /// <summary>IP 封禁时长（分钟）。</summary>
    public int IpLockMinutes { get; set; } = 15;
}
