using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.Identity.Application.Abstractions;
using Chet.Admin.Identity.Application.Contracts;
using Chet.Admin.Identity.Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Identity.Application.Services;

/// <summary>
/// 用户管理用例：CRUD、角色分配、解锁、密码与资料维护，角色和部门通过内部 API 关联。
/// </summary>
public sealed class UserService
{
    private readonly IIdentityDbContext _dbContext;
    private readonly IPasswordService _passwordService;
    private readonly ICurrentUser _currentUser;
    private readonly IAuthorizationDirectoryClient _authorizationClient;
    private readonly IOrganizationDirectoryClient _organizationClient;
    private readonly IEventOutbox _outbox;
    private readonly ILogger<UserService> _logger;

    public UserService(
        IIdentityDbContext dbContext,
        IPasswordService passwordService,
        ICurrentUser currentUser,
        IAuthorizationDirectoryClient authorizationClient,
        IOrganizationDirectoryClient organizationClient,
        IEventOutbox outbox,
        ILogger<UserService> logger)
    {
        _dbContext = dbContext;
        _passwordService = passwordService;
        _currentUser = currentUser;
        _authorizationClient = authorizationClient;
        _organizationClient = organizationClient;
        _outbox = outbox;
        _logger = logger;
    }

    public async Task<UserDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var (scope, currentUserId) = await ResolveScopeAsync(cancellationToken);
        var user = await _dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Domain.User), id);
        EnsureInScope(scope, currentUserId, user.Id, user.DepartmentId);
        var mapped = await MapAsync([user], cancellationToken).ConfigureAwait(false);
        return mapped[0];
    }

    public async Task<List<UserDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var (scope, currentUserId) = await ResolveScopeAsync(cancellationToken);
        var query = ApplyScope(_dbContext.Users.AsNoTracking(), scope, currentUserId);
        var users = await query.OrderBy(u => u.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
        return await MapAsync(users, cancellationToken).ConfigureAwait(false);
    }

    public async Task<PagedResult<UserDto>> GetPagedAsync(PagedRequest request, CancellationToken cancellationToken = default)
    {
        request.Normalize();
        var (scope, currentUserId) = await ResolveScopeAsync(cancellationToken);
        var query = ApplyScope(_dbContext.Users.AsNoTracking(), scope, currentUserId);
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(u => u.Name.Contains(keyword) || u.Email.Contains(keyword));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var users = await query.OrderByDescending(u => u.Id).Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken).ConfigureAwait(false);
        var items = await MapAsync(users, cancellationToken).ConfigureAwait(false);
        return new PagedResult<UserDto>(items, request.PageNumber, request.PageSize, total);
    }

    public async Task<UserDto> CreateAsync(UserCreateDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var (scope, currentUserId) = await ResolveScopeAsync(cancellationToken);
        EnsureDepartmentInScope(scope, dto.DepartmentId);
        _passwordService.Validate(dto.Password);

        var email = dto.Email.Trim().ToLowerInvariant();
        if (await _dbContext.Users.AnyAsync(u => u.Email == email, cancellationToken).ConfigureAwait(false))
        {
            throw new BadRequestException("邮箱已被其他用户使用");
        }

        var now = DateTime.UtcNow;
        var user = new Domain.User
        {
            Name = dto.Name.Trim(),
            Email = email,
            PasswordHash = _passwordService.Hash(dto.Password),
            PasswordChangedAt = now,
            MustChangePassword = true,
            DepartmentId = dto.DepartmentId,
            CreatedAt = now,
            UpdatedAt = now,
        };
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (dto.RoleIds is { Count: > 0 })
        {
            await _authorizationClient.AssignUserRolesAsync(user.Id, dto.RoleIds, cancellationToken).ConfigureAwait(false);
        }

        await _outbox.EnqueueAsync(new UserRegisteredIntegrationEvent
        {
            UserId = user.Id,
            Email = user.Email,
            Name = user.Name,
        }, cancellationToken).ConfigureAwait(false);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Created user {UserId} ({Email}).", user.Id, user.Email);
        var mapped = await MapAsync([user], cancellationToken).ConfigureAwait(false);
        return mapped[0];
    }

    public async Task UpdateAsync(int id, UserUpdateDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var (scope, currentUserId) = await ResolveScopeAsync(cancellationToken);
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Domain.User), id);
        EnsureInScope(scope, currentUserId, user.Id, user.DepartmentId);
        if (dto.DepartmentId.HasValue)
        {
            EnsureDepartmentInScope(scope, dto.DepartmentId);
        }

        if (!string.IsNullOrWhiteSpace(dto.Name))
        {
            user.Name = dto.Name.Trim();
        }

        if (!string.IsNullOrWhiteSpace(dto.Email))
        {
            var email = dto.Email.Trim().ToLowerInvariant();
            if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase)
                && await _dbContext.Users.AnyAsync(u => u.Email == email && u.Id != id, cancellationToken).ConfigureAwait(false))
            {
                throw new BadRequestException("邮箱已被其他用户使用");
            }

            user.Email = email;
        }

        if (dto.DepartmentId.HasValue)
        {
            user.DepartmentId = dto.DepartmentId;
        }

        if (!string.IsNullOrWhiteSpace(dto.Password))
        {
            _passwordService.Validate(dto.Password);
            user.PasswordHash = _passwordService.Hash(dto.Password);
            user.PasswordChangedAt = DateTime.UtcNow;
            user.MustChangePassword = true;
            user.TokenVersion++;
            user.RefreshToken = null;
            user.RefreshTokenExpiryTime = null;
        }

        if (dto.RoleIds != null)
        {
            await _authorizationClient.AssignUserRolesAsync(id, dto.RoleIds, cancellationToken).ConfigureAwait(false);
            user.TokenVersion++;
            user.RefreshToken = null;
            user.RefreshTokenExpiryTime = null;
        }

        user.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var (scope, currentUserId) = await ResolveScopeAsync(cancellationToken);
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Domain.User), id);
        EnsureInScope(scope, currentUserId, user.Id, user.DepartmentId);
        if (id == currentUserId)
        {
            throw new BadRequestException("不能删除当前登录用户");
        }

        _dbContext.Users.Remove(user);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _authorizationClient.RemoveUserRolesAsync(id, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to cleanup roles for deleted user {UserId}.", id);
        }
    }

    public async Task UnlockAsync(int id, CancellationToken cancellationToken = default)
    {
        var (scope, currentUserId) = await ResolveScopeAsync(cancellationToken);
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Domain.User), id);
        EnsureInScope(scope, currentUserId, user.Id, user.DepartmentId);
        user.LoginFailCount = 0;
        user.LockedUntil = null;
        user.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task AssignRolesAsync(int userId, List<int> roleIds, CancellationToken cancellationToken = default)
    {
        var (scope, currentUserId) = await ResolveScopeAsync(cancellationToken);
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Domain.User), userId);
        EnsureInScope(scope, currentUserId, user.Id, user.DepartmentId);
        await _authorizationClient.AssignUserRolesAsync(userId, roleIds, cancellationToken).ConfigureAwait(false);
        user.TokenVersion++;
        user.RefreshToken = null;
        user.RefreshTokenExpiryTime = null;
        user.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ChangePasswordAsync(int userId, string oldPassword, string newPassword, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Domain.User), userId);
        if (!_passwordService.Verify(oldPassword, user.PasswordHash))
        {
            throw new BadRequestException("旧密码不正确");
        }

        if (string.Equals(oldPassword, newPassword, StringComparison.Ordinal))
        {
            throw new BadRequestException("新密码不能与旧密码相同");
        }

        _passwordService.Validate(newPassword);
        user.PasswordHash = _passwordService.Hash(newPassword);
        user.PasswordChangedAt = DateTime.UtcNow;
        user.MustChangePassword = false;
        user.TokenVersion++;
        user.RefreshToken = null;
        user.RefreshTokenExpiryTime = null;
        user.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateProfileAsync(int userId, string? name, string? avatar, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Domain.User), userId);
        if (!string.IsNullOrWhiteSpace(name))
        {
            user.Name = name.Trim();
        }

        if (avatar != null)
        {
            user.Avatar = avatar;
        }

        user.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<int> GetCountAsync(CancellationToken cancellationToken = default) => _dbContext.Users.CountAsync(cancellationToken);

    public async Task<Chet.Admin.Identity.Contracts.UserBasicDto?> GetInternalBasicAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false);
        return user is null ? null : new Chet.Admin.Identity.Contracts.UserBasicDto(user.Id, user.Name, user.Email, user.Avatar, user.DepartmentId);
    }

    public async Task ForceOfflineAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return;
        }

        user.RefreshToken = null;
        user.RefreshTokenExpiryTime = null;
        user.TokenVersion++;
        user.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> BumpTokenVersionsAsync(IReadOnlyCollection<int>? userIds, bool all, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Users.AsQueryable();
        if (!all)
        {
            if (userIds is null || userIds.Count == 0)
            {
                return 0;
            }

            var ids = userIds.ToList();
            query = query.Where(u => ids.Contains(u.Id));
        }

        return await query.ExecuteUpdateAsync(
            setters => setters
                .SetProperty(u => u.TokenVersion, u => u.TokenVersion + 1)
                .SetProperty(u => u.RefreshToken, (string?)null)
                .SetProperty(u => u.RefreshTokenExpiryTime, (DateTime?)null)
                .SetProperty(u => u.UpdatedAt, DateTime.UtcNow),
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<List<int>> GetUserIdsByFilterAsync(int currentUserId, IReadOnlyCollection<int> departmentIds, bool includeSelf, CancellationToken cancellationToken = default)
    {
        var deptIds = departmentIds.ToList();
        var query = _dbContext.Users.AsNoTracking().Where(u =>
            (includeSelf && u.Id == currentUserId)
            || (u.DepartmentId.HasValue && deptIds.Contains(u.DepartmentId.Value)));
        return await query.Select(u => u.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Authorization.Contracts.DataScopeDto Scope, int CurrentUserId)> ResolveScopeAsync(CancellationToken cancellationToken)
    {
        var currentUserId = _currentUser.UserId ?? throw new UnauthorizedAccessException("未登录或登录状态已失效");
        var departmentId = await _dbContext.Users.AsNoTracking()
            .Where(u => u.Id == currentUserId)
            .Select(u => u.DepartmentId)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        var scope = await _authorizationClient.ResolveDataScopeAsync(currentUserId, departmentId, cancellationToken).ConfigureAwait(false);
        return (scope, currentUserId);
    }

    private static IQueryable<Domain.User> ApplyScope(IQueryable<Domain.User> query, Authorization.Contracts.DataScopeDto scope, int currentUserId)
    {
        if (scope.IsAll)
        {
            return query;
        }

        var departmentIds = scope.DepartmentIds.ToList();
        return query.Where(u =>
            (scope.IncludeSelf && u.Id == currentUserId)
            || (u.DepartmentId.HasValue && departmentIds.Contains(u.DepartmentId.Value)));
    }

    private static void EnsureInScope(Authorization.Contracts.DataScopeDto scope, int currentUserId, int targetUserId, int? targetDepartmentId)
    {
        if (scope.IsAll || (scope.IncludeSelf && targetUserId == currentUserId))
        {
            return;
        }

        if (targetDepartmentId.HasValue && scope.DepartmentIds.Contains(targetDepartmentId.Value))
        {
            return;
        }

        throw new NotFoundException("User", targetUserId);
    }

    private static void EnsureDepartmentInScope(Authorization.Contracts.DataScopeDto scope, int? departmentId)
    {
        if (scope.IsAll || !departmentId.HasValue)
        {
            return;
        }

        if (!scope.DepartmentIds.Contains(departmentId.Value))
        {
            throw new BadRequestException("无权操作所选部门的数据");
        }
    }

    private async Task<List<UserDto>> MapAsync(List<Domain.User> users, CancellationToken cancellationToken)
    {
        if (users.Count == 0)
        {
            return [];
        }

        var ids = users.Select(u => u.Id).ToList();
        var userRoles = await _authorizationClient.GetUsersRolesAsync(ids, cancellationToken).ConfigureAwait(false);
        var rolesByUser = userRoles.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => g.First().Roles);
        var departments = await _organizationClient.GetDepartmentsAsync(cancellationToken).ConfigureAwait(false);
        var deptNames = departments.ToDictionary(d => d.Id, d => d.Name);

        return users.Select(user => new UserDto
        {
            Id = user.Id,
            Name = user.Name,
            Email = user.Email,
            Avatar = user.Avatar,
            DepartmentId = user.DepartmentId,
            DepartmentName = user.DepartmentId.HasValue && deptNames.TryGetValue(user.DepartmentId.Value, out var deptName) ? deptName : null,
            Roles = rolesByUser.TryGetValue(user.Id, out var roles)
                ? roles.Select(role => new UserRoleInfoDto { Id = role.Id, Name = role.Name }).ToList()
                : [],
            CreatedAt = user.CreatedAt,
            UpdatedAt = user.UpdatedAt,
        }).ToList();
    }
}
