using Chet.Admin.BuildingBlocks;

namespace Chet.Admin.Audit.Domain;

/// <summary>
/// 操作审计日志实体（由各服务通过事件上报后落库）。
/// </summary>
public sealed class AuditLog : Entity<int>
{
    public int UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public string Module { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string? TargetId { get; set; }

    public string HttpMethod { get; set; } = string.Empty;

    public string RequestPath { get; set; } = string.Empty;

    public string? RequestData { get; set; }

    public int StatusCode { get; set; }

    public string ClientIp { get; set; } = string.Empty;

    public string? UserAgent { get; set; }

    public long Duration { get; set; }

    public DateTime OperatedAt { get; set; } = DateTime.UtcNow;

    public void AssignId(int id) => Id = id;
}
