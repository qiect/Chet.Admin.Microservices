using Asp.Versioning;
using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.Authorization.Application.Contracts;
using Chet.Admin.Authorization.Application.Services;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.BuildingBlocks.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Authorization.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public sealed class RolesController : ControllerBase
{
    private readonly RoleService _roleService;

    public RolesController(RoleService roleService)
    {
        _roleService = roleService;
    }

    [HttpGet]
    [RequirePermission("system:role:list")]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _roleService.GetAllAsync(cancellationToken), "Roles retrieved successfully"));

    [HttpGet("paged")]
    [RequirePermission("system:role:list")]
    public async Task<IActionResult> GetPaged([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, [FromQuery] string? keyword = null, CancellationToken cancellationToken = default)
    {
        var result = await _roleService.GetPagedAsync(new PagedRequest { PageNumber = pageNumber, PageSize = pageSize, Keyword = keyword }, cancellationToken);
        return Ok(PaginatedResponse<RoleDto>.Ok(result.Items, result.Metadata.TotalCount, result.Metadata.PageNumber, result.Metadata.PageSize, "Roles retrieved successfully"));
    }

    [HttpGet("{id}")]
    [RequirePermission("system:role:list")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _roleService.GetByIdAsync(id, cancellationToken), "Role retrieved successfully"));

    [HttpPost]
    [RequirePermission("system:role:create")]
    public async Task<IActionResult> Create([FromBody] RoleCreateDto dto, CancellationToken cancellationToken)
    {
        var role = await _roleService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = role.Id }, ApiResponse.Ok(role, "Role created successfully", StatusCodes.Status201Created));
    }

    [HttpPut("{id}")]
    [RequirePermission("system:role:update")]
    public async Task<IActionResult> Update(int id, [FromBody] RoleUpdateDto dto, CancellationToken cancellationToken)
    {
        await _roleService.UpdateAsync(id, dto, cancellationToken);
        return Ok(ApiResponse.NoContent("Role updated successfully"));
    }

    [HttpDelete("{id}")]
    [RequirePermission("system:role:delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _roleService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.NoContent("Role deleted successfully"));
    }

    [HttpGet("{id}/menus")]
    [RequirePermission("system:role:list")]
    public async Task<IActionResult> GetRoleMenus(int id, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _roleService.GetRoleMenusAsync(id, cancellationToken), "Role menus retrieved successfully"));

    [HttpPost("{id}/menus")]
    [RequirePermission("system:role:update")]
    public async Task<IActionResult> AssignMenus(int id, [FromBody] List<int> menuIds, CancellationToken cancellationToken)
    {
        await _roleService.AssignMenusAsync(id, menuIds ?? [], cancellationToken);
        return Ok(ApiResponse.Ok(null, "Menus assigned successfully"));
    }

    [HttpPut("{id}/data-scope")]
    [RequirePermission("system:role:update")]
    public async Task<IActionResult> UpdateDataScope(int id, [FromBody] UpdateDataScopeDto dto, CancellationToken cancellationToken)
    {
        await _roleService.UpdateDataScopeAsync(id, dto.DataScope, dto.CustomDeptIds, cancellationToken);
        return Ok(ApiResponse.Ok(null, "Data scope updated successfully"));
    }
}

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public sealed class MenusController : ControllerBase
{
    private readonly MenuService _menuService;
    private readonly ICurrentUser _currentUser;

    public MenusController(MenuService menuService, ICurrentUser currentUser)
    {
        _menuService = menuService;
        _currentUser = currentUser;
    }

    [HttpGet]
    [RequirePermission("system:menu:list")]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _menuService.GetAllAsync(cancellationToken), "Menus retrieved successfully"));

    [HttpGet("tree")]
    [RequirePermission("system:menu:list")]
    public async Task<IActionResult> GetTree(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _menuService.GetTreeAsync(cancellationToken), "Menu tree retrieved successfully"));

    [HttpGet("my-tree")]
    public async Task<IActionResult> GetMyTree(CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        return Ok(ApiResponse.Ok(await _menuService.GetMyTreeAsync(userId, cancellationToken), "User menus retrieved successfully"));
    }

    [HttpGet("paged")]
    [RequirePermission("system:menu:list")]
    public async Task<IActionResult> GetPaged([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, [FromQuery] string? keyword = null, CancellationToken cancellationToken = default)
    {
        var result = await _menuService.GetPagedAsync(new PagedRequest { PageNumber = pageNumber, PageSize = pageSize, Keyword = keyword }, cancellationToken);
        return Ok(PaginatedResponse<MenuDto>.Ok(result.Items, result.Metadata.TotalCount, result.Metadata.PageNumber, result.Metadata.PageSize, "Menus retrieved successfully"));
    }

    [HttpGet("{id}")]
    [RequirePermission("system:menu:list")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _menuService.GetByIdAsync(id, cancellationToken), "Menu retrieved successfully"));

    [HttpPost]
    [RequirePermission("system:menu:create")]
    public async Task<IActionResult> Create([FromBody] MenuCreateDto dto, CancellationToken cancellationToken)
    {
        var menu = await _menuService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = menu.Id }, ApiResponse.Ok(menu, "Menu created successfully", StatusCodes.Status201Created));
    }

    [HttpPut("{id}")]
    [RequirePermission("system:menu:update")]
    public async Task<IActionResult> Update(int id, [FromBody] MenuUpdateDto dto, CancellationToken cancellationToken)
    {
        await _menuService.UpdateAsync(id, dto, cancellationToken);
        return Ok(ApiResponse.NoContent("Menu updated successfully"));
    }

    [HttpDelete("{id}")]
    [RequirePermission("system:menu:delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _menuService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.NoContent("Menu deleted successfully"));
    }
}
