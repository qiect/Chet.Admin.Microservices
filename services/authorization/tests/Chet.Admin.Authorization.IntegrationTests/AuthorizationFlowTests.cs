using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Chet.Admin.Authorization.Application.Contracts;
using Chet.Admin.Authorization.Contracts;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Microsoft.IdentityModel.Tokens;

namespace Chet.Admin.Authorization.IntegrationTests;

public sealed class AuthorizationFlowTests : IClassFixture<AuthorizationApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AuthorizationApiFactory _factory;

    public AuthorizationFlowTests(AuthorizationApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SeedDataAndInternalAccessEndpointsWork()
    {
        var admin = CreateClient(1, ["admin"]);

        var roles = await GetDataAsync<List<RoleDto>>(admin, "/api/v1/roles");
        Assert.Contains(roles, role => role.Code == "admin" && role.DataScope == "All");
        Assert.Contains(roles, role => role.Code == "user" && role.DataScope == "Self");

        var tree = await GetDataAsync<List<MenuTreeDto>>(admin, "/api/v1/menus/tree");
        Assert.Contains(tree, menu => menu.Path == "/dashboard");
        var system = Assert.Single(tree, menu => menu.Path == "/system");
        Assert.NotEmpty(system.Children);

        var myTree = await GetDataAsync<List<MenuTreeDto>>(admin, "/api/v1/menus/my-tree");
        Assert.NotEmpty(myTree);

        var anonymous = _factory.CreateClient();
        var access = await anonymous.GetFromJsonAsync<UserAccessDto>("internal/users/1/access", JsonOptions);
        Assert.NotNull(access);
        Assert.Contains("admin", access.Roles);
        Assert.Contains("system:user:list", access.Permissions);

        var batchResponse = await anonymous.PostAsJsonAsync("internal/users/roles/batch", new[] { 1, 2 });
        batchResponse.EnsureSuccessStatusCode();
        var batch = await batchResponse.Content.ReadFromJsonAsync<List<UserRolesDto>>(JsonOptions);
        Assert.NotNull(batch);
        Assert.Contains(batch, entry => entry.UserId == 1 && entry.Roles.Any(role => role.Code == "admin"));
        Assert.Contains(batch, entry => entry.UserId == 2 && entry.Roles.Any(role => role.Code == "user"));

        var internalRoles = await anonymous.GetFromJsonAsync<List<RoleSummaryDto>>("internal/roles", JsonOptions);
        Assert.NotNull(internalRoles);
        Assert.Equal(2, internalRoles.Count);

        var selfScope = await anonymous.GetFromJsonAsync<DataScopeDto>("internal/users/2/data-scope?departmentId=2", JsonOptions);
        Assert.NotNull(selfScope);
        Assert.False(selfScope.IsAll);
        Assert.True(selfScope.IncludeSelf);
        Assert.Empty(selfScope.DepartmentIds);

        var stats = await anonymous.GetFromJsonAsync<AuthorizationStatsDto>("internal/stats", JsonOptions);
        Assert.NotNull(stats);
        Assert.True(stats.RoleCount >= 2);
        Assert.True(stats.MenuCount >= 10);
    }

    [Fact]
    public async Task RoleAndMenuCrudFlowWorks()
    {
        var admin = CreateClient(1, ["admin"]);
        var bumpsBefore = _factory.TokenVersionClient.BumpCount;

        var createResponse = await admin.PostAsJsonAsync("/api/v1/roles", new RoleCreateDto
        {
            Code = "auditor",
            Name = "审计员",
            Description = "只读审计角色",
            Sort = 5,
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ApiResponse<RoleDto>>(JsonOptions);
        Assert.True(created!.Success);
        var roleId = created.Data!.Id;
        Assert.Equal("Self", created.Data.DataScope);

        var duplicate = await admin.PostAsJsonAsync("/api/v1/roles", new RoleCreateDto { Code = "auditor", Name = "重复角色" });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);

        var paged = await GetDataAsync<Chet.Admin.BuildingBlocks.Application.Common.PagedResult<RoleDto>>(admin, "/api/v1/roles/paged?keyword=auditor");
        Assert.Equal(1, paged.Metadata.TotalCount);

        var updateResponse = await admin.PutAsJsonAsync($"/api/v1/roles/{roleId}", new RoleUpdateDto { Name = "高级审计员" });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        Assert.Equal("高级审计员", (await GetDataAsync<RoleDto>(admin, $"/api/v1/roles/{roleId}")).Name);

        var assignMenus = await admin.PostAsJsonAsync($"/api/v1/roles/{roleId}/menus", new List<int> { 1, 2 });
        Assert.Equal(HttpStatusCode.OK, assignMenus.StatusCode);
        var roleMenus = await GetDataAsync<List<MenuDto>>(admin, $"/api/v1/roles/{roleId}/menus");
        Assert.Equal(2, roleMenus.Count);

        var scopeResponse = await admin.PutAsJsonAsync($"/api/v1/roles/{roleId}/data-scope", new UpdateDataScopeDto
        {
            DataScope = "Custom",
            CustomDeptIds = [1, 2],
        });
        Assert.Equal(HttpStatusCode.OK, scopeResponse.StatusCode);
        var updatedRole = await GetDataAsync<RoleDto>(admin, $"/api/v1/roles/{roleId}");
        Assert.Equal("Custom", updatedRole.DataScope);
        Assert.Equal(new[] { 1, 2 }, updatedRole.CustomDeptIds.OrderBy(x => x).ToArray());

        var invalidScope = await admin.PutAsJsonAsync($"/api/v1/roles/{roleId}/data-scope", new UpdateDataScopeDto { DataScope = "Bogus" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidScope.StatusCode);

        var anonymous = _factory.CreateClient();
        var assignUser = await anonymous.PutAsJsonAsync("internal/users/50/roles", new AssignUserRolesRequest([roleId]));
        Assert.Equal(HttpStatusCode.NoContent, assignUser.StatusCode);
        var userAccess = await anonymous.GetFromJsonAsync<UserAccessDto>("internal/users/50/access", JsonOptions);
        Assert.NotNull(userAccess);
        Assert.Equal("auditor", Assert.Single(userAccess.Roles));
        var userScope = await anonymous.GetFromJsonAsync<DataScopeDto>("internal/users/50/data-scope?departmentId=2", JsonOptions);
        Assert.NotNull(userScope);
        Assert.False(userScope.IsAll);
        Assert.Equal(new[] { 1, 2 }, userScope.DepartmentIds.OrderBy(x => x).ToArray());

        var removeRoles = await anonymous.DeleteAsync("internal/users/50/roles");
        Assert.Equal(HttpStatusCode.NoContent, removeRoles.StatusCode);
        var accessAfterRemove = await anonymous.GetFromJsonAsync<UserAccessDto>("internal/users/50/access", JsonOptions);
        Assert.NotNull(accessAfterRemove);
        Assert.Empty(accessAfterRemove.Roles);

        var menuCreate = await admin.PostAsJsonAsync("/api/v1/menus", new MenuCreateDto
        {
            Name = "测试菜单",
            Path = "/test",
            Type = "Menu",
            ParentId = 0,
            Sort = 9,
            Permission = "test:view",
        });
        Assert.Equal(HttpStatusCode.Created, menuCreate.StatusCode);
        var createdMenu = await menuCreate.Content.ReadFromJsonAsync<ApiResponse<MenuDto>>(JsonOptions);
        var menuId = createdMenu!.Data!.Id;

        var menuUpdate = await admin.PutAsJsonAsync($"/api/v1/menus/{menuId}", new MenuUpdateDto { Name = "测试菜单2", Sort = 10 });
        Assert.Equal(HttpStatusCode.OK, menuUpdate.StatusCode);
        Assert.Equal("测试菜单2", (await GetDataAsync<MenuDto>(admin, $"/api/v1/menus/{menuId}")).Name);

        var menuDelete = await admin.DeleteAsync($"/api/v1/menus/{menuId}");
        Assert.Equal(HttpStatusCode.OK, menuDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/v1/menus/{menuId}")).StatusCode);

        var roleDelete = await admin.DeleteAsync($"/api/v1/roles/{roleId}");
        Assert.Equal(HttpStatusCode.OK, roleDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/v1/roles/{roleId}")).StatusCode);

        Assert.True(_factory.TokenVersionClient.BumpCount > bumpsBefore);
    }

    [Fact]
    public async Task PermissionsAuthenticationAndHealthAreEnforced()
    {
        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/roles")).StatusCode);

        var noPermission = CreateClient(2, []);
        Assert.Equal(HttpStatusCode.Forbidden, (await noPermission.GetAsync("/api/v1/roles")).StatusCode);

        var withPermission = CreateClient(2, [], "system:role:list");
        var response = await withPermission.GetAsync("/api/v1/roles");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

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
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(AuthorizationApiFactory.TestSecret));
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
            issuer: AuthorizationApiFactory.TestIssuer,
            audience: AuthorizationApiFactory.TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
