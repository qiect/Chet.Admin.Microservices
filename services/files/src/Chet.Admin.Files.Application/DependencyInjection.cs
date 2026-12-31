using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.Files.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddFilesApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<Services.FileService>();
        return services;
    }
}
