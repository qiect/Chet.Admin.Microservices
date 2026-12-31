using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.Files.Application.Contracts;
using Microsoft.IdentityModel.Tokens;

namespace Chet.Admin.Files.IntegrationTests;

public sealed class FilesFlowTests : IClassFixture<FilesApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01, 0x02, 0x03];

    private readonly FilesApiFactory _factory;

    public FilesFlowTests(FilesApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task UploadListDownloadAndDeleteFlowWorks()
    {
        var admin = CreateClient(1, "admin@example.com", "超级管理员", ["admin"], []);

        var uploadResponse = await UploadAsync(admin, "logo.png", PngBytes, "image/png");
        Assert.Equal(HttpStatusCode.OK, uploadResponse.StatusCode);
        var uploaded = await uploadResponse.Content.ReadFromJsonAsync<ApiResponse<FileDto>>(JsonOptions);
        Assert.True(uploaded!.Success);
        var file = uploaded.Data!;
        Assert.Equal("logo.png", file.FileName);
        Assert.Equal("image/png", file.ContentType);
        Assert.Equal(PngBytes.Length, file.FileSize);
        Assert.Equal(1, file.UploaderId);
        Assert.StartsWith("uploads/", file.FilePath, StringComparison.Ordinal);

        var listResponse = await admin.GetAsync("/api/v1/files?pageNumber=1&pageSize=10&keyword=logo");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var list = await listResponse.Content.ReadFromJsonAsync<ApiResponse<FileListData>>(JsonOptions);
        Assert.True(list!.Success);
        Assert.Equal(1, list.Data!.Total);
        Assert.Equal(file.Id, Assert.Single(list.Data.Items).Id);

        var detailResponse = await admin.GetAsync($"/api/v1/files/{file.Id}");
        var detail = await detailResponse.Content.ReadFromJsonAsync<ApiResponse<FileDto>>(JsonOptions);
        Assert.Equal("logo.png", detail!.Data!.FileName);

        var downloadResponse = await admin.GetAsync($"/api/v1/files/{file.Id}/download");
        Assert.Equal(HttpStatusCode.OK, downloadResponse.StatusCode);
        Assert.Equal("image/png", downloadResponse.Content.Headers.ContentType?.MediaType);
        Assert.Equal(PngBytes, await downloadResponse.Content.ReadAsByteArrayAsync());

        var storedName = file.FilePath["uploads/".Length..];
        // 未认证且无签名 → 401（/uploads 不再公开）
        var anonymousResponse = await _factory.CreateClient().GetAsync($"/uploads/{storedName}");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
        // 持有签名 URL 的匿名请求 → 200
        Assert.Contains("sig=", file.FileUrl, StringComparison.Ordinal);
        var signedResponse = await _factory.CreateClient().GetAsync($"/{file.FileUrl}");
        Assert.Equal(HttpStatusCode.OK, signedResponse.StatusCode);
        Assert.Equal(PngBytes, await signedResponse.Content.ReadAsByteArrayAsync());
        // 携带认证头的请求 → 200
        var staticResponse = await admin.GetAsync($"/uploads/{storedName}");
        Assert.Equal(HttpStatusCode.OK, staticResponse.StatusCode);
        Assert.True(staticResponse.Headers.TryGetValues("X-Content-Type-Options", out var nosniff));
        Assert.Contains("nosniff", nosniff);
        Assert.Equal(PngBytes, await staticResponse.Content.ReadAsByteArrayAsync());

        var deleteResponse = await admin.DeleteAsync($"/api/v1/files/{file.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
        var afterDelete = await admin.GetAsync($"/api/v1/files/{file.Id}");
        Assert.Equal(HttpStatusCode.NotFound, afterDelete.StatusCode);
    }

    [Fact]
    public async Task UploadRejectsInvalidFileAndPermissionsAreEnforced()
    {
        var uploader = CreateClient(2, "user2@example.com", "用户2", [], ["system:file:upload"]);

        var exeResponse = await UploadAsync(uploader, "program.exe", "MZ"u8.ToArray(), "application/octet-stream");
        Assert.Equal(HttpStatusCode.BadRequest, exeResponse.StatusCode);
        var exePayload = await exeResponse.Content.ReadFromJsonAsync<ApiResponse<FileDto>>(JsonOptions);
        Assert.False(exePayload!.Success);
        Assert.Equal("不支持的文件类型", exePayload.Message);

        var mismatchResponse = await UploadAsync(uploader, "fake.png", "not a png"u8.ToArray(), "image/png");
        Assert.Equal(HttpStatusCode.BadRequest, mismatchResponse.StatusCode);
        var mismatchPayload = await mismatchResponse.Content.ReadFromJsonAsync<ApiResponse<FileDto>>(JsonOptions);
        Assert.Equal("文件内容与扩展名不匹配", mismatchPayload!.Message);

        var forbiddenList = await uploader.GetAsync("/api/v1/files");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenList.StatusCode);

        var forbiddenUpload = await AdminClientWithoutRolesAsync();
        var forbiddenUploadResponse = await UploadAsync(forbiddenUpload, "logo.png", PngBytes, "image/png");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUploadResponse.StatusCode);
    }

    [Fact]
    public async Task FilesEndpointsRequireAuthenticationAndHealthIsReady()
    {
        var client = _factory.CreateClient();

        var unauthorized = await client.GetAsync("/api/v1/files");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        var live = await client.GetAsync("/health/live");
        var ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    private async Task<HttpClient> AdminClientWithoutRolesAsync()
    {
        await Task.CompletedTask;
        return CreateClient(3, "user3@example.com", "用户3", [], []);
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string fileName, byte[] bytes, string contentType)
    {
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", fileName);
        return await client.PostAsync("/api/v1/files/upload", form);
    }

    private HttpClient CreateClient(int userId, string email, string name, string[] roles, string[] permissions)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(userId, email, name, roles, permissions));
        return client;
    }

    private static string CreateToken(int userId, string email, string name, string[] roles, string[] permissions)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(FilesApiFactory.TestSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.Email, email),
            new(ClaimTypes.Name, name),
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        claims.AddRange(permissions.Select(permission => new Claim("permission", permission)));
        var token = new JwtSecurityToken(
            issuer: FilesApiFactory.TestIssuer,
            audience: FilesApiFactory.TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class FileListData
    {
        public List<FileDto> Items { get; set; } = [];

        public int Total { get; set; }
    }
}
