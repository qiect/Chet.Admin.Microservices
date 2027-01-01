using Chet.Admin.Identity.Application.Services;
using Chet.Admin.Identity.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Identity.Api.Controllers;

/// <summary>
/// 服务间内部接口：用户基础信息、统计、数据权限用户过滤与令牌版本失效，不经网关暴露。
/// </summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("internal/users")]
[AllowAnonymous]
public sealed class InternalUsersController : ControllerBase
{
    private readonly UserService _userService;

    public InternalUsersController(UserService userService)
    {
        _userService = userService;
    }

    [HttpGet("{userId:int}/basic")]
    public async Task<ActionResult<UserBasicDto>> GetBasic(int userId, CancellationToken cancellationToken)
    {
        var basic = await _userService.GetInternalBasicAsync(userId, cancellationToken);
        return basic is null ? NotFound() : Ok(basic);
    }

    [HttpGet("count")]
    public async Task<ActionResult<UserStatsDto>> GetCount(CancellationToken cancellationToken)
        => Ok(new UserStatsDto(await _userService.GetCountAsync(cancellationToken)));

    [HttpPost("ids-by-filter")]
    public async Task<ActionResult<List<int>>> GetIdsByFilter([FromBody] UserIdFilterRequest request, CancellationToken cancellationToken)
        => Ok(await _userService.GetUserIdsByFilterAsync(request.CurrentUserId, request.DepartmentIds ?? [], request.IncludeSelf, cancellationToken));

    [HttpPost("token-version/bump")]
    public async Task<IActionResult> BumpTokenVersion([FromBody] BumpTokenVersionRequest request, CancellationToken cancellationToken)
    {
        await _userService.BumpTokenVersionsAsync(request.UserIds, request.All, cancellationToken);
        return NoContent();
    }
}
