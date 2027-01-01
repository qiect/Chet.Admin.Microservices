using Asp.Versioning;
using Chet.Admin.Audit.Application.Contracts;
using Chet.Admin.Audit.Application.Services;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.BuildingBlocks.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Audit.Api.Controllers;

/// <summary>
/// 操作日志接口：数据权限范围内的分页查询与按时间清理。
/// </summary>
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

    /// <summary>
    /// 分页查询操作日志。
    /// </summary>
    /// <remarks>按当前用户的数据权限范围过滤，按操作时间倒序返回。</remarks>
    /// <param name="pageNumber">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="keyword">按用户名、描述或请求路径模糊搜索。</param>
    /// <param name="userId">按操作人 ID 过滤。</param>
    /// <param name="module">按业务模块过滤。</param>
    /// <param name="action">按操作动作过滤。</param>
    /// <param name="startTime">开始时间（UTC）。</param>
    /// <param name="endTime">结束时间（UTC）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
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

    /// <summary>
    /// 清理指定时间之前的操作日志。
    /// </summary>
    /// <param name="before">截止时间，删除 operatedAt 早于该时间的日志。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpDelete("clear")]
    [RequirePermission("system:audit:clear")]
    public async Task<IActionResult> ClearAuditLogs([FromQuery] DateTime before, CancellationToken cancellationToken)
    {
        await _auditLogService.ClearBeforeAsync(before, cancellationToken);
        return Ok(ApiResponse.Ok(null, "Audit logs cleared successfully"));
    }
}
