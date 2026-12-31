using Chet.Admin.BuildingBlocks.Application.Common;

namespace Chet.Admin.Audit.Application.Contracts;

public class AuditLogDto
{
    public int Id { get; set; }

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

    public DateTime OperatedAt { get; set; }
}

public class AuditLogPagedRequest : PagedRequest
{
    public int? UserId { get; set; }

    public string? Module { get; set; }

    public string? Action { get; set; }

    public DateTime? StartTime { get; set; }

    public DateTime? EndTime { get; set; }
}
