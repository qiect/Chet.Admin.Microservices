namespace Chet.Admin.Identity.Application.Contracts;

public class LoginDto
{
    public required string Email { get; set; }

    public required string Password { get; set; }

    public string? CaptchaId { get; set; }

    public string? CaptchaCode { get; set; }
}

public class LoginResponseDto
{
    public string? AccessToken { get; set; }

    public string? RefreshToken { get; set; }

    public bool RequireCaptcha { get; set; }

    public DateTime? LockedUntil { get; set; }

    public bool MustChangePassword { get; set; }
}

public class JwtTokenDto
{
    public string? AccessToken { get; set; }

    public string? RefreshToken { get; set; }
}

public class RefreshTokenDto
{
    public required string AccessToken { get; set; }

    public required string RefreshToken { get; set; }
}

public class CaptchaDto
{
    public string Id { get; set; } = string.Empty;

    public string Svg { get; set; } = string.Empty;
}

public class UpdateProfileDto
{
    public string? Name { get; set; }

    public string? Avatar { get; set; }
}

public class ChangePasswordDto
{
    public required string OldPassword { get; set; }

    public required string NewPassword { get; set; }
}

public class ForceChangePasswordDto
{
    public required string OldPassword { get; set; }

    public required string NewPassword { get; set; }
}

public class UserCreateDto
{
    public required string Name { get; set; }

    public required string Email { get; set; }

    public required string Password { get; set; }

    public int? DepartmentId { get; set; }

    public List<int>? RoleIds { get; set; }
}

public class UserUpdateDto
{
    public string? Name { get; set; }

    public string? Email { get; set; }

    public string? Password { get; set; }

    public int? DepartmentId { get; set; }

    public List<int>? RoleIds { get; set; }
}

public class UserDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? Avatar { get; set; }

    public int? DepartmentId { get; set; }

    public string? DepartmentName { get; set; }

    public List<UserRoleInfoDto> Roles { get; set; } = [];

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}

public class UserRoleInfoDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;
}

public class UserInfoDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public int? DepartmentId { get; set; }

    public string? Avatar { get; set; }

    public List<string> Roles { get; set; } = [];

    public List<string> Permissions { get; set; } = [];
}

public class OnlineUserDto
{
    public int UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string ClientIp { get; set; } = string.Empty;

    public DateTime LoginTime { get; set; }

    public DateTime LastActiveTime { get; set; }
}
