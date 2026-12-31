using Chet.Admin.BuildingBlocks.Application.Messaging;

namespace Chet.Admin.Audit.Contracts.Events;

/// <summary>
/// 审计日志事件：各服务通过 Outbox 发布，Audit 服务消费后持久化为操作日志。
/// </summary>
public sealed record AuditLogRecordedIntegrationEvent : IntegrationEvent
{
    public int UserId { get; init; }

    public string UserName { get; init; } = string.Empty;

    public string Action { get; init; } = string.Empty;

    public string Module { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string? TargetId { get; init; }

    public string HttpMethod { get; init; } = string.Empty;

    public string RequestPath { get; init; } = string.Empty;

    public string? RequestData { get; init; }

    public int StatusCode { get; init; }

    public string ClientIp { get; init; } = string.Empty;

    public string? UserAgent { get; init; }

    public long Duration { get; init; }

    public DateTime OperatedAt { get; init; } = DateTime.UtcNow;
}

/// <summary>
/// Audit 服务提供给 Dashboard 的聚合统计。
/// </summary>
public sealed record AuditDashboardSummaryDto(int TodayLoginCount, int ActiveUserCount);

/// <summary>
/// Audit 服务提供给 Dashboard 的登录趋势项。
/// </summary>
public sealed record AuditTrendItemDto(string Date, int RegisterCount, int LoginCount);

/// <summary>
/// Audit 服务提供给 Dashboard 的趋势数据。
/// </summary>
public sealed record AuditTrendDto(IReadOnlyList<AuditTrendItemDto> Items);

/// <summary>
/// Audit 服务提供给 Dashboard 的最近日志项。
/// </summary>
public sealed record AuditRecentLogDto(
    int Id,
    string UserName,
    string Action,
    string Module,
    string Description,
    DateTime OperatedAt);
