namespace Chet.Admin.Authorization.Domain;

public sealed class Role
{
    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public int Sort { get; set; }

    public bool IsEnabled { get; set; } = true;

    public string DataScope { get; set; } = "Self";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class Menu
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;

    public string? Component { get; set; }

    public string? Redirect { get; set; }

    public string? Icon { get; set; }

    public int ParentId { get; set; }

    public string Type { get; set; } = "Menu";

    public int Sort { get; set; }

    public bool IsEnabled { get; set; } = true;

    public bool IsExternal { get; set; }

    public bool IsCache { get; set; }

    public bool IsVisible { get; set; } = true;

    public string? Permission { get; set; }

    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class RoleMenu
{
    public int RoleId { get; set; }

    public int MenuId { get; set; }
}

public sealed class UserRole
{
    public int UserId { get; set; }

    public int RoleId { get; set; }
}

public sealed class RoleDataScopeDept
{
    public int Id { get; set; }

    public int RoleId { get; set; }

    public int DepartmentId { get; set; }
}
