using Chet.Admin.BuildingBlocks.Infrastructure;
using Chet.Admin.BuildingBlocks.Infrastructure.Messaging;
using Chet.Admin.Organization.Application;
using Chet.Admin.Organization.Application.Abstractions;
using Chet.Admin.Organization.Application.Services;
using Chet.Admin.Organization.Infrastructure.Clients;
using Chet.Admin.Organization.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.Organization.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddOrganizationApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<DepartmentService>();
        services.AddValidatorsFromAssemblyContaining<DepartmentService>();
        return services;
    }

    public static IServiceCollection AddOrganizationInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddDbContext<OrganizationDbContext>((provider, options) =>
        {
            var config = provider.GetRequiredService<IConfiguration>();
            options.UseSqlite(config.GetConnectionString("DefaultConnection") ?? "Data Source=data/organization.db");
        });
        services.AddScoped<IOrganizationDbContext>(provider => provider.GetRequiredService<OrganizationDbContext>());
        services.AddChetDbContextMapping<OrganizationDbContext>();
        services.AddChetMessaging<OrganizationDbContext>(configuration);

        services.AddHttpClient<IIdentityDirectoryClient, IdentityDirectoryClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Services:Identity:BaseUrl"] ?? "http://localhost:5101");
            client.Timeout = TimeSpan.FromSeconds(15);
        }).WithInternalServiceToken(configuration);
        services.AddHttpClient<IAuthorizationAccessClient, AuthorizationAccessClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["Services:Authorization:BaseUrl"] ?? "http://localhost:5103");
            client.Timeout = TimeSpan.FromSeconds(15);
        }).WithInternalServiceToken(configuration);
        return services;
    }

    /// <summary>
    /// 种子部门：总公司（Id=1）、技术部（Id=2），仅在部门表为空时写入。
    /// </summary>
    public static async Task SeedOrganizationAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        if (await dbContext.Departments.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        var now = DateTime.UtcNow;
        var root = new Domain.Department { Name = "总公司", Code = "ROOT", ParentId = 0, Sort = 0, IsEnabled = true, CreatedAt = now, UpdatedAt = now };
        root.AssignId(1);
        var tech = new Domain.Department { Name = "技术部", Code = "TECH", ParentId = 1, Sort = 1, IsEnabled = true, CreatedAt = now, UpdatedAt = now };
        tech.AssignId(2);
        dbContext.Departments.AddRange(root, tech);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
