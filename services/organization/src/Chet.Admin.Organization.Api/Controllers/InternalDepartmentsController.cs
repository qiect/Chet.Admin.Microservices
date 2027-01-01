using Chet.Admin.Organization.Application.Services;
using Chet.Admin.Organization.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Organization.Api.Controllers;

/// <summary>
/// 服务间内部接口：不经网关暴露，仅供应内部目录/统计查询。
/// </summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("internal/departments")]
[AllowAnonymous]
public sealed class InternalDepartmentsController : ControllerBase
{
    private readonly DepartmentService _departmentService;

    public InternalDepartmentsController(DepartmentService departmentService)
    {
        _departmentService = departmentService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DepartmentInternalDto>>> GetAll(CancellationToken cancellationToken)
        => Ok(await _departmentService.GetAllInternalAsync(cancellationToken));

    [HttpGet("count")]
    public async Task<ActionResult<OrganizationStatsDto>> GetCount(CancellationToken cancellationToken)
        => Ok(new OrganizationStatsDto(await _departmentService.GetCountAsync(cancellationToken)));
}
