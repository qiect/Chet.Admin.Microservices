using Asp.Versioning;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.BuildingBlocks.Web.Security;
using Chet.Admin.Organization.Application.Contracts;
using Chet.Admin.Organization.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Organization.Api.Controllers;

/// <summary>
/// 部门管理接口：部门 CRUD、部门树与数据权限过滤。
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public sealed class DepartmentsController : ControllerBase
{
    private readonly DepartmentService _departmentService;

    public DepartmentsController(DepartmentService departmentService)
    {
        _departmentService = departmentService;
    }

    /// <summary>
    /// 获取当前数据范围内的部门列表。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet]
    [RequirePermission("system:dept:list")]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _departmentService.GetAllAsync(cancellationToken), "Departments retrieved successfully"));

    /// <summary>
    /// 获取当前数据范围内的部门树。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("tree")]
    [RequirePermission("system:dept:list")]
    public async Task<IActionResult> GetTree(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _departmentService.GetTreeAsync(cancellationToken), "Department tree retrieved successfully"));

    /// <summary>
    /// 分页查询部门。
    /// </summary>
    /// <param name="pageNumber">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="keyword">按编码、名称或负责人模糊搜索。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("paged")]
    [RequirePermission("system:dept:list")]
    public async Task<IActionResult> GetPaged(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? keyword = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _departmentService.GetPagedAsync(new PagedRequest { PageNumber = pageNumber, PageSize = pageSize, Keyword = keyword }, cancellationToken);
        return Ok(PaginatedResponse<DepartmentDto>.Ok(result.Items, result.Metadata.TotalCount, result.Metadata.PageNumber, result.Metadata.PageSize, "Departments retrieved successfully"));
    }

    /// <summary>
    /// 获取部门详情。
    /// </summary>
    /// <param name="id">部门 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("{id}")]
    [RequirePermission("system:dept:list")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _departmentService.GetByIdAsync(id, cancellationToken), "Department retrieved successfully"));

    /// <summary>
    /// 创建部门。
    /// </summary>
    /// <remarks>部门编码重复返回 400；父部门超出数据范围返回 400。</remarks>
    /// <param name="dto">创建部门请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost]
    [RequirePermission("system:dept:create")]
    public async Task<IActionResult> Create([FromBody] DepartmentCreateDto dto, CancellationToken cancellationToken)
    {
        var created = await _departmentService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, ApiResponse.Ok(created, "Department created successfully", StatusCodes.Status201Created));
    }

    /// <summary>
    /// 更新部门。
    /// </summary>
    /// <param name="id">部门 ID。</param>
    /// <param name="dto">更新部门请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPut("{id}")]
    [RequirePermission("system:dept:update")]
    public async Task<IActionResult> Update(int id, [FromBody] DepartmentUpdateDto dto, CancellationToken cancellationToken)
    {
        await _departmentService.UpdateAsync(id, dto, cancellationToken);
        return Ok(ApiResponse.NoContent("Department updated successfully"));
    }

    /// <summary>
    /// 删除部门。
    /// </summary>
    /// <remarks>存在子部门时返回 400。</remarks>
    /// <param name="id">部门 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpDelete("{id}")]
    [RequirePermission("system:dept:delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _departmentService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.NoContent("Department deleted successfully"));
    }
}
