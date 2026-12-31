using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.Identity.Application.Contracts;

namespace Chet.Admin.Identity.IntegrationTests;

public sealed class IdentityFlowTests : IClassFixture<IdentityApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IdentityApiFactory _factory;

    public IdentityFlowTests(IdentityApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AdminLoginReturnsTokensUserInfoAndRefreshRotates()
    {
        var client = _factory.CreateClient();
        var login = await LoginAsync(client, "admin@example.com", "Admin@123");
        Assert.False(login.MustChangePassword);
        Assert.False(string.IsNullOrWhiteSpace(login.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(login.RefreshToken));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        var userInfo = await GetDataAsync<UserInfoDto>(client, "/api/v1/auth/user-info");
        Assert.Equal(1, userInfo.Id);
        Assert.Contains("admin", userInfo.Roles);
        Assert.Contains("system:user:list", userInfo.Permissions);

        var codes = await GetDataAsync<List<string>>(client, "/api/v1/auth/codes");
        Assert.Contains("system:user:list", codes);

        var profile = await GetDataAsync<UserDto>(client, "/api/v1/auth/profile");
        Assert.Equal("admin@example.com", profile.Email);
        Assert.Equal("总公司", profile.DepartmentName);
        Assert.Contains(profile.Roles, role => role.Name == "超级管理员");

        var refreshResponse = await client.PostAsJsonAsync("/api/v1/auth/refresh-token", new RefreshTokenDto
        {
            AccessToken = login.AccessToken,
            RefreshToken = login.RefreshToken,
        });
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        var refreshed = await refreshResponse.Content.ReadFromJsonAsync<ApiResponse<JwtTokenDto>>(JsonOptions);
        Assert.True(refreshed!.Success);
        Assert.NotEqual(login.AccessToken, refreshed.Data!.AccessToken);
        Assert.NotEqual(login.RefreshToken, refreshed.Data.RefreshToken);

        var reuseOldRefresh = await client.PostAsJsonAsync("/api/v1/auth/refresh-token", new RefreshTokenDto
        {
            AccessToken = login.AccessToken,
            RefreshToken = login.RefreshToken,
        });
        Assert.Equal(HttpStatusCode.Unauthorized, reuseOldRefresh.StatusCode);

        var captchaResponse = await client.GetAsync("/api/v1/auth/captcha");
        Assert.Equal(HttpStatusCode.OK, captchaResponse.StatusCode);
        var captcha = await captchaResponse.Content.ReadFromJsonAsync<ApiResponse<CaptchaDto>>(JsonOptions);
        Assert.True(captcha!.Success);
        Assert.Contains("<svg", captcha.Data!.Svg, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(captcha.Data.Id));
    }

    [Fact]
    public async Task PasswordFailuresLockAccountUntilAdminUnlocks()
    {
        var client = _factory.CreateClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginDto
            {
                Email = "user@example.com",
                Password = "WrongPassword1",
            });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var payload = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>(JsonOptions);
            Assert.False(payload!.Success);
            Assert.Equal(400, payload.StatusCode);
            Assert.Equal("邮箱或密码错误", payload.Message);
        }

        var locked = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginDto
        {
            Email = "user@example.com",
            Password = "User@123",
        });
        var lockedPayload = await locked.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>(JsonOptions);
        Assert.False(lockedPayload!.Success);
        Assert.Equal("邮箱或密码错误", lockedPayload.Message);

        var admin = _factory.CreateClient();
        var adminLogin = await LoginAsync(admin, "admin@example.com", "Admin@123");
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminLogin.AccessToken);
        var unlockResponse = await admin.PostAsync("/api/v1/users/2/unlock", content: null);
        Assert.Equal(HttpStatusCode.OK, unlockResponse.StatusCode);

        var unlockedLogin = await LoginAsync(_factory.CreateClient(), "user@example.com", "User@123");
        Assert.False(unlockedLogin.MustChangePassword);
    }

    [Fact]
    public async Task UserCreationForcesPasswordChangeAndSupportsManagementOperations()
    {
        var admin = await CreateAdminClientAsync();
        var email = $"tester-{Guid.NewGuid():N}@example.com";
        var createResponse = await admin.PostAsJsonAsync("/api/v1/users", new UserCreateDto
        {
            Name = "张三",
            Email = email,
            Password = "Password123",
            DepartmentId = 2,
            RoleIds = [2],
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ApiResponse<UserDto>>(JsonOptions);
        Assert.True(created!.Success);
        var userId = created.Data!.Id;
        Assert.Equal("技术部", created.Data.DepartmentName);
        Assert.Contains(created.Data.Roles, role => role.Name == "普通用户");

        var paged = await GetDataAsync<PagedResult<UserDto>>(admin, $"/api/v1/users/paged?pageNumber=1&pageSize=10&keyword={Uri.EscapeDataString(email)}");
        Assert.Equal(1, paged.Metadata.TotalCount);
        Assert.Equal(userId, Assert.Single(paged.Items).Id);

        var all = await GetDataAsync<List<UserDto>>(admin, "/api/v1/users");
        Assert.Contains(all, user => user.Id == userId);

        var newUser = _factory.CreateClient();
        var firstLogin = await LoginAsync(newUser, email, "Password123");
        Assert.True(firstLogin.MustChangePassword);
        newUser.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", firstLogin.AccessToken);
        var blocked = await newUser.GetAsync("/api/v1/users");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);

        var changeResponse = await newUser.PutAsJsonAsync("/api/v1/auth/force-change-password", new ForceChangePasswordDto
        {
            OldPassword = "Password123",
            NewPassword = "NewPassword123",
        });
        Assert.Equal(HttpStatusCode.OK, changeResponse.StatusCode);
        var stale = await newUser.GetAsync("/api/v1/auth/user-info");
        Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);

        var relogin = await LoginAsync(_factory.CreateClient(), email, "NewPassword123");
        Assert.False(relogin.MustChangePassword);
        var reloginClient = _factory.CreateClient();
        reloginClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", relogin.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await reloginClient.GetAsync("/api/v1/users")).StatusCode);

        var updateResponse = await admin.PutAsJsonAsync($"/api/v1/users/{userId}", new UserUpdateDto
        {
            Name = "李四",
            DepartmentId = 1,
        });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await GetDataAsync<UserDto>(admin, $"/api/v1/users/{userId}");
        Assert.Equal("李四", updated.Name);
        Assert.Equal("总公司", updated.DepartmentName);

        var assignResponse = await admin.PostAsJsonAsync($"/api/v1/users/{userId}/roles", new List<int> { 1, 2 });
        Assert.Equal(HttpStatusCode.OK, assignResponse.StatusCode);
        var reassigned = await GetDataAsync<UserDto>(admin, $"/api/v1/users/{userId}");
        Assert.Equal(2, reassigned.Roles.Count);

        var online = await GetDataAsync<List<OnlineUserDto>>(admin, "/api/v1/onlineusers");
        Assert.Contains(online, user => user.UserId == 1);

        var forceOffline = await admin.DeleteAsync($"/api/v1/onlineusers/{userId}");
        Assert.Equal(HttpStatusCode.OK, forceOffline.StatusCode);

        var deleteResponse = await admin.DeleteAsync($"/api/v1/users/{userId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
        var missing = await admin.GetAsync($"/api/v1/users/{userId}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task ValidationUnauthorizedAndHealthResponsesFollowContract()
    {
        var admin = await CreateAdminClientAsync();
        var invalid = await admin.PostAsJsonAsync("/api/v1/users", new UserCreateDto
        {
            Name = string.Empty,
            Email = "bad-email",
            Password = "123",
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var document = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
        Assert.False(document.RootElement.GetProperty("success").GetBoolean());
        var errors = document.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("Name", out _));
        Assert.True(errors.TryGetProperty("Email", out _));
        Assert.True(errors.TryGetProperty("Password", out _));

        var anonymous = _factory.CreateClient();
        var unauthorized = await anonymous.GetAsync("/api/v1/users");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        var live = await anonymous.GetAsync("/health/live");
        var ready = await anonymous.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    private async Task<HttpClient> CreateAdminClientAsync()
    {
        var admin = _factory.CreateClient();
        var login = await LoginAsync(admin, "admin@example.com", "Admin@123");
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return admin;
    }

    private static async Task<LoginResponseDto> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginDto { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<LoginResponseDto>>(JsonOptions);
        Assert.True(payload!.Success, payload.Message);
        return payload.Data!;
    }

    private static async Task<T> GetDataAsync<T>(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<T>>(JsonOptions);
        Assert.True(payload!.Success, payload.Message);
        return payload.Data!;
    }
}
