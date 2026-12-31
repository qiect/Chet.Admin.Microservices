using Chet.Admin.Identity.Application.Abstractions;
using Chet.Admin.Identity.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Chet.Admin.Identity.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddMemoryCache();
        services.AddSingleton<CaptchaService>();
        services.AddSingleton<OnlineUserService>();
        services.AddSingleton<LoginThrottleService>();
        services.AddScoped<IPasswordService, PasswordService>();
        services.AddScoped<AuthService>();
        services.AddScoped<UserService>();
        services.AddValidatorsFromAssemblyContaining<AuthService>();
        return services;
    }
}
