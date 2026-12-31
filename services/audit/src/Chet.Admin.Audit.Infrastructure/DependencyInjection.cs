using Chet.Admin.Audit.Application;
using Chet.Admin.Audit.Infrastructure.Clients;
using Chet.Admin.Audit.Infrastructure.Messaging;
using Chet.Admin.Audit.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Infrastructure;
using Chet.Admin.BuildingBlocks.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.Audit.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAuditApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<Application.Services.AuditLogService>();
        return services;
    }

    public static IServiceCollection AddAuditInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddDbContext<AuditDbContext>((provider, options) =>
        {
            var config = provider.GetRequiredService<IConfiguration>();
            options.UseSqlite(config.GetConnectionString("DefaultConnection") ?? "Data Source=data/audit.db");
        });
        services.AddScoped<IAuditDbContext>(provider => provider.GetRequiredService<AuditDbContext>());
        services.AddChetDbContextMapping<AuditDbContext>();
        services.AddChetMessaging<AuditDbContext>(configuration);

        services.AddHttpClient<IIdentityDirectoryClient, IdentityDirectoryClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Services:Identity:BaseUrl"] ?? "http://localhost:5101");
            client.Timeout = TimeSpan.FromSeconds(15);
        }).WithInternalServiceToken(configuration);
        services.AddHttpClient<IAuthorizationScopeClient, AuthorizationScopeClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Services:Authorization:BaseUrl"] ?? "http://localhost:5103");
            client.Timeout = TimeSpan.FromSeconds(15);
        }).WithInternalServiceToken(configuration);
        services.AddHostedService<AuditLogRecordedConsumer>();
        return services;
    }

    /// <summary>
    /// 种子近 7 天登录审计日志（随机种子固定），让仪表盘趋势图开箱有数据。
    /// </summary>
    public static async Task SeedAuditAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
        if (await dbContext.AuditLogs.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        var rand = new Random(20260709);
        var logs = new List<Domain.AuditLog>();
        for (var i = 6; i >= 0; i--)
        {
            var day = DateTime.UtcNow.Date.AddDays(-i);
            var count = rand.Next(2, 9);
            for (var j = 0; j < count; j++)
            {
                logs.Add(new Domain.AuditLog
                {
                    UserId = 1,
                    UserName = "超级管理员",
                    Action = "Login",
                    Module = "Auth",
                    Description = "用户登录",
                    HttpMethod = "POST",
                    RequestPath = "/api/v1/auth/login",
                    StatusCode = 200,
                    ClientIp = "127.0.0.1",
                    OperatedAt = day.AddHours(rand.Next(8, 22)).AddMinutes(rand.Next(0, 60)),
                    Duration = rand.Next(50, 300),
                });
            }
        }

        dbContext.AuditLogs.AddRange(logs);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
