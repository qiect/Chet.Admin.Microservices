using Chet.Admin.Authorization.Application.Contracts;
using Chet.Admin.Authorization.Domain;
using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Authorization.Application.Services;

public sealed class RoleService
{
    private static readonly HashSet<string> AllowedDataScopes = new(StringComparer.Ordinal) { "All", "Self", "Dept", "DeptAndChild", "Custom" };

    private readonly IAuthorizationDbContext _dbContext;
    private readonly IIdentityTokenVersionClient _identityClient;
    private readonly ILogger<RoleService> _logger;

    public RoleService(IAuthorizationDbContext dbContext, IIdentityTokenVersionClient identityClient, ILogger<RoleService> logger)
    {
        _dbContext = dbContext;
        _identityClient = identityClient;
        _logger = logger;
    }

    public async Task<RoleDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var role = await _dbContext.Roles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Role), id);
        var depts = await _dbContext.RoleDataScopeDepts.AsNoTracking().Where(x => x.RoleId == id).ToListAsync(cancellationToken);
        return RoleDto.From(role, depts);
    }

    public async Task<List<RoleDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var roles = await _dbContext.Roles.AsNoTracking().OrderBy(x => x.Sort).ToListAsync(cancellationToken);
        var depts = await _dbContext.RoleDataScopeDepts.AsNoTracking().ToListAsync(cancellationToken);
        return roles.Select(role => RoleDto.From(role, depts.Where(x => x.RoleId == role.Id))).ToList();
    }

    public async Task<PagedResult<RoleDto>> GetPagedAsync(PagedRequest request, CancellationToken cancellationToken = default)
    {
        request.Normalize();
        var query = _dbContext.Roles.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(x => x.Code.Contains(keyword) || x.Name.Contains(keyword));
        }

        var total = await query.CountAsync(cancellationToken);
        var roles = await query.OrderBy(x => x.Sort).Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken);
        var ids = roles.Select(x => x.Id).ToList();
        var depts = await _dbContext.RoleDataScopeDepts.AsNoTracking().Where(x => ids.Contains(x.RoleId)).ToListAsync(cancellationToken);
        var items = roles.Select(role => RoleDto.From(role, depts.Where(x => x.RoleId == role.Id))).ToList();
        return new PagedResult<RoleDto>(items, request.PageNumber, request.PageSize, total);
    }

    public async Task<RoleDto> CreateAsync(RoleCreateDto dto, CancellationToken cancellationToken = default)
    {
        var code = dto.Code.Trim();
        if (await _dbContext.Roles.AnyAsync(x => x.Code == code, cancellationToken))
        {
            throw new BadRequestException($"Role code '{code}' already exists");
        }

        var now = DateTime.UtcNow;
        var role = new Role
        {
            Code = code,
            Name = dto.Name.Trim(),
            Description = dto.Description,
            Sort = dto.Sort,
            IsEnabled = dto.IsEnabled,
            DataScope = "Self",
            CreatedAt = now,
            UpdatedAt = now,
        };
        _dbContext.Roles.Add(role);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return RoleDto.From(role, []);
    }

    public async Task UpdateAsync(int id, RoleUpdateDto dto, CancellationToken cancellationToken = default)
    {
        var role = await _dbContext.Roles.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Role), id);
        if (dto.DataScope != null && !AllowedDataScopes.Contains(dto.DataScope))
        {
            throw new BadRequestException("无效的数据权限范围");
        }

        var previousScope = role.DataScope;
        var previousEnabled = role.IsEnabled;
        var previousCode = role.Code;

        if (!string.IsNullOrWhiteSpace(dto.Code))
        {
            var code = dto.Code.Trim();
            if (await _dbContext.Roles.AnyAsync(x => x.Code == code && x.Id != id, cancellationToken))
            {
                throw new BadRequestException($"Role code '{code}' already exists");
            }

            role.Code = code;
        }

        if (!string.IsNullOrWhiteSpace(dto.Name))
        {
            role.Name = dto.Name.Trim();
        }

        if (dto.Description != null)
        {
            role.Description = dto.Description;
        }

        if (dto.Sort.HasValue)
        {
            role.Sort = dto.Sort.Value;
        }

        if (dto.IsEnabled.HasValue)
        {
            role.IsEnabled = dto.IsEnabled.Value;
        }

        if (dto.DataScope != null)
        {
            role.DataScope = dto.DataScope;
        }

        role.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        if (previousScope != role.DataScope || previousEnabled != role.IsEnabled || previousCode != role.Code)
        {
            await BumpRoleUsersTokenVersionAsync(id, cancellationToken);
        }
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var role = await _dbContext.Roles.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Role), id);
        var userIds = await _dbContext.UserRoles.Where(x => x.RoleId == id).Select(x => x.UserId).Distinct().ToListAsync(cancellationToken);
        _dbContext.RoleMenus.RemoveRange(await _dbContext.RoleMenus.Where(x => x.RoleId == id).ToListAsync(cancellationToken));
        _dbContext.RoleDataScopeDepts.RemoveRange(await _dbContext.RoleDataScopeDepts.Where(x => x.RoleId == id).ToListAsync(cancellationToken));
        _dbContext.UserRoles.RemoveRange(await _dbContext.UserRoles.Where(x => x.RoleId == id).ToListAsync(cancellationToken));
        _dbContext.Roles.Remove(role);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await TryBumpUsersAsync(userIds, cancellationToken);
    }

    public async Task AssignMenusAsync(int roleId, List<int> menuIds, CancellationToken cancellationToken = default)
    {
        if (!await _dbContext.Roles.AnyAsync(x => x.Id == roleId, cancellationToken))
        {
            throw new NotFoundException(nameof(Role), roleId);
        }

        var existing = await _dbContext.RoleMenus.Where(x => x.RoleId == roleId).ToListAsync(cancellationToken);
        _dbContext.RoleMenus.RemoveRange(existing);
        foreach (var menuId in menuIds.Distinct())
        {
            _dbContext.RoleMenus.Add(new RoleMenu { RoleId = roleId, MenuId = menuId });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await BumpRoleUsersTokenVersionAsync(roleId, cancellationToken);
    }

    public async Task<List<MenuDto>> GetRoleMenusAsync(int roleId, CancellationToken cancellationToken = default)
    {
        var menus = await _dbContext.RoleMenus.AsNoTracking()
            .Where(rm => rm.RoleId == roleId)
            .Join(_dbContext.Menus.AsNoTracking(), rm => rm.MenuId, m => m.Id, (_, m) => m)
            .OrderBy(m => m.Sort)
            .ToListAsync(cancellationToken);
        return menus.Select(MenuDto.From).ToList();
    }

    public async Task UpdateDataScopeAsync(int roleId, string dataScope, List<int>? customDeptIds, CancellationToken cancellationToken = default)
    {
        if (!AllowedDataScopes.Contains(dataScope))
        {
            throw new BadRequestException("无效的数据权限范围");
        }

        if (dataScope == "Custom" && (customDeptIds is null || customDeptIds.Count == 0))
        {
            throw new BadRequestException("自定义数据权限必须至少指定一个部门");
        }

        var role = await _dbContext.Roles.FirstOrDefaultAsync(x => x.Id == roleId, cancellationToken)
            ?? throw new NotFoundException(nameof(Role), roleId);
        role.DataScope = dataScope;
        role.UpdatedAt = DateTime.UtcNow;
        var existing = await _dbContext.RoleDataScopeDepts.Where(x => x.RoleId == roleId).ToListAsync(cancellationToken);
        _dbContext.RoleDataScopeDepts.RemoveRange(existing);
        if (dataScope == "Custom" && customDeptIds is { Count: > 0 })
        {
            foreach (var deptId in customDeptIds.Distinct())
            {
                _dbContext.RoleDataScopeDepts.Add(new RoleDataScopeDept { RoleId = roleId, DepartmentId = deptId });
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await BumpRoleUsersTokenVersionAsync(roleId, cancellationToken);
    }

    private async Task BumpRoleUsersTokenVersionAsync(int roleId, CancellationToken cancellationToken)
    {
        var userIds = await _dbContext.UserRoles.AsNoTracking()
            .Where(x => x.RoleId == roleId)
            .Select(x => x.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);
        await TryBumpUsersAsync(userIds, cancellationToken);
    }

    private async Task TryBumpUsersAsync(IReadOnlyList<int> userIds, CancellationToken cancellationToken)
    {
        if (userIds.Count == 0)
        {
            return;
        }

        try
        {
            await _identityClient.BumpTokenVersionsAsync(new BumpTokenVersionRequest(userIds, false), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to bump token versions for users of role change; tokens will expire naturally.");
        }
    }
}

public sealed class MenuService
{
    private readonly IAuthorizationDbContext _dbContext;
    private readonly IIdentityTokenVersionClient _identityClient;
    private readonly ILogger<MenuService> _logger;

    public MenuService(IAuthorizationDbContext dbContext, IIdentityTokenVersionClient identityClient, ILogger<MenuService> logger)
    {
        _dbContext = dbContext;
        _identityClient = identityClient;
        _logger = logger;
    }

    public async Task<MenuDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var menu = await _dbContext.Menus.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Menu), id);
        return MenuDto.From(menu);
    }

    public async Task<List<MenuDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var menus = await _dbContext.Menus.AsNoTracking().OrderBy(x => x.Sort).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        return menus.Select(MenuDto.From).ToList();
    }

    public async Task<List<MenuTreeDto>> GetTreeAsync(CancellationToken cancellationToken = default)
    {
        var menus = await _dbContext.Menus.AsNoTracking().OrderBy(x => x.Sort).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        return BuildTree(menus.Select(MenuTreeDto.From).ToList(), 0);
    }

    public async Task<List<MenuTreeDto>> GetMyTreeAsync(int userId, CancellationToken cancellationToken = default)
    {
        var allMenus = await _dbContext.Menus.AsNoTracking().OrderBy(x => x.Sort).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        var userMenus = await _dbContext.UserRoles.AsNoTracking()
            .Where(ur => ur.UserId == userId)
            .Join(_dbContext.Roles.AsNoTracking().Where(r => r.IsEnabled), ur => ur.RoleId, r => r.Id, (ur, _) => ur)
            .Join(_dbContext.RoleMenus.AsNoTracking(), ur => ur.RoleId, rm => rm.RoleId, (_, rm) => rm)
            .Select(rm => rm.MenuId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (userMenus.Count == 0)
        {
            return [];
        }

        var menuById = allMenus.ToDictionary(m => m.Id);
        var included = new HashSet<int>();
        foreach (var menuId in userMenus)
        {
            if (!menuById.TryGetValue(menuId, out var current))
            {
                continue;
            }

            while (current != null && included.Add(current.Id))
            {
                current = current.ParentId > 0 && menuById.TryGetValue(current.ParentId, out var parent) ? parent : null;
            }
        }

        var filtered = allMenus.Where(m => included.Contains(m.Id) && m.IsEnabled).Select(MenuTreeDto.From).ToList();
        return BuildTree(filtered, 0);
    }

    public async Task<PagedResult<MenuDto>> GetPagedAsync(PagedRequest request, CancellationToken cancellationToken = default)
    {
        request.Normalize();
        var query = _dbContext.Menus.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(x => x.Name.Contains(keyword) || x.Path.Contains(keyword));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.Sort).Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<MenuDto>(items.Select(MenuDto.From).ToList(), request.PageNumber, request.PageSize, total);
    }

    public async Task<MenuDto> CreateAsync(MenuCreateDto dto, CancellationToken cancellationToken = default)
    {
        if (dto.ParentId > 0 && !await _dbContext.Menus.AnyAsync(x => x.Id == dto.ParentId, cancellationToken))
        {
            throw new BadRequestException("父级菜单不存在");
        }

        var now = DateTime.UtcNow;
        var menu = new Menu
        {
            Name = dto.Name.Trim(),
            Path = dto.Path.Trim(),
            Component = dto.Component,
            Redirect = dto.Redirect,
            Icon = dto.Icon,
            ParentId = dto.ParentId,
            Type = dto.Type,
            Sort = dto.Sort,
            IsEnabled = dto.IsEnabled,
            IsExternal = dto.IsExternal,
            IsCache = dto.IsCache,
            IsVisible = dto.IsVisible,
            Permission = dto.Permission,
            Description = dto.Description,
            CreatedAt = now,
            UpdatedAt = now,
        };
        _dbContext.Menus.Add(menu);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return MenuDto.From(menu);
    }

    public async Task UpdateAsync(int id, MenuUpdateDto dto, CancellationToken cancellationToken = default)
    {
        var menu = await _dbContext.Menus.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Menu), id);
        if (dto.ParentId is > 0)
        {
            var parentId = dto.ParentId.Value;
            if (parentId == id)
            {
                throw new BadRequestException("不能将菜单自身设置为父级菜单");
            }

            var all = await _dbContext.Menus.AsNoTracking().ToListAsync(cancellationToken);
            if (all.All(m => m.Id != parentId))
            {
                throw new BadRequestException("父级菜单不存在");
            }

            var currentId = parentId;
            while (currentId > 0)
            {
                if (currentId == id)
                {
                    throw new BadRequestException("不能将菜单移动到其子级菜单下");
                }

                currentId = all.FirstOrDefault(m => m.Id == currentId)?.ParentId ?? 0;
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.Name))
        {
            menu.Name = dto.Name.Trim();
        }

        if (!string.IsNullOrWhiteSpace(dto.Path))
        {
            menu.Path = dto.Path.Trim();
        }

        menu.Component = dto.Component ?? menu.Component;
        menu.Redirect = dto.Redirect ?? menu.Redirect;
        menu.Icon = dto.Icon ?? menu.Icon;
        menu.ParentId = dto.ParentId ?? menu.ParentId;
        menu.Type = dto.Type ?? menu.Type;
        menu.Sort = dto.Sort ?? menu.Sort;
        menu.IsEnabled = dto.IsEnabled ?? menu.IsEnabled;
        menu.IsExternal = dto.IsExternal ?? menu.IsExternal;
        menu.IsCache = dto.IsCache ?? menu.IsCache;
        menu.IsVisible = dto.IsVisible ?? menu.IsVisible;
        menu.Permission = dto.Permission ?? menu.Permission;
        menu.Description = dto.Description ?? menu.Description;
        menu.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        await BumpAllUsersTokenVersionAsync(cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var menu = await _dbContext.Menus.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Menu), id);
        if (await _dbContext.Menus.AnyAsync(x => x.ParentId == id, cancellationToken))
        {
            throw new BadRequestException("请先删除该菜单下的子菜单");
        }

        _dbContext.Menus.Remove(menu);
        _dbContext.RoleMenus.RemoveRange(await _dbContext.RoleMenus.Where(x => x.MenuId == id).ToListAsync(cancellationToken));
        await _dbContext.SaveChangesAsync(cancellationToken);
        await BumpAllUsersTokenVersionAsync(cancellationToken);
    }

    private async Task BumpAllUsersTokenVersionAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _identityClient.BumpTokenVersionsAsync(new BumpTokenVersionRequest(null, true), cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to bump token versions after menu change; tokens will expire naturally.");
        }
    }

    private static List<MenuTreeDto> BuildTree(List<MenuTreeDto> all, int parentId)
    {
        return all.Where(m => m.ParentId == parentId)
            .OrderBy(m => m.Sort)
            .Select(m =>
            {
                m.Children = BuildTree(all, m.Id);
                return m;
            })
            .ToList();
    }
}
