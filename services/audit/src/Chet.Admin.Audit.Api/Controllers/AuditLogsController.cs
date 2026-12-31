using Asp.Versioning;
using Chet.Admin.Audit.Application.Contracts;
using Chet.Admin.Audit.Application.Services;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.BuildingBlocks.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Audit.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public sealed class AuditLogsController : ControllerBase
{
    private readonly AuditLogService _auditLogService;

    public AuditLogsController(AuditLogService auditLogService)
    {
        _auditLogService = auditLogService;
    }

    [HttpGet("paged")]
    [RequirePermission("system:audit:list")]
    public async Task<IActionResult> GetPagedAuditLogs(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? keyword = null,
        [FromQuery] int? userId = null,
        [FromQuery] string? module = null,
        [FromQuery] string? action = null,
        [FromQuery] DateTime? startTime = null,
        [FromQuery] DateTime? endTime = null,
        CancellationToken cancellationToken = default)
    {
        var request = new AuditLogPagedRequest
        {
            PageNumber = pageNumber,
            PageSize = pageSize,
            Keyword = keyword,
            UserId = userId,
            Module = module,
            Action = action,
            StartTime = startTime,
            EndTime = endTime,
        };
        var result = await _auditLogService.GetPagedAsync(request, cancellationToken);
        return Ok(PaginatedResponse<AuditLogDto>.Ok(result.Items, result.Metadata.TotalCount, result.Metadata.PageNumber, result.Metadata.PageSize, "Audit logs retrieved successfully"));
    }

    [HttpDelete("clear")]
    [RequirePermission("system:audit:clear")]
    public async Task<IActionResult> ClearAuditLogs([FromQuery] DateTime before, CancellationToken cancellationToken)
    {
        await _auditLogService.ClearBeforeAsync(before, cancellationToken);
        return Ok(ApiResponse.Ok(null, "Audit logs cleared successfully"));
    }
}
