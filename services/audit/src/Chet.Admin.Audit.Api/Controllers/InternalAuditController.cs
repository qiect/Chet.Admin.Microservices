using Chet.Admin.Audit.Application.Services;
using Chet.Admin.Audit.Contracts.Events;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Audit.Api.Controllers;

/// <summary>
/// 服务间内部接口：为 Dashboard 提供统计、趋势与最近日志聚合，不经网关暴露。
/// </summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("internal/audit/dashboard")]
[AllowAnonymous]
public sealed class InternalAuditController : ControllerBase
{
    private readonly AuditLogService _auditLogService;

    public InternalAuditController(AuditLogService auditLogService)
    {
        _auditLogService = auditLogService;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<AuditDashboardSummaryDto>> GetSummary(CancellationToken cancellationToken)
        => Ok(await _auditLogService.GetDashboardSummaryAsync(cancellationToken));

    [HttpGet("trend")]
    public async Task<ActionResult<AuditTrendDto>> GetTrend([FromQuery] int days = 7, CancellationToken cancellationToken = default)
        => Ok(await _auditLogService.GetTrendAsync(days, cancellationToken));

    [HttpGet("recent-logs")]
    public async Task<ActionResult<List<AuditRecentLogDto>>> GetRecentLogs([FromQuery] int count = 10, CancellationToken cancellationToken = default)
        => Ok(await _auditLogService.GetRecentLogsAsync(count, cancellationToken));
}
