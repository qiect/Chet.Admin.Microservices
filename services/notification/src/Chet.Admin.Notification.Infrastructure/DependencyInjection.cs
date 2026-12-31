using System.Net;
using System.Net.Http.Json;
using Chet.Admin.BuildingBlocks.Infrastructure;
using Chet.Admin.BuildingBlocks.Infrastructure.Messaging;
using Chet.Admin.Identity.Contracts;
using Chet.Admin.Notification.Application;
using Chet.Admin.Notification.Application.Services;
using Chet.Admin.Notification.Infrastructure.Messaging;
using Chet.Admin.Notification.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.Notification.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddDbContext<NotificationDbContext>((provider, options) =>
        {
            var config = provider.GetRequiredService<IConfiguration>();
            options.UseSqlite(config.GetConnectionString("DefaultConnection") ?? "Data Source=data/notification.db");
        });
        services.AddScoped<INotificationDbContext>(provider => provider.GetRequiredService<NotificationDbContext>());
        services.AddChetDbContextMapping<NotificationDbContext>();
        services.AddChetMessaging<NotificationDbContext>(configuration);
        services.AddHttpClient<IIdentityUserClient, IdentityUserClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Services:Identity:BaseUrl"] ?? "http://localhost:5101");
            client.Timeout = TimeSpan.FromSeconds(15);
        }).WithInternalServiceToken(configuration);
        services.AddHostedService<UserRegisteredConsumer>();
        return services;
    }
}

public sealed class IdentityUserClient : IIdentityUserClient
{
    private readonly HttpClient _httpClient;

    public IdentityUserClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<string?> GetUserNameAsync(int userId, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync($"internal/users/{userId}/basic", cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        var basic = await response.Content.ReadFromJsonAsync<UserBasicDto>(cancellationToken).ConfigureAwait(false);
        return basic?.Name;
    }
}
