using System.Net.Http.Json;
using Chet.Admin.Audit.Contracts.Events;
using Chet.Admin.Authorization.Contracts;
using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.BuildingBlocks.Infrastructure;
using Chet.Admin.BuildingBlocks.Infrastructure.Messaging;
using Chet.Admin.Identity.Contracts;
using Chet.Admin.Organization.Contracts;
using Chet.Admin.Settings.Application;
using Chet.Admin.Settings.Application.Contracts;
using Chet.Admin.Settings.Application.Services;
using Chet.Admin.Settings.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.Settings.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSettingsApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<DictionaryService>();
        services.AddScoped<DashboardService>();
        services.AddValidatorsFromAssemblyContaining<DictionaryService>();
        return services;
    }

    public static IServiceCollection AddSettingsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddDbContext<SettingsDbContext>((provider, options) =>
        {
            var config = provider.GetRequiredService<IConfiguration>();
            options.UseSqlite(config.GetConnectionString("DefaultConnection") ?? "Data Source=data/settings.db");
        });
        services.AddScoped<ISettingsDbContext>(provider => provider.GetRequiredService<SettingsDbContext>());
        services.AddChetDbContextMapping<SettingsDbContext>();
        services.AddChetMessaging<SettingsDbContext>(configuration);
        services.AddHttpClient("internal", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
            var token = configuration["Internal:SharedToken"];
            if (!string.IsNullOrWhiteSpace(token))
            {
                client.DefaultRequestHeaders.Add(InternalServiceDefaults.HeaderName, token);
            }
        });
        services.AddScoped<IDashboardClient, DashboardClient>();
        return services;
    }

    public static async Task SeedSettingsAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SettingsDbContext>();
        if (await dbContext.Dictionaries.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        async Task AddGroup(string dictType, string name, int sort, params (string Value, string Label)[] items)
        {
            var now = DateTime.UtcNow;
            var parent = new Domain.DictionaryEntity
            {
                DictType = dictType,
                Name = name,
                Value = string.Empty,
                Label = name,
                ParentId = 0,
                Sort = sort,
                IsEnabled = true,
                CreatedAt = now,
                UpdatedAt = now,
            };
            dbContext.Dictionaries.Add(parent);
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            var order = 1;
            foreach (var (value, label) in items)
            {
                dbContext.Dictionaries.Add(new Domain.DictionaryEntity
                {
                    DictType = dictType,
                    Name = $"{name}-{label}",
                    Value = value,
                    Label = label,
                    ParentId = parent.Id,
                    Sort = order++,
                    IsEnabled = true,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }

            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        await AddGroup("menu_type", "菜单类型", 1, ("Directory", "目录"), ("Menu", "菜单"), ("Button", "按钮"));
        await AddGroup("status", "状态", 3, ("1", "启用"), ("0", "禁用"));
        await AddGroup("user_status", "用户状态", 4, ("1", "启用"), ("0", "禁用"));
        await AddGroup("gender", "性别", 5, ("1", "男"), ("2", "女"), ("0", "未知"));
        await AddGroup("yes_no", "是否", 6, ("1", "是"), ("0", "否"));
    }
}

public sealed class DashboardClient : IDashboardClient
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public DashboardClient(IHttpClientFactory httpClientFactory, IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    public async Task<DashboardStatsDto> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        var identity = await GetAsync<UserStatsDto>("Identity", "internal/users/count", cancellationToken).ConfigureAwait(false);
        var authorization = await GetAsync<AuthorizationStatsDto>("Authorization", "internal/stats", cancellationToken).ConfigureAwait(false);
        var organization = await GetAsync<OrganizationStatsDto>("Organization", "internal/departments/count", cancellationToken).ConfigureAwait(false);
        var audit = await GetAsync<AuditDashboardSummaryDto>("Audit", "internal/audit/dashboard/summary", cancellationToken).ConfigureAwait(false);
        return new DashboardStatsDto
        {
            UserCount = identity?.UserCount ?? 0,
            RoleCount = authorization?.RoleCount ?? 0,
            MenuCount = authorization?.MenuCount ?? 0,
            DepartmentCount = organization?.DepartmentCount ?? 0,
            TodayLoginCount = audit?.TodayLoginCount ?? 0,
            ActiveUserCount = audit?.ActiveUserCount ?? 0,
        };
    }

    public async Task<DashboardTrendDto> GetTrendAsync(int days, CancellationToken cancellationToken = default)
    {
        days = Math.Clamp(days, 1, 90);
        var trend = await GetAsync<AuditTrendDto>("Audit", $"internal/audit/dashboard/trend?days={days}", cancellationToken).ConfigureAwait(false);
        return new DashboardTrendDto
        {
            Items = trend?.Items.Select(item => new TrendItem { Date = item.Date, RegisterCount = item.RegisterCount, LoginCount = item.LoginCount }).ToList() ?? [],
        };
    }

    public async Task<List<RecentLogItem>> GetRecentLogsAsync(int count, CancellationToken cancellationToken = default)
    {
        count = Math.Clamp(count, 1, 100);
        var logs = await GetAsync<List<AuditRecentLogDto>>("Audit", $"internal/audit/dashboard/recent-logs?count={count}", cancellationToken).ConfigureAwait(false);
        return logs?.Select(item => new RecentLogItem
        {
            Id = item.Id,
            UserName = item.UserName,
            Action = item.Action,
            Module = item.Module,
            Description = item.Description,
            OperatedAt = item.OperatedAt,
        }).ToList() ?? [];
    }

    private async Task<T?> GetAsync<T>(string serviceName, string relativePath, CancellationToken cancellationToken)
    {
        var baseUrl = _configuration[$"Services:{serviceName}:BaseUrl"] ?? string.Empty;
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return default;
        }

        var client = _httpClientFactory.CreateClient("internal");
        var url = $"{baseUrl.TrimEnd('/')}/{relativePath}";
        return await client.GetFromJsonAsync<T>(url, cancellationToken).ConfigureAwait(false);
    }
}
