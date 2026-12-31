using Asp.Versioning;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.BuildingBlocks.Web.Security;
using Chet.Admin.Identity.Application.Contracts;
using Chet.Admin.Identity.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Identity.Api.Controllers;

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

    [HttpGet]
    [RequirePermission("system:user:list")]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _userService.GetAllAsync(cancellationToken), "Users retrieved successfully"));

    [HttpGet("paged")]
    [RequirePermission("system:user:list")]
    public async Task<IActionResult> GetPaged([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, [FromQuery] string? keyword = null, CancellationToken cancellationToken = default)
    {
        var result = await _userService.GetPagedAsync(new PagedRequest { PageNumber = pageNumber, PageSize = pageSize, Keyword = keyword }, cancellationToken);
        return Ok(PaginatedResponse<UserDto>.Ok(result.Items, result.Metadata.TotalCount, result.Metadata.PageNumber, result.Metadata.PageSize, "Users retrieved successfully"));
    }

    [HttpGet("{id}")]
    [RequirePermission("system:user:list")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _userService.GetByIdAsync(id, cancellationToken), "User retrieved successfully"));

    [HttpPost]
    [RequirePermission("system:user:create")]
    public async Task<IActionResult> Create([FromBody] UserCreateDto dto, CancellationToken cancellationToken)
    {
        var user = await _userService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, ApiResponse.Ok(user, "User created successfully", StatusCodes.Status201Created));
    }

    [HttpPut("{id}")]
    [RequirePermission("system:user:update")]
    public async Task<IActionResult> Update(int id, [FromBody] UserUpdateDto dto, CancellationToken cancellationToken)
    {
        await _userService.UpdateAsync(id, dto, cancellationToken);
        return Ok(ApiResponse.NoContent("User updated successfully"));
    }

    [HttpDelete("{id}")]
    [RequirePermission("system:user:delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _userService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.NoContent("User deleted successfully"));
    }

    [HttpPost("{id}/roles")]
    [RequirePermission("system:user:update")]
    public async Task<IActionResult> AssignRoles(int id, [FromBody] List<int> roleIds, CancellationToken cancellationToken)
    {
        await _userService.AssignRolesAsync(id, roleIds ?? [], cancellationToken);
        return Ok(ApiResponse.Ok(null, "Roles assigned successfully"));
    }

    [HttpPost("{id}/unlock")]
    [RequirePermission("system:user:update")]
    public async Task<IActionResult> Unlock(int id, CancellationToken cancellationToken)
    {
        await _userService.UnlockAsync(id, cancellationToken);
        return Ok(ApiResponse.Ok(null, "User unlocked successfully"));
    }
}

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

    [HttpGet]
    [RequirePermission("system:online:list")]
    public IActionResult GetOnlineUsers()
        => Ok(ApiResponse.Ok(_onlineUserService.GetOnlineUsers(), "Online users retrieved successfully"));

    [HttpDelete("{userId}")]
    [RequirePermission("system:online:force-offline")]
    public async Task<IActionResult> ForceOffline(int userId, CancellationToken cancellationToken)
    {
        _onlineUserService.ForceOffline(userId);
        await _userService.ForceOfflineAsync(userId, cancellationToken);
        return Ok(ApiResponse.Ok(null, "User forced offline successfully"));
    }
}
