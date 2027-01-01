using System.Security.Claims;
using Asp.Versioning;
using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.BuildingBlocks.Web.Security;
using Chet.Admin.Files.Application.Contracts;
using Chet.Admin.Files.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.Files.Api.Controllers;

/// <summary>
/// 文件管理接口：文件上传、列表、详情、下载、删除与签名 URL 生成。
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
public sealed class FilesController : ControllerBase
{
    private readonly FileService _fileService;
    private readonly ICurrentUser _currentUser;

    public FilesController(FileService fileService, ICurrentUser currentUser)
    {
        _fileService = fileService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// 分页查询文件列表。
    /// </summary>
    /// <param name="pageNumber">页码，从 1 开始。</param>
    /// <param name="pageSize">每页条数。</param>
    /// <param name="keyword">按文件名模糊搜索。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet]
    [RequirePermission("system:file:list")]
    public async Task<IActionResult> GetList(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? keyword = null,
        CancellationToken cancellationToken = default)
    {
        var (items, total) = await _fileService.GetListAsync(pageNumber, pageSize, keyword, cancellationToken);
        return Ok(ApiResponse.Ok(new { items, total }, "Files retrieved successfully"));
    }

    /// <summary>
    /// 上传文件。
    /// </summary>
    /// <remarks>单文件不超过 10MB，扩展名白名单并校验文件头签名；multipart/form-data 字段名为 file。</remarks>
    /// <param name="file">上传的文件。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpPost("upload")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [RequirePermission("system:file:upload")]
    public async Task<IActionResult> Upload(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(ApiResponse.Error("请选择文件", StatusCodes.Status400BadRequest));
        }

        await using var content = file.OpenReadStream();
        var result = await _fileService.UploadAsync(content, file.FileName, file.ContentType, file.Length, _currentUser.UserId, cancellationToken);
        return Ok(ApiResponse.Ok(result, "文件上传成功"));
    }

    /// <summary>
    /// 获取文件元数据。
    /// </summary>
    /// <param name="id">文件 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("{id:int}")]
    [RequirePermission("system:file:list")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var file = await _fileService.GetByIdAsync(id, cancellationToken);
        return file is null
            ? NotFound(ApiResponse.Error("文件不存在", StatusCodes.Status404NotFound))
            : Ok(ApiResponse.Ok(file, "File retrieved successfully"));
    }

    /// <summary>
    /// 为静态文件路径生成带签名的访问 URL。
    /// </summary>
    /// <remarks>返回带 expires 与 sig 参数的 URL，用于无法携带 Authorization 头的场景。</remarks>
    /// <param name="path">静态文件路径，形如 uploads/{storedName}。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("file-url")]
    [Authorize]
    public async Task<IActionResult> GetFileUrl([FromQuery] string? path, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return BadRequest(ApiResponse.Error("缺少文件路径", StatusCodes.Status400BadRequest));
        }

        // 只接受静态路径本身（uploads/<storedName>），防止携带旧签名串绕过校验
        var storedName = Path.GetFileName(path.Trim().Split('?')[0]);
        var file = await _fileService.GetByStoredNameAsync(storedName, cancellationToken);
        return file is null
            ? NotFound(ApiResponse.Error("文件不存在", StatusCodes.Status404NotFound))
            : Ok(ApiResponse.Ok(new { fileUrl = file.FileUrl }, "File url generated successfully"));
    }

    /// <summary>
    /// 下载文件原始内容。
    /// </summary>
    /// <param name="id">文件 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpGet("{id:int}/download")]
    [RequirePermission("system:file:list")]
    public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
    {
        var result = await _fileService.DownloadAsync(id, cancellationToken);
        if (result is null)
        {
            return NotFound(ApiResponse.Error("文件不存在", StatusCodes.Status404NotFound));
        }

        var (data, contentType, fileName) = result.Value;
        return File(data, contentType, fileName);
    }

    /// <summary>
    /// 删除文件。
    /// </summary>
    /// <remarks>同时删除物理文件与元数据。</remarks>
    /// <param name="id">文件 ID。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [HttpDelete("{id:int}")]
    [RequirePermission("system:file:delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _fileService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.Ok(null, "文件删除成功"));
    }
}
