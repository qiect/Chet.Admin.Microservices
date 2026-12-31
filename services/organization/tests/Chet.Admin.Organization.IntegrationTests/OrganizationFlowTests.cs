using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Chet.Admin.BuildingBlocks.Application.Common;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.Organization.Application.Contracts;
using Chet.Admin.Organization.Contracts;
using Microsoft.IdentityModel.Tokens;

namespace Chet.Admin.Organization.IntegrationTests;

public sealed class OrganizationFlowTests : IClassFixture<OrganizationApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly OrganizationApiFactory _factory;

    public OrganizationFlowTests(OrganizationApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task SeedTreeCrudAndInternalEndpointsWork()
    {
        var admin = CreateClient(1, ["admin"]);
        var anonymous = _factory.CreateClient();

        var tree = await GetDataAsync<List<DepartmentTreeDto>>(admin, "/api/v1/departments/tree");
        var headquarters = Assert.Single(tree);
        Assert.Equal("总公司", headquarters.Name);
        var tech = Assert.Single(headquarters.Children);
        Assert.Equal("技术部", tech.Name);

        var paged = await GetDataAsync<PagedResult<DepartmentDto>>(admin, "/api/v1/departments/paged?pageNumber=1&pageSize=10&keyword=技术");
        Assert.Equal(1, paged.Metadata.TotalCount);

        var createResponse = await admin.PostAsJsonAsync("/api/v1/departments", new DepartmentCreateDto
        {
            Name = "运维部",
            Code = "OPS",
            ParentId = tech.Id,
            Sort = 1,
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ApiResponse<DepartmentDto>>(JsonOptions);
        Assert.True(created!.Success);
        var departmentId = created.Data!.Id;

        var duplicate = await admin.PostAsJsonAsync("/api/v1/departments", new DepartmentCreateDto { Name = "重复部门", Code = "OPS" });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);

        var updatedResponse = await admin.PutAsJsonAsync($"/api/v1/departments/{departmentId}", new DepartmentUpdateDto { Name = "运维中心", Leader = "王五" });
        Assert.Equal(HttpStatusCode.OK, updatedResponse.StatusCode);
        var updated = await GetDataAsync<DepartmentDto>(admin, $"/api/v1/departments/{departmentId}");
        Assert.Equal("运维中心", updated.Name);
        Assert.Equal("王五", updated.Leader);

        var internalDepartments = await anonymous.GetFromJsonAsync<List<DepartmentInternalDto>>("internal/departments", JsonOptions);
        Assert.NotNull(internalDepartments);
        Assert.Contains(internalDepartments, dept => dept.Id == departmentId && dept.Code == "OPS");

        var internalCount = await anonymous.GetFromJsonAsync<OrganizationStatsDto>("internal/departments/count", JsonOptions);
        Assert.Equal(3, internalCount!.DepartmentCount);

        var deleteResponse = await admin.DeleteAsync($"/api/v1/departments/{departmentId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/v1/departments/{departmentId}")).StatusCode);

        var live = await anonymous.GetAsync("/health/live");
        var ready = await anonymous.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    [Fact]
    public async Task DataScopeRestrictsVisibleDepartments()
    {
        var scopedUser = CreateClient(2, [], ["system:dept:list", "system:dept:create", "system:dept:delete"]);

        var all = await GetDataAsync<List<DepartmentDto>>(scopedUser, "/api/v1/departments");
        var visible = Assert.Single(all);
        Assert.Equal("技术部", visible.Name);

        var outOfScope = await scopedUser.GetAsync("/api/v1/departments/1");
        Assert.Equal(HttpStatusCode.NotFound, outOfScope.StatusCode);

        var createOutOfScope = await scopedUser.PostAsJsonAsync("/api/v1/departments", new DepartmentCreateDto
        {
            Name = "越权部门",
            Code = "FORBIDDEN",
            ParentId = 1,
        });
        Assert.Equal(HttpStatusCode.BadRequest, createOutOfScope.StatusCode);

        var createInScope = await scopedUser.PostAsJsonAsync("/api/v1/departments", new DepartmentCreateDto
        {
            Name = "测试小组",
            Code = "QA",
            ParentId = 2,
        });
        Assert.Equal(HttpStatusCode.Created, createInScope.StatusCode);
        var created = await createInScope.Content.ReadFromJsonAsync<ApiResponse<DepartmentDto>>(JsonOptions);
        var admin = CreateClient(1, ["admin"]);
        var deleteCreated = await admin.DeleteAsync($"/api/v1/departments/{created!.Data!.Id}");
        Assert.Equal(HttpStatusCode.OK, deleteCreated.StatusCode);

        var unauthorized = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await unauthorized.GetAsync("/api/v1/departments")).StatusCode);
        var forbidden = CreateClient(1, []);
        Assert.Equal(HttpStatusCode.Forbidden, (await forbidden.GetAsync("/api/v1/departments")).StatusCode);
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
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(OrganizationApiFactory.TestSecret));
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
            issuer: OrganizationApiFactory.TestIssuer,
            audience: OrganizationApiFactory.TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
