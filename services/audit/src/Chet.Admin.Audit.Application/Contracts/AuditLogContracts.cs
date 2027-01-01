using Chet.Admin.BuildingBlocks.Application.Common;

namespace Chet.Admin.Audit.Application.Contracts;

/// <summary>
/// 操作日志。
/// </summary>
public class AuditLogDto
{
    /// <summary>日志 ID。</summary>
    public int Id { get; set; }

    /// <summary>操作人 ID。</summary>
    public int UserId { get; set; }

    /// <summary>操作人用户名。</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>操作动作。</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>业务模块。</summary>
    public string Module { get; set; } = string.Empty;

    /// <summary>操作描述。</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>操作对象 ID。</summary>
    public string? TargetId { get; set; }

    /// <summary>HTTP 方法。</summary>
    public string HttpMethod { get; set; } = string.Empty;

    /// <summary>请求路径。</summary>
    public string RequestPath { get; set; } = string.Empty;

    /// <summary>脱敏后的请求数据。</summary>
    public string? RequestData { get; set; }

    /// <summary>响应状态码。</summary>
    public int StatusCode { get; set; }

    /// <summary>客户端 IP。</summary>
    public string ClientIp { get; set; } = string.Empty;

    /// <summary>客户端 User-Agent。</summary>
    public string? UserAgent { get; set; }

    /// <summary>耗时（毫秒）。</summary>
    public long Duration { get; set; }

    /// <summary>操作时间（UTC）。</summary>
    public DateTime OperatedAt { get; set; }
}

/// <summary>
/// 操作日志分页查询请求。
/// </summary>
public class AuditLogPagedRequest : PagedRequest
{
    /// <summary>按操作人 ID 过滤。</summary>
    public int? UserId { get; set; }

    /// <summary>按业务模块过滤。</summary>
    public string? Module { get; set; }

    /// <summary>按操作动作过滤。</summary>
    public string? Action { get; set; }

    /// <summary>开始时间（UTC）。</summary>
    public DateTime? StartTime { get; set; }

    /// <summary>结束时间（UTC）。</summary>
    public DateTime? EndTime { get; set; }
}
