using Chet.Admin.Authorization.Domain;

namespace Chet.Admin.Authorization.Application.Contracts;

/// <summary>
/// 角色信息。
/// </summary>
public class RoleDto
{
    /// <summary>角色 ID。</summary>
    public int Id { get; set; }

    /// <summary>角色编码。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>角色名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>角色描述。</summary>
    public string? Description { get; set; }

    /// <summary>排序值。</summary>
    public int Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; }

    /// <summary>数据权限范围：All/Self/Dept/DeptAndChild/Custom。</summary>
    public string DataScope { get; set; } = "All";

    /// <summary>自定义数据权限部门 ID 列表。</summary>
    public List<int> CustomDeptIds { get; set; } = [];

    /// <summary>创建时间（UTC）。</summary>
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

/// <summary>
/// 创建角色请求。
/// </summary>
public class RoleCreateDto
{
    /// <summary>角色编码。</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>角色名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>角色描述。</summary>
    public string? Description { get; set; }

    /// <summary>排序值。</summary>
    public int Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; } = true;
}

/// <summary>
/// 更新角色请求。
/// </summary>
public class RoleUpdateDto
{
    /// <summary>角色编码。</summary>
    public string? Code { get; set; }

    /// <summary>角色名称。</summary>
    public string? Name { get; set; }

    /// <summary>角色描述。</summary>
    public string? Description { get; set; }

    /// <summary>排序值。</summary>
    public int? Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool? IsEnabled { get; set; }

    /// <summary>数据权限范围：All/Self/Dept/DeptAndChild/Custom。</summary>
    public string? DataScope { get; set; }
}

/// <summary>
/// 更新数据权限请求。
/// </summary>
public class UpdateDataScopeDto
{
    /// <summary>数据权限范围：All/Self/Dept/DeptAndChild/Custom。</summary>
    public required string DataScope { get; set; }

    /// <summary>自定义数据权限部门 ID 列表（Custom 时必填）。</summary>
    public List<int>? CustomDeptIds { get; set; }
}

/// <summary>
/// 菜单信息。
/// </summary>
public class MenuDto
{
    /// <summary>菜单 ID。</summary>
    public int Id { get; set; }

    /// <summary>菜单名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>路由路径。</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>前端组件路径。</summary>
    public string? Component { get; set; }

    /// <summary>重定向地址。</summary>
    public string? Redirect { get; set; }

    /// <summary>图标。</summary>
    public string? Icon { get; set; }

    /// <summary>父菜单 ID。</summary>
    public int ParentId { get; set; }

    /// <summary>菜单类型：Directory/Menu/Button。</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>排序值。</summary>
    public int Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; }

    /// <summary>是否外链。</summary>
    public bool IsExternal { get; set; }

    /// <summary>是否缓存。</summary>
    public bool IsCache { get; set; }

    /// <summary>是否显示。</summary>
    public bool IsVisible { get; set; }

    /// <summary>按钮权限码。</summary>
    public string? Permission { get; set; }

    /// <summary>菜单描述。</summary>
    public string? Description { get; set; }

    /// <summary>创建时间（UTC）。</summary>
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

/// <summary>
/// 菜单树节点。
/// </summary>
public class MenuTreeDto
{
    /// <summary>菜单 ID。</summary>
    public int Id { get; set; }

    /// <summary>菜单名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>路由路径。</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>前端组件路径。</summary>
    public string? Component { get; set; }

    /// <summary>重定向地址。</summary>
    public string? Redirect { get; set; }

    /// <summary>图标。</summary>
    public string? Icon { get; set; }

    /// <summary>父菜单 ID。</summary>
    public int ParentId { get; set; }

    /// <summary>菜单类型：Directory/Menu/Button。</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>排序值。</summary>
    public int Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; }

    /// <summary>是否外链。</summary>
    public bool IsExternal { get; set; }

    /// <summary>是否缓存。</summary>
    public bool IsCache { get; set; }

    /// <summary>是否显示。</summary>
    public bool IsVisible { get; set; }

    /// <summary>按钮权限码。</summary>
    public string? Permission { get; set; }

    /// <summary>子菜单列表。</summary>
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

/// <summary>
/// 创建菜单请求。
/// </summary>
public class MenuCreateDto
{
    /// <summary>菜单名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>路由路径。</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>前端组件路径。</summary>
    public string? Component { get; set; }

    /// <summary>重定向地址。</summary>
    public string? Redirect { get; set; }

    /// <summary>图标。</summary>
    public string? Icon { get; set; }

    /// <summary>父菜单 ID。</summary>
    public int ParentId { get; set; }

    /// <summary>菜单类型：Directory/Menu/Button。</summary>
    public string Type { get; set; } = "Menu";

    /// <summary>排序值。</summary>
    public int Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>是否外链。</summary>
    public bool IsExternal { get; set; }

    /// <summary>是否缓存。</summary>
    public bool IsCache { get; set; }

    /// <summary>是否显示。</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>按钮权限码。</summary>
    public string? Permission { get; set; }

    /// <summary>菜单描述。</summary>
    public string? Description { get; set; }
}

/// <summary>
/// 更新菜单请求。
/// </summary>
public class MenuUpdateDto
{
    /// <summary>菜单名称。</summary>
    public string? Name { get; set; }

    /// <summary>路由路径。</summary>
    public string? Path { get; set; }

    /// <summary>前端组件路径。</summary>
    public string? Component { get; set; }

    /// <summary>重定向地址。</summary>
    public string? Redirect { get; set; }

    /// <summary>图标。</summary>
    public string? Icon { get; set; }

    /// <summary>父菜单 ID。</summary>
    public int? ParentId { get; set; }

    /// <summary>菜单类型：Directory/Menu/Button。</summary>
    public string? Type { get; set; }

    /// <summary>排序值。</summary>
    public int? Sort { get; set; }

    /// <summary>是否启用。</summary>
    public bool? IsEnabled { get; set; }

    /// <summary>是否外链。</summary>
    public bool? IsExternal { get; set; }

    /// <summary>是否缓存。</summary>
    public bool? IsCache { get; set; }

    /// <summary>是否显示。</summary>
    public bool? IsVisible { get; set; }

    /// <summary>按钮权限码。</summary>
    public string? Permission { get; set; }

    /// <summary>菜单描述。</summary>
    public string? Description { get; set; }
}
