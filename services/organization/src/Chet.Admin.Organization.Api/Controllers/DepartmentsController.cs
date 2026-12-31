using Asp.Versioning;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.BuildingBlocks.Web.Security;
using Chet.Admin.Organization.Application.Contracts;
using Chet.Admin.Organization.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Organization.Api.Controllers;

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

    [HttpGet]
    [RequirePermission("system:dept:list")]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _departmentService.GetAllAsync(cancellationToken), "Departments retrieved successfully"));

    [HttpGet("tree")]
    [RequirePermission("system:dept:list")]
    public async Task<IActionResult> GetTree(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _departmentService.GetTreeAsync(cancellationToken), "Department tree retrieved successfully"));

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

    [HttpGet("{id}")]
    [RequirePermission("system:dept:list")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _departmentService.GetByIdAsync(id, cancellationToken), "Department retrieved successfully"));

    [HttpPost]
    [RequirePermission("system:dept:create")]
    public async Task<IActionResult> Create([FromBody] DepartmentCreateDto dto, CancellationToken cancellationToken)
    {
        var created = await _departmentService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, ApiResponse.Ok(created, "Department created successfully", StatusCodes.Status201Created));
    }

    [HttpPut("{id}")]
    [RequirePermission("system:dept:update")]
    public async Task<IActionResult> Update(int id, [FromBody] DepartmentUpdateDto dto, CancellationToken cancellationToken)
    {
        await _departmentService.UpdateAsync(id, dto, cancellationToken);
        return Ok(ApiResponse.NoContent("Department updated successfully"));
    }

    [HttpDelete("{id}")]
    [RequirePermission("system:dept:delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _departmentService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.NoContent("Department deleted successfully"));
    }
}
