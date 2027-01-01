using Chet.Admin.Authorization.Application.Services;
using Chet.Admin.Authorization.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Authorization.Api.Controllers;

/// <summary>
/// 服务间内部接口：访问权限投影、用户角色分配、数据权限范围与统计，不经网关暴露。
/// </summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("internal")]
[AllowAnonymous]
public sealed class InternalAuthorizationController : ControllerBase
{
    private readonly AccessService _accessService;
    private readonly DataScopeService _dataScopeService;

    public InternalAuthorizationController(AccessService accessService, DataScopeService dataScopeService)
    {
        _accessService = accessService;
        _dataScopeService = dataScopeService;
    }

    [HttpGet("users/{userId:int}/access")]
    public async Task<ActionResult<UserAccessDto>> GetUserAccess(int userId, CancellationToken cancellationToken)
        => Ok(await _accessService.GetUserAccessAsync(userId, cancellationToken));

    [HttpPost("users/roles/batch")]
    public async Task<ActionResult<List<UserRolesDto>>> GetUsersRoles([FromBody] IReadOnlyCollection<int> userIds, CancellationToken cancellationToken)
        => Ok(await _accessService.GetUsersRolesAsync(userIds ?? [], cancellationToken));

    [HttpGet("roles")]
    public async Task<ActionResult<List<RoleSummaryDto>>> GetRoles(CancellationToken cancellationToken)
        => Ok(await _accessService.GetRolesAsync(cancellationToken));

    [HttpPut("users/{userId:int}/roles")]
    public async Task<IActionResult> AssignUserRoles(int userId, [FromBody] AssignUserRolesRequest request, CancellationToken cancellationToken)
    {
        await _accessService.AssignRolesAsync(userId, request.RoleIds ?? [], cancellationToken);
        return NoContent();
    }

    [HttpDelete("users/{userId:int}/roles")]
    public async Task<IActionResult> RemoveUserRoles(int userId, CancellationToken cancellationToken)
    {
        await _accessService.RemoveUserRolesAsync(userId, cancellationToken);
        return NoContent();
    }

    [HttpGet("users/{userId:int}/data-scope")]
    public async Task<ActionResult<DataScopeDto>> GetDataScope(int userId, [FromQuery] int? departmentId, CancellationToken cancellationToken)
        => Ok(await _dataScopeService.ResolveAsync(userId, departmentId, cancellationToken));

    [HttpGet("stats")]
    public async Task<ActionResult<AuthorizationStatsDto>> GetStats(CancellationToken cancellationToken)
        => Ok(await _accessService.GetStatsAsync(cancellationToken));
}
