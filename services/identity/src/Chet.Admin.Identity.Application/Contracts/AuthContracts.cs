namespace Chet.Admin.Identity.Application.Contracts;

/// <summary>
/// 登录请求。
/// </summary>
public class LoginDto
{
    /// <summary>邮箱。</summary>
    public required string Email { get; set; }

    /// <summary>密码。</summary>
    public required string Password { get; set; }

    /// <summary>验证码 ID（开启验证码时必填）。</summary>
    public string? CaptchaId { get; set; }

    /// <summary>验证码内容（开启验证码时必填）。</summary>
    public string? CaptchaCode { get; set; }
}

/// <summary>
/// 登录响应。
/// </summary>
public class LoginResponseDto
{
    /// <summary>访问令牌。</summary>
    public string? AccessToken { get; set; }

    /// <summary>刷新令牌。</summary>
    public string? RefreshToken { get; set; }

    /// <summary>是否需要验证码。</summary>
    public bool RequireCaptcha { get; set; }

    /// <summary>账号锁定截止时间（UTC），未锁定为 null。</summary>
    public DateTime? LockedUntil { get; set; }

    /// <summary>是否需要强制修改密码。</summary>
    public bool MustChangePassword { get; set; }
}

/// <summary>
/// 令牌对。
/// </summary>
public class JwtTokenDto
{
    /// <summary>访问令牌。</summary>
    public string? AccessToken { get; set; }

    /// <summary>刷新令牌。</summary>
    public string? RefreshToken { get; set; }
}

/// <summary>
/// 刷新令牌请求。
/// </summary>
public class RefreshTokenDto
{
    /// <summary>访问令牌（可已过期）。</summary>
    public required string AccessToken { get; set; }

    /// <summary>刷新令牌。</summary>
    public required string RefreshToken { get; set; }
}

/// <summary>
/// 验证码响应。
/// </summary>
public class CaptchaDto
{
    /// <summary>验证码 ID。</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>内嵌 PNG 位图的 SVG data-URI。</summary>
    public string Svg { get; set; } = string.Empty;
}

/// <summary>
/// 更新个人资料请求。
/// </summary>
public class UpdateProfileDto
{
    /// <summary>姓名。</summary>
    public string? Name { get; set; }

    /// <summary>头像地址。</summary>
    public string? Avatar { get; set; }
}

/// <summary>
/// 修改密码请求。
/// </summary>
public class ChangePasswordDto
{
    /// <summary>原密码。</summary>
    public required string OldPassword { get; set; }

    /// <summary>新密码。</summary>
    public required string NewPassword { get; set; }
}

/// <summary>
/// 强制修改密码请求。
/// </summary>
public class ForceChangePasswordDto
{
    /// <summary>原密码。</summary>
    public required string OldPassword { get; set; }

    /// <summary>新密码。</summary>
    public required string NewPassword { get; set; }
}

/// <summary>
/// 创建用户请求。
/// </summary>
public class UserCreateDto
{
    /// <summary>姓名。</summary>
    public required string Name { get; set; }

    /// <summary>邮箱。</summary>
    public required string Email { get; set; }

    /// <summary>初始密码。</summary>
    public required string Password { get; set; }

    /// <summary>所属部门 ID。</summary>
    public int? DepartmentId { get; set; }

    /// <summary>角色 ID 列表。</summary>
    public List<int>? RoleIds { get; set; }
}

/// <summary>
/// 更新用户请求。
/// </summary>
public class UserUpdateDto
{
    /// <summary>姓名。</summary>
    public string? Name { get; set; }

    /// <summary>邮箱。</summary>
    public string? Email { get; set; }

    /// <summary>新密码（留空表示不修改）。</summary>
    public string? Password { get; set; }

    /// <summary>所属部门 ID。</summary>
    public int? DepartmentId { get; set; }

    /// <summary>角色 ID 列表。</summary>
    public List<int>? RoleIds { get; set; }
}

/// <summary>
/// 用户信息。
/// </summary>
public class UserDto
{
    /// <summary>用户 ID。</summary>
    public int Id { get; set; }

    /// <summary>姓名。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>邮箱。</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>头像地址。</summary>
    public string? Avatar { get; set; }

    /// <summary>所属部门 ID。</summary>
    public int? DepartmentId { get; set; }

    /// <summary>所属部门名称。</summary>
    public string? DepartmentName { get; set; }

    /// <summary>角色列表。</summary>
    public List<UserRoleInfoDto> Roles { get; set; } = [];

    /// <summary>创建时间（UTC）。</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>更新时间（UTC）。</summary>
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// 用户角色简要信息。
/// </summary>
public class UserRoleInfoDto
{
    /// <summary>角色 ID。</summary>
    public int Id { get; set; }

    /// <summary>角色名称。</summary>
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// 当前登录用户信息。
/// </summary>
public class UserInfoDto
{
    /// <summary>用户 ID。</summary>
    public int Id { get; set; }

    /// <summary>姓名。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>邮箱。</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>所属部门 ID。</summary>
    public int? DepartmentId { get; set; }

    /// <summary>头像地址。</summary>
    public string? Avatar { get; set; }

    /// <summary>角色编码列表。</summary>
    public List<string> Roles { get; set; } = [];

    /// <summary>权限码列表。</summary>
    public List<string> Permissions { get; set; } = [];
}

/// <summary>
/// 在线用户信息。
/// </summary>
public class OnlineUserDto
{
    /// <summary>用户 ID。</summary>
    public int UserId { get; set; }

    /// <summary>用户名。</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>客户端 IP。</summary>
    public string ClientIp { get; set; } = string.Empty;

    /// <summary>登录时间（UTC）。</summary>
    public DateTime LoginTime { get; set; }

    /// <summary>最后活跃时间（UTC）。</summary>
    public DateTime LastActiveTime { get; set; }
}
