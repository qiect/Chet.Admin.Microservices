using Chet.Admin.Notification.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.Notification.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddScoped<NotificationService>();
        services.AddValidatorsFromAssemblyContaining<NotificationService>();
        return services;
    }
}
