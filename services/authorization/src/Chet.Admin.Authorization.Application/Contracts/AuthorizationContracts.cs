using Chet.Admin.Authorization.Domain;

namespace Chet.Admin.Authorization.Application.Contracts;

public class RoleDto
{
    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public int Sort { get; set; }

    public bool IsEnabled { get; set; }

    public string DataScope { get; set; } = "All";

    public List<int> CustomDeptIds { get; set; } = [];

    public DateTime CreatedAt { get; set; }

    public static RoleDto From(Role role, IEnumerable<RoleDataScopeDept> customDepts) => new()
    {
        Id = role.Id,
        Code = role.Code,
        Name = role.Name,
        Description = role.Description,
        Sort = role.Sort,
        IsEnabled = role.IsEnabled,
        DataScope = role.DataScope,
        CustomDeptIds = customDepts.Select(x => x.DepartmentId).Distinct().ToList(),
        CreatedAt = role.CreatedAt,
    };
}

public class RoleCreateDto
{
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public int Sort { get; set; }

    public bool IsEnabled { get; set; } = true;
}

public class RoleUpdateDto
{
    public string? Code { get; set; }

    public string? Name { get; set; }

    public string? Description { get; set; }

    public int? Sort { get; set; }

    public bool? IsEnabled { get; set; }

    public string? DataScope { get; set; }
}

public class UpdateDataScopeDto
{
    public required string DataScope { get; set; }

    public List<int>? CustomDeptIds { get; set; }
}

public class MenuDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;

    public string? Component { get; set; }

    public string? Redirect { get; set; }

    public string? Icon { get; set; }

    public int ParentId { get; set; }

    public string Type { get; set; } = string.Empty;

    public int Sort { get; set; }

    public bool IsEnabled { get; set; }

    public bool IsExternal { get; set; }

    public bool IsCache { get; set; }

    public bool IsVisible { get; set; }

    public string? Permission { get; set; }

    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; }

    public static MenuDto From(Menu menu) => new()
    {
        Id = menu.Id,
        Name = menu.Name,
        Path = menu.Path,
        Component = menu.Component,
        Redirect = menu.Redirect,
        Icon = menu.Icon,
        ParentId = menu.ParentId,
        Type = menu.Type,
        Sort = menu.Sort,
        IsEnabled = menu.IsEnabled,
        IsExternal = menu.IsExternal,
        IsCache = menu.IsCache,
        IsVisible = menu.IsVisible,
        Permission = menu.Permission,
        Description = menu.Description,
        CreatedAt = menu.CreatedAt,
    };
}

public class MenuTreeDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;

    public string? Component { get; set; }

    public string? Redirect { get; set; }

    public string? Icon { get; set; }

    public int ParentId { get; set; }

    public string Type { get; set; } = string.Empty;

    public int Sort { get; set; }

    public bool IsEnabled { get; set; }

    public bool IsExternal { get; set; }

    public bool IsCache { get; set; }

    public bool IsVisible { get; set; }

    public string? Permission { get; set; }

    public List<MenuTreeDto> Children { get; set; } = [];

    public static MenuTreeDto From(Menu menu) => new()
    {
        Id = menu.Id,
        Name = menu.Name,
        Path = menu.Path,
        Component = menu.Component,
        Redirect = menu.Redirect,
        Icon = menu.Icon,
        ParentId = menu.ParentId,
        Type = menu.Type,
        Sort = menu.Sort,
        IsEnabled = menu.IsEnabled,
        IsExternal = menu.IsExternal,
        IsCache = menu.IsCache,
        IsVisible = menu.IsVisible,
        Permission = menu.Permission,
    };
}

public class MenuCreateDto
{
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
}

public class MenuUpdateDto
{
    public string? Name { get; set; }

    public string? Path { get; set; }

    public string? Component { get; set; }

    public string? Redirect { get; set; }

    public string? Icon { get; set; }

    public int? ParentId { get; set; }

    public string? Type { get; set; }

    public int? Sort { get; set; }

    public bool? IsEnabled { get; set; }

    public bool? IsExternal { get; set; }

    public bool? IsCache { get; set; }

    public bool? IsVisible { get; set; }

    public string? Permission { get; set; }

    public string? Description { get; set; }
}
