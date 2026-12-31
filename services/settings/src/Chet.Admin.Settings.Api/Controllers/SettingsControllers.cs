using Asp.Versioning;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.BuildingBlocks.Web.Security;
using Chet.Admin.Settings.Application.Contracts;
using Chet.Admin.Settings.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Settings.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public sealed class DictionariesController : ControllerBase
{
    private readonly DictionaryService _dictionaryService;

    public DictionariesController(DictionaryService dictionaryService)
    {
        _dictionaryService = dictionaryService;
    }

    [HttpGet]
    [RequirePermission("system:dict:list")]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _dictionaryService.GetAllAsync(cancellationToken), "Dictionaries retrieved successfully"));

    [HttpGet("paged")]
    [RequirePermission("system:dict:list")]
    public async Task<IActionResult> GetPaged(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? keyword = null,
        [FromQuery] string? dictType = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _dictionaryService.GetPagedAsync(new PagedRequest { PageNumber = pageNumber, PageSize = pageSize, Keyword = keyword, DictType = dictType }, cancellationToken);
        return Ok(PaginatedResponse<DictionaryDto>.Ok(result.Items, result.Metadata.TotalCount, result.Metadata.PageNumber, result.Metadata.PageSize, "Dictionaries retrieved successfully"));
    }

    [HttpGet("type/{dictType}")]
    [RequirePermission("system:dict:list")]
    public async Task<IActionResult> GetByDictType(string dictType, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _dictionaryService.GetByDictTypeAsync(dictType, cancellationToken), "Dictionaries retrieved successfully"));

    [HttpGet("{id}")]
    [RequirePermission("system:dict:list")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _dictionaryService.GetByIdAsync(id, cancellationToken), "Dictionary retrieved successfully"));

    [HttpPost]
    [RequirePermission("system:dict:create")]
    public async Task<IActionResult> Create([FromBody] DictionaryCreateDto dto, CancellationToken cancellationToken)
    {
        var dict = await _dictionaryService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = dict.Id }, ApiResponse.Ok(dict, "Dictionary created successfully", StatusCodes.Status201Created));
    }

    [HttpPut("{id}")]
    [RequirePermission("system:dict:update")]
    public async Task<IActionResult> Update(int id, [FromBody] DictionaryUpdateDto dto, CancellationToken cancellationToken)
    {
        await _dictionaryService.UpdateAsync(id, dto, cancellationToken);
        return Ok(ApiResponse.NoContent("Dictionary updated successfully"));
    }

    [HttpDelete("{id}")]
    [RequirePermission("system:dict:delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _dictionaryService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.NoContent("Dictionary deleted successfully"));
    }

    [HttpGet("code/{code}")]
    [RequirePermission("system:dict:list")]
    public async Task<IActionResult> GetByCode(string code, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _dictionaryService.GetItemsByCodeAsync(code, cancellationToken), "Dictionary items retrieved successfully"));
}

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public sealed class DashboardController : ControllerBase
{
    private readonly DashboardService _dashboardService;

    public DashboardController(DashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet("stats")]
    [RequirePermission("dashboard:view")]
    public async Task<IActionResult> GetStats(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _dashboardService.GetStatsAsync(cancellationToken), "Dashboard stats retrieved successfully"));

    [HttpGet("trend")]
    [RequirePermission("dashboard:view")]
    public async Task<IActionResult> GetTrend([FromQuery] int days = 7, CancellationToken cancellationToken = default)
        => Ok(ApiResponse.Ok(await _dashboardService.GetTrendAsync(days, cancellationToken), "Dashboard trend retrieved successfully"));

    [HttpGet("recent-logs")]
    [RequirePermission("dashboard:view")]
    public async Task<IActionResult> GetRecentLogs([FromQuery] int count = 10, CancellationToken cancellationToken = default)
        => Ok(ApiResponse.Ok(await _dashboardService.GetRecentLogsAsync(count, cancellationToken), "Recent logs retrieved successfully"));
}
