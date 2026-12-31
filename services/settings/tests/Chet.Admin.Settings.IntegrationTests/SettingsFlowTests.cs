using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.Settings.Application.Contracts;
using Microsoft.IdentityModel.Tokens;

namespace Chet.Admin.Settings.IntegrationTests;

public sealed class SettingsFlowTests : IClassFixture<SettingsApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly SettingsApiFactory _factory;

    public SettingsFlowTests(SettingsApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SeededDictionariesAndCrudFlowWork()
    {
        var admin = CreateClient(1, ["admin"]);

        var menuTypes = await GetDataAsync<List<DictionaryItemDto>>(admin, "/api/v1/dictionaries/code/menu_type");
        Assert.Equal(3, menuTypes.Count);
        Assert.Contains(menuTypes, item => item.Value == "Menu" && item.Label == "菜单");

        var paged = await GetDataAsync<PagedResult<DictionaryDto>>(admin, "/api/v1/dictionaries/paged?pageNumber=1&pageSize=50&dictType=status");
        Assert.Equal(3, paged.Metadata.TotalCount);

        var parentResponse = await admin.PostAsJsonAsync("/api/v1/dictionaries", new DictionaryCreateDto
        {
            DictType = "test_type",
            Name = "测试字典",
            Value = string.Empty,
            Label = "测试字典",
            ParentId = 0,
        });
        Assert.Equal(HttpStatusCode.Created, parentResponse.StatusCode);
        var parent = (await parentResponse.Content.ReadFromJsonAsync<ApiResponse<DictionaryDto>>(JsonOptions))!.Data!;

        var childResponse = await admin.PostAsJsonAsync("/api/v1/dictionaries", new DictionaryCreateDto
        {
            DictType = "test_type",
            Name = "测试项",
            Value = "1",
            Label = "选项一",
            ParentId = parent.Id,
            Sort = 1,
        });
        Assert.Equal(HttpStatusCode.Created, childResponse.StatusCode);
        var child = (await childResponse.Content.ReadFromJsonAsync<ApiResponse<DictionaryDto>>(JsonOptions))!.Data!;

        var items = await GetDataAsync<List<DictionaryItemDto>>(admin, "/api/v1/dictionaries/code/test_type");
        var item = Assert.Single(items);
        Assert.Equal("1", item.Value);
        Assert.Equal("选项一", item.Label);

        var updateResponse = await admin.PutAsJsonAsync($"/api/v1/dictionaries/{parent.Id}", new DictionaryUpdateDto { Name = "测试字典2" });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        Assert.Equal("测试字典2", (await GetDataAsync<DictionaryDto>(admin, $"/api/v1/dictionaries/{parent.Id}")).Name);

        var invalid = await admin.PostAsJsonAsync("/api/v1/dictionaries", new DictionaryCreateDto { DictType = string.Empty, Name = string.Empty });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var document = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
        var errors = document.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("DictType", out _));
        Assert.True(errors.TryGetProperty("Name", out _));

        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/v1/dictionaries/{child.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/v1/dictionaries/{parent.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/v1/dictionaries/{parent.Id}")).StatusCode);
    }

    [Fact]
    public async Task DashboardEndpointsDelegateToAggregatedClients()
    {
        var dashboard = CreateClient(1, [], ["dashboard:view"]);

        var stats = await GetDataAsync<DashboardStatsDto>(dashboard, "/api/v1/dashboard/stats");
        Assert.Equal(10, stats.UserCount);
        Assert.Equal(4, stats.RoleCount);
        Assert.Equal(30, stats.MenuCount);
        Assert.Equal(5, stats.DepartmentCount);
        Assert.Equal(3, stats.TodayLoginCount);
        Assert.Equal(7, stats.ActiveUserCount);

        var trend = await GetDataAsync<DashboardTrendDto>(dashboard, "/api/v1/dashboard/trend?days=7");
        Assert.Equal(7, trend.Items.Count);
        Assert.Equal(7, trend.Items[^1].LoginCount);

        var logs = await GetDataAsync<List<RecentLogItem>>(dashboard, "/api/v1/dashboard/recent-logs?count=5");
        Assert.Equal(5, logs.Count);
        Assert.All(logs, log => Assert.Equal("超级管理员", log.UserName));

        var forbidden = CreateClient(1, []);
        Assert.Equal(HttpStatusCode.Forbidden, (await forbidden.GetAsync("/api/v1/dashboard/stats")).StatusCode);

        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/dashboard/stats")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/dictionaries")).StatusCode);

        var live = await anonymous.GetAsync("/health/live");
        var ready = await anonymous.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    private async Task<T> GetDataAsync<T>(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<T>>(JsonOptions);
        Assert.True(payload!.Success, payload.Message);
        return payload.Data!;
    }

    private HttpClient CreateClient(int userId, string[] roles, params string[] permissions)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(userId, roles, permissions));
        return client;
    }

    private static string CreateToken(int userId, string[] roles, string[] permissions)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SettingsApiFactory.TestSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.Email, $"user{userId}@example.com"),
            new(ClaimTypes.Name, $"用户{userId}"),
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        claims.AddRange(permissions.Select(permission => new Claim("permission", permission)));
        var token = new JwtSecurityToken(
            issuer: SettingsApiFactory.TestIssuer,
            audience: SettingsApiFactory.TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
