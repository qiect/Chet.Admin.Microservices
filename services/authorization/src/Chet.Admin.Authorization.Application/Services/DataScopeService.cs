using Chet.Admin.Authorization.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Authorization.Application.Services;

/// <summary>
/// 解析用户数据权限范围：任一启用角色为 All 则全量，否则按 Dept/DeptAndChild/Custom 汇总允许的部门。
/// </summary>
public sealed class DataScopeService
{
    private readonly IAuthorizationDbContext _dbContext;
    private readonly IOrganizationDirectoryClient _organizationClient;
    private readonly ILogger<DataScopeService> _logger;

    public DataScopeService(
        IAuthorizationDbContext dbContext,
        IOrganizationDirectoryClient organizationClient,
        ILogger<DataScopeService> logger)
    {
        _dbContext = dbContext;
        _organizationClient = organizationClient;
        _logger = logger;
    }

    public async Task<DataScopeDto> ResolveAsync(int userId, int? departmentId, CancellationToken cancellationToken = default)
    {
        var roles = await _dbContext.UserRoles.AsNoTracking()
            .Where(ur => ur.UserId == userId)
            .Join(_dbContext.Roles.AsNoTracking().Where(r => r.IsEnabled), ur => ur.RoleId, r => r.Id, (_, r) => new { r.Id, r.DataScope })
            .ToListAsync(cancellationToken);

        if (roles.Count == 0)
        {
            return new DataScopeDto(false, true, []);
        }

        if (roles.Any(role => role.DataScope == "All"))
        {
            return new DataScopeDto(true, true, []);
        }

        var departmentIds = new HashSet<int>();
        if (roles.Any(role => role.DataScope == "DeptAndChild") && departmentId.HasValue)
        {
            departmentIds.Add(departmentId.Value);
            var departments = await _organizationClient.GetDepartmentsAsync(cancellationToken);
            var childrenByParent = departments.GroupBy(d => d.ParentId).ToDictionary(g => g.Key, g => g.Select(d => d.Id).ToList());
            var frontier = new List<int> { departmentId.Value };
            while (frontier.Count > 0)
            {
                var next = new List<int>();
                foreach (var current in frontier)
                {
                    if (childrenByParent.TryGetValue(current, out var children))
                    {
                        next.AddRange(children.Where(departmentIds.Add));
                    }
                }

                frontier = next;
            }
        }

        foreach (var role in roles)
        {
            switch (role.DataScope)
            {
                case "Dept":
                    if (departmentId.HasValue)
                    {
                        departmentIds.Add(departmentId.Value);
                    }

                    break;
                case "Custom":
                    var custom = await _dbContext.RoleDataScopeDepts.AsNoTracking()
                        .Where(x => x.RoleId == role.Id)
                        .Select(x => x.DepartmentId)
                        .ToListAsync(cancellationToken);
                    foreach (var deptId in custom)
                    {
                        departmentIds.Add(deptId);
                    }

                    break;
            }
        }

        _logger.LogInformation("Resolved data scope for user {UserId}: {DepartmentCount} department(s).", userId, departmentIds.Count);
        return new DataScopeDto(false, true, departmentIds.OrderBy(x => x).ToList());
    }
}

/// <summary>
/// 内部访问查询与用户角色分配服务（供 Identity 与数据权限校验调用）。
/// </summary>
public sealed class AccessService
{
    private readonly IAuthorizationDbContext _dbContext;

    public AccessService(IAuthorizationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<UserAccessDto> GetUserAccessAsync(int userId, CancellationToken cancellationToken = default)
    {
        var roles = await _dbContext.UserRoles.AsNoTracking()
            .Where(ur => ur.UserId == userId)
            .Join(_dbContext.Roles.AsNoTracking().Where(r => r.IsEnabled), ur => ur.RoleId, r => r.Id, (_, r) => r.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        var permissions = await _dbContext.UserRoles.AsNoTracking()
            .Where(ur => ur.UserId == userId)
            .Join(_dbContext.Roles.AsNoTracking().Where(r => r.IsEnabled), ur => ur.RoleId, r => r.Id, (ur, _) => ur)
            .Join(_dbContext.RoleMenus.AsNoTracking(), ur => ur.RoleId, rm => rm.RoleId, (_, rm) => rm)
            .Join(_dbContext.Menus.AsNoTracking().Where(m => m.IsEnabled && m.Permission != null && m.Permission != ""), rm => rm.MenuId, m => m.Id, (_, m) => m.Permission!)
            .Distinct()
            .ToListAsync(cancellationToken);

        return new UserAccessDto(roles, permissions);
    }

    public async Task<List<UserRolesDto>> GetUsersRolesAsync(IReadOnlyCollection<int> userIds, CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        var rows = await _dbContext.UserRoles.AsNoTracking()
            .Where(ur => userIds.Contains(ur.UserId))
            .Join(_dbContext.Roles.AsNoTracking(), ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, Role = new RoleSummaryDto(r.Id, r.Code, r.Name) })
            .ToListAsync(cancellationToken);

        return userIds
            .Select(userId => new UserRolesDto(userId, rows.Where(x => x.UserId == userId).Select(x => x.Role).Distinct().ToList()))
            .ToList();
    }

    public async Task<List<RoleSummaryDto>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Roles.AsNoTracking()
            .OrderBy(r => r.Sort)
            .Select(r => new RoleSummaryDto(r.Id, r.Code, r.Name))
            .ToListAsync(cancellationToken);
    }

    public async Task AssignRolesAsync(int userId, IReadOnlyCollection<int> roleIds, CancellationToken cancellationToken = default)
    {
        var existing = await _dbContext.UserRoles.Where(ur => ur.UserId == userId).ToListAsync(cancellationToken);
        _dbContext.UserRoles.RemoveRange(existing);
        foreach (var roleId in roleIds.Distinct())
        {
            _dbContext.UserRoles.Add(new Domain.UserRole { UserId = userId, RoleId = roleId });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveUserRolesAsync(int userId, CancellationToken cancellationToken = default)
    {
        var existing = await _dbContext.UserRoles.Where(ur => ur.UserId == userId).ToListAsync(cancellationToken);
        if (existing.Count > 0)
        {
            _dbContext.UserRoles.RemoveRange(existing);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<AuthorizationStatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var roleCount = await _dbContext.Roles.CountAsync(cancellationToken);
        var menuCount = await _dbContext.Menus.CountAsync(cancellationToken);
        return new AuthorizationStatsDto(roleCount, menuCount);
    }
}
