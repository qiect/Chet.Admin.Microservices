using Chet.Admin.BuildingBlocks.Infrastructure;
using Chet.Admin.BuildingBlocks.Infrastructure.Messaging;
using Chet.Admin.Identity.Application;
using Chet.Admin.Identity.Application.Abstractions;
using Chet.Admin.Identity.Application.Configuration;
using Chet.Admin.Identity.Infrastructure.Clients;
using Chet.Admin.Identity.Infrastructure.Persistence;
using Chet.Admin.Identity.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.Identity.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<IdentitySecurityOptions>().Bind(configuration.GetSection(IdentitySecurityOptions.SectionName));

        services.AddDbContext<IdentityDbContext>((provider, options) =>
        {
            var config = provider.GetRequiredService<IConfiguration>();
            options.UseSqlite(config.GetConnectionString("DefaultConnection") ?? "Data Source=data/identity.db");
        });
        services.AddScoped<IIdentityDbContext>(provider => provider.GetRequiredService<IdentityDbContext>());
        services.AddChetDbContextMapping<IdentityDbContext>();
        services.AddChetMessaging<IdentityDbContext>(configuration);

        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddHttpClient<IAuthorizationDirectoryClient, AuthorizationDirectoryClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Services:Authorization:BaseUrl"] ?? "http://localhost:5103");
            client.Timeout = TimeSpan.FromSeconds(15);
        }).WithInternalServiceToken(configuration);
        services.AddHttpClient<IOrganizationDirectoryClient, OrganizationDirectoryClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Services:Organization:BaseUrl"] ?? "http://localhost:5104");
            client.Timeout = TimeSpan.FromSeconds(15);
        }).WithInternalServiceToken(configuration);
        return services;
    }

    /// <summary>
    /// 种子用户：超级管理员（Id=1，admin@example.com / Admin@123）、普通用户（Id=2，user@example.com / User@123）。
    /// </summary>
    public static async Task SeedIdentityAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        if (await dbContext.Users.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        var now = DateTime.UtcNow;
        var admin = new Domain.User
        {
            Name = "超级管理员",
            Email = "admin@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123", workFactor: 12),
            DepartmentId = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        admin.AssignId(1);
        var normal = new Domain.User
        {
            Name = "普通用户",
            Email = "user@example.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("User@123", workFactor: 12),
            DepartmentId = 2,
            CreatedAt = now,
            UpdatedAt = now,
        };
        normal.AssignId(2);
        dbContext.Users.AddRange(admin, normal);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
