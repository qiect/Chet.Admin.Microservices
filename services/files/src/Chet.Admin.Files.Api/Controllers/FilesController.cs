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

    [HttpGet("{id:int}")]
    [RequirePermission("system:file:list")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var file = await _fileService.GetByIdAsync(id, cancellationToken);
        return file is null
            ? NotFound(ApiResponse.Error("文件不存在", StatusCodes.Status404NotFound))
            : Ok(ApiResponse.Ok(file, "File retrieved successfully"));
    }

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

    [HttpDelete("{id:int}")]
    [RequirePermission("system:file:delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _fileService.DeleteAsync(id, cancellationToken);
        return Ok(ApiResponse.Ok(null, "文件删除成功"));
    }
}
