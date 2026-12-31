using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.Files.Application.Configuration;
using Chet.Admin.Files.Application.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Chet.Admin.Files.Application.Services;

/// <summary>
/// 文件用例：上传校验（大小、扩展名白名单、文件头签名）、分页查询、下载与删除。
/// </summary>
public sealed class FileService
{
    private const long MaxFileSize = 10 * 1024 * 1024;

    private static readonly Dictionary<string, (string ContentType, string SignatureKind)> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = ("image/jpeg", "jpeg"),
        [".jpeg"] = ("image/jpeg", "jpeg"),
        [".png"] = ("image/png", "png"),
        [".gif"] = ("image/gif", "gif"),
        [".bmp"] = ("image/bmp", "bmp"),
        [".pdf"] = ("application/pdf", "pdf"),
        [".doc"] = ("application/msword", "ole"),
        [".xls"] = ("application/vnd.ms-excel", "ole"),
        [".ppt"] = ("application/vnd.ms-powerpoint", "ole"),
        [".docx"] = ("application/vnd.openxmlformats-officedocument.wordprocessingml.document", "zip"),
        [".xlsx"] = ("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "zip"),
        [".pptx"] = ("application/vnd.openxmlformats-officedocument.presentationml.presentation", "zip"),
        [".txt"] = ("text/plain", "text"),
        [".zip"] = ("application/zip", "zip"),
        [".rar"] = ("application/vnd.rar", "rar"),
    };

    private readonly IFilesDbContext _dbContext;
    private readonly ILogger<FileService> _logger;
    private readonly string _uploadDir;
    private readonly string _urlSigningSecret;
    private readonly TimeSpan _downloadUrlTtl;

    public FileService(
        IFilesDbContext dbContext,
        IOptions<FilesStorageOptions> options,
        IOptions<Chet.Admin.BuildingBlocks.Application.Security.JwtOptions> jwtOptions,
        ILogger<FileService> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(jwtOptions);
        _dbContext = dbContext;
        _logger = logger;
        _urlSigningSecret = jwtOptions.Value.SecretKey;
        _downloadUrlTtl = TimeSpan.FromMinutes(Math.Max(1, options.Value.DownloadUrlTtlMinutes));
        var configuredPath = string.IsNullOrWhiteSpace(options.Value.UploadsPath) ? "data/uploads" : options.Value.UploadsPath;
        _uploadDir = Path.IsPathRooted(configuredPath)
            ? Path.GetFullPath(configuredPath)
            : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), configuredPath));
        if (!Directory.Exists(_uploadDir))
        {
            Directory.CreateDirectory(_uploadDir);
        }
    }

    public async Task<(List<FileDto> Items, int Total)> GetListAsync(int pageNumber, int pageSize, string? keyword, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1)
        {
            pageNumber = 1;
        }

        if (pageSize < 1)
        {
            pageSize = 20;
        }

        if (pageSize > 100)
        {
            pageSize = 100;
        }

        var query = _dbContext.Files.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var trimmed = keyword.Trim();
            query = query.Where(f => f.FileName.Contains(trimmed));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var entities = await query
            .OrderByDescending(f => f.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return (entities.Select(ToDto).ToList(), total);
    }

    public async Task<FileDto> UploadAsync(Stream content, string fileName, string contentType, long length, int? uploaderId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (length > MaxFileSize)
        {
            throw new BadRequestException("文件大小不能超过10MB");
        }

        if (length <= 0)
        {
            throw new BadRequestException("文件内容不能为空");
        }

        var sanitizedName = Path.GetFileName(fileName);
        var extension = Path.GetExtension(sanitizedName).ToLowerInvariant();
        if (!AllowedExtensions.TryGetValue(extension, out var fileType))
        {
            throw new BadRequestException("不支持的文件类型");
        }

        using var buffer = new MemoryStream((int)length);
        await content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        if (buffer.Length > MaxFileSize)
        {
            throw new BadRequestException("文件大小不能超过10MB");
        }

        var bytes = buffer.ToArray();
        if (!MatchesSignature(bytes, fileType.SignatureKind))
        {
            throw new BadRequestException("文件内容与扩展名不匹配");
        }

        var storedName = $"{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(_uploadDir, storedName);
        await System.IO.File.WriteAllBytesAsync(filePath, bytes, cancellationToken).ConfigureAwait(false);

        var entity = new Domain.FileEntity
        {
            FileName = sanitizedName,
            StoredName = storedName,
            FilePath = $"uploads/{storedName}",
            ContentType = fileType.ContentType,
            FileSize = bytes.Length,
            UploaderId = uploaderId,
        };
        try
        {
            _dbContext.Files.Add(entity);
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }

            throw;
        }

        _logger.LogInformation("File {FileId} ({FileName}) uploaded by user {UploaderId}.", entity.Id, entity.FileName, uploaderId);
        return ToDto(entity);
    }

    public async Task<FileDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Files.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, cancellationToken).ConfigureAwait(false);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<FileDto?> GetByStoredNameAsync(string storedName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storedName))
        {
            return null;
        }

        var entity = await _dbContext.Files.AsNoTracking()
            .FirstOrDefaultAsync(f => f.StoredName == storedName, cancellationToken).ConfigureAwait(false);
        return entity is null ? null : ToDto(entity);
    }

    public async Task<(byte[] Data, string ContentType, string FileName)?> DownloadAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Files.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, cancellationToken).ConfigureAwait(false);
        if (entity is null)
        {
            return null;
        }

        var fullPath = Path.Combine(_uploadDir, entity.StoredName);
        if (!System.IO.File.Exists(fullPath))
        {
            return null;
        }

        var data = await System.IO.File.ReadAllBytesAsync(fullPath, cancellationToken).ConfigureAwait(false);
        return (data, entity.ContentType, entity.FileName);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Files.FirstOrDefaultAsync(f => f.Id == id, cancellationToken).ConfigureAwait(false)
            ?? throw new NotFoundException(nameof(Domain.FileEntity), id);
        var fullPath = Path.Combine(_uploadDir, entity.StoredName);
        if (System.IO.File.Exists(fullPath))
        {
            System.IO.File.Delete(fullPath);
        }

        _dbContext.Files.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private FileDto ToDto(Domain.FileEntity entity) => new()
    {
        Id = entity.Id,
        FileName = entity.FileName,
        FilePath = entity.FilePath,
        FileUrl = UploadAccessToken.BuildUrl(entity.FilePath, _urlSigningSecret, _downloadUrlTtl),
        ContentType = entity.ContentType,
        FileSize = entity.FileSize,
        UploaderId = entity.UploaderId,
        CreatedAt = entity.CreatedAt,
    };

    private static bool MatchesSignature(byte[] bytes, string signatureKind)
    {
        return signatureKind switch
        {
            "jpeg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            "png" => bytes.Length >= 4 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47,
            "gif" => bytes.Length >= 4 && bytes[0] == 'G' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == '8',
            "bmp" => bytes.Length >= 2 && bytes[0] == 0x42 && bytes[1] == 0x4D,
            "pdf" => bytes.Length >= 4 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46,
            "zip" => bytes.Length >= 4 && bytes[0] == 0x50 && bytes[1] == 0x4B && (bytes[2] == 0x03 || bytes[2] == 0x05 || bytes[2] == 0x07),
            "rar" => bytes.Length >= 4 && bytes[0] == 0x52 && bytes[1] == 0x61 && bytes[2] == 0x72 && bytes[3] == 0x21,
            "ole" => bytes.Length >= 4 && bytes[0] == 0xD0 && bytes[1] == 0xCF && bytes[2] == 0x11 && bytes[3] == 0xE0,
            "text" => Array.IndexOf(bytes, (byte)0) < 0,
            _ => false,
        };
    }
}
