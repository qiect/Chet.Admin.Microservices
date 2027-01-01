namespace Chet.Admin.Organization.Application.Contracts;

/// <summary>
/// 创建部门请求。
/// </summary>
public class DepartmentCreateDto
{
    /// <summary>部门名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>部门编码。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>负责人。</summary>
    public string? Leader { get; set; }

    /// <summary>联系电话。</summary>
    public string? Phone { get; set; }

    /// <summary>邮箱。</summary>
    public string? Email { get; set; }

    /// <summary>父部门 ID，顶级部门为 0。</summary>
    public int ParentId { get; set; }

    /// <summary>排序值。</summary>
    public int Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; } = true;
}

/// <summary>
/// 更新部门请求。
/// </summary>
public class DepartmentUpdateDto
{
    /// <summary>部门名称。</summary>
    public string? Name { get; set; }

    /// <summary>部门编码。</summary>
    public string? Code { get; set; }

    /// <summary>负责人。</summary>
    public string? Leader { get; set; }

    /// <summary>联系电话。</summary>
    public string? Phone { get; set; }

    /// <summary>邮箱。</summary>
    public string? Email { get; set; }

    /// <summary>父部门 ID。</summary>
    public int? ParentId { get; set; }

    /// <summary>排序值。</summary>
    public int? Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool? IsEnabled { get; set; }
}

/// <summary>
/// 部门信息。
/// </summary>
public class DepartmentDto
{
    /// <summary>部门 ID。</summary>
    public int Id { get; set; }

    /// <summary>部门名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>部门编码。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>负责人。</summary>
    public string? Leader { get; set; }

    /// <summary>联系电话。</summary>
    public string? Phone { get; set; }

    /// <summary>邮箱。</summary>
    public string? Email { get; set; }

    /// <summary>父部门 ID。</summary>
    public int ParentId { get; set; }

    /// <summary>排序值。</summary>
    public int Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; }

    /// <summary>创建时间（UTC）。</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// 部门树节点。
/// </summary>
public class DepartmentTreeDto
{
    /// <summary>部门 ID。</summary>
    public int Id { get; set; }

    /// <summary>部门名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>部门编码。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>负责人。</summary>
    public string? Leader { get; set; }

    /// <summary>联系电话。</summary>
    public string? Phone { get; set; }

    /// <summary>邮箱。</summary>
    public string? Email { get; set; }

    /// <summary>父部门 ID。</summary>
    public int ParentId { get; set; }

    /// <summary>排序值。</summary>
    public int Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; }

    /// <summary>子部门列表。</summary>
    public List<DepartmentTreeDto> Children { get; set; } = [];
}
