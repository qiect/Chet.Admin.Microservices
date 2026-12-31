using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.BuildingBlocks.Application.Messaging;
using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Chet.Admin.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// 消息与 outbox/inbox 服务注册扩展。
/// </summary>
public static class MessagingServiceCollectionExtensions
{
    public static IServiceCollection AddChetMessaging<TDbContext>(
        this IServiceCollection services,
        IConfiguration configuration)
        where TDbContext : ChetDbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<MessagingOptions>()
            .Bind(configuration.GetSection(MessagingOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ServiceName),
                "Messaging:ServiceName is required.")
            .Validate(
                options => options.Provider.Equals("InMemory", StringComparison.OrdinalIgnoreCase)
                    || options.Provider.Equals("RabbitMq", StringComparison.OrdinalIgnoreCase),
                "Messaging:Provider must be InMemory or RabbitMq.")
            .Validate(
                options => !options.Provider.Equals("RabbitMq", StringComparison.OrdinalIgnoreCase)
                    || !string.IsNullOrWhiteSpace(options.RabbitMq.HostName),
                "Messaging:RabbitMq:HostName is required when Provider is RabbitMq.")
            .Validate(
                options => options.Outbox.PollIntervalSeconds >= 1 && options.Outbox.BatchSize >= 1,
                "Messaging:Outbox PollIntervalSeconds and BatchSize must be positive.")
            .ValidateOnStart();

        services.TryAddScoped<ICorrelationContext, NullCorrelationContext>();
        services.AddScoped<IEventOutbox, OutboxWriter<TDbContext>>();
        services.AddScoped<IInboxGuard, InboxGuard<TDbContext>>();

        // 两种实现都注册为单例，按最终配置在解析时选择，便于测试与运行时配置覆盖。
        services.AddSingleton<InMemoryEventBus>();
        services.AddSingleton<RabbitMqEventBus>();
        services.AddSingleton<IEventBus>(provider =>
        {
            var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<MessagingOptions>>().Value;
            return options.Provider.Equals("RabbitMq", StringComparison.OrdinalIgnoreCase)
                ? provider.GetRequiredService<RabbitMqEventBus>()
                : provider.GetRequiredService<InMemoryEventBus>();
        });

        services.AddHostedService<OutboxPublisher<TDbContext>>();
        return services;
    }

    /// <summary>
    /// 将自定义 DbContext 同时映射为共享基类，便于通用后台任务解析。
    /// </summary>
    public static IServiceCollection AddChetDbContextMapping<TDbContext>(this IServiceCollection services)
        where TDbContext : ChetDbContext
    {
        services.AddScoped<ChetDbContext>(sp => sp.GetRequiredService<TDbContext>());
        return services;
    }
}
