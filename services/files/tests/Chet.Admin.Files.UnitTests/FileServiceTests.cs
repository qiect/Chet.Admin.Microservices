using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.Files.Application.Configuration;
using Chet.Admin.Files.Application.Services;
using Chet.Admin.Files.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Chet.Admin.Files.UnitTests;

public sealed class FileServiceTests : IDisposable
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01, 0x02];
    private readonly SqliteConnection _connection;
    private readonly FilesDbContext _dbContext;
    private readonly string _uploadDir;
    private readonly FileService _service;

    public FileServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<FilesDbContext>().UseSqlite(_connection).Options;
        _dbContext = new FilesDbContext(options);
        _dbContext.Database.EnsureCreated();
        _uploadDir = Path.Combine(Path.GetTempPath(), $"chet-files-unit-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_uploadDir);
        _service = new FileService(
            _dbContext,
            Options.Create(new FilesStorageOptions { UploadsPath = _uploadDir }),
            Options.Create(new Chet.Admin.BuildingBlocks.Application.Security.JwtOptions
            {
                SecretKey = "unit-test-signing-secret-key-at-least-32-chars",
            }),
            NullLogger<FileService>.Instance);
    }

    [Fact]
    public async Task UploadValidPngThenDownloadAndDelete()
    {
        var dto = await _service.UploadAsync(new MemoryStream(PngBytes), "Avatar.PNG", "application/octet-stream", PngBytes.Length, 7);

        Assert.True(dto.Id > 0);
        Assert.Equal("Avatar.PNG", dto.FileName);
        Assert.Equal("image/png", dto.ContentType);
        Assert.Equal(PngBytes.Length, dto.FileSize);
        Assert.Equal(7, dto.UploaderId);
        Assert.StartsWith("uploads/", dto.FilePath, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_uploadDir, dto.FilePath["uploads/".Length..])));
        // 签名 URL：带 expires+sig，且签名可被校验通过
        Assert.Contains("?expires=", dto.FileUrl, StringComparison.Ordinal);
        Assert.Contains("&sig=", dto.FileUrl, StringComparison.Ordinal);
        var storedName = dto.FilePath["uploads/".Length..];
        var expiresRaw = dto.FileUrl.Split("expires=")[1].Split('&')[0];
        var signature = dto.FileUrl.Split("sig=")[1];
        Assert.True(UploadAccessToken.TryValidate(storedName, expiresRaw, signature, "unit-test-signing-secret-key-at-least-32-chars"));
        Assert.False(UploadAccessToken.TryValidate(storedName, "1", signature, "unit-test-signing-secret-key-at-least-32-chars"));
        Assert.False(UploadAccessToken.TryValidate(storedName, expiresRaw, signature, "another-secret-key-at-least-32-characters!!"));

        var downloaded = await _service.DownloadAsync(dto.Id);
        Assert.NotNull(downloaded);
        Assert.Equal(PngBytes, downloaded.Value.Data);
        Assert.Equal("image/png", downloaded.Value.ContentType);
        Assert.Equal("Avatar.PNG", downloaded.Value.FileName);

        var (items, total) = await _service.GetListAsync(1, 20, "Avatar");
        Assert.Equal(1, total);
        Assert.Equal(dto.Id, Assert.Single(items).Id);

        await _service.DeleteAsync(dto.Id);
        Assert.Null(await _service.DownloadAsync(dto.Id));
        Assert.Empty((await _service.GetListAsync(1, 20, null)).Items);
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(dto.Id));
    }

    [Fact]
    public async Task UploadRejectsUnsupportedExtensionAndMismatchedSignature()
    {
        await Assert.ThrowsAsync<BadRequestException>(() =>
            _service.UploadAsync(new MemoryStream("MZ"u8.ToArray()), "virus.exe", "application/octet-stream", 2, null));

        await Assert.ThrowsAsync<BadRequestException>(() =>
            _service.UploadAsync(new MemoryStream("hello"u8.ToArray()), "fake.png", "image/png", 5, null));

        await Assert.ThrowsAsync<BadRequestException>(() =>
            _service.UploadAsync(new MemoryStream([0x68, 0x00, 0x69]), "binary.txt", "text/plain", 3, null));

        await Assert.ThrowsAsync<BadRequestException>(() =>
            _service.UploadAsync(new MemoryStream(), "empty.txt", "text/plain", 0, null));

        await Assert.ThrowsAsync<BadRequestException>(() =>
            _service.UploadAsync(new MemoryStream(), "big.txt", "text/plain", (10 * 1024 * 1024) + 1, null));
    }

    [Fact]
    public async Task UploadAcceptsTextFileAndListFiltersByKeyword()
    {
        await _service.UploadAsync(new MemoryStream("hello world"u8.ToArray()), "notes.txt", "text/plain", 11, 1);
        await _service.UploadAsync(new MemoryStream("%PDF-1.4"u8.ToArray()), "report.pdf", "application/pdf", 8, 1);
        await _service.UploadAsync(new MemoryStream("more"u8.ToArray()), "notes-2.txt", "text/plain", 4, 1);

        var (notes, noteTotal) = await _service.GetListAsync(1, 20, "notes");
        Assert.Equal(2, noteTotal);
        Assert.Equal(2, notes.Count);

        var (firstPage, total) = await _service.GetListAsync(1, 1, null);
        Assert.Equal(3, total);
        Assert.Single(firstPage);

        var (secondPage, _) = await _service.GetListAsync(2, 1, null);
        Assert.Single(secondPage);
        Assert.NotEqual(firstPage[0].Id, secondPage[0].Id);

        var missing = await _service.GetByIdAsync(99999);
        Assert.Null(missing);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
        try
        {
            if (Directory.Exists(_uploadDir))
            {
                Directory.Delete(_uploadDir, recursive: true);
            }
        }
        catch (IOException)
        {
            // 忽略测试清理失败
        }
    }
}
