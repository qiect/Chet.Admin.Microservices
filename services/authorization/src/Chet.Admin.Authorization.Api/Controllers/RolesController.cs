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

/// <summary>
/// 角色管理接口：角色 CRUD、菜单分配与数据权限设置。
/// </summary>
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

    /// <summary>
    /// 获取全部角色。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet]
    [RequirePermission("system:role:list")]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _roleService.GetAllAsync(cancellationToken), "Roles retrieved successfully"));

    /// <summary>
    /// 分页查询角色。
    /// </summary>
    /// <param name="pageNumber">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="keyword">按角色编码或名称模糊搜索。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("paged")]
    [RequirePermission("system:role:list")]
    public async Task<IActionResult> GetPaged([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, [FromQuery] string? keyword = null, CancellationToken cancellationToken = default)
    {
        var result = await _roleService.GetPagedAsync(new PagedRequest { PageNumber = pageNumber, PageSize = pageSize, Keyword = keyword }, cancellationToken);
        return Ok(PaginatedResponse<RoleDto>.Ok(result.Items, result.Metadata.TotalCount, result.Metadata.PageNumber, result.Metadata.PageSize, "Roles retrieved successfully"));
    }

    /// <summary>
    /// 获取角色详情。
    /// </summary>
    /// <param name="id">角色 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("{id}")]
    [RequirePermission("system:role:list")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _roleService.GetByIdAsync(id, cancellationToken), "Role retrieved successfully"));

    /// <summary>
    /// 创建角色。
    /// </summary>
    /// <remarks>角色编码重复返回 400；初始数据权限为 Self。</remarks>
    /// <param name="dto">创建角色请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost]
    [RequirePermission("system:role:create")]
    public async Task<IActionResult> Create([FromBody] RoleCreateDto dto, CancellationToken cancellationToken)
    {
        var role = await _roleService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = role.Id }, ApiResponse.Ok(role, "Role created successfully", StatusCodes.Status201Created));
    }

    /// <summary>
    /// 更新角色。
    /// </summary>
    /// <remarks>数据范围变更、禁用或改码会使角色下用户令牌失效。</remarks>
    /// <param name="id">角色 ID。</param>
    /// <param name="dto">更新角色请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPut("{id}")]
    [RequirePermission("system:role:update")]
    public async Task<IActionResult> Update(int id, [FromBody] RoleUpdateDto dto, CancellationToken cancellationToken)
    {
        await _roleService.UpdateAsync(id, dto, cancellationToken);
        return Ok(ApiResponse.NoContent("Role updated successfully"));
    }

    /// <summary>
    /// 删除角色。
    /// </summary>
    /// <remarks>同时删除角色菜单、数据权限与用户关联，并使相关用户令牌失效。</remarks>
    /// <param name="id">角色 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpDelete("{id}")]
    [RequirePermission("system:role:delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _roleService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.NoContent("Role deleted successfully"));
    }

    /// <summary>
    /// 获取角色已分配的菜单。
    /// </summary>
    /// <param name="id">角色 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("{id}/menus")]
    [RequirePermission("system:role:list")]
    public async Task<IActionResult> GetRoleMenus(int id, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _roleService.GetRoleMenusAsync(id, cancellationToken), "Role menus retrieved successfully"));

    /// <summary>
    /// 重置角色菜单。
    /// </summary>
    /// <remarks>使相关用户令牌失效。</remarks>
    /// <param name="id">角色 ID。</param>
    /// <param name="menuIds">菜单 ID 列表。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost("{id}/menus")]
    [RequirePermission("system:role:update")]
    public async Task<IActionResult> AssignMenus(int id, [FromBody] List<int> menuIds, CancellationToken cancellationToken)
    {
        await _roleService.AssignMenusAsync(id, menuIds ?? [], cancellationToken);
        return Ok(ApiResponse.Ok(null, "Menus assigned successfully"));
    }

    /// <summary>
    /// 更新角色数据权限。
    /// </summary>
    /// <remarks>支持 All、Self、Dept、DeptAndChild、Custom；Custom 至少选择一个部门。</remarks>
    /// <param name="id">角色 ID。</param>
    /// <param name="dto">数据权限配置。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPut("{id}/data-scope")]
    [RequirePermission("system:role:update")]
    public async Task<IActionResult> UpdateDataScope(int id, [FromBody] UpdateDataScopeDto dto, CancellationToken cancellationToken)
    {
        await _roleService.UpdateDataScopeAsync(id, dto.DataScope, dto.CustomDeptIds, cancellationToken);
        return Ok(ApiResponse.Ok(null, "Data scope updated successfully"));
    }
}

/// <summary>
/// 菜单管理接口：菜单 CRUD、菜单树与当前用户菜单。
/// </summary>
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

    /// <summary>
    /// 获取全部菜单。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet]
    [RequirePermission("system:menu:list")]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _menuService.GetAllAsync(cancellationToken), "Menus retrieved successfully"));

    /// <summary>
    /// 获取完整菜单树。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("tree")]
    [RequirePermission("system:menu:list")]
    public async Task<IActionResult> GetTree(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _menuService.GetTreeAsync(cancellationToken), "Menu tree retrieved successfully"));

    /// <summary>
    /// 获取当前用户角色对应的菜单树。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("my-tree")]
    public async Task<IActionResult> GetMyTree(CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        return Ok(ApiResponse.Ok(await _menuService.GetMyTreeAsync(userId, cancellationToken), "User menus retrieved successfully"));
    }

    /// <summary>
    /// 分页查询菜单。
    /// </summary>
    /// <param name="pageNumber">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="keyword">按菜单名称或路径模糊搜索。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("paged")]
    [RequirePermission("system:menu:list")]
    public async Task<IActionResult> GetPaged([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, [FromQuery] string? keyword = null, CancellationToken cancellationToken = default)
    {
        var result = await _menuService.GetPagedAsync(new PagedRequest { PageNumber = pageNumber, PageSize = pageSize, Keyword = keyword }, cancellationToken);
        return Ok(PaginatedResponse<MenuDto>.Ok(result.Items, result.Metadata.TotalCount, result.Metadata.PageNumber, result.Metadata.PageSize, "Menus retrieved successfully"));
    }

    /// <summary>
    /// 获取菜单详情。
    /// </summary>
    /// <param name="id">菜单 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("{id}")]
    [RequirePermission("system:menu:list")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _menuService.GetByIdAsync(id, cancellationToken), "Menu retrieved successfully"));

    /// <summary>
    /// 创建菜单。
    /// </summary>
    /// <remarks>类型支持 Directory、Menu、Button。</remarks>
    /// <param name="dto">创建菜单请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost]
    [RequirePermission("system:menu:create")]
    public async Task<IActionResult> Create([FromBody] MenuCreateDto dto, CancellationToken cancellationToken)
    {
        var menu = await _menuService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = menu.Id }, ApiResponse.Ok(menu, "Menu created successfully", StatusCodes.Status201Created));
    }

    /// <summary>
    /// 更新菜单。
    /// </summary>
    /// <param name="id">菜单 ID。</param>
    /// <param name="dto">更新菜单请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPut("{id}")]
    [RequirePermission("system:menu:update")]
    public async Task<IActionResult> Update(int id, [FromBody] MenuUpdateDto dto, CancellationToken cancellationToken)
    {
        await _menuService.UpdateAsync(id, dto, cancellationToken);
        return Ok(ApiResponse.NoContent("Menu updated successfully"));
    }

    /// <summary>
    /// 删除菜单。
    /// </summary>
    /// <remarks>同时删除菜单角色关联并使相关用户令牌失效。</remarks>
    /// <param name="id">菜单 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpDelete("{id}")]
    [RequirePermission("system:menu:delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _menuService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.NoContent("Menu deleted successfully"));
    }
}
