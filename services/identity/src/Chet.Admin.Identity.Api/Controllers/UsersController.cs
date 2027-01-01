using Asp.Versioning;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.BuildingBlocks.Web.Security;
using Chet.Admin.Identity.Application.Contracts;
using Chet.Admin.Identity.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Identity.Api.Controllers;

/// <summary>
/// 用户管理接口：查询、创建、更新、删除、角色分配与登录解锁。
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public sealed class UsersController : ControllerBase
{
    private readonly UserService _userService;

    public UsersController(UserService userService)
    {
        _userService = userService;
    }

    /// <summary>
    /// 获取当前数据范围内的全部用户。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet]
    [RequirePermission("system:user:list")]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _userService.GetAllAsync(cancellationToken), "Users retrieved successfully"));

    /// <summary>
    /// 分页查询用户。
    /// </summary>
    /// <param name="pageNumber">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="keyword">按姓名或邮箱模糊搜索。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("paged")]
    [RequirePermission("system:user:list")]
    public async Task<IActionResult> GetPaged([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, [FromQuery] string? keyword = null, CancellationToken cancellationToken = default)
    {
        var result = await _userService.GetPagedAsync(new PagedRequest { PageNumber = pageNumber, PageSize = pageSize, Keyword = keyword }, cancellationToken);
        return Ok(PaginatedResponse<UserDto>.Ok(result.Items, result.Metadata.TotalCount, result.Metadata.PageNumber, result.Metadata.PageSize, "Users retrieved successfully"));
    }

    /// <summary>
    /// 获取用户详情。
    /// </summary>
    /// <param name="id">用户 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("{id}")]
    [RequirePermission("system:user:list")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _userService.GetByIdAsync(id, cancellationToken), "User retrieved successfully"));

    /// <summary>
    /// 创建用户。
    /// </summary>
    /// <remarks>新用户默认需要强制修改密码，并写入 UserRegisteredIntegrationEvent 事件。</remarks>
    /// <param name="dto">创建用户请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost]
    [RequirePermission("system:user:create")]
    public async Task<IActionResult> Create([FromBody] UserCreateDto dto, CancellationToken cancellationToken)
    {
        var user = await _userService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, ApiResponse.Ok(user, "User created successfully", StatusCodes.Status201Created));
    }

    /// <summary>
    /// 更新用户。
    /// </summary>
    /// <param name="id">用户 ID。</param>
    /// <param name="dto">更新用户请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPut("{id}")]
    [RequirePermission("system:user:update")]
    public async Task<IActionResult> Update(int id, [FromBody] UserUpdateDto dto, CancellationToken cancellationToken)
    {
        await _userService.UpdateAsync(id, dto, cancellationToken);
        return Ok(ApiResponse.NoContent("User updated successfully"));
    }

    /// <summary>
    /// 删除用户。
    /// </summary>
    /// <remarks>不允许删除当前登录用户。</remarks>
    /// <param name="id">用户 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpDelete("{id}")]
    [RequirePermission("system:user:delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _userService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.NoContent("User deleted successfully"));
    }

    /// <summary>
    /// 分配用户角色。
    /// </summary>
    /// <remarks>重置用户角色并使该用户已有令牌失效。</remarks>
    /// <param name="id">用户 ID。</param>
    /// <param name="roleIds">角色 ID 列表。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost("{id}/roles")]
    [RequirePermission("system:user:update")]
    public async Task<IActionResult> AssignRoles(int id, [FromBody] List<int> roleIds, CancellationToken cancellationToken)
    {
        await _userService.AssignRolesAsync(id, roleIds ?? [], cancellationToken);
        return Ok(ApiResponse.Ok(null, "Roles assigned successfully"));
    }

    /// <summary>
    /// 解锁用户。
    /// </summary>
    /// <remarks>清除登录失败次数与锁定时间。</remarks>
    /// <param name="id">用户 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost("{id}/unlock")]
    [RequirePermission("system:user:update")]
    public async Task<IActionResult> Unlock(int id, CancellationToken cancellationToken)
    {
        await _userService.UnlockAsync(id, cancellationToken);
        return Ok(ApiResponse.Ok(null, "User unlocked successfully"));
    }
}

/// <summary>
/// 在线用户接口：查询当前在线用户与强制下线。
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public sealed class OnlineUsersController : ControllerBase
{
    private readonly OnlineUserService _onlineUserService;
    private readonly UserService _userService;

    public OnlineUsersController(OnlineUserService onlineUserService, UserService userService)
    {
        _onlineUserService = onlineUserService;
        _userService = userService;
    }

    /// <summary>
    /// 获取在线用户列表。
    /// </summary>
    /// <remarks>仅返回最近 30 分钟内有活动的用户。</remarks>
    [HttpGet]
    [RequirePermission("system:online:list")]
    public IActionResult GetOnlineUsers()
        => Ok(ApiResponse.Ok(_onlineUserService.GetOnlineUsers(), "Online users retrieved successfully"));

    /// <summary>
    /// 强制用户下线。
    /// </summary>
    /// <remarks>将用户加入黑名单并递增 token_version。</remarks>
    /// <param name="userId">用户 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpDelete("{userId}")]
    [RequirePermission("system:online:force-offline")]
    public async Task<IActionResult> ForceOffline(int userId, CancellationToken cancellationToken)
    {
        _onlineUserService.ForceOffline(userId);
        await _userService.ForceOfflineAsync(userId, cancellationToken);
        return Ok(ApiResponse.Ok(null, "User forced offline successfully"));
    }
}
