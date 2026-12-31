using System.Net.Http.Json;
using Chet.Admin.Authorization.Application;
using Chet.Admin.Authorization.Application.Services;
using Chet.Admin.Authorization.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Infrastructure;
using Chet.Admin.BuildingBlocks.Infrastructure.Messaging;
using Chet.Admin.Identity.Contracts;
using Chet.Admin.Organization.Contracts;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.Authorization.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAuthorizationApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<RoleService>();
        services.AddScoped<MenuService>();
        services.AddScoped<DataScopeService>();
        services.AddScoped<AccessService>();
        services.AddValidatorsFromAssemblyContaining<RoleService>();
        return services;
    }

    public static IServiceCollection AddAuthorizationInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddDbContext<AuthorizationDbContext>((provider, options) =>
        {
            var config = provider.GetRequiredService<IConfiguration>();
            options.UseSqlite(config.GetConnectionString("DefaultConnection") ?? "Data Source=data/authorization.db");
        });
        services.AddScoped<IAuthorizationDbContext>(provider => provider.GetRequiredService<AuthorizationDbContext>());
        services.AddChetDbContextMapping<AuthorizationDbContext>();
        services.AddChetMessaging<AuthorizationDbContext>(configuration);

        services.AddHttpClient<IIdentityTokenVersionClient, IdentityTokenVersionClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Services:Identity:BaseUrl"] ?? "http://localhost:5101");
            client.Timeout = TimeSpan.FromSeconds(15);
        }).WithInternalServiceToken(configuration);
        services.AddHttpClient<IOrganizationDirectoryClient, OrganizationDirectoryClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Services:Organization:BaseUrl"] ?? "http://localhost:5104");
            client.Timeout = TimeSpan.FromSeconds(15);
        }).WithInternalServiceToken(configuration);
        return services;
    }

    /// <summary>
    /// 种子角色、菜单、角色菜单与用户角色（admin=1/普通用户=2 关联种子用户 ID 1/2）。
    /// </summary>
    public static async Task SeedAuthorizationAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuthorizationDbContext>();
        if (await dbContext.Roles.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        var now = DateTime.UtcNow;
        var adminRole = new Domain.Role { Code = "admin", Name = "超级管理员", Description = "拥有系统所有权限", Sort = 0, IsEnabled = true, DataScope = "All", CreatedAt = now, UpdatedAt = now };
        adminRole.Id = 1;
        var userRole = new Domain.Role { Code = "user", Name = "普通用户", Description = "拥有基本操作权限", Sort = 1, IsEnabled = true, DataScope = "Self", CreatedAt = now, UpdatedAt = now };
        userRole.Id = 2;
        dbContext.Roles.AddRange(adminRole, userRole);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var dashboard = NewMenu("仪表盘", "/dashboard", "/dashboard/index", "lucide:layout-dashboard", 0, "Menu", 0, "dashboard:view");
        var system = NewMenu("系统管理", "/system", "BasicLayout", "lucide:settings", 0, "Directory", 98, null);
        var ops = NewMenu("系统运维", "/system-ops", "BasicLayout", "lucide:wrench", 0, "Directory", 99, null);
        dbContext.Menus.AddRange(dashboard, system, ops);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var userMenu = NewMenu("用户管理", "/system/user", "/system/user/index", "lucide:users", system.Id, "Menu", 1, "system:user:list");
        var roleMenu = NewMenu("角色管理", "/system/role", "/system/role/index", "lucide:shield", system.Id, "Menu", 2, "system:role:list");
        var menuMenu = NewMenu("菜单管理", "/system/menu", "/system/menu/index", "lucide:menu", system.Id, "Menu", 3, "system:menu:list");
        var deptMenu = NewMenu("部门管理", "/system/department", "/system/department/index", "lucide:building", system.Id, "Menu", 4, "system:dept:list");
        var dictMenu = NewMenu("字典管理", "/system/dictionary", "/system/dictionary/index", "lucide:book-open", ops.Id, "Menu", 1, "system:dict:list");
        var auditMenu = NewMenu("操作日志", "/system/audit-log", "/system/audit-log/index", "lucide:file-text", ops.Id, "Menu", 2, "system:audit:list");
        var notificationMenu = NewMenu("通知管理", "/system/notification", "/system/notification/index", "lucide:bell", ops.Id, "Menu", 3, "system:notification:list");
        var fileMenu = NewMenu("文件管理", "/system/file", "/system/file/index", "lucide:folder", ops.Id, "Menu", 4, "system:file:list");
        var onlineMenu = NewMenu("在线用户", "/system/online-user", "/system/online-user/index", "lucide:wifi", ops.Id, "Menu", 5, "system:online:list");
        dbContext.Menus.AddRange(userMenu, roleMenu, menuMenu, deptMenu, dictMenu, auditMenu, notificationMenu, fileMenu, onlineMenu);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var buttons = new[]
        {
            NewButton("新增用户", userMenu.Id, 1, "system:user:create"),
            NewButton("编辑用户", userMenu.Id, 2, "system:user:update"),
            NewButton("删除用户", userMenu.Id, 3, "system:user:delete"),
            NewButton("新增角色", roleMenu.Id, 1, "system:role:create"),
            NewButton("编辑角色", roleMenu.Id, 2, "system:role:update"),
            NewButton("删除角色", roleMenu.Id, 3, "system:role:delete"),
            NewButton("新增菜单", menuMenu.Id, 1, "system:menu:create"),
            NewButton("编辑菜单", menuMenu.Id, 2, "system:menu:update"),
            NewButton("删除菜单", menuMenu.Id, 3, "system:menu:delete"),
            NewButton("新增部门", deptMenu.Id, 1, "system:dept:create"),
            NewButton("编辑部门", deptMenu.Id, 2, "system:dept:update"),
            NewButton("删除部门", deptMenu.Id, 3, "system:dept:delete"),
            NewButton("新增字典", dictMenu.Id, 1, "system:dict:create"),
            NewButton("编辑字典", dictMenu.Id, 2, "system:dict:update"),
            NewButton("删除字典", dictMenu.Id, 3, "system:dict:delete"),
            NewButton("查看日志", auditMenu.Id, 1, "system:audit:list"),
            NewButton("清除日志", auditMenu.Id, 2, "system:audit:clear"),
            NewButton("新增通知", notificationMenu.Id, 1, "system:notification:create"),
            NewButton("删除通知", notificationMenu.Id, 2, "system:notification:delete"),
            NewButton("查看在线用户", onlineMenu.Id, 1, "system:online:list"),
            NewButton("强制下线", onlineMenu.Id, 2, "system:online:force-offline"),
            NewButton("上传文件", fileMenu.Id, 1, "system:file:upload"),
            NewButton("删除文件", fileMenu.Id, 2, "system:file:delete"),
        };
        dbContext.Menus.AddRange(buttons);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var allMenus = await dbContext.Menus.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var menu in allMenus)
        {
            dbContext.RoleMenus.Add(new Domain.RoleMenu { RoleId = adminRole.Id, MenuId = menu.Id });
        }

        foreach (var menu in allMenus.Where(m => m.Type is "Menu" or "Directory"))
        {
            dbContext.RoleMenus.Add(new Domain.RoleMenu { RoleId = userRole.Id, MenuId = menu.Id });
        }

        dbContext.UserRoles.AddRange(
            new Domain.UserRole { UserId = 1, RoleId = adminRole.Id },
            new Domain.UserRole { UserId = 2, RoleId = userRole.Id });
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Domain.Menu NewMenu(string name, string path, string component, string? icon, int parentId, string type, int sort, string? permission)
        => new()
        {
            Name = name,
            Path = path,
            Component = component,
            Icon = icon,
            ParentId = parentId,
            Type = type,
            Sort = sort,
            IsEnabled = true,
            IsVisible = true,
            Permission = permission,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

    private static Domain.Menu NewButton(string name, int parentId, int sort, string permission)
        => new()
        {
            Name = name,
            Path = string.Empty,
            Component = string.Empty,
            ParentId = parentId,
            Type = "Button",
            Sort = sort,
            IsEnabled = true,
            IsVisible = false,
            Permission = permission,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };
}

public sealed class IdentityTokenVersionClient : IIdentityTokenVersionClient
{
    private readonly HttpClient _httpClient;

    public IdentityTokenVersionClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task BumpTokenVersionsAsync(BumpTokenVersionRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync("internal/users/token-version/bump", request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }
}

public sealed class OrganizationDirectoryClient : IOrganizationDirectoryClient
{
    private readonly HttpClient _httpClient;

    public OrganizationDirectoryClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<IReadOnlyList<DepartmentInternalDto>> GetDepartmentsAsync(CancellationToken cancellationToken = default)
    {
        var result = await _httpClient.GetFromJsonAsync<List<DepartmentInternalDto>>("internal/departments", cancellationToken).ConfigureAwait(false);
        return result ?? [];
    }
}
