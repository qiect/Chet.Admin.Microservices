using Chet.Admin.BuildingBlocks;

namespace Chet.Admin.Identity.Domain;

/// <summary>
/// 用户实体（含登录锁定、刷新令牌摘要与令牌版本）。
/// </summary>
public sealed class User : Entity<int>
{
    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>刷新令牌 SHA-256 摘要（不保存原文）。</summary>
    public string? RefreshToken { get; set; }

    public DateTime? RefreshTokenExpiryTime { get; set; }

    public string? Avatar { get; set; }

    public int? DepartmentId { get; set; }

    public int LoginFailCount { get; set; }

    public DateTime? LockedUntil { get; set; }

    public DateTime? PasswordChangedAt { get; set; }

    public bool MustChangePassword { get; set; }

    public int TokenVersion { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public void AssignId(int id) => Id = id;
}
