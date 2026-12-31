using Chet.Admin.Authorization.Contracts;
using Chet.Admin.Organization.Contracts;
using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.Organization.Application.Abstractions;
using Chet.Admin.Organization.Application.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Organization.Application.Services;

/// <summary>
/// 部门用例服务：CRUD、树形查询，并按数据权限范围过滤。
/// </summary>
public sealed class DepartmentService
{
    private readonly IOrganizationDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityDirectoryClient _identityClient;
    private readonly IAuthorizationAccessClient _authorizationClient;
    private readonly ILogger<DepartmentService> _logger;

    public DepartmentService(
        IOrganizationDbContext dbContext,
        ICurrentUser currentUser,
        IIdentityDirectoryClient identityClient,
        IAuthorizationAccessClient authorizationClient,
        ILogger<DepartmentService> logger)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _identityClient = identityClient;
        _authorizationClient = authorizationClient;
        _logger = logger;
    }

    public async Task<DepartmentDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var scope = await ResolveScopeAsync(cancellationToken);
        var entity = await _dbContext.Departments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Department), id);
        EnsureInScope(scope, entity.Id);
        return entity.ToDto();
    }

    public async Task<List<DepartmentDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var scope = await ResolveScopeAsync(cancellationToken);
        var query = _dbContext.Departments.AsNoTracking();
        if (!scope.IsAll)
        {
            query = query.Where(x => scope.DepartmentIds.Contains(x.Id));
        }

        return (await query.OrderBy(x => x.Sort).ToListAsync(cancellationToken)).Select(x => x.ToDto()).ToList();
    }

    public async Task<List<DepartmentTreeDto>> GetTreeAsync(CancellationToken cancellationToken = default)
    {
        var scope = await ResolveScopeAsync(cancellationToken);
        var departments = await _dbContext.Departments.AsNoTracking().ToListAsync(cancellationToken);
        if (!scope.IsAll)
        {
            var included = CollectAncestors(departments, departments.Where(d => scope.DepartmentIds.Contains(d.Id)));
            departments = departments.Where(d => included.Contains(d.Id)).ToList();
        }

        return BuildTree(departments.Select(x => x.ToTreeDto()).ToList(), 0);
    }

    public async Task<PagedResult<DepartmentDto>> GetPagedAsync(PagedRequest request, CancellationToken cancellationToken = default)
    {
        request.Normalize();
        var scope = await ResolveScopeAsync(cancellationToken);
        var query = _dbContext.Departments.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(d => d.Code.Contains(keyword) || d.Name.Contains(keyword) || (d.Leader != null && d.Leader.Contains(keyword)));
        }

        if (!scope.IsAll)
        {
            var ids = scope.DepartmentIds.ToList();
            query = query.Where(d => ids.Contains(d.Id));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(d => d.Sort).Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<DepartmentDto>(items.Select(x => x.ToDto()).ToList(), request.PageNumber, request.PageSize, total);
    }

    public async Task<DepartmentDto> CreateAsync(DepartmentCreateDto dto, CancellationToken cancellationToken = default)
    {
        var scope = await ResolveScopeAsync(cancellationToken);
        EnsureParentInScope(scope, dto.ParentId);
        if (await _dbContext.Departments.AnyAsync(x => x.Code == dto.Code, cancellationToken))
        {
            throw new BadRequestException($"Department code '{dto.Code}' already exists");
        }

        if (dto.ParentId > 0 && !await _dbContext.Departments.AnyAsync(x => x.Id == dto.ParentId, cancellationToken))
        {
            throw new BadRequestException("父级部门不存在");
        }

        var now = DateTime.UtcNow;
        var entity = new Domain.Department
        {
            Name = dto.Name.Trim(),
            Code = dto.Code.Trim(),
            Leader = dto.Leader,
            Phone = dto.Phone,
            Email = dto.Email,
            ParentId = dto.ParentId,
            Sort = dto.Sort,
            IsEnabled = dto.IsEnabled,
            CreatedAt = now,
            UpdatedAt = now,
        };
        _dbContext.Departments.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Department {Code} created (Id={Id}).", entity.Code, entity.Id);
        return entity.ToDto();
    }

    public async Task UpdateAsync(int id, DepartmentUpdateDto dto, CancellationToken cancellationToken = default)
    {
        var scope = await ResolveScopeAsync(cancellationToken);
        var entity = await _dbContext.Departments.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Department), id);
        EnsureInScope(scope, id);
        if (dto.ParentId.HasValue)
        {
            EnsureParentInScope(scope, dto.ParentId.Value);
            if (dto.ParentId.Value == id)
            {
                throw new BadRequestException("不能将部门自身设置为父级部门");
            }

            var all = await _dbContext.Departments.AsNoTracking().ToListAsync(cancellationToken);
            if (dto.ParentId.Value > 0 && all.All(d => d.Id != dto.ParentId.Value))
            {
                throw new BadRequestException("父级部门不存在");
            }

            var currentId = dto.ParentId.Value;
            while (currentId > 0)
            {
                if (currentId == id)
                {
                    throw new BadRequestException("不能将部门移动到其子级部门下");
                }

                currentId = all.FirstOrDefault(d => d.Id == currentId)?.ParentId ?? 0;
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.Name))
        {
            entity.Name = dto.Name.Trim();
        }

        if (!string.IsNullOrWhiteSpace(dto.Code))
        {
            if (await _dbContext.Departments.AnyAsync(x => x.Code == dto.Code && x.Id != id, cancellationToken))
            {
                throw new BadRequestException($"Department code '{dto.Code}' already exists");
            }

            entity.Code = dto.Code.Trim();
        }

        entity.Leader = dto.Leader ?? entity.Leader;
        entity.Phone = dto.Phone ?? entity.Phone;
        entity.Email = dto.Email ?? entity.Email;
        entity.ParentId = dto.ParentId ?? entity.ParentId;
        entity.Sort = dto.Sort ?? entity.Sort;
        entity.IsEnabled = dto.IsEnabled ?? entity.IsEnabled;
        entity.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var scope = await ResolveScopeAsync(cancellationToken);
        var entity = await _dbContext.Departments.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Domain.Department), id);
        EnsureInScope(scope, id);
        if (await _dbContext.Departments.AnyAsync(x => x.ParentId == id, cancellationToken))
        {
            throw new BadRequestException("请先删除该部门下的子部门");
        }

        _dbContext.Departments.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<Chet.Admin.Organization.Contracts.DepartmentInternalDto>> GetAllInternalAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Departments.AsNoTracking()
            .OrderBy(x => x.Sort)
            .Select(x => new Chet.Admin.Organization.Contracts.DepartmentInternalDto(x.Id, x.ParentId, x.Name, x.Code, x.IsEnabled))
            .ToListAsync(cancellationToken);
    }

    public Task<int> GetCountAsync(CancellationToken cancellationToken = default) => _dbContext.Departments.CountAsync(cancellationToken);

    private async Task<DataScopeDto> ResolveScopeAsync(CancellationToken cancellationToken)
    {
        var currentUserId = _currentUser.UserId ?? throw new UnauthorizedException("未登录或登录状态已失效");
        var user = await _identityClient.GetUserAsync(currentUserId, cancellationToken);
        return await _authorizationClient.ResolveDataScopeAsync(currentUserId, user?.DepartmentId, cancellationToken);
    }

    private static void EnsureInScope(DataScopeDto scope, int departmentId)
    {
        if (!scope.IsAll && !scope.DepartmentIds.Contains(departmentId))
        {
            throw new NotFoundException("Department", departmentId);
        }
    }

    private static void EnsureParentInScope(DataScopeDto scope, int parentId)
    {
        if (scope.IsAll || parentId <= 0)
        {
            return;
        }

        if (!scope.DepartmentIds.Contains(parentId))
        {
            throw new BadRequestException("无权操作所选上级部门");
        }
    }

    private static HashSet<int> CollectAncestors(IEnumerable<Domain.Department> all, IEnumerable<Domain.Department> accessible)
    {
        var byId = all.ToDictionary(d => d.Id);
        var included = new HashSet<int>();
        foreach (var department in accessible)
        {
            var current = department;
            while (current != null && included.Add(current.Id))
            {
                current = current.ParentId > 0 && byId.TryGetValue(current.ParentId, out var parent) ? parent : null;
            }
        }

        return included;
    }

    private static List<DepartmentTreeDto> BuildTree(List<DepartmentTreeDto> all, int parentId)
    {
        return all.Where(d => d.ParentId == parentId)
            .OrderBy(d => d.Sort)
            .Select(d =>
            {
                d.Children = BuildTree(all, d.Id);
                return d;
            })
            .ToList();
    }
}
