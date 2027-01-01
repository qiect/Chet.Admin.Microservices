using Asp.Versioning;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.BuildingBlocks.Web.Security;
using Chet.Admin.Settings.Application.Contracts;
using Chet.Admin.Settings.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Settings.Api.Controllers;

/// <summary>
/// 字典管理接口：字典类型与字典项维护、按类型编码查询启用项。
/// </summary>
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

    /// <summary>
    /// 获取全部字典。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet]
    [RequirePermission("system:dict:list")]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _dictionaryService.GetAllAsync(cancellationToken), "Dictionaries retrieved successfully"));

    /// <summary>
    /// 分页查询字典。
    /// </summary>
    /// <param name="pageNumber">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="keyword">按类型、名称、标签或值模糊匹配。</param>
    /// <param name="dictType">按字典类型精确过滤。</param>
    /// <param name="cancellationToken">取消令牌。</param>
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

    /// <summary>
    /// 按字典类型获取全部字典项。
    /// </summary>
    /// <param name="dictType">字典类型编码。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("type/{dictType}")]
    [RequirePermission("system:dict:list")]
    public async Task<IActionResult> GetByDictType(string dictType, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _dictionaryService.GetByDictTypeAsync(dictType, cancellationToken), "Dictionaries retrieved successfully"));

    /// <summary>
    /// 获取字典详情。
    /// </summary>
    /// <param name="id">字典 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("{id}")]
    [RequirePermission("system:dict:list")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _dictionaryService.GetByIdAsync(id, cancellationToken), "Dictionary retrieved successfully"));

    /// <summary>
    /// 创建字典项。
    /// </summary>
    /// <remarks>父项 parentId 为 0，子项挂载到父项 Id。</remarks>
    /// <param name="dto">创建字典项请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost]
    [RequirePermission("system:dict:create")]
    public async Task<IActionResult> Create([FromBody] DictionaryCreateDto dto, CancellationToken cancellationToken)
    {
        var dict = await _dictionaryService.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = dict.Id }, ApiResponse.Ok(dict, "Dictionary created successfully", StatusCodes.Status201Created));
    }

    /// <summary>
    /// 更新字典项。
    /// </summary>
    /// <param name="id">字典 ID。</param>
    /// <param name="dto">更新字典项请求。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPut("{id}")]
    [RequirePermission("system:dict:update")]
    public async Task<IActionResult> Update(int id, [FromBody] DictionaryUpdateDto dto, CancellationToken cancellationToken)
    {
        await _dictionaryService.UpdateAsync(id, dto, cancellationToken);
        return Ok(ApiResponse.NoContent("Dictionary updated successfully"));
    }

    /// <summary>
    /// 删除字典项。
    /// </summary>
    /// <param name="id">字典 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpDelete("{id}")]
    [RequirePermission("system:dict:delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _dictionaryService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.NoContent("Dictionary deleted successfully"));
    }

    /// <summary>
    /// 按字典类型编码获取启用的字典项。
    /// </summary>
    /// <param name="code">字典类型编码（dictType）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("code/{code}")]
    [RequirePermission("system:dict:list")]
    public async Task<IActionResult> GetByCode(string code, CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _dictionaryService.GetItemsByCodeAsync(code, cancellationToken), "Dictionary items retrieved successfully"));
}

/// <summary>
/// 仪表盘接口：聚合各服务内部统计与趋势数据。
/// </summary>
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

    /// <summary>
    /// 获取仪表盘统计指标。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("stats")]
    [RequirePermission("dashboard:view")]
    public async Task<IActionResult> GetStats(CancellationToken cancellationToken)
        => Ok(ApiResponse.Ok(await _dashboardService.GetStatsAsync(cancellationToken), "Dashboard stats retrieved successfully"));

    /// <summary>
    /// 获取仪表盘趋势数据。
    /// </summary>
    /// <param name="days">统计天数，范围 1-90。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("trend")]
    [RequirePermission("dashboard:view")]
    public async Task<IActionResult> GetTrend([FromQuery] int days = 7, CancellationToken cancellationToken = default)
        => Ok(ApiResponse.Ok(await _dashboardService.GetTrendAsync(days, cancellationToken), "Dashboard trend retrieved successfully"));

    /// <summary>
    /// 获取最近操作日志。
    /// </summary>
    /// <param name="count">返回条数，范围 1-100。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("recent-logs")]
    [RequirePermission("dashboard:view")]
    public async Task<IActionResult> GetRecentLogs([FromQuery] int count = 10, CancellationToken cancellationToken = default)
        => Ok(ApiResponse.Ok(await _dashboardService.GetRecentLogsAsync(count, cancellationToken), "Recent logs retrieved successfully"));
}
