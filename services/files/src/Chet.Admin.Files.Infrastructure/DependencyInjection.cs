using Chet.Admin.BuildingBlocks.Infrastructure.Messaging;
using Chet.Admin.Files.Application;
using Chet.Admin.Files.Application.Configuration;
using Chet.Admin.Files.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Chet.Admin.Files.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddFilesInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddDbContext<FilesDbContext>((provider, options) =>
        {
            var config = provider.GetRequiredService<IConfiguration>();
            options.UseSqlite(config.GetConnectionString("DefaultConnection") ?? "Data Source=data/files.db");
        });
        services.AddScoped<IFilesDbContext>(provider => provider.GetRequiredService<FilesDbContext>());
        services.AddChetDbContextMapping<FilesDbContext>();
        services.AddChetMessaging<FilesDbContext>(configuration);

        services.AddOptions<FilesStorageOptions>()
            .Bind(configuration.GetSection(FilesStorageOptions.SectionName))
            .PostConfigure<IHostEnvironment>((options, environment) =>
            {
                if (string.IsNullOrWhiteSpace(options.UploadsPath))
                {
                    options.UploadsPath = "data/uploads";
                }

                options.UploadsPath = Path.IsPathRooted(options.UploadsPath)
                    ? Path.GetFullPath(options.UploadsPath)
                    : Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.UploadsPath));
                Directory.CreateDirectory(options.UploadsPath);
            });
        return services;
    }
}
