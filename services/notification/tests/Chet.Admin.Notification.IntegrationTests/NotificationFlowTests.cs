using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.Identity.Contracts.Events;
using Chet.Admin.Notification.Application.Contracts;
using Chet.Admin.Notification.Application.Services;
using Chet.Admin.Notification.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Chet.Admin.Notification.IntegrationTests;

public sealed class NotificationFlowTests : IClassFixture<NotificationApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly NotificationApiFactory _factory;

    public NotificationFlowTests(NotificationApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task NotificationLifecycleWorksThroughApi()
    {
        await ResetAsync();
        var admin = CreateClient(1, "admin@example.com", "超级管理员", "admin");
        var recipient = CreateClient(10, "user10@example.com", "用户10");

        var createResponse = await admin.PostAsJsonAsync("/api/v1/notifications", new CreateNotificationDto
        {
            Title = "系统维护通知",
            Content = "今晚 22:00 系统维护",
            IsGlobal = false,
            RecipientUserIds = [10],
        });
        Assert.Equal(HttpStatusCode.OK, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ApiResponse<NotificationDto>>(JsonOptions);
        Assert.True(created!.Success);
        Assert.Equal("系统维护通知", created.Data!.Title);
        var notificationId = created.Data.Id;

        var pagedResponse = await admin.GetAsync("/api/v1/notifications/paged?pageNumber=1&pageSize=10");
        Assert.Equal(HttpStatusCode.OK, pagedResponse.StatusCode);
        var paged = await pagedResponse.Content.ReadFromJsonAsync<PaginatedResponse<NotificationDto>>(JsonOptions);
        Assert.True(paged!.Success);
        Assert.Equal(1, paged.Data!.Metadata.TotalCount);
        var row = Assert.Single(paged.Data.Items);
        Assert.Equal("超级管理员", row.SenderName);

        var my = Assert.Single(await GetMyAsync(recipient));
        Assert.False(my.IsRead);
        Assert.Equal(1, await GetUnreadCountAsync(recipient));

        var readResponse = await recipient.PutAsync($"/api/v1/notifications/{notificationId}/read", content: null);
        Assert.Equal(HttpStatusCode.OK, readResponse.StatusCode);
        Assert.True(Assert.Single(await GetMyAsync(recipient)).IsRead);
        Assert.Equal(0, await GetUnreadCountAsync(recipient));

        var globalResponse = await admin.PostAsJsonAsync("/api/v1/notifications", new CreateNotificationDto
        {
            Title = "全局公告",
            Content = "所有人可见",
            IsGlobal = true,
        });
        Assert.Equal(HttpStatusCode.OK, globalResponse.StatusCode);
        Assert.Equal(2, (await GetMyAsync(recipient)).Count);
        Assert.Equal(1, await GetUnreadCountAsync(recipient));

        var readAllResponse = await recipient.PutAsync("/api/v1/notifications/read-all", content: null);
        Assert.Equal(HttpStatusCode.OK, readAllResponse.StatusCode);
        Assert.Equal(0, await GetUnreadCountAsync(recipient));
        Assert.All(await GetMyAsync(recipient), item => Assert.True(item.IsRead));

        var deleteResponse = await admin.DeleteAsync($"/api/v1/notifications/{notificationId}");
        Assert.Equal(HttpStatusCode.OK, deleteResponse.StatusCode);
        Assert.Single(await GetMyAsync(recipient));
    }

    [Fact]
    public async Task UserRegisteredEventCreatesWelcomeNotificationOnce()
    {
        await ResetAsync();
        _ = CreateClient(1, "admin@example.com", "超级管理员", "admin");
        var integrationEvent = new UserRegisteredIntegrationEvent
        {
            UserId = 99,
            Email = "new-user@example.com",
            Name = "Event User",
        };

        using (var scope = _factory.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<NotificationService>();
            await service.HandleUserRegisteredAsync(integrationEvent);
            await service.HandleUserRegisteredAsync(integrationEvent);
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
            var recipient = Assert.Single(await dbContext.NotificationRecipients.AsNoTracking().Where(x => x.UserId == 99).ToListAsync());
            Assert.False(recipient.IsRead);
            var notification = await dbContext.Notifications.AsNoTracking().SingleAsync(x => x.Id == recipient.NotificationId);
            Assert.Equal("欢迎加入", notification.Title);
            Assert.Equal("Notification", notification.Type);
            Assert.Single(await dbContext.InboxMessages.AsNoTracking().Where(x => x.EventId == integrationEvent.EventId).ToListAsync());
        }

        var client = CreateClient(99, "new-user@example.com", "Event User");
        var mine = Assert.Single(await GetMyAsync(client));
        Assert.Equal("欢迎加入", mine.Title);
        Assert.False(mine.IsRead);
        Assert.Equal(1, await GetUnreadCountAsync(client));
    }

    [Fact]
    public async Task NotificationsEndpointsRequireAuthenticationAndHealthIsReady()
    {
        var client = _factory.CreateClient();

        var unauthorized = await client.GetAsync("/api/v1/notifications/my");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        var live = await client.GetAsync("/health/live");
        var ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    private async Task ResetAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        await dbContext.NotificationRecipients.ExecuteDeleteAsync();
        await dbContext.Notifications.ExecuteDeleteAsync();
    }

    private async Task<List<NotificationDto>> GetMyAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/notifications/my?pageNumber=1&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PaginatedResponse<NotificationDto>>(JsonOptions);
        Assert.True(payload!.Success);
        return payload.Data!.Items;
    }

    private static async Task<int> GetUnreadCountAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/notifications/unread-count");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<UnreadCountDto>>(JsonOptions);
        Assert.True(payload!.Success);
        return payload.Data!.Count;
    }

    private HttpClient CreateClient(int userId, string email, string name, params string[] roles)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken(userId, email, name, roles));
        return client;
    }

    private static string CreateToken(int userId, string email, string name, params string[] roles)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(NotificationApiFactory.TestSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.Email, email),
            new(ClaimTypes.Name, name),
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        var token = new JwtSecurityToken(
            issuer: NotificationApiFactory.TestIssuer,
            audience: NotificationApiFactory.TestAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
