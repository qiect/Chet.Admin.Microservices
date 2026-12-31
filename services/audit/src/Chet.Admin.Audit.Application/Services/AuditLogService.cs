using System.Globalization;
using Chet.Admin.Audit.Application.Contracts;
using Chet.Admin.Audit.Contracts.Events;
using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Chet.Admin.Audit.Application.Services;

/// <summary>
/// 审计日志用例：消费审计事件落库、数据范围内的分页查询、按时间清理，以及仪表盘聚合数据。
/// </summary>
public sealed class AuditLogService
{
    private readonly IAuditDbContext _dbContext;
    private readonly IInboxGuard _inboxGuard;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityDirectoryClient _identityClient;
    private readonly IAuthorizationScopeClient _authorizationClient;
    private readonly ILogger<AuditLogService> _logger;

    public AuditLogService(
        IAuditDbContext dbContext,
        IInboxGuard inboxGuard,
        ICurrentUser currentUser,
        IIdentityDirectoryClient identityClient,
        IAuthorizationScopeClient authorizationClient,
        ILogger<AuditLogService> logger)
    {
        _dbContext = dbContext;
        _inboxGuard = inboxGuard;
        _currentUser = currentUser;
        _identityClient = identityClient;
        _authorizationClient = authorizationClient;
        _logger = logger;
    }

    /// <summary>
    /// 消费审计事件并幂等落库。
    /// </summary>
    public async Task HandleRecordedAsync(AuditLogRecordedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        if (await _inboxGuard.IsProcessedAsync(integrationEvent.EventId, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        _dbContext.AuditLogs.Add(new Domain.AuditLog
        {
            UserId = integrationEvent.UserId,
            UserName = integrationEvent.UserName,
            Action = integrationEvent.Action,
            Module = integrationEvent.Module,
            Description = integrationEvent.Description,
            TargetId = integrationEvent.TargetId,
            HttpMethod = integrationEvent.HttpMethod,
            RequestPath = integrationEvent.RequestPath,
            RequestData = integrationEvent.RequestData,
            StatusCode = integrationEvent.StatusCode,
            ClientIp = integrationEvent.ClientIp,
            UserAgent = integrationEvent.UserAgent,
            Duration = integrationEvent.Duration,
            OperatedAt = integrationEvent.OperatedAt,
        });
        await _inboxGuard.MarkProcessedAsync(integrationEvent.EventId, integrationEvent.EventType, cancellationToken).ConfigureAwait(false);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Audit log recorded for {Action} {Module} by user {UserId}.", integrationEvent.Action, integrationEvent.Module, integrationEvent.UserId);
    }

    public async Task<PagedResult<AuditLogDto>> GetPagedAsync(AuditLogPagedRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Normalize();
        var currentUserId = _currentUser.UserId ?? throw new UnauthorizedAccessException("未登录或登录状态已失效");

        var basic = await _identityClient.GetUserBasicAsync(currentUserId, cancellationToken).ConfigureAwait(false);
        var scope = await _authorizationClient.ResolveDataScopeAsync(currentUserId, basic?.DepartmentId, cancellationToken).ConfigureAwait(false);

        var query = _dbContext.AuditLogs.AsNoTracking().AsQueryable();
        if (!scope.IsAll)
        {
            var allowedUserIds = await _identityClient.GetUserIdsByFilterAsync(
                new UserIdFilterRequest(currentUserId, scope.DepartmentIds, scope.IncludeSelf),
                cancellationToken).ConfigureAwait(false);
            query = query.Where(log => allowedUserIds.Contains(log.UserId));
        }

        if (request.UserId.HasValue)
        {
            query = query.Where(x => x.UserId == request.UserId.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Module))
        {
            query = query.Where(x => x.Module == request.Module);
        }

        if (!string.IsNullOrWhiteSpace(request.Action))
        {
            query = query.Where(x => x.Action == request.Action);
        }

        if (request.StartTime.HasValue)
        {
            query = query.Where(x => x.OperatedAt >= request.StartTime.Value);
        }

        if (request.EndTime.HasValue)
        {
            query = query.Where(x => x.OperatedAt <= request.EndTime.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            query = query.Where(x => x.UserName.Contains(keyword) || x.Description.Contains(keyword) || x.RequestPath.Contains(keyword));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .OrderByDescending(x => x.OperatedAt)
            .Skip(request.Skip)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new PagedResult<AuditLogDto>(items.Select(ToDto).ToList(), request.PageNumber, request.PageSize, total);
    }

    /// <summary>
    /// 直接写入一条审计日志；失败只记录错误，不影响主流程。
    /// </summary>
    public async Task LogAsync(AuditLogDto auditLog, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(auditLog);
        try
        {
            _dbContext.AuditLogs.Add(new Domain.AuditLog
            {
                UserId = auditLog.UserId,
                UserName = auditLog.UserName,
                Action = auditLog.Action,
                Module = auditLog.Module,
                Description = auditLog.Description,
                TargetId = auditLog.TargetId,
                HttpMethod = auditLog.HttpMethod,
                RequestPath = auditLog.RequestPath,
                RequestData = auditLog.RequestData,
                StatusCode = auditLog.StatusCode,
                ClientIp = auditLog.ClientIp,
                UserAgent = auditLog.UserAgent,
                Duration = auditLog.Duration,
                OperatedAt = auditLog.OperatedAt,
            });
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to write audit log.");
        }
    }

    public async Task ClearBeforeAsync(DateTime before, CancellationToken cancellationToken = default)
    {
        var deleted = await _dbContext.AuditLogs
            .Where(x => x.OperatedAt < before)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        _logger.LogInformation("Cleared {Count} audit log(s) before {Before:O}.", deleted, before);
    }

    public async Task<AuditDashboardSummaryDto> GetDashboardSummaryAsync(CancellationToken cancellationToken = default)
    {
        var today = DateTime.UtcNow.Date;
        var todayLoginCount = await _dbContext.AuditLogs
            .CountAsync(x => x.Action == "Login" && x.OperatedAt >= today, cancellationToken)
            .ConfigureAwait(false);
        var sevenDaysAgo = DateTime.UtcNow.AddDays(-7);
        var activeUserCount = await _dbContext.AuditLogs
            .Where(x => x.OperatedAt >= sevenDaysAgo)
            .Select(x => x.UserId)
            .Distinct()
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);
        return new AuditDashboardSummaryDto(todayLoginCount, activeUserCount);
    }

    public async Task<AuditTrendDto> GetTrendAsync(int days = 7, CancellationToken cancellationToken = default)
    {
        days = Math.Clamp(days, 1, 90);
        var today = DateTime.UtcNow.Date;
        var startDate = today.AddDays(-(days - 1));
        var endDate = today.AddDays(1);
        var loginTimes = await _dbContext.AuditLogs.AsNoTracking()
            .Where(x => x.Action == "Login" && x.OperatedAt >= startDate && x.OperatedAt < endDate)
            .Select(x => x.OperatedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var counts = loginTimes
            .GroupBy(t => t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        var items = new List<AuditTrendItemDto>(days);
        for (var i = days - 1; i >= 0; i--)
        {
            var date = today.AddDays(-i);
            var key = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            counts.TryGetValue(key, out var loginCount);
            items.Add(new AuditTrendItemDto(date.ToString("MM-dd", CultureInfo.InvariantCulture), 0, loginCount));
        }

        return new AuditTrendDto(items);
    }

    public async Task<List<AuditRecentLogDto>> GetRecentLogsAsync(int count = 10, CancellationToken cancellationToken = default)
    {
        count = Math.Clamp(count, 1, 100);
        return await _dbContext.AuditLogs.AsNoTracking()
            .OrderByDescending(x => x.OperatedAt)
            .Take(count)
            .Select(x => new AuditRecentLogDto(x.Id, x.UserName, x.Action, x.Module, x.Description, x.OperatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private static AuditLogDto ToDto(Domain.AuditLog entity) => new()
    {
        Id = entity.Id,
        UserId = entity.UserId,
        UserName = entity.UserName,
        Action = entity.Action,
        Module = entity.Module,
        Description = entity.Description,
        TargetId = entity.TargetId,
        HttpMethod = entity.HttpMethod,
        RequestPath = entity.RequestPath,
        RequestData = entity.RequestData,
        StatusCode = entity.StatusCode,
        ClientIp = entity.ClientIp,
        UserAgent = entity.UserAgent,
        Duration = entity.Duration,
        OperatedAt = entity.OperatedAt,
    };
}
