using Chet.Admin.BuildingBlocks;

namespace Chet.Admin.Organization.Domain;

/// <summary>
/// 部门实体（部门树，ParentId = 0 为顶级部门）。
/// </summary>
public sealed class Department : Entity<int>
{
    public string Name { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public string? Leader { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    public int ParentId { get; set; }

    public int Sort { get; set; }

    public bool IsEnabled { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public int GetId() => Id;

    public void AssignId(int id) => Id = id;
}
