using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Chet.Admin.Audit.Application.Contracts;
using Chet.Admin.Audit.Application.Services;
using Chet.Admin.Audit.Contracts.Events;
using Chet.Admin.Audit.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Chet.Admin.Audit.IntegrationTests;

public sealed class AuditFlowTests : IClassFixture<AuditApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AuditApiFactory _factory;

    public AuditFlowTests(AuditApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task RecordedEventIsPersistedOnceAndQueryableWithDataScope()
    {
        var marker = $"audit-marker-{Guid.NewGuid():N}";
        var integrationEvent = new AuditLogRecordedIntegrationEvent
        {
            UserId = 7,
            UserName = "用户7",
            Action = "Create",
            Module = "User",
            Description = marker,
            HttpMethod = "POST",
            RequestPath = "/api/v1/users",
            RequestData = "{\"name\":\"***\"}",
            StatusCode = 200,
            ClientIp = "127.0.0.1",
            Duration = 88,
            OperatedAt = DateTime.UtcNow,
        };

        using (var scope = _factory.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<AuditLogService>();
            await service.HandleRecordedAsync(integrationEvent);
            await service.HandleRecordedAsync(integrationEvent);
        }

        var admin = CreateClient(1, "admin@example.com", "超级管理员", "admin");
        var paged = await GetPagedAsync(admin, $"keyword={marker}");
        Assert.True(paged.Success);
        var item = Assert.Single(paged.Data!.Items);
        Assert.Equal(7, item.UserId);
        Assert.Equal("Create", item.Action);
        Assert.Equal("User", item.Module);
        Assert.Equal(88, item.Duration);

        var scoped = CreateClientWithPermissions(2, "user2@example.com", "用户2", "system:audit:list");
        Assert.Empty((await GetPagedAsync(scoped, $"keyword={marker}")).Data!.Items);

        var selfEvent = new AuditLogRecordedIntegrationEvent
        {
            UserId = 2,
            UserName = "用户2",
            Action = "Update",
            Module = "User",
            Description = marker,
            HttpMethod = "PUT",
            RequestPath = "/api/v1/users/2",
            StatusCode = 200,
            ClientIp = "127.0.0.1",
            OperatedAt = DateTime.UtcNow,
        };
        using (var scope = _factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AuditLogService>().HandleRecordedAsync(selfEvent);
        }

        var scopedItem = Assert.Single((await GetPagedAsync(scoped, $"keyword={marker}")).Data!.Items);
        Assert.Equal(2, scopedItem.UserId);

        var forbidden = CreateClient(3, "user3@example.com", "用户3");
        var forbiddenResponse = await forbidden.GetAsync($"/api/v1/auditlogs/paged?keyword={marker}");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResponse.StatusCode);
    }

    [Fact]
    public async Task ClearBeforeRemovesOnlyOlderLogs()
    {
        var marker = $"clear-marker-{Guid.NewGuid():N}";
        var oldEvent = new AuditLogRecordedIntegrationEvent
        {
            UserId = 1,
            UserName = "超级管理员",
            Action = "Create",
            Module = "Role",
            Description = marker,
            HttpMethod = "POST",
            RequestPath = "/api/v1/roles",
            StatusCode = 200,
            ClientIp = "127.0.0.1",
            OperatedAt = DateTime.UtcNow.AddDays(-30),
        };
        var recentEvent = new AuditLogRecordedIntegrationEvent
        {
            UserId = 1,
            UserName = "超级管理员",
            Action = "Create",
            Module = "Role",
            Description = marker,
            HttpMethod = "POST",
            RequestPath = "/api/v1/roles",
            StatusCode = 200,
            ClientIp = "127.0.0.1",
            OperatedAt = DateTime.UtcNow,
        };
        using (var scope = _factory.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<AuditLogService>();
            await service.HandleRecordedAsync(oldEvent);
            await service.HandleRecordedAsync(recentEvent);
        }

        var admin = CreateClient(1, "admin@example.com", "超级管理员", "admin");
        Assert.Equal(2, (await GetPagedAsync(admin, $"keyword={marker}")).Data!.Items.Count);

        var before = Uri.EscapeDataString(DateTime.UtcNow.AddDays(-1).ToString("O"));
        var clearResponse = await admin.DeleteAsync($"/api/v1/auditlogs/clear?before={before}");
        Assert.Equal(HttpStatusCode.OK, clearResponse.StatusCode);

        var remaining = await GetPagedAsync(admin, $"keyword={marker}");
        var item = Assert.Single(remaining.Data!.Items);
        Assert.Equal("Create", item.Action);
        Assert.True(item.OperatedAt > DateTime.UtcNow.AddDays(-1));
    }

    [Fact]
    public async Task DashboardInternalEndpointsReturnSeededMetrics()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
            await dbContext.AuditLogs.ExecuteDeleteAsync();
            var now = DateTime.UtcNow;
            for (var i = 0; i < 6; i++)
            {
                dbContext.AuditLogs.Add(new Chet.Admin.Audit.Domain.AuditLog
                {
                    UserId = i % 2 == 0 ? 1 : 8,
                    UserName = i % 2 == 0 ? "超级管理员" : "用户8",
                    Action = "Login",
                    Module = "Auth",
                    Description = "用户登录",
                    HttpMethod = "POST",
                    RequestPath = "/api/v1/auth/login",
                    StatusCode = 200,
                    ClientIp = "127.0.0.1",
                    OperatedAt = now,
                });
            }

            await dbContext.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        var summary = await client.GetFromJsonAsync<AuditDashboardSummaryDto>("internal/audit/dashboard/summary", JsonOptions);
        Assert.NotNull(summary);
        Assert.Equal(6, summary.TodayLoginCount);
        Assert.Equal(2, summary.ActiveUserCount);

        var trend = await client.GetFromJsonAsync<AuditTrendDto>("internal/audit/dashboard/trend?days=7", JsonOptions);
        Assert.NotNull(trend);
        Assert.Equal(7, trend.Items.Count);
        Assert.Equal(6, trend.Items[^1].LoginCount);
        Assert.All(trend.Items.Take(6), item => Assert.Equal(0, item.LoginCount));

        var recent = await client.GetFromJsonAsync<List<AuditRecentLogDto>>("internal/audit/dashboard/recent-logs?count=5", JsonOptions);
        Assert.NotNull(recent);
        Assert.Equal(5, recent.Count);
        Assert.All(recent, log => Assert.False(string.IsNullOrWhiteSpace(log.UserName)));
        Assert.True(recent[0].OperatedAt >= recent[^1].OperatedAt);
    }

    [Fact]
    public async Task AuditEndpointsRequireAuthenticationAndHealthIsReady()
    {
        var client = _factory.CreateClient();

        var unauthorized = await client.GetAsync("/api/v1/auditlogs/paged");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        var live = await client.GetAsync("/health/live");
        var ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    private async Task<PaginatedResponse<AuditLogDto>> GetPagedAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/v1/auditlogs/paged?pageNumber=1&pageSize=50&{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PaginatedResponse<AuditLogDto>>(JsonOptions))!;
    }

    private HttpClient CreateClient(int userId, string email, string name, params string[] roles)
    {
        return CreateClientWithPermissions(userId, email, name, null, roles);
    }

    private HttpClient CreateClientWithPermissions(int userId, string email, string name, string? permissions, params string[] roles)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(userId, email, name, permissions, roles));
        return client;
    }

    private static string CreateToken(int userId, string email, string name, string? permissions, params string[] roles)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(AuditApiFactory.TestSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.Email, email),
            new(ClaimTypes.Name, name),
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        if (!string.IsNullOrWhiteSpace(permissions))
        {
            claims.Add(new Claim("permission", permissions));
        }

        var token = new JwtSecurityToken(
            issuer: AuditApiFactory.TestIssuer,
            audience: AuditApiFactory.TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
